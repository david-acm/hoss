namespace Hoss.Ui;

public enum TipSize
{
  Coffee,
  Pizza,
  Feast,
}

public enum TipResult
{
  Thanked,
  Cancelled,
  Failed,
  Unavailable,
}

public sealed record TipOffer(TipSize Size, string Price);

/// <summary>
/// The host-specific tip hook. The iOS app supplies StoreKit purchase and offer loaders; the web host supplies a
/// configured outside link. Hoss.Ui never opens Apple payment links or derives a purchase rule.
/// </summary>
public sealed class Tips(
  Func<Task<IReadOnlyList<TipOffer>>>? loadOffers = null,
  Func<TipSize, Task<TipResult>>? purchase = null,
  Uri? webLink = null)
{
  private readonly Uri? _webLink = webLink is { IsAbsoluteUri: true } && webLink.Scheme == Uri.UriSchemeHttps
    ? webLink
    : null;

  public bool Native => loadOffers is not null && purchase is not null;
  public bool Available => Native || _webLink is not null;
  public Uri? WebLink => _webLink;

  public static Uri DefaultWebLink => throw new NotImplementedException();

  public static Uri? WebLinkFrom(string? configured) => throw new NotImplementedException();

  public static Uri? ParseWebLink(string? value) =>
    Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
      ? uri
      : null;

  public Task<IReadOnlyList<TipOffer>> LoadOffersAsync() =>
    loadOffers is null
      ? Task.FromResult<IReadOnlyList<TipOffer>>([])
      : loadOffers();

  public Task<TipResult> PurchaseAsync(TipSize size) =>
    purchase is null
      ? Task.FromResult(TipResult.Unavailable)
      : purchase(size);
}
