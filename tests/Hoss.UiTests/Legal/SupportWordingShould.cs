using System.Text.Json;
using System.Text.RegularExpressions;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Layout;
using Hoss.Ui.Pages;
using Hoss.Ui.Pages.Legal;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The support page tells players which buttons to press, so every control it names in quotes must be one the game
/// shows, written as the game writes it: the landing page (with a game to go back to, its question before a new one, and with the code field open),
/// the lobby, the corner bar with its feedback dialog and settings sheet open, and the game info sheet. A renamed
/// button fails here instead of leaving the page pointing at something that is gone.
/// </summary>
public sealed partial class SupportWordingShould : UiTest
{
  [GeneratedRegex("[\"“]([^\"”]+)[\"”]")]
  private static partial Regex Quoted();

  [Fact]
  public void NameOnlyControlsTheGameShowsAndAsItWritesThem()
  {
    var page = Render<Support>();
    var text = string.Join(" ", page.Nodes.Select(n => n.TextContent));
    var named = Quoted().Matches(text)
      .Select(m => m.Groups[1].Value.Trim())
      .ToList();
    var labels = LabelsOnScreen();

    named.Should().NotBeEmpty("the page walks players through the game's own controls");
    string.Join(", ", named.Where(n => !labels.Contains(n))).Should().BeEmpty("the support page names only controls the game has, as written in the game");
  }

  /// <summary>The text, placeholder and accessible name of every element on the screens the support page talks about.</summary>
  private HashSet<string> LabelsOnScreen()
  {
    var labels = new HashSet<string>(StringComparer.Ordinal);
    void Collect(IEnumerable<AngleSharp.Dom.IElement> screen)
    {
      foreach (var element in screen)
      {
        labels.Add(TextOf(element));
        foreach (var attribute in new[] { "placeholder", "aria-label", "title" })
          if (element.GetAttribute(attribute) is { } value)
            labels.Add(value.Trim());
      }
    }

    // The landing page with a game to go back to, then with the code field open.
    JSInterop.Setup<string?>("localStorage.getItem", SeatMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Ana", null), JsonSerializerOptions.Web));
    Api.Game = AnasTurnToFollowSpades();
    var home = Render<Home>();
    home.WaitForAssertion(() => home.Find("[data-testid=resume-strip]"));
    Collect(home.FindAll("*"));
    home.Find("[data-testid=show-join]").Click();
    Collect(home.FindAll("*"));   // the question first: RESUME or START NEW
    home.Find("[data-testid=resume-ask-new]").Click();
    Collect(home.FindAll("*"));

    // The lobby, before the viewer sits down.
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");
    var lobby = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    lobby.WaitForAssertion(() => lobby.Find("[data-testid=game-code]"));
    Collect(lobby.FindAll("*"));

    // The corner bar, with the feedback dialog and then the settings sheet open.
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js");
    var corner = Render<CornerBar>();
    corner.Find("[data-testid=feedback-button]").Click();
    Collect(corner.FindAll("*"));
    corner.Find("[data-testid=feedback-cancel]").Click();
    corner.Find("[data-testid=settings-button]").Click();
    Collect(corner.FindAll("*"));

    // The game info sheet (the ⓘ at the table).
    Collect(Render<GameInfoSheet>(p => p
      .Add(s => s.Open, true)
      .Add(s => s.View, TableView.For(AnasTurnToFollowSpades(), 1))).FindAll("*"));

    return labels;
  }
}
