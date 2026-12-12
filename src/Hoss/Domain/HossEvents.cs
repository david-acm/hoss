namespace Hoss.Domain;

// The persisted contract: one stream per game ("hoss-{code}"), folded by HossGame. Events stay in the
// shared kernel (not in the slice that emits them) because HossGame — the innermost layer — folds them.
// Never change a stored V1 record: add a V2 next to it and teach HossGame to fold both.
public static class HossEvents
{
  public static class V1
  {
    /// <summary>An empty lobby was opened under this game code.</summary>
    public record GameCreated(GameId GameId);

    /// <summary>A player sat down at the lowest free seat of the team they chose.</summary>
    public record PlayerJoined(PlayerId PlayerId, string Name, Team Team, Seat Seat);

    /// <summary>A seated player declared themselves ready to play.</summary>
    public record PlayerReady(PlayerId PlayerId);
  }
}
