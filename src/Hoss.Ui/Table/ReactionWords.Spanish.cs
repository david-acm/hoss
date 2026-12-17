using Hoss.Domain;
using Hoss.Features.QuickReactions;

namespace Hoss.Ui.Table;

/// <summary>
/// The table's shouts in Spanish (docs/spanish-glossary.md, the owner: fresh lines in the same moods, not translations):
/// one list per moment of <see cref="ReactionWords.All"/>, keyed by the English list that names the moment, plus the
/// season's, the bots' and the quick reactions'. Neutral Latin American Spanish with tú, short enough for a bubble, the
/// same owner-approved emoji, about as many of them as in English.
/// </summary>
public static class SpanishShouts
{
  private static readonly Dictionary<WordList, WordList> Lists = new(ReferenceEqualityComparer.Instance)
  {
    [TrickWords.Winner] = new(ReactionMood.Cheer,
      ["¡Ajá!", "¡Mía!", Shout.Say("¡Te lo dije!", "😏"), "¡Para acá!", Shout.Only("😎", "¡Qué estilo!"), Shout.Say("¡Dámela!", "🙌"), "¡Gracias!"]),
    [TrickWords.Loser] = new(ReactionMood.Groan,
      ["¡No puede ser!", Shout.Say("¡Casi!", "😬"), "¡Rayos!", "¡Caramba!", "¡Ay, no!", Shout.Only("🙈", "¡No quiero ver!"), Shout.Only("🤦", "¡Qué despiste!")]),
    [TrumpedWords.Winner] = new(ReactionMood.Cheer,
      [Shout.Say("¡Con trump!", "💥"), "¡No tan rápido!", "¡Por encima!", "¡Te la quité!", "¡Te agarré!", "¡Lo siento… no!", Shout.Only("😏", "¡Je!")]),
    [TrumpedWords.Victim] = new(ReactionMood.Groan,
      ["¡Oye!", "¡Me robaron!", "¡No es justo!", "¿En serio?", "¡Qué descaro!", Shout.Say("¡Pobre carta!", "😭"), Shout.Only("😱", "¡Qué susto!")]),
    [HossWords.Opponent] = new(ReactionMood.Tease,
      ["¡Ya veremos!", "¡Qué valiente!", "¡Puro cuento!", Shout.Say("¡A ver!", "🤨"), "¿Ah, sí?", "¡Qué audacia!", Shout.Only("👀", "¡Te estamos viendo!"),
       Shout.Say("¡Arre!", "🐴")]),
    [DoubleHossWords.Table] = new(ReactionMood.Wow,
      ["¡Se armó!", "¡Doble problema!", Shout.Say("¡Duelo!", "🤠"), "¡Allá vamos!", "¡Sin retroceder!", Shout.Only("🍿", "¡Esto se pone bueno!")]),
    [StuckDealerWords.Dealer] = new(ReactionMood.Tease,
      ["¡Me tocó!", Shout.Say("¡Ya, apuesto!", "🙄"), "¡Qué amables…!", "¡Ahí va!", "¡Cómo no…!", "¡Gracias, eh!", Shout.Only("😅", "¡Uf, ahí va!")]),
    [HandMadeWords.Bidder] = new(ReactionMood.Cheer,
      ["¡Hecho!", Shout.Say("¡Lo dije!", "🎯"), "¡Así se hace!", "¡Clavado!", "¡Facilito!", "¡Te lo advertí!", Shout.Only("💪", "¡Con fuerza!")]),
    [SetWords.Ours] = new(ReactionMood.Groan,
      ["¡Nos hundieron!", "¡Auch!", "¡Rayos!", "¡Caramba!", Shout.Say("¡Eso dolió!", "🤕"), "¡Por poquito!", Shout.Only("😵", "¡Noqueados!")]),
    [SetWords.Theirs] = new(ReactionMood.Cheer,
      ["¡Los agarramos!", "¡Les enseñamos!", "¡Hundidos!", "¡Aquí no pasan!", Shout.Say("¡Equipazo!", "🙌"), "¡Los frenamos!",
       Shout.Only("🎉", "¡A celebrar!")]),
    [CleanSweepWords.Ours] = new(ReactionMood.Cheer,
      [Shout.Say("¡Barrida!", "🧹"), "¡Las seis!", "¡Tómala!", Shout.Say("¡Impecable!", "✨"), "¡Pan comido!", Shout.Only("🔥", "¡Imparables!")]),
    [CleanSweepWords.Theirs] = new(ReactionMood.Wow,
      ["¡Barrida!", "¡Increíble!", "Guau…", "¡Nadie los para!", "¿¡Las seis!?", Shout.Only("🤯", "¡Me voló la cabeza!")]),
    [SwingWords.Ours] = new(ReactionMood.Cheer,
      ["¡Qué vuelta!", "¡Remontada!", Shout.Say("¡Volvimos!", "💪"), "¡Esto sigue!", Shout.Only("🚀", "¡Despegamos!")]),
    [SwingWords.Theirs] = new(ReactionMood.Wow,
      ["¡Qué vuelta!", Shout.Say("Ay, ay…", "😬"), "¡Esto sigue!", "¡Por poco tiempo!", Shout.Only("😮", "¡Uy!")]),
    [GameOverWords.Won] = new(ReactionMood.Cheer,
      ["¡Tómala!", Shout.Say("¡Victoria!", "🏆"), "¡Te lo dije!", "¡Ajá!", Shout.Say("¡Campeones!", "👑"), "¡Pan comido!", Shout.Only("🥳", "¡Fiesta!")]),
    [GameOverWords.Lost] = new(ReactionMood.Groan,
      ["La próxima…", "¡Revancha!", "¡Por poquito!", "¡No puede ser!", "¡Caramba!", "¡Rayos!", Shout.Only("😩", "¡Ay, no!")]),
  };

  /// <summary>The Spanish words for <paramref name="moment"/> (an English list of <see cref="ReactionWords.All"/>).</summary>
  public static WordList Of(WordList moment) => Lists.TryGetValue(moment, out var spanish) ? spanish : moment;

  /// <summary>The season's Spanish shouts, by the moment's English list (words only, like the English ones).</summary>
  public static IReadOnlyDictionary<WordList, Shout[]> Christmas { get; } = new Dictionary<WordList, Shout[]>(ReferenceEqualityComparer.Instance)
  {
    [TrickWords.Winner] = ["¡Jo jo Hoss!", "¡Jo, jo, jo!"],
    [TrickWords.Loser] = ["¡Bah, qué lata!"],
    [TrumpedWords.Winner] = ["¡Jo jo Hoss!"],
    [TrumpedWords.Victim] = ["¡Carbón para ti!", "¡Bah, qué lata!"],
    [HandMadeWords.Bidder] = ["¡Jo jo Hoss!", "¡Navidad, Navidad!"],
    [SetWords.Ours] = ["¡Bah, qué lata!"],
    [SetWords.Theirs] = ["¡Se portaron mal!"],
    [CleanSweepWords.Ours] = ["¡En trineo!"],
    [CleanSweepWords.Theirs] = ["¡Milagro navideño!"],
    [SwingWords.Ours] = ["¡Jo jo Hoss!"],
    [GameOverWords.Won] = ["¡Feliz Navidad!", "¡Jo jo Hoss!"],
    [GameOverWords.Lost] = ["¡Bah, qué lata!"],
  };

  /// <summary>Every Spanish list as it is said at Christmas.</summary>
  public static IReadOnlyList<WordList> AllAtChristmas => [.. ReactionWords.All.Select(l => l.In(Theme.Season.Christmas, Text.Language.Spanish))];

  /// <summary>Every Spanish list, in the order of <see cref="ReactionWords.All"/>.</summary>
  public static IReadOnlyList<WordList> All => [.. ReactionWords.All.Select(Of)];

  private static readonly Dictionary<Suit, WordList> Voids = Enum.GetValues<Suit>()
    .ToDictionary(suit => suit, suit => new WordList(ReactionMood.Tease, [$"¡No tengo {CardText.Symbol(suit)}!"]));

  /// <summary>Having none of the suit led: "¡No tengo ♠!".</summary>
  public static WordList Void(Suit led) => Voids[led];

  private static readonly Dictionary<string, IReadOnlyDictionary<ReactionMood, WordList>> Voices = new(StringComparer.Ordinal)
  {
    ["Ada"] = Voice(
      cheer: ["Paso a paso.", "Bien, equipo.", "Tal como esperaba."],
      groan: ["La próxima, sí.", "Es justo.", "Seguimos."],
      tease: ["A ver eso.", "Adelante, pues."],
      wow: ["Vaya, vaya.", "Qué cosa."]),
    ["Bix"] = Voice(
      cheer: ["¡Yujuu!", "¡Me encanta!", Shout.Say("¡Sí, sí!", "🙌")],
      groan: ["¡Ay, caray!", "¡Plop!", "¡Uy, uy!"],
      tease: ["¡Uy, qué picante!", "¡Dale, a ver!"],
      wow: ["¡Epa, epa!", "¡No, qué bárbaro!"]),
    ["Cleo"] = Voice(
      cheer: ["Según el plan.", "Claro que sí.", "Lo sabía."],
      groan: ["Anotado.", "Mmm.", "No es lo ideal."],
      tease: ["Audaz.", "Qué curioso."],
      wow: ["Vaya. Mmm.", "No lo vi venir."]),
    ["Dot"] = Voice(
      cheer: ["¡Ay, qué lindo!", "¡Qué bien, equipo!", "¡Bravo, todos!"],
      groan: ["Ay, ay, ay.", "¡Arriba ese ánimo!", "No se puede todo."],
      tease: ["¡Ay, tú!", "¿Ah, sí?"],
      wow: ["¡Quién lo diría!", "¡Ay, mira nomás!"]),
  };

  private static Dictionary<ReactionMood, WordList> Voice(Shout[] cheer, Shout[] groan, Shout[] tease, Shout[] wow) => new()
  {
    [ReactionMood.Cheer] = new(ReactionMood.Cheer, cheer),
    [ReactionMood.Groan] = new(ReactionMood.Groan, groan),
    [ReactionMood.Tease] = new(ReactionMood.Tease, tease),
    [ReactionMood.Wow] = new(ReactionMood.Wow, wow),
  };

  /// <summary>A bot's Spanish lines by mood (its English ones for a name with no Spanish voice).</summary>
  public static IReadOnlyDictionary<ReactionMood, WordList> VoiceOf(string bot) =>
    Voices.TryGetValue(bot, out var lines) ? lines : BotVoices.All.First(v => v.Name == bot).Lines;

  /// <summary>The quick reactions' Spanish shouts, by id.</summary>
  public static IReadOnlyDictionary<string, Shout> Quick { get; } = new Dictionary<string, Shout>(StringComparer.Ordinal)
  {
    [QuickReactions.Nice] = "¡Bien!",
    [QuickReactions.SorryPartner] = "Perdón, pareja",
    [QuickReactions.WellPlayed] = "Bien jugado",
    [QuickReactions.Oops] = "Ups",
    [QuickReactions.Eyes] = Shout.Only("👀", "¡Te veo!"),
    [QuickReactions.Phew] = Shout.Only("😅", "¡Uf!"),
    [QuickReactions.Party] = Shout.Only("🎉", "¡Hurra!"),
    [QuickReactions.YourTurn] = "¡Te toca!",
  };
}
