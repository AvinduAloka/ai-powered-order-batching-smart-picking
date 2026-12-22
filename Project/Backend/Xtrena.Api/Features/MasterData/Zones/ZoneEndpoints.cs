using System;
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

namespace Xtrena.Api.Features.MasterData.Zones;

public static class ZoneEndpoints
{
    public static IEndpointRouteBuilder MapZoneEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/zones").WithTags("Zones");

        group.MapGet("", ListAsync).RequireAuthorization().WithName("ListZones");
        group.MapGet("/{id:int}", GetAsync).RequireAuthorization().WithName("GetZone");
        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateZone");
        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateZone");
        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateZone");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db, string? q, bool? isActive,
        int page = 1, int size = 25, CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);
        var query = db.Zones.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(z => z.Code.Contains(term) || z.Name.Contains(term));
        }

        if (isActive is not null)
            query = query.Where(z => z.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(z => z.Code)
            .Skip(skip)
            .Take(safeSize)
            .Select(z => new ZoneRow(
                z.Id,
                z.Code,
                z.Name,
                z.Description,
                z.Locations.Count,
                z.IsActive,
                z.CreatedAtUtc,
                z.UpdatedAtUtc))
            .ToListAsync(ct);

        return Results.Ok(PagedResult<ZoneRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var row = await db.Zones.AsNoTracking()
            .Where(z => z.Id == id)
            .Select(z => new ZoneRow(
                z.Id,
                z.Code,
                z.Name,
                z.Description,
                z.Locations.Count,
                z.IsActive,
                z.CreatedAtUtc,
                z.UpdatedAtUtc))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Zone", id.ToString());

        return Results.Ok(row);
    }

    private static async Task<IResult> CreateAsync(
        ZoneWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var description = MasterDataValidation.NormaliseText(request.Description);
        var normalized = request with { Code = code, Name = name, Description = description };

        var errors = MasterDataValidation.ValidateZone(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid zone.", errors);

        if (await db.Zones.AnyAsync(z => z.Code == code, ct))
            throw new ConflictException($"Zone code '{code}' already exists.");

        var entity = new Zone
        {
            Code = code,
            Name = name,
            Description = description,
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Zones.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Zone", ct);

        return Results.Created($"/api/v1/zones/{entity.Id}", await LoadAsync(db, entity.Id, ct));
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        ZoneWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Zones
            .FirstOrDefaultAsync(z => z.Id == id, ct)
            ?? throw new NotFoundException("Zone", id.ToString());

        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var description = MasterDataValidation.NormaliseText(request.Description);
        var normalized = request with { Code = code, Name = name, Description = description };

        var errors = MasterDataValidation.ValidateZone(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid zone.", errors);

        if (await db.Zones.AnyAsync(z => z.Code == code && z.Id != id, ct))
            throw new ConflictException($"Zone code '{code}' already exists.");

        entity.Code = code;
        entity.Name = name;
        entity.Description = description;
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Zone", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Zones
            .FirstOrDefaultAsync(z => z.Id == id, ct)
            ?? throw new NotFoundException("Zone", id.ToString());

        if (await db.Locations.AnyAsync(l => l.ZoneId == id && l.IsActive, ct))
            throw new ConflictException("Zone has active locations and cannot be deactivated.");

        if (entity.IsActive)
        {
            entity.IsActive = false;
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Zone", ct);
        }

        return Results.NoContent();
    }

    private static async Task<ZoneRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        return await db.Zones.AsNoTracking()
            .Where(z => z.Id == id)
            .Select(z => new ZoneRow(
                z.Id,
                z.Code,
                z.Name,
                z.Description,
                z.Locations.Count,
                z.IsActive,
                z.CreatedAtUtc,
                z.UpdatedAtUtc))
            .FirstAsync(ct);
    }
}
