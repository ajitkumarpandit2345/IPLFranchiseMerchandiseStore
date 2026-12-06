import { useCallback, useEffect, useRef, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { CartDto, OrderDto } from '../api/types';
import { formatInr, formatLocalDateTime, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';

interface CheckoutPageProps {
  client: IplStoreApiClient;
  onOrderConfirmed: (order: OrderDto) => void;
  onBackToCart: () => void;
}

export function CheckoutPage({ client, onOrderConfirmed, onBackToCart }: CheckoutPageProps) {
  const [cart, setCart] = useState<CartDto | null>(null);
  const [order, setOrder] = useState<OrderDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);

  // Client-generated orderId preserved across retries for the current checkout attempt.
  const activeOrderIdRef = useRef<string>(newClientId());
  const inFlightRef = useRef(false);

  const loadCart = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const c = await client.getCart();
      setCart(c);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client]);

  useEffect(() => {
    void loadCart();
  }, [loadCart]);

  const handlePlaceOrder = async () => {
    if (inFlightRef.current || submitting) return;
    inFlightRef.current = true;
    setSubmitting(true);
    setError(null);

    try {
      const confirmed = await client.checkout(activeOrderIdRef.current);
      setOrder(confirmed);
      activeOrderIdRef.current = newClientId();
      onOrderConfirmed(confirmed);
    } catch (err) {
      setError(err);
    } finally {
      inFlightRef.current = false;
      setSubmitting(false);
    }
  };

  if (order) {
    return (
      <section aria-labelledby="order-confirmed-heading">
        <div role="status" aria-live="polite" className="alert alert-success">
          <h2 id="order-confirmed-heading">Order Confirmed!</h2>
          <p>
            Order ID: <strong>{order.orderId}</strong>
          </p>
          <p>Placed at: {formatLocalDateTime(order.createdAtUtc)}</p>
          <p>Total paid: {formatInr(order.totalInr)}</p>
        </div>
      </section>
    );
  }

  return (
    <section aria-labelledby="checkout-heading">
      <h2 id="checkout-heading">Checkout</h2>

      <ErrorBanner error={error} onRetry={handlePlaceOrder} />

      {loading ? <p role="status">Loading checkout summary...</p> : null}

      {!loading && cart ? (
        cart.items.length === 0 ? (
          <div>
            <p>Your cart is empty.</p>
            <button type="button" className="btn btn-secondary" onClick={onBackToCart}>
              Return to cart
            </button>
          </div>
        ) : (
          <div className="totals-box">
            <p>Items: {cart.items.reduce((sum, i) => sum + i.quantity, 0)}</p>
            <p>Subtotal: {formatInr(cart.subtotalInr)}</p>
            <p>Shipping: {cart.shippingInr === 0 ? 'Free' : formatInr(cart.shippingInr)}</p>
            <p className="total">Total: {formatInr(cart.totalInr)}</p>
            <p className="muted">Idempotency Order ID: {activeOrderIdRef.current}</p>

            <div className="actions">
              <button type="button" className="btn btn-secondary" onClick={onBackToCart} disabled={submitting}>
                Back to cart
              </button>
              <button
                type="button"
                className="btn btn-primary"
                disabled={submitting || !cart.canCheckout}
                onClick={handlePlaceOrder}
              >
                {submitting ? 'Placing order...' : 'Place order'}
              </button>
            </div>
          </div>
        )
      ) : null}
    </section>
  );
}
