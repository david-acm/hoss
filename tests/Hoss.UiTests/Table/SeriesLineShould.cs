using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

public sealed class SeriesLineShould
{
  [Fact]
  public void PutTheViewersSideFirst()
  {
    SeriesLine.For(new SeriesView(3, NorthSouth: 2, EastWest: 0), Team.NorthSouth).Should().Be("GAME 3 · US 2 – THEM 0");
    SeriesLine.For(new SeriesView(3, NorthSouth: 2, EastWest: 0), Team.EastWest).Should().Be("GAME 3 · US 0 – THEM 2");
  }

  [Fact]
  public void NameTheNextGame()
  {
    SeriesLine.PlayNext(new SeriesView(3, 2, 1)).Should().Be("PLAY GAME 4");
  }
}
