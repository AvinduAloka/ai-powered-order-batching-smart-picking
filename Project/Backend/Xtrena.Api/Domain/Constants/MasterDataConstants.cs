using System;

namespace Xtrena.Api.Domain.Constants;

public static class LocationKinds
{
    public const string Aisle = "AISLE";
    public const string Rack = "RACK";
    public const string Shelf = "SHELF";
    public const string Bin = "BIN";

    public static readonly IReadOnlyList<string> All = [Aisle, Rack, Shelf, Bin];

    public static int LevelOf(string? kind) => kind switch
    {
        Aisle => 2,
        Rack => 3,
        Shelf => 4,
        Bin => 5,
        _ => 0,
    };

    public static string? ParentKindOf(string? kind) => kind switch
    {
        Rack => Aisle,
        Shelf => Rack,
        Bin => Shelf,
        _ => null, // An AISLE has no parent Location; its parent is the Zone.
    };

    /// Only a BIN is a pick face for the M6 solver.
    public static bool IsPickable(string? kind) => kind == Bin;
}

public static class CartKinds
{
    public const string Tote = "TOTE";
    public const string Shelf = "SHELF";
    public const string Pallet = "PALLET";

    public static readonly IReadOnlyList<string> All = [Tote, Shelf, Pallet];
}

public static class CartStatuses
{
    public const string Available = "AVAILABLE";
    public const string Assigned = "ASSIGNED";
    public const string Faulty = "FAULTY";

    public static readonly IReadOnlyList<string> All = [Available, Assigned, Faulty];
}
