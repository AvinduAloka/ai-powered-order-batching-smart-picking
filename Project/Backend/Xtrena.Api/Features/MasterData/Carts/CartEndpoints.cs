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

namespace Xtrena.Api.Features.MasterData.Carts;

public static class CartEndpoints
{
    public static IEndpointRouteBuilder MapCartEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/carts").WithTags("Carts");

        group.MapGet("", ListAsync).RequireAuthorization().WithName("ListCarts");
        group.MapGet("/{id:int}", GetAsync).RequireAuthorization().WithName("GetCart");

        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateCart");

        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateCart");

        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateCart");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db,
        string? q,
        string? kind,
        string? status,
        bool? isActive,
        int page = 1,
        int size = 25,
        CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);
        var query = db.Carts.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.Code.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(kind))
        {
            var normalizedKind = MasterDataValidation.NormaliseCode(kind);
            query = query.Where(c => c.Kind == normalizedKind);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = MasterDataValidation.NormaliseCode(status);
            query = query.Where(c => c.Status == normalizedStatus);
        }

        if (isActive is not null)
            query = query.Where(c => c.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(c => c.Code)
            .Skip(skip)
            .Take(safeSize)
            .Select(c => new CartRow(
                c.Id,
                c.Code,
                c.Kind,
                c.Status,
                c.MaxWeightKg,
                c.MaxVolumeM3,
                c.MaxLineItems,
                c.MaxUnits,
                c.IsActive,
                c.RowVersion.Length == 0 ? null : Convert.ToBase64String(c.RowVersion),
                c.CreatedAtUtc,
                c.UpdatedAtUtc))
            .ToListAsync(ct);

        return Results.Ok(PagedResult<CartRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var entity = await db.Carts.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Cart", id.ToString());

        return Results.Ok(ToRow(entity));
    }

    private static async Task<IResult> CreateAsync(
        CartWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var kind = MasterDataValidation.NormaliseCode(request.Kind);
        var status = MasterDataValidation.NormaliseCode(request.Status);

        var normalized = request with { Code = code, Kind = kind, Status = status };
        var errors = MasterDataValidation.ValidateCart(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid cart.", errors);

        if (await db.Carts.AnyAsync(c => c.Code == code, ct))
            throw new ConflictException($"Cart code '{code}' already exists.");

        var entity = new Cart
        {
            Code = code,
            Kind = kind,
            Status = status,
            MaxWeightKg = request.MaxWeightKg,
            MaxVolumeM3 = request.MaxVolumeM3,
            MaxLineItems = request.MaxLineItems,
            MaxUnits = request.MaxUnits,
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Carts.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Cart", ct);

        var created = await LoadAsync(db, entity.Id, ct);
        return Results.Created($"/api/v1/carts/{entity.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        CartWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Carts
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Cart", id.ToString());

        var code = MasterDataValidation.NormaliseCode(request.Code);
        var kind = MasterDataValidation.NormaliseCode(request.Kind);
        var status = MasterDataValidation.NormaliseCode(request.Status);

        var normalized = request with { Code = code, Kind = kind, Status = status };
        var errors = MasterDataValidation.ValidateCart(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid cart.", errors);

        if (await db.Carts.AnyAsync(c => c.Code == code && c.Id != id, ct))
            throw new ConflictException($"Cart code '{code}' already exists.");

        entity.Code = code;
        entity.Kind = kind;
        entity.Status = status;
        entity.MaxWeightKg = request.MaxWeightKg;
        entity.MaxVolumeM3 = request.MaxVolumeM3;
        entity.MaxLineItems = request.MaxLineItems;
        entity.MaxUnits = request.MaxUnits;
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Cart", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Carts
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Cart", id.ToString());

        if (entity.IsActive && entity.Status == CartStatuses.Assigned)
            throw new ConflictException(
                "Cart is assigned to a batch and cannot be deactivated.");

        if (entity.IsActive)
        {
            entity.IsActive = false;
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Cart", ct);
        }

        return Results.NoContent();
    }

    private static async Task<CartRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        var entity = await db.Carts.AsNoTracking()
            .FirstAsync(c => c.Id == id, ct);

        return ToRow(entity);
    }

    private static CartRow ToRow(Cart c) => new(
        c.Id,
        c.Code,
        c.Kind,
        c.Status,
        c.MaxWeightKg,
        c.MaxVolumeM3,
        c.MaxLineItems,
        c.MaxUnits,
        c.IsActive,
        MasterDataValidation.ToRowVersion(c.RowVersion),
        c.CreatedAtUtc,
        c.UpdatedAtUtc);
}
