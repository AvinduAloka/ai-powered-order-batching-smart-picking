using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xtrena.Api.Domain;

namespace Xtrena.Api.Persistence.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> b)
    {
        b.HasKey(x => x.Id);

        b.Property(x => x.Code).HasMaxLength(32).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();

        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();

        // FR-015: cart limits are solver inputs, so decimal and positive.
        b.Property(x => x.MaxWeightKg).HasPrecision(18, 3);
        b.Property(x => x.MaxVolumeM3).HasPrecision(18, 6);

        b.Property(x => x.CreatedBy).HasMaxLength(64);
        b.Property(x => x.UpdatedBy).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => x.Status);
        b.HasIndex(x => x.IsActive);

        b.ToTable("Carts", t =>
        {
            t.HasCheckConstraint("CK_Carts_MaxWeightKg", "[MaxWeightKg] > 0");
            t.HasCheckConstraint("CK_Carts_MaxVolumeM3", "[MaxVolumeM3] > 0");
            t.HasCheckConstraint("CK_Carts_MaxLineItems", "[MaxLineItems] > 0");
            t.HasCheckConstraint("CK_Carts_MaxUnits", "[MaxUnits] > 0");
            t.HasCheckConstraint("CK_Carts_Kind",
                "[Kind] IN ('TOTE', 'SHELF', 'PALLET')");
            t.HasCheckConstraint("CK_Carts_Status",
                "[Status] IN ('AVAILABLE', 'ASSIGNED', 'FAULTY')");
        });
    }
}