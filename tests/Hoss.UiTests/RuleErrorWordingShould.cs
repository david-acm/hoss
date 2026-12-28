using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.CreateGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The player's words for every rule the server can turn a move down for (GameSession's ProblemDetails title → message),
/// rendered where the page shows an error. Any rejected call shows it the same way; here the landing page's PLAY WITH
/// FRIENDS seats the host and the seat is refused with each title in turn.
/// </summary>
public sealed class RuleErrorWordingShould : UiTest
{
  private const int Code = 555002;

  /// <summary>Every rule error and server problem the page words, with its words.</summary>
  public static TheoryData<string, string> Worded => new()
  {
    { nameof(PlayerNameRequired), "Enter your name first." },
    { nameof(PlayerNameTaken), "Someone at this table already has that name." },
    { nameof(PlayerNameTooLong), "Keep your name to 30 characters." },
    { nameof(PlayerNameNotAllowed), "Please pick a different name." },
    { nameof(TeamFull), "That team is full." },
    { nameof(PlayerNotInGame), "You're not seated in this game." },
    { nameof(PlayerAlreadyReady), "You're already ready." },
    { nameof(NotDealer), "Only the dealer deals." },
    { nameof(NotYourTurn), "It's not your turn." },
    { nameof(MustFollowSuit), "Follow the suit that was asked." },
    { nameof(CardNotInHand), "That card isn't in your hand." },
    { nameof(BidTooLow), "Bid higher than the high bid." },
    { nameof(DealerMustBid), "Everyone passed, so you must bid." },
    { nameof(DoubleHossNotAllowed), "A Double Hoss can only answer another player's Hoss." },
    { nameof(UnknownBid), "That's not a bid." },
    { nameof(WrongStage), "That can't be done right now." },
    { nameof(PartnerCardAlreadyAsked), "The swap was already asked for." },
    { nameof(InvalidPartnerRequest), "Pick what to ask for." },
    { nameof(DiscardRequired), "Pick a card to give up." },
    { nameof(NoDiscardOnSkip), "No card is given up without a swap." },
    { nameof(GameNotInPlay), "The game isn't being played right now." },
    { nameof(PlayerLeftTheGame), "You left this game. Come back to your seat first." },
    { nameof(NotAPerson), "Only a person at the table can do that." },
    { nameof(SeatNotLeft), "A bot already took that seat." },
    { nameof(SeatNotABot), "There's no bot in that seat." },
    { nameof(PlayerNotLeft), "You're already in your seat." },
    { nameof(BotsNeedAHuman), "A person has to take the last seat." },
    { ProblemTitles.SeatTokenRequired, "That seat was taken on another browser." },
    { ProblemTitles.DatabaseUnavailable, "The game server is busy. Try again in a moment." },
    { ProblemTitles.TooManyRequests, "Too many tries. Wait a minute and try again." },
  };

  /// <summary>
  /// Rule errors the game screens never meet, so they have no words of their own: the UI only sends a suit or a bot
  /// level from its own list, and the feedback form checks the message before it sends it.
  /// </summary>
  private static readonly string[] NeverMetAtTheTable =
    [nameof(UnknownSuit), nameof(UnknownBotLevel), nameof(FeedbackMessageRequired), nameof(FeedbackMessageTooLong)];

  private IRenderedComponent<Home> RefusedWith(string title)
  {
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reject(HttpMethod.Post, $"/api/games/{Code}/players", title);
    Api.Game = Game(Code);
    var cut = Render<Home>();
    cut.Find("input[placeholder='Your name']").Input("Alice");
    cut.Find("[data-testid=play-friends]").Click();
    return cut;
  }

  [Theory]
  [MemberData(nameof(Worded))]
  public void ShowTheRuleInThePlayersWords(string title, string words)
  {
    var cut = RefusedWith(title);

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Trim().Should().Be(words));
  }

  [Theory]
  [InlineData(nameof(UnknownSuit))]
  [InlineData(nameof(FeedbackMessageTooLong))]
  public void ShowARuleWithNoWordsAsSomethingWentWrong(string title)
  {
    var cut = RefusedWith(title);

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Trim().Should().Be("Something went wrong (400)."));
  }

  [Fact]
  public void WordEveryRuleErrorTheTableCanMeet()
  {
    // A new IHossError needs its words in GameSession (and a row above), or a place in NeverMetAtTheTable.
    var worded = Worded.Select(row => (string)row[0]).ToHashSet();
    var rules = typeof(IHossError).Assembly.GetTypes()
      .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHossError).IsAssignableFrom(t)).Select(t => t.Name);

    rules.Except(NeverMetAtTheTable).Should().OnlyContain(rule => worded.Contains(rule));
    NeverMetAtTheTable.Should().NotIntersectWith(worded);
  }
}
