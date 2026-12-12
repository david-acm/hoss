using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>The redaction: the only way a <see cref="HossGame"/> leaves the server.</summary>
public static class GameView
{
  public static GameResponse For(HossGame game, PlayerId? viewer) => throw new NotImplementedException();
}
