#pragma warning disable CA1422 // StoreKit 1 APIs are deprecated in iOS 18, but Hoss supports iOS 15+ and only needs simple consumable tips.
#pragma warning disable CS0618

using Foundation;
using Hoss.Ui;
using StoreKit;

namespace Hoss.Shell;

/// <summary>
/// Consumable tips using Apple's <see cref="SKPaymentQueue"/> APIs, backed by <see cref="NativeTipStore"/> so every
/// purchase outcome and edge case is unit-tested on Linux CI. No third-party billing package or server receipt
/// validation is needed because tips unlock no game value.
/// </summary>
internal static class NativeTips
{
  private static readonly object Lock = new();
  private static readonly Dictionary<string, SKProduct> Products = new(StringComparer.Ordinal);
  private static readonly Dictionary<string, SKPaymentTransaction> LiveTransactions = new(StringComparer.Ordinal);
  private static readonly HashSet<InFlightRequest> InFlight = [];
  private static TransactionObserver? _observer;

  private static readonly NativeTipStore Store = new(
    canMakePayments: () => SKPaymentQueue.CanMakePayments,
    requestProducts: RequestProductsAsync,
    addPayment: AddPayment,
    finishTransaction: FinishTransaction);

  /// <summary>
  /// Registers one persistent transaction observer at app launch so approved Ask to Buy and interrupted purchases are
  /// finished cleanly without ever being falsely reported as "Thanked" on a later tip attempt.
  /// </summary>
  public static void Start()
  {
    lock (Lock)
    {
      if (_observer is not null)
        return;
      _observer = new TransactionObserver();
      SKPaymentQueue.DefaultQueue.AddTransactionObserver(_observer);
    }
  }

  public static Task<IReadOnlyList<TipOffer>> LoadOffersAsync()
  {
    Start();
    return Store.LoadOffersAsync();
  }

  public static Task<TipResult> PurchaseAsync(TipSize size)
  {
    Start();
    return Store.PurchaseAsync(size);
  }

  private static Task<IReadOnlyList<TipProduct>?> RequestProductsAsync(IReadOnlyList<string> productIds)
  {
    var completion = new TaskCompletionSource<IReadOnlyList<TipProduct>?>(TaskCreationOptions.RunContinuationsAsynchronously);
    var identifiers = new NSSet(productIds.Select(id => (NSObject)new NSString(id)).ToArray());
    var request = new SKProductsRequest(identifiers);
    InFlightRequest? entry = null;
    var del = new ProductsDelegate(completion, () => Release(entry!));
    entry = new InFlightRequest(request, del);
    request.Delegate = del;

    lock (Lock)
      InFlight.Add(entry);

    request.Start();
    return completion.Task;
  }

  private static void Release(InFlightRequest entry)
  {
    lock (Lock)
      InFlight.Remove(entry);
    entry.Request.Dispose();
  }

  private static void AddPayment(string productId)
  {
    SKProduct? product;
    lock (Lock)
      Products.TryGetValue(productId, out product);

    if (product is null)
      throw new InvalidOperationException($"StoreKit product '{productId}' is not loaded.");

    SKPaymentQueue.DefaultQueue.AddPayment(SKMutablePayment.PaymentWithProduct(product));
  }

  private static void FinishTransaction(TipTransaction transaction)
  {
    SKPaymentTransaction? skTransaction;
    lock (Lock)
    {
      LiveTransactions.Remove(transaction.Id, out skTransaction);
    }

    if (skTransaction is not null)
      SKPaymentQueue.DefaultQueue.FinishTransaction(skTransaction);
  }

  private static string? FormatPrice(SKProduct product)
  {
    using var formatter = new NSNumberFormatter
    {
      NumberStyle = NSNumberFormatterStyle.Currency,
      Locale = product.PriceLocale,
    };
    return formatter.StringFromNumber(product.Price);
  }

  private sealed record InFlightRequest(SKProductsRequest Request, SKProductsRequestDelegate Delegate);

  private sealed class ProductsDelegate(
    TaskCompletionSource<IReadOnlyList<TipProduct>?> completion,
    Action release) : SKProductsRequestDelegate
  {
    public override void ReceivedResponse(SKProductsRequest request, SKProductsResponse response)
    {
      var loaded = new List<TipProduct>();
      foreach (var product in response.Products)
      {
        lock (Lock)
          Products[product.ProductIdentifier] = product;
        var price = FormatPrice(product);
        if (!string.IsNullOrWhiteSpace(price))
          loaded.Add(new TipProduct(product.ProductIdentifier, price));
      }
      completion.TrySetResult(loaded);
      release();
    }

    public override void RequestFailed(SKRequest request, NSError error)
    {
      completion.TrySetResult(null);
      release();
    }
  }

  private sealed class TransactionObserver : SKPaymentTransactionObserver
  {
    public override void UpdatedTransactions(SKPaymentQueue queue, SKPaymentTransaction[] transactions)
    {
      var batch = new List<TipTransaction>(transactions.Length);
      var transientKeys = new List<string>();
      foreach (var transaction in transactions)
      {
        var productId = transaction.Payment?.ProductIdentifier;
        if (string.IsNullOrEmpty(productId))
          continue;

        var key = transaction.TransactionIdentifier ?? Guid.NewGuid().ToString("N");
        var state = transaction.TransactionState switch
        {
          SKPaymentTransactionState.Purchasing => TipTransactionState.Purchasing,
          SKPaymentTransactionState.Purchased => TipTransactionState.Purchased,
          SKPaymentTransactionState.Restored => TipTransactionState.Restored,
          SKPaymentTransactionState.Failed => TipTransactionState.Failed,
          SKPaymentTransactionState.Deferred => TipTransactionState.Deferred,
          _ => TipTransactionState.Purchasing,
        };
        var cancelled = transaction.Error?.Code == (nint)SKError.PaymentCancelled;

        lock (Lock)
          LiveTransactions[key] = transaction;

        if (state is TipTransactionState.Purchasing or TipTransactionState.Deferred)
          transientKeys.Add(key);

        batch.Add(new TipTransaction(key, productId, state, cancelled));
      }

      Store.HandleTransactions(batch);

      if (transientKeys.Count > 0)
      {
        lock (Lock)
        {
          foreach (var key in transientKeys)
            LiveTransactions.Remove(key);
        }
      }
    }
  }
}

#pragma warning restore CS0618
#pragma warning restore CA1422
