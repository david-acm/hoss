using System.Net;
using Bunit;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The owner's feedback inbox (<c>/feedback-inbox</c>): it opens only with the key the page keeps for the tab, and
/// otherwise looks exactly like a page that does not exist. With the key it lists the notes newest first.
/// </summary>
public class FeedbackInboxShould : UiTest
{
  private const string Inbox = "/api/feedback";
  private const string Key = "the-owners-inbox-key-0123456789-abcdefghijklmnopqrstuvwxyz";

  /// <summary>The server's page size; the page reads it from each reply.</summary>
  private const int PageSize = 50;

  // FakeClock's now: 2026-12-12 20:00 UTC.
  private static readonly FeedbackNote Bug = new("feedback-1", new DateTimeOffset(2026, 12, 12, 17, 0, 0, TimeSpan.Zero),
    "The bid pad is hard to reach", "Bug", "/games/123456/play", 123456, GameStage.Bidding, "neon", "390x844",
    "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36");

  private static readonly FeedbackNote Idea = new("feedback-2", new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.Zero),
    "Let me sort my hand by suit.", "Idea", "/", null, null, "wood", "1280x800", null);

  private void KeyInTab(string? key) =>
    JSInterop.SetupModule("./_content/Hoss.Ui/Pages/FeedbackInbox.razor.js").Setup<string?>("takeKey").SetResult(key);

  private static FeedbackInboxResponse Page(int page, int total, params FeedbackNote[] notes) =>
    new(notes, page, PageSize, total);

  [Fact]
  public void Look_like_a_missing_page_and_ask_nothing_without_a_key()
  {
    KeyInTab(null);

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.Find("[data-testid=not-found]").TextContent.Should().Be("Nothing here."));
    cut.FindAll("[data-testid=feedback-inbox]").Should().BeEmpty();
    Api.Requests.Should().BeEmpty("without a key there is nothing to ask the server");
  }

  [Fact]
  public void Look_like_a_missing_page_when_the_server_does_not_know_the_key()
  {
    KeyInTab("a-wrong-key");
    Api.Reply(HttpMethod.Get, Inbox, HttpStatusCode.NotFound);

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.Find("[data-testid=not-found]").TextContent.Should().Be("Nothing here."));
    cut.FindAll("[data-testid=feedback-inbox]").Should().BeEmpty();
  }

  [Fact]
  public void Look_like_a_missing_page_when_the_server_cannot_be_reached()
  {
    KeyInTab(Key);
    Api.Unreachable(HttpMethod.Get, Inbox);

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.Find("[data-testid=not-found]").TextContent.Should().Be("Nothing here."));
  }

  [Fact]
  public void Ask_for_the_first_page_with_the_key_in_its_header()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 0));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => Api.InboxKeys.Should().Equal((HttpMethod.Get, "/api/feedback?page=1", Key)));
  }

  [Fact]
  public void Show_the_visit_a_note_came_from_to_find_that_visits_telemetry()
  {
    KeyInTab(Key);
    var note = Bug with { VisitId = new Guid("0b7e5c1d-0000-4000-8000-0000000000aa") };
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 1, note));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(1));
    TextOf(cut.Find("[data-testid=note-visit]")).Should().Be("visit 0b7e5c1d-0000-4000-8000-0000000000aa");
  }

  [Fact]
  public void Show_no_visit_for_a_note_sent_without_one()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 1, Bug with { VisitId = null }));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(1));
    cut.FindAll("[data-testid=note-visit]").Should().BeEmpty();
  }

  [Fact]
  public void Show_each_notes_id_to_find_its_telemetry()
  {
    KeyInTab(Key);
    var note = Bug with { Id = "feedback-0f8fad5b-d9cb-469f-a165-70867728950e" };
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 1, note));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(1));
    TextOf(cut.Find("[data-testid=note-id]")).Should().Be("0f8fad5b-d9cb-469f-a165-70867728950e",
      "the FeedbackId of its milestone line in Application Insights (docs/telemetry.md)");
  }

  [Fact]
  public void List_each_note_with_its_time_category_message_and_context()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 2, Bug, Idea));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(2));
    var first = cut.FindAll("[data-testid=inbox-note]")[0];
    TextOf(first.QuerySelector("[data-testid=note-category]")!).Should().Be("BUG");
    TextOf(first.QuerySelector("[data-testid=note-message]")!).Should().Be("The bid pad is hard to reach");
    TextOf(first.QuerySelector("[data-testid=note-time]")!).Should().Be("2026-12-12 17:00 UTC · 3 h ago");
    first.QuerySelector("time")!.GetAttribute("datetime").Should().Be("2026-12-12T17:00:00.0000000+00:00");
    TextOf(first.QuerySelector("[data-testid=note-context]")!).Should().Be("/games/123456/play · Bidding · neon · 390x844 · Game 123456 · Chrome · Android");
    first.QuerySelector("[data-testid=note-game]")!.GetAttribute("href").Should().Be("/games/123456/play");
    TextOf(cut.FindAll("[data-testid=inbox-note]")[1].QuerySelector("[data-testid=note-context]")!).Should().Be("/ · wood · 1280x800");
    TextOf(cut.Find("[data-testid=inbox-total]")).Should().Be("2 notes");
  }

  [Fact]
  public void Say_so_when_there_is_no_feedback()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 0));

    var cut = Render<FeedbackInbox>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=inbox-empty]")).Should().Be("No feedback yet."));
    cut.FindAll("[data-testid=inbox-note]").Should().BeEmpty();
    cut.FindAll("[data-testid=inbox-pager]").Should().BeEmpty("one empty page needs no paging");
  }

  [Fact]
  public void Ask_again_for_one_category_when_it_is_picked()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 2, Bug, Idea));
    var cut = Render<FeedbackInbox>();
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(2));
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 1, Bug));

    cut.Find("[data-testid=inbox-filter-Bug]").Click();

    cut.WaitForAssertion(() => Api.InboxKeys.Last().Should().Be((HttpMethod.Get, "/api/feedback?page=1&category=Bug", Key)));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=inbox-note]").Should().HaveCount(1));
    cut.Find("[data-testid=inbox-filter-Bug]").GetAttribute("aria-pressed").Should().Be("true");
    cut.Find("[data-testid=inbox-filter-All]").GetAttribute("aria-pressed").Should().Be("false");
  }

  [Fact]
  public void Page_to_older_notes_and_back()
  {
    KeyInTab(Key);
    Api.Reply(HttpMethod.Get, Inbox, Page(1, 120, Bug));
    var cut = Render<FeedbackInbox>();
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=inbox-page]")).Should().Be("Page 1 of 3"));
    cut.Find("[data-testid=inbox-newer]").HasAttribute("disabled").Should().BeTrue();
    Api.Reply(HttpMethod.Get, Inbox, Page(2, 120, Idea));

    cut.Find("[data-testid=inbox-older]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=inbox-page]")).Should().Be("Page 2 of 3"));
    Api.InboxKeys.Last().PathAndQuery.Should().Be("/api/feedback?page=2");
    cut.Find("[data-testid=inbox-newer]").HasAttribute("disabled").Should().BeFalse();
  }

  [Theory]
  [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36", "Chrome · Android")]
  [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1", "Safari · iPhone")]
  [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0", "Edge · Windows")]
  [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:133.0) Gecko/20100101 Firefox/133.0", "Firefox · Mac")]
  [InlineData("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) HeadlessChrome/131.0.0.0 Safari/537.36", "Chrome · Linux")]
  [InlineData("curl/8.5.0", "curl/8.5.0")]
  public void Shorten_a_user_agent_to_browser_and_system(string userAgent, string shortened) =>
    FeedbackInbox.Agent(userAgent).Should().Be(shortened);

  [Theory]
  [InlineData(0, "just now")]
  [InlineData(59, "just now")]
  [InlineData(5 * 60, "5 min ago")]
  [InlineData(3 * 3600, "3 h ago")]
  [InlineData(2 * 86400 + 3600, "2 d ago")]
  public void Say_how_long_ago_a_note_came(int secondsAgo, string ago)
  {
    var now = new DateTimeOffset(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

    FeedbackInbox.Ago(now.AddSeconds(-secondsAgo), now).Should().Be(ago);
  }
}
