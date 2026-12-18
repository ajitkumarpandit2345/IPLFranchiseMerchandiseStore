import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { ProductDto, UserDto } from '../api/types';
import { formatInr, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';
import { ProductArtwork } from '../components/ProductArtwork';
import { Tilt3DCard } from '../components/Tilt3DCard';

interface ProductDetailPageProps {
  client: IplStoreApiClient;
  productId: string;
  currentUser?: UserDto | null;
  onBack: () => void;
  onGoToCart: () => void;
  onCartUpdated: () => void;
}

export function ProductDetailPage({
  client,
  productId,
  currentUser,
  onBack,
  onGoToCart,
  onCartUpdated,
}: ProductDetailPageProps) {
  const isOperator = currentUser?.role === 'FranchiseAdmin' || currentUser?.role === 'SuperAdmin';
  const [product, setProduct] = useState<ProductDto | null>(null);
  const [quantityInput, setQuantityInput] = useState('1');
  const [inCart, setInCart] = useState(false);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [validationError, setValidationError] = useState<string | null>(null);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [pendingRequestId, setPendingRequestId] = useState<string>(() => newClientId());

  const loadProduct = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const p = await client.getProduct(productId);
      setProduct(p);
      if (!isOperator) {
        try {
          const cart = await client.getCart();
          setInCart(cart.items.some((item) => item.productId === productId));
        } catch {
          // Ignore cart lookup failure
        }
      }
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, isOperator, productId]);

  useEffect(() => {
    void loadProduct();
  }, [loadProduct]);

  const handleAddToCart = async (e: React.FormEvent) => {
    e.preventDefault();
    if (submitting || !product) return;

    const trimmed = quantityInput.trim();
    const parsedQuantity = Number(trimmed);
    if (trimmed === '' || !Number.isInteger(parsedQuantity) || parsedQuantity < 1 || parsedQuantity > 10) {
      setValidationError('Quantity must be an integer between 1 and 10 per line.');
      return;
    }

    setValidationError(null);
    setStatusMessage(null);
    setError(null);
    setSubmitting(true);

    try {
      await client.setCartItem(product.id, parsedQuantity, pendingRequestId);
      setInCart(true);
      setStatusMessage(`Added ${parsedQuantity} × ${product.name} to cart.`);
      setPendingRequestId(newClientId());
      onCartUpdated();
    } catch (err) {
      setError(err);
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <section aria-labelledby="product-detail-heading">
      <button type="button" className="btn btn-secondary" onClick={onBack} style={{ marginBottom: '1rem' }}>
        ← Back to catalogue
      </button>

      <ErrorBanner error={error} onRetry={loadProduct} />

      {loading ? <p role="status">Loading product...</p> : null}

      {!loading && product ? (
        <article className="detail-card">
          <div className="detail-split">
            <Tilt3DCard className="detail-showcase-3d">
              <ProductArtwork
                franchise={product.franchise}
                type={product.type}
                isLimitedEdition={product.isLimitedEdition}
                size="detail"
              />
            </Tilt3DCard>
            <div>
              <div className="card-header">
                <span className="badge">{product.franchise}</span>
                {product.isLimitedEdition ? <span className="badge badge-limited">Limited Edition</span> : null}
              </div>
              <h2 id="product-detail-heading" style={{ marginTop: 0 }}>{product.name}</h2>
              <p className="muted">{product.description}</p>
              <p className="price" style={{ fontSize: '1.5rem' }}>{formatInr(product.priceInr)}</p>
              <p>
                Stock: <strong>{product.stockQuantity}</strong> ({product.stockStatus})
              </p>
              {product.isLimitedEdition ? (
                <p className="muted">Limited edition run of {product.editionSize ?? product.stockQuantity}</p>
              ) : null}

          {!isOperator ? (
            <form onSubmit={handleAddToCart} className="inline-form" noValidate>
              <div className="field">
                <label htmlFor="detail-qty">Quantity (1–10)</label>
                <input
                  id="detail-qty"
                  type="number"
                  inputMode="numeric"
                  min={1}
                  max={10}
                  step={1}
                  value={quantityInput}
                  onChange={(e) => {
                    const next = e.target.value;
                    if (next === '' || /^\d+$/.test(next)) {
                      setQuantityInput(next);
                      setValidationError(null);
                      setPendingRequestId(newClientId());
                    }
                  }}
                />
              </div>

              <button
                type="submit"
                className="btn btn-primary"
                disabled={submitting || product.stockQuantity === 0}
              >
                {submitting ? 'Adding...' : product.stockQuantity === 0 ? 'Out of stock' : 'Add to cart'}
              </button>

              {inCart ? (
                <button type="button" className="btn btn-accent" onClick={onGoToCart}>
                  Go To Kart
                </button>
              ) : null}
            </form>
          ) : (
            <p className="muted">Viewing in {currentUser?.role} read-only mode.</p>
          )}
            </div>
          </div>

          {validationError ? (
            <p role="alert" className="field-error">
              {validationError}
            </p>
          ) : null}

          {statusMessage ? (
            <p role="status" aria-live="polite" className="alert alert-success">
              {statusMessage}
            </p>
          ) : null}
        </article>
      ) : null}
    </section>
  );
}
