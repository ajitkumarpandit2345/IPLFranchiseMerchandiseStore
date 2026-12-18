import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { UserDto } from '../api/types';
import { AddressBook } from '../components/AddressBook';
import { ErrorBanner } from '../components/ErrorBanner';

interface ProfilePageProps {
  client: IplStoreApiClient;
  section?: 'details' | 'shoppers';
}

export function ProfilePage({ client, section = 'details' }: ProfilePageProps) {
  const [user, setUser] = useState<UserDto | null>(() => client.getCurrentUser());
  const [shoppers, setShoppers] = useState<UserDto[]>([]);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  const loadShoppers = useCallback(async (role?: string) => {
    if (role !== 'SuperAdmin') return;
    try {
      const allUsers = await client.getAdminUsers();
      setShoppers(allUsers.filter((u) => u.role === 'Shopper'));
    } catch (err) {
      setError(err);
    }
  }, [client]);

  useEffect(() => {
    let active = true;
    client
      .getMe()
      .then((u) => {
        if (!active) return;
        setUser(u);
        void loadShoppers(u.role);
      })
      .catch((err) => {
        if (active) setError(err);
      });
    return () => {
      active = false;
    };
  }, [client, loadShoppers]);

  const isOperator = user?.role === 'FranchiseAdmin' || user?.role === 'SuperAdmin';

  return (
    <section aria-labelledby="profile-heading">
      <h2 id="profile-heading">{section === 'shoppers' ? 'Registered Shoppers' : 'My Profile'}</h2>
      <ErrorBanner error={error} />

      {section === 'details' && user ? (
        <div className="card" style={{ marginBottom: '1.25rem' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: '1rem', marginBottom: '1rem' }}>
            <span className="profile-avatar" aria-hidden="true">
              {user.fullName
                .split(' ')
                .filter(Boolean)
                .slice(0, 2)
                .map((p) => p[0]?.toUpperCase() ?? '')
                .join('')}
            </span>
            <div>
              <h3 style={{ margin: 0 }}>Account Details</h3>
              <span className="muted">{user.role} Account</span>
            </div>
          </div>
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

      {section === 'details' && !isOperator ? (
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Saved Delivery Addresses</h3>
          <AddressBook client={client} />
        </div>
      ) : null}

      {section === 'shoppers' && user?.role === 'SuperAdmin' ? (
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Registered Shoppers</h3>
          {statusMessage ? (
            <p role="status" className="alert alert-success">
              {statusMessage}
            </p>
          ) : null}
          {shoppers.length === 0 ? (
            <p className="muted">No registered shoppers found.</p>
          ) : (
            <div className="table-scroll">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Email</th>
                    <th>Status</th>
                    <th>Action</th>
                  </tr>
                </thead>
                <tbody>
                  {shoppers.map((s) => (
                    <tr key={s.id}>
                      <td>{s.fullName}</td>
                      <td>{s.email}</td>
                      <td>
                        <span className={s.isActive ? 'badge badge-success' : 'badge'}>
                          {s.isActive ? 'Active' : 'Inactive'}
                        </span>
                      </td>
                      <td>
                        <button
                          type="button"
                          className="btn btn-secondary"
                          onClick={async () => {
                            setError(null);
                            setStatusMessage(null);
                            try {
                              const updated = await client.updateUserStatus(s.id, !s.isActive);
                              setShoppers((prev) => prev.map((x) => (x.id === updated.id ? updated : x)));
                              setStatusMessage(
                                `${updated.fullName} marked ${updated.isActive ? 'Active' : 'Inactive'}.`
                              );
                            } catch (err) {
                              setError(err);
                            }
                          }}
                        >
                          {s.isActive ? 'Mark Inactive' : 'Mark Active'}
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      ) : null}
    </section>
  );
}
