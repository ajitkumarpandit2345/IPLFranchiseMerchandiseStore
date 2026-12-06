import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { ProductDto } from '../api/types';
import { formatInr, newClientId } from '../utils/format';
import { ErrorBanner } from '../components/ErrorBanner';

interface ProductDetailPageProps {
  client: IplStoreApiClient;
  productId: string;
  onBack: () => void;
  onCartUpdated: () => void;
}

export function ProductDetailPage({ client, productId, onBack, onCartUpdated }: ProductDetailPageProps) {
  const [product, setProduct] = useState<ProductDto | null>(null);
  const [quantity, setQuantity] = useState(1);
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
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, productId]);

  useEffect(() => {
    void loadProduct();
  }, [loadProduct]);

  const handleAddToCart = async (e: React.FormEvent) => {
    e.preventDefault();
    if (submitting || !product) return;

    if (!Number.isInteger(quantity) || quantity < 1 || quantity > 10) {
      setValidationError('Quantity must be between 1 and 10 per line.');
      return;
    }

    setValidationError(null);
    setStatusMessage(null);
    setError(null);
    setSubmitting(true);

    try {
      await client.setCartItem(product.id, quantity, pendingRequestId);
      setStatusMessage(`Added ${quantity} × ${product.name} to cart.`);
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
      <button type="button" className="btn btn-secondary" onClick={onBack}>
        ← Back to catalogue
      </button>

      <ErrorBanner error={error} onRetry={loadProduct} />

      {loading ? <p role="status">Loading product...</p> : null}

      {!loading && product ? (
        <article className="detail-card">
          <p className="badge">{product.franchise}</p>
          <h2 id="product-detail-heading">{product.name}</h2>
          <p>{product.description}</p>
          <p className="price">{formatInr(product.priceInr)}</p>
          <p>
            Stock: <strong>{product.stockQuantity}</strong> ({product.stockStatus})
          </p>
          {product.isLimitedEdition ? (
            <p className="muted">Limited edition run of {product.editionSize ?? product.stockQuantity}</p>
          ) : null}

          <form onSubmit={handleAddToCart} className="inline-form" noValidate>
            <div className="field">
              <label htmlFor="detail-qty">Quantity (1–10)</label>
              <input
                id="detail-qty"
                type="number"
                min={1}
                max={10}
                value={quantity}
                onChange={(e) => {
                  setQuantity(Number(e.target.value));
                  setPendingRequestId(newClientId());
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
          </form>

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
