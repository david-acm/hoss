using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.WhatsNew;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hoss.UiTests.WhatsNew;

/// <summary>
/// Which notes the landing page's "New since you last played" card offers, and that it offers them once, with no page
/// drawn. What the page shows of it is WhatsNewShould's.
/// </summary>
public sealed class LandingNewsShould : UiTest
{
  private const string Hard = "2026-12-15-hard-bots", Swap = "2026-12-14-swap", Brass = "2026-12-14-brass", Leave = "2026-12-13-leave";

  private static readonly ReleaseNotes Notes = new(
  [
    new(Leave, new DateOnly(2026, 12, 13), "Leave from the table", "players", ["Leaving has its own button."]),
    new(Brass, new DateOnly(2026, 12, 14), "Polished brass", "players", ["The table has brass."]),
    new(Swap, new DateOnly(2026, 12, 14), "Swapping asks for trump", "players", ["The swap asks for trump."]),
    new(Hard, new DateOnly(2026, 12, 15), "Hard bots", "players", ["A new bot level."], HossFeatures.HardBot),
  ]);

  private LandingNews News(ReleaseNotes? notes = null) => new(notes ?? Notes, Flags, Services.GetRequiredService<WhatsNewMemory>());

  private async Task<LandingNews> RecalledAsync()
  {
    var news = News();
    await news.RecallAsync();
    return news;
  }

  private void HardBot(bool on) => Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = on });

  private void Seen(string stored) =>
    JSInterop.Setup<string?>("localStorage.getItem", WhatsNewMemory.StorageKey).SetResult(stored);

  private IEnumerable<string?> Remembered() => JSInterop.Invocations["localStorage.setItem"].Select(i => (string?)i.Arguments[1]);

  private static IEnumerable<string> Ids(LandingNews news) => news.New.Select(n => n.Id);

  [Fact]
  public void OfferNothingBeforeTheDeviceIsAsked()
  {
    var news = News();

    news.Find();

    news.New.Should().BeEmpty();
  }

  [Fact]
  public async Task OfferEveryNoteNewestFirstToADeviceThatHasSeenNone()
  {
    var news = await RecalledAsync();

    Ids(news).Should().Equal(Swap, Brass, Leave);
    news.ListOpen.Should().BeFalse();
  }

  [Fact]
  public async Task OfferOnlyTheNotesTheDeviceHasNotSeen()
  {
    Seen(Leave);

    Ids(await RecalledAsync()).Should().Equal(Swap, Brass);
  }

  [Fact]
  public async Task OfferNothingWhenTheDeviceCannotRemember()
  {
    JSInterop.Setup<string?>("localStorage.getItem", WhatsNewMemory.StorageKey).SetException(new JSException("no storage"));

    (await RecalledAsync()).New.Should().BeEmpty("a card that can't be dismissed for good would come back every visit");
  }

  [Fact]
  public async Task LeaveTheDeviceAloneWithoutNotes()
  {
    var news = News(new ReleaseNotes([]));

    await news.RecallAsync();

    news.New.Should().BeEmpty();
    news.HasNotes.Should().BeFalse();
    JSInterop.Invocations["localStorage.getItem"].Should().BeEmpty();
  }

  [Fact]
  public async Task FollowAFlagSwitchedOnAndOff()
  {
    Seen($"{Swap} {Brass}");
    var news = await RecalledAsync();
    news.New.Should().BeEmpty();

    HardBot(true);
    news.Find();
    Ids(news).Should().Equal(Hard);

    HardBot(false);
    news.Find();
    news.New.Should().BeEmpty();
  }

  [Fact]
  public void CountOnlyTheNotesPlayersSeeNow()
  {
    var news = News(new ReleaseNotes([new(Hard, new DateOnly(2026, 12, 15), "Hard bots", "players", ["A new bot level."], HossFeatures.HardBot)]));
    news.HasNotes.Should().BeFalse();

    HardBot(true);

    news.HasNotes.Should().BeTrue();
  }

  [Fact]
  public async Task OpenTheListAndStopOffering()
  {
    var news = await RecalledAsync();

    news.OpenList();

    news.ListOpen.Should().BeTrue();
    news.New.Should().BeEmpty();
    Remembered().Should().BeEmpty("the list itself remembers what it shows");

    news.CloseList();
    news.Find();

    news.ListOpen.Should().BeFalse();
    news.New.Should().BeEmpty();
  }

  [Fact]
  public async Task RememberTheNotesOnceDismissedWithoutOpeningTheList()
  {
    var news = await RecalledAsync();

    await news.DismissAsync();

    news.New.Should().BeEmpty();
    news.ListOpen.Should().BeFalse();
    Remembered().Should().Equal($"{Swap} {Brass}");
  }

  [Fact]
  public async Task StayDismissedWhenAFlagBringsAnotherNote()
  {
    var news = await RecalledAsync();
    await news.DismissAsync();

    HardBot(true);
    news.Find();

    news.New.Should().BeEmpty();
  }
}
