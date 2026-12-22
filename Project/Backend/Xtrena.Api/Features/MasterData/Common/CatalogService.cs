using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xtrena.Api.Persistence;


namespace Xtrena.Api.Features.MasterData.Common;

public class CatalogService(XtrenaDbContext db) : IProductCatalog, ILocationCatalog
{
    public async Task<ProductSnapshotDto?> FindAsync(int productId, CancellationToken ct) =>
        await db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .Select(p => new ProductSnapshotDto(
                p.Id,
                p.Sku,
                p.Name,
                p.IsActive,
                p.IsHazmat,
                p.WeightKg,
                p.VolumeM3,
                p.ReorderPoint,
                p.CategoryId,
                p.Category.Name,
                p.SupplierId,
                p.Supplier != null ? p.Supplier.Name : null))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<ProductSnapshotDto>> FindManyAsync(
        IReadOnlyCollection<int> productIds, CancellationToken ct) =>
        await db.Products.AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .Select(p => new ProductSnapshotDto(
                p.Id,
                p.Sku,
                p.Name,
                p.IsActive,
                p.IsHazmat,
                p.WeightKg,
                p.VolumeM3,
                p.ReorderPoint,
                p.CategoryId,
                p.Category.Name,
                p.SupplierId,
                p.Supplier != null ? p.Supplier.Name : null))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProductSnapshotDto>> FindBySkusAsync(
    IReadOnlyCollection<string> skus, CancellationToken ct)
    {
        if (skus.Count == 0)
            return [];

        var wanted = skus
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (wanted.Count == 0)
            return [];

        return await db.Products.AsNoTracking()
            .Where(p => wanted.Contains(p.Sku))
            .Select(p => new ProductSnapshotDto(
                p.Id,
                p.Sku,
                p.Name,
                p.IsActive,
                p.IsHazmat,
                p.WeightKg,
                p.VolumeM3,
                p.ReorderPoint,
                p.CategoryId,
                p.Category.Name,
                p.SupplierId,
                p.Supplier != null ? p.Supplier.Name : null))
            .ToListAsync(ct);
    }

    public async Task<LocationNodeDto?> GetAsync(int locationId, CancellationToken ct) =>
        await db.Locations.AsNoTracking()
            .Where(l => l.Id == locationId)
            .Select(l => new LocationNodeDto(
                l.Id,
                l.Code,
                l.Name,
                l.Level,
                l.Kind,
                l.X,
                l.Y,
                l.MaxWeightKg,
                l.MaxVolumeM3,
                l.MaxUnits,
                l.ZoneId,
                l.Zone.Code))
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<LocationNodeDto>> GetPickNodesAsync(
        IReadOnlyCollection<int> locationIds, CancellationToken ct) =>
        await db.Locations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id) && l.IsPickable && l.IsActive)
            .Select(l => new LocationNodeDto(
                l.Id,
                l.Code,
                l.Name,
                l.Level,
                l.Kind,
                l.X,
                l.Y,
                l.MaxWeightKg,
                l.MaxVolumeM3,
                l.MaxUnits,
                l.ZoneId,
                l.Zone.Code))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<LocationNodeDto>> GetAllPickNodesAsync(
        CancellationToken ct) =>
        await db.Locations.AsNoTracking()
            .Where(l => l.IsPickable && l.IsActive && l.Zone.IsActive)
            .OrderBy(l => l.Code)
            .Select(l => new LocationNodeDto(
                l.Id,
                l.Code,
                l.Name,
                l.Level,
                l.Kind,
                l.X,
                l.Y,
                l.MaxWeightKg,
                l.MaxVolumeM3,
                l.MaxUnits,
                l.ZoneId,
                l.Zone.Code))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CartCapacityDto>> GetCartCapacitiesAsync(
        IReadOnlyCollection<int> cartIds, CancellationToken ct) =>
        await db.Carts.AsNoTracking()
            .Where(c => cartIds.Contains(c.Id) && c.IsActive)
            .Select(c => new CartCapacityDto(
                c.Id,
                c.Code,
                c.Kind,
                c.Status,
                c.MaxWeightKg,
                c.MaxVolumeM3,
                c.MaxLineItems,
                c.MaxUnits))
            .ToListAsync(ct);
}
