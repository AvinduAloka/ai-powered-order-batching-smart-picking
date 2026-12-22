using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Supplier : AuditableIntEntity
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? ContactEmail { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Product> Products { get; set; } = [];

}
