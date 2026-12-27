using Hoss.Features.GetFeatures;

namespace Hoss.Ui.WhatsNew;

/// <summary>
/// What's new on the landing page: the notes this device has not seen, which the "New since you last played" card offers
/// once, and whether the list of notes is open. One for each time the page opens.
/// </summary>
public sealed class LandingNews(ReleaseNotes notes, FeatureFlags flags, WhatsNewMemory memory)
{
  private IReadOnlySet<string>? _seen;
  private bool _done;

  /// <summary>The notes the card offers, newest first; empty for no card.</summary>
  public IReadOnlyList<ReleaseNote> New { get; private set; } = [];

  /// <summary>Players have notes to read now, seen or not: the page's foot links to them.</summary>
  public bool HasNotes => notes.Shown(flags).All.Count > 0;

  public bool ListOpen { get; private set; }

  /// <summary>
  /// Asks the device what it has seen. Until then, and on a device that can't remember (the card could not be dismissed for
  /// good), nothing is offered.
  /// </summary>
  public async Task RecallAsync()
  {
    if (notes.All.Count > 0)
      _seen = await memory.RecallAsync();
    Find();
  }

  /// <summary>Looks again, once a flag is switched: a note behind a flag that is off is not offered.</summary>
  public void Find() => New = _done || _seen is null ? [] : notes.Shown(flags).NewSince(_seen);

  /// <summary>The list opens and the card is done (the list remembers its notes as seen).</summary>
  public void OpenList()
  {
    Finish();
    ListOpen = true;
  }

  public void CloseList() => ListOpen = false;

  /// <summary>The card is done, and the device remembers its notes as seen.</summary>
  public Task DismissAsync()
  {
    Finish();
    return memory.RememberAsync(notes.Shown(flags).SeenMark);
  }

  private void Finish()
  {
    _done = true;
    New = [];
  }
}
