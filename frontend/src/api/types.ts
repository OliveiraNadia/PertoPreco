export type SupermarketStatus = 'Active' | 'Inactive';
export type UnitStatus = 'PendingApproval' | 'Active' | 'Inactive';
export type ProductStatus = 'Active' | 'Inactive';
export type PackageUnit = 'un' | 'g' | 'kg' | 'ml' | 'L';
export type PriceStatus = 'Active' | 'UnderReview' | 'Inactive';
export type PriceValidity = 'Current' | 'Scheduled' | 'Expired' | 'UnderReview' | 'Inactive';
export type ComparisonSort = 'Total' | 'Distance' | 'CostBenefit';
export type ItemPriceStatus = 'Available' | 'Missing' | 'Expired' | 'UnderReview';

export interface Unit {
  id: string; supermarketId: string; supermarketName: string; name: string; address: string; city: string; state: string;
  zipCode: string; latitude: number | null; longitude: number | null; openingHours: string | null; status: UnitStatus;
  distanceKm: number | null; createdAt: string; updatedAt: string;
}
export interface Supermarket {
  id: string; name: string; cnpj: string; email: string | null; phone: string | null; status: SupermarketStatus;
  unitsCount: number; activeUnitsCount: number; units: Unit[]; createdAt: string; updatedAt: string;
}
export interface SupermarketInput { name: string; cnpj: string; email?: string | null; phone?: string | null; status?: SupermarketStatus }
export interface UnitInput {
  name: string; address: string; city: string; state: string; zipCode: string;
  latitude: number | null; longitude: number | null; openingHours?: string | null;
}

export interface Category { id: string; name: string; productsCount: number }
export interface Product {
  id: string; name: string; brand: string; ean: string; categoryId: string; categoryName: string; packageSize: number;
  packageUnit: PackageUnit; packaging: string; description: string | null; status: ProductStatus; createdAt: string; updatedAt: string;
}
export interface ProductInput {
  name: string; brand: string; ean: string; categoryId: string; packageSize: number; packageUnit: PackageUnit;
  description?: string | null; status?: ProductStatus;
}
export interface Paged<T> { items: T[]; page: number; pageSize: number; totalItems: number; totalPages: number }

export interface Price {
  id: string; productId: string; productName: string; productBrand: string; packaging: string; ean: string; unitId: string;
  unitName: string; supermarketId: string; supermarketName: string; amount: number; regularAmount: number | null;
  discountPercent: number | null; isOffer: boolean; offerTitle: string | null; isSponsored: boolean; validFrom: string;
  validUntil: string; status: PriceStatus; validity: PriceValidity; reviewReason: string | null; createdAt: string; updatedAt: string;
}
export interface PriceInput {
  productId: string; unitId: string; amount: number; regularAmount?: number | null; isOffer: boolean;
  offerTitle?: string | null; isSponsored: boolean; validFrom?: string | null; validUntil?: string | null;
}
export interface PriceHistory { id: string; changeType: string; amount: number; regularAmount: number | null; isOffer: boolean; status: PriceStatus; validFrom: string; validUntil: string; changedAt: string }
export interface ProductReference { productId: string; name: string; brand: string; ean: string; packaging: string; active: boolean; lastEventAt: string }
export interface UnitReference { unitId: string; supermarketId: string; supermarketName: string; name: string; city: string; latitude: number | null; longitude: number | null; active: boolean; lastEventAt: string }

export interface ListItem { id: string; productId: string; productName: string; brand: string; packaging: string; productActive: boolean; quantity: number; addedAt: string }
export interface ShoppingList {
  id: string; name: string; ownerName: string | null; latitude: number | null; longitude: number | null; radiusKm: number;
  itemsCount: number; totalQuantity: number; items: ListItem[]; createdAt: string; updatedAt: string;
}
export interface ShoppingListInput { name: string; ownerName?: string | null; latitude: number | null; longitude: number | null; radiusKm: number }

export interface StoreItemResult {
  productId: string; productName: string; packaging: string; quantity: number; unitPrice: number | null; subtotal: number | null;
  regularPrice: number | null; isOffer: boolean; status: ItemPriceStatus; priceUpdatedAt: string | null;
}
export interface StoreResult {
  rank: number; unitId: string; supermarketId: string; supermarketName: string; unitName: string; address: string; distanceKm: number;
  total: number; itemsAvailable: number; itemsTotal: number; isComplete: boolean; availabilityLabel: string; isHighlighted: boolean;
  costBenefitScore: number | null; savingsAmount: number | null; savingsPercent: number | null; items: StoreItemResult[];
}
export interface Comparison {
  shoppingListId: string; shoppingListName: string; itemsCount: number; latitude: number; longitude: number; radiusKm: number;
  sortBy: ComparisonSort; storesInRadius: number; bestTotal: number | null; maxSavingsAmount: number | null; maxSavingsPercent: number | null;
  message: string | null; stores: StoreResult[]; generatedAt: string;
}

export interface DeliveryRecord { eventId: string; eventType: string; title: string; description: string; status: 'Sent' | 'Skipped' | 'Failed'; detail: string; httpStatus: number | null; at: string; correlationId: string }
export interface NotificationStatus { teamsConfigured: boolean; notifiedEvents: string[] }

export interface ProblemDetails { title?: string; status?: number; detail?: string; errors?: Record<string, string[]>; correlationId?: string }
