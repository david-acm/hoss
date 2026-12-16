using System.Text.Json.Serialization;

namespace Hoss.Features.Usage;

/// <summary>
/// The fixed list of things the UI reports with <c>POST /api/usage</c> (<see cref="SendUsage"/>): what a player did on
/// the screen that never reaches the server otherwise. Nothing else can be reported; there is no free text. Append new
/// names at the end; the wire carries the name.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<UsageEvent>))]
public enum UsageEvent
{
  /// <summary>LEARN TO PLAY was tapped on the landing page (a lesson table is being opened).</summary>
  LearnStarted,

  /// <summary>SKIP on the coach: the lesson was left before its end.</summary>
  LearnSkipped,

  /// <summary>PLAY ON after the coach's last idea: the lesson was finished.</summary>
  LearnFinished,

  /// <summary>The coach's first idea (bidding) was shown.</summary>
  CoachBidding,

  /// <summary>The coach's idea about going Hoss was shown.</summary>
  CoachHoss,

  /// <summary>The coach's idea about naming trump was shown.</summary>
  CoachTrump,

  /// <summary>The coach's idea about the bars was shown (since 2026-12-16: the trump ladder's first part).</summary>
  CoachBars,

  /// <summary>The coach's idea about following suit was shown.</summary>
  CoachFollow,

  /// <summary>The coach's last idea (scoring) was shown.</summary>
  CoachScoring,

  /// <summary>This visit saw <see cref="SendUsage.Flag"/> switched on.</summary>
  FlagOn,

  /// <summary>This visit saw <see cref="SendUsage.Flag"/> switched off.</summary>
  FlagOff,

  /// <summary>The coach's seating intro (your partner, the other team) was shown.</summary>
  CoachSeats,

  /// <summary>The coach pointed the learner at DEAL.</summary>
  CoachDeal,

  /// <summary>The coach suggested the learner's bid.</summary>
  CoachYourBid,

  /// <summary>The trump ladder's second part (the other suits) was shown.</summary>
  CoachOtherSuits,

  /// <summary>The coach suggested the learner's lead.</summary>
  CoachLead,
}
