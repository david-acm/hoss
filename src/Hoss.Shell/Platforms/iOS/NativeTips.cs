using Foundation;
using Hoss.Ui;
using StoreKit;

namespace Hoss.Shell;

/// <summary>
/// StoreKit 2-independent consumable tips using Apple's SKPaymentQueue APIs. Hoss.Ui calls this through the host tip
/// hook; no third-party billing package or server receipt validation is needed because tips unlock no game value.
/// </summary>
internal static class NativeTips
{
  private static readonly IReadOnlyDictionary<TipSize, string> ProductIds =
    new Dictionary<TipSize, string>
    {
      [TipSize.Coffee] = "com.davidacm.hoss.tip.coffee",
      [TipSize.Pizza] = "com.davidacm.hoss.tip.pizza",
      [TipSize.Feast] = "com.davidacm.hoss.tip.feast",
    };

  private static readonly Dictionary<string, SKProduct> Products = [];
  private static readonly object Lock = new();

  public static Task<IReadOnlyList<TipOffer>> LoadOffersAsync()
  {
    if (!SKPaymentQueue.CanMakePayments)
      return Task.FromResult<IReadOnlyList<TipOffer>>([]);

    var completion = new TaskCompletionSource<IReadOnlyList<TipOffer>>(TaskCreationOptions.RunContinuationsAsynchronously);
    var request = new SKProductsRequest(new NSSet(ProductIds.Values.Select(id => (NSObject)new NSString(id)).ToArray()));
    request.Delegate = new ProductsDelegate(completion);
    request.Start();
    return completion.Task;
  }

  public static Task<TipResult> PurchaseAsync(TipSize size)
  {
    if (!SKPaymentQueue.CanMakePayments)
      return Task.FromResult(TipResult.Unavailable);

    var completion = new TaskCompletionSource<TipResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    var productId = ProductIds[size];
    SKProduct? product;
    lock (Lock)
      Products.TryGetValue(productId, out product);

    if (product is not null)
      return PurchaseProductAsync(product, completion);

    var request = new SKProductsRequest(new NSSet([new NSString(productId)]));
    request.Delegate = new PurchaseProductsDelegate(size, completion);
    request.Start();
    return completion.Task;
  }

  private static Task<TipResult> PurchaseProductAsync(SKProduct product, TaskCompletionSource<TipResult> completion)
  {
    var observer = new PurchaseObserver(product.ProductIdentifier, completion);
    SKPaymentQueue.DefaultQueue.AddTransactionObserver(observer);
    SKPaymentQueue.DefaultQueue.AddPayment(SKPayment.PaymentWithProduct(product));
    return completion.Task;
  }

  private sealed class ProductsDelegate(TaskCompletionSource<IReadOnlyList<TipOffer>> completion) : SKProductsRequestDelegate
  {
    public override void ReceivedResponse(SKProductsRequest request, SKProductsResponse response)
    {
      var offers = new List<TipOffer>();
      foreach (var product in response.Products)
      {
        lock (Lock)
          Products[product.ProductIdentifier] = product;
        var size = ProductIds.FirstOrDefault(pair => pair.Value == product.ProductIdentifier).Key;
        var price = product.LocalizedPrice;
        if (!string.IsNullOrWhiteSpace(price))
          offers.Add(new TipOffer(size, price));
      }
      completion.TrySetResult(offers);
      request.Dispose();
    }

    public override void RequestFailed(SKRequest request, NSError error)
    {
      completion.TrySetResult([]);
      request.Dispose();
    }
  }

  private sealed class PurchaseProductsDelegate(TipSize size, TaskCompletionSource<TipResult> completion) : SKProductsRequestDelegate
  {
    public override void ReceivedResponse(SKProductsRequest request, SKProductsResponse response)
    {
      var product = response.Products.FirstOrDefault(p => p.ProductIdentifier == ProductIds[size]);
      if (product is null)
      {
        completion.TrySetResult(TipResult.Unavailable);
      }
      else
      {
        lock (Lock)
          Products[product.ProductIdentifier] = product;
        var observer = new PurchaseObserver(product.ProductIdentifier, completion);
        SKPaymentQueue.DefaultQueue.AddTransactionObserver(observer);
        SKPaymentQueue.DefaultQueue.AddPayment(SKPayment.PaymentWithProduct(product));
      }
      request.Dispose();
    }

    public override void RequestFailed(SKRequest request, NSError error)
    {
      completion.TrySetResult(TipResult.Failed);
      request.Dispose();
    }
  }

  private sealed class PurchaseObserver(string productId, TaskCompletionSource<TipResult> completion) : SKPaymentTransactionObserver
  {
    public override void UpdatedTransactions(SKPaymentQueue queue, SKPaymentTransaction[] transactions)
    {
      foreach (var transaction in transactions)
      {
        if (transaction.Payment?.ProductIdentifier != productId)
          continue;
        switch (transaction.TransactionState)
        {
          case SKPaymentTransactionState.Purchased:
          case SKPaymentTransactionState.Restored:
            queue.FinishTransaction(transaction);
            Remove();
            completion.TrySetResult(TipResult.Thanked);
            break;
          case SKPaymentTransactionState.Failed:
            var cancelled = transaction.Error?.Code == (nint)SKErrorCode.PaymentCancelled;
            queue.FinishTransaction(transaction);
            Remove();
            completion.TrySetResult(cancelled ? TipResult.Cancelled : TipResult.Failed);
            break;
          case SKPaymentTransactionState.Deferred:
            break;
        }
      }
    }

    private void Remove() => SKPaymentQueue.DefaultQueue.RemoveTransactionObserver(this);
  }
}
