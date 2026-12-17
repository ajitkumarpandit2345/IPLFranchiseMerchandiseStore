import { useCallback, useEffect, useState } from 'react';
import { apiClient, IplStoreApiClient } from './api/client';
import type { UserDto } from './api/types';
import { ProductListPage } from './pages/ProductListPage';
import { ProductDetailPage } from './pages/ProductDetailPage';
import { CartPage } from './pages/CartPage';
import { CheckoutPage } from './pages/CheckoutPage';
import { OrderHistoryPage } from './pages/OrderHistoryPage';
import { AuthPage } from './pages/AuthPage';
import { FranchisePortalPage } from './pages/FranchisePortalPage';
import { SuperAdminPage } from './pages/SuperAdminPage';
import { ProfilePage } from './pages/ProfilePage';

type View =
  | { name: 'catalogue' }
  | { name: 'detail'; productId: string }
  | { name: 'cart' }
  | { name: 'checkout' }
  | { name: 'orders' }
  | { name: 'profile' }
  | { name: 'shoppers' }
  | { name: 'auth' }
  | { name: 'franchise' }
  | { name: 'superadmin' };

function PowerIcon() {
  return (
    <svg
      width="16"
      height="16"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2.3"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      <path d="M12 2v10" />
      <path d="M18.36 6.64a9 9 0 1 1-12.73 0" />
    </svg>
  );
}

interface AppProps {
  client?: IplStoreApiClient;
}

export function App({ client = apiClient }: AppProps) {
  const [view, setView] = useState<View>({ name: 'catalogue' });
  const [searchQuery, setSearchQuery] = useState('');
  const [currentUser, setCurrentUser] = useState<UserDto | null>(() => client.getCurrentUser());
  const [cartCount, setCartCount] = useState<number>(0);
  const [profileMenuOpen, setProfileMenuOpen] = useState(false);

  const isOperator = currentUser?.role === 'FranchiseAdmin' || currentUser?.role === 'SuperAdmin';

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
  }, [refreshCartCount, currentUser]);

  const handleAuthenticated = (user: UserDto) => {
    setCurrentUser(user);
    void refreshCartCount();
    if (user.role === 'FranchiseAdmin') {
      setView({ name: 'franchise' });
    } else if (user.role === 'SuperAdmin') {
      setView({ name: 'superadmin' });
    } else {
      setView({ name: 'catalogue' });
    }
  };

  const handleLogout = () => {
    client.logout();
    setCurrentUser(null);
    setProfileMenuOpen(false);
    setView({ name: 'catalogue' });
  };

  return (
    <div className="app-shell">
      <header className="app-header">
        <div className="header-inner">
          <div className="brand">
            <h1>IPL Frenz Store</h1>
            <span className="brand-sub">Official Franchise Merchandise</span>
          </div>

          <form
            className="header-search"
            onSubmit={(e) => {
              e.preventDefault();
              setView({ name: 'catalogue' });
            }}
          >
            <label htmlFor="header-search-input" className="sr-only">
              Search merchandise
            </label>
            <input
              id="header-search-input"
              type="search"
              value={searchQuery}
              onChange={(e) => {
                setSearchQuery(e.target.value);
                if (view.name !== 'catalogue') setView({ name: 'catalogue' });
              }}
              placeholder="Search for IPL jerseys, caps, flags, signed photos..."
            />
            <button type="submit">Search</button>
          </form>

          <nav aria-label="Primary navigation" className="nav-links">
            <button
              type="button"
              className={view.name === 'catalogue' || view.name === 'detail' ? 'nav-btn active' : 'nav-btn'}
              onClick={() => setView({ name: 'catalogue' })}
            >
              Catalogue
            </button>
            {!isOperator ? (
              <button
                type="button"
                className={view.name === 'cart' ? 'nav-btn active' : 'nav-btn'}
                onClick={() => setView({ name: 'cart' })}
              >
                Cart ({cartCount})
              </button>
            ) : null}
            {currentUser ? (
              <div
                className="profile-menu-wrapper"
                onMouseEnter={() => setProfileMenuOpen(true)}
                onMouseLeave={() => setProfileMenuOpen(false)}
              >
                <button
                  type="button"
                  className={
                    view.name === 'profile' ||
                    view.name === 'shoppers' ||
                    view.name === 'orders' ||
                    view.name === 'franchise' ||
                    view.name === 'superadmin'
                      ? 'nav-btn active'
                      : 'nav-btn'
                  }
                  aria-haspopup="menu"
                  aria-expanded={profileMenuOpen}
                  onClick={() => setProfileMenuOpen(true)}
                >
                  Profile
                </button>
                {profileMenuOpen ? (
                  <div className="profile-dropdown" role="menu" aria-label="Profile menu">
                    <div className="profile-dropdown-header">
                      {currentUser.fullName} ({currentUser.role})
                    </div>
                    <button
                      type="button"
                      role="menuitem"
                      className="profile-dropdown-item"
                      onClick={() => {
                        setProfileMenuOpen(false);
                        setView({ name: 'profile' });
                      }}
                    >
                      My Details
                    </button>
                    {currentUser.role === 'Shopper' ? (
                      <>
                        <button
                          type="button"
                          role="menuitem"
                          className="profile-dropdown-item"
                          onClick={() => {
                            setProfileMenuOpen(false);
                            setView({ name: 'orders' });
                          }}
                        >
                          My Orders
                        </button>
                        <button
                          type="button"
                          role="menuitem"
                          className="profile-dropdown-item"
                          onClick={() => {
                            setProfileMenuOpen(false);
                            setView({ name: 'cart' });
                          }}
                        >
                          My Cart
                        </button>
                      </>
                    ) : null}
                    {currentUser.role === 'FranchiseAdmin' || currentUser.role === 'SuperAdmin' ? (
                      <button
                        type="button"
                        role="menuitem"
                        className="profile-dropdown-item"
                        onClick={() => {
                          setProfileMenuOpen(false);
                          setView({ name: 'franchise' });
                        }}
                      >
                        Franchise Portal
                      </button>
                    ) : null}
                    {currentUser.role === 'SuperAdmin' ? (
                      <>
                        <button
                          type="button"
                          role="menuitem"
                          className="profile-dropdown-item"
                          onClick={() => {
                            setProfileMenuOpen(false);
                            setView({ name: 'superadmin' });
                          }}
                        >
                          Super Admin
                        </button>
                        <button
                          type="button"
                          role="menuitem"
                          className="profile-dropdown-item"
                          onClick={() => {
                            setProfileMenuOpen(false);
                            setView({ name: 'profile' });
                          }}
                        >
                          Platform Super User
                        </button>
                        <button
                          type="button"
                          role="menuitem"
                          className="profile-dropdown-item"
                          onClick={() => {
                            setProfileMenuOpen(false);
                            setView({ name: 'shoppers' });
                          }}
                        >
                          Registered Shoppers
                        </button>
                      </>
                    ) : null}
                    <button
                      type="button"
                      role="menuitem"
                      className="profile-dropdown-item"
                      title="Logout"
                      aria-label="Logout"
                      onClick={handleLogout}
                    >
                      <PowerIcon />
                    </button>
                  </div>
                ) : null}
              </div>
            ) : null}
          </nav>

          <div className="user-switcher">
            {currentUser ? (
              <>
                <button
                  type="button"
                  className="nav-btn"
                  onClick={() => setView({ name: 'profile' })}
                  title="View Profile"
                >
                  {currentUser.fullName}
                </button>
                <button
                  type="button"
                  className="btn-logout-icon"
                  onClick={handleLogout}
                  title="Logout"
                  aria-label="Logout"
                >
                  <PowerIcon />
                </button>
              </>
            ) : (
              <button
                type="button"
                className="btn btn-gold"
                onClick={() => setView({ name: 'auth' })}
              >
                Login / Sign Up
              </button>
            )}
          </div>
        </div>
      </header>

      <main className="app-main">
        {view.name === 'catalogue' ? (
          <ProductListPage
            client={client}
            searchQuery={searchQuery}
            onSearchQueryChange={setSearchQuery}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
          />
        ) : null}

        {view.name === 'detail' ? (
          <ProductDetailPage
            client={client}
            productId={view.productId}
            currentUser={currentUser}
            onBack={() => setView({ name: 'catalogue' })}
            onGoToCart={() => setView({ name: 'cart' })}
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
            onAuthenticated={(u) => {
              setCurrentUser(u);
              void refreshCartCount();
            }}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
            onBackToCart={() => setView({ name: 'cart' })}
          />
        ) : null}

        {view.name === 'orders' ? (
          <OrderHistoryPage
            client={client}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
          />
        ) : null}
        {view.name === 'profile' ? <ProfilePage client={client} section="details" /> : null}
        {view.name === 'shoppers' ? <ProfilePage client={client} section="shoppers" /> : null}
        {view.name === 'auth' ? <AuthPage client={client} onAuthenticated={handleAuthenticated} /> : null}
        {view.name === 'franchise' ? (
          <FranchisePortalPage
            client={client}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
          />
        ) : null}
        {view.name === 'superadmin' ? (
          <SuperAdminPage
            client={client}
            onSelectProduct={(productId) => setView({ name: 'detail', productId })}
          />
        ) : null}
      </main>
    </div>
  );
}

export default App;
