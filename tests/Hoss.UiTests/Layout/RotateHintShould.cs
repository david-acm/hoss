using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The card every screen carries for a phone held sideways (MainLayout). Its CSS shows it only on a short landscape
/// touch screen (DevicesShould checks that in a browser); here, what it says.
/// </summary>
public class RotateHintShould : UiTest
{
  [Fact]
  public void Ask_for_the_phone_upright_and_say_the_game_goes_on()
  {
    var cut = Render<RotateHint>();

    var hint = cut.Find("[data-testid=rotate-hint]");
    hint.QuerySelector(".rotate-title")!.TextContent.Should().Be("TURN YOUR PHONE UPRIGHT");
    hint.QuerySelector(".rotate-note")!.TextContent.Should().Be("Your game keeps going.");
    hint.GetAttribute("aria-labelledby").Should().Be("rotate-title");
  }

  [Fact]
  public void Draw_its_turning_phone_for_the_eye_only()
  {
    var cut = Render<RotateHint>();

    cut.Find("svg.rotate-icon").GetAttribute("aria-hidden").Should().Be("true");
  }
}
