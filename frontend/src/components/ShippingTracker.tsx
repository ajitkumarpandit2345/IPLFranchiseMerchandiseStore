import type { ShippingStatus, ShippingTrackingEntryDto } from '../api/types';
import { formatLocalDateTime } from '../utils/format';

export const SHIPPING_STEPS: { value: ShippingStatus; label: string }[] = [
  { value: 'OrderPlaced', label: 'Order Placed' },
  { value: 'Packed', label: 'Packed' },
  { value: 'Shipped', label: 'Shipped' },
  { value: 'OutForDelivery', label: 'Out for Delivery' },
  { value: 'Delivered', label: 'Delivered' },
];

interface ShippingTrackerProps {
  status?: ShippingStatus;
  history?: ShippingTrackingEntryDto[];
}

export function ShippingTracker({ status = 'OrderPlaced', history }: ShippingTrackerProps) {
  const currentIdx = Math.max(
    0,
    SHIPPING_STEPS.findIndex((s) => s.value === status)
  );

  return (
    <div aria-label={`Shipping status: ${SHIPPING_STEPS[currentIdx]?.label ?? status}`}>
      <div className="shipping-tracker">
        {SHIPPING_STEPS.map((step, idx) => {
          const cls =
            idx < currentIdx
              ? 'shipping-step shipping-step-done'
              : idx === currentIdx
                ? 'shipping-step shipping-step-active'
                : 'shipping-step';
          return (
            <span key={step.value} className={cls}>
              {idx < currentIdx ? '✓ ' : ''}
              {step.label}
            </span>
          );
        })}
      </div>
      {history && history.length > 0 ? (
        <ul className="muted" style={{ margin: '0.25rem 0 0.5rem 1.1rem', fontSize: '0.82rem' }}>
          {history.map((entry, idx) => (
            <li key={`${entry.status}-${idx}`}>
              <strong>{entry.status}</strong> · {formatLocalDateTime(entry.timestampUtc)}
              {entry.note ? ` — ${entry.note}` : ''}
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
