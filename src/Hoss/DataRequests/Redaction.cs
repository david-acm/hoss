using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.DataRequests;

/// <summary>
/// The pure half of removing a person's name from a game on request (docs/data-requests.md; owner decision: mask the
/// stored name, shown as the seat). <see cref="PlayerRedaction"/> does the reading and writing.
/// </summary>
public static class Redaction
{
  /// <summary>What a removed name shows as when someone at the table already goes by the seat's name.</summary>
  public const string Fallback = "Removed player";

  /// <summary>How long a game not yet finished must have been quiet before its stored events are rewritten without --force.</summary>
  public static readonly TimeSpan Settled = TimeSpan.FromHours(1);

  /// <summary>"Player 3" for seat 2 (seats counted from one), or <see cref="Fallback"/> when another player has that name.</summary>
  public static string Placeholder(Seat seat, IEnumerable<string> othersAtTheTable)
  {
    var shown = $"Player {seat.Number + 1}";
    return othersAtTheTable.Any(name => string.Equals(name.Trim(), shown, StringComparison.OrdinalIgnoreCase)) ? Fallback : shown;
  }

  /// <summary>The person (never a bot) seated under <paramref name="name"/>, ignoring case and outer spaces.</summary>
  public static SeatedPlayer? PersonNamed(HossGame game, string name) =>
    game.Players.FirstOrDefault(p => p.Bot is null && string.Equals(p.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

  /// <summary>Whether a stored event is <paramref name="player"/>'s join: the only event that carries a person's name.</summary>
  public static bool IsJoinOf(object data, PlayerId player) => data switch
  {
    V1.PlayerJoined joined => joined.PlayerId == player,
    V2.PlayerJoinedV2 joined => joined.PlayerId == player,
    _ => false,
  };

  /// <summary>The join with its name replaced; as it is outside a removal (no placeholder).</summary>
  public static V1.PlayerJoined Mask(V1.PlayerJoined joined, string? placeholder) =>
    placeholder is null ? joined : joined with { Name = placeholder };

  /// <inheritdoc cref="Mask(V1.PlayerJoined, string?)"/>
  public static V2.PlayerJoinedV2 Mask(V2.PlayerJoinedV2 joined, string? placeholder) =>
    placeholder is null ? joined : joined with { Name = placeholder };

  /// <summary>
  /// A game not finished whose stream changed within <see cref="Settled"/>: players may still be moving, so it is left
  /// alone unless the operator forces it.
  /// </summary>
  public static bool StillInPlay(HossGame game, DateTimeOffset lastChange, DateTimeOffset now) =>
    game.Stage != GameStage.Finished && now - lastChange < Settled;

  /// <summary>
  /// The placeholder of the removal under way, for the masking rules registered on the store (<see cref="CritterStack"/>):
  /// Polecat's rules take only the event, and one removal masks one person's joins to one name. Null outside a removal, so
  /// the rules leave every event as it is.
  /// </summary>
  public static string? Current => Scope.Value;

  private static readonly AsyncLocal<string?> Scope = new();

  /// <summary>Sets <see cref="Current"/> for the masking pass that runs inside the returned scope.</summary>
  public static IDisposable Masking(string placeholder)
  {
    Scope.Value = placeholder;
    return new EndScope();
  }

  private sealed class EndScope : IDisposable
  {
    public void Dispose() => Scope.Value = null;
  }
}
