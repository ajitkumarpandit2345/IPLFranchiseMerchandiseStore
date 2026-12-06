import { useCallback, useEffect, useState } from 'react';
import { apiClient, IplStoreApiClient } from './api/client';
import { ProductListPage } from './pages/ProductListPage';
import { ProductDetailPage } from './pages/ProductDetailPage';
import { CartPage } from './pages/CartPage';
import { CheckoutPage } from './pages/CheckoutPage';
import { OrderHistoryPage } from './pages/OrderHistoryPage';

type View =
  | { name: 'catalogue' }
  | { name: 'detail'; productId: string }
  | { name: 'cart' }
  | { name: 'checkout' }
  | { name: 'orders' };

interface AppProps {
  client?: IplStoreApiClient;
}

export function App({ client = apiClient }: AppProps) {
  const [view, setView] = useState<View>({ name: 'catalogue' });
  const [userId, setUserId] = useState<string>(() => client.getUserId());
  const [cartCount, setCartCount] = useState<number>(0);

  const refreshCartCount = useCallback(async () => {
    try {
      const cart = await client.getCart();
      setCartCount(cart.items.reduce((sum, item) => sum + item.quantity, 0));
    } catch {
      // Ignore background count refresh failure
    }
  }, [client]);

  useEffect(() => {
    void refreshCartCount();
  }, [refreshCartCount, userId]);

  const handleUserChange = (newUser: string) => {
    client.setUserId(newUser);
    setUserId(newUser);
    setView({ name: 'catalogue' });
  };

  return (
    <div className="app-shell">
      <header className="app-header">
        <div className="brand">
          <h1>IPL Franchise Merchandise Store</h1>
        </div>

        <nav aria-label="Primary navigation" className="nav-links">
          <button
            type="button"
            className={view.name === 'catalogue' || view.name === 'detail' ? 'nav-btn active' : 'nav-btn'}
            onClick={() => setView({ name: 'catalogue' })}
          >
            Catalogue
          </button>
          <button
            type="button"
            className={view.name === 'cart' ? 'nav-btn active' : 'nav-btn'}
            onClick={() => setView({ name: 'cart' })}
          >
            Cart ({cartCount})
          </button>
          <button
            type="button"
            className={view.name === 'orders' ? 'nav-btn active' : 'nav-btn'}
            onClick={() => setView({ name: 'orders' })}
          >
            Orders
          </button>
        </nav>

        <div className="user-switcher">
          <label htmlFor="active-shopper">Shopper</label>
          <select
            id="active-shopper"
            value={userId}
            onChange={(e) => handleUserChange(e.target.value)}
          >
            <option value="asha">Asha</option>
            <option value="ravi">Ravi</option>
          </select>
        </div>
      </header>

      <main className="app-main">
        {view.name === 'catalogue' ? (
          <ProductListPage
            client={client}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
          />
        ) : null}

        {view.name === 'detail' ? (
          <ProductDetailPage
            client={client}
            productId={view.productId}
            onBack={() => setView({ name: 'catalogue' })}
            onCartUpdated={() => void refreshCartCount()}
          />
        ) : null}

        {view.name === 'cart' ? (
          <CartPage
            client={client}
            onProceedToCheckout={() => setView({ name: 'checkout' })}
            onCartChanged={() => void refreshCartCount()}
          />
        ) : null}

        {view.name === 'checkout' ? (
          <CheckoutPage
            client={client}
            onOrderConfirmed={() => void refreshCartCount()}
            onBackToCart={() => setView({ name: 'cart' })}
          />
        ) : null}

        {view.name === 'orders' ? <OrderHistoryPage client={client} /> : null}
      </main>
    </div>
  );
}

export default App;
