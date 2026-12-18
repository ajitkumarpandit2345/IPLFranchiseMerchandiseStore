import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { AuditLogDto, FranchiseDto, OrderDto, UserDto } from '../api/types';
import { formatInr, formatLocalDateTime } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';

interface SuperAdminPageProps {
  client: IplStoreApiClient;
  onSelectProduct: (productId: string) => void;
}

export function SuperAdminPage({ client, onSelectProduct }: SuperAdminPageProps) {
  const [tab, setTab] = useState<'franchises' | 'users' | 'orders' | 'audit'>('franchises');
  const [franchises, setFranchises] = useState<FranchiseDto[]>([]);
  const [users, setUsers] = useState<UserDto[]>([]);
  const [orders, setOrders] = useState<OrderDto[]>([]);
  const [audit, setAudit] = useState<AuditLogDto[]>([]);
  const [error, setError] = useState<unknown>(null);
  const [status, setStatus] = useState<string | null>(null);

  // Create franchise
  const [newFranchiseId, setNewFranchiseId] = useState('');
  const [newFranchiseName, setNewFranchiseName] = useState('');

  // Create franchise admin
  const [adminEmail, setAdminEmail] = useState('');
  const [adminName, setAdminName] = useState('');
  const [adminPassword, setAdminPassword] = useState('');
  const [adminTenantId, setAdminTenantId] = useState('mi');

  const loadData = useCallback(async () => {
    setError(null);
    try {
      if (tab === 'franchises') setFranchises(await client.getAdminFranchises());
      else if (tab === 'users') {
        setUsers(await client.getAdminUsers());
        setFranchises(await client.getAdminFranchises());
      } else if (tab === 'orders') setOrders(await client.getAdminOrders());
      else setAudit(await client.getAdminAudit(50));
    } catch (err) {
      setError(err);
    }
  }, [client, tab]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const handleCreateFranchise = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setStatus(null);
    try {
      const created = await client.createFranchise(newFranchiseId, newFranchiseName);
      setStatus(`Franchise '${created.name}' (${created.id}) created.`);
      setNewFranchiseId('');
      setNewFranchiseName('');
      await loadData();
    } catch (err) {
      setError(err);
    }
  };

  const handleCreateFranchiseAdmin = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setStatus(null);
    try {
      const created = await client.createFranchiseAdmin(adminEmail, adminName, adminPassword, adminTenantId);
      setStatus(`FranchiseAdmin '${created.email}' assigned to ${created.tenantId}.`);
      setAdminEmail('');
      setAdminName('');
      setAdminPassword('');
      await loadData();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <section aria-labelledby="superadmin-heading">
      <h2 id="superadmin-heading">Super Admin Console</h2>

      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="muted">Franchises</div>
          <div className="kpi-value">{franchises.length}</div>
        </div>
        <div className="kpi-card">
          <div className="muted">Users & Admins</div>
          <div className="kpi-value">{users.length}</div>
        </div>
        <div className="kpi-card">
          <div className="muted">Platform Orders</div>
          <div className="kpi-value">{orders.length}</div>
        </div>
      </div>

      <div className="nav-links" style={{ marginBottom: '1rem' }}>
        <button type="button" className={tab === 'franchises' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setTab('franchises')}>
          Franchises
        </button>
        <button type="button" className={tab === 'users' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setTab('users')}>
          Users & Admins
        </button>
        <button type="button" className={tab === 'orders' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setTab('orders')}>
          All Orders
        </button>
        <button type="button" className={tab === 'audit' ? 'btn btn-primary' : 'btn btn-secondary'} onClick={() => setTab('audit')}>
          Audit Trail
        </button>
      </div>

      <ErrorBanner error={error} onRetry={loadData} />
      {status ? <p role="status" className="alert alert-success">{status}</p> : null}

      {tab === 'franchises' ? (
        <>
          <form onSubmit={handleCreateFranchise} className="filter-bar">
            <div className="field">
              <label htmlFor="sa-fid">Slug / ID</label>
              <input id="sa-fid" required value={newFranchiseId} onChange={(e) => setNewFranchiseId(e.target.value)} placeholder="e.g. srh" />
            </div>
            <div className="field">
              <label htmlFor="sa-fname">Franchise Name</label>
              <input id="sa-fname" required value={newFranchiseName} onChange={(e) => setNewFranchiseName(e.target.value)} placeholder="e.g. Sunrisers Hyderabad" />
            </div>
            <button type="submit" className="btn btn-primary" style={{ alignSelf: 'flex-end' }}>
              Onboard Franchise
            </button>
          </form>

          <table className="data-table">
            <thead>
              <tr>
                <th>ID</th>
                <th>Name</th>
                <th>Status</th>
                <th>Action</th>
              </tr>
            </thead>
            <tbody>
              {franchises.map((f) => (
                <tr key={f.id}>
                  <td>{f.id}</td>
                  <td>{f.name}</td>
                  <td>{f.isActive ? 'Active' : 'Suspended'}</td>
                  <td>
                    <button
                      type="button"
                      className="btn btn-secondary"
                      onClick={async () => {
                        await client.toggleFranchise(f.id, !f.isActive);
                        await loadData();
                      }}
                    >
                      {f.isActive ? 'Suspend' : 'Activate'}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      ) : null}

      {tab === 'users' ? (
        <>
          <form onSubmit={handleCreateFranchiseAdmin} className="filter-bar">
            <div className="field">
              <label htmlFor="sa-uemail">Admin Email</label>
              <input id="sa-uemail" type="email" required value={adminEmail} onChange={(e) => setAdminEmail(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="sa-uname">Full Name</label>
              <input id="sa-uname" required value={adminName} onChange={(e) => setAdminName(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="sa-upass">Password</label>
              <input id="sa-upass" type="password" minLength={6} required value={adminPassword} onChange={(e) => setAdminPassword(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="sa-utenant">Franchise</label>
              <select id="sa-utenant" value={adminTenantId} onChange={(e) => setAdminTenantId(e.target.value)}>
                {franchises.map((f) => (
                  <option key={f.id} value={f.id}>
                    {f.name} ({f.id})
                  </option>
                ))}
              </select>
            </div>
            <button type="submit" className="btn btn-primary" style={{ alignSelf: 'flex-end' }}>
              Create Franchise Admin
            </button>
          </form>

          <table className="data-table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Email</th>
                <th>Role</th>
                <th>Franchise</th>
                <th>Status</th>
                <th>Action</th>
              </tr>
            </thead>
            <tbody>
              {users.map((u) => (
                <tr key={u.id}>
                  <td>{u.fullName}</td>
                  <td>{u.email}</td>
                  <td>{u.role}</td>
                  <td>{u.tenantId ?? '-'}</td>
                  <td>
                    <span className={u.isActive ? 'badge badge-success' : 'badge'}>
                      {u.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                  <td>
                    {u.role === 'Shopper' ? (
                      <button
                        type="button"
                        className="btn btn-secondary"
                        onClick={async () => {
                          setError(null);
                          setStatus(null);
                          try {
                            const updated = await client.updateUserStatus(u.id, !u.isActive);
                            setUsers((prev) => prev.map((x) => (x.id === updated.id ? updated : x)));
                            setStatus(
                              `${updated.fullName} marked ${updated.isActive ? 'Active' : 'Inactive'}.`
                            );
                          } catch (err) {
                            setError(err);
                          }
                        }}
                      >
                        {u.isActive ? 'Mark Inactive' : 'Mark Active'}
                      </button>
                    ) : (
                      <span className="muted">-</span>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      ) : null}

      {tab === 'orders' ? (
        <div className="order-list">
          {orders.length === 0 ? (
            <div className="card">
              <p>No orders placed yet.</p>
            </div>
          ) : (
            orders.map((o) => (
              <article key={o.orderId} className="card">
                <div className="card-header">
                  <div>
                    <strong>Order #{o.orderId}</strong>{' '}
                    <span className="badge">Shopper: {o.userId}</span>{' '}
                    <span className="badge badge-success">{o.status}</span>
                  </div>
                  <span className="muted">{formatLocalDateTime(o.createdAtUtc)}</span>
                </div>

                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Ordered Item</th>
                      <th>Franchise</th>
                      <th>Product ID</th>
                      <th>Unit Price</th>
                      <th>Qty</th>
                      <th>Line Total</th>
                    </tr>
                  </thead>
                  <tbody>
                    {o.lines.map((l) => (
                      <tr key={l.productId}>
                        <td>
                          <button type="button" className="link-btn" onClick={() => onSelectProduct(l.productId)}>
                            {l.productName}
                          </button>
                        </td>
                        <td>{l.tenantId ? l.tenantId.toUpperCase() : '-'}</td>
                        <td className="muted">{l.productId}</td>
                        <td>{formatInr(l.unitPriceInr)}</td>
                        <td>{l.quantity}</td>
                        <td>{formatInr(l.lineTotalInr)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>

                <div className="card-header" style={{ marginBottom: 0 }}>
                  <div className="muted">
                    {o.shippingAddress ? (
                      <div>
                        <strong>Deliver to:</strong> {o.shippingAddress.recipientName} ({o.shippingAddress.phone}),{' '}
                        {o.shippingAddress.line1}, {o.shippingAddress.city}, {o.shippingAddress.state} - {o.shippingAddress.postalCode}
                      </div>
                    ) : null}
                    {o.payment ? (
                      <div>
                        <strong>Payment:</strong> {o.payment.status} ({o.payment.paymentIntentId})
                      </div>
                    ) : null}
                  </div>
                  <div className="total">Order Total: {formatInr(o.totalInr)}</div>
                </div>
              </article>
            ))
          )}
        </div>
      ) : null}

      {tab === 'audit' ? (
        <table className="data-table">
          <thead>
            <tr>
              <th>Time</th>
              <th>Entity</th>
              <th>Actor</th>
              <th>Change</th>
              <th>Reason</th>
            </tr>
          </thead>
          <tbody>
            {audit.map((a) => (
              <tr key={a.id}>
                <td>{formatLocalDateTime(a.timestampUtc)}</td>
                <td>{a.entityId}</td>
                <td>{a.actor}</td>
                <td>
                  {a.field}: {a.oldValue} → {a.newValue}
                </td>
                <td>{a.reason}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : null}
    </section>
  );
}
