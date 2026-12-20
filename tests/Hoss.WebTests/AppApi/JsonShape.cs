using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hoss.Domain;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// How a value looks on the wire, as one word the contract can compare: <c>string</c>, <c>integer</c>, <c>number</c>,
/// <c>boolean</c>, <c>uuid</c>, <c>date-time</c>, <c>enum(A|B)</c> (enums travel by name), <c>card</c> (a type with its own
/// converter, by its name), <c>array(T)</c>, <c>map(T)</c> (an object keyed by name, a dictionary); a trailing <c>?</c> when it may be null. The app's and the server's types are
/// described the same way, so a type renamed on one side but written the same on the wire is no change.
/// </summary>
public static class JsonShape
{
  private static readonly NullabilityInfoContext Nullability = new();

  /// <summary>The JSON fields of a body type, by their wire name, in declaration order.</summary>
  public static IReadOnlyDictionary<string, string> FieldsOf(Type type) =>
    Properties(type).ToDictionary(p => p.Name, p => p.Shape);

  /// <summary>
  /// What a reply carries, field by field, as one flat map: a field holding an object reads <c>object</c> and its own
  /// fields follow under <c>name.</c>; a list of objects reads <c>array(object)</c> and its items' fields follow under
  /// <c>name[].</c>. A reply that is not an object (a map, an enum) is the one entry <c>$</c>. The read check
  /// (<see cref="AppApiCompatibility"/>) compares these paths: what an app build reads against what the server sends.
  /// </summary>
  public static IReadOnlyDictionary<string, string> TreeOf(Type type)
  {
    var tree = new Dictionary<string, string>();
    if (IsObject(type))
      AddFields(type, "", tree, [type]);
    else
      tree["$"] = Of(type);
    return tree;
  }

  private static void AddFields(Type type, string prefix, Dictionary<string, string> tree, HashSet<Type> path)
  {
    foreach (var (name, property) in Named(type).Where(p => p.Property.GetCustomAttribute<JsonExtensionDataAttribute>() is null))
    {
      var nullable = Nullability.Create(property).ReadState == NullabilityState.Nullable;
      var valueType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
      var key = prefix + name;
      if (IsObject(valueType))
      {
        tree[key] = nullable ? "object?" : "object";
        if (path.Add(valueType))
        {
          AddFields(valueType, key + ".", tree, path);
          path.Remove(valueType);
        }
      }
      else if (ItemType(valueType) is { } item && IsObject(item))
      {
        tree[key] = nullable ? "array(object)?" : "array(object)";
        if (path.Add(item))
        {
          AddFields(item, key + "[].", tree, path);
          path.Remove(item);
        }
      }
      else
        tree[key] = Of(property.PropertyType, nullable);
    }
  }

  /// <summary>A type that travels as a JSON object of its own properties (a record or class with no converter of its own).</summary>
  private static bool IsObject(Type type) =>
    !type.IsPrimitive && !type.IsEnum && type != typeof(string) && type != typeof(decimal) && type != typeof(Guid)
    && type != typeof(DateTime) && type != typeof(DateTimeOffset) && Nullable.GetUnderlyingType(type) is null
    && type.GetCustomAttribute<JsonConverterAttribute>() is null && !typeof(IEnumerable).IsAssignableFrom(type);

  private static Type? ItemType(Type type) =>
    type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type)
      && type.GetInterfaces().Append(type).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>)) is { } items
      ? items.GetGenericArguments()[0]
      : null;

  /// <summary>The body fields a server type needs: neither nullable nor given a default by its constructor.</summary>
  public static IReadOnlySet<string> RequiredFieldsOf(Type type)
  {
    var defaults = type.GetConstructors()
      .SelectMany(c => c.GetParameters())
      .Where(p => p.HasDefaultValue)
      .Select(p => p.Name!)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
    return Properties(type)
      .Where(p => !p.Shape.EndsWith('?') && !defaults.Contains(p.Property.Name))
      .Select(p => p.Name)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);
  }

  public static string Of(ParameterInfo parameter) =>
    Of(parameter.ParameterType, Nullability.Create(parameter).WriteState == NullabilityState.Nullable);

  public static string Of(Type type, bool nullable = false)
  {
    if (Nullable.GetUnderlyingType(type) is { } inner)
      return Of(inner, nullable: true);
    var shape = Kind(type);
    return nullable ? shape + "?" : shape;
  }

  /// <summary>Whether a value the app sends as <paramref name="sent"/> is read by a server that takes <paramref name="read"/>.</summary>
  public static bool Accepts(string read, string sent)
  {
    if (sent.EndsWith('?') && !read.EndsWith('?'))
      return false;   // the app may send null, the server would refuse it
    (read, sent) = (read.TrimEnd('?'), sent.TrimEnd('?'));
    if (Members(read) is { } known && Members(sent) is { } used)
      return used.All(known.Contains);   // an enum may grow, never lose a name the app sends
    return read == sent;
  }

  private static string[]? Members(string shape) =>
    shape.StartsWith("enum(", StringComparison.Ordinal) ? shape[5..^1].Split('|') : null;

  private static IEnumerable<(string Name, string Shape, PropertyInfo Property)> Properties(Type type) =>
    Named(type).Select(p => (p.Name, Of(p.Property.PropertyType, Nullability.Create(p.Property).ReadState == NullabilityState.Nullable), p.Property));

  private static IEnumerable<(string Name, PropertyInfo Property)> Named(Type type) =>
    type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
      // [JsonIgnore] hides a property only when it is Always (ProblemDetails' WhenWritingNull fields are sent).
      .Where(p => p.GetMethod is not null && p.GetIndexParameters().Length == 0
        && p.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always })
      .OrderBy(p => p.MetadataToken)
      .Select(p => (p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(p.Name), p));

  private static string Kind(Type type)
  {
    if (type == typeof(string))
      return "string";
    if (type == typeof(bool))
      return "boolean";
    if (type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte))
      return "integer";
    if (type == typeof(double) || type == typeof(float) || type == typeof(decimal))
      return "number";
    if (type == typeof(Guid))
      return "uuid";
    if (type == typeof(DateTime) || type == typeof(DateTimeOffset))
      return "date-time";

    var converter = type.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType;
    if (type.IsEnum)
      return converter is { IsGenericType: true } c && c.GetGenericTypeDefinition() == typeof(JsonStringEnumConverter<>)
        ? $"enum({string.Join("|", Enum.GetNames(type))})"
        : "integer";
    if (converter is not null)
      return IsIntValue(converter) ? "integer" : type.Name.ToLowerInvariant();
    if (type.GetInterfaces().Append(type).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)) is { } map
        && map.GetGenericArguments()[0] == typeof(string))
      return $"map({Of(map.GetGenericArguments()[1])})";
    if (type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>)) is { } items
        && typeof(IEnumerable).IsAssignableFrom(type))
      return $"array({Of(items.GetGenericArguments()[0])})";

    throw new NotSupportedException(
      $"{type.FullName} has no JSON shape yet: describe it in {nameof(JsonShape)} (a nested object would list its fields).");
  }

  private static bool IsIntValue(Type converter)
  {
    for (var t = converter; t is not null; t = t.BaseType)
      if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IntValueJsonConverter<>))
        return true;
    return false;
  }
}
