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

  /// <summary>A four-point sparkle centred at (12, 12): fill it.</summary>
  public const string Sparkle = "M12 1l2.2 8.8L23 12l-8.8 2.2L12 23l-2.2-8.8L1 12l8.8-2.2z";

  /// <summary>A Santa hat in a 32 × 28 box, the brim along the bottom and the bobble on the right: its red body.</summary>
  public const string HatBody = "M4 21C6 11 12 4 20 4c5 0 8 4 9 9-2-2-4-3-6-2-1 3-1 7-1 10z";

  /// <summary>
  /// A small Latin cross in a 12 × 16 box, stroked. Still and quiet: it is never animated and never sits on game
  /// information.
  /// </summary>
  public const string Cross = "M6 1.2V14.8M2.2 5.4H9.8";

  /// <summary>
  /// The nativity in outline, a 64 × 48 box, stroked: the star over the stable, its roof and posts, Mary kneeling on the
  /// left, the manger with the Child in the middle, Joseph standing with his staff on the right.
  /// </summary>
  public static readonly string[] Nativity =
  [
    "M32 1.5l1 3.5 3.5 1-3.5 1-1 3.5-1-3.5-3.5-1 3.5-1z",                     // the star
    "M5 25L32 12.5 59 25M11 22.2V46M53 22.2V46M3 46H61",                          // the stable
    "M15 46C15 39 16.2 33.4 19 31.2 21.6 33 22.6 37.6 23 41.5L25.5 46",            // Mary's robe, kneeling
    "M16.6 31.2C16.8 26.6 21.4 26.6 21.6 31.2",                                    // her veil
    "M25 37.5H39L36.6 42H27.4ZM27.4 42L25.6 46M36.6 42L38.4 46",                  // the manger
    "M28.4 37.5C28.8 34.2 35.2 34.2 35.6 37.5M30.4 34.6A1.7 1.7 0 1 1 30.41 34.6", // the Child, swaddled
    "M41.5 46L43.4 29.6C44.6 28.4 46.4 28.4 47.6 29.6L49.5 46M45.5 25.6A2.3 2.3 0 1 1 45.51 25.6", // Joseph
    "M52 46V21.5C52 18.6 55.6 18.6 55.6 21",                                       // his staff
  ];

  /// <summary>A wise man on his camel, facing right, in a 60 × 52 box (the crown at the top, the feet on y = 50).</summary>
  public const string WiseMan =
    "M8 27C9 22 14 12 21 12 26 12 28 20 33 22 37 23 40 16 43 11 44 9 47 8 50 9L54 11C55 12 54 13 52 13H49C47 17 46 23 42 29L41 32 42 50H39.5L38 35H35L36 50H33.5L31.5 34H18L19 50H16.5L14 35 13 50H10.5L10 33C8.5 31 7.5 29 8 27Z" +
    "M17.5 13C17.5 8 18.5 5.6 21 5.6S24.5 8 24.5 13ZM21 5.2A2.2 2.2 0 1 1 21.01 5.2ZM18.8 1.6L19.5-.6 20.3.6 21-1 21.7.6 22.5-.6 23.2 1.6Z";

  /// <summary>
  /// The star the wise men follow: four long rays (the lowest the longest) and four short ones between, centred at
  /// (12, 12) in a 24 × 32 box.
  /// </summary>
  public const string GuidingStar =
    "M12 0L13 10.2 16.2 7.8 13.8 11 24 12 13.8 13 16.2 16.2 13 13.8 12 32 11 13.8 7.8 16.2 10.2 13 0 12 10.2 11 7.8 7.8 11 10.2Z";
}
