using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions.Execution;
using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The checks a seeded run (#98) adds to <see cref="SteadyState"/>: exactly-once (every command the server accepted
/// appears in the stream once, and nothing a person did appears without an accepted command), the server-error budget of
/// the faults injected, and the fingerprint that proves a replayed seed ends the same way.
/// </summary>
public static class ExploreAudit
{
  /// <summary>
  /// Exactly-once: for each kind of person's command, the 2xx answers the server gave for the game equal the events of
  /// that kind a person made (a bot's own moves, found by folding the stream up to each event, are left out).
  /// <paramref name="staged"/> are events the run appended itself (a table seated through the store), not by a command.
  /// </summary>
  public static void ExactlyOnce(Ledger ledger, IEnumerable<ChaosExchange> responses, IReadOnlyCollection<object> staged)
  {
    var accepted = responses
      .Where(r => (int)r.Status is >= 200 and < 300 && Command(r.Request, ledger.GameId) is not null)
      .GroupBy(r => Command(r.Request, ledger.GameId)!)
      .ToDictionary(g => g.Key, g => g.Count());
    var made = ByPeople(ledger, staged);

    using var scope = new AssertionScope($"exactly-once in game {ledger.GameId}");
    foreach (var command in Commands)
      made.GetValueOrDefault(command).Should().Be(accepted.GetValueOrDefault(command),
        $"each accepted '{command}' command appears once in the stream, and every '{command}' event a person made was accepted");
  }

  /// <summary>
  /// No server error but the injected ones: every 5xx from a game route is a 503 (a database fault answers that), and
  /// there are no more of them than the faults that could cause one.
  /// </summary>
  public static void ServerErrorsWithin(IEnumerable<ChaosExchange> responses, int budget)
  {
    var errors = responses.Where(e => e.Request.Contains("/api/", StringComparison.Ordinal) && (int)e.Status >= 500).ToList();
    using var scope = new AssertionScope("server errors");
    // Not OnlyContain: FluentAssertions fails it on an empty collection, and a run with no server error is the usual case.
    errors.Where(e => e.Status != HttpStatusCode.ServiceUnavailable).Should().BeEmpty("a database fault is a 503, never a 500");
    errors.Count.Should().BeLessThanOrEqualTo(budget, $"only the injected faults answer with a server error ({string.Join(", ", errors)})");
  }

  /// <summary>
  /// What a replay must reproduce: every stored event's type and data (the seat tokens' hashes left out: a token is
  /// random by design), hashed. Two runs of one seed print the same fingerprint.
  /// </summary>
  public static string Fingerprint(Ledger ledger)
  {
    var text = string.Join("\n", ledger.Events.Select(e => $"{e.Version}:{e.Data.GetType().Name}:{Serialize(Stable(e.Data))}"));
    return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
  }

  private static object Stable(object data) => data switch
  {
    V2.PlayerJoinedV2 joined => joined with { SeatTokenHash = null },
    V1.HandDealt dealt => $"{dealt.HandNumber} {dealt.Dealer} "
      + string.Join(" | ", dealt.Hands.OrderBy(h => h.Key.Number).Select(h => $"{h.Key.Number}: {string.Join(" ", h.Value)}")),
    _ => data,
  };

  private static string Serialize(object data) => data is string text ? text : JsonSerializer.Serialize(data, data.GetType());

  private static readonly string[] Commands =
    ["join", "bots", "ready", "hands", "bids", "trump", "partner-card", "given-card", "cards", "leave", "return", "replace-with-bot"];

  /// <summary>The command a request line is, for this game (null for a read, another game, or a command not audited).</summary>
  private static string? Command(string request, int gameId)
  {
    var prefix = $"POST /api/games/{gameId}";
    if (!request.StartsWith(prefix, StringComparison.Ordinal))
      return null;
    var rest = request[prefix.Length..];
    if (rest == "/players")
      return "join";
    if (rest == "/hands")
      return rest[1..];
    var segments = rest.Split('/', StringSplitOptions.RemoveEmptyEntries);
    return segments is ["players", _, var action] && Commands.Contains(action) ? action : null;
  }

  /// <summary>Counts, per command, the events a person made: folds the stream, asking before each event who made it.</summary>
  private static Dictionary<string, int> ByPeople(Ledger ledger, IReadOnlyCollection<object> staged)
  {
    var counts = new Dictionary<string, int>();
    HossGame? state = null;
    foreach (var data in ledger.Data)
    {
      if (!staged.Contains(data) && state is not null && CommandOf(data, state) is { } command)
        counts[command] = counts.GetValueOrDefault(command) + 1;
      state = HossGame.Fold(state, [data]);
    }

    return counts;
  }

  private static string? CommandOf(object data, HossGame before)
  {
    bool Person(PlayerId id) => before.Player(id) is { Bot: null };
    bool PersonAt(Seat seat) => before.Players.FirstOrDefault(p => p.Seat == seat) is { Bot: null };
    return data switch
    {
      V1.PlayerJoined or V2.PlayerJoinedV2 => "join",
      V1.BotSeated => "bots",
      V1.PlayerReady => "ready",
      V1.HandDealt dealt when PersonAt(dealt.Dealer) => "hands",
      V1.BidPlaced bid when Person(bid.PlayerId) => "bids",
      V1.TrumpSelected trump when Person(trump.PlayerId) => "trump",
      V1.PartnerCardAsked asked when Person(asked.PlayerId) => "partner-card",
      V1.PartnerCardGiven given when Person(given.PlayerId) => "given-card",
      V1.CardPlayed played when Person(played.PlayerId) => "cards",
      V1.PlayerLeft => "leave",
      V1.PlayerReturned => "return",
      V1.BotTookSeat => "replace-with-bot",
      _ => null,
    };
  }
}
