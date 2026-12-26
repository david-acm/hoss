using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>Where the game is. Stored by name; later stages (playing, finished, ...) are appended.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GameStage>))]
public enum GameStage
{
  /// <summary>Players are joining and readying up.</summary>
  Lobby,

  /// <summary>Four seated and ready (or a hand just ended): waiting for the dealer to deal.</summary>
  ReadyToDeal,

  /// <summary>Cards are dealt; each seat bids once, starting left of the dealer, until a Hoss: then both its opponents answer it, in either order.</summary>
  Bidding,

  /// <summary>Bidding is won; the winner names trump.</summary>
  SelectingTrump,

  /// <summary>Trump is named; the active seats play six tricks.</summary>
  Playing,

  /// <summary>A team reached 31 or more (rule 9). Nothing more happens.</summary>
  Finished,

  /// <summary>
  /// A lone player (Hoss or Double Hoss) named trump: they skip, or ask their partner for a card while
  /// discarding one in the same move, and the partner gives it (rules 5, 7, 8). Play opens afterwards.
  /// </summary>
  Exchanging,
}
