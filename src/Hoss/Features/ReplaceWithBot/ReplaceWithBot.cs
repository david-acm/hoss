using Hoss.Domain;

namespace Hoss.Features.ReplaceWithBot;

/// <summary>
/// A person still at the table (<paramref name="By"/>, from the route) gives the seat of a player who left to a
/// bot. <paramref name="Seat"/> and <paramref name="Level"/> come from the body (<see cref="ReplaceWithBotRequest"/>).
/// </summary>
public record ReplaceWithBot(PlayerId By, int Seat, BotLevel Level);

/// <summary>The HTTP request body: <c>{"seat": 1, "level": "Easy"}</c>.</summary>
public record ReplaceWithBotRequest(int Seat, BotLevel Level);
