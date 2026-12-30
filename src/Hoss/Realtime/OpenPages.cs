using System.Collections.Concurrent;

namespace Hoss.Realtime;

/// <summary>
/// The pages open at a game, in a lobby or at a table, by their connection to the game hub (<see cref="GameHub"/>), and
/// whether each is on screen: what <c>Hoss.Web</c>'s <c>StayAwake</c> keeps the server up for. In memory, like the
/// connections themselves. A page that never says (iPhone up to 1.0.2, someone not seated yet) counts as on screen while it
/// is connected: a phone cuts the connection of an app that isn't, a computer's hidden tab keeps its own.
/// </summary>
public sealed class OpenPages
{
  private readonly ConcurrentDictionary<string, bool> _onScreen = [];

  /// <summary>Whether anyone has a game in front of them now, however quiet it is there.</summary>
  public bool AnyoneThere => _onScreen.Values.Any(shown => shown);

  /// <summary>The page on <paramref name="connection"/> opened a game.</summary>
  public void Opened(string connection) => _onScreen.TryAdd(connection, true);

  /// <summary>The page says it is on screen, or no longer is.</summary>
  public void Say(string connection, bool shown) => _onScreen.TryUpdate(connection, shown, !shown);   // one that ended stays gone

  /// <summary>The connection ended.</summary>
  public void Closed(string connection) => _onScreen.TryRemove(connection, out _);
}
