using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>The previous version's classes, loaded beside this version's to see what they make of a stored event or a queued message.</summary>
public sealed class PreviousClasses : IDisposable
{
  private readonly Context _context = new(PreviousServer.Dll);
  private readonly JsonSerializerOptions _asStored = new(JsonSerializerDefaults.Web);

  /// <summary>Why the previous version can't read an event, stored under this .NET name with this JSON; null when it can.</summary>
  public string? Refuse(string storedClass, string json)
  {
    var name = storedClass.Split(", ");
    if (_context.LoadFromAssemblyName(new AssemblyName(name[1])).GetType(name[0]) is not { } type)
      return $"{name[0]}: it has no such event, and plays on as if it never happened";
    try
    {
      JsonSerializer.Deserialize(json, type, _asStored);
      return null;
    }
    catch (JsonException e)
    {
      return $"{name[0]}: {e.Message}";
    }
  }

  /// <summary>Why the previous version can't handle a queued message of this version's class; null when it can.</summary>
  public string? RefuseMessage(Type message)
  {
    if (_context.LoadFromAssemblyName(message.Assembly.GetName()).GetType(message.FullName!) is not { } previous)
      return $"{message.FullName}: it has no such message, and never handles it";
    var sent = Fields(message);
    return Fields(previous).Except(sent).ToList() is { Count: > 0 } missing ? $"{message.FullName}: it finds no {string.Join(", ", missing)}" : null;

    static IReadOnlyList<string> Fields(Type type) => [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite)
      .Select(p => $"{p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? p.Name} ({p.PropertyType})")];
  }

  public void Dispose() => _context.Unload();

  /// <summary>Hoss's own assemblies from the previous version's folder; everything else is shared with the test.</summary>
  private sealed class Context(string dll) : AssemblyLoadContext(isCollectible: true)
  {
    protected override Assembly? Load(AssemblyName assembly) =>
      assembly.Name is "Hoss" or "Hoss.Shared" ? LoadFromAssemblyPath(Path.Join(Path.GetDirectoryName(dll), $"{assembly.Name}.dll")) : null;
  }
}
