import { useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { UserDto } from '../api/types';
import { ErrorBanner } from '../components/ErrorBanner';

interface AuthPageProps {
  client: IplStoreApiClient;
  onAuthenticated: (user: UserDto) => void;
  title?: string;
}

export function AuthPage({ client, onAuthenticated, title = 'Account Access' }: AuthPageProps) {
  const [mode, setMode] = useState<'login' | 'signup'>('login');
  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (submitting) return;
    setSubmitting(true);
    setError(null);
    try {
      const auth =
        mode === 'login'
          ? await client.login(email, password)
          : await client.signUp(email, fullName, password);
      onAuthenticated(auth.user);
    } catch (err) {
      setError(err);
    } finally {
      setSubmitting(false);
    }
  };

  const quickFill = (demoEmail: string, demoPassword: string) => {
    setMode('login');
    setEmail(demoEmail);
    setPassword(demoPassword);
  };

  return (
    <section aria-labelledby="auth-heading" className="auth-card">
      <h2 id="auth-heading" style={{ marginTop: 0 }}>{title}</h2>
      <p className="muted">
        Login or sign up to complete your order. Any items in your guest cart will be merged automatically.
      </p>

      <div className="segmented-tabs">
        <button
          type="button"
          className={mode === 'login' ? 'segmented-tab active' : 'segmented-tab'}
          onClick={() => {
            setMode('login');
            setError(null);
          }}
        >
          Login
        </button>
        <button
          type="button"
          className={mode === 'signup' ? 'segmented-tab active' : 'segmented-tab'}
          onClick={() => {
            setMode('signup');
            setError(null);
          }}
        >
          Sign Up
        </button>
      </div>

      <ErrorBanner error={error} />

      <form onSubmit={handleSubmit} className="filter-bar" style={{ flexDirection: 'column', alignItems: 'stretch' }}>
        {mode === 'signup' ? (
          <div className="field">
            <label htmlFor="auth-fullname">Full name</label>
            <input
              id="auth-fullname"
              type="text"
              required
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              placeholder="e.g. Virat Sharma"
            />
          </div>
        ) : null}

        <div className="field">
          <label htmlFor="auth-email">Email</label>
          <input
            id="auth-email"
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            placeholder="you@example.com"
          />
        </div>

        <div className="field">
          <label htmlFor="auth-password">Password</label>
          <input
            id="auth-password"
            type="password"
            required
            minLength={6}
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder="Minimum 6 characters"
          />
        </div>

        <button type="submit" className="btn btn-primary" disabled={submitting}>
          {submitting ? 'Please wait...' : mode === 'login' ? 'Login' : 'Create Account'}
        </button>
      </form>

      <div className="muted" style={{ marginTop: '1rem' }}>
        <strong>Demo accounts:</strong>{' '}
        <button type="button" className="btn btn-secondary" onClick={() => quickFill('ajit.pandit@iplstore.in', 'Shopper@123')}>
          Shopper (Ajit Pandit)
        </button>{' '}
        <button type="button" className="btn btn-secondary" onClick={() => quickFill('keshav.pandit@iplstore.in', 'Shopper@123')}>
          Shopper (Keshav Pandit)
        </button>{' '}
        <button type="button" className="btn btn-secondary" onClick={() => quickFill('mi.admin@iplstore.in', 'Franchise@123')}>
          MI Franchisee
        </button>{' '}
        <button type="button" className="btn btn-secondary" onClick={() => quickFill('csk.admin@iplstore.in', 'Franchise@123')}>
          CSK Franchisee
        </button>{' '}
        <button type="button" className="btn btn-secondary" onClick={() => quickFill('superadmin@iplstore.in', 'Super@123')}>
          Super Admin
        </button>
      </div>
    </section>
  );
}
