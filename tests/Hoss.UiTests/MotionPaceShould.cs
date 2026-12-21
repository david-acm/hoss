using System.Globalization;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;

namespace Hoss.UiTests;

/// <summary>
/// One global pace for the table's motion (the owner's decision: 1.2 in both themes). It scales exactly the event
/// motion's duration tokens, so the CSS and the C# timings read from them stay in step, and leaves tap feedback, the
/// reduced-motion fade, the ambient loops, the shouts' pop and every easing as designed.
/// </summary>
public sealed class MotionPaceShould
{
  private static readonly string[] PalettePaced =
    [nameof(HossPalette.MotionCardPlay), nameof(HossPalette.MotionCardStagger), nameof(HossPalette.MotionTrickHold),
     nameof(HossPalette.MotionTrickCollect), nameof(HossPalette.MotionTrickTick), nameof(HossPalette.MotionHandClose),
     nameof(HossPalette.MotionSlamImpact)];

  private static readonly string[] MotionPaced =
    [nameof(HossMotion.Move), nameof(HossMotion.Deal), nameof(HossMotion.DealStep), nameof(HossMotion.Scene),
     nameof(HossMotion.Enter), nameof(HossMotion.Pop), nameof(HossMotion.PopBig), nameof(HossMotion.Count)];

  public static TheoryData<string> Themes() => [.. HossThemes.All.Select(t => t.Name)];

  [Fact]
  public void RunEveryThemeAtTheOwnersPace()
  {
    MotionPace.Table.Should().BeApproximately(1.3, 1e-9);
    foreach (var theme in HossThemes.All)
      theme.Pace.Should().BeApproximately(MotionPace.Table, 1e-9, theme.Name);
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void ScaleTheEventMotionAndNothingElse(string name)
  {
    var theme = Theme(name);
    var paced = theme.Paced(1.5);

    paced.Pace.Should().BeApproximately(theme.Pace * 1.5, 1e-9);
    foreach (var token in typeof(HossPalette).GetProperties().Where(p => p.PropertyType == typeof(string)))
      Expect(token.Name, (string)token.GetValue(theme.Palette)!, (string)token.GetValue(paced.Palette)!, PalettePaced.Contains(token.Name));
    foreach (var token in typeof(HossMotion).GetProperties().Where(p => p.PropertyType == typeof(string)))
      Expect(token.Name, (string)token.GetValue(theme.Motion)!, (string)token.GetValue(paced.Motion)!, MotionPaced.Contains(token.Name));
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTapFeedbackTheReducedMotionFadeTheLoopsAndTheShoutsPopAsDesigned(string name)
  {
    var theme = Theme(name);
    var paced = theme.Paced(2);

    paced.Motion.Quick.Should().Be(theme.Motion.Quick);
    paced.Motion.Breathe.Should().Be(theme.Motion.Breathe);
    paced.Motion.Twinkle.Should().Be(theme.Motion.Twinkle);
    paced.Palette.MotionCardFade.Should().Be(theme.Palette.MotionCardFade);
    paced.Palette.MotionReactionIn.Should().Be(theme.Palette.MotionReactionIn);
    paced.Palette.MotionReactionOut.Should().Be(theme.Palette.MotionReactionOut);
    paced.Palette.MotionCardEase.Should().Be(theme.Palette.MotionCardEase);
    paced.Motion.EaseOut.Should().Be(theme.Motion.EaseOut);
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void TimeTheCardQueueAndTheCuesFromThePacedTokens(string name)
  {
    var theme = Theme(name);
    var paced = theme.Paced(2);

    CardMotion.For(paced.Palette).TakenTrick.Should().Be(CardMotion.For(theme.Palette).TakenTrick * 2,
      "the summary's wait and the next lead's queue follow the pace");
    CueTiming.For(paced).DealStep.Should().Be(CueTiming.For(theme).DealStep * 2, "a deal's taps stay on its cards");
    paced.CssVariables.Should().Contain($"--hoss-motion-card-play: {paced.Palette.MotionCardPlay};");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void LeaveAThemeAsItIsAtAPaceOfOne(string name) =>
    Theme(name).Paced(1).Should().BeSameAs(Theme(name));

  private static HossTheme Theme(string name) => HossThemes.All.Single(t => t.Name == name);

  private static void Expect(string name, string designed, string paced, bool scaled)
  {
    if (scaled)
      Ms(paced).Should().Be(Math.Round(Ms(designed) * 1.5), name);
    else
      paced.Should().Be(designed, $"{name} is not event motion");
  }

  private static double Ms(string token) => double.Parse(token[..^2], CultureInfo.InvariantCulture);
}
