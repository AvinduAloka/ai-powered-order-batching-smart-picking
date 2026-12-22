using System;
using Xtrena.Api.SharedKernel.Persistence;

namespace Xtrena.Api.Domain;

public sealed class Category : AuditableIntEntity
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;

    public int? ParentId { get; set; }
    public Category? Parent { get; set; }
    public ICollection<Category> Children { get; set; } = [];

    public bool IsActive { get; set; } = true;

    public ICollection<Product> Products { get; set; } = [];
}
