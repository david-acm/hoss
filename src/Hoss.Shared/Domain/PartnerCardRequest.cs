using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>What the lone player asks of their partner after naming trump (rules 5, 7, 8).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PartnerCardRequest>))]
public enum PartnerCardRequest
{
  /// <summary>No card: the lone player plays the six they were dealt.</summary>
  Skip,

  /// <summary>"Your best card": a request; the partner gives any card they choose.</summary>
  BestCard,

  /// <summary>"Your best &lt;suit&gt;": a request, recorded and shown to all; the partner still gives any card they choose.</summary>
  BestOf,
}

/// <summary>The lone player's answer to the exchange this hand; <see cref="Suit"/> only for <see cref="PartnerCardRequest.BestOf"/>.</summary>
public sealed record PartnerAsk(PartnerCardRequest Request, Suit? Suit);
