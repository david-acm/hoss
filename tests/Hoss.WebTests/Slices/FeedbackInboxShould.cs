using Alba;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.SubmitFeedback;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polecat;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.WebTests.Slices;

/// <summary>
/// <c>GET /api/feedback</c>: the owner's inbox behind <c>Feedback:InboxKey</c>. Without the key, or with the inbox off,
/// it answers exactly as a route that does not exist would.
/// </summary>
public class FeedbackInboxShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string Inbox = "/api/feedback";

  [Fact]
  public async Task List_the_notes_newest_first_with_when_each_was_sent()
  {
    foreach (var message in new[] { "first", "second", "third" })
      await SubmitAsync(new SubmitFeedback(message, FeedbackCategory.Idea, "/", 123456, GameStage.Playing, "neon", "390x844", "Mozilla/5.0"));

    var inbox = await ReadAsync(Inbox);

    inbox.Notes.Select(n => n.Message).Should().Equal("third", "second", "first");
    inbox.Should().BeEquivalentTo(new { Page = 1, PageSize = FeedbackInboxEndpoint.PageSize, Total = 3 });
    inbox.Notes[0].Should().BeEquivalentTo(new
    {
      Category = "Idea", Page = "/", GameId = 123456, Stage = GameStage.Playing, Theme = "neon",
      Viewport = "390x844", UserAgent = "Mozilla/5.0",
    });
    inbox.Notes[0].SubmittedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5));
    inbox.Notes.Select(n => n.SubmittedAt).Should().BeInDescendingOrder();
  }

  [Fact]
  public async Task Show_the_visit_a_note_was_sent_from_and_none_for_an_older_note()
  {
    var visit = Guid.NewGuid();
    await AppendNotesAsync(1, FeedbackCategory.Bug);   // a V1 note, from before visits were recorded
    await SubmitAsync(new SubmitFeedback("with a visit", VisitId: visit));

    var inbox = await ReadAsync(Inbox);

    inbox.Notes.Select(n => n.VisitId).Should().Equal(visit, null);
  }

  [Fact]
  public async Task Page_fifty_notes_at_a_time()
  {
    await AppendNotesAsync(FeedbackInboxEndpoint.PageSize + 2, FeedbackCategory.Other);

    var first = await ReadAsync(Inbox);
    var second = await ReadAsync($"{Inbox}?page=2");

    first.Notes.Should().HaveCount(FeedbackInboxEndpoint.PageSize);
    second.Should().BeEquivalentTo(new { Page = 2, Total = FeedbackInboxEndpoint.PageSize + 2 });
    second.Notes.Should().HaveCount(2);
    first.Notes.Select(n => n.Id).Should().NotIntersectWith(second.Notes.Select(n => n.Id));
  }

  [Fact]
  public async Task Show_only_the_category_asked_for()
  {
    await SubmitAsync(new SubmitFeedback("a bug", FeedbackCategory.Bug));
    await SubmitAsync(new SubmitFeedback("an idea", FeedbackCategory.Idea));

    var bugs = await ReadAsync($"{Inbox}?category=Bug");

    bugs.Notes.Select(n => n.Message).Should().Equal("a bug");
    bugs.Total.Should().Be(1);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("not-the-key")]
  [InlineData("inbox-key-of-the-tests-0123456789-abcdefghijklmnopqrstuvwxyZ")]
  public async Task Answer_a_bare_404_to_anyone_without_the_key(string? key)
  {
    await SubmitAsync(new SubmitFeedback("private"));

    var result = await Host.Scenario(s =>
    {
      s.Get.Url(Inbox);
      if (key is not null)
        s.WithRequestHeader(InboxKey.Header, key);
      s.StatusCodeShouldBe(404);
    });

    (await result.ReadAsTextAsync()).Should().BeEmpty("a wrong key learns nothing, not even that the inbox exists");
  }

  [Fact]
  public async Task Answer_a_bare_404_even_to_the_key_while_the_inbox_is_off()
  {
    await SubmitAsync(new SubmitFeedback("private"));
    Host.Services.GetRequiredService<IOptions<FeedbackInboxSettings>>().Value.InboxKey = null;

    var result = await Host.Scenario(s =>
    {
      s.Get.Url(Inbox);
      s.WithRequestHeader(InboxKey.Header, AppFixture.InboxKey);
      s.StatusCodeShouldBe(404);
    });

    (await result.ReadAsTextAsync()).Should().BeEmpty();
  }

  [Theory]
  [InlineData("?page=not-a-number")]
  [InlineData("?category=not-a-category")]
  public async Task Answer_a_bare_404_to_a_stranger_whatever_the_query(string query)
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(Inbox + query);
      s.StatusCodeShouldBe(404);
    });

    (await result.ReadAsTextAsync()).Should().BeEmpty("the query is read only once the key opened the inbox");
  }

  [Fact]
  public async Task Serve_the_inbox_page_while_the_inbox_is_on() =>
    await Host.Scenario(s =>
    {
      s.Get.Url("/feedback-inbox");
      s.StatusCodeShouldBeOk();
    });

  [Fact]
  public async Task Answer_404_for_the_inbox_page_while_the_inbox_is_off()
  {
    Host.Services.GetRequiredService<IOptions<FeedbackInboxSettings>>().Value.InboxKey = "too-short";

    await Host.Scenario(s =>
    {
      s.Get.Url("/feedback-inbox");
      s.StatusCodeShouldBe(404);
    });
  }

  [Fact]
  public async Task Never_write_the_key_to_the_log()
  {
    await SubmitAsync(new SubmitFeedback("hello"));
    await ReadAsync(Inbox);
    await Host.Scenario(s =>
    {
      s.Get.Url(Inbox);
      s.WithRequestHeader(InboxKey.Header, "a-wrong-guess");
      s.StatusCodeShouldBe(404);
    });

    Logs.All.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? "")
      .Should().NotContain(v => v.Contains(AppFixture.InboxKey) || v.Contains("a-wrong-guess"));
  }

  private async Task SubmitAsync(SubmitFeedback feedback) =>
    await TrackScenarioAsync(s =>
    {
      s.Post.Json(feedback).ToUrl(Inbox);
      s.StatusCodeShouldBeOk();
    });

  private async Task<FeedbackInboxResponse> ReadAsync(string url)
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(url);
      s.WithRequestHeader(InboxKey.Header, AppFixture.InboxKey);
      s.StatusCodeShouldBeOk();
    });
    return (await result.ReadAsJsonAsync<FeedbackInboxResponse>())!;
  }

  /// <summary>Appends <paramref name="count"/> notes in one transaction, as that many submissions would.</summary>
  private async Task AppendNotesAsync(int count, FeedbackCategory category)
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().LightweightSession();
    for (var i = 0; i < count; i++)
    {
      var id = Guid.NewGuid();
      session.Events.StartStream(StreamKeyFor(id), new V1.FeedbackSubmitted(id, $"note {i}", category, null, null, null, null, null, null));
    }
    await session.SaveChangesAsync();
  }
}
