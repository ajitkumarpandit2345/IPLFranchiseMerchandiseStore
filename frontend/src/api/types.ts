export type ProductType = 'Jersey' | 'Cap' | 'Flag' | 'SignedPhotograph' | 'Other';
export type StockStatus = 'InStock' | 'LowStock' | 'OutOfStock';

export interface PagedResult<T> {
  items: T[];
  nextPageToken: string | null;
  totalCount: number | null;
  pageSize: number;
}

export interface ProductDto {
  id: string;
  name: string;
  type: ProductType;
  franchise: string;
  description: string;
  priceInr: number;
  stockQuantity: number;
  stockStatus: StockStatus;
  isLimitedEdition: boolean;
  editionSize: number | null;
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
}

export interface OrderDto {
  orderId: string;
  userId: string;
  lines: OrderLineDto[];
  subtotalInr: number;
  shippingInr: number;
  totalInr: number;
  createdAtUtc: string;
  status: string;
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
