using System;
using Xtrena.Api.Features.MasterData.Common;

namespace Xtrena.UnitTests.M2;

public sealed class MasterDataValidationTests
{
    private static ProductWriteRequest ValidProduct() => new(
        Sku: "SKU-001",
        Name: "Test product",
        Description: null,
        CategoryId: 1,
        SupplierId: null,
        WeightKg: 1.5m,
        VolumeM3: 0.01m,
        IsHazmat: false,
        ReorderPoint: null,
        ReorderQty: null,
        IsActive: true);

    private static LocationWriteRequest ValidLocation() => new(
        Code: "A-01",
        Name: "Aisle 1",
        ZoneId: 1,
        ParentId: null,
        Kind: "AISLE",
        MaxWeightKg: 100m,
        MaxVolumeM3: 2m,
        MaxUnits: 50,
        X: 0m,
        Y: 0m,
        IsActive: true);

    [Fact]
    public void ValidProduct_HasNoErrors()
    {
        Assert.Empty(MasterDataValidation.ValidateProduct(ValidProduct()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Product_ZeroOrNegativeWeight_IsRejected(decimal weightKg)
    {
        var errors = MasterDataValidation.ValidateProduct(
            ValidProduct() with { WeightKg = weightKg });

        Assert.Contains(errors, e => e.Contains("WeightKg", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.5)]
    public void Product_ZeroOrNegativeVolume_IsRejected(decimal volumeM3)
    {
        var errors = MasterDataValidation.ValidateProduct(
            ValidProduct() with { VolumeM3 = volumeM3 });

        Assert.Contains(errors, e => e.Contains("VolumeM3", StringComparison.Ordinal));
    }

    [Fact]
    public void Product_MissingSku_IsRejected()
    {
        var errors = MasterDataValidation.ValidateProduct(
            ValidProduct() with { Sku = "   " });

        Assert.Contains(errors, e => e.Contains("SKU", StringComparison.Ordinal));
    }

    [Fact]
    public void Location_ValidAisle_HasNoErrors()
    {
        Assert.Empty(MasterDataValidation.ValidateLocation(ValidLocation()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Location_ZeroOrNegativeCapacity_IsRejected(decimal capacity)
    {
        var errors = MasterDataValidation.ValidateLocation(
            ValidLocation() with { MaxWeightKg = capacity });

        Assert.Contains(errors, e => e.Contains("MaxWeightKg", StringComparison.Ordinal));
    }

    [Fact]
    public void Location_ZeroUnitCapacity_IsRejected()
    {
        var errors = MasterDataValidation.ValidateLocation(
            ValidLocation() with { MaxUnits = 0 });

        Assert.Contains(errors, e => e.Contains("MaxUnits", StringComparison.Ordinal));
    }

    [Fact]
    public void Location_AisleWithParent_IsRejected()
    {
        var errors = MasterDataValidation.ValidateLocation(
            ValidLocation() with { ParentId = 7 });

        Assert.Contains(errors, e => e.Contains("AISLE", StringComparison.Ordinal));
    }

    [Fact]
    public void Location_RackWithoutParent_IsRejected()
    {
        var errors = MasterDataValidation.ValidateLocation(
            ValidLocation() with { Kind = "RACK", ParentId = null });

        Assert.Contains(errors, e => e.Contains("ParentId", StringComparison.Ordinal));
    }

    [Fact]
    public void Location_UnknownKind_IsRejected()
    {
        var errors = MasterDataValidation.ValidateLocation(
            ValidLocation() with { Kind = "BAY" });

        Assert.Contains(errors, e => e.Contains("Kind", StringComparison.Ordinal));
    }

    [Fact]
    public void Codes_AreTrimmedAndUppercased()
    {
        Assert.Equal("SKU-001", MasterDataValidation.NormaliseCode("  sku-001 "));
        Assert.Null(MasterDataValidation.NormaliseText("   "));
    }
}
