using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Hoss.Ui.Components;

/// <summary>Moving the focus, as a nicety: a prerender, a closed circuit or a missing element leaves the page as it is.</summary>
public static class Focusing
{
  public static async Task TryAsync(ElementReference element)
  {
    try
    {
      await element.FocusAsync();
    }
    catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException)
    {
      _ = ex;
    }
  }
}
