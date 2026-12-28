using Hoss.Domain;

namespace Hoss.Features.ChangeBotLevel;

/// <summary>The bot whose level was changed, as it plays now.</summary>
/// <param name="Name">The bot's name at the table: the one it already had.</param>
public record ChangeBotLevelResponse(int GameId, int Seat, string Name, BotLevel Level);
