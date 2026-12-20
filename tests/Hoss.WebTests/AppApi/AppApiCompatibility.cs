using System.Text;

namespace Hoss.WebTests.AppApi;

/// <summary>One request of an app build that the server would no longer serve as that build expects.</summary>
public sealed record AppApiBreak(string Request, string Problem);

/// <summary>
/// The App API compatibility check (docs/decisions/0009-app-api-compatibility.md): every request a released app build
/// sends must still find a route on the server that reads it the same way, and every field it reads from a reply or a
/// push must still be sent in a shape it reads. Pure: the app side is an
/// <see cref="AppApiContract"/>, the server side a <see cref="ServerApi"/>.
/// </summary>
public static class AppApiCompatibility
{
  public static IReadOnlyList<AppApiBreak> Check(AppApiContract app, ServerApi server)
  {
    var breaks = new List<AppApiBreak>();
    foreach (var request in app.Requests)
      breaks.AddRange(Check(request, server).Select(problem => new AppApiBreak(request.ToString(), problem)));

    var hub = server.Hubs.FirstOrDefault(h => ServerApi.PathShape(h.Route) == ServerApi.PathShape(app.Hub.Route));
    if (hub is null)
      breaks.Add(new AppApiBreak($"hub {app.Hub.Route}", $"no SignalR hub is mapped at {app.Hub.Route}"));
    else
      foreach (var call in app.Hub.Invokes)
        if (hub.Methods.FirstOrDefault(m => string.Equals(m.Method, call.Method, StringComparison.OrdinalIgnoreCase)) is not { } method)
          breaks.Add(new AppApiBreak($"hub {app.Hub.Route} {call.Method}", $"the hub has no method {call.Method}"));
        else if (method.Args.Count != call.Args.Count || method.Args.Zip(call.Args).Any(a => !JsonShape.Accepts(a.First, a.Second)))
          breaks.Add(new AppApiBreak($"hub {app.Hub.Route} {call.Method}",
            $"the hub's {call.Method} takes ({string.Join(", ", method.Args)}), the app sends ({string.Join(", ", call.Args)})"));

    foreach (var read in app.Reads ?? [])
      breaks.AddRange(Check(read, server).Select(problem => new AppApiBreak(read.ToString(), problem)));

    return breaks;
  }

  /// <summary>
  /// The read check (ADR 0009, amended by ADR 0010): every field an app build reads from a reply or a push must still be
  /// sent, in a shape that build can read: not renamed or removed, not made nullable where it read a value, no enum name it
  /// does not know. A new field never breaks (the app ignores it).
  /// </summary>
  private static IEnumerable<string> Check(AppRead read, ServerApi server)
  {
    if (Sent(read.From, server) is not { } sent)
    {
      yield return $"the server no longer sends {read.From}";
      yield break;
    }

    foreach (var (field, shape) in read.Fields)
      if (!sent.TryGetValue(field, out var sends))
        yield return $"the server no longer sends the field {field}";
      else if (!JsonShape.Accepts(shape, sends))
        yield return $"the field {field} is {sends} on the server, the app reads {shape}";
  }

  /// <summary>What the server sends for <paramref name="from"/>: a route's reply (<c>GET /api/games/{gameId}</c>) or one of <see cref="ServerApi.Sends"/>.</summary>
  private static IReadOnlyDictionary<string, string>? Sent(string from, ServerApi server)
  {
    if (server.Sends.TryGetValue(from, out var sent))
      return sent;
    if (from.Split(' ', 2) is not [var method, var route] || !route.StartsWith('/'))
      return null;
    var path = ServerApi.PathShape(route);
    return server.Routes.FirstOrDefault(r => ServerApi.PathShape(r.Route) == path && Same(r.Method, method))?.Reply;
  }

  private static IEnumerable<string> Check(AppRequest request, ServerApi server)
  {
    var path = ServerApi.PathShape(request.Route);
    var onPath = server.Routes.Where(r => ServerApi.PathShape(r.Route) == path).ToList();
    var route = onPath.FirstOrDefault(r => string.Equals(r.Method, request.Method, StringComparison.OrdinalIgnoreCase));
    if (route is null)
    {
      yield return onPath.Count == 0
        ? $"no route matches {request.Method} {request.Route} (removed or moved: the server answers 404)"
        : $"{request.Route} no longer answers {request.Method} (only {string.Join(", ", onPath.Select(r => r.Method))})";
      yield break;
    }

    foreach (var name in request.Query.Where(q => !route.Query.Any(p => Same(p.Name, q))))
      yield return $"the server no longer reads the query value {name}";
    foreach (var needed in route.Query.Where(p => p.Required && !request.Query.Any(q => Same(p.Name, q))))
      yield return $"the server needs the query value {needed.Name}, which the app does not send";
    foreach (var needed in route.Headers.Where(h => h.Required && !request.Headers.Any(s => Same(h.Name, s))))
      yield return $"the server needs the header {needed.Name}, which the app does not send";

    switch (request.Body, route.Body)
    {
      case (null, null):
        break;
      case (null, not null):
        yield return "the server now reads a body, and the app sends none";
        break;
      case (not null, null):
        yield return "the server no longer reads the body the app sends";
        break;
      case ({ } sent, { } read):
        foreach (var (name, shape) in sent)
          if (read.FirstOrDefault(f => Same(f.Key, name)) is not { Key: not null } field)
            yield return $"the server no longer reads the body field {name}";
          else if (!JsonShape.Accepts(field.Value, shape))
            yield return $"the body field {name} is {field.Value} on the server, the app sends {shape}";
        foreach (var name in route.RequiredFields.Where(f => !sent.Keys.Any(s => Same(f, s))))
          yield return $"the server needs the body field {name}, which the app does not send";
        break;
    }
  }

  private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

  /// <summary>
  /// The verdict and the report (Markdown, for the job summary): with the switch on any break fails; off, the breaks are
  /// only reported.
  /// </summary>
  public static AppApiVerdict Judge(IReadOnlyList<AppApiBreak> breaks, AppApiSwitch enforcement, string baseline)
  {
    var report = new StringBuilder()
      .AppendLine("### App API compatibility")
      .AppendLine()
      .AppendLine($"Baseline: `contracts/app-api.released.json` ({baseline}). Enforcement (`contracts/app-live`): "
        + (enforcement == AppApiSwitch.On ? "**on**, a break fails the build." : "**off**, breaks are reported and never fail the build."))
      .AppendLine();
    if (breaks.Count == 0)
      report.AppendLine("Every request of the released app still works on this server, and every field it reads is still sent.");
    else
    {
      report.AppendLine($"**{breaks.Count} request(s) or read(s) of the released app would break on this server:**")
        .AppendLine()
        .AppendLine("| Request or read | What breaks |")
        .AppendLine("|---|---|");
      foreach (var b in breaks)
        report.AppendLine($"| `{b.Request}` | {b.Problem} |");
      report.AppendLine()
        .AppendLine(enforcement == AppApiSwitch.On
          ? "Keep the old shape working (a compatibility route that forwards to the slice; a field kept beside its new name) until no supported app build sends or reads it."
          : "Once the app is live (`contracts/app-live` on) each of these fails the PR: keep the old shape working until no supported app build sends or reads it.");
    }

    return new AppApiVerdict(enforcement == AppApiSwitch.On && breaks.Count > 0, report.ToString());
  }
}

/// <summary>Whether a break fails the build, and the report either way.</summary>
public sealed record AppApiVerdict(bool Fails, string Report);

/// <summary>
/// The one switch (<c>contracts/app-live</c>): <see cref="Off"/> until the app is live in the App Store, then
/// <see cref="On"/>. The file's first line that is neither blank nor a <c>#</c> comment is <c>on</c> or <c>off</c>.
/// </summary>
public enum AppApiSwitch
{
  Off,
  On,
}

public static class AppApiSwitchFile
{
  public static AppApiSwitch Parse(string text)
  {
    var value = text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith('#'));
    return value switch
    {
      "on" => AppApiSwitch.On,
      "off" => AppApiSwitch.Off,
      _ => throw new FormatException($"contracts/app-live must say 'on' or 'off' (found '{value}')."),
    };
  }
}
