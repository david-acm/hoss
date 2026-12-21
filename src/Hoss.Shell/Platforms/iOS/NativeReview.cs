using StoreKit;
using UIKit;

namespace Hoss.Shell;

/// <summary>
/// Apple's own rating prompt ("Enjoying Hoss?" with stars), for the moments Hoss.Ui's <c>ReviewAsk</c> picks (#303):
/// after a won game, once its celebration is over, or while the summary of a hand this player's team made a Hoss bid on
/// is open. Hoss.Ui calls <see cref="RequestAsync"/> through AddHossUi's <c>review:</c> hook. StoreKit decides whether
/// the prompt is shown at all (at most 3 times a year), so nothing here assumes it appeared. Asked on the main thread,
/// in the app's foreground window scene.
/// </summary>
internal static class NativeReview
{
  public static Task RequestAsync()
  {
    MainThread.BeginInvokeOnMainThread(() =>
    {
      var scene = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>()
        .FirstOrDefault(s => s.ActivationState == UISceneActivationState.ForegroundActive)
        ?? UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().FirstOrDefault();
      if (scene is not null)
        Request(scene);
    });
    return Task.CompletedTask;
  }

#pragma warning disable CA1422 // RequestReview(UIWindowScene) is deprecated in iOS 18, but Hoss supports iOS 15+, where AppStore.requestReview is not available.
  private static void Request(UIWindowScene scene) => SKStoreReviewController.RequestReview(scene);
#pragma warning restore CA1422
}
