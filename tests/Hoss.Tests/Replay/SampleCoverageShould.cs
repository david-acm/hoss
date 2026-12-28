using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Hoss.Domain;
using Hoss.Features.FeedbackInbox;

namespace Hoss.Tests.Replay;

/// <summary>
/// The samples hold everything Hoss stores, so nothing new is left out of <see cref="ReplayShould"/>: a new event, a new
/// field of an event or of a saved game, and a new name in a stored enum each need a sample that has it. When one of these
/// fails, record today's games (Samples/README.md) in the same pull request.
/// </summary>
public class SampleCoverageShould
{
  private const string NewOrRenamed = "all that is stored is in a sample. New? Record today's games (Samples/README.md). Renamed? Stored games have the old name: keep it";

  /// <summary>
  /// What today's code reads but does not store yet, the first of two deploys (docs/deploy-overlap.md): an event's class
  /// (<c>TrickWon</c>), a stored field (<c>HossGame.trump</c>) or a name of a stored enum (<c>Bid.Hoss</c>). The pull request that starts
  /// to store it takes it out again.
  /// </summary>
  private static readonly string[] NotStoredYet = [];

  private static readonly HossStore Store = HossStore.Instance;

  private static readonly Lazy<IReadOnlyList<StoredSample>> All = new(() => [.. Samples.All.Select(Samples.Load)]);

  /// <summary>Every event Hoss stores: the records of the <c>…Events</c> classes, and whatever else the store's projections know.</summary>
  private static IReadOnlyList<Type> StoredEvents { get; } =
  [
    .. typeof(HossEvents).Assembly.GetTypes()
      .Where(t => t is { IsClass: true, IsAbstract: false, IsNestedPublic: true } && t.DeclaringType!.DeclaringType is { } events
        && events.Name.EndsWith("Events", StringComparison.Ordinal))
      .Union(HossStore.Instance.KnownEvents.Where(t => t.Assembly == typeof(HossEvents).Assembly))
      .Where(t => !NotStoredYet.Contains(t.Name)),
  ];

  [Fact]
  public void Know_the_stored_events() =>
    StoredEvents.Should().Contain([typeof(HossEvents.V1.GameCreated), typeof(HossEvents.V2.PlayerJoinedV2), typeof(FeedbackEvents.V1.FeedbackSubmitted)]);

  [Fact]
  public void Hold_every_stored_event()
  {
    var recorded = All.Value.SelectMany(s => s.DotNetTypes.Values).ToHashSet();

    StoredEvents.Select(t => Store.NamesOf(t).DotNetType).Where(name => !recorded.Contains(name)).Should().BeEmpty(NewOrRenamed);
  }

  [Fact]
  public void Hold_a_value_for_every_stored_field_and_every_name_of_every_stored_enum()
  {
    var stored = StoredEvents.Select(type => (Type: type, Values: All.Value.SelectMany(s => s.Events)
      .Where(e => e.Alias == Store.NamesOf(type).Alias).Select(e => JsonNode.Parse(e.Data)))).ToList();
    foreach (var (document, feedback) in new[] { (typeof(HossGame), false), (typeof(FeedbackNote), true) })
      stored.Add((document, Samples.All.Where(name => Samples.IsFeedback(name) == feedback)
        .SelectMany(name => Samples.Load(name).Events).Select(JsonNode? (e) => e.State)));

    var names = new Dictionary<Type, HashSet<string>>();
    var missing = stored.SelectMany(s => Missing(s.Type, [.. s.Values], s.Type.Name, names)).ToList();
    missing.AddRange(names.SelectMany(e => Enum.GetNames(e.Key).Except(e.Value).Select(name => $"{e.Key.Name}.{name}")));

    missing.Except(NotStoredYet).Should().BeEmpty(NewOrRenamed);
    NotStoredYet.Except(missing).Except(typeof(HossEvents).Assembly.GetTypes().Where(IsUnrecordedEvent).Select(t => t.Name))
      .Should().BeEmpty("what is stored now, or is gone, leaves the list: it would excuse a later mistake");

    bool IsUnrecordedEvent(Type type) => type.IsNestedPublic && !All.Value.Any(s => s.DotNetTypes.Values.Any(name => name.StartsWith($"{type.FullName},", StringComparison.Ordinal)));
  }

  /// <summary>The fields of <paramref name="type"/>, and of the objects in it, that no recorded value has; collects the enum names met on the way.</summary>
  private static IEnumerable<string> Missing(Type type, IReadOnlyList<JsonNode?> recorded, string at, Dictionary<Type, HashSet<string>> names)
  {
    type = Nullable.GetUnderlyingType(type) ?? type;
    if (type.IsEnum)
    {
      if (!names.TryGetValue(type, out var seen))
        names[type] = seen = [];
      seen.UnionWith(recorded.Select(value => value!.GetValue<string>()));
      return [];
    }

    var shape = JsonSerializerOptions.Web.GetTypeInfo(type);
    return shape.Kind switch
    {
      JsonTypeInfoKind.Object => shape.Properties.Where(IsStored).SelectMany(field =>
      {
        var values = recorded.Select(value => value![field.Name]).Where(value => value is not null).ToList();
        return values.Count == 0 ? [$"{at}.{field.Name}"] : Missing(field.PropertyType, values, $"{at}.{field.Name}", names);
      }),
      JsonTypeInfoKind.Enumerable => Missing(shape.ElementType!, [.. recorded.SelectMany(value => value!.AsArray())], $"{at}[]", names),
      JsonTypeInfoKind.Dictionary => Missing(shape.ElementType!, [.. recorded.SelectMany(value => value!.AsObject().Select(entry => entry.Value))], $"{at}{{}}", names),
      _ => [],
    };
  }

  /// <summary>Not marked <c>[JsonIgnore]</c>.</summary>
  private static bool IsStored(JsonPropertyInfo field) => field.Get is not null;
}
