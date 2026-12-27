using System.Globalization;
using System.Text;
using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// The bots play as they did when their games were recorded (<c>Recorded/*.txt</c>): the same seeded games, move for move.
/// A refactor of a bot changes nothing here. A change that is meant to make a bot play differently records the games again
/// in the same pull request (<c>Recorded/README.md</c>). It says that a bot plays the same, not that it plays well:
/// <see cref="BotStrengthShould"/> measures that, nightly.
/// </summary>
public class BotReplayShould
{
  private const int MoveLimit = 20_000;

  /// <summary><c>HOSS_RECORD_BOT_GAMES=1</c> writes today's games instead of comparing with them.</summary>
  private static bool Recording => Environment.GetEnvironmentVariable("HOSS_RECORD_BOT_GAMES") is "1";

  /// <summary>
  /// Who sits in seats 0 to 3 (0 and 2 are partners), and which games they play: a game's number seeds its deals, so each
  /// table has its own. Partners of different levels answer bids and requests that a like-minded partner never makes. A
  /// Hard game costs over a hundred times a Medium one, so those few were picked for rare moves (it drops what it knows of
  /// the hidden hands when no guess fits, or asks for a side suit), as Medium's game 163 was for its Double Hoss.
  /// </summary>
  public static TheoryData<BotLevel, BotLevel, BotLevel, BotLevel, int[]> Tables => new()
  {
    { BotLevel.Easy, BotLevel.Easy, BotLevel.Easy, BotLevel.Easy, [.. Enumerable.Range(1, 12)] },
    { BotLevel.Medium, BotLevel.Medium, BotLevel.Medium, BotLevel.Medium, [.. Enumerable.Range(1, 39), 163] },
    { BotLevel.Medium, BotLevel.Easy, BotLevel.Easy, BotLevel.Medium, [.. Enumerable.Range(41, 40)] },
    { BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, [4, 8, 30, 39, 53] },
    { BotLevel.Hard, BotLevel.Medium, BotLevel.Hard, BotLevel.Medium, [13, 29, 102, 157, 175] },
    { BotLevel.Hard, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard, [7, 9, 12, 21, 160] },
  };

  [Theory]
  [MemberData(nameof(Tables))]
  public void Play_the_recorded_games_move_for_move(BotLevel seat0, BotLevel seat1, BotLevel seat2, BotLevel seat3, int[] games)
  {
    var file = Path.Join(Folder, $"{seat0}-{seat1}-{seat2}-{seat3}.txt");
    var today = games.Select(number => Play(number, FourBots(seat0, seat1, seat2, seat3))).ToList();
    if (Recording)
    {
      File.WriteAllText(file, string.Concat(today.Select(game => game + "\n")));
      return;
    }

    var recorded = File.ReadAllText(file).ReplaceLineEndings("\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
    recorded.Should().HaveCount(games.Length, $"{file} holds one recording a game");
    var changed = recorded.Zip(today, FirstDifference).OfType<string>().ToList();

    changed.Should().BeEmpty($"the bots play the recorded games move for move ({changed.Count} of {games.Length} went another way). "
      + "If a bot is meant to play differently now, record the games again: tests/Hoss.Tests/Features/Bots/Recorded/README.md");
  }

  /// <summary>
  /// One whole game as text, a line per hand: "hand 2: 2 deals, 3 Pass, 0 Two, …" (the seat, then its move). Each move is
  /// decided as the server decides it (<see cref="BotTurnHandler"/>): from the seat's view, with the turn's own dice.
  /// </summary>
  private static string Play(int number, object[] table)
  {
    var game = Stored(null, [new V1.GameCreated(new GameId(number)), .. table.Skip(1)]);
    var shuffler = new Shuffler(new Random(number));
    var text = new StringBuilder($"game {number}\n");
    var hand = new List<string>();
    for (var moves = 0; moves < MoveLimit && BotTurn.Due(game) is { } turn; moves++)
    {
      var bot = game.Players.Single(p => p.Seat == turn.Seat);
      var move = BotBrain.Decide(BotView.For(game, turn.Seat)!, bot.Bot!.Value, turn.Dice());
      var events = BotMoves.Run(move, bot.Id, game, shuffler);
      events.OfType<IHossError>().Should().BeEmpty($"game {number}: {Words(move)} by seat {turn.Seat} is legal");

      hand.Add($"{turn.Seat} {Words(move)}");
      var played = game.HandNumber;
      game = Stored(game, events);
      if (events.OfType<V1.HandScored>().SingleOrDefault() is not { } scored)
        continue;
      text.Append(CultureInfo.InvariantCulture, $"hand {played}: {string.Join(", ", hand)}; {scored.Totals.NorthSouth} to {scored.Totals.EastWest}\n");
      hand.Clear();
    }

    game.Stage.Should().Be(GameStage.Finished, $"game {number} ends");
    return text.ToString();
  }

  /// <summary>Folded and stamped with the stream's version, as the store does: a turn's dice are seeded from it.</summary>
  private static HossGame Stored(HossGame? game, IReadOnlyList<object> events) =>
    HossGame.Fold(game, events) with { Version = (game?.Version ?? 0) + events.Count };

  private static string Words(BotMove move) => move switch
  {
    BotMove.Deal => "deals",
    BotMove.Bid bid => bid.Value.ToString(),
    BotMove.NameTrump named => $"names {named.Trump}",
    BotMove.AskPartner ask => string.Join(' ', new object?[] { "asks", ask.Request, ask.Suit, ask.Discard is null ? null : $"gives up {ask.Discard}" }.Where(word => word is not null)),
    BotMove.GiveCard give => $"gives {give.Card}",
    BotMove.Play play => play.Card.ToString(),
    _ => throw new ArgumentOutOfRangeException(nameof(move), move, "Unknown bot move."),
  };

  /// <summary>Where today's game leaves the recorded one ("game 3, hand 2, move 5: recorded '1 9C', today '1 KD'"), or null. What follows it differs because of it.</summary>
  private static string? FirstDifference(string recorded, string today)
  {
    var (before, now) = (recorded.TrimEnd().Split('\n'), today.TrimEnd().Split('\n'));
    for (var line = 0; line < Math.Max(before.Length, now.Length); line++)
    {
      var (was, does) = (MovesOf(before, line), MovesOf(now, line));
      for (var move = 0; move < Math.Max(was.Length, does.Length); move++)
        if (was.ElementAtOrDefault(move) != does.ElementAtOrDefault(move))
          return $"{before[0]}, hand {line}, move {move + 1}: recorded '{was.ElementAtOrDefault(move)}', today '{does.ElementAtOrDefault(move)}'";
    }
    return null;
  }

  private static string[] MovesOf(string[] lines, int line) =>
    line < lines.Length ? lines[line][(lines[line].IndexOf(": ", StringComparison.Ordinal) + 1)..].Trim().Split([", ", "; "], StringSplitOptions.None) : [];

  /// <summary>The recordings in the repository: the test reads the files that recording writes.</summary>
  private static string Folder { get; } = FindFolder();

  private static string FindFolder()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return Path.Join(dir.FullName, "tests", "Hoss.Tests", "Features", "Bots", "Recorded");
    throw new InvalidOperationException("No Hoss.sln above the test binaries: run the tests from the repository.");
  }
}
