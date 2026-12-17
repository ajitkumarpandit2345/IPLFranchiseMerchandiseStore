import { newClientId } from '../utils/format';
import type {
  AddAddressRequest,
  AuditLogDto,
  AuthResponse,
  CartDto,
  CreateProductRequest,
  DeliveryAddressDto,
  FranchiseDto,
  OrderDto,
  PagedResult,
  PaymentIntentDto,
  ProblemDetails,
  ProductDto,
  ProductType,
  ShippingStatus,
  UpdateFranchiseProductRequest,
  UserDto,
} from './types';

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
  tenantId?: string;
  pageSize?: number;
  continuationToken?: string | null;
}

export interface OrderHistoryParams {
  from?: string;
  to?: string;
  pageSize?: number;
  continuationToken?: string | null;
}

const TOKEN_STORAGE_KEY = 'ipl_store_jwt';
const USER_STORAGE_KEY = 'ipl_store_user';
const GUEST_STORAGE_KEY = 'ipl_store_guest_id';

export class IplStoreApiClient {
  private readonly baseUrl: string;
  private accessToken: string | null = null;
  private user: UserDto | null = null;
  private guestId: string;

  constructor(baseUrl = '', initialUserId?: string) {
    this.baseUrl = baseUrl.replace(/\/$/, '');
    this.guestId = this.loadOrCreateGuestId(initialUserId);
    this.loadAuth();
  }

  private loadOrCreateGuestId(fallback?: string): string {
    if (fallback) return fallback;
    if (typeof window !== 'undefined' && window.localStorage) {
      const saved = window.localStorage.getItem(GUEST_STORAGE_KEY);
      if (saved) return saved;
      const created = newClientId();
      window.localStorage.setItem(GUEST_STORAGE_KEY, created);
      return created;
    }
    return 'guest-1';
  }

  private loadAuth() {
    if (typeof window !== 'undefined' && window.localStorage) {
      this.accessToken = window.localStorage.getItem(TOKEN_STORAGE_KEY);
      const rawUser = window.localStorage.getItem(USER_STORAGE_KEY);
      if (rawUser) {
        try {
          this.user = JSON.parse(rawUser) as UserDto;
        } catch {
          this.user = null;
        }
      }
    }
  }

  setSession(auth: AuthResponse | null) {
    this.accessToken = auth?.accessToken ?? null;
    this.user = auth?.user ?? null;
    if (typeof window !== 'undefined' && window.localStorage) {
      if (auth) {
        window.localStorage.setItem(TOKEN_STORAGE_KEY, auth.accessToken);
        window.localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(auth.user));
      } else {
        window.localStorage.removeItem(TOKEN_STORAGE_KEY);
        window.localStorage.removeItem(USER_STORAGE_KEY);
      }
    }
  }

  getCurrentUser(): UserDto | null {
    return this.user;
  }

  isAuthenticated(): boolean {
    return Boolean(this.accessToken && this.user);
  }

  getUserId(): string {
    return this.user?.id ?? this.guestId;
  }

  setUserId(userId: string) {
    this.guestId = userId;
  }

  // --- Auth ---
  async getMe(): Promise<UserDto> {
    return this.request<UserDto>('/api/v2/auth/me');
  }

  async signUp(email: string, fullName: string, password: string): Promise<AuthResponse> {
    const auth = await this.request<AuthResponse>('/api/v2/auth/signup', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, fullName, password, guestId: this.guestId }),
    });
    this.setSession(auth);
    return auth;
  }

  async login(email: string, password: string): Promise<AuthResponse> {
    const auth = await this.request<AuthResponse>('/api/v2/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password, guestId: this.guestId }),
    });
    this.setSession(auth);
    return auth;
  }

  logout() {
    this.setSession(null);
  }

  // --- Public Catalogue (sorted ascending by price in v2) ---
  async searchProducts(params: ProductSearchParams = {}): Promise<PagedResult<ProductDto>> {
    const qs = new URLSearchParams();
    if (params.q) qs.set('q', params.q);
    if (params.type) qs.set('type', params.type);
    if (params.franchise) qs.set('franchise', params.franchise);
    if (params.tenantId) qs.set('tenantId', params.tenantId);
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.continuationToken) qs.set('continuationToken', params.continuationToken);

    const query = qs.toString();
    return this.request<PagedResult<ProductDto>>(`/api/v2/products${query ? `?${query}` : ''}`);
  }

  async getProduct(id: string): Promise<ProductDto> {
    return this.request<ProductDto>(`/api/v2/products/${encodeURIComponent(id)}`);
  }

  // --- Guest + Authenticated Cart ---
  async getCart(): Promise<CartDto> {
    return this.request<CartDto>('/api/v2/cart');
  }

  async setCartItem(productId: string, quantity: number, requestId: string): Promise<CartDto> {
    return this.request<CartDto>('/api/v2/cart/items', {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
        'X-Request-Id': requestId,
      },
      body: JSON.stringify({ productId, quantity }),
    });
  }

  async removeCartItem(productId: string, requestId: string): Promise<CartDto> {
    return this.request<CartDto>(`/api/v2/cart/items/${encodeURIComponent(productId)}`, {
      method: 'DELETE',
      headers: { 'X-Request-Id': requestId },
    });
  }

  async acceptCartPriceChanges(requestId: string): Promise<CartDto> {
    return this.request<CartDto>('/api/v2/cart/accept-price', {
      method: 'POST',
      headers: { 'X-Request-Id': requestId },
    });
  }

  // --- Addresses & Secured Checkout ---
  async getAddresses(): Promise<DeliveryAddressDto[]> {
    return this.request<DeliveryAddressDto[]>('/api/v2/me/addresses');
  }

  async addAddress(address: AddAddressRequest): Promise<DeliveryAddressDto> {
    return this.request<DeliveryAddressDto>('/api/v2/me/addresses', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(address),
    });
  }

  async updateAddress(addressId: string, address: AddAddressRequest): Promise<DeliveryAddressDto> {
    return this.request<DeliveryAddressDto>(`/api/v2/me/addresses/${encodeURIComponent(addressId)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(address),
    });
  }

  async deleteAddress(addressId: string): Promise<void> {
    await this.request<void>(`/api/v2/me/addresses/${encodeURIComponent(addressId)}`, {
      method: 'DELETE',
    });
  }

  async createPaymentIntent(orderId: string): Promise<PaymentIntentDto> {
    return this.request<PaymentIntentDto>('/api/v2/payment-intent', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ orderId }),
    });
  }

  async checkout(
    orderId: string,
    options?: {
      addressId?: string;
      customAddress?: AddAddressRequest;
      paymentIntentId?: string;
      paymentSignature?: string;
    }
  ): Promise<OrderDto> {
    return this.request<OrderDto>('/api/v2/checkout', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        orderId,
        addressId: options?.addressId,
        customAddress: options?.customAddress,
        paymentIntentId: options?.paymentIntentId,
        paymentSignature: options?.paymentSignature,
      }),
    });
  }

  async getOrders(params: OrderHistoryParams = {}): Promise<PagedResult<OrderDto>> {
    const qs = new URLSearchParams();
    if (params.from) qs.set('from', params.from);
    if (params.to) qs.set('to', params.to);
    if (params.pageSize) qs.set('pageSize', String(params.pageSize));
    if (params.continuationToken) qs.set('continuationToken', params.continuationToken);

    const query = qs.toString();
    return this.request<PagedResult<OrderDto>>(`/api/v2/orders${query ? `?${query}` : ''}`);
  }

  // --- Franchisee Portal ---
  async getFranchiseProducts(tenantId?: string): Promise<ProductDto[]> {
    const qs = tenantId ? `?tenantId=${encodeURIComponent(tenantId)}` : '';
    return this.request<ProductDto[]>(`/api/v2/franchise/products${qs}`);
  }

  async createFranchiseProduct(request: CreateProductRequest): Promise<ProductDto> {
    return this.request<ProductDto>('/api/v2/franchise/products', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(request),
    });
  }

  async updateFranchiseProduct(
    productId: string,
    request: UpdateFranchiseProductRequest,
    eTag: string
  ): Promise<ProductDto> {
    return this.request<ProductDto>(`/api/v2/franchise/products/${encodeURIComponent(productId)}`, {
      method: 'PUT',
      headers: {
        'Content-Type': 'application/json',
        'If-Match': eTag,
      },
      body: JSON.stringify(request),
    });
  }

  async deleteFranchiseProduct(productId: string): Promise<void> {
    await this.request<void>(`/api/v2/franchise/products/${encodeURIComponent(productId)}`, {
      method: 'DELETE',
    });
  }

  async getFranchiseOrders(tenantId?: string): Promise<OrderDto[]> {
    const qs = tenantId ? `?tenantId=${encodeURIComponent(tenantId)}` : '';
    return this.request<OrderDto[]>(`/api/v2/franchise/orders${qs}`);
  }

  async updateOrderShippingStatus(orderId: string, status: ShippingStatus, note?: string): Promise<OrderDto> {
    return this.request<OrderDto>(`/api/v2/franchise/orders/${encodeURIComponent(orderId)}/shipping`, {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ status, note }),
    });
  }

  // --- Super Admin Console ---
  async getAdminFranchises(): Promise<FranchiseDto[]> {
    return this.request<FranchiseDto[]>('/api/v2/admin/franchises');
  }

  async createFranchise(id: string, name: string): Promise<FranchiseDto> {
    return this.request<FranchiseDto>('/api/v2/admin/franchises', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ id, name }),
    });
  }

  async toggleFranchise(id: string, isActive: boolean): Promise<FranchiseDto> {
    return this.request<FranchiseDto>(`/api/v2/admin/franchises/${encodeURIComponent(id)}`, {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ isActive }),
    });
  }

  async getAdminUsers(): Promise<UserDto[]> {
    return this.request<UserDto[]>('/api/v2/admin/users');
  }

  async updateUserStatus(userId: string, isActive: boolean): Promise<UserDto> {
    return this.request<UserDto>(`/api/v2/admin/users/${encodeURIComponent(userId)}/status`, {
      method: 'PATCH',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ isActive }),
    });
  }

  async createFranchiseAdmin(email: string, fullName: string, password: string, tenantId: string): Promise<UserDto> {
    return this.request<UserDto>('/api/v2/admin/users/franchise-admin', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, fullName, password, tenantId }),
    });
  }

  async getAdminOrders(): Promise<OrderDto[]> {
    return this.request<OrderDto[]>('/api/v2/admin/orders');
  }

  async getAdminAudit(limit = 50): Promise<AuditLogDto[]> {
    return this.request<AuditLogDto[]>(`/api/v2/admin/audit?limit=${limit}`);
  }

  private async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const headers = new Headers(init.headers);
    if (this.accessToken) {
      headers.set('Authorization', `Bearer ${this.accessToken}`);
    } else {
      headers.set('X-Guest-Id', this.guestId);
    }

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

    if (response.status === 204) {
      return undefined as T;
    }

    return (await response.json()) as T;
  }
}

export const apiClient = new IplStoreApiClient(import.meta.env.VITE_API_BASE_URL ?? '');
