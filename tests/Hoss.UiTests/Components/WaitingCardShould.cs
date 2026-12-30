using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Components;

/// <summary>What a player sees while the server wakes: one friendly line at a time, each with its own scene.</summary>
public sealed class WaitingCardShould : UiTest
{
  private static string LineOf(IRenderedComponent<WaitingCard> cut) => TextOf(cut.Find("[data-testid=waiting-line]"));

  private static string? SceneOf(IRenderedComponent<WaitingCard> cut) => cut.Find("[data-scene]").GetAttribute("data-scene");

  private void NextLine(IRenderedComponent<WaitingCard> cut, string from)
  {
    Clock.Advance(WaitingCard.LineFor);
    cut.WaitForAssertion(() => LineOf(cut).Should().NotBe(from));
  }

  [Fact]
  public void StartWithTheTableTheCardsAndTheBots()
  {
    var cut = Render<WaitingCard>();

    var told = new List<(string, string?)> { (LineOf(cut), SceneOf(cut)) };
    for (var i = 0; i < 2; i++)
    {
      NextLine(cut, LineOf(cut));
      told.Add((LineOf(cut), SceneOf(cut)));
    }

    told.Should().Equal(("We're setting up the table...", "table"), ("Shuffling the cards...", "shuffle"), ("Waking the bots...", "bots"));
  }

  [Fact]
  public void TellEverySceneOnceAndStayWithTheLast()
  {
    var cut = Render<WaitingCard>();
    var scenes = new List<string?> { SceneOf(cut) };

    for (var i = 1; i < Enum.GetValues<WaitingScene>().Length; i++)
    {
      NextLine(cut, LineOf(cut));
      scenes.Add(SceneOf(cut));
    }

    scenes.Should().OnlyHaveUniqueItems();
    Clock.Advance(TimeSpan.FromMinutes(1));
    LineOf(cut).Should().Be("Still dealing with it. Thanks for waiting!");
    Clock.Waiting.Should().BeFalse("nothing is left to change");
  }

  [Fact]
  public void SayItInSpanish()
  {
    var cut = Render<WaitingCard>(p => p.AddCascadingValue(Words.Spanish));

    LineOf(cut).Should().Be("Estamos poniendo la mesa...");
  }

  [Fact]
  public void OfferAWayToSupportHossWithTheTipJarOn()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    var asked = 0;
    var cut = Render<WaitingCard>(p => p.Add(c => c.OnSupport, () => asked++));

    TextOf(cut.Find("[data-testid=waiting-support-line]")).Should().Be("This wait's on us. Your support helps keep Hoss fast.");
    cut.Find("[data-testid=waiting-support]").Click();

    asked.Should().Be(1);
  }

  [Fact]
  public void SayNothingOfSupportWithTheTipJarOff()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = false });

    Render<WaitingCard>().FindAll("[data-testid=waiting-support]").Should().BeEmpty();
  }

  [Fact]
  public void SayNothingOfSupportWithNoWayToTip()
  {
    Services.AddSingleton(new Tips());
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });

    Render<WaitingCard>().FindAll("[data-testid=waiting-support]").Should().BeEmpty();
  }

  [Fact]
  public void NotAskAPlayerWhoHasTipped()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");

    Render<WaitingCard>().FindAll("[data-testid=waiting-support]").Should().BeEmpty();
  }

  /// <summary>The iOS app opens the site's help in Safari with from=ios (ExternalLinks): no Ko-fi there (issue 305).</summary>
  [Fact]
  public void OfferNoOutsideLinkOnASitePageTheAppOpened()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    Navigation.NavigateTo("/support?from=ios");

    Render<WaitingCard>().FindAll("[data-testid=waiting-support]").Should().BeEmpty();
  }

  /// <summary>A tip doesn't shorten the wait the player is in, so no language may say that it does.</summary>
  [Theory]
  [InlineData("en", "This wait's on us.")]
  [InlineData("es", "Esta espera va por nuestra cuenta.")]
  public void NotPromiseThatATipShortensThisWait(string tag, string honest) =>
    Words.For(LanguageChoice.FromTag(tag)!.Value).Waiting.Support.Should().StartWith(honest);
}
