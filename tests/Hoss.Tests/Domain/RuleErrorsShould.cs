using Hoss.Domain;

namespace Hoss.Tests.Domain;

/// <summary>
/// Pins the complete list of rule errors (#174). A rule error is a game rule as the server enforces it: removing,
/// loosening or merging one needs the owner's yes first (docs/rules.md; CLAUDE.md, Autonomy boundaries), even when it
/// looks unreachable after another change. Adding one is a one-line update to the list below.
/// </summary>
public class RuleErrorsShould
{
  private static readonly string[] Pinned =
  [
    "BidTooLow",
    "BotsNeedAHuman",
    "CardNotInHand",
    "DealerMustBid",
    "DiscardRequired",
    "DoubleHossNotAllowed",
    "FeedbackMessageRequired",
    "FeedbackMessageTooLong",
    "GameNotInPlay",
    "InvalidPartnerRequest",
    "MustFollowSuit",
    "NoDiscardOnSkip",
    "NotAPerson",
    "NotDealer",
    "NotYourTurn",
    "PartnerCardAlreadyAsked",
    "PlayerAlreadyReady",
    "PlayerLeftTheGame",
    "PlayerNameNotAllowed",
    "PlayerNameRequired",
    "PlayerNameTaken",
    "PlayerNameTooLong",
    "PlayerNotInGame",
    "PlayerNotLeft",
    "SeatNotABot",
    "SeatNotLeft",
    "TeamFull",
    "UnknownBid",
    "UnknownBotLevel",
    "UnknownSuit",
    "WrongStage",
  ];

  [Fact]
  public void Be_exactly_the_pinned_list_until_the_owner_approves_a_change()
  {
    var found = new[] { typeof(IHossError).Assembly, typeof(HossGame).Assembly }
      .Distinct()
      .SelectMany(assembly => assembly.GetTypes())
      .Where(type => typeof(IHossError).IsAssignableFrom(type) && type is { IsInterface: false, IsAbstract: false })
      .Select(type => type.Name)
      .Order(StringComparer.Ordinal)
      .ToArray();

    var removed = Pinned.Except(found).ToArray();
    var added = found.Except(Pinned).ToArray();

    (removed.Length + added.Length).Should().Be(0,
      "the rule errors (IHossError) changed{0}{1}. Removing, loosening or merging a game rule or one of its rule errors " +
      "needs the owner's approval first (docs/rules.md; CLAUDE.md, Autonomy boundaries). With that approval, update " +
      "RuleErrorsShould.Pinned in the same PR",
      removed.Length > 0 ? $"; removed: {string.Join(", ", removed)}" : "",
      added.Length > 0 ? $"; added: {string.Join(", ", added)}" : "");
  }

  [Fact]
  public void Keep_the_pinned_list_sorted_and_without_repeats() =>
    Pinned.Should().BeInAscendingOrder(StringComparer.Ordinal).And.OnlyHaveUniqueItems();
}
