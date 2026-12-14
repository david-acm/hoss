using Hoss.Domain;

namespace Hoss.Features.AddBot;

/// <summary>Seat a bot on the chosen team at the chosen level. This is also the HTTP request body.</summary>
public record AddBot(Team Team, BotLevel Level);
