using Hoss.Domain;

namespace Hoss.Features.ChangeBotLevel;

/// <summary>
/// A person seated in the lobby (<paramref name="By"/>, from the route) has the bot in <paramref name="Seat"/> play at
/// <paramref name="Level"/>. The seat and level come from the body (<see cref="ChangeBotLevelRequest"/>).
/// </summary>
public record ChangeBotLevel(PlayerId By, int Seat, BotLevel Level);

/// <summary>The HTTP request body: <c>{"seat": 1, "level": "Medium"}</c>.</summary>
public record ChangeBotLevelRequest(int Seat, BotLevel Level);
