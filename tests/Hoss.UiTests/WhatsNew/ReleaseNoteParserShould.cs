using Hoss.Ui.WhatsNew;

namespace Hoss.UiTests.WhatsNew;

/// <summary>
/// A release note is <c>release-notes/&lt;YYYY-MM-DD&gt;-&lt;slug&gt;.md</c>: front matter (<c>id</c>, <c>title</c>,
/// <c>audience</c>, an optional <c>testers</c> line the app ignores) and one or two plain sentences for players.
/// </summary>
public sealed class ReleaseNoteParserShould
{
  private const string Swap = """
    ---
    id: 2026-12-14-swap-asks-trump
    title: Swapping asks for trump
    audience: players
    ---
    When you go Hoss, the swap asks your partner for their best trump.
    """;

  [Fact]
  public void ReadTheIdTitleAudienceAndBody()
  {
    var note = ReleaseNoteParser.Parse(Swap);

    note.Should().NotBeNull();
    note!.Id.Should().Be("2026-12-14-swap-asks-trump");
    note.Title.Should().Be("Swapping asks for trump");
    note.Audience.Should().Be("players");
    note.ForPlayers.Should().BeTrue();
    note.Paragraphs.Should().Equal("When you go Hoss, the swap asks your partner for their best trump.");
  }

  [Fact]
  public void TakeTheDateFromTheIdsPrefix()
  {
    ReleaseNoteParser.Parse(Swap)!.Date.Should().Be(new DateOnly(2026, 12, 14));
  }

  [Fact]
  public void LeaveTheDateOutWhenTheIdHasNone()
  {
    ReleaseNoteParser.Parse(Swap.Replace("id: 2026-12-14-swap-asks-trump", "id: swap-asks-trump"))!.Date.Should().BeNull();
  }

  [Fact]
  public void DropAYamlCommentAfterAValue()
  {
    var note = ReleaseNoteParser.Parse(Swap.Replace("audience: players", "audience: players            # players | testers (testers-only notes are never shown in the app)"));

    note!.Audience.Should().Be("players");
  }

  [Fact]
  public void KeepAHashThatIsPartOfTheTitle()
  {
    ReleaseNoteParser.Parse(Swap.Replace("title: Swapping asks for trump", "title: Hoss#2 is here"))!.Title.Should().Be("Hoss#2 is here");
  }

  [Theory]
  [InlineData("\"Swapping asks for trump\"")]
  [InlineData("'Swapping asks for trump'")]
  public void UnquoteAQuotedValue(string quoted)
  {
    ReleaseNoteParser.Parse(Swap.Replace("title: Swapping asks for trump", $"title: {quoted}"))!.Title.Should().Be("Swapping asks for trump");
  }

  [Fact]
  public void IgnoreTheTestersLine()
  {
    var note = ReleaseNoteParser.Parse(Swap.Replace("audience: players", "audience: players\ntesters: Check the swap on a lone Hoss hand."));

    note!.Paragraphs.Should().Equal("When you go Hoss, the swap asks your partner for their best trump.");
  }

  [Fact]
  public void ReadTheFlagTheNotesFeatureIsBehind()
  {
    ReleaseNoteParser.Parse(Swap.Replace("audience: players", "audience: players\nflag: HardBot"))!.Flag.Should().Be("HardBot");
  }

  [Fact]
  public void LeaveTheFlagOutOfANoteWithoutOne()
  {
    ReleaseNoteParser.Parse(Swap)!.Flag.Should().BeNull();
  }

  [Fact]
  public void ReadATestersNoteAsNotForPlayers()
  {
    ReleaseNoteParser.Parse(Swap.Replace("audience: players", "audience: testers"))!.ForPlayers.Should().BeFalse();
  }

  [Fact]
  public void JoinWrappedLinesAndKeepBlankLinesBetweenParagraphs()
  {
    var note = ReleaseNoteParser.Parse(Swap.Replace(
      "When you go Hoss, the swap asks your partner for their best trump.",
      "When you go Hoss,\nthe swap asks for trump.\n\n\nTap \"Ask for something else\" to change it.\n"));

    note!.Paragraphs.Should().Equal("When you go Hoss, the swap asks for trump.", "Tap \"Ask for something else\" to change it.");
  }

  [Fact]
  public void ReadWindowsLineEndings()
  {
    var note = ReleaseNoteParser.Parse(Swap.ReplaceLineEndings("\r\n"));

    note!.Title.Should().Be("Swapping asks for trump");
    note.Paragraphs.Should().Equal("When you go Hoss, the swap asks your partner for their best trump.");
  }

  [Fact]
  public void ReadAByteOrderMarkAndLeadingBlankLines()
  {
    ReleaseNoteParser.Parse("﻿\n" + Swap)!.Id.Should().Be("2026-12-14-swap-asks-trump");
  }

  [Theory]
  [InlineData("id: 2026-12-14-swap-asks-trump\n")]
  [InlineData("title: Swapping asks for trump\n")]
  public void RejectANoteWithoutAnIdOrATitle(string line)
  {
    ReleaseNoteParser.Parse(Swap.Replace(line, "")).Should().BeNull();
  }

  [Theory]
  [InlineData("Just some text.")]
  [InlineData("---\nid: x\ntitle: never closed\n")]
  [InlineData("")]
  public void RejectTextWithoutFrontMatter(string text)
  {
    ReleaseNoteParser.Parse(text).Should().BeNull();
  }
}
