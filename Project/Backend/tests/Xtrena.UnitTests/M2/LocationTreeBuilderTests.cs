using System;
using System.Collections.Generic;
using Xtrena.Api.Domain;
using Xtrena.Api.Features.MasterData.Common;

namespace Xtrena.UnitTests.M2;

public sealed class LocationTreeBuilderTests
{
    private static Zone Zone(int id = 1) => new()
    {
        Id = id,
        Code = "Z1",
        Name = "Zone 1",
        IsActive = true,
    };

    private static Location Node(
        int id, string kind, int level, int zoneId, int? parentId, string code)
        => new()
        {
            Id = id,
            Code = code,
            Name = code,
            Kind = kind,
            Level = level,
            ZoneId = zoneId,
            ParentId = parentId,
            MaxWeightKg = 10m,
            MaxVolumeM3 = 1m,
            MaxUnits = 10,
            IsPickable = kind == "BIN",
            IsActive = true,
        };

    [Fact]
    public void Build_NestsZoneAisleRackShelfBin()
    {
        var zone = Zone();
        var aisle = Node(10, "AISLE", 2, zone.Id, null, "A-01");
        var rack = Node(20, "RACK", 3, zone.Id, aisle.Id, "A-01-R1");
        var shelf = Node(30, "SHELF", 4, zone.Id, rack.Id, "A-01-R1-S1");
        var bin = Node(40, "BIN", 5, zone.Id, shelf.Id, "A-01-R1-S1-B1");

        var tree = LocationTreeBuilder.Build(
            new[] { zone },
            new[] { aisle, rack, shelf, bin });

        var zoneNode = Assert.Single(tree.Zones);
        var aisleNode = Assert.Single(zoneNode.Children);
        var rackNode = Assert.Single(aisleNode.Children);
        var shelfNode = Assert.Single(rackNode.Children);
        var binNode = Assert.Single(shelfNode.Children);

        Assert.Equal("Z:1", zoneNode.NodeId);
        Assert.Equal("L:40", binNode.NodeId);
        Assert.True(binNode.IsPickable);
        Assert.Equal(5, binNode.Level);
    }

    [Fact]
    public void Build_CountsEveryLevel()
    {
        var zone = Zone();
        var nodes = new List<Location>
        {
            Node(10, "AISLE", 2, zone.Id, null, "A-01"),
            Node(11, "AISLE", 2, zone.Id, null, "A-02"),
            Node(20, "RACK", 3, zone.Id, 10, "A-01-R1"),
            Node(30, "SHELF", 4, zone.Id, 20, "A-01-R1-S1"),
            Node(40, "BIN", 5, zone.Id, 30, "A-01-R1-S1-B1"),
            Node(41, "BIN", 5, zone.Id, 30, "A-01-R1-S1-B2"),
        };

        var tree = LocationTreeBuilder.Build(new[] { zone }, nodes);

        Assert.Equal(1, tree.Summary.ZoneCount);
        Assert.Equal(2, tree.Summary.AisleCount);
        Assert.Equal(1, tree.Summary.RackCount);
        Assert.Equal(1, tree.Summary.ShelfCount);
        Assert.Equal(2, tree.Summary.BinCount);
        Assert.Equal(6, tree.Summary.LocationCount);
        Assert.Equal(6, tree.Summary.ActiveLocationCount);
    }

    [Fact]
    public void Build_CanHideInactiveNodes()
    {
        var zone = Zone();
        var active = Node(10, "AISLE", 2, zone.Id, null, "A-01");
        var inactive = Node(11, "AISLE", 2, zone.Id, null, "A-02");
        inactive.IsActive = false;

        var tree = LocationTreeBuilder.Build(
            new[] { zone }, new[] { active, inactive }, includeInactive: false);

        var zoneNode = Assert.Single(tree.Zones);
        Assert.Single(zoneNode.Children);
        Assert.Equal(1, tree.Summary.ActiveLocationCount);
    }
}
