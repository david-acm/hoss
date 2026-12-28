using System.Net;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.SubmitFeedback;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// <see cref="FeedbackClient"/>, with no page drawn: a player's note goes out with the visit it came from, the owner's inbox opens
/// with its key, and a call that fails says so instead of throwing. The form is FeedbackButtonShould's, the inbox page
/// <see cref="FeedbackInboxShould"/>'s.
/// </summary>
public sealed class FeedbackClientShould
{
  private const string Route = "/api/feedback";
  private const string Key = "the-owners-inbox-key";

  private readonly FakeApi _api = new();
  private readonly VisitClient _client;
  private readonly FeedbackClient _feedback;

  public FeedbackClientShould()
  {
    _client = new VisitClient(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
    _feedback = new FeedbackClient(_client);
  }

  [Fact]
  public async Task SendTheNoteWithTheVisitItCameFrom()
  {
    _api.Reply(HttpMethod.Post, Route, HttpStatusCode.NoContent);
    var note = new SubmitFeedback("Hi", FeedbackCategory.Idea, "/games/123456", 123456, GameStage.Bidding, "wood");

    (await _feedback.SendFeedbackAsync(note)).Should().BeTrue();

    _api.BodyOf<SubmitFeedback>(HttpMethod.Post, Route).Should().Be(note with { VisitId = _client.VisitId });
  }

  [Fact]
  public async Task SayWhenANoteWasNotStored()
  {
    _api.Reject(HttpMethod.Post, Route, "FeedbackTooLong");
    (await _feedback.SendFeedbackAsync(new SubmitFeedback("Hi"))).Should().BeFalse("the server turned it down");

    _api.Unreachable(HttpMethod.Post, Route);
    (await _feedback.SendFeedbackAsync(new SubmitFeedback("Hi"))).Should().BeFalse();

    _api.TimesOut(HttpMethod.Post, Route);
    (await _feedback.SendFeedbackAsync(new SubmitFeedback("Hi"))).Should().BeFalse();
  }

  [Theory]
  [InlineData(null, "/api/feedback?page=2")]
  [InlineData(FeedbackCategory.Bug, "/api/feedback?page=2&category=Bug")]
  public async Task ReadOnePageOfTheInboxWithItsKey(FeedbackCategory? category, string url)
  {
    _api.Reply(HttpMethod.Get, Route, new FeedbackInboxResponse([], Page: 2, PageSize: 50, Total: 51));

    var inbox = await _feedback.ReadFeedbackInboxAsync(Key, page: 2, category);

    inbox!.Total.Should().Be(51);
    _api.InboxKeys.Should().Equal((HttpMethod.Get, url, Key));
  }

  [Fact]
  public async Task KeepTheInboxsKeyOffEveryOtherCall()
  {
    _api.Reply(HttpMethod.Get, Route, new FeedbackInboxResponse([], Page: 1, PageSize: 50, Total: 0));

    await _feedback.ReadFeedbackInboxAsync(Key, page: 1, category: null);
    await _feedback.SendFeedbackAsync(new SubmitFeedback("Hi"));

    _api.InboxKeys.Select(k => k.Key).Should().Equal(Key, null);
  }

  [Fact]
  public async Task ShowNoInboxForAWrongKeyOrALostConnection()
  {
    _api.Reply(HttpMethod.Get, Route, HttpStatusCode.NotFound);
    (await _feedback.ReadFeedbackInboxAsync("another-key", page: 1, category: null)).Should().BeNull();

    _api.Unreachable(HttpMethod.Get, Route);
    (await _feedback.ReadFeedbackInboxAsync(Key, page: 1, category: null)).Should().BeNull();

    _api.TimesOut(HttpMethod.Get, Route);
    (await _feedback.ReadFeedbackInboxAsync(Key, page: 1, category: null)).Should().BeNull();
  }
}
