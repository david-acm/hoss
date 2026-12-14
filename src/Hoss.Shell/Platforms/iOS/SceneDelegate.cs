using Foundation;

namespace Hoss.Shell;

/// <summary>
/// The UIKit scene delegate. An app built with the iOS 27 SDK must use the scene lifecycle or it crashes at launch on
/// iOS 27; the build fails first (MT7199) when the manifest entry is missing. MAUI creates the window in
/// <see cref="MauiUISceneDelegate"/>; the name registered here must match <c>UISceneDelegateClassName</c> in Info.plist.
/// </summary>
[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
}
