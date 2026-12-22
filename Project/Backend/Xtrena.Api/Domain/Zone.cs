using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Zone : AuditableIntEntity
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Location> Locations { get; set; } = [];
}
