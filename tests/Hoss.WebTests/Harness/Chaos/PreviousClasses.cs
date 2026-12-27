using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>The previous version's classes, loaded beside this version's to see what they make of a stored event.</summary>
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

  public void Dispose() => _context.Unload();

  /// <summary>Hoss's own assemblies from the previous version's folder; everything else is shared with the test.</summary>
  private sealed class Context(string dll) : AssemblyLoadContext(isCollectible: true)
  {
    protected override Assembly? Load(AssemblyName assembly) =>
      assembly.Name is "Hoss" or "Hoss.Shared" ? LoadFromAssemblyPath(Path.Join(Path.GetDirectoryName(dll), $"{assembly.Name}.dll")) : null;
  }
}
