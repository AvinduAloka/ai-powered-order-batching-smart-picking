using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Xtrena.Api.Domain;

namespace Xtrena.Api.Persistence.Configurations;

public class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> b)
    {
        b.HasKey(x => x.Id);

        // FR-004: unique location code.
        b.Property(x => x.Code).HasMaxLength(64).IsRequired();
        b.HasIndex(x => x.Code).IsUnique();

        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();

        b.Property(x => x.MaxWeightKg).HasPrecision(18, 3);
        b.Property(x => x.MaxVolumeM3).HasPrecision(18, 6);
        b.Property(x => x.X).HasPrecision(9, 3);
        b.Property(x => x.Y).HasPrecision(9, 3);

        b.Property(x => x.CreatedBy).HasMaxLength(64);
        b.Property(x => x.UpdatedBy).HasMaxLength(64);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasOne(x => x.Parent)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasOne(x => x.Zone)
            .WithMany(x => x.Locations)
            .HasForeignKey(x => x.ZoneId)
            .OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => x.ParentId);
        b.HasIndex(x => x.ZoneId);
        b.HasIndex(x => new { x.Kind, x.IsPickable });
        b.HasIndex(x => x.IsActive);

        b.ToTable("Locations", t =>
        {
            t.HasCheckConstraint("CK_Locations_Level", "[Level] BETWEEN 2 AND 5");
            t.HasCheckConstraint("CK_Locations_Kind",
                "[Kind] IN ('AISLE', 'RACK', 'SHELF', 'BIN')");
            t.HasCheckConstraint("CK_Locations_MaxWeightKg", "[MaxWeightKg] > 0");
            t.HasCheckConstraint("CK_Locations_MaxVolumeM3", "[MaxVolumeM3] > 0");
            t.HasCheckConstraint("CK_Locations_MaxUnits", "[MaxUnits] > 0");
        });
    }
}
