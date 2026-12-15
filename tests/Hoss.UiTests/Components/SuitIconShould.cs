using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>
/// Every suit is one outline: a single path with a single closed shape. The trump watermark draws the suit large with
/// a see-through colour (and, on neon, as an outline only), so a suit made of overlapping pieces showed its seams: the
/// club's three lobes and stem left a hole in the middle, came out darker where they overlapped on wood, and drew
/// every circle's whole edge across the shape on neon.
/// </summary>
public sealed class SuitIconShould : UiTest
{
  [Theory]
  [InlineData(Suit.Clubs)]
  [InlineData(Suit.Spades)]
  [InlineData(Suit.Hearts)]
  [InlineData(Suit.Diamonds)]
  public void DrawTheSuitAsOneShape(Suit suit)
  {
    var svg = Render<SuitIcon>(p => p.Add(i => i.Suit, suit)).Find("svg.suit-icon");

    svg.Children.Select(c => c.LocalName).Should().Equal("path");
  }

  [Theory]
  [InlineData(Suit.Clubs)]
  [InlineData(Suit.Spades)]
  [InlineData(Suit.Hearts)]
  [InlineData(Suit.Diamonds)]
  public void DrawTheSuitAsOneClosedOutline(Suit suit)
  {
    var d = Render<SuitIcon>(p => p.Add(i => i.Suit, suit)).Find("svg.suit-icon path").GetAttribute("d")!;

    d.Count(c => c is 'M' or 'm').Should().Be(1, "a second subpath would overlap the first or cut a hole in it");
    d.TrimEnd().Should().EndWith("Z");
  }

  [Fact]
  public void PressOneShapeIntoTheFeltForClubs()
  {
    var mark = Render<TrumpMark>(p => p.Add(m => m.Suit, Suit.Clubs)).Find("[data-testid=trump-mark]");

    mark.QuerySelectorAll("svg.suit-icon > *").Select(c => c.LocalName).Should().Equal("path");
  }
}
