namespace Hoss.Ui.Components;

/// <summary>The season's shapes, drawn in one place (a 24-unit box), coloured by the season's tokens.</summary>
public static class SeasonArt
{
  /// <summary>A six-armed snowflake with a pair of branches on each arm, centred at (12, 12): stroke it.</summary>
  public const string Snowflake =
    "M12 12L12.0 2.0M12.0 5.8L9.9 3.3M12.0 5.8L14.1 3.3M12 12L3.3 7.0M6.6 8.9L3.5 9.5M6.6 8.9L5.5 5.9M12 12L3.3 17.0" +
    "M6.6 15.1L5.5 18.1M6.6 15.1L3.5 14.5M12 12L12.0 22.0M12.0 18.2L14.1 20.7M12.0 18.2L9.9 20.7M12 12L20.7 17.0" +
    "M17.4 15.1L20.5 14.5M17.4 15.1L18.5 18.1M12 12L20.7 7.0M17.4 8.9L18.5 5.9M17.4 8.9L20.5 9.5";

  /// <summary>A five-pointed star centred at (12, 12).</summary>
  public const string Star = "M12 2.5l2.7 6.1 6.6.6-5 4.4 1.5 6.5L12 16.7l-5.8 3.4 1.5-6.5-5-4.4 6.6-.6z";

  /// <summary>One holly leaf, its stem at (0, 0), pointing right, 22 long.</summary>
  public const string HollyLeaf =
    "M0 0C3-3.4 5.6-2.2 7.3-5.4 8.1-2.9 10.6-2.6 12.4-5.1 13.1-2.4 15.8-1.7 18-4 18.3-1.6 20.2-.4 22 0 20.2.4 18.3 1.6 18 4 " +
    "15.8 1.7 13.1 2.4 12.4 5.1 10.6 2.6 8.1 2.9 7.3 5.4 5.6 2.2 3 3.4 0 0z";

  // Deck the Table: stubs so the tests compile (red); the next commit draws them.
  public const string Cross = "";
  public static readonly string[] Nativity = [];
}
