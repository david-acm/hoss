using System.Text.Json;
using Hoss.Ui.Records;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Records;

/// <summary>
/// The record's storage (localStorage <see cref="RecordMemory.StorageKey"/>): best effort. Storage that can't be read
/// counts nothing (a record is never overwritten blind), a value that no longer parses starts over, a write that fails
/// celebrates nothing, and a game already counted in this circuit answers the same update without a second write.
/// </summary>
public sealed class RecordMemoryShould : UiTest
{
  private const int Ana = 1;

  private RecordMemory Memory => Services.GetRequiredService<RecordMemory>();

  private int Writes() => JSInterop.Invocations["localStorage.setItem"].Count(i => (string?)i.Arguments[0] == RecordMemory.StorageKey);

  [Fact]
  public async Task CountNothingWhenStorageCannotBeRead()
  {
    JSInterop.Setup<string?>("localStorage.getItem", RecordMemory.StorageKey).SetException(new JSException("no storage"));

    (await Memory.RecallAsync()).Should().BeNull();
    (await Memory.CountAsync(Won(), Ana)).Should().BeNull();
    Writes().Should().Be(0);
  }

  [Fact]
  public async Task StartOverFromAValueThatNoLongerParses()
  {
    JSInterop.Setup<string?>("localStorage.getItem", RecordMemory.StorageKey).SetResult("{not json");

    (await Memory.RecallAsync()).Should().Be(RecordBook.Empty);
  }

  [Fact]
  public async Task CelebrateNothingWhenTheRecordCannotBeWritten()
  {
    JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("quota"));

    (await Memory.CountAsync(Won(), Ana)).Should().BeNull();
  }

  [Fact]
  public async Task AnswerTheSameUpdateForAGameAlreadyCountedInThisCircuit()
  {
    var first = await Memory.CountAsync(Won(), Ana);
    var again = await Memory.CountAsync(Won(), Ana);

    again.Should().BeSameAs(first);
    Writes().Should().Be(1);
  }

  [Fact]
  public async Task WriteNothingForAGameThatCountsForNothing()
  {
    var update = await Memory.CountAsync(Won() with { Stage = Hoss.Domain.GameStage.Playing }, Ana);

    update!.Counted.Should().BeFalse();
    Writes().Should().Be(0);
  }

  [Fact]
  public async Task KeepTheRecordAsJsonWithoutTheName()
  {
    await Memory.CountAsync(Won(), Ana);

    var json = (string)JSInterop.Invocations["localStorage.setItem"].Single(i => (string?)i.Arguments[0] == RecordMemory.StorageKey).Arguments[1]!;
    JsonSerializer.Deserialize<RecordBook>(json, JsonSerializerOptions.Web)!.Played.Should().Be(1);
    json.Should().NotContain("Ana");
  }
}
