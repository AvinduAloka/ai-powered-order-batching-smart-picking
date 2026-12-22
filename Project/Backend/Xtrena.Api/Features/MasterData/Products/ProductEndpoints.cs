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

namespace Xtrena.Api.Features.MasterData.Products;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/products").WithTags("Products");

        group.MapGet("", ListAsync)
            .RequireAuthorization()
            .WithName("ListProducts");

        group.MapGet("/lookup", LookupAsync)
            .RequireAuthorization()
            .WithName("LookupProducts");

        group.MapGet("/{id:int}", GetAsync)
            .RequireAuthorization()
            .WithName("GetProduct");

        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateProduct");

        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateProduct");

        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateProduct");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db,
        string? q,
        int? categoryId,
        int? supplierId,
        bool? isActive,
        int page = 1,
        int size = 25,
        CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);

        var query = db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.Sku.Contains(term) || p.Name.Contains(term));
        }

        if (categoryId is > 0)
            query = query.Where(p => p.CategoryId == categoryId);

        if (supplierId is > 0)
            query = query.Where(p => p.SupplierId == supplierId);

        if (isActive is not null)
            query = query.Where(p => p.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderBy(p => p.Sku)
            .Skip(skip)
            .Take(safeSize)
            .ToListAsync(ct);

        var rows = entities.Select(ToRow).ToList();
        return Results.Ok(PagedResult<ProductRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> LookupAsync(
        XtrenaDbContext db, string? q, int limit = 25, CancellationToken ct = default)
    {
        var take = Math.Clamp(limit, 1, 50);

        var query = db.Products.AsNoTracking().Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(p => p.Sku.Contains(term) || p.Name.Contains(term));
        }

        var rows = await query
            .OrderBy(p => p.Sku)
            .Take(take)
            .Select(p => new ProductLookupRow(p.Id, p.Sku, p.Name))
            .ToListAsync(ct);

        return Results.Ok(rows);
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Product", id.ToString());

        return Results.Ok(ToRow(product));
    }

    private static async Task<IResult> CreateAsync(
        ProductWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var sku = MasterDataValidation.NormaliseCode(request.Sku);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var description = MasterDataValidation.NormaliseText(request.Description);

        var normalized = request with { Sku = sku, Name = name, Description = description };
        var errors = MasterDataValidation.ValidateProduct(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid product.", errors);

        var category = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException("Category", request.CategoryId.ToString());

        Supplier? supplier = null;
        if (request.SupplierId is int supplierId)
        {
            supplier = await db.Suppliers
                .FirstOrDefaultAsync(s => s.Id == supplierId, ct)
                ?? throw new NotFoundException("Supplier", supplierId.ToString());
        }

        if (await db.Products.AnyAsync(p => p.Sku == sku, ct))
            throw new ConflictException($"SKU '{sku}' already exists.");

        var entity = new Product
        {
            Sku = sku,
            Name = name,
            Description = description,
            CategoryId = category.Id,
            Category = category,
            SupplierId = supplier?.Id,
            Supplier = supplier,
            WeightKg = request.WeightKg,
            VolumeM3 = request.VolumeM3,
            IsHazmat = request.IsHazmat,
            ReorderPoint = request.ReorderPoint,
            ReorderQty = request.ReorderQty,
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Products.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Product", ct);

        var created = await LoadAsync(db, entity.Id, ct);
        return Results.Created($"/api/v1/products/{entity.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        ProductWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Products
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Product", id.ToString());

        var sku = MasterDataValidation.NormaliseCode(request.Sku);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var description = MasterDataValidation.NormaliseText(request.Description);

        var normalized = request with { Sku = sku, Name = name, Description = description };
        var errors = MasterDataValidation.ValidateProduct(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid product.", errors);

        var category = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId, ct)
            ?? throw new NotFoundException("Category", request.CategoryId.ToString());

        Supplier? supplier = null;
        if (request.SupplierId is int supplierId)
        {
            supplier = await db.Suppliers
                .FirstOrDefaultAsync(s => s.Id == supplierId, ct)
                ?? throw new NotFoundException("Supplier", supplierId.ToString());
        }

        if (await db.Products.AnyAsync(p => p.Sku == sku && p.Id != id, ct))
            throw new ConflictException($"SKU '{sku}' already exists.");

        entity.Sku = sku;
        entity.Name = name;
        entity.Description = description;
        entity.CategoryId = category.Id;
        entity.Category = category;
        entity.SupplierId = supplier?.Id;
        entity.Supplier = supplier;
        entity.WeightKg = request.WeightKg;
        entity.VolumeM3 = request.VolumeM3;
        entity.IsHazmat = request.IsHazmat;
        entity.ReorderPoint = request.ReorderPoint;
        entity.ReorderQty = request.ReorderQty;
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Product", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Products
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("Product", id.ToString());

        if (entity.IsActive)
        {
            entity.IsActive = false;
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Product", ct);
        }

        return Results.NoContent();
    }

    private static async Task<ProductRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstAsync(p => p.Id == id, ct);

        return ToRow(product);
    }

    private static ProductRow ToRow(Product p) => new(
        p.Id,
        p.Sku,
        p.Name,
        p.Description,
        p.CategoryId,
        p.Category.Name,
        p.SupplierId,
        p.Supplier?.Name,
        p.WeightKg,
        p.VolumeM3,
        p.IsHazmat,
        p.ReorderPoint,
        p.ReorderQty,
        p.IsActive,
        MasterDataValidation.ToRowVersion(p.RowVersion),
        p.CreatedAtUtc,
        p.UpdatedAtUtc);
}
