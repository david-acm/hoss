using Hoss.Domain;

namespace Hoss.Features.ChangeBotLevel;

/// <param name="Name">The bot's name at the table: the one it already had.</param>
public record ChangeBotLevelResponse(int GameId, int Seat, string Name, BotLevel Level);
