using Hoss.Domain;

namespace Hoss.Features.ReplaceWithBot;

/// <param name="Name">The bot's name at the table.</param>
public record ReplaceWithBotResponse(int GameId, int Seat, string Name, BotLevel Level);
