using System.Net;
using Hoss.Features.GetAppVersion;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

public sealed class AppVersionPromptShould : UiTest
{
  private readonly List<Uri> _opened = [];

  private AppVersionCheck InIosApp(string installedVersion = "1.0.0")
  {
    var check = new AppVersionCheck(installedVersion);
    Services.AddSingleton(check);
    Services.AddSingleton(new ExternalLinks(ApiAddress.SameOrigin, uri =>
    {
      _opened.Add(uri);
      return Task.CompletedTask;
    }));
    return check;
  }

  private void Dismissed(string? version) =>
    JSInterop.Setup<string?>("localStorage.getItem", AppVersionMemory.StorageKey).SetResult(version);

  private IEnumerable<string?> DismissWrites() =>
    JSInterop.Invocations
      .Where(i => i.Identifier == "localStorage.setItem" && (string?)i.Arguments[0] == AppVersionMemory.StorageKey)
      .Select(i => i.Arguments[1] as string);

  private int Reads() => Api.Requests.Count(r => r.Method == HttpMethod.Get && r.PathAndQuery == AppVersionPolicy.Route);

  [Fact]
  public void Do_nothing_on_the_web_host()
  {
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("2.0.0", "2.0.0"));

    var cut = Render<AppVersionPrompt>();

    Reads().Should().Be(0);
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Show_nothing_when_ios_app_is_up_to_date()
  {
    InIosApp("1.5.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.5.0", "1.2.0"));

    var cut = Render<AppVersionPrompt>();

    cut.WaitForAssertion(() => Reads().Should().Be(1));
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Show_dismissible_recommended_modal_and_open_app_store()
  {
    InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", "1.0.0"));

    var cut = Render<AppVersionPrompt>();

    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("recommended"));
    TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.English.Update.RecommendedTitle);
    cut.Find("[data-testid='app-version-dismiss']").Should().NotBeNull();
    cut.Find("[data-testid='app-version-close']").Should().NotBeNull();

    cut.Find("[data-testid='app-version-action']").Click();
    _opened.Should().ContainSingle().Which.Should().Be(AppStoreListing.DefaultUrl);
  }

  [Fact]
  public void Remember_dismissal_and_avoid_nagging_again_for_the_same_recommended_version()
  {
    var check = InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-dismiss']").Should().NotBeNull());

    cut.Find("[data-testid='app-version-dismiss']").Click();

    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
    DismissWrites().Should().ContainSingle().Which.Should().Be("1.3.0");

    // Resume with the same (or equivalent) recommended version: no repeat prompt.
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3", null));
    check.Request();
    cut.WaitForAssertion(() => Reads().Should().Be(2));
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();

    // Server bumps recommended to a newer version: prompt returns.
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.4.0", null));
    check.Request();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("recommended"));
  }

  [Fact]
  public void Dismiss_recommended_modal_on_escape_and_scrim_tap()
  {
    InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").Should().NotBeNull());

    cut.Find("[data-testid='app-version-modal']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Show_non_dismissible_mandatory_modal_even_if_recommended_was_dismissed()
  {
    InIosApp("1.0.0");
    Dismissed("1.3.0");
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", "1.1.0"));

    var cut = Render<AppVersionPrompt>();

    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("mandatory"));
    TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.English.Update.MandatoryTitle);
    cut.FindAll("[data-testid='app-version-dismiss']").Should().BeEmpty();
    cut.FindAll("[data-testid='app-version-close']").Should().BeEmpty();

    // Escape and scrim tap do not dismiss mandatory updates.
    cut.Find("[data-testid='app-version-modal']").KeyDown(new KeyboardEventArgs { Key = "Escape" });
    cut.Find("[data-testid='app-version-scrim']").Click();
    cut.FindAll("[data-testid='app-version-modal']").Should().ContainSingle();

    cut.Find("[data-testid='app-version-action']").Click();
    _opened.Should().ContainSingle().Which.Should().Be(AppStoreListing.DefaultUrl);
  }

  [Fact]
  public void Render_spanish_copy_when_ui_language_is_spanish()
  {
    InIosApp("1.0.0");
    Dismissed(null);
    Services.GetRequiredService<UiLanguage>().Use(Language.Spanish);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.2.0", "1.1.0"));

    var cut = Render<AppVersionPrompt>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.Spanish.Update.MandatoryTitle));
    TextOf(cut.Find("[data-testid='app-version-action']")).Should().Be(Words.Spanish.Update.MandatoryAction);
  }

  [Fact]
  public void Fail_open_when_version_endpoint_is_unreachable_or_errors()
  {
    var check = InIosApp("1.0.0");
    Dismissed(null);
    Api.Unreachable(HttpMethod.Get, AppVersionPolicy.Route);

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => Reads().Should().Be(1));
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();

    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, HttpStatusCode.ServiceUnavailable);
    check.Request();
    cut.WaitForAssertion(() => Reads().Should().Be(2));
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Re_check_on_resume_and_clear_modal_when_server_lowers_threshold()
  {
    var check = InIosApp("1.0.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.2.0", "1.1.0"));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("mandatory"));

    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.0.0", "1.0.0"));
    check.Request();
    cut.WaitForAssertion(() => cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty());
  }

  [Fact]
  public void Sit_in_the_layout_of_every_page()
  {
    var layout = File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"));

    layout.Should().Contain("<AppVersionPrompt />");
  }

  [Fact]
  public void Dismiss_recommended_modal_via_close_button_and_scrim_click()
  {
    var check = InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-close']").Should().NotBeNull());

    cut.Find("[data-testid='app-version-close']").Click();
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();

    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.4.0", null));
    check.Request();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-scrim']").Should().NotBeNull());

    cut.Find("[data-testid='app-version-scrim']").Click();
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Render_spanish_recommended_copy_when_ui_language_is_spanish()
  {
    InIosApp("1.2.0");
    Dismissed(null);
    Services.GetRequiredService<UiLanguage>().Use(Language.Spanish);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.Spanish.Update.RecommendedTitle));
    TextOf(cut.Find("[data-testid='app-version-body']")).Should().Be(Words.Spanish.Update.RecommendedBody);
    TextOf(cut.Find("[data-testid='app-version-action']")).Should().Be(Words.Spanish.Update.RecommendedAction);
    TextOf(cut.Find("[data-testid='app-version-dismiss']")).Should().Be(Words.Spanish.Update.Dismiss);
  }

  [Fact]
  public void Keep_working_in_session_when_local_storage_is_unavailable()
  {
    var check = InIosApp("1.2.0");
    JSInterop.Setup<string?>("localStorage.getItem", AppVersionMemory.StorageKey).SetException(new Microsoft.JSInterop.JSException("blocked"));
    JSInterop.SetupVoid("localStorage.setItem", AppVersionMemory.StorageKey, "1.3.0").SetException(new Microsoft.JSInterop.JSException("blocked"));
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-dismiss']").Should().NotBeNull());

    cut.Find("[data-testid='app-version-dismiss']").Click();
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();

    // Still suppressed for this session on resume.
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));
    check.Request();
    cut.WaitForAssertion(() => Reads().Should().Be(2));
    cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty();
  }

  [Fact]
  public void Update_copy_when_language_changes_while_modal_is_open()
  {
    InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.English.Update.RecommendedTitle));

    Services.GetRequiredService<UiLanguage>().Use(Language.Spanish);
    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid='app-version-title']")).Should().Be(Words.Spanish.Update.RecommendedTitle));
  }

  [Fact]
  public async Task Prevent_navigation_while_mandatory_and_let_it_through_without_dismissing_while_recommended()
  {
    var check = InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").Should().NotBeNull());

    // A Universal Link (an invite tapped in Messages) navigates while UPDATE AVAILABLE shows: the invite goes through,
    // the prompt closes for now, and nothing is remembered as dismissed, so it may show again on a later resume.
    await cut.InvokeAsync(() => Navigation.NavigateTo("/games/1234"));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty());
    Navigation.Uri.Should().EndWith("/games/1234");
    DismissWrites().Should().BeEmpty();

    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.4.0", "1.3.0"));
    check.Request();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("mandatory"));

    await cut.InvokeAsync(() => Navigation.NavigateTo("/settings"));
    cut.FindAll("[data-testid='app-version-modal']").Should().ContainSingle();
    Navigation.Uri.Should().NotEndWith("/settings");
  }

  [Fact]
  public async Task Show_the_recommended_prompt_again_on_resume_after_a_navigation_closed_it()
  {
    var check = InIosApp("1.2.0");
    Dismissed(null);
    Api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    var cut = Render<AppVersionPrompt>();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").Should().NotBeNull());

    await cut.InvokeAsync(() => Navigation.NavigateTo("/games/1234"));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid='app-version-modal']").Should().BeEmpty());

    check.Request();
    cut.WaitForAssertion(() => cut.Find("[data-testid='app-version-modal']").GetAttribute("data-kind").Should().Be("recommended"));
  }

  [Fact]
  public async Task Ignore_blank_version_when_remembering_dismissal()
  {
    var memory = new AppVersionMemory(JSInterop.JSRuntime);
    await memory.RememberAsync("   ");

    DismissWrites().Should().BeEmpty();
  }
}
