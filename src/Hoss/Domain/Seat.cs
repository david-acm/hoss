using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>
/// A place at the table, 0–3 clockwise. Teams alternate round the table, so the even seats are
/// NorthSouth and the odd seats EastWest.
/// </summary>
[JsonConverter(typeof(SeatJsonConverter))]
public readonly record struct Seat
{
  public const int Count = 4;

  public Seat(int number)
  {
    ArgumentOutOfRangeException.ThrowIfNegative(number);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(number, Count);
    Number = number;
  }

  public int Number { get; }

  public Team Team => Number % 2 == 0 ? Team.NorthSouth : Team.EastWest;

  public static IReadOnlyList<Seat> All { get; } = [new(0), new(1), new(2), new(3)];

  /// <summary>The team's seats, lowest first.</summary>
  public static IEnumerable<Seat> Of(Team team) => All.Where(s => s.Team == team);

  /// <summary>The seat to the left: one clockwise, wrapping 3 → 0.</summary>
  public Seat Next() => throw new NotImplementedException();

  public override string ToString() => Number.ToString();
}

public sealed class SeatJsonConverter() : IntValueJsonConverter<Seat>(v => new Seat(v), s => s.Number);
