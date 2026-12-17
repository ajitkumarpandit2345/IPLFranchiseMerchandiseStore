import { useCallback, useEffect, useRef, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { CartDto, OrderDto, UserDto } from '../api/types';
import { formatInr, formatLocalDateTime, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';
import { AddressBook } from '../components/AddressBook';
import { ShippingTracker } from '../components/ShippingTracker';
import { AuthPage } from './AuthPage';

interface CheckoutPageProps {
  client: IplStoreApiClient;
  onOrderConfirmed: (order: OrderDto) => void;
  onAuthenticated: (user: UserDto) => void;
  onSelectProduct: (productId: string) => void;
  onBackToCart: () => void;
}

export function CheckoutPage({
  client,
  onOrderConfirmed,
  onAuthenticated,
  onSelectProduct,
  onBackToCart,
}: CheckoutPageProps) {
  const [isAuthed, setIsAuthed] = useState<boolean>(() => client.isAuthenticated());
  const [cart, setCart] = useState<CartDto | null>(null);
  const [selectedAddressId, setSelectedAddressId] = useState<string>('');
  const [order, setOrder] = useState<OrderDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);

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
    if (isAuthed) {
      void loadCart();
    }
  }, [isAuthed, loadCart]);

  const handlePlaceOrder = async () => {
    if (inFlightRef.current || submitting) return;
    if (!selectedAddressId) {
      setError(new Error('Please select or save a delivery address before placing your order.'));
      return;
    }

    inFlightRef.current = true;
    setSubmitting(true);
    setError(null);

    try {
      const intent = await client.createPaymentIntent(activeOrderIdRef.current);
      const confirmed = await client.checkout(activeOrderIdRef.current, {
        addressId: selectedAddressId,
        paymentIntentId: intent.paymentIntentId,
        paymentSignature: intent.signature,
      });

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

  if (!isAuthed) {
    return (
      <section aria-labelledby="checkout-auth-heading">
        <h2 id="checkout-auth-heading">Sign in or Create an Account to Checkout</h2>
        <AuthPage
          client={client}
          title="Login or Sign Up to Continue"
          onAuthenticated={(u) => {
            setIsAuthed(true);
            onAuthenticated(u);
          }}
        />
      </section>
    );
  }

  if (order) {
    return (
      <section aria-labelledby="order-confirmed-heading">
        <div role="status" aria-live="polite" className="alert alert-success">
          <div>
            <h2 id="order-confirmed-heading" style={{ marginTop: 0 }}>
              Secured Order Confirmed!
            </h2>
            <p>
              Order ID: <strong>{order.orderId}</strong> · Placed at {formatLocalDateTime(order.createdAtUtc)}
            </p>
            {order.payment ? (
              <p className="muted">
                Payment Status: <strong>{order.payment.status}</strong> ({order.payment.paymentIntentId})
              </p>
            ) : null}
          </div>
        </div>

        <div className="card">
          <h3>Ordered Items</h3>
          <table className="data-table">
            <thead>
              <tr>
                <th>Product</th>
                <th>Unit Price</th>
                <th>Qty</th>
                <th>Line Total</th>
              </tr>
            </thead>
            <tbody>
              {order.lines.map((line) => (
                <tr key={line.productId}>
                  <td>
                    <button
                      type="button"
                      className="link-btn"
                      onClick={() => onSelectProduct(line.productId)}
                    >
                      {line.productName}
                    </button>
                  </td>
                  <td>{formatInr(line.unitPriceInr)}</td>
                  <td>{line.quantity}</td>
                  <td>{formatInr(line.lineTotalInr)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          {order.shippingAddress ? (
            <p>
              <strong>Deliver to:</strong> {order.shippingAddress.recipientName} ({order.shippingAddress.phone}),{' '}
              {order.shippingAddress.line1}, {order.shippingAddress.city}, {order.shippingAddress.state} -{' '}
              {order.shippingAddress.postalCode}
            </p>
          ) : null}

          <p className="muted">
            Subtotal: {formatInr(order.subtotalInr)} · Shipping:{' '}
            {order.shippingInr === 0 ? 'Free' : formatInr(order.shippingInr)}
          </p>
          <p className="total">Total Paid: {formatInr(order.totalInr)}</p>
          <ShippingTracker status={order.shippingStatus} history={order.trackingHistory} />
        </div>
      </section>
    );
  }

  return (
    <section aria-labelledby="checkout-heading">
      <h2 id="checkout-heading">Secured Checkout</h2>

      <ErrorBanner error={error} onRetry={handlePlaceOrder} />

      {loading ? <p role="status">Loading checkout...</p> : null}

      {!loading && cart ? (
        cart.items.length === 0 ? (
          <div className="card">
            <p>Your cart is empty.</p>
            <button type="button" className="btn btn-secondary" onClick={onBackToCart}>
              Return to cart
            </button>
          </div>
        ) : (
          <div className="totals-box">
            <h3>1. Select or Manage Delivery Address</h3>
            <AddressBook
              client={client}
              selectable
              selectedAddressId={selectedAddressId}
              onSelectAddress={setSelectedAddressId}
            />

            <h3 style={{ marginTop: '1.25rem' }}>2. Order Summary</h3>
            <p>Items: {cart.items.reduce((sum, i) => sum + i.quantity, 0)}</p>
            <p>Subtotal: {formatInr(cart.subtotalInr)}</p>
            <p>Shipping: {cart.shippingInr === 0 ? 'Free' : formatInr(cart.shippingInr)}</p>
            <p className="total">Total: {formatInr(cart.totalInr)}</p>
            <p className="muted">Secured Order ID: {activeOrderIdRef.current}</p>

            <div className="actions">
              <button type="button" className="btn btn-secondary" onClick={onBackToCart} disabled={submitting}>
                Back to cart
              </button>
              <button
                type="button"
                className="btn btn-accent"
                disabled={submitting || !cart.canCheckout}
                onClick={handlePlaceOrder}
              >
                {submitting ? 'Verifying & placing order...' : 'Pay & Place Secured Order'}
              </button>
            </div>
          </div>
        )
      ) : null}
    </section>
  );
}
