using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Records;

/// <summary>
/// What a finished game did to the record on this device, as the game-won screen shows it: the new bests, and the feats
/// until they are closed. Nothing with Records off. One for each time the screen opens.
/// </summary>
public sealed class GameRecord(FeatureFlags flags, RecordMemory memory)
{
  private RecordUpdate? _update;
  private bool _counted;
  private bool _featsClosed;

  private bool On => flags.IsOn(HossFeatures.Records);

  /// <summary>The bests this game set, in words; empty for none.</summary>
  public IReadOnlyList<string> NewBests => On && _update is { } update ? [.. update.NewBests.Select(update.Book.Words)] : [];

  /// <summary>The names of the feats earned with this game; empty for none, or once they are closed.</summary>
  public IReadOnlyList<string> NewFeats => On && !_featsClosed && _update is { } update ? [.. update.NewFeats.Select(RecordBook.Name)] : [];

  /// <summary>
  /// Counts the game for a player who has a seat, once however often the screen is drawn (<see cref="RecordMemory"/> keeps
  /// it from counting twice on another screen). Answers whether the screen has something new to draw.
  /// </summary>
  public async Task<bool> CountAsync(GameResponse game, PlayerView? me)
  {
    if (_counted || !On || me is null)
      return false;
    _counted = true;
    _update = await memory.CountAsync(game, me.PlayerId);
    return _update is { Counted: true };
  }

  public void CloseFeats() => _featsClosed = true;
}
