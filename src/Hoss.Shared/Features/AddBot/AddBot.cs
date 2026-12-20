using Hoss.Domain;

namespace Hoss.Features.AddBot;

/// <summary>
/// A person seated at the table (<paramref name="By"/>, from the route) seats a bot on <paramref name="Team"/> at
/// <paramref name="Level"/>. The team and level come from the body (<see cref="AddBotRequest"/>).
/// </summary>
public record AddBot(PlayerId By, Team Team, BotLevel Level);

/// <summary>The HTTP request body: <c>{"team": "EastWest", "level": "Easy"}</c>.</summary>
public record AddBotRequest(Team Team, BotLevel Level);
