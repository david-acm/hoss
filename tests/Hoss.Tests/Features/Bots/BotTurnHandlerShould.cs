using Hoss.Domain;
using Hoss.Features.Bots;
using JasperFx.Events;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Hoss.Tests.Features.Bots;

/// <summary>
/// #402: the <see cref="BotTurn"/> chain's error rule for a lost race. A turn whose stream moved past its version is
/// dropped on whichever attempt meets it: on the first, and on a retry after a transient failure (chaos seed 90035).
/// </summary>
public class BotTurnHandlerShould
{
  private static readonly EventStreamUnexpectedMaxEventIdException LostRace = new("hoss-1", typeof(HossGame), 6, 7);

  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(6)]
  [InlineData(25)]
  public void Drop_a_turn_that_lost_its_race_on_any_attempt(int attempt)
  {
    var rule = LostRaceRule();

    rule.TryCreateContinuation(LostRace, new Envelope { Attempts = attempt }, out var next).Should().BeTrue();

    next.Should().BeOfType<DiscardEnvelope>($"attempt {attempt} lost the race: the stream moved past the turn");
  }

  [Fact]
  public void Say_why_it_drops_the_turn() =>
    LostRaceRule().ToString().Should().Contain("Discard the bot turn: the stream moved past it");

  private static FailureRule LostRaceRule()
  {
    var chain = new HandlerChain(typeof(BotTurn), new HandlerGraph());
    BotTurnHandler.Configure(chain);
    return chain.Failures.Single(r => r.Match.Matches(LostRace));
  }
}
