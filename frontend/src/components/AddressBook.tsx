import { useCallback, useEffect, useState } from 'react';
import { IplStoreApiClient } from '../api/client';
import type { AddAddressRequest, DeliveryAddressDto } from '../api/types';
import { ErrorBanner } from './ErrorBanner';

interface AddressBookProps {
  client: IplStoreApiClient;
  selectable?: boolean;
  selectedAddressId?: string;
  onSelectAddress?: (addressId: string) => void;
}

const EMPTY_FORM: AddAddressRequest = {
  label: 'Home',
  recipientName: '',
  phone: '',
  line1: '',
  city: '',
  state: '',
  postalCode: '',
  country: 'India',
  latitude: null,
  longitude: null,
  isLiveLocation: false,
  isDefault: false,
};

export function AddressBook({
  client,
  selectable = false,
  selectedAddressId,
  onSelectAddress,
}: AddressBookProps) {
  const [addresses, setAddresses] = useState<DeliveryAddressDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [locating, setLocating] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const [showForm, setShowForm] = useState(false);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [form, setForm] = useState<AddAddressRequest>(EMPTY_FORM);

  const loadAddresses = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await client.getAddresses();
      setAddresses(list);
      if (selectable && onSelectAddress) {
        const stillExists = list.some((a) => a.id === selectedAddressId);
        if (!stillExists && list.length > 0) {
          const def = list.find((a) => a.isDefault) ?? list[0];
          onSelectAddress(def.id);
        }
      }
      if (list.length === 0) {
        setShowForm(true);
      }
    } catch (err) {
      setError(err);
    } finally {
      setLoading(false);
    }
  }, [client, selectable, selectedAddressId, onSelectAddress]);

  useEffect(() => {
    void loadAddresses();
  }, [loadAddresses]);

  const handleUseLiveLocation = () => {
    if (!navigator.geolocation) {
      setError(new Error('Geolocation is not supported by your browser. Please enter your address manually.'));
      return;
    }

    setLocating(true);
    setError(null);
    navigator.geolocation.getCurrentPosition(
      async (pos) => {
        const { latitude, longitude } = pos.coords;
        let line1 = `Live GPS (${latitude.toFixed(4)}, ${longitude.toFixed(4)})`;
        let city = '';
        let state = '';
        let postalCode = '';

        try {
          const res = await fetch(
            `https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=${latitude}&lon=${longitude}`
          );
          if (res.ok) {
            const geo = (await res.json()) as {
              address?: { road?: string; suburb?: string; city?: string; town?: string; state?: string; postcode?: string };
            };
            const a = geo.address;
            if (a) {
              line1 = [a.road, a.suburb].filter(Boolean).join(', ') || line1;
              city = a.city || a.town || '';
              state = a.state || '';
              postalCode = (a.postcode || '').replace(/\D/g, '').slice(0, 6);
            }
          }
        } catch {
          // Keep coordinates fallback
        }

        setShowForm(true);
        setForm((prev) => ({
          ...prev,
          label: 'Live Location',
          line1,
          city,
          state,
          postalCode,
          latitude,
          longitude,
          isLiveLocation: true,
        }));
        setLocating(false);
      },
      (geoErr) => {
        setLocating(false);
        setError(new Error(`Unable to read live location: ${geoErr.message}.`));
      }
    );
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (saving) return;
    setSaving(true);
    setError(null);
    try {
      const saved = editingId
        ? await client.updateAddress(editingId, form)
        : await client.addAddress(form);
      setShowForm(false);
      setEditingId(null);
      setForm(EMPTY_FORM);
      await loadAddresses();
      if (selectable && onSelectAddress) {
        onSelectAddress(saved.id);
      }
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  };

  const handleStartEdit = (addr: DeliveryAddressDto) => {
    setEditingId(addr.id);
    setForm({
      label: addr.label,
      recipientName: addr.recipientName,
      phone: addr.phone,
      line1: addr.line1,
      city: addr.city,
      state: addr.state,
      postalCode: addr.postalCode,
      country: addr.country,
      latitude: addr.latitude ?? null,
      longitude: addr.longitude ?? null,
      isLiveLocation: addr.isLiveLocation,
      isDefault: addr.isDefault,
    });
    setShowForm(true);
  };

  const handleDelete = async (addressId: string) => {
    setError(null);
    try {
      await client.deleteAddress(addressId);
      await loadAddresses();
    } catch (err) {
      setError(err);
    }
  };

  const handleSetDefault = async (addr: DeliveryAddressDto) => {
    setError(null);
    try {
      await client.updateAddress(addr.id, {
        label: addr.label,
        recipientName: addr.recipientName,
        phone: addr.phone,
        line1: addr.line1,
        city: addr.city,
        state: addr.state,
        postalCode: addr.postalCode,
        country: addr.country,
        latitude: addr.latitude ?? null,
        longitude: addr.longitude ?? null,
        isLiveLocation: addr.isLiveLocation,
        isDefault: true,
      });
      await loadAddresses();
    } catch (err) {
      setError(err);
    }
  };

  return (
    <div className="address-book">
      <div className="actions" style={{ marginBottom: '0.75rem', marginTop: 0 }}>
        <button
          type="button"
          className="btn btn-secondary"
          onClick={() => {
            setEditingId(null);
            setForm({
              ...EMPTY_FORM,
              recipientName: client.getCurrentUser()?.fullName ?? '',
            });
            setShowForm((v) => !v);
          }}
        >
          {showForm ? 'Cancel' : '+ Add New Address'}
        </button>
        <button type="button" className="btn btn-secondary" onClick={handleUseLiveLocation} disabled={locating}>
          {locating ? 'Detecting GPS...' : 'Use Live Location (GPS)'}
        </button>
      </div>

      <ErrorBanner error={error} onRetry={loadAddresses} />

      {loading ? <p role="status">Loading saved addresses...</p> : null}

      {showForm ? (
        <form onSubmit={handleSubmit} className="filter-bar" style={{ marginBottom: '1rem' }}>
          <div className="field">
            <label htmlFor="ab-label">Label</label>
            <input
              id="ab-label"
              required
              value={form.label}
              onChange={(e) => setForm((f) => ({ ...f, label: e.target.value }))}
              placeholder="Home / Work"
            />
          </div>
          <div className="field">
            <label htmlFor="ab-name">Recipient Name</label>
            <input
              id="ab-name"
              required
              value={form.recipientName}
              onChange={(e) => setForm((f) => ({ ...f, recipientName: e.target.value }))}
            />
          </div>
          <div className="field">
            <label htmlFor="ab-phone">Phone</label>
            <input
              id="ab-phone"
              required
              value={form.phone}
              onChange={(e) => setForm((f) => ({ ...f, phone: e.target.value }))}
              placeholder="+91-98..."
            />
          </div>
          <div className="field">
            <label htmlFor="ab-line1">Address Line 1</label>
            <input
              id="ab-line1"
              required
              value={form.line1}
              onChange={(e) => setForm((f) => ({ ...f, line1: e.target.value }))}
            />
          </div>
          <div className="field">
            <label htmlFor="ab-city">City</label>
            <input
              id="ab-city"
              required
              value={form.city}
              onChange={(e) => setForm((f) => ({ ...f, city: e.target.value }))}
            />
          </div>
          <div className="field">
            <label htmlFor="ab-state">State</label>
            <input
              id="ab-state"
              required
              value={form.state}
              onChange={(e) => setForm((f) => ({ ...f, state: e.target.value }))}
            />
          </div>
          <div className="field">
            <label htmlFor="ab-pin">PIN Code (6 digits)</label>
            <input
              id="ab-pin"
              required
              maxLength={6}
              value={form.postalCode}
              onChange={(e) => setForm((f) => ({ ...f, postalCode: e.target.value }))}
            />
          </div>
          <div className="field" style={{ justifyContent: 'flex-end' }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.4rem' }}>
              <input
                type="checkbox"
                checked={Boolean(form.isDefault)}
                onChange={(e) => setForm((f) => ({ ...f, isDefault: e.target.checked }))}
              />
              Set as default
            </label>
          </div>
          <button type="submit" className="btn btn-primary" disabled={saving} style={{ alignSelf: 'flex-end' }}>
            {saving ? 'Saving...' : editingId ? 'Update Address' : 'Save Address'}
          </button>
        </form>
      ) : null}

      {addresses.length === 0 && !loading ? (
        <p className="muted">No saved addresses yet. Add one above.</p>
      ) : (
        <div className="address-list">
          {addresses.map((addr) => {
            const isSelected = selectable && selectedAddressId === addr.id;
            return (
              <div
                key={addr.id}
                className={`address-card ${isSelected ? 'address-card-selected' : ''}`}
              >
                <div className="card-header">
                  <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                    {selectable ? (
                      <input
                        type="radio"
                        name="selected-delivery-address"
                        checked={isSelected}
                        onChange={() => onSelectAddress?.(addr.id)}
                        aria-label={`Deliver to ${addr.label} ${addr.line1}`}
                      />
                    ) : null}
                    <strong>{addr.label}</strong>
                    {addr.isDefault ? <span className="badge">Default</span> : null}
                    {addr.isLiveLocation ? <span className="badge badge-limited">Live GPS</span> : null}
                  </div>
                  <div style={{ display: 'flex', gap: '0.4rem' }}>
                    {!addr.isDefault ? (
                      <button type="button" className="btn btn-secondary" onClick={() => handleSetDefault(addr)}>
                        Make Default
                      </button>
                    ) : null}
                    <button type="button" className="btn btn-secondary" onClick={() => handleStartEdit(addr)}>
                      Edit
                    </button>
                    <button type="button" className="btn btn-secondary" onClick={() => handleDelete(addr.id)}>
                      Delete
                    </button>
                  </div>
                </div>
                <p style={{ margin: '0.25rem 0' }}>
                  <strong>{addr.recipientName}</strong> · {addr.phone}
                </p>
                <p className="muted" style={{ margin: 0 }}>
                  {addr.line1}, {addr.city}, {addr.state} - {addr.postalCode}, {addr.country}
                </p>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
