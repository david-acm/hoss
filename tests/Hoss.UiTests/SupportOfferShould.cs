using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests;

/// <summary>
/// When the game-won screen offers support, with no page drawn. Which wins are due is <see cref="TipPromptMemoryShould"/>'s,
/// what the screen shows of it <see cref="GameWonShould"/>'s.
/// </summary>
public sealed class SupportOfferShould : UiTest
{
  private const int GameId = 42;

  private SupportOffer Offer(Tips? tips = null)
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TipJar] = true });
    JSInterop.Setup<string?>("localStorage.getItem", TipPromptMemory.StorageKey).SetResult("""{"v":1,"winsSinceShown":2,"shownCount":0}""");
    return new(Flags, tips ?? Services.GetRequiredService<Tips>(), Services.GetRequiredService<TipPromptMemory>());
  }

  private IEnumerable<string> AskedOfTheDevice() => JSInterop.Invocations
    .Where(i => Equals(i.Arguments.FirstOrDefault(), TipPromptMemory.StorageKey)).Select(i => i.Identifier);

  private IEnumerable<int?> GamesCounted() => JSInterop.Invocations["localStorage.setItem"]
    .Where(i => Equals(i.Arguments[0], TipPromptMemory.StorageKey))
    .Select(i => JsonSerializer.Deserialize<TipPromptState>((string)i.Arguments[1]!, JsonSerializerOptions.Web)!.LastCountedGame);

  [Fact]
  public async Task ShowOnceTheDeviceSaysTheWinIsDue()
  {
    var offer = Offer();
    offer.ShownAfter(ourWin: true).Should().BeFalse("the device is not asked yet");

    (await offer.AskAsync(GameId, ourWin: true)).Should().BeTrue("the screen has a button to draw");

    offer.ShownAfter(ourWin: true).Should().BeTrue();
    offer.ShownAfter(ourWin: false).Should().BeFalse();
  }

  [Fact]
  public async Task AskOnceForEachGame()
  {
    var offer = Offer();
    await offer.AskAsync(GameId, ourWin: true);

    (await offer.AskAsync(GameId, ourWin: true)).Should().BeFalse();

    AskedOfTheDevice().Should().Equal("localStorage.getItem", "localStorage.setItem");
  }

  [Fact]
  public async Task CountTheNextGameTooWhenItComesWhileTheDeviceAnswers()
  {
    var offer = Offer();
    var stored = JSInterop.Setup<string?>("localStorage.getItem", TipPromptMemory.StorageKey);   // the device takes its time
    var first = offer.AskAsync(GameId, ourWin: true);

    (await offer.AskAsync(GameId + 1, ourWin: true)).Should().BeFalse("the device is still answering for the first game");
    stored.SetResult("""{"v":1,"winsSinceShown":2,"shownCount":0}""");
    (await first).Should().BeTrue();
    await offer.AskAsync(GameId + 1, ourWin: true);

    GamesCounted().Should().Equal(GameId, GameId + 1);
  }

  [Fact]
  public async Task CountNoLossAndNoWinWithoutAWayToTip()
  {
    (await Offer().AskAsync(GameId, ourWin: false)).Should().BeFalse();
    (await Offer(new Tips()).AskAsync(GameId, ourWin: true)).Should().BeFalse();

    AskedOfTheDevice().Should().BeEmpty();
  }

  [Fact]
  public async Task StopOnceThePlayerHasTipped()
  {
    var offer = Offer();
    await offer.AskAsync(GameId, ourWin: true);

    offer.Withdraw();

    offer.ShownAfter(ourWin: true).Should().BeFalse();
    (await offer.AskAsync(GameId, ourWin: true)).Should().BeFalse("the game is counted already");
  }
}
