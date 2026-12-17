import { describe, expect, it, vi } from 'vitest';
import { ApiError, IplStoreApiClient } from '../src/api/client';

describe('IplStoreApiClient v2 contract tests', () => {
  it('sends X-Guest-Id and X-Request-Id on guest cart mutation', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(
        JSON.stringify({
          userId: 'guest:g-1',
          items: [],
          subtotalInr: 0,
          shippingInr: 0,
          totalInr: 0,
          hasPriceChanges: false,
          hasStockIssues: false,
          canCheckout: false,
          updatedAtUtc: '2026-12-06T10:00:00Z',
        }),
        { status: 200, headers: { 'Content-Type': 'application/json' } }
      )
    );
    vi.stubGlobal('fetch', fetchMock);

    const client = new IplStoreApiClient('http://localhost:5000', 'g-1');
    await client.setCartItem('mi-jersey', 2, 'req-123');

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe('http://localhost:5000/api/v2/cart/items');
    const headers = init.headers as Headers;
    expect(headers.get('X-Guest-Id')).toBe('g-1');
    expect(headers.get('X-Request-Id')).toBe('req-123');

    vi.unstubAllGlobals();
  });

  it('parses ProblemDetails 409 failingLines into ApiError', async () => {
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(
        JSON.stringify({
          status: 409,
          title: 'Checkout conflict',
          detail: 'Stock conflict',
          failingLines: [
            {
              productId: 'kkr-signed-photo',
              productName: 'KKR Signed Photo',
              reasonCode: 'out_of_stock',
              message: 'Out of stock',
              requestedQuantity: 1,
              availableStock: 0,
            },
          ],
        }),
        { status: 409, headers: { 'Content-Type': 'application/json' } }
      )
    );
    vi.stubGlobal('fetch', fetchMock);

    const client = new IplStoreApiClient('http://localhost:5000', 'g-1');
    await expect(client.checkout('ord-1')).rejects.toMatchObject({
      status: 409,
      problem: {
        failingLines: [expect.objectContaining({ productId: 'kkr-signed-photo' })],
      },
    } satisfies Partial<ApiError>);

    vi.unstubAllGlobals();
  });
});
