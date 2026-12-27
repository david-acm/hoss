using Hoss.Features.GetFeatures;

namespace Hoss.Ui.WhatsNew;

/// <summary>
/// What's new on the landing page: the notes this device has not seen, which the "New since you last played" card offers
/// once, and whether the list of notes is open.
/// </summary>
public sealed class LandingNews
{
  public LandingNews(ReleaseNotes notes, FeatureFlags flags, WhatsNewMemory memory) => _ = (notes, flags, memory);

  public IReadOnlyList<ReleaseNote> New { get; } = [];

  public bool HasNotes { get; }

  public bool ListOpen { get; }

  public Task RecallAsync() => throw new NotImplementedException();

  public void Find() => throw new NotImplementedException();

  public void OpenList() => throw new NotImplementedException();

  public void CloseList() => throw new NotImplementedException();

  public Task DismissAsync() => throw new NotImplementedException();
}
