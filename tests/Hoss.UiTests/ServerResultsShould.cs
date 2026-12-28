using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table plays by the server's results (docs/decisions/0010-server-sends-results.md): the cards it may tap, the bids
/// it offers and the card crowned WINNING are what the reply says, never worked out by the app. So a rule changed on the
/// server is followed at once, by every build that reads these fields.
/// </summary>
public sealed class ServerResultsShould : UiTest
{
  private const int Ana = 1;

  private static GameResponse AsGiven(GameResponse game, IReadOnlyList<Card>? plays = null, IReadOnlyList<Bid>? bids = null, int? winning = null) =>
    game with { LegalPlays = plays ?? [], LegalBids = bids ?? [], WinningSeat = winning };

  [Fact]
  public void Make_playable_exactly_the_cards_the_server_lists()
  {
    // The follow-suit rule would allow K♠ and 10♠; the server says only 10♠.
    var view = TableView.For(AsGiven(AnasTurnToFollowSpades(), plays: Cards("10S"), winning: 3), Ana);

    view.Playable.Should().BeEquivalentTo(Cards("10S"));
  }

  [Fact]
  public void Make_nothing_playable_when_the_server_lists_no_card()
  {
    TableView.For(AsGiven(AnasTurnToFollowSpades(), winning: 3), Ana).Playable.Should().BeEmpty();
  }

  [Fact]
  public void Offer_exactly_the_bids_the_server_lists()
  {
    var view = TableView.For(AsGiven(AnasBidToBeatThree(), bids: [Bid.Pass, Bid.Six]), Ana);

    view.LegalBids.Should().Equal(Bid.Pass, Bid.Six);
  }

  [Fact]
  public void Crown_the_seat_the_server_names_as_winning()
  {
    // By the rules Dee's A♠ would win; the server names Cy (seat 2).
    var view = TableView.For(AsGiven(AnasTurnToFollowSpades(), plays: Cards("KS", "10S"), winning: 2), Ana);

    view.WinningSeat.Should().Be(2);
    view.Status.Detail.Should().Be("Your team is winning this trick");
  }

  [Fact]
  public void Take_a_tap_only_on_a_card_the_server_lists()
  {
    Api.ResultsAsGiven = true;
    Api.Game = AsGiven(AnasTurnToFollowSpades(), plays: Cards("10S"), winning: 3);
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));

    cut.Find("[data-testid=card-KS]").Click();

    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void Show_on_the_pad_only_the_bids_the_server_lists()
  {
    Api.ResultsAsGiven = true;
    Api.Game = AsGiven(AnasBidToBeatThree(), bids: [Bid.Pass, Bid.Six]);
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bid-pad] button:not([disabled])").Select(b => b.GetAttribute("data-testid"))
      .Should().Equal("bid-Pass", "bid-Six"));
  }

  [Theory]
  [InlineData("Trumps.LegalPlays")]
  [InlineData("BidRules.Legal")]
  [InlineData("Trumps.WinningPlay")]
  [InlineData("HandStrength.Tricks")]
  [InlineData("HandStrength.Best")]
  public void Never_work_out_the_legal_moves_or_the_advice_in_the_app(string rule)
  {
    var root = AppContext.BaseDirectory;
    while (!File.Exists(Path.Join(root, "Hoss.sln")))
      root = Path.GetDirectoryName(root)!;

    Directory.EnumerateFiles(Path.Join(root, "src", "Hoss.Ui"), "*.*", SearchOption.AllDirectories)
      .Where(f => (f.EndsWith(".cs", StringComparison.Ordinal) || f.EndsWith(".razor", StringComparison.Ordinal))
        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
      .Where(f => File.ReadAllText(f).Contains(rule + "(", StringComparison.Ordinal))
      .Should().BeEmpty("the server sends the legal moves (GameResponse.LegalPlays, LegalBids), who is winning (WinningSeat) and the advice (Advice)");
  }
}
