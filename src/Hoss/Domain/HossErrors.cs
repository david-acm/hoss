namespace Hoss.Domain;

/// <summary>
/// Validation-as-events: a decider returns one of these instead of throwing. The endpoint maps the
/// first one to a 400 ProblemDetails and appends nothing, and <see cref="HossGame"/> has no Apply for
/// them, so they are inert on replay.
/// </summary>
public interface IHossError;

public record PlayerNameRequired : IHossError;

public record PlayerNameTaken(string Name) : IHossError;

public record TeamFull(Team Team) : IHossError;

public record PlayerNotInGame(PlayerId PlayerId) : IHossError;

public record PlayerAlreadyReady(PlayerId PlayerId) : IHossError;
