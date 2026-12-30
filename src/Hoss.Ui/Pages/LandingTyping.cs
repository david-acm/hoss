using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Hoss.Ui.Pages;

/// <summary>
/// Which landing field has the focus: on a phone the page then keeps only the sign and that field, above the on-screen
/// keyboard (the owner, reviewing the landing page; Home.razor.css). A desktop's CSS ignores it.
/// </summary>
public sealed class LandingTyping(IJSRuntime js) : IAsyncDisposable
{
  private ElementReference _landing;
  private IJSObjectReference? _codeField;

  /// <summary>The landing's classes for the field being typed in; none without one.</summary>
  public string Class { get; private set; } = "";

  public void InCode() => Class = "typing typing-code";

  public void InName() => Class = "typing typing-name";

  public void Stop() => Class = "";

  /// <summary>
  /// Has wwwroot/hoss-code-field.js watch the landing: as the code field takes the focus on a phone it moves up to just
  /// below the sign (and back as it lets go), and the page is kept at its top, so the field stays in sight above the
  /// keyboard (iOS pans the page as a field takes the focus, which left bare wood showing). It minds the name field too.
  /// </summary>
  public async Task WatchAsync(ElementReference landing)
  {
    _landing = landing;
    try
    {
      _codeField = await js.InvokeAsync<IJSObjectReference>("import", "./_content/Hoss.Ui/hoss-code-field.js");
      await _codeField.InvokeVoidAsync("watch", landing);
    }
    catch (Exception e) when (e is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // No browser (prerendering, a lost circuit): the field still moves up, at once.
    }
  }

  public async ValueTask DisposeAsync()
  {
    if (_codeField is null)
      return;
    try
    {
      await _codeField.InvokeVoidAsync("unwatch", _landing);
      await _codeField.DisposeAsync();
    }
    catch (Exception e) when (e is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
    {
      // The page is already gone.
    }
  }
}
