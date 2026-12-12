using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's reactions to what just happened, found by comparing the view before with the view after (no
/// server events). Words are chosen semi-randomly but deterministically per (game, hand, trick, seat, moment), so
/// tests can pin them and every viewer hears the same word from the same seat.
/// </summary>
public static class Reactions
{
  /// <summary>The key for the centre in <c>lastSaid</c>.</summary>
  public const int CentreKey = -1;

  /// <summary>
  /// What the table says about the change from <paramref name="before"/> to <paramref name="after"/>: at most one
  /// reaction per seat, and when there is a centre burst, only that. <paramref name="lastSaid"/> holds the last word
  /// each seat said (key <see cref="CentreKey"/> for the centre), so nobody says the same word twice in a row.
  /// </summary>
  public static IReadOnlyList<Reaction> Detect(TableView? before, TableView after, IReadOnlyDictionary<int, string>? lastSaid = null) =>
    throw new NotImplementedException();

  /// <summary>A stable hash of the moment (FNV-1a): the same on every machine and every run.</summary>
  public static uint Seed(int game, int hand, int trick, int seat, ReactionKind kind) => throw new NotImplementedException();

  /// <summary>The word for <paramref name="seed"/>, never <paramref name="last"/> when the list has another.</summary>
  public static string Pick(WordList list, uint seed, string? last = null) => throw new NotImplementedException();
}
