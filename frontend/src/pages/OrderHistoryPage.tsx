import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { OrderDto, PagedResult } from '../api/types';
import { formatInr, formatLocalDateTime } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';
import { ShippingTracker } from '../components/ShippingTracker';

interface OrderHistoryPageProps {
  client: IplStoreApiClient;
  onSelectProduct: (productId: string) => void;
}

export function OrderHistoryPage({ client, onSelectProduct }: OrderHistoryPageProps) {
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [tokenStack, setTokenStack] = useState<(string | null)[]>([null]);
  const [pageIndex, setPageIndex] = useState(0);
  const [data, setData] = useState<PagedResult<OrderDto> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const currentToken = tokenStack[pageIndex] ?? null;

  const loadOrders = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const fromIso = fromDate ? new Date(`${fromDate}T00:00:00`).toISOString() : undefined;
      const toIso = toDate ? new Date(`${toDate}T23:59:59.999`).toISOString() : undefined;

      const result = await client.getOrders({
        from: fromIso,
        to: toIso,
        pageSize: 5,
        continuationToken: currentToken,
      });
      setData(result);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, fromDate, toDate, currentToken]);

  useEffect(() => {
    void loadOrders();
  }, [loadOrders]);

  return (
    <section aria-labelledby="orders-heading">
      <h2 id="orders-heading">Order History (IST / Local Time)</h2>

      <form
        className="filter-bar"
        onSubmit={(e) => {
          e.preventDefault();
          setTokenStack([null]);
          setPageIndex(0);
        }}
      >
        <div className="field">
          <label htmlFor="orders-from">From date</label>
          <input
            id="orders-from"
            type="date"
            value={fromDate}
            onChange={(e) => {
              setFromDate(e.target.value);
              setTokenStack([null]);
              setPageIndex(0);
            }}
          />
        </div>
        <div className="field">
          <label htmlFor="orders-to">To date</label>
          <input
            id="orders-to"
            type="date"
            value={toDate}
            onChange={(e) => {
              setToDate(e.target.value);
              setTokenStack([null]);
              setPageIndex(0);
            }}
          />
        </div>
      </form>

      <ErrorBanner error={error} onRetry={loadOrders} />

      {loading ? <p role="status">Loading orders...</p> : null}

      {!loading && data ? (
        data.items.length === 0 ? (
          <div className="card">
            <p>No orders found.</p>
          </div>
        ) : (
          <>
            <div className="order-list">
              {data.items.map((order) => (
                <article key={order.orderId} className="card">
                  <div className="card-header">
                    <div>
                      <strong>Order #{order.orderId}</strong>{' '}
                      <span className="badge badge-success">{order.status}</span>
                    </div>
                    <span className="muted">{formatLocalDateTime(order.createdAtUtc)}</span>
                  </div>

                  <ShippingTracker status={order.shippingStatus} history={order.trackingHistory} />

                  <div className="table-scroll">
                    <table className="data-table" style={{ marginTop: '0.5rem' }}>
                      <thead>
                        <tr>
                          <th>Item</th>
                          <th>Franchise</th>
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
                            <td>{line.tenantId ? line.tenantId.toUpperCase() : '-'}</td>
                            <td>{formatInr(line.unitPriceInr)}</td>
                            <td>{line.quantity}</td>
                            <td>{formatInr(line.lineTotalInr)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>

                  <div className="card-header" style={{ marginTop: '0.5rem', marginBottom: 0 }}>
                    <div className="muted">
                      {order.shippingAddress ? (
                        <div>
                          <strong>Deliver to:</strong> {order.shippingAddress.recipientName}, {order.shippingAddress.line1},{' '}
                          {order.shippingAddress.city}, {order.shippingAddress.state} - {order.shippingAddress.postalCode}
                        </div>
                      ) : null}
                      {order.payment ? (
                        <div>
                          <strong>Payment:</strong> {order.payment.status} ({order.payment.paymentIntentId})
                        </div>
                      ) : null}
                    </div>
                    <div style={{ textAlign: 'right' }}>
                      <div className="muted">
                        Subtotal: {formatInr(order.subtotalInr)} · Shipping:{' '}
                        {order.shippingInr === 0 ? 'Free' : formatInr(order.shippingInr)}
                      </div>
                      <div className="total">Total: {formatInr(order.totalInr)}</div>
                    </div>
                  </div>
                </article>
              ))}
            </div>

            <div className="pagination">
              <button
                type="button"
                className="btn btn-secondary"
                disabled={pageIndex === 0}
                onClick={() => setPageIndex((p) => p - 1)}
              >
                Previous page
              </button>
              <span>Page {pageIndex + 1}</span>
              <button
                type="button"
                className="btn btn-secondary"
                disabled={!data.nextPageToken}
                onClick={() => {
                  const nextIdx = pageIndex + 1;
                  setTokenStack((prev) => [...prev.slice(0, nextIdx), data.nextPageToken]);
                  setPageIndex(nextIdx);
                }}
              >
                Next page
              </button>
            </div>
          </>
        )
      ) : null}
    </section>
  );
}
