using Alba;
using Hoss.DataRequests;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.SubmitFeedback;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Polecat;

namespace Hoss.WebTests.DataRequests;

/// <summary>
/// <c>remove-feedback</c> (docs/data-requests.md): a note is deleted for good, its stream and its inbox document, and the
/// inbox no longer lists it; a dry run changes nothing; the report never carries the note's text.
/// </summary>
public class RemoveFeedbackShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private FeedbackRemoval Removal => Host.Services.GetRequiredService<FeedbackRemoval>();

  private IDocumentStore Store => Host.Services.GetRequiredService<IDocumentStore>();

  private async Task<Guid> SubmitAsync(string message)
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback(message)).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });
    return (await result.ReadAsJsonAsync<SubmitFeedbackResponse>())!.FeedbackId;
  }

  private async Task<IReadOnlyList<string>> InboxAsync()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url("/api/feedback");
      s.WithRequestHeader(InboxKey.Header, AppFixture.InboxKey);
      s.StatusCodeShouldBeOk();
    });
    return [.. (await result.ReadAsJsonAsync<FeedbackInboxResponse>())!.Notes.Select(n => n.Message)];
  }

  [Fact]
  public async Task Delete_the_notes_stream_and_its_inbox_document_for_good()
  {
    var id = await SubmitAsync("please forget me");

    (await Removal.RemoveAsync(id, dryRun: false, TextWriter.Null)).Should().Be(FeedbackRemovalResult.Removed);

    await using var session = Store.QuerySession();
    (await session.Events.FetchStreamAsync(FeedbackEvents.StreamKeyFor(id))).Should().BeEmpty();
    (await session.Events.FetchStreamStateAsync(FeedbackEvents.StreamKeyFor(id))).Should().BeNull();
    (await session.LoadAsync<FeedbackNote>(FeedbackEvents.StreamKeyFor(id))).Should().BeNull();
  }

  [Fact]
  public async Task Leave_the_inbox_without_it_and_with_every_other_note()
  {
    await SubmitAsync("keep this one");
    var id = await SubmitAsync("please forget me");

    await Removal.RemoveAsync(id, dryRun: false, TextWriter.Null);

    (await InboxAsync()).Should().Equal("keep this one");
  }

  [Fact]
  public async Task Change_nothing_on_a_dry_run()
  {
    var id = await SubmitAsync("please forget me");
    using var output = new StringWriter();

    (await Removal.RemoveAsync(id, dryRun: true, output)).Should().Be(FeedbackRemovalResult.DryRun);

    (await InboxAsync()).Should().Equal("please forget me");
    output.ToString().Should().Contain(id.ToString()).And.NotContain("forget");
  }

  [Fact]
  public async Task Say_when_there_is_no_such_note() =>
    (await Removal.RemoveAsync(Guid.NewGuid(), dryRun: false, TextWriter.Null)).Should().Be(FeedbackRemovalResult.NotFound);
}
