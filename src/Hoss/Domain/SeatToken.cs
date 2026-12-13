namespace Hoss.Domain;

/// <summary>The secret that proves a caller sits in a seat (docs/decisions/0005-seat-tokens.md). Not implemented yet.</summary>
public static class SeatToken
{
  public const string Header = "X-Hoss-Seat";

  public static string New() => throw new NotImplementedException();

  public static string Hash(string token) => throw new NotImplementedException();

  public static bool Proves(SeatedPlayer seat, string? token) => throw new NotImplementedException();
}
