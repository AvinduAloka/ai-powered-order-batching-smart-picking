using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Cart : AuditableIntEntity
{
    public string Code { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public string Status { get; set; } = null!;

    /// FR-015 limits. All four must be greater than zero.
    public decimal MaxWeightKg { get; set; }
    public decimal MaxVolumeM3 { get; set; }
    public int MaxLineItems { get; set; }
    public int MaxUnits { get; set; }

    public bool IsActive { get; set; } = true;
}
