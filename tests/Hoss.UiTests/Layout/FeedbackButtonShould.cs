using System.Net;
using Bunit;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.SubmitFeedback;
using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The feedback button every screen carries (MainLayout): it opens a small form, sends what the player typed with
/// the category they picked and the context the app knows, thanks them, and keeps the text when sending fails.
/// </summary>
public class FeedbackButtonShould : UiTest
{
  private const string Feedback = "/api/feedback";

  public FeedbackButtonShould() =>
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js")
      .Setup<FeedbackButton.BrowserContext>("browserContext")
      .SetResult(new FeedbackButton.BrowserContext("390x844", "Mozilla/5.0 (Test)"));

  [Fact]
  public void Have_an_accessible_name_and_start_closed()
  {
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").GetAttribute("aria-label").Should().Be("Send feedback");
    cut.FindAll("[data-testid=feedback-dialog]").Should().BeEmpty();
  }

  [Fact]
  public void Open_a_dialog_with_the_categories_and_a_text_box()
  {
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();

    var dialog = cut.Find("[data-testid=feedback-dialog]");
    dialog.GetAttribute("role").Should().Be("dialog");
    cut.FindAll("[data-testid^=feedback-category-]").Select(TextOf).Should().Equal("BUG", "IDEA", "OTHER");
    cut.Find("#feedback-message").Should().NotBeNull();
    cut.Find("[data-testid=feedback-send]").HasAttribute("disabled").Should().BeTrue("there is nothing to send yet");
  }

  [Fact]
  public async Task Send_the_text_the_category_and_where_the_player_is()
  {
    Api.Game = Game(123456, Player(2, "Ann", 2)) with { Stage = GameStage.Bidding };
    await Session.LoadAsync(123456, playerId: 2);
    Navigation.NavigateTo("/games/123456/play?playerId=2");
    Api.Reply(HttpMethod.Post, Feedback, new SubmitFeedbackResponse(Guid.NewGuid()));
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("[data-testid=feedback-category-Bug]").Click();
    cut.Find("#feedback-message").Input("The bid pad is hard to reach");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<SubmitFeedback>(HttpMethod.Post, Feedback).Should().Be(new SubmitFeedback(
      "The bid pad is hard to reach", FeedbackCategory.Bug, "/games/123456/play", 123456, GameStage.Bidding, "wood",
      "390x844", "Mozilla/5.0 (Test)", VisitClient.VisitId)));
  }

  [Fact]
  public void Leave_the_game_out_away_from_a_table()
  {
    Navigation.NavigateTo("/");
    Api.Reply(HttpMethod.Post, Feedback, new SubmitFeedbackResponse(Guid.NewGuid()));
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Nice");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<SubmitFeedback>(HttpMethod.Post, Feedback).Should().Be(new SubmitFeedback(
      "Nice", null, "/", null, null, "wood", "390x844", "Mozilla/5.0 (Test)", VisitClient.VisitId)));
  }

  [Fact]
  public void Thank_the_player_once_it_is_sent()
  {
    Api.Reply(HttpMethod.Post, Feedback, new SubmitFeedbackResponse(Guid.NewGuid()));
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Love it");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=feedback-thanks]")).Should().StartWith("Thanks!"));
    cut.FindAll("[data-testid=feedback-send]").Should().BeEmpty();
  }

  [Fact]
  public void Keep_the_text_and_say_so_when_sending_fails()
  {
    Api.Reply(HttpMethod.Post, Feedback, HttpStatusCode.InternalServerError);
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Cards overlap");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=feedback-error]").GetAttribute("role").Should().Be("alert"));
    cut.Find("#feedback-message").GetAttribute("value").Should().Be("Cards overlap");
    cut.FindAll("[data-testid=feedback-thanks]").Should().BeEmpty();
  }

  [Fact]
  public void Keep_the_text_when_the_server_cannot_be_reached()
  {
    Api.Unreachable(HttpMethod.Post, Feedback);
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Offline?");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=feedback-error]").Should().NotBeNull());
    cut.Find("#feedback-message").GetAttribute("value").Should().Be("Offline?");
  }

  [Fact]
  public void Send_without_the_browser_context_when_the_browser_cannot_be_asked()
  {
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js")
      .Setup<FeedbackButton.BrowserContext>("browserContext").SetException(new JSException("No browser here"));
    Navigation.NavigateTo("/");
    Api.Reply(HttpMethod.Post, Feedback, new SubmitFeedbackResponse(Guid.NewGuid()));
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Hi");
    cut.Find("[data-testid=feedback-send]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<SubmitFeedback>(HttpMethod.Post, Feedback).Should().Be(
      new SubmitFeedback("Hi", null, "/", null, null, "wood", null, null, VisitClient.VisitId)));
  }

  [Fact]
  public void Close_on_escape()
  {
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("[data-testid=feedback-dialog]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=feedback-dialog]").Should().BeEmpty();
  }

  [Fact]
  public void Close_on_cancel_without_sending()
  {
    var cut = Render<FeedbackButton>();

    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Never mind");
    cut.Find("[data-testid=feedback-cancel]").Click();

    cut.FindAll("[data-testid=feedback-dialog]").Should().BeEmpty();
    Api.Requests.Should().NotContain(r => r.PathAndQuery == Feedback);
  }

  [Fact]
  public void Move_the_focus_to_close_once_sent_and_on_again_on_escape()
  {
    Api.Reply(HttpMethod.Post, Feedback, new SubmitFeedbackResponse(Guid.NewGuid()));
    var cut = Render<FeedbackButton>();
    cut.Find("[data-testid=feedback-button]").Click();
    cut.Find("#feedback-message").Input("Love it");
    var before = JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

    cut.Find("[data-testid=feedback-send]").Click();
    cut.WaitForAssertion(() => cut.Find("[data-testid=feedback-done]"));
    cut.Render();
    JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus").Should().Be(before + 1, "CLOSE takes the focus, once");

    cut.Find("[data-testid=feedback-dialog]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=feedback-dialog]").Should().BeEmpty();
    JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus").Should().Be(before + 2, "the button gets it back");
  }
}
