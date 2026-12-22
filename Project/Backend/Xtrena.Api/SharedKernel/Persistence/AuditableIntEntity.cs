using System;

namespace Xtrena.Api.SharedKernel.Persistence;

public abstract class AuditableIntEntity
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc {get; set;} = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc {get; set;}
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }

    //SQL Server rowversion. Used by optional If-Match checks.
    public byte[] RowVersion { get; set; } = [];
}
