using Hoss.Domain;
using Hoss.Features.LessonHold;

namespace Hoss.Features.Bots;

/// <summary>The lesson holds (stub).</summary>
public sealed class LessonHolds(TimeProvider clock)
{
  public static LessonHoldOutcome Check(HossGame? game, PlayerId playerId, string? seatToken) => throw new NotImplementedException();

  public void Hold(int gameId) => throw new NotImplementedException(clock.ToString());

  public void Release(int gameId) => throw new NotImplementedException();

  public bool IsHeld(int gameId) => throw new NotImplementedException();

  public Task WaitAsync(int gameId, CancellationToken ct) => throw new NotImplementedException();
}
