using Hoss.Domain;

namespace Hoss.Features.AddBot;

public record AddBotResponse(int GameId, int PlayerId, Team Team, int Seat, string Name, BotLevel Level);
