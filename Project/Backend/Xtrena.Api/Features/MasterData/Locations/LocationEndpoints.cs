using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xtrena.Api.Domain;
using Xtrena.Api.Domain.Constants;
using Xtrena.Api.Features.MasterData.Common;
using Xtrena.Api.Persistence;
using Xtrena.Api.SharedKernel.Errors;
using Xtrena.Api.SharedKernel.Identity;
using Xtrena.Api.SharedKernel.Pagination;

namespace Xtrena.Api.Features.MasterData.Locations;

public static class LocationEndpoints
{
    public static IEndpointRouteBuilder MapLocationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/locations").WithTags("Locations");

        group.MapGet("", ListAsync).RequireAuthorization().WithName("ListLocations");

        // Registered before /{id:int}; the int constraint keeps "tree" out of it.
        group.MapGet("/tree", TreeAsync).RequireAuthorization().WithName("GetLocationTree");

        group.MapGet("/{id:int}", GetAsync).RequireAuthorization().WithName("GetLocation");

        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateLocation");

        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateLocation");

        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateLocation");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db,
        string? q,
        int? zoneId,
        string? kind,
        int? parentId,
        bool? isActive,
        int page = 1,
        int size = 25,
        CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);

        var query = db.Locations.AsNoTracking()
            .Include(l => l.Zone)
            .Include(l => l.Parent)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(l => l.Code.Contains(term) || l.Name.Contains(term));
        }

        if (zoneId is > 0)
            query = query.Where(l => l.ZoneId == zoneId);

        if (!string.IsNullOrWhiteSpace(kind))
        {
            var normalizedKind = MasterDataValidation.NormaliseCode(kind);
            query = query.Where(l => l.Kind == normalizedKind);
        }

        if (parentId is not null)
            query = query.Where(l => l.ParentId == parentId);

        if (isActive is not null)
            query = query.Where(l => l.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderBy(l => l.Code)
            .Skip(skip)
            .Take(safeSize)
            .ToListAsync(ct);

        var rows = entities.Select(ToRow).ToList();
        return Results.Ok(PagedResult<LocationRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> TreeAsync(
        XtrenaDbContext db, bool? includeInactive, CancellationToken ct)
    {
        var zones = await db.Zones.AsNoTracking()
            .OrderBy(z => z.Code)
            .ToListAsync(ct);

        var locations = await db.Locations.AsNoTracking()
            .OrderBy(l => l.Code)
            .ToListAsync(ct);

        var tree = LocationTreeBuilder.Build(zones, locations, includeInactive ?? true);
        return Results.Ok(tree);
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var entity = await db.Locations.AsNoTracking()
            .Include(l => l.Zone)
            .Include(l => l.Parent)
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Location", id.ToString());

        return Results.Ok(ToRow(entity));
    }

    private static async Task<IResult> CreateAsync(
        LocationWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var kind = MasterDataValidation.NormaliseCode(request.Kind);
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;

        var normalized = request with { Code = code, Name = name, Kind = kind };
        var errors = MasterDataValidation.ValidateLocation(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid location.", errors);

        var zone = await db.Zones
            .FirstOrDefaultAsync(z => z.Id == request.ZoneId, ct)
            ?? throw new NotFoundException("Zone", request.ZoneId.ToString());

        await EnsureParentAsync(db, kind, zone.Id, request.ParentId, null, ct);

        if (await db.Locations.AnyAsync(l => l.Code == code, ct))
            throw new ConflictException($"Location code '{code}' already exists.");

        var entity = new Location
        {
            Code = code,
            Name = name,
            Kind = kind,
            Level = LocationKinds.LevelOf(kind),
            ZoneId = zone.Id,
            Zone = zone,
            ParentId = request.ParentId,
            MaxWeightKg = request.MaxWeightKg,
            MaxVolumeM3 = request.MaxVolumeM3,
            MaxUnits = request.MaxUnits,
            X = request.X,
            Y = request.Y,
            IsPickable = LocationKinds.IsPickable(kind),
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Locations.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Location", ct);

        var created = await LoadAsync(db, entity.Id, ct);
        return Results.Created($"/api/v1/locations/{entity.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        LocationWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Locations
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Location", id.ToString());

        var kind = MasterDataValidation.NormaliseCode(request.Kind);
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;

        var normalized = request with { Code = code, Name = name, Kind = kind };
        var errors = MasterDataValidation.ValidateLocation(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid location.", errors);

        var zone = await db.Zones
            .FirstOrDefaultAsync(z => z.Id == request.ZoneId, ct)
            ?? throw new NotFoundException("Zone", request.ZoneId.ToString());

        // A kind change would orphan the children's parent-kind expectations.
        if (!string.Equals(entity.Kind, kind, StringComparison.Ordinal) &&
            await db.Locations.AnyAsync(l => l.ParentId == id, ct))
        {
            throw new ConflictException(
                "Location has child locations; its kind cannot change.");
        }

        await EnsureParentAsync(db, kind, zone.Id, request.ParentId, id, ct);

        if (await db.Locations.AnyAsync(l => l.Code == code && l.Id != id, ct))
            throw new ConflictException($"Location code '{code}' already exists.");

        entity.Code = code;
        entity.Name = name;
        entity.Kind = kind;
        entity.Level = LocationKinds.LevelOf(kind);
        entity.ZoneId = zone.Id;
        entity.Zone = zone;
        entity.ParentId = request.ParentId;
        entity.MaxWeightKg = request.MaxWeightKg;
        entity.MaxVolumeM3 = request.MaxVolumeM3;
        entity.MaxUnits = request.MaxUnits;
        entity.X = request.X;
        entity.Y = request.Y;
        entity.IsPickable = LocationKinds.IsPickable(kind);
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Location", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Locations
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Location", id.ToString());

        if (await db.Locations.AnyAsync(l => l.ParentId == id && l.IsActive, ct))
            throw new ConflictException(
                "Location has active child locations and cannot be deactivated.");

        if (entity.IsActive)
        {
            entity.IsActive = false;
            entity.IsPickable = false;   // an inactive location must never be picked.
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Location", ct);
        }

        return Results.NoContent();
    }

    /// <summary>
    /// Enforces the SRS hierarchy: Zone -> Aisle -> Rack -> Shelf -> Bin.
    /// An AISLE has no parent location (its parent is the zone); every deeper
    /// level must point at the previous level inside the same zone.
    /// </summary>
    private static async Task EnsureParentAsync(
        XtrenaDbContext db,
        string kind,
        int zoneId,
        int? parentId,
        int? selfId,
        CancellationToken ct)
    {
        if (kind == LocationKinds.Aisle)
        {
            if (parentId is not null)
                throw new UnprocessableException(
                    "An AISLE must not have a parent location; its parent is the zone.");

            return;
        }

        if (parentId is not int resolvedParentId || resolvedParentId <= 0)
            throw new UnprocessableException("ParentId is required for RACK, SHELF and BIN.");

        if (selfId is not null && resolvedParentId == selfId)
            throw new ConflictException("A location cannot be its own parent.");

        var parent = await db.Locations
            .FirstOrDefaultAsync(l => l.Id == resolvedParentId, ct)
            ?? throw new NotFoundException("Location", resolvedParentId.ToString());

        if (parent.ZoneId != zoneId)
            throw new ConflictException("Parent location belongs to a different zone.");

        var expectedParentKind = LocationKinds.ParentKindOf(kind);
        if (!string.Equals(parent.Kind, expectedParentKind, StringComparison.Ordinal))
        {
            throw new UnprocessableException(
                $"A {kind} must sit under a {expectedParentKind}, not a {parent.Kind}.");
        }

        if (selfId is null)
            return;

        // Walk up the parent chain; if this update reaches itself it would
        // create a cycle.
        var cursor = parent.ParentId;
        var guard = 0;
        while (cursor is not null && guard++ < 64)
        {
            if (cursor == selfId)
                throw new ConflictException(
                    "A location cannot be moved under its own descendant.");

            cursor = await db.Locations
                .Where(l => l.Id == cursor)
                .Select(l => l.ParentId)
                .FirstOrDefaultAsync(ct);
        }
    }

    private static async Task<LocationRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        var entity = await db.Locations.AsNoTracking()
            .Include(l => l.Zone)
            .Include(l => l.Parent)
            .FirstAsync(l => l.Id == id, ct);

        return ToRow(entity);
    }

    private static LocationRow ToRow(Location l) => new(
        l.Id,
        l.Code,
        l.Name,
        l.Level,
        l.Kind,
        l.ZoneId,
        l.Zone.Code,
        l.ParentId,
        l.Parent?.Code,
        l.MaxWeightKg,
        l.MaxVolumeM3,
        l.MaxUnits,
        l.X,
        l.Y,
        l.IsPickable,
        l.IsActive,
        MasterDataValidation.ToRowVersion(l.RowVersion),
        l.CreatedAtUtc,
        l.UpdatedAtUtc);
}
