using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// Changing a seated bot's level in the lobby: its level is a button for a seated player, which asks in the sheet + ADD BOT
/// asks in, the level it has now marked NOW; everyone's lobby follows, and a game that starts meanwhile takes everyone along.
/// </summary>
public sealed class LobbyBotLevelShould : UiTest
{
  private const int Code = 4242;
  private const string Change = "/api/games/4242/players/1/bot-level";

  private IRenderedComponent<Lobby> Open(int? playerId = 1, Words? words = null)
  {
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    return Render<Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(words ?? Words.English));
  }

  private static PlayerView Bot(int id, string name, int seat, BotLevel level) => Player(id, name, seat, ready: true) with { Bot = level };

  /// <summary>Alice (US) and Ada, a bot of THEM on seat 1 at <paramref name="level"/>.</summary>
  private static GameResponse WithAda(BotLevel level) => Game(Code, Player(1, "Alice", 0), Bot(2, "Ada", 1, level));

  private static IRenderedComponent<Lobby> AskAda(IRenderedComponent<Lobby> cut)
  {
    cut.WaitForElement("[data-testid=change-level-1]").Click();
    cut.WaitForElement("[data-testid=bot-level-Easy]");
    return cut;
  }

  private void ScriptAChange() =>
    Api.Reply(HttpMethod.Post, Change, new { gameId = Code, seat = 1, name = "Ada", level = "Medium" });

  private int Changes => Api.Requests.Count(r => r.Method == HttpMethod.Post && r.PathAndQuery == Change);

  [Fact]
  public void Make_a_bot_s_level_a_button_for_a_seated_player()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0), Bot(2, "Ada", 1, BotLevel.Easy), Bot(3, "Bix", 2, BotLevel.Medium));

    var cut = Open();

    var ada = cut.WaitForElement("[data-testid=seat-1] [data-testid=change-level-1]");
    TextOf(ada).Should().Be("EASY");
    ada.GetAttribute("aria-label").Should().Be("Ada, Easy bot. Change level");
    ada.GetAttribute("aria-haspopup").Should().Be("dialog");
    cut.Find("[data-testid=seat-2] [data-testid=change-level-2]").GetAttribute("aria-label").Should().Be("Bix, Medium bot. Change level");
    cut.FindAll("[data-testid=seat-0] button").Should().BeEmpty("a person has no level");
  }

  [Fact]
  public void Only_show_the_level_to_someone_who_has_not_sat_down()
  {
    Api.Game = WithAda(BotLevel.Easy);

    var cut = Open(playerId: null);

    TextOf(cut.WaitForElement("[data-testid=seat-1] [data-testid=bot-marker]")).Should().Be("EASY");
    cut.FindAll("[data-testid^=change-level-]").Should().BeEmpty();
  }

  [Fact]
  public void Ask_in_the_same_sheet_with_the_level_it_has_marked()
  {
    JSInterop.Setup<string?>("localStorage.getItem", BotLevelMemory.StorageKey).SetResult("Medium");
    Api.Game = WithAda(BotLevel.Easy);

    var cut = AskAda(Open());

    var sheet = cut.Find("[data-testid=bot-level-sheet]");
    TextOf(sheet.QuerySelector("h2")!).Should().Be("CHANGE LEVEL");
    TextOf(sheet).Should().Contain("Pick how Ada plays.");
    TextOf(cut.Find("[data-testid=bot-level-Easy] [data-testid=level-now]")).Should().Be("NOW");
    cut.Find("[data-testid=bot-level-Easy]").GetAttribute("data-highlighted").Should().Be("true");
    cut.FindAll("[data-testid=last-time]").Should().BeEmpty("the last pick means nothing to a bot that already has a level");
    cut.FindAll("[data-testid=bot-level-Hard]").Should().BeEmpty("Hard is offered only with its flag");
    Changes.Should().Be(0);
  }

  [Fact]
  public void Offer_hard_with_its_flag()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.HardBot] = true });
    Api.Game = WithAda(BotLevel.Easy);

    AskAda(Open()).Find("[data-testid=bot-level-Hard]");
  }

  [Fact]
  public void Send_the_seat_and_level_and_show_the_bot_at_it()
  {
    Api.Game = WithAda(BotLevel.Easy);
    ScriptAChange();
    var cut = AskAda(Open());

    Api.Game = WithAda(BotLevel.Medium);
    cut.Find("[data-testid=bot-level-Medium]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=change-level-1]")).Should().Be("MEDIUM"));
    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    var body = Api.BodyOf<JsonElement>(HttpMethod.Post, Change);
    (body.GetProperty("seat").GetInt32(), body.GetProperty("level").GetString()).Should().Be((1, "Medium"));
  }

  [Fact]
  public void Send_nothing_for_the_level_it_already_has()
  {
    Api.Game = WithAda(BotLevel.Easy);
    var cut = AskAda(Open());

    cut.Find("[data-testid=bot-level-Easy]").Click();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty());
    Changes.Should().Be(0);
  }

  [Fact]
  public void Give_the_focus_back_to_the_bot_when_the_sheet_closes()
  {
    Api.Game = WithAda(BotLevel.Easy);
    var cut = AskAda(Open());
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 1);   // the sheet, as it opened

    cut.Find("[data-testid=bot-level-close]").Click();

    cut.WaitForAssertion(() => JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2));
    cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty();
    Changes.Should().Be(0);
  }

  [Fact]
  public async Task Follow_someone_else_s_change_in_the_seat_and_in_an_open_sheet()
  {
    Api.Game = WithAda(BotLevel.Easy);
    var cut = AskAda(Open());

    Api.Game = WithAda(BotLevel.Medium);
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=change-level-1]")).Should().Be("MEDIUM"));
    cut.Find("[data-testid=bot-level-Medium] [data-testid=level-now]");
  }

  [Fact]
  public async Task Take_a_player_with_the_sheet_open_to_the_table_when_the_game_starts()
  {
    Api.Game = WithAda(BotLevel.Easy);
    var cut = AskAda(Open());

    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true), Bot(2, "Ada", 1, BotLevel.Easy), Player(3, "Carol", 2, ready: true), Bot(4, "Bix", 3, BotLevel.Easy))
      with { Stage = GameStage.ReadyToDeal };
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1"));
  }

  [Fact]
  public async Task Take_a_player_still_adding_a_bot_to_the_table_when_someone_else_s_bot_starts_the_game()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true), Bot(2, "Ada", 1, BotLevel.Easy), Player(3, "Carol", 2, ready: true));
    var cut = Open();
    cut.WaitForElement("[data-testid=add-bot-EastWest]").Click();
    cut.WaitForElement("[data-testid=bot-level-sheet]");

    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true), Bot(2, "Ada", 1, BotLevel.Easy), Player(3, "Carol", 2, ready: true), Bot(4, "Bix", 3, BotLevel.Easy))
      with { Stage = GameStage.ReadyToDeal };
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Code}/play?playerId=1"));
  }

  [Fact]
  public async Task Close_the_sheet_on_back_without_asking_to_leave()
  {
    Api.Game = WithAda(BotLevel.Easy);
    var cut = AskAda(Open());

    await cut.InvokeAsync(() => Navigation.NavigateTo("/"));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bot-level-sheet]").Should().BeEmpty());
    cut.FindAll("[data-testid=leave-guard]").Should().BeEmpty();
    Navigation.Uri.Should().EndWith($"/games/{Code}?playerId=1");
  }

  [Fact]
  public void Say_why_a_change_was_refused()
  {
    Api.Game = WithAda(BotLevel.Easy);
    Api.Reject(HttpMethod.Post, Change, nameof(WrongStage));
    var cut = AskAda(Open());

    cut.Find("[data-testid=bot-level-Medium]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=error]")).Should().Be("That can't be done right now."));
  }

  [Fact]
  public void Ask_in_Spanish()
  {
    Api.Game = WithAda(BotLevel.Easy);

    var cut = Open(words: Words.Spanish);

    cut.WaitForElement("[data-testid=change-level-1]").GetAttribute("aria-label").Should().Be("Ada, Bot fácil. Cambiar nivel");
    AskAda(cut);
    TextOf(cut.Find(".sheet-title")).Should().Be("CAMBIAR NIVEL");
    TextOf(cut.Find(".sheet-line")).Should().Be("Elige cómo juega Ada.");
    TextOf(cut.Find("[data-testid=level-now]")).Should().Be("AHORA");
  }
}
