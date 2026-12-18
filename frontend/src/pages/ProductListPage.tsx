import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { PagedResult, ProductDto, ProductType } from '../api/types';
import { formatInr } from '../utils/format';
import { getTeamTheme } from '../utils/teamTheme';
import { ErrorBanner } from '../components/ErrorBanner';
import { ProductArtwork } from '../components/ProductArtwork';
import { Tilt3DCard } from '../components/Tilt3DCard';

interface ProductListPageProps {
  client: IplStoreApiClient;
  searchQuery?: string;
  onSearchQueryChange?: (q: string) => void;
  onSelectProduct: (productId: string) => void;
}

const FRANCHISES = [
  'Chennai Super Kings',
  'Delhi Capitals',
  'Gujarat Titans',
  'Kolkata Knight Riders',
  'Lucknow Super Giants',
  'Mumbai Indians',
  'Punjab Kings',
  'Rajasthan Royals',
  'Royal Challengers Bengaluru',
  'Sunrisers Hyderabad',
];

const DEFAULT_PAGE_SIZE = 8;
const PAGE_SIZE_OPTIONS = [8, 16, 24, 32, 40, 48];

const PRODUCT_TYPES: ProductType[] = ['Jersey', 'Cap', 'Flag', 'SignedPhotograph', 'Other'];

export function ProductListPage({
  client,
  searchQuery,
  onSearchQueryChange,
  onSelectProduct,
}: ProductListPageProps) {
  const [localQ, setLocalQ] = useState(searchQuery ?? '');
  const q = searchQuery !== undefined ? searchQuery : localQ;

  const [type, setType] = useState<ProductType | ''>('');
  const [franchise, setFranchise] = useState('');
  const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);
  const [tokenStack, setTokenStack] = useState<(string | null)[]>([null]);
  const [currentPageIndex, setCurrentPageIndex] = useState(0);

  const [data, setData] = useState<PagedResult<ProductDto> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const currentToken = tokenStack[currentPageIndex] ?? null;

  useEffect(() => {
    setTokenStack([null]);
    setCurrentPageIndex(0);
  }, [q]);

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

  const resetPaging = () => {
    setTokenStack([null]);
    setCurrentPageIndex(0);
  };

  const handleSearchChange = (next: string) => {
    if (onSearchQueryChange) onSearchQueryChange(next);
    else setLocalQ(next);
    resetPaging();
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
      <div className="hero-banner">
        <div>
          <span className="hero-eyebrow">Season 2026 Official Store</span>
          <h2>Official 10-Team IPL Matchday Gear</h2>
          <p>
            Shop authentic jerseys, caps, flags, and signed collectibles across all 10 IPL franchises — sorted from lowest price first.
          </p>
        </div>
        <div className="hero-pills">
          <span className="hero-stat-pill">10 Franchises · 50+ Items</span>
          <span className="hero-stat-pill">Free Delivery Above ₹999</span>
        </div>
      </div>

      <div className="quick-strip" aria-label="Quick category and franchise filters">
        <span className="muted">Quick Filters:</span>
        <button
          type="button"
          className={!type && !franchise ? 'chip active' : 'chip'}
          onClick={() => {
            setType('');
            setFranchise('');
            resetPaging();
          }}
        >
          All Merch
        </button>
        {PRODUCT_TYPES.slice(0, 4).map((t) => (
          <button
            key={t}
            type="button"
            className={type === t ? 'chip active' : 'chip'}
            onClick={() => {
              setType(type === t ? '' : t);
              resetPaging();
            }}
          >
            {t}
          </button>
        ))}
        {FRANCHISES.slice(0, 6).map((f) => {
          const theme = getTeamTheme(f);
          return (
            <button
              key={f}
              type="button"
              className={franchise === f ? 'chip active' : 'chip'}
              onClick={() => {
                setFranchise(franchise === f ? '' : f);
                resetPaging();
              }}
            >
              <span className="team-dot" style={{ backgroundColor: theme.primary }} aria-hidden="true" />
              {theme.code}
            </button>
          );
        })}
      </div>

      <div className="catalogue-layout">
        <aside className="sidebar-filters" aria-label="Search and filter products">
          <h3>Filters</h3>
          <div className="field">
            <label htmlFor="search-q">Search by name</label>
            <input
              id="search-q"
              type="search"
              value={q}
              onChange={(e) => handleSearchChange(e.target.value)}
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
                resetPaging();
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
                resetPaging();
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
            <label htmlFor="page-size">Page size (multiples of 8)</label>
            <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center' }}>
              <select
                id="page-size"
                value={pageSize}
                onChange={(e) => {
                  setPageSize(Number(e.target.value));
                  resetPaging();
                }}
              >
                {PAGE_SIZE_OPTIONS.map((size) => (
                  <option key={size} value={size}>
                    {size}
                  </option>
                ))}
              </select>
              {pageSize !== DEFAULT_PAGE_SIZE ? (
                <button
                  type="button"
                  className="btn btn-secondary"
                  onClick={() => {
                    setPageSize(DEFAULT_PAGE_SIZE);
                    resetPaging();
                  }}
                >
                  Reset
                </button>
              ) : null}
            </div>
          </div>
        </aside>

        <div>
          <div className="card-header">
            <h2 id="catalogue-heading" style={{ margin: 0 }}>
              Official IPL Merchandise
            </h2>
            {!loading && data ? (
              <span className="muted" aria-live="polite">
                Showing {data.items.length} of {data.totalCount ?? data.items.length} · Price: Low to High
              </span>
            ) : null}
          </div>

          <ErrorBanner error={error} onRetry={loadProducts} />

          {loading ? (
            <p role="status" aria-live="polite">
              Loading products...
            </p>
          ) : null}

          {!loading && data ? (
            <>
              {data.items.length === 0 ? (
                <div className="card">
                  <p>No products matched your filters.</p>
                </div>
              ) : (
                <div className="product-grid">
                  {data.items.map((product, idx) => (
                    <Tilt3DCard
                      key={product.id}
                      as="article"
                      className="card product-card"
                      style={{ '--i': idx } as React.CSSProperties}
                    >
                      <div
                        className="product-card-clickable"
                        onClick={() => onSelectProduct(product.id)}
                      >
                        <ProductArtwork
                          franchise={product.franchise}
                          type={product.type}
                          isLimitedEdition={product.isLimitedEdition}
                        />
                      </div>
                      <div className="product-card-body">
                        <div>
                          <div className="card-header">
                            <span className="badge">{product.franchise}</span>
                            <span className="muted">{product.type}</span>
                          </div>
                          <h3
                            className="product-card-clickable"
                            style={{ margin: '0.25rem 0 0.45rem', fontSize: '1.02rem' }}
                            onClick={() => onSelectProduct(product.id)}
                          >
                            {product.name}
                          </h3>
                        </div>
                        <div>
                          <p className="price" style={{ margin: '0.2rem 0' }}>
                            {formatInr(product.priceInr)}
                          </p>
                          <p className="muted" style={{ margin: '0 0 0.75rem' }}>
                            {product.stockStatus === 'OutOfStock'
                              ? 'Out of stock'
                              : `${product.stockStatus} (${product.stockQuantity} left)`}
                          </p>
                          <button
                            type="button"
                            className="btn btn-primary"
                            style={{ width: '100%' }}
                            onClick={() => onSelectProduct(product.id)}
                          >
                            View Details
                          </button>
                        </div>
                      </div>
                    </Tilt3DCard>
                  ))}
                </div>
              )}

              <div className="pagination">
                <button type="button" className="btn btn-secondary" onClick={handlePrevPage} disabled={currentPageIndex === 0}>
                  Previous page
                </button>
                <span>
                  Page {currentPageIndex + 1} of{' '}
                  {Math.max(1, Math.ceil((data.totalCount ?? data.items.length) / pageSize))}
                </span>
                <button type="button" className="btn btn-secondary" onClick={handleNextPage} disabled={!data.nextPageToken}>
                  Next page
                </button>
              </div>
            </>
          ) : null}
        </div>
      </div>
    </section>
  );
}
