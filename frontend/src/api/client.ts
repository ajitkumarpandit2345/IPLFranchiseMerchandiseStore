import type { CartDto, OrderDto, PagedResult, ProblemDetails, ProductDto, ProductType } from './types';

export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails;
  readonly retryAfterSeconds?: number;

  constructor(status: number, problem: ProblemDetails, retryAfterSeconds?: number) {
    super(problem.detail || problem.title || `HTTP ${status}`);
    this.status = status;
    this.problem = problem;
    this.retryAfterSeconds = retryAfterSeconds;
  }
}

export interface ProductSearchParams {
  q?: string;
  type?: ProductType | '';
  franchise?: string;
  pageSize?: number;
  continuationToken?: string | null;
}

export interface OrderHistoryParams {
  from?: string;
  to?: string;
  pageSize?: number;
  continuationToken?: string | null;
}

export class IplStoreApiClient {
  private readonly baseUrl: string;
  private userId: string;

  constructor(baseUrl = '', initialUserId = 'asha') {
    this.baseUrl = baseUrl.replace(/\/$/, '');
    this.userId = initialUserId;
  }

  setUserId(userId: string) {
    this.userId = userId;
  }

  getUserId(): string {
    return this.userId;
  }

  async searchProducts(params: ProductSearchParams = {}): Promise<PagedResult<ProductDto>> {
    const qs = new URLSearchParams();
    if (params.q) qs.set('q', params.q);
    if (params.type) qs.set('type', params.type);
    if (params.franchise) qs.set('franchise', params.franchise);
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.continuationToken) qs.set('continuationToken', params.continuationToken);

    const query = qs.toString();
    return this.request<PagedResult<ProductDto>>(`/api/v1/products${query ? `?${query}` : ''}`);
  }

  async getProduct(id: string): Promise<ProductDto> {
    return this.request<ProductDto>(`/api/v1/products/${encodeURIComponent(id)}`);
  }

  async getCart(): Promise<CartDto> {
    return this.request<CartDto>('/api/v1/cart');
  }

  async setCartItem(productId: string, quantity: number, requestId: string): Promise<CartDto> {
    return this.request<CartDto>('/api/v1/cart/items', {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
        'X-Request-Id': requestId,
      },
      body: JSON.stringify({ productId, quantity }),
    });
  }

  async removeCartItem(productId: string, requestId: string): Promise<CartDto> {
    return this.request<CartDto>(`/api/v1/cart/items/${encodeURIComponent(productId)}`, {
      method: 'DELETE',
      headers: {
        'X-Request-Id': requestId,
      },
    });
  }

  async acceptCartPriceChanges(requestId: string): Promise<CartDto> {
    return this.request<CartDto>('/api/v1/cart/accept-price', {
      method: 'POST',
      headers: {
        'X-Request-Id': requestId,
      },
    });
  }

  async checkout(orderId: string): Promise<OrderDto> {
    return this.request<OrderDto>('/api/v1/checkout', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ orderId }),
    });
  }

  async getOrders(params: OrderHistoryParams = {}): Promise<PagedResult<OrderDto>> {
    const qs = new URLSearchParams();
    if (params.from) qs.set('from', params.from);
    if (params.to) qs.set('to', params.to);
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.continuationToken) qs.set('continuationToken', params.continuationToken);

    const query = qs.toString();
    return this.request<PagedResult<OrderDto>>(`/api/v1/orders${query ? `?${query}` : ''}`);
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const headers = new Headers(init.headers);
    headers.set('X-User-Id', this.userId);

    const response = await fetch(`${this.baseUrl}${path}`, {
      ...init,
      headers,
    });

    if (!response.ok) {
      let problem: ProblemDetails = { status: response.status, title: response.statusText };
      try {
        problem = (await response.json()) as ProblemDetails;
      } catch {
        // Fallback if body is not JSON
      }
      const retryAfterHeader = response.headers.get('Retry-After');
      const retryAfterSeconds = retryAfterHeader ? Number(retryAfterHeader) : undefined;
      throw new ApiError(response.status, problem, retryAfterSeconds);
    }

    return (await response.json()) as T;
  }
}

export const apiClient = new IplStoreApiClient(import.meta.env.VITE_API_BASE_URL ?? '');
