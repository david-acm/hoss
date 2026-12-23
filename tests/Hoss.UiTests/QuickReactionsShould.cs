using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.QuickReactions;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// Quick reactions at the table (the QuickReactions flag): your badge opens a fan of fixed reactions; the one you pick goes to the
/// hub with your seat's token, and what anyone says comes back from the hub as a bubble by their seat. With the flag off
/// the badge is the plain badge of before and nothing said shows. Ana sits at seat 0, Ben (seat 1) on her left.
/// </summary>
public sealed class QuickReactionsShould : UiTest
{
  private const int Ana = 1;
  private const string Reminder = "./_content/Hoss.Ui/hoss-reminder.js";

  private void QuickReactionsOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.QuickReactions] = true });

  private IRenderedComponent<Game> Open(GameResponse? game = null)
  {
    Api.Game = game ?? AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=my-badge]"));
    return cut;
  }

  private static Task Said(IRenderedComponent<Game> cut, FakeHub hub, int seat, string reaction, BotReply? reply = null) =>
    cut.InvokeAsync(() => hub.PushReactedAsync(new ReactionSent(Code, seat, reaction, reply)));

  [Fact]
  public void KeepThePlainBadgeWithTheFlagOff()
  {
    var cut = Open();

    cut.Find("[data-testid=my-badge]").TagName.Should().Be("SPAN");
    cut.FindAll("[data-testid=reaction-fan]").Should().BeEmpty();
  }

  [Fact]
  public async Task ShowNothingSaidWithTheFlagOff()
  {
    var cut = Open();

    await Said(cut, Hub, seat: 1, QuickReactions.Nice);

    cut.FindAll("[data-testid=reaction]").Should().BeEmpty();
  }

  [Fact]
  public void OpenTheFanFromYourOwnBadge()
  {
    QuickReactionsOn();
    var cut = Open();

    var badge = cut.Find("[data-testid=my-badge]");
    badge.TagName.Should().Be("BUTTON");
    badge.GetAttribute("aria-expanded").Should().Be("false");
    badge.Click();

    cut.Find("[data-testid=my-badge]").GetAttribute("aria-expanded").Should().Be("true");
    cut.FindAll("[data-testid=reaction-fan] button").Select(TextOf).Should()
      .Equal("Nice!", "Sorry, partner", "Well played", "Oops", "👀", "😅", "🎉", "Your turn!",
        "Jiminy Christmas!", "Good night nurse!", "For Pete's sake!", "Bless your heart.");
  }

  [Fact]
  public void GiveYourBadgeASpeechTailWhenYouCanSaySomething()
  {
    QuickReactionsOn();
    var cut = Open();

    var badge = cut.Find("[data-testid=my-badge]");
    badge.ClassList.Should().Contain("reacts");
    badge.QuerySelector("[data-testid=speech-tail]")!.GetAttribute("aria-hidden").Should().Be("true");
    TextOf(badge).Should().Be("ANA", "the tail is drawn, not written");
  }

  [Fact]
  public void DrawNoSpeechTailOnThePlainBadge()
  {
    var cut = Open();

    cut.FindAll("[data-testid=speech-tail]").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheTurnRingBesideTheSpeechTailOnYourMove()
  {
    QuickReactionsOn();
    var cut = Open();   // Ana's turn to follow spades

    var badge = cut.Find("[data-testid=my-badge]");
    badge.ClassList.Should().Contain(["turn", "reacts"]);
    badge.QuerySelectorAll("[data-testid=speech-tail]").Should().ContainSingle();
  }

  [Fact]
  public void SendThePickedReactionWithYourSeatAndCloseTheFan()
  {
    QuickReactionsOn();
    var cut = Open();
    cut.Find("[data-testid=my-badge]").Click();

    cut.Find("[data-testid=quick-well-played]").Click();

    Hub.Reactions.Should().ContainSingle().Which.Should().Be((Code, Ana, (string?)null, QuickReactions.WellPlayed));
    cut.FindAll("[data-testid=reaction-fan]").Should().BeEmpty();
  }

  [Fact]
  public void LetTheReactionsWaitThreeSecondsAfterOne()
  {
    QuickReactionsOn();
    var cut = Open();
    cut.Find("[data-testid=my-badge]").Click();
    cut.Find("[data-testid=quick-nice]").Click();

    cut.Find("[data-testid=my-badge]").Click();
    cut.Find("[data-testid=quick-oops]").HasAttribute("disabled").Should().BeTrue();

    Clock.Advance(QuickReactions.Gap);
    cut.WaitForAssertion(() => cut.Find("[data-testid=quick-oops]").HasAttribute("disabled").Should().BeFalse());
  }

  [Fact]
  public void CloseTheFanWithATapOutside()
  {
    QuickReactionsOn();
    var cut = Open();
    cut.Find("[data-testid=my-badge]").Click();

    cut.Find("[data-testid=reaction-fan-scrim]").Click();

    cut.FindAll("[data-testid=reaction-fan]").Should().BeEmpty();
    Hub.Reactions.Should().BeEmpty();
  }

  [Fact]
  public void OfferNoFanToASpectator()
  {
    QuickReactionsOn();
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play");

    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    cut.FindAll("[data-testid=my-badge]").Should().BeEmpty();
  }

  [Fact]
  public async Task PopWhatASeatSaidByThatSeat()
  {
    QuickReactionsOn();
    var cut = Open();

    await Said(cut, Hub, seat: 1, QuickReactions.SorryPartner);

    var bubble = cut.Find("[data-testid=reaction]");
    bubble.GetAttribute("data-spot").Should().Be("left");
    bubble.GetAttribute("data-kind").Should().Be("Quick");
    TextOf(bubble).Should().Be("Ben: Sorry, partner");
  }

  [Fact]
  public async Task PopYourOwnReactionByYourBadge()
  {
    QuickReactionsOn();
    var cut = Open();

    await Said(cut, Hub, seat: 0, QuickReactions.Party);

    var bubble = cut.Find("[data-testid=reaction]");
    bubble.GetAttribute("data-spot").Should().Be("bottom");
    bubble.QuerySelector(".words")!.GetAttribute("aria-label").Should().Be("Hooray!");
  }

  [Fact]
  public async Task ShowNothingSaidWithTheReactionsSwitchOff()
  {
    QuickReactionsOn();
    Settings.SetReactions(false);
    var cut = Open();

    await Said(cut, Hub, seat: 1, QuickReactions.Nice);

    cut.FindAll("[data-testid=reaction]").Should().BeEmpty();
  }

  [Fact]
  public async Task PopABotsAnswerAMomentLater()
  {
    QuickReactionsOn();
    var cut = Open();

    await Said(cut, Hub, seat: 0, QuickReactions.WellPlayed, new BotReply(2, QuickReactions.Nice));
    cut.FindAll("[data-testid=reaction]").Should().ContainSingle();

    Clock.Advance(TableReactions.ReplyAfter);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=reaction][data-spot=top]").Should().ContainSingle()
      .Which.QuerySelector(".words")!.TextContent.Should().Be("Nice!"));
  }

  [Fact]
  public async Task IgnoreAReactionThisBuildDoesNotKnow()
  {
    QuickReactionsOn();
    var cut = Open();

    await Said(cut, Hub, seat: 1, "a-newer-reaction");

    cut.FindAll("[data-testid=reaction]").Should().BeEmpty();
  }

  [Fact]
  public async Task BringYourRemindForwardWhenSomeoneSaysYourTurn()
  {
    QuickReactionsOn();
    var reminder = ReminderModule();
    var cut = Open();
    cut.WaitForAssertion(() => reminder.VerifyInvoke("remind"));

    await Said(cut, Hub, seat: 1, QuickReactions.YourTurn);
    await Said(cut, Hub, seat: 3, QuickReactions.YourTurn);

    cut.WaitForAssertion(() => reminder.Invocations.Count(i => i.Identifier == "poke").Should().Be(1, "once per move"));
  }

  [Fact]
  public async Task NotRemindYouWhenTheTableWaitsOnSomeoneElse()
  {
    QuickReactionsOn();
    var reminder = ReminderModule();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    await Said(cut, Hub, seat: 2, QuickReactions.YourTurn);

    reminder.Invocations.Should().NotContain(i => i.Identifier == "poke");
  }

  [Fact]
  public async Task NotRemindYouOfYourOwnNudge()
  {
    QuickReactionsOn();
    var reminder = ReminderModule();
    var cut = Open();
    cut.WaitForAssertion(() => reminder.VerifyInvoke("remind"));

    await Said(cut, Hub, seat: 0, QuickReactions.YourTurn);

    reminder.Invocations.Should().NotContain(i => i.Identifier == "poke");
  }

  private BunitJSModuleInterop ReminderModule()
  {
    var reminder = JSInterop.SetupModule(Reminder);
    reminder.SetupVoid("remind", _ => true).SetVoidResult();
    reminder.SetupVoid("stop", _ => true).SetVoidResult();
    reminder.SetupVoid("poke", _ => true).SetVoidResult();
    return reminder;
  }
}
