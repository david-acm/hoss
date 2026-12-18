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
  public bool Native => loadOffers is not null && purchase is not null;
  public bool Available => Native || webLink is not null;
  public Uri? WebLink => webLink;

  public Task<IReadOnlyList<TipOffer>> LoadOffersAsync() =>
    loadOffers is null
      ? Task.FromResult<IReadOnlyList<TipOffer>>([])
      : loadOffers();

  public Task<TipResult> PurchaseAsync(TipSize size) =>
    purchase is null
      ? Task.FromResult(TipResult.Unavailable)
      : purchase(size);
}
