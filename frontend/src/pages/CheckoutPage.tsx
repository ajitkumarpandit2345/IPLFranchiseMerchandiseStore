import { useCallback, useEffect, useRef, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { AddAddressRequest, CartDto, DeliveryAddressDto, OrderDto, UserDto } from '../api/types';
import { formatInr, formatLocalDateTime, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';
import { AuthPage } from './AuthPage';

interface CheckoutPageProps {
  client: IplStoreApiClient;
  onOrderConfirmed: (order: OrderDto) => void;
  onAuthenticated: (user: UserDto) => void;
  onBackToCart: () => void;
}

export function CheckoutPage({ client, onOrderConfirmed, onAuthenticated, onBackToCart }: CheckoutPageProps) {
  const [isAuthed, setIsAuthed] = useState<boolean>(() => client.isAuthenticated());
  const [cart, setCart] = useState<CartDto | null>(null);
  const [addresses, setAddresses] = useState<DeliveryAddressDto[]>([]);
  const [selectedAddressId, setSelectedAddressId] = useState<string>('');
  const [useNewAddress, setUseNewAddress] = useState<boolean>(false);

  // New / Live address form
  const [recipientName, setRecipientName] = useState('');
  const [phone, setPhone] = useState('');
  const [line1, setLine1] = useState('');
  const [city, setCity] = useState('');
  const [stateName, setStateName] = useState('');
  const [postalCode, setPostalCode] = useState('');
  const [lat, setLat] = useState<number | null>(null);
  const [lng, setLng] = useState<number | null>(null);
  const [isLiveLocation, setIsLiveLocation] = useState(false);
  const [locating, setLocating] = useState(false);

  const [order, setOrder] = useState<OrderDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const activeOrderIdRef = useRef<string>(newClientId());
  const inFlightRef = useRef(false);

  const loadCheckoutData = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const c = await client.getCart();
      setCart(c);
      if (client.isAuthenticated()) {
        const saved = await client.getAddresses();
        setAddresses(saved);
        if (saved.length > 0) {
          const def = saved.find((a) => a.isDefault) ?? saved[0];
          setSelectedAddressId(def.id);
          setUseNewAddress(false);
        } else {
          setUseNewAddress(true);
        }
      }
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client]);

  useEffect(() => {
    if (isAuthed) {
      void loadCheckoutData();
    }
  }, [isAuthed, loadCheckoutData]);

  const handleUseLiveLocation = () => {
    if (!navigator.geolocation) {
      setError(new Error('Geolocation is not supported by your browser. Please enter a custom address.'));
      return;
    }

    setLocating(true);
    setError(null);
    navigator.geolocation.getCurrentPosition(
      async (pos) => {
        const { latitude, longitude } = pos.coords;
        setLat(latitude);
        setLng(longitude);
        setIsLiveLocation(true);
        setUseNewAddress(true);

        try {
          const res = await fetch(
            `https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=${latitude}&lon=${longitude}`
          );
          if (res.ok) {
            const geo = (await res.json()) as {
              address?: { road?: string; suburb?: string; city?: string; town?: string; state?: string; postcode?: string };
            };
            const a = geo.address;
            if (a) {
              setLine1([a.road, a.suburb].filter(Boolean).join(', ') || `Lat ${latitude.toFixed(4)}, Lng ${longitude.toFixed(4)}`);
              setCity(a.city || a.town || '');
              setStateName(a.state || '');
              setPostalCode((a.postcode || '').replace(/\D/g, '').slice(0, 6));
            }
          }
        } catch {
          setLine1(`Live GPS (${latitude.toFixed(4)}, ${longitude.toFixed(4)})`);
        } finally {
          setLocating(false);
        }
      },
      (geoErr) => {
        setLocating(false);
        setError(new Error(`Unable to read live location: ${geoErr.message}. Please enter a custom address.`));
      }
    );
  };

  const handlePlaceOrder = async () => {
    if (inFlightRef.current || submitting) return;
    inFlightRef.current = true;
    setSubmitting(true);
    setError(null);

    try {
      let addressIdToUse = selectedAddressId;
      let customAddress: AddAddressRequest | undefined;

      if (useNewAddress || !addressIdToUse) {
        customAddress = {
          label: isLiveLocation ? 'Live Location' : 'Custom',
          recipientName: recipientName.trim() || client.getCurrentUser()?.fullName || 'Shopper',
          phone: phone.trim() || '+91-9999999999',
          line1: line1.trim(),
          city: city.trim(),
          state: stateName.trim(),
          postalCode: postalCode.trim(),
          country: 'India',
          latitude: lat,
          longitude: lng,
          isLiveLocation,
          isDefault: addresses.length === 0,
        };
        const saved = await client.addAddress(customAddress);
        addressIdToUse = saved.id;
        setAddresses((prev) => [...prev, saved]);
        setSelectedAddressId(saved.id);
        setUseNewAddress(false);
      }

      const intent = await client.createPaymentIntent(activeOrderIdRef.current);
      const confirmed = await client.checkout(activeOrderIdRef.current, {
        addressId: addressIdToUse,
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
            <h2 id="order-confirmed-heading">Secured Order Confirmed!</h2>
            <p>
              Order ID: <strong>{order.orderId}</strong>
            </p>
            <p>Placed at: {formatLocalDateTime(order.createdAtUtc)}</p>
            <p>Total paid: {formatInr(order.totalInr)}</p>
            {order.shippingAddress ? (
              <p>
                Deliver to: {order.shippingAddress.recipientName}, {order.shippingAddress.line1},{' '}
                {order.shippingAddress.city} - {order.shippingAddress.postalCode}
              </p>
            ) : null}
            {order.payment ? (
              <p className="muted">
                Payment Verified ({order.payment.paymentIntentId})
              </p>
            ) : null}
          </div>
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
          <div>
            <p>Your cart is empty.</p>
            <button type="button" className="btn btn-secondary" onClick={onBackToCart}>
              Return to cart
            </button>
          </div>
        ) : (
          <div className="totals-box">
            <h3>1. Delivery Address</h3>

            {addresses.length > 0 && !useNewAddress ? (
              <div className="field" style={{ marginBottom: '0.75rem' }}>
                <label htmlFor="saved-address">Select saved address</label>
                <select
                  id="saved-address"
                  value={selectedAddressId}
                  onChange={(e) => setSelectedAddressId(e.target.value)}
                >
                  {addresses.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.label}: {a.recipientName}, {a.line1}, {a.city} - {a.postalCode}
                    </option>
                  ))}
                </select>
              </div>
            ) : null}

            <div className="actions" style={{ marginBottom: '1rem' }}>
              <button type="button" className="btn btn-secondary" onClick={handleUseLiveLocation} disabled={locating}>
                {locating ? 'Detecting live location...' : 'Use Live Location (GPS)'}
              </button>
              <button
                type="button"
                className="btn btn-secondary"
                onClick={() => {
                  setUseNewAddress((v) => !v);
                  setIsLiveLocation(false);
                }}
              >
                {useNewAddress ? 'Use Saved Address' : 'Add Custom Address'}
              </button>
            </div>

            {useNewAddress ? (
              <div className="filter-bar">
                <div className="field">
                  <label htmlFor="addr-name">Recipient Name</label>
                  <input id="addr-name" required value={recipientName} onChange={(e) => setRecipientName(e.target.value)} />
                </div>
                <div className="field">
                  <label htmlFor="addr-phone">Phone</label>
                  <input id="addr-phone" required value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="+91-98..." />
                </div>
                <div className="field">
                  <label htmlFor="addr-line1">Address Line 1</label>
                  <input id="addr-line1" required value={line1} onChange={(e) => setLine1(e.target.value)} />
                </div>
                <div className="field">
                  <label htmlFor="addr-city">City</label>
                  <input id="addr-city" required value={city} onChange={(e) => setCity(e.target.value)} />
                </div>
                <div className="field">
                  <label htmlFor="addr-state">State</label>
                  <input id="addr-state" required value={stateName} onChange={(e) => setStateName(e.target.value)} />
                </div>
                <div className="field">
                  <label htmlFor="addr-pin">PIN Code (6 digits)</label>
                  <input id="addr-pin" required maxLength={6} value={postalCode} onChange={(e) => setPostalCode(e.target.value)} />
                </div>
              </div>
            ) : null}

            <h3>2. Order Summary</h3>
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
                className="btn btn-primary"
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
