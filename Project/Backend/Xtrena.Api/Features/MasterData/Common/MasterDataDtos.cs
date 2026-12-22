using System;

namespace Xtrena.Api.Features.MasterData.Common;

public sealed record ProductWriteRequest(
    string Sku,
    string Name,
    string? Description,
    int CategoryId,
    int? SupplierId,
    decimal WeightKg,
    decimal VolumeM3,
    bool IsHazmat,
    decimal? ReorderPoint,
    decimal? ReorderQty,
    bool IsActive);

public sealed record ProductRow(
    int Id,
    string Sku,
    string Name,
    string? Description,
    int CategoryId,
    string CategoryName,
    int? SupplierId,
    string? SupplierName,
    decimal WeightKg,
    decimal VolumeM3,
    bool IsHazmat,
    decimal? ReorderPoint,
    decimal? ReorderQty,
    bool IsActive,
    string? RowVersion,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record ProductLookupRow(int Id, string Sku, string Name);

// ------------------------------------------------------------------
// Categories and suppliers (W-05)
// ------------------------------------------------------------------

public sealed record CategoryWriteRequest(
    string Code,
    string Name,
    int? ParentId,
    bool IsActive);

public sealed record CategoryRow(
    int Id,
    string Code,
    string Name,
    int? ParentId,
    string? ParentName,
    int ProductCount,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record SupplierWriteRequest(
    string Code,
    string Name,
    string? ContactEmail,
    bool IsActive);

public sealed record SupplierRow(
    int Id,
    string Code,
    string Name,
    string? ContactEmail,
    int ProductCount,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

// ------------------------------------------------------------------
// Zones and locations (W-06 / FR-004)
// ------------------------------------------------------------------

public sealed record ZoneWriteRequest(
    string Code,
    string Name,
    string? Description,
    bool IsActive);

public sealed record ZoneRow(
    int Id,
    string Code,
    string Name,
    string? Description,
    int LocationCount,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record LocationWriteRequest(
    string Code,
    string Name,
    int ZoneId,
    int? ParentId,
    string Kind,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxUnits,
    decimal X,
    decimal Y,
    bool IsActive);

public sealed record LocationRow(
    int Id,
    string Code,
    string Name,
    int Level,
    string Kind,
    int ZoneId,
    string ZoneCode,
    int? ParentId,
    string? ParentCode,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxUnits,
    decimal X,
    decimal Y,
    bool IsPickable,
    bool IsActive,
    string? RowVersion,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record LocationTreeNodeDto(
    string NodeId,
    int EntityId,
    string Source,
    int? ZoneId,
    int? ParentId,
    string Code,
    string Name,
    int Level,
    string Kind,
    string? Description,
    bool IsActive,
    bool IsPickable,
    decimal? MaxWeightKg,
    decimal? MaxVolumeM3,
    int? MaxUnits,
    decimal? X,
    decimal? Y,
    string? RowVersion,
    IReadOnlyList<LocationTreeNodeDto> Children);

public sealed record LocationTreeSummary(
    int ZoneCount,
    int AisleCount,
    int RackCount,
    int ShelfCount,
    int BinCount,
    int LocationCount,
    int ActiveLocationCount);

public sealed record LocationTreeResponse(
    IReadOnlyList<LocationTreeNodeDto> Zones,
    LocationTreeSummary Summary);

// ------------------------------------------------------------------
// Carts (W-07 / FR-015 limits)
// ------------------------------------------------------------------

public sealed record CartWriteRequest(
    string Code,
    string Kind,
    string Status,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxLineItems,
    int MaxUnits,
    bool IsActive);

public sealed record CartRow(
    int Id,
    string Code,
    string Kind,
    string Status,
    decimal MaxWeightKg,
    decimal MaxVolumeM3,
    int MaxLineItems,
    int MaxUnits,
    bool IsActive,
    string? RowVersion,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
