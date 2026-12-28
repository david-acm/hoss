using AngleSharp.Dom;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page greets a player whose name this device remembers (owner): a short line with the name, in place of
/// the name field, picked once a page (the harness's <c>Pick</c> says which; its clock reads 20:00, an evening, in UTC).
/// It is the name field's own label, so a tap puts the focus in the field, prefilled, in the browser itself: a phone opens
/// its keyboard only for that, not for a focus the server asks for later (E2E: OpenTheNameFieldInTheTapItself). A new name
/// is remembered. A first visit shows the plain field. As soon as a name is submitted (Done, or leaving the field) it is
/// greeted there (owner): a new player by a line of their own, a known one by the page's.
/// </summary>
public sealed class GreetingShould : UiTest
{
  private void Stored(string name) => JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult(name);

  private IEnumerable<string?> Written(string key) =>
    JSInterop.Invocations["localStorage.setItem"].Where(i => (string?)i.Arguments[0] == key).Select(i => (string?)i.Arguments[1]);

  /// <summary>What a tap on the greeting does in a browser: its field takes the focus.</summary>
  private static IElement OpenTheField(IRenderedComponent<Home> cut)
  {
    cut.WaitForElement("[data-testid=greeting]");
    cut.Find("[data-testid=name-block]").FocusIn();
    return cut.Find("input#name");
  }

  [Fact]
  public void SayNoGreetingOnAFirstVisit()
  {
    var cut = Render<Home>();

    cut.FindAll("[data-testid=greeting]").Should().BeEmpty();
    cut.Find("input#name").GetAttribute("value").Should().BeNullOrEmpty();
  }

  [Fact]
  public void GreetTheRememberedNameInPlaceOfTheNameField()
  {
    Stored("Dee");

    var cut = Render<Home>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=greeting]")).Should().Be("An evening game, Dee?"));
    cut.Find("[data-testid=name-block]").ClassList.Should().Contain("greeted", "the greeting stands where the name field is");
    Session.Name.Should().Be("Dee", "the remembered name still plays");
  }

  [Theory]
  [InlineData(12, "A morning game, Dee?")]
  [InlineData(18, "An afternoon game, Dee?")]
  [InlineData(0, "An evening game, Dee?")]
  [InlineData(3, "A night game, Dee?")]
  [InlineData(9, "A morning game, Dee?")]
  public void SpeakToThePartOfTheDay(int hoursAfterEight, string line)
  {
    Clock.Advance(TimeSpan.FromHours(hoursAfterEight));
    Stored("Dee");

    var cut = Render<Home>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=greeting]")).Should().Be(line));
  }

  [Fact]
  public void SayAnAnyTimeLineToo()
  {
    Pick = count => count - 1;
    Stored("Dee");

    var cut = Render<Home>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=greeting]")).Should().Be("Shall we deal, Dee?"));
  }

  [Fact]
  public void GreetInSpanish()
  {
    Stored("Dee");

    var cut = Render<Home>(p => p.AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=greeting]")).Should().Be("¿Una partida esta noche, Dee?"));
    cut.Find("[data-testid=greeting]").GetAttribute("aria-label").Should().Be("Cambiar nombre");
  }

  [Fact]
  public void KeepTheSameLineWhileThePageIsOpen()
  {
    var picks = 0;
    Pick = count => picks++ % count;
    Stored("Dee");
    var cut = Render<Home>();
    cut.WaitForAssertion(() => cut.Find("[data-testid=greeting]"));
    var first = TextOf(cut.Find("[data-testid=greeting]"));

    Clock.Advance(TimeSpan.FromHours(12));
    cut.Render();
    cut.Render();

    TextOf(cut.Find("[data-testid=greeting]")).Should().Be(first);
    picks.Should().Be(1, "the line is picked once a page");
  }

  [Fact]
  public void BeTheNameFieldsLabelThatSaysItChangesTheName()
  {
    Stored("Dee");

    var cut = Render<Home>();

    var greeting = cut.WaitForElement("[data-testid=greeting]");
    greeting.TagName.Should().Be("LABEL", "a tap on a field's label focuses the field in the tap itself");
    greeting.GetAttribute("for").Should().Be("name");
    cut.FindAll("input#name").Should().ContainSingle("the field is already there to take the focus");
    greeting.GetAttribute("aria-label").Should().Be("Change name");
    cut.FindAll("label[for=name]").Should().ContainSingle("the field is named once");
    greeting.QuerySelectorAll("svg.greeting-edit").Should().ContainSingle("a small pencil says it can be changed");
  }

  [Fact]
  public void GiveWayToThePrefilledFieldAsItTakesTheFocus()
  {
    Stored("Dee");
    var cut = Render<Home>();

    var field = OpenTheField(cut);

    field.GetAttribute("value").Should().Be("Dee");
    cut.FindAll("[data-testid=greeting]").Should().BeEmpty();
    cut.Find("[data-testid=name-block]").ClassList.Should().NotContain("greeted");
    cut.FindAll("label[for=name]").Should().ContainSingle();
  }

  /// <summary>Types <paramref name="name"/> in the name field and leaves it, as Done or a tap elsewhere does.</summary>
  private static void Submit(IRenderedComponent<Home> cut, string name)
  {
    cut.Find("[data-testid=name-block]").FocusIn();
    cut.Find("input#name").Input(name);
    cut.Find("input#name").Blur();
    cut.Find("[data-testid=name-block]").FocusOut();
  }

  [Fact]
  public void WelcomeANewPlayerAsSoonAsTheNameIsSubmitted()
  {
    var cut = Render<Home>();

    Submit(cut, "Dee");

    TextOf(cut.Find("[data-testid=greeting]")).Should().Be("Pull up a chair, Dee.");
    cut.Find("[data-testid=name-block]").ClassList.Should().Contain("greeted");
    TextOf(cut.Find(".greeting-name")).Should().StartWith("Dee", "the name is a piece of its own, to slide from the field into the line");
  }

  [Fact]
  public void WelcomeANewPlayerInSpanish()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Words.Spanish));

    Submit(cut, "Dee");

    TextOf(cut.Find("[data-testid=greeting]")).Should().Be("Toma asiento, Dee.");
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public void KeepTheFieldWhenNoNameIsSubmitted(string typed)
  {
    var cut = Render<Home>();

    Submit(cut, typed);

    cut.FindAll("[data-testid=greeting]").Should().BeEmpty();
    cut.Find("[data-testid=name-block]").ClassList.Should().NotContain("greeted");
  }

  [Fact]
  public void KeepTheFieldForANameTheGameRefuses()
  {
    var cut = Render<Home>();

    Submit(cut, new string('x', 31));

    cut.FindAll("[data-testid=greeting]").Should().BeEmpty("the name has to be changed before it can play");
  }

  [Fact]
  public void GreetAChangedNameWithThePagesOwnLine()
  {
    Stored("Dee");
    var cut = Render<Home>();
    OpenTheField(cut);

    Submit(cut, "Deedee");

    TextOf(cut.Find("[data-testid=greeting]")).Should().Be("An evening game, Deedee?");
  }

  [Fact]
  public void WelcomeANewPlayerAgainAfterAChange()
  {
    var cut = Render<Home>();
    Submit(cut, "Dee");

    Submit(cut, "Ray");

    TextOf(cut.Find("[data-testid=greeting]")).Should().Be("Pull up a chair, Ray.");
  }

  [Fact]
  public void RememberANewPlayersNameOnlyOnceTheyPlay()
  {
    var cut = Render<Home>();

    Submit(cut, "Dee");
    Submit(cut, "Ray");

    Written(PlayerMemory.NameKey).Should().BeEmpty("the device remembers a name once it has taken a seat (the privacy page says so)");
  }

  [Theory]
  [InlineData("Maximiliana", false)]
  [InlineData("Maximiliano Alejandro Guerrero", true)]
  public void SayALongNameInSmallerLetters(string name, bool smaller)
  {
    var cut = Render<Home>();

    Submit(cut, name);

    cut.Find("[data-testid=greeting]").ClassList.Contains("long-name").Should().Be(smaller, "it keeps to two lines, so the tiles stay put");
  }

  [Fact]
  public void OfferDoneOnThePhonesKeyboard()
  {
    var cut = Render<Home>();

    cut.Find("input#name").GetAttribute("enterkeyhint").Should().Be("done");
  }

  [Fact]
  public void RememberANewNameOnceTheFieldIsLeft()
  {
    Stored("Dee");
    var cut = Render<Home>();
    var field = OpenTheField(cut);

    field.Input("Deedee");
    field.Blur();

    cut.WaitForAssertion(() => Written(PlayerMemory.NameKey).Should().Equal("Deedee"));
    Session.Name.Should().Be("Deedee");
  }

  [Fact]
  public void RememberNothingWhenTheFieldIsLeftEmpty()
  {
    Stored("Dee");
    var cut = Render<Home>();
    var field = OpenTheField(cut);

    field.Input("");
    field.Blur();

    Written(PlayerMemory.NameKey).Should().BeEmpty();
  }

  [Theory]
  [InlineData(5, DayPart.Morning)]
  [InlineData(11, DayPart.Morning)]
  [InlineData(12, DayPart.Afternoon)]
  [InlineData(17, DayPart.Afternoon)]
  [InlineData(18, DayPart.Evening)]
  [InlineData(21, DayPart.Evening)]
  [InlineData(22, DayPart.Night)]
  [InlineData(0, DayPart.Night)]
  [InlineData(4, DayPart.Night)]
  public void TellThePartsOfTheDayApart(int hour, DayPart part) => Greeter.PartOf(hour).Should().Be(part);

  [Theory]
  [InlineData("en")]
  [InlineData("es")]
  public void NameThePlayerInEveryLine(string tag)
  {
    var words = Words.For(LanguageChoice.FromTag(tag)!.Value).Landing.Greetings;

    foreach (var part in Enum.GetValues<DayPart>())
      for (var i = 0; i < words.At(part).Count; i++)
        words.At(part)[i]("Dee").Should().MatchRegex(@"^\S.* Dee[.?!]$", "the name ends the line, where it slides to");
    words.Welcome("Dee").Should().MatchRegex(@"^\S.* Dee[.?!]$");
  }
}
