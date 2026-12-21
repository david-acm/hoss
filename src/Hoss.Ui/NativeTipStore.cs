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
public sealed class NativeTipStore(
  Func<bool> canMakePayments,
  Func<IReadOnlyList<string>, Task<IReadOnlyList<TipProduct>?>> requestProducts,
  Action<string> addPayment,
  Action<TipTransaction> finishTransaction)
{
  public static readonly IReadOnlyDictionary<TipSize, string> ProductIds =
    new Dictionary<TipSize, string>
    {
      [TipSize.Coffee] = "com.davidacm.hoss.tip.coffee",
      [TipSize.Pizza] = "com.davidacm.hoss.tip.pizza",
      [TipSize.Feast] = "com.davidacm.hoss.tip.feast",
    };

  private static readonly IReadOnlyDictionary<string, TipSize> SizesByProductId =
    ProductIds.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

  private readonly object _lock = new();
  private readonly HashSet<string> _knownProducts = new(StringComparer.Ordinal);
  private PendingPurchase? _pending;

  public async Task<IReadOnlyList<TipOffer>> LoadOffersAsync()
  {
    if (!canMakePayments())
      return [];

    var products = await requestProducts([.. ProductIds.Values]);
    if (products is null)
      return [];

    var offers = new List<TipOffer>();
    lock (_lock)
    {
      foreach (var product in products)
      {
        if (!SizesByProductId.TryGetValue(product.ProductId, out var size))
          continue;
        _knownProducts.Add(product.ProductId);
        if (!string.IsNullOrWhiteSpace(product.Price))
          offers.Add(new TipOffer(size, product.Price));
      }
    }

    offers.Sort((a, b) => a.Size.CompareTo(b.Size));
    return offers;
  }

  public async Task<TipResult> PurchaseAsync(TipSize size)
  {
    if (!canMakePayments())
      return TipResult.Unavailable;

    var productId = ProductIds[size];
    bool known;
    lock (_lock)
      known = _knownProducts.Contains(productId);

    if (!known)
    {
      var products = await requestProducts([productId]);
      if (products is null)
        return TipResult.Failed;

      var found = false;
      lock (_lock)
      {
        foreach (var product in products)
        {
          if (SizesByProductId.ContainsKey(product.ProductId))
            _knownProducts.Add(product.ProductId);
          if (product.ProductId == productId)
            found = true;
        }
      }

      if (!found)
        return TipResult.Unavailable;
    }

    var completion = new TaskCompletionSource<TipResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    lock (_lock)
    {
      if (_pending is not null)
        return TipResult.Failed;
      _pending = new PendingPurchase(productId, completion);
    }

    try
    {
      addPayment(productId);
    }
    catch
    {
      lock (_lock)
      {
        if (_pending?.Completion == completion)
          _pending = null;
      }
      return TipResult.Failed;
    }

    return await completion.Task;
  }

  public void HandleTransactions(IReadOnlyList<TipTransaction> transactions)
  {
    foreach (var transaction in transactions)
    {
      switch (transaction.State)
      {
        case TipTransactionState.Purchasing:
          break;
        case TipTransactionState.Purchased:
        case TipTransactionState.Restored:
          finishTransaction(transaction);
          CompleteMatching(transaction.ProductId, TipResult.Thanked);
          break;
        case TipTransactionState.Failed:
          finishTransaction(transaction);
          CompleteMatching(transaction.ProductId, transaction.IsCancelled ? TipResult.Cancelled : TipResult.Failed);
          break;
        case TipTransactionState.Deferred:
          // StoreKit forbids finishing a deferred (Ask to Buy) transaction; resolve the UI as Cancelled and let the
          // launch observer finish it silently when approved or declined later.
          CompleteMatching(transaction.ProductId, TipResult.Cancelled);
          break;
      }
    }
  }

  private void CompleteMatching(string productId, TipResult result)
  {
    TaskCompletionSource<TipResult>? completion = null;
    lock (_lock)
    {
      if (_pending is { } pending && pending.ProductId == productId)
      {
        completion = pending.Completion;
        _pending = null;
      }
    }
    completion?.TrySetResult(result);
  }

  private sealed record PendingPurchase(string ProductId, TaskCompletionSource<TipResult> Completion);
}
