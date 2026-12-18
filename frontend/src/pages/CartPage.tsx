import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { CartDto } from '../api/types';
import { formatInr, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';

interface CartPageProps {
  client: IplStoreApiClient;
  onProceedToCheckout: () => void;
  onCartChanged: () => void;
}

export function CartPage({ client, onProceedToCheckout, onCartChanged }: CartPageProps) {
  const [cart, setCart] = useState<CartDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [busyProductId, setBusyProductId] = useState<string | null>(null);
  const [draftQuantities, setDraftQuantities] = useState<Record<string, string>>({});
  const [acceptingPrices, setAcceptingPrices] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const loadCart = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await client.getCart();
      setCart(result);
      setDraftQuantities(Object.fromEntries(result.items.map((i) => [i.productId, String(i.quantity)])));
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client]);

  useEffect(() => {
    void loadCart();
  }, [loadCart]);

  const handleQuantityChange = async (productId: string, quantity: number) => {
    if (busyProductId) return;
    setBusyProductId(productId);
    setError(null);
    try {
      const updated = await client.setCartItem(productId, quantity, newClientId());
      setCart(updated);
      setDraftQuantities(Object.fromEntries(updated.items.map((i) => [i.productId, String(i.quantity)])));
      onCartChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusyProductId(null);
    }
  };

  const handleRemove = async (productId: string) => {
    if (busyProductId) return;
    setBusyProductId(productId);
    setError(null);
    try {
      const updated = await client.removeCartItem(productId, newClientId());
      setCart(updated);
      onCartChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusyProductId(null);
    }
  };

  const handleAcceptPriceChanges = async () => {
    if (acceptingPrices) return;
    setAcceptingPrices(true);
    setError(null);
    try {
      const updated = await client.acceptCartPriceChanges(newClientId());
      setCart(updated);
      onCartChanged();
    } catch (err) {
      setError(err);
    } finally {
      setAcceptingPrices(false);
    }
  };

  return (
    <section aria-labelledby="cart-heading">
      <h2 id="cart-heading">Shopping Cart</h2>

      <ErrorBanner error={error} onRetry={loadCart} />

      {loading ? <p role="status">Loading cart...</p> : null}

      {!loading && cart ? (
        cart.items.length === 0 ? (
          <p>Your cart is empty.</p>
        ) : (
          <>
            {cart.hasPriceChanges ? (
              <div role="alert" className="alert alert-warning">
                <div>
                  <strong>Price changed:</strong> One or more items in your cart have updated prices. You must accept the new total before checkout.
                </div>
                <button
                  type="button"
                  className="btn btn-primary"
                  onClick={handleAcceptPriceChanges}
                  disabled={acceptingPrices}
                >
                  {acceptingPrices ? 'Accepting...' : 'Accept new total'}
                </button>
              </div>
            ) : null}

            {cart.hasStockIssues ? (
              <div role="alert" className="alert alert-error">
                Some items exceed available stock. Adjust quantities or remove unavailable items before checkout.
              </div>
            ) : null}

            <div className="cart-split">
              <div className="table-scroll">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Product</th>
                      <th>Unit price</th>
                      <th>Quantity</th>
                      <th>Line total</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {cart.items.map((item) => (
                      <tr key={item.productId}>
                        <td>
                          <strong>{item.productName}</strong>
                          {item.priceChanged ? (
                            <div className="warning-text">
                              Price updated from {formatInr(item.unitPriceAtAdd)} to {formatInr(item.currentUnitPrice)}
                            </div>
                          ) : null}
                          {item.insufficientStock ? (
                            <div className="error-text">Only {item.availableStock} left in stock</div>
                          ) : null}
                        </td>
                        <td>{formatInr(item.currentUnitPrice)}</td>
                        <td>
                          <label htmlFor={`qty-${item.productId}`} className="sr-only">
                            Quantity for {item.productName}
                          </label>
                          <input
                            id={`qty-${item.productId}`}
                            type="number"
                            inputMode="numeric"
                            min={1}
                            max={10}
                            step={1}
                            value={draftQuantities[item.productId] ?? String(item.quantity)}
                            disabled={busyProductId === item.productId}
                            onChange={(e) => {
                              const next = e.target.value;
                              if (next === '' || /^\d+$/.test(next)) {
                                setDraftQuantities((prev) => ({ ...prev, [item.productId]: next }));
                              }
                            }}
                            onBlur={() => {
                              const raw = (draftQuantities[item.productId] ?? '').trim();
                              const parsed = Number(raw);
                              if (raw === '') {
                                setDraftQuantities((prev) => ({ ...prev, [item.productId]: String(item.quantity) }));
                                return;
                              }
                              if (parsed !== item.quantity) {
                                void handleQuantityChange(item.productId, parsed);
                              }
                            }}
                            onKeyDown={(e) => {
                              if (e.key === 'Enter') {
                                e.currentTarget.blur();
                              }
                            }}
                          />
                        </td>
                        <td>{formatInr(item.lineTotalInr)}</td>
                        <td>
                          <button
                            type="button"
                            className="btn btn-secondary"
                            disabled={busyProductId === item.productId}
                            onClick={() => handleRemove(item.productId)}
                          >
                            Remove
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div className="totals-box">
                <h3 style={{ marginTop: 0 }}>Order Summary</h3>
                <div className="muted">
                  {cart.subtotalInr >= 999
                    ? 'Free shipping unlocked!'
                    : `Add ${formatInr(999 - cart.subtotalInr)} more for free shipping`}
                </div>
                <div className="shipping-progress-track" aria-hidden="true">
                  <div
                    className="shipping-progress-fill"
                    style={{ width: `${Math.min(100, Math.round((cart.subtotalInr / 999) * 100))}%` }}
                  />
                </div>
                <p>Subtotal: {formatInr(cart.subtotalInr)}</p>
                <p>Shipping: {cart.shippingInr === 0 ? 'Free' : formatInr(cart.shippingInr)}</p>
                <p className="total">Total: {formatInr(cart.totalInr)}</p>
                <button
                  type="button"
                  className="btn btn-primary"
                  style={{ width: '100%' }}
                  disabled={!cart.canCheckout}
                  onClick={onProceedToCheckout}
                >
                  Proceed to checkout
                </button>
              </div>
            </div>
          </>
        )
      ) : null}
    </section>
  );
}
