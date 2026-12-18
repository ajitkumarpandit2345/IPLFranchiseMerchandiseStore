import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { OrderDto, ProductDto, ProductType, ShippingStatus } from '../api/types';
import { formatInr, formatLocalDateTime } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';
import { SHIPPING_STEPS, ShippingTracker } from '../components/ShippingTracker';

interface FranchisePortalPageProps {
  client: IplStoreApiClient;
  onSelectProduct: (productId: string) => void;
}

const PRODUCT_TYPES: ProductType[] = ['Jersey', 'Cap', 'Flag', 'SignedPhotograph', 'Other'];

export function FranchisePortalPage({ client, onSelectProduct }: FranchisePortalPageProps) {
  const currentUser = client.getCurrentUser();
  const isSuperAdmin = currentUser?.role === 'SuperAdmin';

  const [selectedTenantId, setSelectedTenantId] = useState<string>(currentUser?.tenantId ?? 'mi');
  const [tab, setTab] = useState<'products' | 'orders'>('products');
  const [products, setProducts] = useState<ProductDto[]>([]);
  const [orders, setOrders] = useState<OrderDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);

  // Add product form
  const [name, setName] = useState('');
  const [type, setType] = useState<ProductType>('Jersey');
  const [description, setDescription] = useState('');
  const [priceInr, setPriceInr] = useState('999.00');
  const [stockQuantity, setStockQuantity] = useState('25');

  // Inline edit state
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editPrice, setEditPrice] = useState('');
  const [editStock, setEditStock] = useState('');
  const [editETag, setEditETag] = useState('');

  // Shipping status update drafts
  const [shippingDrafts, setShippingDrafts] = useState<Record<string, ShippingStatus>>({});

  const loadData = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const tenantArg = isSuperAdmin ? selectedTenantId : undefined;
      if (tab === 'products') {
        setProducts(await client.getFranchiseProducts(tenantArg));
      } else {
        setOrders(await client.getFranchiseOrders(tenantArg));
      }
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, isSuperAdmin, selectedTenantId, tab]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setStatusMessage(null);
    try {
      const created = await client.createFranchiseProduct({
        name,
        type,
        description,
        priceInr: Number(priceInr),
        stockQuantity: Number(stockQuantity),
        tenantId: isSuperAdmin ? selectedTenantId : undefined,
      });
      setStatusMessage(`Created '${created.name}' (${formatInr(created.priceInr)}).`);
      setName('');
      setDescription('');
      await loadData();
    } catch (err) {
      setError(err);
    }
  };

  const handleSaveEdit = async (productId: string) => {
    setError(null);
    setStatusMessage(null);
    try {
      const updated = await client.updateFranchiseProduct(
        productId,
        {
          priceInr: Number(editPrice),
          stockQuantity: Number(editStock),
          reason: 'franchise_portal_edit',
        },
        editETag
      );
      setStatusMessage(`Updated '${updated.name}'.`);
      setEditingId(null);
      await loadData();
    } catch (err) {
      setError(err);
    }
  };

  const handleDelete = async (product: ProductDto) => {
    setError(null);
    setStatusMessage(null);
    try {
      await client.deleteFranchiseProduct(product.id);
      setStatusMessage(`Removed '${product.name}' from storefront.`);
      await loadData();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <section aria-labelledby="franchise-heading">
      <div className="card-header">
        <h2 id="franchise-heading">
          Franchisee Portal {currentUser?.tenantId ? `(${currentUser.tenantId.toUpperCase()})` : ''}
        </h2>
        {isSuperAdmin ? (
          <div className="field">
            <label htmlFor="franchise-select">Manage Franchise</label>
            <select
              id="franchise-select"
              value={selectedTenantId}
              onChange={(e) => setSelectedTenantId(e.target.value)}
            >
              <option value="csk">Chennai Super Kings (csk)</option>
              <option value="dc">Delhi Capitals (dc)</option>
              <option value="gt">Gujarat Titans (gt)</option>
              <option value="kkr">Kolkata Knight Riders (kkr)</option>
              <option value="lsg">Lucknow Super Giants (lsg)</option>
              <option value="mi">Mumbai Indians (mi)</option>
              <option value="pbks">Punjab Kings (pbks)</option>
              <option value="rr">Rajasthan Royals (rr)</option>
              <option value="rcb">Royal Challengers Bengaluru (rcb)</option>
              <option value="srh">Sunrisers Hyderabad (srh)</option>
            </select>
          </div>
        ) : null}
      </div>

      <div className="kpi-grid">
        <div className="kpi-card">
          <div className="muted">Listed Products</div>
          <div className="kpi-value">{products.length}</div>
        </div>
        <div className="kpi-card">
          <div className="muted">Low / Out of Stock</div>
          <div className="kpi-value">{products.filter((p) => p.stockQuantity <= 5).length}</div>
        </div>
        <div className="kpi-card">
          <div className="muted">Franchise Orders</div>
          <div className="kpi-value">{orders.length}</div>
        </div>
      </div>

      <div className="nav-links" style={{ marginBottom: '1rem' }}>
        <button
          type="button"
          className={tab === 'products' ? 'btn btn-primary' : 'btn btn-secondary'}
          onClick={() => setTab('products')}
        >
          My Products
        </button>
        <button
          type="button"
          className={tab === 'orders' ? 'btn btn-primary' : 'btn btn-secondary'}
          onClick={() => setTab('orders')}
        >
          Franchise Orders
        </button>
      </div>

      <ErrorBanner error={error} onRetry={loadData} />

      {statusMessage ? (
        <p role="status" className="alert alert-success">
          {statusMessage}
        </p>
      ) : null}

      {tab === 'products' ? (
        <>
          <form onSubmit={handleCreate} className="filter-bar">
            <div className="field">
              <label htmlFor="fp-name">Product Name</label>
              <input id="fp-name" required value={name} onChange={(e) => setName(e.target.value)} placeholder="e.g. MI Training Tee" />
            </div>
            <div className="field">
              <label htmlFor="fp-type">Type</label>
              <select id="fp-type" value={type} onChange={(e) => setType(e.target.value as ProductType)}>
                {PRODUCT_TYPES.map((t) => (
                  <option key={t} value={t}>
                    {t}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="fp-price">Price (₹)</label>
              <input id="fp-price" type="number" step="0.01" min="1" required value={priceInr} onChange={(e) => setPriceInr(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="fp-stock">Stock</label>
              <input id="fp-stock" type="number" min="0" required value={stockQuantity} onChange={(e) => setStockQuantity(e.target.value)} />
            </div>
            <div className="field">
              <label htmlFor="fp-desc">Description</label>
              <input id="fp-desc" value={description} onChange={(e) => setDescription(e.target.value)} placeholder="Short description" />
            </div>
            <button type="submit" className="btn btn-primary" style={{ alignSelf: 'flex-end' }}>
              Add Product
            </button>
          </form>

          {loading ? <p role="status">Loading franchise products...</p> : null}

          <table className="data-table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Type</th>
                <th>Price</th>
                <th>Stock</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {products.map((p) => (
                <tr key={p.id}>
                  <td>{p.name}</td>
                  <td>{p.type}</td>
                  <td>
                    {editingId === p.id ? (
                      <input type="number" step="0.01" value={editPrice} onChange={(e) => setEditPrice(e.target.value)} aria-label="Edit price" />
                    ) : (
                      formatInr(p.priceInr)
                    )}
                  </td>
                  <td>
                    {editingId === p.id ? (
                      <input type="number" min="0" value={editStock} onChange={(e) => setEditStock(e.target.value)} aria-label="Edit stock" />
                    ) : (
                      p.stockQuantity
                    )}
                  </td>
                  <td>
                    {editingId === p.id ? (
                      <>
                        <button type="button" className="btn btn-primary" onClick={() => handleSaveEdit(p.id)}>
                          Save
                        </button>{' '}
                        <button type="button" className="btn btn-secondary" onClick={() => setEditingId(null)}>
                          Cancel
                        </button>
                      </>
                    ) : (
                      <>
                        <button
                          type="button"
                          className="btn btn-secondary"
                          onClick={() => {
                            setEditingId(p.id);
                            setEditPrice(String(p.priceInr));
                            setEditStock(String(p.stockQuantity));
                            setEditETag(p.eTag);
                          }}
                        >
                          Edit
                        </button>{' '}
                        <button type="button" className="btn btn-secondary" onClick={() => handleDelete(p)}>
                          Delete
                        </button>
                      </>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      ) : (
        <div className="order-list">
          {orders.length === 0 ? (
            <div className="card">
              <p>No orders for this franchise yet.</p>
            </div>
          ) : (
            orders.map((o) => {
              const franchiseSubtotal = o.lines.reduce((sum, l) => sum + l.lineTotalInr, 0);
              return (
                <article key={o.orderId} className="card">
                  <div className="card-header">
                    <div>
                      <strong>Order #{o.orderId}</strong>{' '}
                      <span className="badge badge-success">{o.status}</span>
                    </div>
                    <span className="muted">{formatLocalDateTime(o.createdAtUtc)}</span>
                  </div>

                  <ShippingTracker status={o.shippingStatus} history={o.trackingHistory} />

                  <div className="inline-form" style={{ marginTop: '0.5rem', marginBottom: '0.75rem' }}>
                    <div className="field">
                      <label htmlFor={`ship-${o.orderId}`}>Shipping Status</label>
                      <select
                        id={`ship-${o.orderId}`}
                        value={shippingDrafts[o.orderId] ?? o.shippingStatus ?? 'OrderPlaced'}
                        onChange={(e) =>
                          setShippingDrafts((prev) => ({
                            ...prev,
                            [o.orderId]: e.target.value as ShippingStatus,
                          }))
                        }
                      >
                        {SHIPPING_STEPS.map((s) => (
                          <option key={s.value} value={s.value}>
                            {s.label}
                          </option>
                        ))}
                      </select>
                    </div>
                    <button
                      type="button"
                      className="btn btn-primary"
                      onClick={async () => {
                        setError(null);
                        setStatusMessage(null);
                        const nextStatus = shippingDrafts[o.orderId] ?? o.shippingStatus ?? 'OrderPlaced';
                        try {
                          const updated = await client.updateOrderShippingStatus(o.orderId, nextStatus);
                          setOrders((prev) => prev.map((x) => (x.orderId === updated.orderId ? updated : x)));
                          setStatusMessage(`Order #${o.orderId} shipping updated to ${nextStatus}.`);
                        } catch (err) {
                          setError(err);
                        }
                      }}
                    >
                      Update Shipping
                    </button>
                  </div>

                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Ordered Item</th>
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
                          <strong>Customer & Address:</strong> {o.shippingAddress.recipientName} ({o.shippingAddress.phone}),{' '}
                          {o.shippingAddress.line1}, {o.shippingAddress.city}, {o.shippingAddress.state} - {o.shippingAddress.postalCode}
                        </div>
                      ) : null}
                      {o.payment ? (
                        <div>
                          <strong>Payment:</strong> {o.payment.status} ({o.payment.paymentIntentId})
                        </div>
                      ) : null}
                    </div>
                    <div className="total">Franchise Subtotal: {formatInr(franchiseSubtotal)}</div>
                  </div>
                </article>
              );
            })
          )}
        </div>
      )}
    </section>
  );
}
