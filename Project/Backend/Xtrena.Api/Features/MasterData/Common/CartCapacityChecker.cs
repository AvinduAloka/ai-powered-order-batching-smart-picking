using System;
using System.Collections.Generic;
using System.Linq;

namespace Xtrena.Api.Features.MasterData.Common;

public interface ICartCapacityChecker
{
    /// <summary>
    /// Returns every FR-015 violation instead of trimming lines silently.
    /// M6 uses this to decide whether a batch must be split.
    /// </summary>
    CartCapacityResult Check(CartCapacityDto cart, IReadOnlyList<CartLineLoad> lines);
}

public sealed record CartLineLoad(
    int ProductId,
    decimal Quantity,
    decimal WeightKg,
    decimal VolumeM3);

public sealed record CartCapacityResult(
    bool Fits,
    decimal TotalWeightKg,
    decimal TotalVolumeM3,
    int DistinctLineItems,
    decimal TotalUnits,
    decimal WeightUtilisationPercent,
    decimal VolumeUtilisationPercent,
    IReadOnlyList<string> Violations);

public sealed class CartCapacityChecker : ICartCapacityChecker
{
    // A 0.001 rounding artefact must not force a split.
    private const decimal Epsilon = 0.001m;

    public CartCapacityResult Check(CartCapacityDto cart, IReadOnlyList<CartLineLoad> lines)
    {
        var weight = lines.Sum(l => l.WeightKg * l.Quantity);
        var volume = lines.Sum(l => l.VolumeM3 * l.Quantity);
        var distinctLineItems = lines.Select(l => l.ProductId).Distinct().Count();
        var totalUnits = lines.Sum(l => l.Quantity);

        var violations = new List<string>();

        if (weight > cart.MaxWeightKg + Epsilon)
            violations.Add(
                $"Weight {weight:0.###} kg exceeds cart max {cart.MaxWeightKg:0.###} kg.");

        if (volume > cart.MaxVolumeM3 + Epsilon)
            violations.Add(
                $"Volume {volume:0.######} m3 exceeds cart max {cart.MaxVolumeM3:0.######} m3.");

        if (distinctLineItems > cart.MaxLineItems)
            violations.Add(
                $"Line items {distinctLineItems} exceeds cart max {cart.MaxLineItems}.");

        if (totalUnits > cart.MaxUnits)
            violations.Add(
                $"Total units {totalUnits:0.###} exceeds cart max {cart.MaxUnits}.");

        return new CartCapacityResult(
            violations.Count == 0,
            weight,
            volume,
            distinctLineItems,
            totalUnits,
            Percent(weight, cart.MaxWeightKg),
            Percent(volume, cart.MaxVolumeM3),
            violations);
    }

    private static decimal Percent(decimal part, decimal whole) =>
        whole <= 0m ? 0m : Math.Round(part / whole * 100m, 2);
}
