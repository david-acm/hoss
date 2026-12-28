using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Records;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Records;

/// <summary>
/// What a finished game did to this device's record, with no page drawn. What counts as a best or a feat is
/// <see cref="RecordBookShould"/>'s, what the game-won screen shows of it <see cref="RecordsShould"/>'s.
/// </summary>
public sealed class GameRecordShould : UiTest
{
  private static readonly GameResponse Finished = Won();
  private static readonly PlayerView Ana = Finished.Players.Single(p => p.PlayerId == 1);

  private GameRecord Record()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Records] = true });
    return new(Flags, Services.GetRequiredService<RecordMemory>());
  }

  private IEnumerable<string> AskedOfTheDevice() => JSInterop.Invocations
    .Where(i => Equals(i.Arguments.FirstOrDefault(), RecordMemory.StorageKey)).Select(i => i.Identifier);

  [Fact]
  public async Task TellWhatTheGameEarned()
  {
    var record = Record();
    record.NewBests.Should().BeEmpty("the game is not counted yet");

    (await record.CountAsync(Finished, Ana)).Should().BeTrue("the screen has something to draw");

    record.NewBests.Should().Equal("Comeback from 7 down");
    record.NewFeats.Should().Contain("First Hoss");
  }

  [Fact]
  public async Task CountTheGameOnce()
  {
    var record = Record();
    await record.CountAsync(Finished, Ana);

    (await record.CountAsync(Finished, Ana)).Should().BeFalse();

    AskedOfTheDevice().Should().Equal("localStorage.getItem", "localStorage.setItem");
  }

  [Fact]
  public async Task EarnNothingFromAGameThisDeviceHasAlreadyCounted()
  {
    var counted = RecordBook.Empty.After(Finished, Ana.PlayerId).Book;
    JSInterop.Setup<string?>("localStorage.getItem", RecordMemory.StorageKey)
      .SetResult(JsonSerializer.Serialize(counted, JsonSerializerOptions.Web));
    var record = Record();

    (await record.CountAsync(Finished, Ana)).Should().BeFalse("the screen has nothing new to draw");

    record.NewBests.Should().BeEmpty();
    record.NewFeats.Should().BeEmpty();
    AskedOfTheDevice().Should().Equal("localStorage.getItem");
  }

  [Fact]
  public async Task AskTheDeviceNothingForAViewerWithoutASeatOrWithRecordsOff()
  {
    var record = Record();
    (await record.CountAsync(Finished, me: null)).Should().BeFalse();
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Records] = false });
    (await record.CountAsync(Finished, Ana)).Should().BeFalse();

    AskedOfTheDevice().Should().BeEmpty();
  }

  [Fact]
  public async Task CloseTheFeatsAndKeepTheBests()
  {
    var record = Record();
    await record.CountAsync(Finished, Ana);

    record.CloseFeats();

    record.NewFeats.Should().BeEmpty();
    record.NewBests.Should().NotBeEmpty();
  }
}
