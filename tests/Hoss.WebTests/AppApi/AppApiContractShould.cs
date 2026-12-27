using System.Text.RegularExpressions;
using Hoss.Ui;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// <c>contracts/app-api.json</c> is generated, never written by hand: it must be what <see cref="AppApiRecorder"/> records
/// from today's <c>GameSession</c> and <c>VisitUsage</c>, like the committed codegen. Refresh it (and, when a build is released, the baseline)
/// with the commands in docs/decisions/0009-app-api-compatibility.md.
/// </summary>
public class AppApiContractShould
{
  /// <summary><c>HOSS_APP_API=write</c> rewrites <c>contracts/app-api.json</c> instead of comparing it.</summary>
  private static bool Writing => Environment.GetEnvironmentVariable("HOSS_APP_API") == "write";

  /// <summary><c>HOSS_APP_API_RELEASE="&lt;build&gt;"</c> records today's contract as the released baseline, named for that build.</summary>
  private static string? Releasing => Environment.GetEnvironmentVariable("HOSS_APP_API_RELEASE") is { Length: > 0 } build ? build : null;

  [Fact]
  public async Task Be_what_the_app_sends_today()
  {
    var recorded = (await AppApiRecorder.RecordAsync()).ToJson();
    if (Writing)
      await File.WriteAllTextAsync(Contracts.Current, recorded);
    if (Releasing is { } build)
      await File.WriteAllTextAsync(Contracts.Released, (AppApiContract.Read(Contracts.Current) with { Release = build }).ToJson());

    File.Exists(Contracts.Current).Should().BeTrue("contracts/app-api.json is committed (HOSS_APP_API=write writes it)");
    (await File.ReadAllTextAsync(Contracts.Current)).Should().Be(recorded,
      "contracts/app-api.json is generated from the app's own calls: rerun with HOSS_APP_API=write and commit it");
  }

  [Fact]
  public async Task Record_every_api_call_of_the_app()
  {
    var recorded = await AppApiRecorder.RecordAsync();

    recorded.Requests.SelectMany(r => r.Calls).Distinct().Should().BeEquivalentTo(AppApiRecorder.ApiCalls(),
      "every call that talks to the server is driven by AppApiRecorder (composites are listed there)");
  }

  [Fact]
  public void Know_every_class_that_calls_the_api()
  {
    var callers = typeof(VisitClient).Assembly.GetTypes()
      .Where(t => t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(VisitClient))))
      .Select(t => t.Name);

    AppApiRecorder.Callers.Select(t => t.Name).Should().BeEquivalentTo(callers, "a class that takes the visit's client sends something the contract must hold");
  }

  [Fact]
  public async Task Record_the_seat_token_on_every_seat_move()
  {
    var recorded = await AppApiRecorder.RecordAsync();

    recorded.Requests.Where(r => r.Route.Contains("{playerId}")).Should().NotBeEmpty()
      .And.OnlyContain(r => r.Headers.Contains("X-Hoss-Seat"));
  }

  [Fact]
  public void Record_every_type_the_app_reads_a_reply_or_push_into()
  {
    // ReadFromJsonAsync<T> (a reply), On<T> (a push), InvokeAsync<T> (a hub method's answer), anywhere in Hoss.Ui. An
    // InvokeAsync<IJSObjectReference> loads a script in the browser (CuePlayer): nothing the server sent.
    var deserialized = Directory.EnumerateFiles(Contracts.Source("src/Hoss.Ui"), "*.cs", SearchOption.AllDirectories)
      .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
      .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"\b(?:ReadFromJsonAsync|On|InvokeAsync)<(?!IJSObjectReference>)(?<type>[\w.]+(?:<[\w., ]+>)?)>\s*\(").Select(m => m.Groups["type"].Value))
      .Distinct()
      .ToList();

    deserialized.Should().NotBeEmpty();
    AppApiRecorder.ReadTypes.Select(r => CSharpName(r.Type)).Should().Contain(deserialized,
      "every reply and push the app reads is listed in AppApiRecorder.ReadTypes, so the read check guards its fields");
  }

  [Fact]
  public async Task Record_the_fields_the_app_reads_from_the_game()
  {
    var recorded = await AppApiRecorder.RecordAsync();

    var game = recorded.Reads!.Single(r => r.From == "GET /api/games/{gameId}").Fields;
    game.Should().Contain("players", "array(object)").And.Contain("players[].name", "string")
      .And.Contain("lastHand", "object?").And.Contain("lastHand.points", "integer").And.Contain("hand", "array(card)");
    recorded.Reads!.Single(r => r.From == "problem").Fields.Should().ContainKey("title");
  }

  private static string CSharpName(Type type) =>
    type == typeof(string) ? "string" : type == typeof(bool) ? "bool" : type == typeof(int) ? "int"
    : type.IsGenericType ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(CSharpName))}>"
    : type.Name;

  [Fact]
  public void Name_the_released_build_in_the_baseline()
  {
    var released = AppApiContract.Read(Contracts.Released);

    released.Release.Should().NotBeNullOrWhiteSpace();
    released.Requests.Should().NotBeEmpty();
  }
}
