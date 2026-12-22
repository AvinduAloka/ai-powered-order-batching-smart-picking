using System;
using System.Collections.Generic;
using System.Linq;
using Xtrena.Api.Domain;
using Xtrena.Api.Domain.Constants;

namespace Xtrena.Api.Features.MasterData.Common;

public static class LocationTreeBuilder
{
    public static LocationTreeResponse Build(
        IReadOnlyList<Zone> zones,
        IReadOnlyList<Location> locations,
        bool includeInactive = true)
    {
        var filteredZones = includeInactive
            ? zones
            : zones.Where(z => z.IsActive).ToList();

        var filteredLocations = includeInactive
            ? locations
            : locations.Where(l => l.IsActive).ToList();

        // Children are grouped by ParentId. AISLE rows have no parent location,
        // so they are grouped by ZoneId separately.
        var byParent = filteredLocations
            .Where(l => l.ParentId is not null)
            .GroupBy(l => l.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.Code).ToList());

        var zoneRoots = filteredLocations
            .Where(l => l.ParentId is null)
            .GroupBy(l => l.ZoneId)
            .ToDictionary(g => g.Key, g => g.OrderBy(l => l.Code).ToList());

        var roots = filteredZones
            .OrderBy(z => z.Code)
            .Select(z => new LocationTreeNodeDto(
                NodeId: $"Z:{z.Id}",
                EntityId: z.Id,
                Source: "ZONE",
                ZoneId: z.Id,
                ParentId: null,
                Code: z.Code,
                Name: z.Name,
                Level: 1,
                Kind: "ZONE",
                Description: z.Description,
                IsActive: z.IsActive,
                IsPickable: false,
                MaxWeightKg: null,
                MaxVolumeM3: null,
                MaxUnits: null,
                X: null,
                Y: null,
                RowVersion: null,
                Children: zoneRoots.TryGetValue(z.Id, out var children)
                    ? children.Select(c => BuildNode(c, byParent)).ToList()
                    : []))
            .ToList();

        var summary = new LocationTreeSummary(
            ZoneCount: filteredZones.Count,
            AisleCount: filteredLocations.Count(l => l.Kind == LocationKinds.Aisle),
            RackCount: filteredLocations.Count(l => l.Kind == LocationKinds.Rack),
            ShelfCount: filteredLocations.Count(l => l.Kind == LocationKinds.Shelf),
            BinCount: filteredLocations.Count(l => l.Kind == LocationKinds.Bin),
            LocationCount: filteredLocations.Count,
            ActiveLocationCount: filteredLocations.Count(l => l.IsActive));

        return new LocationTreeResponse(roots, summary);
    }

    private static LocationTreeNodeDto BuildNode(
        Location location,
        IReadOnlyDictionary<int, List<Location>> byParent)
    {
        var children = byParent.TryGetValue(location.Id, out var list)
            ? list.Select(c => BuildNode(c, byParent)).ToList()
            : [];

        return new LocationTreeNodeDto(
            NodeId: $"L:{location.Id}",
            EntityId: location.Id,
            Source: "LOCATION",
            ZoneId: location.ZoneId,
            ParentId: location.ParentId,
            Code: location.Code,
            Name: location.Name,
            Level: location.Level,
            Kind: location.Kind,
            Description: null,
            IsActive: location.IsActive,
            IsPickable: location.IsPickable,
            MaxWeightKg: location.MaxWeightKg,
            MaxVolumeM3: location.MaxVolumeM3,
            MaxUnits: location.MaxUnits,
            X: location.X,
            Y: location.Y,
            RowVersion: location.RowVersion.Length == 0
                ? null
                : Convert.ToBase64String(location.RowVersion),
            Children: children);
    }
}
