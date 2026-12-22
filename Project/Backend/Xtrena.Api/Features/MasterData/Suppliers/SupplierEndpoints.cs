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

namespace Xtrena.Api.Features.MasterData.Suppliers;

public static class SupplierEndpoints
{
    public static IEndpointRouteBuilder MapSupplierEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/suppliers").WithTags("Suppliers");

        group.MapGet("", ListAsync).RequireAuthorization().WithName("ListSuppliers");
        group.MapGet("/{id:int}", GetAsync).RequireAuthorization().WithName("GetSupplier");
        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateSupplier");
        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateSupplier");
        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateSupplier");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db, string? q, bool? isActive,
        int page = 1, int size = 25, CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);
        var query = db.Suppliers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(s => s.Code.Contains(term) || s.Name.Contains(term));
        }

        if (isActive is not null)
            query = query.Where(s => s.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(s => s.Code)
            .Skip(skip)
            .Take(safeSize)
            .Select(s => new SupplierRow(
                s.Id,
                s.Code,
                s.Name,
                s.ContactEmail,
                s.Products.Count,
                s.IsActive,
                s.CreatedAtUtc,
                s.UpdatedAtUtc))
            .ToListAsync(ct);

        return Results.Ok(PagedResult<SupplierRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var row = await db.Suppliers.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SupplierRow(
                s.Id,
                s.Code,
                s.Name,
                s.ContactEmail,
                s.Products.Count,
                s.IsActive,
                s.CreatedAtUtc,
                s.UpdatedAtUtc))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Supplier", id.ToString());

        return Results.Ok(row);
    }

    private static async Task<IResult> CreateAsync(
        SupplierWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var email = MasterDataValidation.NormaliseText(request.ContactEmail);
        var normalized = request with { Code = code, Name = name, ContactEmail = email };

        var errors = MasterDataValidation.ValidateSupplier(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid supplier.", errors);

        if (await db.Suppliers.AnyAsync(s => s.Code == code, ct))
            throw new ConflictException($"Supplier code '{code}' already exists.");

        var entity = new Supplier
        {
            Code = code,
            Name = name,
            ContactEmail = email,
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Suppliers.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Supplier", ct);

        return Results.Created($"/api/v1/suppliers/{entity.Id}", await LoadAsync(db, entity.Id, ct));
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        SupplierWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Suppliers
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Supplier", id.ToString());

        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var email = MasterDataValidation.NormaliseText(request.ContactEmail);
        var normalized = request with { Code = code, Name = name, ContactEmail = email };

        var errors = MasterDataValidation.ValidateSupplier(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid supplier.", errors);

        if (await db.Suppliers.AnyAsync(s => s.Code == code && s.Id != id, ct))
            throw new ConflictException($"Supplier code '{code}' already exists.");

        entity.Code = code;
        entity.Name = name;
        entity.ContactEmail = email;
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Supplier", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Suppliers
            .FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new NotFoundException("Supplier", id.ToString());

        if (await db.Products.AnyAsync(p => p.SupplierId == id && p.IsActive, ct))
            throw new ConflictException("Supplier has active products and cannot be deactivated.");

        if (entity.IsActive)
        {
            entity.IsActive = false;
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Supplier", ct);
        }

        return Results.NoContent();
    }

    private static async Task<SupplierRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        return await db.Suppliers.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SupplierRow(
                s.Id,
                s.Code,
                s.Name,
                s.ContactEmail,
                s.Products.Count,
                s.IsActive,
                s.CreatedAtUtc,
                s.UpdatedAtUtc))
            .FirstAsync(ct);
    }
}
