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
/// is remembered. A first visit shows the plain field.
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

  [Fact]
  public void KeepTheFieldOnceItIsLeft()
  {
    Stored("Dee");
    var cut = Render<Home>();
    OpenTheField(cut);

    cut.Find("[data-testid=name-block]").FocusOut();

    cut.FindAll("[data-testid=greeting]").Should().BeEmpty();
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
        new Greeting(part, i).For(words, "Dee").Should().Contain("Dee");
  }
}
