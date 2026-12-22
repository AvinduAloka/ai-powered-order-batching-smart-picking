using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xtrena.Api.Domain;

namespace Xtrena.Api.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.HasKey(x => x.Id);

        // FR-003: unique SKU.
        b.Property(x => x.Sku).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.Sku).IsUnique();

        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);

        // Solver inputs: decimal, never float.
        b.Property(x => x.WeightKg).HasPrecision(18, 3);
        b.Property(x => x.VolumeM3).HasPrecision(18, 6);
        b.Property(x => x.ReorderPoint).HasPrecision(18, 3);
        b.Property(x => x.ReorderQty).HasPrecision(18, 3);

        b.Property(x => x.CreatedBy).HasMaxLength(64);
        b.Property(x => x.UpdatedBy).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasOne(x => x.Category)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Supplier)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.CategoryId);
        b.HasIndex(x => x.SupplierId);
        b.HasIndex(x => x.IsActive);

        b.ToTable("Products", t =>
        {
            t.HasCheckConstraint("CK_Products_WeightKg", "[WeightKg] > 0");
            t.HasCheckConstraint("CK_Products_VolumeM3", "[VolumeM3] > 0");
            t.HasCheckConstraint("CK_Products_ReorderPoint", "[ReorderPoint] IS NULL OR [ReorderPoint] >= 0");
            t.HasCheckConstraint("CK_Products_ReorderQty", "[ReorderQty] IS NULL OR [ReorderQty] >= 0");
        });
    }
}
