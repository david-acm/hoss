using Hoss.Ui;

namespace Hoss.UiTests;

public sealed class NativeTipStoreShould
{
  private bool _canPay = true;
  private Func<IReadOnlyList<string>, Task<IReadOnlyList<TipProduct>?>> _requestProducts = _ => Task.FromResult<IReadOnlyList<TipProduct>?>(
  [
    new(NativeTipStore.ProductIds[TipSize.Feast], "$9.99"),
    new(NativeTipStore.ProductIds[TipSize.Coffee], "$1.99"),
    new(NativeTipStore.ProductIds[TipSize.Pizza], "$4.99"),
  ]);
  private readonly List<string> _paymentsAdded = [];
  private readonly List<string> _finished = [];

  private NativeTipStore Store() => new(
    () => _canPay,
    ids => _requestProducts(ids),
    id => _paymentsAdded.Add(id),
    tx => _finished.Add(tx.Id));

  [Fact]
  public async Task LoadOffersSortedBySizeSkippingUnknownOrBlankPrices()
  {
    _requestProducts = _ => Task.FromResult<IReadOnlyList<TipProduct>?>(
    [
      new(NativeTipStore.ProductIds[TipSize.Feast], "$9.99"),
      new("com.davidacm.hoss.unknown", "$1.00"),
      new(NativeTipStore.ProductIds[TipSize.Coffee], "$1.99"),
      new(NativeTipStore.ProductIds[TipSize.Pizza], "   "),
    ]);

    var offers = await Store().LoadOffersAsync();

    offers.Should().Equal(
      new TipOffer(TipSize.Coffee, "$1.99"),
      new TipOffer(TipSize.Feast, "$9.99"));
  }

  [Fact]
  public async Task ReturnNoOffersAndUnavailableWhenPaymentsAreDisabled()
  {
    _canPay = false;
    var store = Store();

    (await store.LoadOffersAsync()).Should().BeEmpty();
    (await store.PurchaseAsync(TipSize.Coffee)).Should().Be(TipResult.Unavailable);
  }

  [Fact]
  public async Task ReturnNoOffersWhenProductRequestFails()
  {
    _requestProducts = _ => Task.FromResult<IReadOnlyList<TipProduct>?>(null);

    (await Store().LoadOffersAsync()).Should().BeEmpty();
  }

  [Fact]
  public async Task CompleteAsThankedAndFinishTransactionWhenPurchased()
  {
    var store = Store();
    var purchase = store.PurchaseAsync(TipSize.Coffee);

    _paymentsAdded.Should().Equal(NativeTipStore.ProductIds[TipSize.Coffee]);
    store.HandleTransactions([new("tx-1", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Purchased)]);

    (await purchase).Should().Be(TipResult.Thanked);
    _finished.Should().Equal("tx-1");
  }

  [Fact]
  public async Task CompleteAsCancelledAndFinishTransactionWhenUserCancels()
  {
    var store = Store();
    var purchase = store.PurchaseAsync(TipSize.Pizza);

    store.HandleTransactions([new("tx-2", NativeTipStore.ProductIds[TipSize.Pizza], TipTransactionState.Failed, IsCancelled: true)]);

    (await purchase).Should().Be(TipResult.Cancelled);
    _finished.Should().Equal("tx-2");
  }

  [Fact]
  public async Task CompleteAsFailedAndFinishTransactionWhenPaymentFails()
  {
    var store = Store();
    var purchase = store.PurchaseAsync(TipSize.Feast);

    store.HandleTransactions([new("tx-3", NativeTipStore.ProductIds[TipSize.Feast], TipTransactionState.Failed, IsCancelled: false)]);

    (await purchase).Should().Be(TipResult.Failed);
    _finished.Should().Equal("tx-3");
  }

  [Fact]
  public async Task ResolveAskToBuyDeferredAsCancelledWithoutFinishingTheTransaction()
  {
    var store = Store();
    var purchase = store.PurchaseAsync(TipSize.Coffee);

    store.HandleTransactions([new("tx-defer", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Deferred)]);

    (await purchase).Should().Be(TipResult.Cancelled);
    _finished.Should().BeEmpty("StoreKit forbids finishing a deferred transaction");
  }

  [Fact]
  public async Task FinishPendingPurchaseAtLaunchWithoutFalselyThankingALaterAttempt()
  {
    var store = Store();

    // Approved Ask to Buy or interrupted purchase delivered to the launch observer before any new tap.
    store.HandleTransactions([new("tx-launch", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Purchased)]);
    _finished.Should().Equal("tx-launch");

    // A later tip attempt must still wait for its own transaction and reflect its own outcome.
    var later = store.PurchaseAsync(TipSize.Coffee);
    later.IsCompleted.Should().BeFalse();
    store.HandleTransactions([new("tx-later", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Failed, IsCancelled: true)]);

    (await later).Should().Be(TipResult.Cancelled);
    _finished.Should().Equal("tx-launch", "tx-later");
  }

  [Fact]
  public async Task ReturnUnavailableWhenProductIsMissingAndFailedWhenProductLookupFails()
  {
    _requestProducts = _ => Task.FromResult<IReadOnlyList<TipProduct>?>([]);
    (await Store().PurchaseAsync(TipSize.Coffee)).Should().Be(TipResult.Unavailable);

    _requestProducts = _ => Task.FromResult<IReadOnlyList<TipProduct>?>(null);
    (await Store().PurchaseAsync(TipSize.Coffee)).Should().Be(TipResult.Failed);
  }

  [Fact]
  public async Task RefuseASecondPurchaseWhileOneIsStillPending()
  {
    var store = Store();
    var first = store.PurchaseAsync(TipSize.Coffee);

    (await store.PurchaseAsync(TipSize.Pizza)).Should().Be(TipResult.Failed);
    _paymentsAdded.Should().Equal(NativeTipStore.ProductIds[TipSize.Coffee]);

    store.HandleTransactions([new("tx-first", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Purchased)]);
    (await first).Should().Be(TipResult.Thanked);
  }

  [Fact]
  public async Task ReturnFailedAndClearThePendingPurchaseWhenAddingThePaymentThrows()
  {
    var fail = true;
    var store = new NativeTipStore(
      () => _canPay,
      ids => _requestProducts(ids),
      id => { if (fail) throw new InvalidOperationException("payment queue refused"); _paymentsAdded.Add(id); },
      tx => _finished.Add(tx.Id));

    (await store.PurchaseAsync(TipSize.Coffee)).Should().Be(TipResult.Failed);

    fail = false;
    var next = store.PurchaseAsync(TipSize.Coffee);
    next.IsCompleted.Should().BeFalse("the failed attempt left nothing pending");
    store.HandleTransactions([new("tx-next", NativeTipStore.ProductIds[TipSize.Coffee], TipTransactionState.Purchased)]);
    (await next).Should().Be(TipResult.Thanked);
  }
}
