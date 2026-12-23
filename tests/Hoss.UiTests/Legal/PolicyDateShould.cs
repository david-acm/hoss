using Hoss.Ui.Pages.Legal;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy policy's effective date moves whenever its list of stored items does (#415). Build 112 went to review
/// with the tip details added to the policy and its date unchanged; this fails that change before it ships.
/// </summary>
public sealed class PolicyDateShould : UiTest
{
  private static readonly DateOnly Dec22 = new(2026, 12, 22);
  private static readonly PolicyRecord Recorded = new(Dec22, ["hoss-seat", "hoss-theme"]);

  [Fact]
  public void PassWhenNeitherTheListNorTheDateChanged()
  {
    PolicyRecord.Problem(Recorded, Recorded with { StoredItems = ["hoss-theme", "hoss-seat"] }).Should().BeNull();
  }

  [Fact]
  public void FailWhenAStoredItemIsAddedWithoutANewDate()
  {
    var problem = PolicyRecord.Problem(Recorded, Recorded with { StoredItems = ["hoss-seat", "hoss-theme", "hoss-device"] });

    problem.Should().Contain("hoss-device").And.Contain("December 22, 2026").And.Contain("OwnerDetails.EffectiveDate");
  }

  /// <summary>
  /// Re-recording the list would turn the test green with the date still stale, so until the date moves the message
  /// says to leave the record alone (review of #453).
  /// </summary>
  [Fact]
  public void SayToLeaveTheRecordAloneUntilTheDateMoves()
  {
    var problem = PolicyRecord.Problem(Recorded, Recorded with { StoredItems = ["hoss-seat", "hoss-theme", "hoss-device"] });

    problem.Should().Contain("Leave tests/Hoss.UiTests/Legal/privacy-stored-items.txt as it is")
      .And.NotContain("record the new list").And.NotContain("effective: December 22, 2026");
  }

  [Fact]
  public void FailWhenAStoredItemIsRemovedWithoutANewDate()
  {
    var problem = PolicyRecord.Problem(Recorded, Recorded with { StoredItems = ["hoss-seat"] });

    problem.Should().Contain("hoss-theme").And.Contain("OwnerDetails.EffectiveDate");
  }

  [Fact]
  public void AskForTheNewListToBeRecordedOnceTheDateMoved()
  {
    var current = new PolicyRecord(new DateOnly(2026, 12, 23), ["hoss-seat", "hoss-theme", "hoss-device"]);

    PolicyRecord.Problem(Recorded, current).Should().Contain("privacy-stored-items.txt").And.Contain(current.Format());
  }

  [Fact]
  public void FailWhenTheDateMovesBack()
  {
    var current = Recorded with { Effective = new DateOnly(2026, 12, 1), StoredItems = ["hoss-seat", "hoss-theme", "hoss-device"] };

    PolicyRecord.Problem(Recorded, current).Should().Contain("earlier");
  }

  [Fact]
  public void ReadTheDateAsThePolicyWritesIt()
  {
    PolicyRecord.ParseDate("December 22, 2026").Should().Be(Dec22);
  }

  [Fact]
  public void ReadBackWhatItWrites()
  {
    var record = PolicyRecord.Parse(Recorded.Format());

    record.Effective.Should().Be(Dec22);
    record.StoredItems.Should().Equal("hoss-seat", "hoss-theme");
  }

  [Fact]
  public void MatchTheRecordedPolicy()
  {
    var keys = Render<Privacy>().Find("[data-testid=privacy-device]").QuerySelectorAll("[data-key]")
      .Select(e => e.GetAttribute("data-key")!).ToList();
    OwnerDetails.EffectiveDate.Should().NotBeNullOrWhiteSpace("the privacy policy needs its effective date");
    var current = new PolicyRecord(PolicyRecord.ParseDate(OwnerDetails.EffectiveDate!), keys);

    var recorded = PolicyRecord.Parse(File.ReadAllText(RecordPath()));

    PolicyRecord.Problem(recorded, current).Should().BeNull();
  }

  private static string RecordPath()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return Path.Join(dir.FullName, "tests", "Hoss.UiTests", "Legal", "privacy-stored-items.txt");
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
