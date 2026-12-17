using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// While a landing field has the focus (the owner, reviewing the landing page), the page is marked as typing (<c>typing-code</c> or
/// <c>typing-name</c> on <c>.landing</c>), so on a phone its CSS keeps only the sign and that field, and the on-screen
/// keyboard never hides the field or its error. The mark goes as the field loses the focus or the code joins; on a
/// desktop the CSS ignores it (TypingAboveTheKeyboardShould, E2E).
/// </summary>
public sealed class TypingAboveTheKeyboardShould : UiTest
{
  private const int Code = 654321;

  private static string LandingClass(IRenderedComponent<Home> cut) => cut.Find(".landing").GetAttribute("class") ?? "";

  [Fact]
  public void MarkTheLandingWhileTheCodeFieldHasTheFocus()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=code-join]").FocusIn();

    LandingClass(cut).Should().Contain("typing").And.Contain("typing-code");
  }

  [Fact]
  public void PutTheLandingBackAsTheCodeFieldLosesTheFocus()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=code-join]").FocusIn();

    cut.Find("[data-testid=code-join]").FocusOut();

    LandingClass(cut).Should().NotContain("typing");
  }

  [Fact]
  public void StayTypingWhileAWrongCodeIsShown()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=code-join]").FocusIn();

    cut.Find("input#code").Input("999999");

    cut.WaitForElement("[data-testid=code-error]");
    LandingClass(cut).Should().Contain("typing-code", "the error shows above the keyboard too");
  }

  [Fact]
  public void PutTheLandingBackAsTheCodeJoins()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Render<Home>();
    cut.Find("[data-testid=code-join]").FocusIn();

    cut.Find("input#code").Input(Code.ToString());

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be($"http://localhost/games/{Code}"));
    LandingClass(cut).Should().NotContain("typing");
  }

  [Fact]
  public void LeaveTheLandingAsItIsWithoutAFocusedField()
  {
    var cut = Render<Home>();

    LandingClass(cut).Should().NotContain("typing");
  }

  [Fact]
  public void MarkTheLandingWhileTheNameFieldHasTheFocus()
  {
    var cut = Render<Home>();

    cut.Find("[data-testid=name-block]").FocusIn();

    LandingClass(cut).Should().Contain("typing").And.Contain("typing-name");
  }

  [Fact]
  public void MarkTheLandingAsTheGreetingOpensTheNameField()
  {
    JSInterop.Setup<string?>("localStorage.getItem", PlayerMemory.NameKey).SetResult("Dee");
    var cut = Render<Home>();
    cut.WaitForElement("[data-testid=greeting]").Click();

    cut.WaitForElement("[data-testid=name-block]").FocusIn();

    LandingClass(cut).Should().Contain("typing-name");
    cut.Find("[data-testid=name-block]").FocusOut();
    LandingClass(cut).Should().NotContain("typing");
  }

  private const string CodeFieldModule = "./_content/Hoss.Ui/hoss-code-field.js";

  [Fact]
  public void HandTheLandingToTheCodeFieldsMove()
  {
    var module = JSInterop.SetupModule(CodeFieldModule);

    Render<Home>();

    module.VerifyInvoke("watch").Arguments.Should().ContainSingle().Which.Should().BeOfType<ElementReference>();
  }

  [Fact]
  public async Task LetTheCodeFieldGoAsThePageCloses()
  {
    var module = JSInterop.SetupModule(CodeFieldModule);
    Render<Home>();

    await DisposeComponentsAsync();

    module.VerifyInvoke("unwatch");
  }

  [Fact]
  public async Task CloseQuietlyWhenTheAppReloadedThePageUnderIt()
  {
    var module = JSInterop.SetupModule(CodeFieldModule);
    module.SetupVoid("watch", _ => true).SetVoidResult();
    module.SetupVoid("unwatch", _ => true).SetException(new JSException("JS object instance with ID 3 does not exist."));
    Render<Home>();

    await DisposeComponentsAsync();

    Renderer.UnhandledException.IsCompleted.Should().BeFalse("closing the old page must not fail the new one (#211)");
  }

  [Fact]
  public void KeepTheLandingWhenTheMoveCannotStart()
  {
    JSInterop.SetupModule(CodeFieldModule).SetupVoid("watch", _ => true).SetException(new JSDisconnectedException("gone"));

    var cut = Render<Home>();

    cut.Find("[data-testid=code-join]").FocusIn();
    LandingClass(cut).Should().Contain("typing-code");
  }
}
