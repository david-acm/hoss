using System.Diagnostics.CodeAnalysis;
using Hoss.Ui;
using Microsoft.AspNetCore.Components.Web;

namespace Hoss.Shell;

public partial class MainPage : ContentPage
{
  const DynamicallyAccessedMemberTypes Component = DynamicallyAccessedMemberTypes.PublicConstructors
    | DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties;

  // Release builds are trimmed, and Blazor creates the root components in MainPage.xaml (Routes, HeadOutlet) by
  // reflection: their constructors and their [Inject]/[Parameter] properties. Nothing tells the trimmer so, and it
  // removed HeadOutlet's constructor: Blazor failed to attach ("CtorNotLocated, HeadOutlet") and the app opened to an
  // empty page. Debug builds aren't trimmed, so only Release (TestFlight) showed it. Keep what Blazor asks of any
  // component (Blazor's DynamicallyAccessedMembers for component types).
  [DynamicDependency(Component, typeof(Routes))]
  [DynamicDependency(Component, typeof(HeadOutlet))]
  public MainPage() => InitializeComponent();
}
