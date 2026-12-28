namespace Hoss.Ui;

/// <summary>
/// The game this player came to from its start, not back to it later: the lobby (or a table dealt at once) leaves the note,
/// and the table takes it once, to show who plays with whom first (the pairing reveal).
/// </summary>
public sealed class JustStarted
{
  private int? _gameId;

  public void Mark(int gameId) => _gameId = gameId;

  /// <summary>True once, for the game that was marked last.</summary>
  public bool Take(int gameId)
  {
    if (_gameId != gameId)
      return false;
    _gameId = null;
    return true;
  }
}
