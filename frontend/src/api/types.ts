export type ProductType = 'Jersey' | 'Cap' | 'Flag' | 'SignedPhotograph' | 'Other';
export type StockStatus = 'InStock' | 'LowStock' | 'OutOfStock';
export type UserRole = 'Shopper' | 'FranchiseAdmin' | 'SuperAdmin';
export type ShippingStatus = 'OrderPlaced' | 'Packed' | 'Shipped' | 'OutForDelivery' | 'Delivered';

export interface ShippingTrackingEntryDto {
  status: ShippingStatus;
  updatedBy: string;
  note: string;
  timestampUtc: string;
}

export interface PagedResult<T> {
  items: T[];
  nextPageToken: string | null;
  totalCount: number | null;
  pageSize: number;
}

export interface ProductDto {
  id: string;
  tenantId?: string;
  name: string;
  type: ProductType;
  franchise: string;
  description: string;
  priceInr: number;
  stockQuantity: number;
  stockStatus: StockStatus;
  isLimitedEdition: boolean;
  editionSize: number | null;
  isDeleted?: boolean;
  updatedAtUtc: string;
  eTag: string;
  shippingEstimateInr?: number | null;
}

export interface CartLineDto {
  productId: string;
  productName: string;
  unitPriceAtAdd: number;
  currentUnitPrice: number;
  quantity: number;
  lineTotalInr: number;
  availableStock: number;
  priceChanged: boolean;
  insufficientStock: boolean;
}

export interface CartDto {
  userId: string;
  items: CartLineDto[];
  subtotalInr: number;
  shippingInr: number;
  totalInr: number;
  hasPriceChanges: boolean;
  hasStockIssues: boolean;
  canCheckout: boolean;
  updatedAtUtc: string;
}

export interface OrderLineDto {
  productId: string;
  productName: string;
  unitPriceInr: number;
  quantity: number;
  lineTotalInr: number;
  tenantId?: string | null;
}

export interface DeliveryAddressDto {
  id: string;
  label: string;
  recipientName: string;
  phone: string;
  line1: string;
  city: string;
  state: string;
  postalCode: string;
  country: string;
  latitude?: number | null;
  longitude?: number | null;
  isLiveLocation: boolean;
  isDefault: boolean;
}

export interface AddAddressRequest {
  label: string;
  recipientName: string;
  phone: string;
  line1: string;
  city: string;
  state: string;
  postalCode: string;
  country?: string;
  latitude?: number | null;
  longitude?: number | null;
  isLiveLocation?: boolean;
  isDefault?: boolean;
}

export interface PaymentSummary {
  paymentIntentId: string;
  method: string;
  status: string;
  verifiedAtUtc: string;
}

export interface PaymentIntentDto {
  paymentIntentId: string;
  orderId: string;
  amountInr: number;
  signature: string;
  expiresAtUtc: string;
}

export interface OrderDto {
  orderId: string;
  userId: string;
  tenantIds?: string[];
  lines: OrderLineDto[];
  shippingAddress?: DeliveryAddressDto | null;
  payment?: PaymentSummary | null;
  subtotalInr: number;
  shippingInr: number;
  totalInr: number;
  createdAtUtc: string;
  status: string;
  shippingStatus?: ShippingStatus;
  shippingUpdatedAtUtc?: string | null;
  trackingHistory?: ShippingTrackingEntryDto[];
}

export interface UserDto {
  id: string;
  email: string;
  fullName: string;
  role: UserRole;
  tenantId: string | null;
  isActive: boolean;
}

export interface AuthResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: UserDto;
}

export interface FranchiseDto {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateProductRequest {
  name: string;
  type: ProductType;
  description: string;
  priceInr: number;
  stockQuantity: number;
  isLimitedEdition?: boolean;
  editionSize?: number | null;
  tenantId?: string | null;
}

export interface UpdateFranchiseProductRequest {
  name?: string;
  type?: ProductType;
  description?: string;
  priceInr?: number;
  stockQuantity?: number;
  reason?: string;
}

export interface AuditLogDto {
  id: string;
  entityId: string;
  actor: string;
  timestampUtc: string;
  field: string;
  oldValue: string;
  newValue: string;
  reason: string;
  correlationId: string;
}

export interface CheckoutLineFailure {
  productId: string;
  productName: string;
  reasonCode: string;
  message: string;
  requestedQuantity: number;
  availableStock: number;
}

export interface ProblemDetails {
  status?: number;
  title?: string;
  detail?: string;
  field?: string;
  correlationId?: string;
  failingLines?: CheckoutLineFailure[];
}
