using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Product : AuditableIntEntity
{
    /// FR-003: unique. Enforced by a unique index and a 409 check.
    public string Sku { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    /// FR-003 / FR-015 solver input. decimal, never float.
    public decimal WeightKg { get; set; }
    public decimal VolumeM3 { get; set; }

    public bool IsHazmat { get; set; }

    /// M4 reorder trigger; optional in M2.
    public decimal? ReorderPoint { get; set; }
    public decimal? ReorderQty { get; set; }

    public bool IsActive { get; set; } = true;
}
