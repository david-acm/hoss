namespace Hoss.Features;

/// <summary>
/// Cascaded by every slice that appends to a game: Wolverine publishes it through the Polecat outbox, so
/// it is handled only after the events commit (a rejected command returns <c>null</c> and pushes nothing).
/// <see cref="Realtime.GameChangedHandler"/> turns it into the SignalR push.
/// </summary>
public record GameChanged(int GameId);
