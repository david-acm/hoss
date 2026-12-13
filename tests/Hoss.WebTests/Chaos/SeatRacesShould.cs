using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Linq;
using Wolverine;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;
using static Hoss.WebTests.Harness.Chaos.ChaosTable;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Bot and human moves racing seat changes and the early end of a hand (#93). Each experiment arranges the game at the
/// exact moment (<see cref="ChaosTable"/>), then holds one side of the race (a bot's turn at its gate or at its commit, a
/// person's command at its commit) while the other lands, in both orders. Every command is judged by its decider against
/// the stream it loaded and committed with Polecat's optimistic-concurrency check, so the loser either finds the state
/// moved (a 400, or a bot turn dropped by version) or loses the commit (a 409 the page retries, a bot turn discarded).
/// Each ends with the steady state: exactly-once ledger, fold equals snapshot, no stuck table.
/// </summary>
[Trait("Category", "Chaos")]
public class SeatRacesShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  private const int GameId = Code;

  // --- 1. A stand-in bot's card vs its seat's owner coming back ---

  [Fact]
  public async Task Keep_the_stand_in_from_playing_once_the_player_is_back_when_the_return_commits_first()
  {
    await StageAsync(Store, [Cid, Dee], [.. CidPlaysSpades, Left(Bob), StandIn(Bob, by: Ann), .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    using (await BotWaitsAtCommitAsync())   // the stand-in chose Bob's card; its commit waits
    {
      (await bob.ReturnAsync()).Should().BeTrue();
    }

    await BotTurnLostTheRaceAsync();
    await AssertSteadyStateAsync(GameId, [ann, bob]);
    var ledger = await LedgerAsync(GameId);
    ledger.Data[^1].Should().BeOfType<V1.PlayerReturned>("the stand-in's card was never stored, and Bob is to play");
    ledger.Data.OfType<V1.CardPlayed>().Should().NotContain(c => c.PlayerId == Bob);
    bob.HasLegalMove.Should().BeTrue("Bob is back on his own turn");
  }

  [Fact]
  public async Task Let_the_player_back_after_the_stand_in_s_card_when_the_card_commits_first()
  {
    await StageAsync(Store, [Cid, Dee], [.. CidPlaysSpades, Left(Bob), StandIn(Bob, by: Ann), .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    bool returned;
    using (var gate = await BotAtGateAsync())
    {
      var (returning, commit) = await AtCommitAsync(() => bob.ReturnAsync());
      using (commit)
      {
        await ReleaseAndWaitForTheBotAsync(gate, ann, bob);
      }

      returned = await returning;
    }

    returned.Should().BeTrue("Bob's return lost the commit (409), was read again and sent again");
    await AssertSteadyStateAsync(GameId, [ann, bob]);
    var ledger = await LedgerAsync(GameId);
    ledger.Data.OfType<V1.CardPlayed>().Count(c => c.PlayerId == Bob).Should().Be(1, "the stand-in played Bob's card once, before he was back");
    ledger.Count<V1.PlayerReturned>().Should().Be(1);
    StandInsPlayOnlyWhileSeated(ledger, Bob);
  }

  // --- 2. A bot's move vs ReplaceWithBot on another seat that waits ---

  [Fact]
  public async Task Give_a_waiting_seat_to_a_bot_while_another_bot_s_lead_waits_at_its_commit()
  {
    await StageAsync(Store, [Bob, Cid], [.. CidPlaysSpades, Left(Dee)]);
    var ann = await SeatAsync("Ann", Ann);

    using (await BotWaitsAtCommitAsync())   // Cid's lead
    {
      (await ann.ReplaceWithBotAsync(3, BotLevel.Easy)).Should().BeTrue();
    }

    await BotTurnLostTheRaceAsync();
    await AssertSteadyStateAsync(GameId, [ann]);
    var ledger = await LedgerAsync(GameId);
    ledger.Count<V1.BotTookSeat>().Should().Be(1);
    ledger.Data.OfType<V1.CardPlayed>().Select(c => c.PlayerId).Should().Equal([Cid, Dee], "Cid led again after the seat change, then Dee's stand-in played");
    ann.HasLegalMove.Should().BeTrue();
  }

  [Fact]
  public async Task Give_a_waiting_seat_to_a_bot_after_another_bot_s_lead_commits_first()
  {
    await StageAsync(Store, [Bob, Cid], [.. CidPlaysSpades, Left(Dee)]);
    var ann = await SeatAsync("Ann", Ann);

    bool replaced;
    using (var gate = await BotAtGateAsync())
    {
      var (replacing, commit) = await AtCommitAsync(() => ann.ReplaceWithBotAsync(3, BotLevel.Easy));
      using (commit)
      {
        await ReleaseAndWaitForTheBotAsync(gate, ann);
      }

      replaced = await replacing;
    }

    replaced.Should().BeTrue("the replace lost the commit (409) and was sent again");
    await AssertSteadyStateAsync(GameId, [ann]);
    var ledger = await LedgerAsync(GameId);
    ledger.Count<V1.BotTookSeat>().Should().Be(1);
    ledger.Data.OfType<V1.CardPlayed>().Select(c => c.PlayerId).Should().Equal([Cid, Dee]);
    ann.HasLegalMove.Should().BeTrue();
  }

  // --- 3. A person leaves while the next seat's bot move is in flight ---

  [Fact]
  public async Task Leave_while_the_next_bot_s_card_waits_at_its_commit()
  {
    await StageAsync(Store, [Bob, Cid, Dee], [.. CidPlaysSpades, .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);

    using (await BotWaitsAtCommitAsync())   // Bob's card
    {
      (await ann.LeaveAsync()).Should().BeTrue();
    }

    await BotTurnLostTheRaceAsync();
    await BotsPlayOnToAnnsWaitingSeatAsync(ann);
    (await ann.ReturnAsync()).Should().BeTrue();
    await AssertSteadyStateAsync(GameId, [ann]);
    var ledger = await LedgerAsync(GameId);
    ledger.Count<V1.PlayerLeft>().Should().Be(1);
    ledger.Data.OfType<V1.CardPlayed>().Count(c => c.PlayerId == Bob).Should().Be(1, "the lost card was played again, once");
  }

  [Fact]
  public async Task Leave_after_the_next_bot_s_card_commits_first()
  {
    await StageAsync(Store, [Bob, Cid, Dee], [.. CidPlaysSpades, .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);

    bool left;
    using (var gate = await BotAtGateAsync())
    {
      var (leaving, commit) = await AtCommitAsync(() => ann.LeaveAsync());
      using (commit)
      {
        await ReleaseAndWaitForTheBotAsync(gate, ann);
      }

      left = await leaving;
    }

    left.Should().BeTrue("the leave lost the commit (409) and was sent again");
    await BotsPlayOnToAnnsWaitingSeatAsync(ann);
    (await ann.ReturnAsync()).Should().BeTrue();
    await AssertSteadyStateAsync(GameId, [ann]);
    var ledger = await LedgerAsync(GameId);
    ledger.Count<V1.PlayerLeft>().Should().Be(1);
    ledger.Data.OfType<V1.CardPlayed>().Count(c => c.PlayerId == Bob).Should().Be(1);
  }

  // --- 4. Two people give the same waiting seat to a bot at once ---

  [Fact]
  public async Task Seat_one_stand_in_when_two_people_replace_the_same_seat_at_once()
  {
    await StageAsync(Store, [Cid], [.. CidPlaysSpades, Left(Dee), Played(Cid, "JS")]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    var results = await Task.WhenAll(ann.ReplaceWithBotAsync(3, BotLevel.Easy), bob.ReplaceWithBotAsync(3, BotLevel.Medium));

    output.WriteLine($"Two replaces at once: Ann {results[0]} \"{ann.Session.Error}\", Bob {results[1]} \"{bob.Session.Error}\"");
    results.Count(r => r).Should().Be(1, "the first tap wins; the other finds the seat taken");
    await AssertSteadyStateAsync(GameId, [ann, bob]);
    (await LedgerAsync(GameId)).Count<V1.BotTookSeat>().Should().Be(1);
  }

  [Fact]
  public async Task Refuse_the_second_replace_of_a_seat_whose_first_replace_committed_while_it_waited()
  {
    await StageAsync(Store, [Cid], [.. CidPlaysSpades, Left(Dee), Played(Cid, "JS")]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    bool annReplaced;
    var (replacing, commit) = await AtCommitAsync(() => ann.ReplaceWithBotAsync(3, BotLevel.Easy));
    using (commit)
    {
      (await bob.ReplaceWithBotAsync(3, BotLevel.Medium)).Should().BeTrue();
    }

    annReplaced = await replacing;

    output.WriteLine($"Ann's replace after Bob's: \"{ann.Session.Error}\"");
    annReplaced.Should().BeFalse("the seat is no longer waiting when Ann's replace is judged again");
    await AssertSteadyStateAsync(GameId, [ann, bob]);
    var ledger = await LedgerAsync(GameId);
    ledger.Data.OfType<V1.BotTookSeat>().Should().ContainSingle().Which.Should().Match<V1.BotTookSeat>(b => b.By == Bob && b.Level == BotLevel.Medium);
  }

  // --- 5. Two returns at once; leave-return-leave flaps ---

  [Fact]
  public async Task Return_a_player_once_when_two_of_their_tabs_return_at_once()
  {
    await StageAsync(Store, [Cid, Dee], [.. CidPlaysSpades, Left(Bob), .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);
    var bobAgain = Player("Bob, another tab", bob.Browser);
    await bobAgain.OpenAsync(GameId, Bob.Value);

    var results = await Task.WhenAll(bob.ReturnAsync(), bobAgain.ReturnAsync());

    output.WriteLine($"Two returns at once: {results[0]} \"{bob.Session.Error}\", {results[1]} \"{bobAgain.Session.Error}\"");
    results.Count(r => r).Should().Be(1);
    await AssertSteadyStateAsync(GameId, [ann, bob]);
    (await LedgerAsync(GameId)).Count<V1.PlayerReturned>().Should().Be(1);
    bob.HasLegalMove.Should().BeTrue();
  }

  [Fact]
  public async Task Never_let_a_stand_in_play_for_a_player_who_is_back_through_leave_return_flaps()
  {
    await StageAsync(Store, [Cid, Dee], [.. CidPlaysSpades, Left(Bob), .. SpadesTricks(0, plays: 3)]);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);
    var bobAgain = Player("Bob, another tab", bob.Browser);
    await bobAgain.OpenAsync(GameId, Bob.Value);
    var before = await LedgerAsync(GameId);

    // Bob's two tabs flap on his own turn while Ann gives his seat to a bot: waves of two opposite commands at once, so
    // each wave is judged against what the one before left (a wave sent all at once is judged against one state).
    var (returns, leaves, replaces) = (0, 0, 0);
    var log = new List<string>();
    foreach (var wave in new (string Kind, ChaosPlayer By)[][]
    {
      [("return", bob), ("replace", ann)],
      [("leave", bob), ("return", bobAgain)],
      [("replace", ann), ("return", bobAgain)],
      [("leave", bobAgain), ("replace", ann)],
      [("replace", ann), ("replace", ann)],   // if the seat still waits: its stand-in plays Bob's card at once
      [("return", bob), ("leave", bobAgain)],
      [("return", bobAgain), ("return", bob)],
    })
    {
      var answers = await Task.WhenAll(wave.Select(m => m.Kind switch
      {
        "return" => m.By.ReturnAsync(),
        "leave" => m.By.LeaveAsync(),
        _ => m.By.ReplaceWithBotAsync(1, BotLevel.Easy),
      }));
      log.Add(string.Join(" | ", wave.Select((m, i) => $"{m.Kind} {answers[i]}")));
      returns += wave.Where((m, i) => m.Kind == "return" && answers[i]).Count();
      leaves += wave.Where((m, i) => m.Kind == "leave" && answers[i]).Count();
      replaces += wave.Where((m, i) => m.Kind == "replace" && answers[i]).Count();
    }

    await SteadyState.SettleAsync(() => ReadServerAsync(GameId), Pushes, [ann, bob]);
    var ledger = await LedgerAsync(GameId);
    var added = ledger.Data.Skip(before.Events.Count).ToList();
    output.WriteLine($"Flaps [{string.Join("; ", log)}]: {string.Join(", ", added.Select(e => e.GetType().Name))}");
    added.OfType<V1.PlayerReturned>().Count().Should().Be(returns, "each return that answered OK appended once");
    added.OfType<V1.PlayerLeft>().Count().Should().Be(leaves, "each leave that answered OK appended once");
    added.OfType<V1.BotTookSeat>().Count().Should().Be(replaces, "each replace that answered OK appended once");
    returns.Should().BeGreaterThan(1, "the waves did flap Bob in and out");
    StandInsPlayOnlyWhileSeated(ledger, Bob);

    if ((await ReadServerAsync(GameId)).Players.Single(p => p.PlayerId == Bob.Value).Left)
      (await bob.ReturnAsync()).Should().BeTrue();
    await AssertSteadyStateAsync(GameId, [ann, bob]);
  }

  // --- 6. A trick's last card vs the bot's card on it; the sixth trick's last card vs the end of the game ---

  [Fact]
  public async Task Refuse_a_last_card_sent_while_the_bot_s_card_before_it_waits_at_its_commit()
  {
    await StageAsync(Store, [Ann, Cid, Dee], [.. CidPlaysSpades, .. SpadesTricks(0, plays: 2)]);
    var bob = await SeatAsync("Bob", Bob);
    var before = await LedgerAsync(GameId);

    using (await BotWaitsAtCommitAsync())   // Ann's bot plays the third card
    {
      (await bob.PlayAsync(Card.Parse("10S"))).Should().BeFalse("it is not Bob's turn until the third card is down");
      SteadyState.NothingAppended(before, await LedgerAsync(GameId));
    }

    await SteadyState.BotMovesAsync(() => ReadServerAsync(GameId), Pushes, [bob], before.Version);
    await ConvergeAsync(GameId, bob);
    (await bob.MoveAsync()).Should().StartWith("play");
    await AssertSteadyStateAsync(GameId, [bob]);
    var ledger = await LedgerAsync(GameId);
    FirstTrickPlayedOnce(ledger);
  }

  [Fact]
  public async Task Close_a_trick_once_when_the_last_card_races_a_stale_bot_turn_on_it()
  {
    await StageAsync(Store, [Ann, Cid, Dee], [.. CidPlaysSpades, .. SpadesTricks(0, plays: 2)]);
    var bob = await SeatAsync("Bob", Bob);
    var botsCard = (await LedgerAsync(GameId)).Version;
    await KickAsync(Host, GameId);   // Ann's bot plays the third card
    await SteadyState.BotMovesAsync(() => ReadServerAsync(GameId), Pushes, [bob], botsCard);
    await ConvergeAsync(GameId, bob);

    using (var gate = Bots.Hold(GameId))   // Cid's lead of the next trick, once Bob's card is in
    {
      var (playing, commit) = await AtCommitAsync(() => bob.PlayAsync(Card.Parse("10S")));
      using (commit)
      {
        await PublishAsync(new BotTurn(GameId, new Seat(0), botsCard));   // the third card's turn, delivered again
        await PublishAsync(new BotTurn(GameId, new Seat(0), botsCard + 1));
      }

      (await playing).Should().BeTrue();
      await gate.Reached;
    }

    await AssertSteadyStateAsync(GameId, [bob]);
    var ledger = await LedgerAsync(GameId);
    FirstTrickPlayedOnce(ledger);   // a repeated turn is dropped by its version
  }

  [Fact]
  public async Task Win_the_game_once_when_the_last_card_is_tapped_twice_and_a_stale_bot_turn_arrives()
  {
    await StageAsync(Store, [Bob, Cid, Dee], [.. SecondHandToGame, .. SpadesTricks(5, plays: 2)]);
    var ann = await SeatAsync("Ann", Ann);
    var deeDue = (await LedgerAsync(GameId)).Version;
    await KickAsync(Host, GameId);   // Dee plays the third card of the sixth trick
    await SteadyState.BotMovesAsync(() => ReadServerAsync(GameId), Pushes, [ann], deeDue);
    await ConvergeAsync(GameId, ann);

    bool[] taps;
    var (first, commit) = await AtCommitAsync(() => ann.PlayAsync(Card.Parse("9D")));
    using (commit)
    {
      var second = ann.PlayAsync(Card.Parse("9D"));   // the double tap: commits while the first waits
      await PublishAsync(new BotTurn(GameId, new Seat(3), deeDue));
      taps = [await second];
    }

    taps = [.. taps, await first];
    output.WriteLine($"Last card tapped twice: [{string.Join(", ", taps)}], \"{ann.Session.Error}\"");
    taps.Count(t => t).Should().Be(1);
    await AssertSteadyStateAsync(GameId, [ann]);
    var ledger = await LedgerAsync(GameId);
    ledger.Data[^1].Should().BeOfType<V1.GameWon>("nothing is appended after the game is won");
    ledger.Count<V1.HandScored>().Should().Be(2);
    ledger.Count<V1.GameWon>().Should().Be(1);
    ledger.Data.OfType<V1.CardPlayed>().Count(c => c.PlayerId == Dee).Should().Be(12, "Dee's sixth-trick card once, in each hand");
  }

  // --- 7. A lone hand: the trick that sets it vs the next player's card ---

  [Fact]
  public async Task Refuse_the_next_card_sent_while_the_card_that_sets_a_lone_hand_waits_at_its_commit()
  {
    await StageAsync(Store, [Cid], [.. AnnAloneInSpades, Played(Ann, "9D"), Played(Bob, "AD")]);
    var (ann, bob, dee) = (await SeatAsync("Ann", Ann), await SeatAsync("Bob", Bob), await SeatAsync("Dee", Dee));

    bool deePlayed;
    var (setting, commit) = await AtCommitAsync(() => dee.PlayAsync(Card.Parse("QD")));
    using (commit)
    {
      (await bob.PlayAsync(Card.Parse("QC"))).Should().BeFalse("Bob wins the trick only once Dee's card is in");
    }

    deePlayed = await setting;
    deePlayed.Should().BeTrue();
    await AssertSteadyStateAsync(GameId, [ann, bob, dee]);
    LoneHandEndsAtItsFirstLostTrick(await LedgerAsync(GameId));
  }

  [Fact]
  public async Task Refuse_the_next_card_sent_after_the_card_that_sets_a_lone_hand_while_the_bot_dealer_waits()
  {
    await StageAsync(Store, [Cid], [.. AnnAloneInSpades, Played(Ann, "9D"), Played(Bob, "AD")]);
    var (ann, bob, dee) = (await SeatAsync("Ann", Ann), await SeatAsync("Bob", Bob), await SeatAsync("Dee", Dee));

    using (var dealer = Bots.Hold(GameId))   // Cid deals the next hand
    {
      (await dee.PlayAsync(Card.Parse("QD"))).Should().BeTrue();
      await dealer.Reached;
      var scored = await LedgerAsync(GameId);
      (await bob.PlayAsync(Card.Parse("QC"))).Should().BeFalse("the hand is over: Bob's lead would be a second trick");
      SteadyState.NothingAppended(scored, await LedgerAsync(GameId));
    }

    await AssertSteadyStateAsync(GameId, [ann, bob, dee]);
    LoneHandEndsAtItsFirstLostTrick(await LedgerAsync(GameId));
  }

  // --- 8. Two rematch presses at once; a bot table's rematch ---

  [Fact]
  public async Task Start_one_rematch_when_two_players_press_at_once_and_open_it_with_their_old_tokens()
  {
    await StageAsync(Store, [Cid, Dee], Won);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    var codes = await Task.WhenAll(ann.RematchAsync(), bob.RematchAsync());

    output.WriteLine($"Two rematch presses at once: [{string.Join(", ", codes)}]");
    await OneRematchAsync(codes);
    await PlayersFollowTheRematchAsync(codes[0]!.Value, ann, bob);
  }

  [Fact]
  public async Task Send_the_slower_rematch_press_to_the_game_the_faster_one_started()
  {
    await StageAsync(Store, [Cid, Dee], Won);
    var ann = await SeatAsync("Ann", Ann);
    var bob = await SeatAsync("Bob", Bob);

    int? bobs;
    var (annPressing, commit) = await AtCommitAsync(() => ann.RematchAsync());
    using (commit)
    {
      bobs = await bob.RematchAsync();
    }

    var codes = new[] { await annPressing, bobs };
    output.WriteLine($"Ann's press held at its commit, Bob's first: [{string.Join(", ", codes)}]");
    await OneRematchAsync(codes);
    await PlayersFollowTheRematchAsync(codes[0]!.Value, ann, bob);
  }

  [Fact]
  public async Task Start_one_rematch_of_a_bot_table_tapped_from_two_tabs()
  {
    await StageAsync(Store, [Bob, Cid, Dee], Won);
    var ann = await SeatAsync("Ann", Ann);
    var annAgain = Player("Ann, another tab", ann.Browser);
    await annAgain.OpenAsync(GameId, Ann.Value);

    var codes = await Task.WhenAll(ann.RematchAsync(), ann.RematchAsync(), annAgain.RematchAsync());

    output.WriteLine($"A bot table's rematch tapped three times: [{string.Join(", ", codes)}]");
    await OneRematchAsync(codes);
    await PlayersFollowTheRematchAsync(codes[0]!.Value, ann);
    (await LedgerAsync(codes[0]!.Value)).Count<V1.HandDealt>().Should().Be(1, "the bot on seat 1 deals the new game's first hand");
  }

  // --- 9. The last free seat ---

  [Fact]
  public async Task Seat_one_of_two_people_joining_the_last_free_seat_at_once()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var cid = Player("Cid");
    await cid.OpenAsync(gameId);
    await cid.SitDownAsync(Team.NorthSouth);
    var (dee, eve) = (Player("Dee"), Player("Eve"));
    await dee.OpenAsync(gameId);
    await eve.OpenAsync(gameId);

    var seats = await Task.WhenAll(JoinAsync(dee, Team.EastWest), JoinAsync(eve, Team.EastWest));

    output.WriteLine($"Two joins for the last seat: Dee {seats[0]} \"{dee.Session.Error}\", Eve {seats[1]} \"{eve.Session.Error}\"");
    seats.Count(s => s is not null).Should().Be(1);
    await AssertSteadyStateAsync(gameId, [ann, bob, cid, dee, eve]);
    (await LedgerAsync(gameId)).Count<V2.PlayerJoinedV2>().Should().Be(4);
  }

  [Fact]
  public async Task Seat_the_person_when_their_join_commits_before_a_bot_added_for_the_last_seat()
  {
    var (gameId, ann, bob, cid, dee) = await LastSeatLobbyAsync();

    var (adding, commit) = await AtCommitAsync(() => ann.AddBotAsync(Team.EastWest, BotLevel.Easy), gameId);
    int? seat;
    using (commit)
    {
      seat = await JoinAsync(dee, Team.EastWest);
    }

    (await adding).Should().BeFalse("the team is full when the bot's seat is judged again");
    seat.Should().NotBeNull();
    await AssertSteadyStateAsync(gameId, [ann, bob, cid, dee]);
    (await LedgerAsync(gameId)).Count<V1.BotSeated>().Should().Be(0);
  }

  [Fact]
  public async Task Seat_the_bot_when_it_commits_before_a_person_s_join_for_the_last_seat()
  {
    var (gameId, ann, bob, cid, dee) = await LastSeatLobbyAsync();

    var (joining, commit) = await AtCommitAsync(() => JoinAsync(dee, Team.EastWest), gameId);
    using (commit)
    {
      (await ann.AddBotAsync(Team.EastWest, BotLevel.Easy)).Should().BeTrue();
    }

    (await joining).Should().BeNull("the team is full when Dee's join is judged again");
    output.WriteLine($"Dee after the bot took the last seat: \"{dee.Session.Error}\"");
    await AssertSteadyStateAsync(gameId, [ann, bob, cid, dee]);
    (await LedgerAsync(gameId)).Count<V1.BotSeated>().Should().Be(1);
  }

  [Fact]
  public async Task Keep_the_last_seat_for_a_person_when_two_bots_are_added_at_once_to_a_table_of_bots()
  {
    var gameId = await Host.CreateGameAsync();
    await Host.AddBotAsync(gameId, Team.NorthSouth, BotLevel.Easy);
    await Host.AddBotAsync(gameId, Team.EastWest, BotLevel.Easy);
    var (eve, fay) = (Player("Eve"), Player("Fay"));
    await eve.OpenAsync(gameId);
    await fay.OpenAsync(gameId);

    var (adding, commit) = await AtCommitAsync(() => eve.AddBotAsync(Team.NorthSouth, BotLevel.Easy), gameId);
    using (commit)
    {
      (await fay.AddBotAsync(Team.EastWest, BotLevel.Easy)).Should().BeTrue();
    }

    (await adding).Should().BeFalse("with three bots seated, the last seat is a person's (BotsNeedAHuman)");
    output.WriteLine($"Eve's bot after Fay's: \"{eve.Session.Error}\"");
    (await LedgerAsync(gameId)).Count<V1.BotSeated>().Should().Be(3);
    (await JoinAsync(eve, Team.NorthSouth)).Should().NotBeNull("the last seat is still free for a person");
    await AssertSteadyStateAsync(gameId, [eve, fay]);
  }

  // --- Holds ---

  /// <summary>Wakes the bot driver; the due bot's turn waits at its gate, before it reads the game.</summary>
  private async Task<ChaosHold> BotAtGateAsync()
  {
    var gate = Bots.Hold(GameId);
    await KickAsync(Host, GameId);
    await gate.Reached;
    return gate;
  }

  /// <summary>Wakes the bot driver; the due bot reads the game, chooses its move, and waits at its commit.</summary>
  private async Task<ChaosHold> BotWaitsAtCommitAsync()
  {
    using var gate = await BotAtGateAsync();
    var commit = Commits.Hold(GameId);
    gate.Release();
    await commit.Reached;
    return commit;
  }

  /// <summary>Starts <paramref name="command"/>; returns once it has read the game, decided and waits at its commit.</summary>
  private async Task<(Task<T> Command, ChaosHold Commit)> AtCommitAsync<T>(Func<Task<T>> command, int gameId = GameId)
  {
    var commit = Commits.Hold(gameId);
    var running = command();
    await commit.Reached;
    return (running, commit);
  }

  /// <summary>Lets the bot's turn go from its gate and waits until its move is stored.</summary>
  private async Task ReleaseAndWaitForTheBotAsync(ChaosHold gate, params ChaosPlayer[] players)
  {
    var version = (await LedgerAsync(GameId)).Version;
    gate.Release();
    await SteadyState.BotMovesAsync(() => ReadServerAsync(GameId), Pushes, players, version);
  }

  /// <summary>The bot turn that waited at its commit lost the optimistic-concurrency check and was discarded (a Warning).</summary>
  private Task BotTurnLostTheRaceAsync() =>
    Fixture.Logs.WaitForAsync(e => e.Category == typeof(BotTurn).FullName && e.Level == LogLevel.Warning, ChaosHold.Patience);

  private Task PublishAsync(BotTurn turn) => Host.MessageBus().PublishAsync(turn).AsTask();

  // --- Tables ---

  private async Task<ChaosPlayer> SeatAsync(string name, PlayerId player)
  {
    var page = Player(name);
    await page.TakeSeatAsync(GameId, player.Value, Staged.TokenFor(player));
    return page;
  }

  private ChaosTable Staged { get; set; } = null!;

  private async Task StageAsync(IDocumentStore store, PlayerId[] bots, object[] play) =>
    Staged = await ChaosTable.StageAsync(store, bots, play);

  /// <summary>Ann (NS) and Bob (EW) through <see cref="ChaosExperiment.LobbyAsync"/>, Cid (NS) sat down too; Dee's page is open on the lobby.</summary>
  private async Task<(int GameId, ChaosPlayer Ann, ChaosPlayer Bob, ChaosPlayer Cid, ChaosPlayer Dee)> LastSeatLobbyAsync()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var cid = Player("Cid");
    await cid.OpenAsync(gameId);
    await cid.SitDownAsync(Team.NorthSouth);
    var dee = Player("Dee");
    await dee.OpenAsync(gameId);
    return (gameId, ann, bob, cid, dee);
  }

  /// <summary>The lobby's join as the page sends it, without the page's follow-up (so a refused join is a null, not a throw).</summary>
  private static Task<int?> JoinAsync(ChaosPlayer player, Team team) => player.OnCircuit(() => player.Session.JoinAsync(team));

  /// <summary>
  /// After the bots have played on from a seat Ann left: the table waits at Ann's seat (her stand-in-less seat makes no move).
  /// </summary>
  private async Task BotsPlayOnToAnnsWaitingSeatAsync(ChaosPlayer ann)
  {
    await SteadyState.SettleAsync(() => ReadServerAsync(GameId), Pushes, [ann]);
    var server = await ReadServerAsync(GameId);
    server.CurrentSeat.Should().Be(0, "the bots played on until Ann's seat, which waits for her");
    server.Players.Single(p => p.Seat == 0).Left.Should().BeTrue();
  }

  /// <summary>Both presses got the same new game, the old one recorded one rematch, and only one new stream was started.</summary>
  private async Task OneRematchAsync(IReadOnlyCollection<int?> codes)
  {
    codes.Should().OnlyContain(c => c != null).And.OnlyContain(c => c == codes.First(), "every press lands in the same new game");
    (await LedgerAsync(GameId)).Count<V1.RematchStarted>().Should().Be(1);
    await using var session = Store.QuerySession();
    var created = await session.Events.QueryRawEventDataOnly<V1.GameCreated>().ToListAsync();
    created.Select(c => c.GameId.Value).Should().BeEquivalentTo([GameId, codes.First()!.Value], "the losing press's new stream was rolled back with it");
  }

  /// <summary>Each person opens the new lobby with the token of their old seat (ADR 0005) and readies up.</summary>
  private async Task PlayersFollowTheRematchAsync(int rematch, params ChaosPlayer[] players)
  {
    foreach (var player in players)
    {
      await player.TakeSeatAsync(rematch, player.PlayerId!.Value, player.Session.Token);
      player.Session.Game!.Stage.Should().Be(GameStage.Lobby);
      await player.ReadyAsync();
      player.Session.Error.Should().BeNull($"{player.Name}'s old seat token opens the new seat");
    }

    await AssertSteadyStateAsync(rematch, players);
    (await LedgerAsync(rematch)).Count<V1.PlayerReady>().Should().Be(players.Length);
  }

  // --- Ledger checks ---

  /// <summary>
  /// Walks <paramref name="player"/>'s seat through the ledger: a card under their id is played only while a stand-in bot
  /// holds the seat (their own pages never play in these experiments), never once they are back or while the seat waits.
  /// </summary>
  private static void StandInsPlayOnlyWhileSeated(Ledger ledger, PlayerId player)
  {
    var standIn = false;
    foreach (var e in ledger.Events)
    {
      switch (e.Data)
      {
        case V1.BotTookSeat took when took.Seat.Number == player.Value - 1:
          standIn = true;
          break;
        case V1.PlayerReturned back when back.PlayerId == player:
        case V1.PlayerLeft left when left.PlayerId == player:
          standIn = false;
          break;
        case V1.CardPlayed played when played.PlayerId == player:
          standIn.Should().BeTrue($"v{e.Version}: a card for {player} is played only by a stand-in seated at that moment ({ledger})");
          break;
      }
    }
  }

  /// <summary>The first trick is Cid, Dee, Ann's bot and Bob, once each, and Cid's right bar takes it: no card played twice.</summary>
  private static void FirstTrickPlayedOnce(Ledger ledger)
  {
    var trick = ledger.Data.SkipWhile(e => e is not V1.CardPlayed).Take(5).ToList();
    trick.Take(4).Cast<V1.CardPlayed>().Select(c => c.PlayerId).Should().Equal([Cid, Dee, Ann, Bob], ledger.ToString());
    trick[4].Should().Be(new V1.TrickWon(new Seat(2)), "Cid's right bar takes the first trick");
  }

  /// <summary>
  /// Ann's Hoss ends at the first trick she loses: three cards, Bob's ace takes it, the hand is scored −12 and the next
  /// one dealt, with nothing in between.
  /// </summary>
  private static void LoneHandEndsAtItsFirstLostTrick(Ledger ledger)
  {
    var data = ledger.Data;
    var scored = data.ToList().FindIndex(e => e is V1.HandScored);
    scored.Should().BePositive();
    data[scored].Should().Be(new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0)));
    data[scored - 1].Should().Be(new V1.TrickWon(new Seat(1)));
    data.OfType<V1.HandScored>().Should().ContainSingle();
    data[scored + 1].Should().BeOfType<V1.HandDealt>("nothing is appended for a hand after it is scored");
    data.OfType<V1.CardPlayed>().Select(c => c.Card.ToString()).Should().Equal(["9D", "AD", "QD"]);
  }
}
