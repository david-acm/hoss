namespace Hoss.Ui;

public enum TipTransactionState
{
  Purchasing,
  Purchased,
  Restored,
  Failed,
  Deferred,
}

public sealed record TipProduct(string ProductId, string Price);

public sealed record TipTransaction(string Id, string ProductId, TipTransactionState State, bool IsCancelled = false);

/// <summary>
/// Pure StoreKit transaction and product state machine used by the iOS host's <c>NativeTips</c>.
/// Keeps Hoss.Ui free of MAUI/StoreKit while allowing Linux CI to unit-test every purchase outcome.
/// </summary>
public sealed class NativeTipStore
{
  public static readonly IReadOnlyDictionary<TipSize, string> ProductIds =
    new Dictionary<TipSize, string>
    {
      [TipSize.Coffee] = "com.davidacm.hoss.tip.coffee",
      [TipSize.Pizza] = "com.davidacm.hoss.tip.pizza",
      [TipSize.Feast] = "com.davidacm.hoss.tip.feast",
    };

  public NativeTipStore(
    Func<bool> canMakePayments,
    Func<IReadOnlyList<string>, Task<IReadOnlyList<TipProduct>?>> requestProducts,
    Action<string> addPayment,
    Action<TipTransaction> finishTransaction)
  {
    _ = (canMakePayments, requestProducts, addPayment, finishTransaction);
  }

  public Task<IReadOnlyList<TipOffer>> LoadOffersAsync() => Task.FromResult<IReadOnlyList<TipOffer>>([]);

  public Task<TipResult> PurchaseAsync(TipSize size) => Task.FromResult(TipResult.Unavailable);

  public void HandleTransactions(IReadOnlyList<TipTransaction> transactions) { }
}
