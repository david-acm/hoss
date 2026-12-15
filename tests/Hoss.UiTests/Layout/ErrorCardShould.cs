using System.Text.RegularExpressions;
using Hoss.Ui.Layout;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Layout;

/// <summary>
/// What a player sees when the game's page stops working and reloading it by itself did not help (#211): Blazor shows
/// <c>#blazor-error-ui</c>; ours is a full-screen card in plain words with one TRY AGAIN button, the same in the iOS app
/// (src/Hoss.Shell/wwwroot/index.html, a copy) and on the website (App.razor renders the component). Its script
/// (Layout/ErrorCard.razor.js) reloads the page by itself first, once a minute at most; RecoverShould (E2E) checks that
/// in a browser.
/// </summary>
public sealed partial class ErrorCardShould : UiTest
{
  private const string ShellPage = "src/Hoss.Shell/wwwroot/index.html";
  private const string WebApp = "src/Hoss.Web/Components/App.razor";

  [Fact]
  public void Say_in_plain_words_that_the_game_needs_a_moment()
  {
    var cut = Render<ErrorCard>();

    var card = cut.Find("#blazor-error-ui");
    card.QuerySelector(".recover-title")!.TextContent.Should().Be("HOSS NEEDS A MOMENT");
    card.QuerySelector(".recover-detail")!.TextContent.Should()
      .Be("Something went wrong while the game was in the background. If you were playing, your seat is kept.");
  }

  [Fact]
  public void Keep_technical_words_off_the_screen()
  {
    var cut = Render<ErrorCard>();

    cut.Find("#blazor-error-ui").TextContent.Should()
      .NotContainAny(["error", "Error", "exception", "Exception", "unhandled", "Reload", "Blazor"]);
  }

  [Fact]
  public void Offer_one_button_that_tries_again()
  {
    var cut = Render<ErrorCard>();

    var buttons = cut.FindAll("#blazor-error-ui button");
    buttons.Should().ContainSingle();
    buttons[0].TextContent.Should().Be("TRY AGAIN");
    buttons[0].GetAttribute("type").Should().Be("button");
    buttons[0].ClassList.Should().Contain("reload", "Blazor's own error handling reloads the page from a .reload too");
  }

  [Fact]
  public void Tell_a_screen_reader_it_is_a_dialog_that_needs_attention()
  {
    var cut = Render<ErrorCard>();

    var card = cut.Find("#blazor-error-ui");
    card.GetAttribute("role").Should().Be("alertdialog");
    card.GetAttribute("aria-modal").Should().Be("true");
    cut.Find("#" + card.GetAttribute("aria-labelledby")).TextContent.Should().Be("HOSS NEEDS A MOMENT");
    cut.Find("#" + card.GetAttribute("aria-describedby")).ClassList.Should().Contain("recover-detail");
  }

  [Fact]
  public void Paint_with_the_wooden_table_when_the_theme_never_did()
  {
    // The card can show on a page that failed before HossThemeProvider painted (no --hoss-* variables yet): it
    // carries the wooden table's values for every token it uses, at the lowest specificity, so the theme wins once
    // it is there.
    var cut = Render<ErrorCard>();
    var ground = cut.Find("style#hoss-recover-ground").TextContent;

    ground.Should().StartWith(":where(:root) {");
    var wood = Declarations(HossThemes.Wood.CssVariables);
    var used = Variable().Matches(File.ReadAllText(Path.Combine(Repository.Root(), "src/Hoss.Ui/Layout/ErrorCard.razor.css")))
      .Select(m => m.Groups[1].Value).Distinct().ToList();
    used.Should().NotBeEmpty();
    foreach (var name in used.Where(n => !n.StartsWith("--hoss-safe-", StringComparison.Ordinal)))
      ground.Should().Contain($"{name}: {wood[name]};", $"the card uses {name}");
  }

  [Fact]
  public void Be_the_same_card_in_the_app_as_on_the_web()
  {
    var cut = Render<ErrorCard>();
    var shell = File.ReadAllText(Path.Combine(Repository.Root(), ShellPage));
    var start = shell.IndexOf(StartMark, StringComparison.Ordinal);
    var end = shell.IndexOf(EndMark, StringComparison.Ordinal);
    start.Should().BePositive($"{ShellPage} marks its copy of the card with {StartMark}");
    end.Should().BeGreaterThan(start);

    var copy = shell[(start + StartMark.Length)..end];

    Normalized(copy).Should().Be(Normalized(cut.Markup),
      $"{ShellPage} carries ErrorCard's markup as rendered (copy it from a test's cut.Markup when the card changes)");
    File.ReadAllText(Path.Combine(Repository.Root(), WebApp)).Should().Contain("<ErrorCard />");
  }

  [Fact]
  public void Bring_its_script_that_reloads_the_page_by_itself()
  {
    var cut = Render<ErrorCard>();

    cut.Find("script").GetAttribute("src").Should().Be("_content/Hoss.Ui/Layout/ErrorCard.razor.js");
    File.Exists(Path.Combine(Repository.Root(), "src/Hoss.Ui/Layout/ErrorCard.razor.js")).Should().BeTrue();
  }

  [Fact]
  public void Come_on_gently_and_hold_still_with_reduced_motion()
  {
    var css = File.ReadAllText(Path.Combine(Repository.Root(), "src/Hoss.Ui/Layout/ErrorCard.razor.css"));

    css.Should().Contain("animation:").And.Contain("@media (prefers-reduced-motion: reduce)");
  }

  [Fact]
  public void Replace_blazors_default_banner_in_the_app()
  {
    var shell = File.ReadAllText(Path.Combine(Repository.Root(), ShellPage));

    shell.Should().NotContain("Close Hoss and open it again").And.NotContain("class=\"dismiss\"");
    Regex.Matches(shell, "id=\"blazor-error-ui\"").Should().ContainSingle();
  }

  private const string StartMark = "<!-- ErrorCard (Hoss.Ui/Layout/ErrorCard.razor), as rendered: -->";
  private const string EndMark = "<!-- /ErrorCard -->";

  private static string Normalized(string markup) => Whitespace().Replace(markup, " ").Replace("> <", "><").Trim();

  private static Dictionary<string, string> Declarations(string css) =>
    css.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
      .Select(d => d.Split(':', 2))
      .Where(p => p.Length == 2)
      .ToDictionary(p => p[0].Trim(), p => p[1].Trim());

  [GeneratedRegex(@"var\((--hoss-[a-z0-9-]+)")]
  private static partial Regex Variable();

  [GeneratedRegex(@"\s+")]
  private static partial Regex Whitespace();
}
