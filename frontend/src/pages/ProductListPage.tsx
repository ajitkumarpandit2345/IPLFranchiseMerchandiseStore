import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { PagedResult, ProductDto, ProductType } from '../api/types';
import { formatInr } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';

interface ProductListPageProps {
  client: IplStoreApiClient;
  onSelectProduct: (productId: string) => void;
}

const FRANCHISES = [
  'Mumbai Indians',
  'Chennai Super Kings',
  'Royal Challengers Bengaluru',
  'Kolkata Knight Riders',
  'Gujarat Titans',
  'Rajasthan Royals',
];

const PRODUCT_TYPES: ProductType[] = ['Jersey', 'Cap', 'Flag', 'SignedPhotograph', 'Other'];

export function ProductListPage({ client, onSelectProduct }: ProductListPageProps) {
  const [q, setQ] = useState('');
  const [type, setType] = useState<ProductType | ''>('');
  const [franchise, setFranchise] = useState('');
  const [pageSize, setPageSize] = useState(4);
  const [tokenStack, setTokenStack] = useState<(string | null)[]>([null]);
  const [currentPageIndex, setCurrentPageIndex] = useState(0);

  const [data, setData] = useState<PagedResult<ProductDto> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const currentToken = tokenStack[currentPageIndex] ?? null;

  const loadProducts = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await client.searchProducts({
        q: q.trim() || undefined,
        type: type || undefined,
        franchise: franchise || undefined,
        pageSize,
        continuationToken: currentToken,
      });
      setData(result);
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, q, type, franchise, pageSize, currentToken]);

  useEffect(() => {
    void loadProducts();
  }, [loadProducts]);

  const handleFilterSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    setTokenStack([null]);
    setCurrentPageIndex(0);
  };

  const handleNextPage = () => {
    if (!data?.nextPageToken) return;
    const nextIdx = currentPageIndex + 1;
    setTokenStack((prev) => [...prev.slice(0, nextIdx), data.nextPageToken]);
    setCurrentPageIndex(nextIdx);
  };

  const handlePrevPage = () => {
    if (currentPageIndex === 0) return;
    setCurrentPageIndex((prev) => prev - 1);
  };

  return (
    <section aria-labelledby="catalogue-heading">
      <h2 id="catalogue-heading">Merchandise Catalogue</h2>

      <form onSubmit={handleFilterSubmit} className="filter-bar" aria-label="Search and filter products">
        <div className="field">
          <label htmlFor="search-q">Search by name</label>
          <input
            id="search-q"
            type="search"
            value={q}
            onChange={(e) => {
              setQ(e.target.value);
              setTokenStack([null]);
              setCurrentPageIndex(0);
            }}
            placeholder="e.g. Jersey, Cap..."
          />
        </div>

        <div className="field">
          <label htmlFor="filter-type">Type</label>
          <select
            id="filter-type"
            value={type}
            onChange={(e) => {
              setType(e.target.value as ProductType | '');
              setTokenStack([null]);
              setCurrentPageIndex(0);
            }}
          >
            <option value="">All types</option>
            {PRODUCT_TYPES.map((t) => (
              <option key={t} value={t}>
                {t}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="filter-franchise">Franchise</label>
          <select
            id="filter-franchise"
            value={franchise}
            onChange={(e) => {
              setFranchise(e.target.value);
              setTokenStack([null]);
              setCurrentPageIndex(0);
            }}
          >
            <option value="">All franchises</option>
            {FRANCHISES.map((f) => (
              <option key={f} value={f}>
                {f}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="page-size">Page size</label>
          <select
            id="page-size"
            value={pageSize}
            onChange={(e) => {
              setPageSize(Number(e.target.value));
              setTokenStack([null]);
              setCurrentPageIndex(0);
            }}
          >
            <option value={2}>2</option>
            <option value={4}>4</option>
            <option value={10}>10</option>
          </select>
        </div>
      </form>

      <ErrorBanner error={error} onRetry={loadProducts} />

      {loading ? (
        <p role="status" aria-live="polite">
          Loading products...
        </p>
      ) : null}

      {!loading && data ? (
        <>
          <p className="meta" aria-live="polite">
            Showing {data.items.length} item(s)
            {data.totalCount !== null ? ` of ${data.totalCount} total` : ''} · Sorted by price: low to high
          </p>

          {data.items.length === 0 ? (
            <p>No products matched your filters.</p>
          ) : (
            <div className="product-grid">
              {data.items.map((product) => (
                <article key={product.id} className="card">
                  <div className="card-header">
                    <span className="badge">{product.franchise}</span>
                    {product.isLimitedEdition ? <span className="badge badge-limited">Limited Edition</span> : null}
                  </div>
                  <h3>{product.name}</h3>
                  <p className="muted">{product.type}</p>
                  <p className="price">{formatInr(product.priceInr)}</p>
                  <p className={`stock stock-${product.stockStatus.toLowerCase()}`}>
                    {product.stockStatus === 'OutOfStock'
                      ? 'Out of stock'
                      : `${product.stockStatus} (${product.stockQuantity} available)`}
                  </p>
                  <button
                    type="button"
                    className="btn btn-primary"
                    onClick={() => onSelectProduct(product.id)}
                  >
                    View details
                  </button>
                </article>
              ))}
            </div>
          )}

          <div className="pagination">
            <button type="button" className="btn btn-secondary" onClick={handlePrevPage} disabled={currentPageIndex === 0}>
              Previous page
            </button>
            <span>Page {currentPageIndex + 1}</span>
            <button type="button" className="btn btn-secondary" onClick={handleNextPage} disabled={!data.nextPageToken}>
              Next page
            </button>
          </div>
        </>
      ) : null}
    </section>
  );
}
