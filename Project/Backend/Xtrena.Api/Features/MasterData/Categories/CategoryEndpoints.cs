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

namespace Xtrena.Api.Features.MasterData.Categories;

public static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/categories").WithTags("Categories");

        group.MapGet("", ListAsync).RequireAuthorization().WithName("ListCategories");
        group.MapGet("/{id:int}", GetAsync).RequireAuthorization().WithName("GetCategory");
        group.MapPost("", CreateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("CreateCategory");
        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("UpdateCategory");
        group.MapDelete("/{id:int}", DeactivateAsync)
            .RequireAuthorization(p => p.RequireRole(RoleCodes.Admin, RoleCodes.Manager))
            .WithName("DeactivateCategory");

        return app;
    }

    private static async Task<IResult> ListAsync(
        XtrenaDbContext db, string? q, bool? isActive,
        int page = 1, int size = 25, CancellationToken ct = default)
    {
        var (safePage, safeSize, skip) = Paging.Normalise(page, size);
        var query = db.Categories.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.Code.Contains(term) || c.Name.Contains(term));
        }

        if (isActive is not null)
            query = query.Where(c => c.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(c => c.Code)
            .Skip(skip)
            .Take(safeSize)
            .Select(c => new CategoryRow(
                c.Id,
                c.Code,
                c.Name,
                c.ParentId,
                c.Parent != null ? c.Parent.Name : null,
                c.Products.Count,
                c.IsActive,
                c.CreatedAtUtc,
                c.UpdatedAtUtc))
            .ToListAsync(ct);

        return Results.Ok(PagedResult<CategoryRow>.Create(rows, safePage, safeSize, total));
    }

    private static async Task<IResult> GetAsync(
        int id, XtrenaDbContext db, CancellationToken ct)
    {
        var row = await db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryRow(
                c.Id,
                c.Code,
                c.Name,
                c.ParentId,
                c.Parent != null ? c.Parent.Name : null,
                c.Products.Count,
                c.IsActive,
                c.CreatedAtUtc,
                c.UpdatedAtUtc))
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Category", id.ToString());

        return Results.Ok(row);
    }

    private static async Task<IResult> CreateAsync(
        CategoryWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        CancellationToken ct)
    {
        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var normalized = request with { Code = code, Name = name };

        var errors = MasterDataValidation.ValidateCategory(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid category.", errors);

        await EnsureParentAsync(db, request.ParentId, null, ct);

        if (await db.Categories.AnyAsync(c => c.Code == code, ct))
            throw new ConflictException($"Category code '{code}' already exists.");

        var entity = new Category
        {
            Code = code,
            Name = name,
            ParentId = request.ParentId,
            IsActive = request.IsActive,
        };

        MasterDataValidation.StampCreated(entity, caller);
        db.Categories.Add(entity);
        await MasterDataValidation.SaveAsync(db, "Category", ct);

        return Results.Created($"/api/v1/categories/{entity.Id}", await LoadAsync(db, entity.Id, ct));
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        CategoryWriteRequest request,
        XtrenaDbContext db,
        ICurrentUser caller,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        var entity = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Category", id.ToString());

        var code = MasterDataValidation.NormaliseCode(request.Code);
        var name = MasterDataValidation.NormaliseText(request.Name) ?? string.Empty;
        var normalized = request with { Code = code, Name = name };

        var errors = MasterDataValidation.ValidateCategory(normalized);
        MasterDataValidation.ThrowIfInvalid("Invalid category.", errors);

        await EnsureParentAsync(db, request.ParentId, id, ct);

        if (await db.Categories.AnyAsync(c => c.Code == code && c.Id != id, ct))
            throw new ConflictException($"Category code '{code}' already exists.");

        entity.Code = code;
        entity.Name = name;
        entity.ParentId = request.ParentId;
        entity.IsActive = request.IsActive;

        MasterDataValidation.StampUpdated(entity, caller);
        MasterDataValidation.ApplyIfMatch(db, entity, ifMatch);
        await MasterDataValidation.SaveAsync(db, "Category", ct);

        return Results.Ok(await LoadAsync(db, id, ct));
    }

    private static async Task<IResult> DeactivateAsync(
        int id, XtrenaDbContext db, ICurrentUser caller, CancellationToken ct)
    {
        var entity = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new NotFoundException("Category", id.ToString());

        if (await db.Products.AnyAsync(p => p.CategoryId == id && p.IsActive, ct))
            throw new ConflictException("Category has active products and cannot be deactivated.");

        if (entity.IsActive)
        {
            entity.IsActive = false;
            MasterDataValidation.StampUpdated(entity, caller);
            await MasterDataValidation.SaveAsync(db, "Category", ct);
        }

        return Results.NoContent();
    }

    private static async Task EnsureParentAsync(
        XtrenaDbContext db, int? parentId, int? selfId, CancellationToken ct)
    {
        if (parentId is null)
            return;

        if (parentId <= 0)
            throw new UnprocessableException("ParentId must be a positive id.");

        if (selfId is not null && parentId == selfId)
            throw new ConflictException("A category cannot be its own parent.");

        var parent = await db.Categories
            .FirstOrDefaultAsync(c => c.Id == parentId, ct)
            ?? throw new NotFoundException("Category", parentId.Value.ToString());

        if (selfId is null)
            return;

        // Walk up the parent chain and make sure this update does not create a cycle.
        var cursor = parent.ParentId;
        var guard = 0;
        while (cursor is not null && guard++ < 64)
        {
            if (cursor == selfId)
                throw new ConflictException("A category cannot be moved under its own descendant.");

            cursor = await db.Categories
                .Where(c => c.Id == cursor)
                .Select(c => c.ParentId)
                .FirstOrDefaultAsync(ct);
        }
    }

    private static async Task<CategoryRow> LoadAsync(
        XtrenaDbContext db, int id, CancellationToken ct)
    {
        return await db.Categories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryRow(
                c.Id,
                c.Code,
                c.Name,
                c.ParentId,
                c.Parent != null ? c.Parent.Name : null,
                c.Products.Count,
                c.IsActive,
                c.CreatedAtUtc,
                c.UpdatedAtUtc))
            .FirstAsync(ct);
    }
}
