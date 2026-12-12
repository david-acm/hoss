using Hoss.Ui.Layout;
using MudBlazor.Utilities;

namespace Hoss.UiTests;

public sealed class ThemeShould
{
  [Fact]
  public void KeepTextOnTheYellowPrimaryDark()
  {
    HossTheme.Theme.PaletteLight.Primary.Should().Be(new MudColor("#FFE600"), "HotDice's yellow");
    HossTheme.Theme.PaletteLight.PrimaryContrastText.Should().Be(new MudColor("#0A0A1A"));
  }
}
