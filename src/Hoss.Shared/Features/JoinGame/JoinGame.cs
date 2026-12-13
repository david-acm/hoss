using Hoss.Domain;

namespace Hoss.Features.JoinGame;

/// <summary>Sit down on the chosen team. This is also the HTTP request body.</summary>
public record JoinGame(string Name, Team Team);
