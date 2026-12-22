using System;
using System.Collections.Generic;
using Xtrena.Api.Features.MasterData.Common;

namespace Xtrena.UnitTests.M2;

public sealed class CartCapacityCheckerTests
{
    private readonly CartCapacityChecker _checker = new();

    private static CartCapacityDto Cart() => new(
        Id: 1,
        Code: "CART-01",
        Kind: "TOTE",
        Status: "AVAILABLE",
        MaxWeightKg: 25m,
        MaxVolumeM3: 0.5m,
        MaxLineItems: 3,
        MaxUnits: 20);

    private static CartLineLoad Line(int productId, decimal quantity) =>
        new(productId, quantity, WeightKg: 2m, VolumeM3: 0.01m);

    [Fact]
    public void EmptyCart_Fits()
    {
        var result = _checker.Check(Cart(), Array.Empty<CartLineLoad>());

        Assert.True(result.Fits);
        Assert.Empty(result.Violations);
        Assert.Equal(0m, result.TotalWeightKg);
    }

    [Fact]
    public void WithInLimits_Fits()
    {
        var lines = new List<CartLineLoad> { Line(1, 5), Line(2, 5) };

        var result = _checker.Check(Cart(), lines);

        Assert.True(result.Fits);
        Assert.Equal(20m, result.TotalWeightKg);
        Assert.Equal(10m, result.TotalUnits);
        Assert.Equal(2, result.DistinctLineItems);
    }

    [Fact]
    public void OverWeight_IsRejected()
    {
        var lines = new List<CartLineLoad> { Line(1, 13) }; // 26 kg > 25 kg

        var result = _checker.Check(Cart(), lines);

        Assert.False(result.Fits);
        Assert.Contains(result.Violations, v => v.Contains("Weight", StringComparison.Ordinal));
    }

    [Fact]
    public void OverVolume_IsRejected()
    {
        var lines = new List<CartLineLoad>
        {
            new(1, 60, WeightKg: 0.1m, VolumeM3: 0.01m), // 0.6 m3 > 0.5 m3
        };

        var result = _checker.Check(Cart(), lines);

        Assert.False(result.Fits);
        Assert.Contains(result.Violations, v => v.Contains("Volume", StringComparison.Ordinal));
    }

    [Fact]
    public void TooManyLineItems_IsRejected()
    {
        var lines = new List<CartLineLoad>
        {
            Line(1, 1), Line(2, 1), Line(3, 1), Line(4, 1),
        };

        var result = _checker.Check(Cart(), lines);

        Assert.False(result.Fits);
        Assert.Contains(result.Violations, v => v.Contains("Line items", StringComparison.Ordinal));
    }

    [Fact]
    public void TooManyUnits_IsRejected()
    {
        var lines = new List<CartLineLoad> { Line(1, 21) };

        var result = _checker.Check(Cart(), lines);

        Assert.False(result.Fits);
        Assert.Contains(result.Violations, v => v.Contains("Total units", StringComparison.Ordinal));
    }

    [Fact]
    public void RoundingArtefact_DoesNotSplit()
    {
        // 6.2502 x 2 kg = 12.5004 kg, only 0.0004 kg over the 12.5 kg limit.
        var lines = new List<CartLineLoad>
        {
            new(1, 6.2502m, WeightKg: 2m, VolumeM3: 0.01m),
        };

        var result = _checker.Check(Cart() with { MaxWeightKg = 12.5m }, lines);

        Assert.True(result.Fits);
    }
}
