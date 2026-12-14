namespace Hoss.WebTests.AppApi;

/// <summary>How a value looks on the wire (stub: the implementation follows the failing tests).</summary>
public static class JsonShape
{
  public static IReadOnlyDictionary<string, string> FieldsOf(Type type) => throw new NotImplementedException();

  public static bool Accepts(string read, string sent) => throw new NotImplementedException();
}
