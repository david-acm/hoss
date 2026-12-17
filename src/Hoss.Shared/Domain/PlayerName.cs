namespace Hoss.Domain;

/// <summary>The rules for a name a person types (stub).</summary>
public static class PlayerName
{
  public const int MaxLength = 30;

  public const int MaxCodeUnits = 2 * MaxLength;

  public static string Normalize(string? typed) => throw new NotImplementedException();

  public static IHossError? Check(string normalized) => throw new NotImplementedException();

  public static int BlocklistSize => throw new NotImplementedException();
}
