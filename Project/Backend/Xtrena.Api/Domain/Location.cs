using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Location : AuditableIntEntity
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;

    /// 2 = AISLE, 3 = RACK, 4 = SHELF, 5 = BIN.
    public int Level { get; set; }
    public string Kind { get; set; } = null!;

    public int ZoneId { get; set; }
    public Zone Zone { get; set; } = null!;

    public int? ParentId { get; set; }
    public Location? Parent { get; set; }
    public ICollection<Location> Children { get; set; } = [];

    /// FR-004: every capacity must be greater than zero.
    public decimal MaxWeightKg { get; set; }
    public decimal MaxVolumeM3 { get; set; }
    public int MaxUnits { get; set; }

    /// M6 solver coordinates in metres from the warehouse origin.
    public decimal X { get; set; }
    public decimal Y { get; set; }

    /// True only for BIN rows; M6 picks from BIN locations.
    public bool IsPickable { get; set; }
    public bool IsActive { get; set; } = true;
}
