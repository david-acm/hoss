using System.Buffers;
using System.Text;
using System.Text.Json.Nodes;
using JasperFx.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polecat;

namespace Hoss.Tests.Replay;

/// <summary>
/// The event store as production configures it (<c>AddHoss</c>), without a database: how it writes an event or a saved
/// game as JSON, the names it stores with them, and the class it reads a stored event back into. It never connects.
/// </summary>
public sealed class HossStore : IDisposable
{
  private readonly ServiceProvider _services;
  private readonly StoreOptions _options;

  private HossStore()
  {
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
    services.AddHoss("Server=never-connected;Database=none;Integrated Security=true;Encrypt=True");
    _services = services.BuildServiceProvider();
    _options = ((DocumentStore)_services.GetRequiredService<IDocumentStore>()).Options;
  }

  public static HossStore Instance { get; } = new();

  /// <summary>The JSON the store keeps for an event or a document.</summary>
  public string Write(object value)
  {
    var json = new ArrayBufferWriter<byte>();
    _options.Serializer.ToJson(value, json);
    return Encoding.UTF8.GetString(json.WrittenSpan);
  }

  public JsonObject WriteObject(object value) => (JsonObject)JsonNode.Parse(Write(value))!;

  public object Read(Type type, string json) => _options.Serializer.FromJson(type, Encoding.UTF8.GetBytes(json));

  public T Read<T>(string json) => (T)Read(typeof(T), json);

  /// <summary>The two names stored with an event: its alias (<c>hand_dealt</c>) and its .NET type.</summary>
  public (string Alias, string DotNetType) NamesOf(Type type) =>
    _options.EventGraph.EventMappingFor(type) is var mapping ? (mapping.EventTypeName, mapping.DotNetTypeName) : default;

  /// <summary>
  /// The class a stored event is read into. The store looks it up by the stored .NET type, not by the alias, and
  /// <b>leaves an event out without an error</b> when it finds none: null here is an event lost.
  /// </summary>
  public Type? TypeOf(string dotNetType) => _options.EventGraph.ResolveEventType(dotNetType);

  /// <summary>The event types the store knows from its projections.</summary>
  public IEnumerable<Type> KnownEvents => _options.EventGraph.AllKnownEventTypes().Select(e => e.EventType);

  /// <summary>The query that reads a document, which names its table: a renamed class reads from a new, empty one.</summary>
  public string QueryFor<T>() where T : class
  {
    var session = _services.GetRequiredService<IDocumentStore>().QuerySession();   // holds nothing: it never connected
    return session.ToSql(session.Query<T>());
  }

  /// <summary>An event as a projection receives it.</summary>
  public static IEvent<T> Wrap<T>(T data, string streamKey, DateTimeOffset at) where T : notnull =>
    new Event<T>(data) { StreamKey = streamKey, Timestamp = at };

  public void Dispose() => _services.Dispose();
}
