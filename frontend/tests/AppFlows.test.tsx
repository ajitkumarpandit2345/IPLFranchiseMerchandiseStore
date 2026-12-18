import { describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { axe } from 'vitest-axe';
import { ApiError, IplStoreApiClient } from '../src/api/client';
import { ProductDetailPage } from '../src/pages/ProductDetailPage';
import { CartPage } from '../src/pages/CartPage';
import { CheckoutPage } from '../src/pages/CheckoutPage';
import { ProfilePage } from '../src/pages/ProfilePage';
import { OrderHistoryPage } from '../src/pages/OrderHistoryPage';
import { App } from '../src/App';
import type { CartDto, DeliveryAddressDto, OrderDto, PaymentIntentDto, ProductDto } from '../src/api/types';

function makeProduct(overrides: Partial<ProductDto> = {}): ProductDto {
  return {
    id: 'mi-jersey',
    name: 'MI Jersey',
    type: 'Jersey',
    franchise: 'Mumbai Indians',
    description: 'Official MI jersey',
    priceInr: 1999.0,
    stockQuantity: 50,
    stockStatus: 'InStock',
    isLimitedEdition: false,
    editionSize: null,
    updatedAtUtc: '2026-12-06T10:00:00Z',
    eTag: '"etag-1"',
    ...overrides,
  };
}

function makeCart(overrides: Partial<CartDto> = {}): CartDto {
  return {
    userId: 'asha',
    items: [
      {
        productId: 'csk-cap',
        productName: 'CSK Cap',
        unitPriceAtAdd: 499.0,
        currentUnitPrice: 499.0,
        quantity: 2,
        lineTotalInr: 998.0,
        availableStock: 100,
        priceChanged: false,
        insufficientStock: false,
      },
    ],
    subtotalInr: 998.0,
    shippingInr: 99.0,
    totalInr: 1097.0,
    hasPriceChanges: false,
    hasStockIssues: false,
    canCheckout: true,
    updatedAtUtc: '2026-12-06T10:00:00Z',
    ...overrides,
  };
}

describe('Frontend v2 flows, validation, auth gate, retry safety, and accessibility', () => {
  it('shows validation error when quantity exceeds 10 and passes axe accessibility check', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    vi.spyOn(client, 'getProduct').mockResolvedValue(makeProduct());
    const setCartSpy = vi.spyOn(client, 'setCartItem');

    const { container } = render(
      <ProductDetailPage
        client={client}
        productId="mi-jersey"
        onBack={() => {}}
        onGoToCart={() => {}}
        onCartUpdated={() => {}}
      />
    );

    await screen.findByText('MI Jersey');
    const qtyInput = screen.getByLabelText(/Quantity/i);
    await userEvent.clear(qtyInput);
    await userEvent.type(qtyInput, '11');
    await userEvent.click(screen.getByRole('button', { name: /Add to cart/i }));

    expect(await screen.findByRole('alert')).toHaveTextContent(/between 1 and 10/i);
    expect(setCartSpy).not.toHaveBeenCalled();

    const results = await axe(container);
    expect(results.violations).toEqual([]);
  });

  it('flags price changes in CartPage and allows accepting the new total', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    const staleCart = makeCart({
      hasPriceChanges: true,
      canCheckout: false,
      items: [
        {
          productId: 'csk-cap',
          productName: 'CSK Cap',
          unitPriceAtAdd: 499.0,
          currentUnitPrice: 549.0,
          quantity: 2,
          lineTotalInr: 1098.0,
          availableStock: 100,
          priceChanged: true,
          insufficientStock: false,
        },
      ],
      subtotalInr: 1098.0,
      shippingInr: 0,
      totalInr: 1098.0,
    });
    const acceptedCart = makeCart({
      hasPriceChanges: false,
      canCheckout: true,
      subtotalInr: 1098.0,
      shippingInr: 0,
      totalInr: 1098.0,
    });

    vi.spyOn(client, 'getCart').mockResolvedValue(staleCart);
    const acceptSpy = vi.spyOn(client, 'acceptCartPriceChanges').mockResolvedValue(acceptedCart);

    render(<CartPage client={client} onProceedToCheckout={() => {}} onCartChanged={() => {}} />);

    expect(await screen.findByText(/Price changed:/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Proceed to checkout/i })).toBeDisabled();

    await userEvent.click(screen.getByRole('button', { name: /Accept new total/i }));
    await waitFor(() => expect(acceptSpy).toHaveBeenCalledTimes(1));
    expect(screen.getByRole('button', { name: /Proceed to checkout/i })).toBeEnabled();
  });

  it('gates unauthenticated CheckoutPage behind Login/SignUp and reuses orderId on retry when authenticated', async () => {
    const unauthClient = new IplStoreApiClient('', 'g-1');
    unauthClient.setSession(null);

    const { unmount } = render(
      <CheckoutPage
        client={unauthClient}
        onOrderConfirmed={() => {}}
        onAuthenticated={() => {}}
        onSelectProduct={() => {}}
        onBackToCart={() => {}}
      />
    );
    expect(await screen.findByText(/Sign in or Create an Account to Checkout/i)).toBeInTheDocument();
    unmount();

    const authedClient = new IplStoreApiClient('', 'g-1');
    authedClient.setSession({
      accessToken: 'jwt-token',
      expiresAtUtc: '2026-12-17T00:00:00Z',
      user: { id: 'asha', email: 'asha@iplstore.in', fullName: 'Asha', role: 'Shopper', tenantId: null, isActive: true },
    });

    const addr: DeliveryAddressDto = {
      id: 'addr-1',
      label: 'Home',
      recipientName: 'Asha',
      phone: '+91-9876543210',
      line1: '42 Marine Drive',
      city: 'Mumbai',
      state: 'Maharashtra',
      postalCode: '400020',
      country: 'India',
      isLiveLocation: false,
      isDefault: true,
    };

    const intent: PaymentIntentDto = {
      paymentIntentId: 'pi_1',
      orderId: 'ord-1',
      amountInr: 1097.0,
      signature: 'sig_1',
      expiresAtUtc: '2026-12-17T00:00:00Z',
    };

    const orderResult: OrderDto = {
      orderId: 'ord-1',
      userId: 'asha',
      lines: [],
      subtotalInr: 998.0,
      shippingInr: 99.0,
      totalInr: 1097.0,
      createdAtUtc: '2026-12-06T10:00:00Z',
      status: 'Confirmed',
    };

    vi.spyOn(authedClient, 'getCart').mockResolvedValue(makeCart());
    vi.spyOn(authedClient, 'getAddresses').mockResolvedValue([addr]);
    vi.spyOn(authedClient, 'createPaymentIntent').mockResolvedValue(intent);
    const checkoutSpy = vi
      .spyOn(authedClient, 'checkout')
      .mockRejectedValueOnce(new ApiError(503, { status: 503, detail: 'Temporary error' }))
      .mockResolvedValueOnce(orderResult);

    render(
      <CheckoutPage
        client={authedClient}
        onOrderConfirmed={() => {}}
        onAuthenticated={() => {}}
        onSelectProduct={() => {}}
        onBackToCart={() => {}}
      />
    );

    const placeBtn = await screen.findByRole('button', { name: /Pay & Place Secured Order/i });
    await userEvent.click(placeBtn);

    expect(await screen.findByRole('alert')).toHaveTextContent(/Temporary error/i);
    await userEvent.click(screen.getByRole('button', { name: /Retry/i }));

    expect(await screen.findByText(/Secured Order Confirmed!/i)).toBeInTheDocument();
    expect(checkoutSpy).toHaveBeenCalledTimes(2);
    expect(checkoutSpy.mock.calls[0][0]).toBe(checkoutSpy.mock.calls[1][0]);
  });

  it('allows clearing quantity input with Backspace without snapping to 0 and accepts 1 to 10', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    vi.spyOn(client, 'getProduct').mockResolvedValue(makeProduct());
    const setCartSpy = vi.spyOn(client, 'setCartItem').mockResolvedValue(makeCart());

    render(
      <ProductDetailPage
        client={client}
        productId="mi-jersey"
        onBack={() => {}}
        onGoToCart={() => {}}
        onCartUpdated={() => {}}
      />
    );

    await screen.findByText('MI Jersey');
    const qtyInput = screen.getByLabelText(/Quantity/i) as HTMLInputElement;

    await userEvent.clear(qtyInput);
    expect(qtyInput.value).toBe('');

    await userEvent.type(qtyInput, '10');
    expect(qtyInput.value).toBe('10');

    await userEvent.click(screen.getByRole('button', { name: /Add to cart/i }));
    await waitFor(() => expect(setCartSpy).toHaveBeenCalledWith('mi-jersey', 10, expect.any(String)));
  });

  it('shows Go To Kart button after adding an item on ProductDetailPage', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    vi.spyOn(client, 'getProduct').mockResolvedValue(makeProduct());
    vi.spyOn(client, 'getCart').mockResolvedValue(makeCart({ items: [] }));
    vi.spyOn(client, 'setCartItem').mockResolvedValue(makeCart());
    const goToCartSpy = vi.fn();

    render(
      <ProductDetailPage
        client={client}
        productId="mi-jersey"
        onBack={() => {}}
        onGoToCart={goToCartSpy}
        onCartUpdated={() => {}}
      />
    );

    await screen.findByText('MI Jersey');
    expect(screen.queryByRole('button', { name: /Go To Kart/i })).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: /Add to cart/i }));
    const goBtn = await screen.findByRole('button', { name: /Go To Kart/i });
    await userEvent.click(goBtn);
    expect(goToCartSpy).toHaveBeenCalledTimes(1);
  });

  it('renders ProfilePage with user details and OrderHistoryPage with clickable item links', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    const user = {
      id: 'ajit-pandit',
      email: 'ajit.pandit@iplstore.in',
      fullName: 'Ajit Pandit',
      role: 'Shopper' as const,
      tenantId: null,
      isActive: true,
    };
    vi.spyOn(client, 'getMe').mockResolvedValue(user);
    vi.spyOn(client, 'getAddresses').mockResolvedValue([]);

    const { unmount } = render(<ProfilePage client={client} />);
    expect(await screen.findByText('Ajit Pandit')).toBeInTheDocument();
    expect(screen.getByText('ajit.pandit@iplstore.in')).toBeInTheDocument();
    unmount();

    const selectProductSpy = vi.fn();
    vi.spyOn(client, 'getOrders').mockResolvedValue({
      items: [
        {
          orderId: 'ord-v3-ui',
          userId: 'asha',
          lines: [
            {
              productId: 'mi-jersey',
              productName: 'MI Jersey',
              unitPriceInr: 1999,
              quantity: 1,
              lineTotalInr: 1999,
              tenantId: 'mi',
            },
          ],
          subtotalInr: 1999,
          shippingInr: 0,
          totalInr: 1999,
          createdAtUtc: '2026-12-18T00:00:00Z',
          status: 'Confirmed',
          shippingStatus: 'Shipped',
        },
      ],
      nextPageToken: null,
      totalCount: 1,
      pageSize: 5,
    });

    render(<OrderHistoryPage client={client} onSelectProduct={selectProductSpy} />);
    const itemLink = await screen.findByRole('button', { name: 'MI Jersey' });
    expect(screen.getByLabelText(/Shipping status: Shipped/i)).toBeInTheDocument();
    await userEvent.click(itemLink);
    expect(selectProductSpy).toHaveBeenCalledWith('mi-jersey');
  });

  it('keeps header clean for SuperAdmin, shows Profile menu + power Logout icon, Registered Shoppers view, and pageSize=8 default', async () => {
    const client = new IplStoreApiClient('', 'g-1');
    const superAdmin = {
      id: 'superadmin',
      email: 'superadmin@iplstore.in',
      fullName: 'IPL Platform Admin',
      role: 'SuperAdmin' as const,
      tenantId: null,
      isActive: true,
    };
    vi.spyOn(client, 'getCurrentUser').mockReturnValue(superAdmin);
    vi.spyOn(client, 'getMe').mockResolvedValue(superAdmin);
    vi.spyOn(client, 'getAdminUsers').mockResolvedValue([
      {
        id: 'ajit-pandit',
        email: 'ajit.pandit@iplstore.in',
        fullName: 'Ajit Pandit',
        role: 'Shopper',
        tenantId: null,
        isActive: true,
      },
    ]);
    const searchSpy = vi.spyOn(client, 'searchProducts').mockResolvedValue({
      items: [makeProduct()],
      nextPageToken: 'next-1',
      totalCount: 12,
      pageSize: 8,
    });

    render(<App client={client} />);

    await waitFor(() => expect(searchSpy).toHaveBeenCalledWith(expect.objectContaining({ pageSize: 8 })));
    expect(screen.getByRole('heading', { name: 'IPL Frenz Store', level: 1 })).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Official 10-Team IPL Matchday Gear', level: 2 })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Cart/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Orders$/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Franchise Portal$/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Super Admin$/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^IPL Platform Admin$/i })).not.toBeInTheDocument();
    const logoutBtn = screen.getByTitle('Logout');
    expect(logoutBtn.querySelector('svg')).toBeInTheDocument();
    const profileBtn = screen.getByRole('button', { name: 'Profile' });
    expect(profileBtn.closest('.user-switcher')).toBe(logoutBtn.closest('.user-switcher'));
    expect(screen.getByText('Page 1 of 2')).toBeInTheDocument();

    await userEvent.click(profileBtn);
    const menu = screen.getByRole('menu', { name: 'Profile menu' });
    expect(menu).toHaveTextContent('My Details');
    expect(menu).toHaveTextContent('Franchise Portal');
    expect(menu).toHaveTextContent('Super Admin');
    expect(menu).not.toHaveTextContent('Platform Super User');
    expect(menu).toHaveTextContent('Registered Shoppers');

    await userEvent.click(screen.getByRole('menuitem', { name: 'Registered Shoppers' }));
    expect(await screen.findByRole('heading', { name: 'Registered Shoppers', level: 2 })).toBeInTheDocument();
    expect(await screen.findByText('Ajit Pandit')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Mark Inactive' })).toBeInTheDocument();
  });
});
