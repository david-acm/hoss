namespace Hoss.Ui.Pages.Legal;

/// <summary>
/// Every fact on the privacy policy and support pages that only the owner can give, in one place. A <c>null</c>
/// shows as a highlighted "to be provided by the owner" placeholder (<see cref="OwnerValue"/>), and while any is
/// missing the privacy policy says it is a draft and lists them. Fill these in to finish the pages; nothing else
/// needs to change. None of this is legal advice: have the finished text reviewed.
/// </summary>
public static class OwnerDetails
{
  /// <summary>The person or legal entity that runs Hoss and is responsible for the data.</summary>
  public static readonly string? OperatorName = "David Chaparro";

  /// <summary>The address players write to for support and privacy requests.</summary>
  public static readonly string? ContactEmail = "thehossgame@gmail.com";

  /// <summary>The country (and state, where it matters) whose law governs the policy.</summary>
  public static readonly string? Jurisdiction = "United States, Pennsylvania";

  /// <summary>The Azure region the app, its database and its telemetry run in (production runs in Central US).</summary>
  public static readonly string? HostingRegion = "United States (Microsoft Azure, Central US)";

  /// <summary>
  /// How long games, player names and feedback are kept: until someone asks (owner decision; nothing deletes them on a
  /// schedule). Removal on request: docs/data-requests.md.
  /// </summary>
  public static readonly string? GameDataRetention = "kept until you ask us to remove them";

  /// <summary>
  /// How long diagnostics and server logs are kept: the Log Analytics workspace is set to 30 days, and its AppEvents table
  /// (the game and usage events) to 90, for the launch scorecard (issue 310, docs/telemetry.md, Launch scorecard).
  /// </summary>
  public static readonly string? TelemetryRetention = "30 days (the game and usage events, 90 days)";

  /// <summary>Who Hoss is for, in particular whether children are an intended audience.</summary>
  public static readonly string? Audience = "Adults and teenagers 13 and over; Hoss is not directed at children under 13";

  /// <summary>The date this version of the policy takes effect.</summary>
  public static readonly string? EffectiveDate = "December 22, 2026";

  /// <summary>
  /// The date the terms of use take effect: given by the owner when they approve the wording (issue 295). Not one of the
  /// privacy policy's facts, so it is not in <see cref="Missing"/>.
  /// </summary>
  public static readonly string? TermsEffectiveDate = "December 22, 2026";

  public const string OperatorNameLabel = "operator or legal entity name";
  public const string ContactEmailLabel = "contact email address";
  public const string JurisdictionLabel = "governing jurisdiction";
  public const string HostingRegionLabel = "hosting region";
  public const string GameDataRetentionLabel = "how long games, names and feedback are kept";
  public const string TelemetryRetentionLabel = "how long diagnostics and logs are kept";
  public const string AudienceLabel = "intended audience, including whether children are an intended audience";
  public const string EffectiveDateLabel = "effective date";
  public const string TermsEffectiveDateLabel = "date the terms take effect";

  /// <summary>The label of every owner fact not given yet.</summary>
  public static IReadOnlyList<string> Missing { get; } =
    new (string? Value, string Label)[]
    {
      (OperatorName, OperatorNameLabel),
      (ContactEmail, ContactEmailLabel),
      (Jurisdiction, JurisdictionLabel),
      (HostingRegion, HostingRegionLabel),
      (GameDataRetention, GameDataRetentionLabel),
      (TelemetryRetention, TelemetryRetentionLabel),
      (Audience, AudienceLabel),
      (EffectiveDate, EffectiveDateLabel),
    }
    .Where(f => string.IsNullOrWhiteSpace(f.Value))
    .Select(f => f.Label)
    .ToArray();
}
