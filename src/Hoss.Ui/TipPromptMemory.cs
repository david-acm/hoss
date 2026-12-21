using System.Globalization;
using System.Text.Json;
using Hoss.Features.GetFeatures;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// Persisted cadence state for the game-won SUPPORT button (<c>localStorage["hoss-tip-prompt"]</c>, issue 362).
/// </summary>
public sealed record TipPromptState(
  int V,
  int WinsSinceShown,
  int ShownCount,
  string? LastShownAt,
  int? LastCountedGame)
{
  public const int CurrentVersion = 1;

  public static readonly TipPromptState Empty = new(CurrentVersion, 0, 0, null, null);
}

/// <summary>
/// Decides when the game-won screen may show the quiet support link on this device (issue 362):
/// never for supporters (<see cref="SupporterMemory"/>), first after at least <see cref="FirstPromptWins"/> wins,
/// then only after at least <see cref="RepeatPromptWins"/> wins and <see cref="CooldownDays"/> days since the last
/// showing, and at most once per session. Best effort: without readable/writable storage, the link stays hidden.
/// </summary>
public sealed class TipPromptMemory(IJSRuntime js, FeatureFlags flags, SupporterMemory supporters, TimeProvider clock)
{
  public const string StorageKey = "hoss-tip-prompt";
  public const int FirstPromptWins = 3;
  public const int RepeatPromptWins = 5;
  public const int CooldownDays = 14;

  private readonly Dictionary<int, int?> _decisions = [];
  private bool _shownThisSession;

  /// <summary>
  /// Counts a team win for <paramref name="gameId"/> once on this device and returns how many times the button was
  /// shown before (<c>shownCount</c> before this showing) when it should render, or <c>null</c> when it stays hidden.
  /// </summary>
  public async Task<int?> OnWinAsync(int gameId)
  {
    if (!flags.IsOn(HossFeatures.TipJar))
      return null;

    if (_decisions.TryGetValue(gameId, out var decided))
      return decided;

    if (await supporters.IsSupporterAsync())
    {
      _decisions[gameId] = null;
      return null;
    }

    if (await ReadAsync() is not { } state)
      return null;

    if (state.LastCountedGame == gameId)
    {
      _decisions[gameId] = null;
      return null;
    }

    var nextWins = Math.Max(0, state.WinsSinceShown) + 1;
    var shownCount = Math.Max(0, state.ShownCount);
    var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    var eligible = !_shownThisSession && (shownCount == 0
      ? nextWins >= FirstPromptWins
      : nextWins >= RepeatPromptWins && CooldownElapsed(state.LastShownAt, today));

    var nextState = eligible
      ? new TipPromptState(
          TipPromptState.CurrentVersion,
          WinsSinceShown: 0,
          ShownCount: shownCount + 1,
          LastShownAt: today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
          LastCountedGame: gameId)
      : new TipPromptState(
          TipPromptState.CurrentVersion,
          WinsSinceShown: nextWins,
          ShownCount: shownCount,
          LastShownAt: state.LastShownAt,
          LastCountedGame: gameId);

    if (!await WriteAsync(nextState))
      return null;

    if (eligible)
    {
      _shownThisSession = true;
      _decisions[gameId] = shownCount;
      return shownCount;
    }

    _decisions[gameId] = null;
    return null;
  }

  private static bool CooldownElapsed(string? lastShownAt, DateOnly today) =>
    DateOnly.TryParseExact(lastShownAt, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last)
    && today.DayNumber - last.DayNumber >= CooldownDays;

  private async Task<TipPromptState?> ReadAsync()
  {
    string? stored;
    try
    {
      stored = await js.InvokeAsync<string?>("localStorage.getItem", StorageKey);
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return null;
    }

    if (string.IsNullOrWhiteSpace(stored))
      return TipPromptState.Empty;

    try
    {
      return JsonSerializer.Deserialize<TipPromptState>(stored, JsonSerializerOptions.Web) ?? TipPromptState.Empty;
    }
    catch (JsonException)
    {
      return TipPromptState.Empty;
    }
  }

  private async Task<bool> WriteAsync(TipPromptState state)
  {
    try
    {
      await js.InvokeVoidAsync("localStorage.setItem", StorageKey, JsonSerializer.Serialize(state, JsonSerializerOptions.Web));
      return true;
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      return false;
    }
  }
}
