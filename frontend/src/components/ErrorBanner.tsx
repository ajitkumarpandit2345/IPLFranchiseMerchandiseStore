import { ApiError } from '../api/client';

interface ErrorBannerProps {
  error: unknown;
  onRetry?: () => void;
}

export function ErrorBanner({ error, onRetry }: ErrorBannerProps) {
  if (!error) return null;

  const isApi = error instanceof ApiError;
  const message = error instanceof Error ? error.message : 'An unexpected error occurred.';
  const failingLines = isApi ? error.problem.failingLines : undefined;

  return (
    <div role="alert" aria-live="assertive" className="alert alert-error">
      <div>
        <strong>Error{isApi ? ` (${error.status})` : ''}:</strong> {message}
        {isApi && error.retryAfterSeconds ? (
          <span> Please retry after {error.retryAfterSeconds}s.</span>
        ) : null}
        {failingLines && failingLines.length > 0 ? (
          <ul>
            {failingLines.map((line) => (
              <li key={line.productId}>
                <strong>{line.productName}</strong>: {line.message} (Requested: {line.requestedQuantity}, Available: {line.availableStock})
              </li>
            ))}
          </ul>
        ) : null}
      </div>
      {onRetry ? (
        <button type="button" onClick={onRetry} className="btn btn-secondary">
          Retry
        </button>
      ) : null}
    </div>
  );
}
