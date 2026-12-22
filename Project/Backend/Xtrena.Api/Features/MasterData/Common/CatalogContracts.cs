using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Xtrena.Api.Features.MasterData.Common;

public interface IProductCatalog
{
    Task<ProductSnapshotDto?> FindAsync(int productId, CancellationToken ct);

    Task<IReadOnlyList<ProductSnapshotDto>> FindManyAsync(
        IReadOnlyCollection<int> productIds, CancellationToken ct);

    // M5 / FR-011 - resolve external order SKUs in one query.
    Task<IReadOnlyList<ProductSnapshotDto>> FindBySkusAsync(
        IReadOnlyCollection<string> skus, CancellationToken ct);
}

public interface ILocationCatalog
{
    Task<LocationNodeDto?> GetAsync(int locationId, CancellationToken ct);

    /// Only active, pickable BIN nodes are returned.
    Task<IReadOnlyList<LocationNodeDto>> GetPickNodesAsync(
        IReadOnlyCollection<int> locationIds, CancellationToken ct);

    /// M3 addition — every active pickable BIN in an active zone.
    /// The ranker needs the full candidate set, not just a known id list.
    Task<IReadOnlyList<LocationNodeDto>> GetAllPickNodesAsync(CancellationToken ct);

    Task<IReadOnlyList<CartCapacityDto>> GetCartCapacitiesAsync(
        IReadOnlyCollection<int> cartIds, CancellationToken ct);
}

public sealed record ProductSnapshotDto(
    int Id,
    string Sku,
    string Name,
    bool IsActive,
    bool IsHazmat,
    decimal WeightKg,
    decimal VolumeM3,
    decimal? ReorderPoint,
    int CategoryId,
    string CategoryName,
    int? SupplierId,
    string? SupplierName);

public sealed record LocationNodeDto(
    int Id,
    string Code,
    string Name,
    int Level,
    string Kind,
    decimal X,
    decimal Y,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxUnits,
    int ZoneId,
    string ZoneCode);

public sealed record CartCapacityDto(
    int Id,
    string Code,
    string Kind,
    string Status,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxLineItems,
    int MaxUnits);
