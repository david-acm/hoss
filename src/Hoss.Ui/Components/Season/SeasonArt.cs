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

  /// <summary>
  /// A wise man on his camel, in parts so the walk can move them (WiseMen): a 100 × 100 box, facing right, the hooves on
  /// y = 97. Each leg hangs from its hip at (0, 0): the thigh to the knee at (0, 22), the shin from the knee down. The
  /// rider sits on the hump at about (47, 29).
  /// </summary>
  public static class Caravan
  {
    /// <summary>The camel's body and hump.</summary>
    public const string Body =
      "M22 51C21 45 25 40.5 31 39.6 35 39 37 31 45 29.2 52.5 27.8 57 34.6 61 38.2 66 39.2 71 40 73.6 44 76 48.6 74.4 56.4 " +
      "68.4 59.6 60 62 41 62.4 31 60.4 25.4 59.2 22.4 56 22 51Z";

    /// <summary>The neck and head, nodding from the shoulder at about (70, 45).</summary>
    public const string Neck =
      "M69 40.4C74.4 40.4 78.4 45.6 82.4 45.4 85.4 45.2 85.4 37 85 31.4L84.4 27.4C84.2 24.2 86.8 21.8 89.8 21.8L95.8 22.6" +
      "C97.8 23 98.6 25.4 97.2 26.6L92.6 28.2C91.4 28.8 90.8 30.6 90.8 33.4 91.2 43.6 90.2 51.4 84.6 53.6 78.4 55.6 72.6 " +
      "52.6 68 50.4ZM88.2 22.4L87.6 19 90 21.6Z";

    /// <summary>The tail, swishing from (23, 46).</summary>
    public const string Tail = "M23 45C19.5 47 18.6 52 19.2 57.5L20.8 57.4C20.8 52.6 21.8 49.4 24.4 47.6Z";

    /// <summary>A hind thigh, from the hip (reaching up into the body) to the knee.</summary>
    public const string HindThigh = "M-4.6-6C-4.8 5-2.6 14-2.1 22H2.1C2.6 14 4.8 5 4.6-6Z";

    /// <summary>A fore thigh, a little slimmer.</summary>
    public const string ForeThigh = "M-4-6C-4.2 5-2.4 14-2 22H2C2.4 14 4.2 5 4-6Z";

    /// <summary>A shin, from the knee (0, 0) to the padded hoof.</summary>
    public const string Shin = "M-2.2 0A2.2 2.2 0 0 1 2.2 0L1.4 15.2C2.4 15.8 3.6 16.8 3.8 18.4H-2.6C-2.8 17-2.2 15.8-1.5 15.2Z";

    /// <summary>The rider's cloak, trailing behind his shoulders.</summary>
    public const string Cape = "M44.2 12.6C40.4 15.6 37.4 21.6 35.6 29.8 38.2 31 40.6 30.6 42.4 29.6Z";

    /// <summary>The rider: body, neck and head.</summary>
    public const string Rider =
      "M41.2 29C41.4 22.4 42.2 17 43.6 13.4 44.6 12.2 50.4 12.2 51.4 13.4 52.8 17 53.6 22.4 53.8 29Z" +
      "M46.4 12.8H48.6V9.6H46.4ZM47.5 3.6A3.2 3.2 0 1 1 47.49 3.6Z";

    /// <summary>The robe draped over the camel's side, swinging from the seat.</summary>
    public const string Robe =
      "M40.4 27H54.2C56.2 37 58 50 58.2 66 54.8 64.2 52.2 67 48.6 66 45.2 65 42.8 67.4 38.8 65.8 38.2 52 38.8 38 40.4 27Z";

    /// <summary>The arm held forward, from the shoulder at about (50, 15) to the hand at (58, 20).</summary>
    public const string Arm = "M50.6 13.8C54.6 14.6 57.6 17.2 59 19.6L57.4 21C55.8 18.8 53 17.4 49.8 17Z";

    /// <summary>The staff the last king leans forward, held in his hand.</summary>
    public const string Staff = "M57.4 21.6L63.6 1.6 64.8 2 58.6 22Z";

    /// <summary>Each king's headdress on the head at (47.5, 6.8): a three-point crown, a tall crown, a jewelled turban.</summary>
    public static readonly string[] Crowns =
    [
      "M44.2 4.6L44.4 1.2 45.9 2.6 47.5.2 49.1 2.6 50.6 1.2 50.8 4.6Z",
      "M44.6 4.6L45-1.4 46.6.8 47.5-3 48.4.8 50-1.4 50.4 4.6Z",
      "M43.8 5C43.4 1.6 45 .2 47.5.2S51.6 1.6 51.2 5ZM47.5-2.4A1.2 1.2 0 1 1 47.49-2.4Z",
    ];

    /// <summary>Each king's gift in his hand at about (58, 20): gold in a chest, frankincense in a censer, myrrh in a jar.</summary>
    public static readonly string[] Gifts =
    [
      "M56.8 15.6H62.6V21.2H56.8ZM56.2 14.2H63.2V16H56.2ZM59 12.4H60.4V14.2H59Z",
      "M58 20.4L58.6 25.6H59.4L60 20.4ZM56.2 25.4H61.8C61.8 28.4 60.4 29.8 59 29.8S56.2 28.4 56.2 25.4ZM58.4 24.4A.8.8 0 1 1 58.41 24.4Z",
      "M58.2 12.6H60.6V14.2C62.6 15 63 17.4 62.6 19.6 62.2 21.4 61 22 59.4 22S56.6 21.4 56.2 19.6C55.8 17.4 56.2 15 58.2 14.2Z",
    ];
  }

  /// <summary>
  /// The star the wise men follow: four long rays (the lowest the longest) and four short ones between, centred at
  /// (12, 12) in a 24 × 32 box.
  /// </summary>
  public const string GuidingStar =
    "M12 0L13 10.2 16.2 7.8 13.8 11 24 12 13.8 13 16.2 16.2 13 13.8 12 32 11 13.8 7.8 16.2 10.2 13 0 12 10.2 11 7.8 7.8 11 10.2Z";
}
