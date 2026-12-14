using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hoss.Domain;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// How a value looks on the wire, as one word the contract can compare: <c>string</c>, <c>integer</c>, <c>number</c>,
/// <c>boolean</c>, <c>uuid</c>, <c>date-time</c>, <c>enum(A|B)</c> (enums travel by name), <c>card</c> (a type with its own
/// converter, by its name), <c>array(T)</c>; a trailing <c>?</c> when it may be null. The app's and the server's types are
/// described the same way, so a type renamed on one side but written the same on the wire is no change.
/// </summary>
public static class JsonShape
{
  private static readonly NullabilityInfoContext Nullability = new();

  /// <summary>The JSON fields of a body type, by their wire name, in declaration order.</summary>
  public static IReadOnlyDictionary<string, string> FieldsOf(Type type) =>
    Properties(type).ToDictionary(p => p.Name, p => p.Shape);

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
    type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(p => p.GetMethod is not null && p.GetIndexParameters().Length == 0 && p.GetCustomAttribute<JsonIgnoreAttribute>() is null)
      .OrderBy(p => p.MetadataToken)
      .Select(p => (
        p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(p.Name),
        Of(p.PropertyType, Nullability.Create(p).ReadState == NullabilityState.Nullable),
        p));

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
