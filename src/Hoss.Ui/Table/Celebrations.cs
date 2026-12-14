using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>One card a celebration throws (the fountain, the victory fan): its short text ("J♠") and whether it is red.</summary>
public sealed record CelebrationCard(string Text, bool Red);

/// <summary>
/// A celebration to play: <paramref name="Name"/> is one of <see cref="Celebrations.BigWins"/> or
/// <see cref="Celebrations.GameWins"/>, <paramref name="Label"/> the seal's word ("HOSS!"; empty for the game's),
/// <paramref name="Cards"/> the hand's best cards it may throw, <paramref name="Hand"/> the hand it is for.
/// </summary>
public sealed record CelebrationCue(string Name, string Label, IReadOnlyList<CelebrationCard> Cards, int Hand);

/// <summary>
/// The special celebrations, kept rare: only for a big win (your Hoss or Double Hoss made, theirs set, the lead swinging
/// to you) and for winning the game; never for a loss. Chosen at random among their list but never the one shown last,
/// seeded by the moment (<see cref="Reactions.Seed"/>) so tests can pin it.
/// </summary>
public static class Celebrations
{
  /// <summary>The big-win celebrations, over the felt: Seal slam, Brass burst, Card fountain, Team fireworks, Felt shine, Crown drop.</summary>
  public static IReadOnlyList<string> BigWins { get; } = ["stamp", "burst", "fountain", "fireworks", "shine", "crown"];

  /// <summary>The game-won celebrations, on the game-won screen: Crown rain, Victory fan, Fireworks finale.</summary>
  public static IReadOnlyList<string> GameWins { get; } = ["trophy", "fan", "finale"];

  /// <summary>The celebration for the change, or null; <paramref name="last"/> is the one shown last (never repeated).</summary>
  public static CelebrationCue? For(TableView? before, TableView after, string? last) => throw new NotImplementedException();

  /// <summary>One of <paramref name="list"/> for <paramref name="seed"/>, never <paramref name="last"/>.</summary>
  public static string Pick(IReadOnlyList<string> list, uint seed, string? last) => throw new NotImplementedException();
}
