import { useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { UserDto } from '../api/types';
import { AddressBook } from '../components/AddressBook';
import { ErrorBanner } from '../components/ErrorBanner';

interface ProfilePageProps {
  client: IplStoreApiClient;
}

export function ProfilePage({ client }: ProfilePageProps) {
  const [user, setUser] = useState<UserDto | null>(() => client.getCurrentUser());
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    let active = true;
    client
      .getMe()
      .then((u) => {
        if (active) setUser(u);
      })
      .catch((err) => {
        if (active) setError(err);
      });
    return () => {
      active = false;
    };
  }, [client]);

  return (
    <section aria-labelledby="profile-heading">
      <h2 id="profile-heading">My Profile</h2>
      <ErrorBanner error={error} />

      {user ? (
        <div className="card" style={{ marginBottom: '1.25rem' }}>
          <h3 style={{ marginTop: 0 }}>Account Details</h3>
          <div className="profile-grid">
            <div>
              <div className="muted">Full Name</div>
              <strong>{user.fullName}</strong>
            </div>
            <div>
              <div className="muted">Email</div>
              <strong>{user.email}</strong>
            </div>
            <div>
              <div className="muted">Role</div>
              <span className="badge">{user.role}</span>
            </div>
            {user.tenantId ? (
              <div>
                <div className="muted">Assigned Franchise</div>
                <span className="badge badge-limited">{user.tenantId.toUpperCase()}</span>
              </div>
            ) : null}
            <div>
              <div className="muted">Account Status</div>
              <span className="badge badge-success">{user.isActive ? 'Active' : 'Suspended'}</span>
            </div>
          </div>
        </div>
      ) : null}

      <div className="card">
        <h3 style={{ marginTop: 0 }}>Saved Delivery Addresses</h3>
        <AddressBook client={client} />
      </div>
    </section>
  );
}
