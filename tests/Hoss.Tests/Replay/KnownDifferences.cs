using System.Text.Json.Nodes;
using Hoss.Domain;

namespace Hoss.Tests.Replay;

/// <summary>
/// Where today's code gives an old game a different state on purpose. All are about whose turn it shows for a moment, after
/// a rule changed; the next event of the stream settles it, so scores, tricks, cards and winners are always the recorded
/// ones. A new entry is the owner's decision: it changes games people have played.
/// </summary>
public static class KnownDifferences
{
  /// <summary>Until 2026-12-13 the player after the dealer led the first trick; now the bid winner does (decision 11).</summary>
  private static readonly string[] LeftOfTheDealerLed = ["2026-12-12", "2026-12-13"];

  /// <summary>Until 2026-12-26 only the dealer could answer a Hoss; now the other three players are asked at once (rule 5).</summary>
  private static readonly string[] OnlyTheDealerAnswered = [.. LeftOfTheDealerLed, "2026-12-15", "app-store-1.0"];

  /// <summary>Whether a difference found after an event is one of those listed here.</summary>
  /// <param name="field">The state's field that differs.</param>
  /// <param name="midMove">More events were stored in the same save, so no snapshot of this moment was ever kept or shown.</param>
  public static bool Explain(string sample, StoredEvent after, bool midMove, string field)
  {
    var release = sample[..sample.IndexOf('/')];
    return Text(after, "stage") switch
    {
      // Before the first card of a hand, which is led by whoever played it: from there on the two agree again.
      nameof(GameStage.Playing) => LeftOfTheDealerLed.Contains(release) && field is ("currentSeat" or "trickLeader")
        && Empty(after, "trickPlays") && Empty(after, "tricksTaken"),
      // A Hoss waits for its answers; or the last bid is in, and the bidding's winner follows in the same save.
      nameof(GameStage.Bidding) => OnlyTheDealerAnswered.Contains(release) && field == "currentSeat"
        && (midMove || after.State["bids"]!.AsArray().Any(bid => bid!["bid"]!.GetValue<string>() == nameof(Bid.Hoss))),
      _ => false,
    };
  }

  /// <summary>
  /// On 2026-12-12, for less than an hour, the lone player gave up a card after receiving their partner's. That
  /// move is gone, so a game stopped between the two could not go on.
  /// </summary>
  public static bool NeedsTheSeparateDiscard(string sample, HossGame game) =>
    sample.StartsWith("2026-12-12/", StringComparison.Ordinal) && game is { Stage: GameStage.Exchanging, PartnerAsk: not null };

  private static string? Text(StoredEvent e, string field) => e.State[field]?.GetValue<string>();

  private static bool Empty(StoredEvent e, string field) => e.State[field] is JsonArray { Count: 0 };
}
