namespace Hoss.Domain;

/// <summary>
/// The names bots sit down with (the server's <c>BotNames</c> hands them out). Shared with the UI, which gives each its
/// own face and voice with the <c>BotVoices</c> feature flag on.
/// </summary>
public static class BotRoster
{
  public static IReadOnlyList<string> Names { get; } = ["Ada", "Bix", "Cleo", "Dot"];
}
