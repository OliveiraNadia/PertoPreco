import { http, qs } from './client';
import type {
  Category, Comparison, ComparisonSort, DeliveryRecord, NotificationStatus, Paged, Price, PriceHistory, PriceInput, Product,
  ProductInput, ProductReference, ShoppingList, ShoppingListInput, Supermarket, SupermarketInput, Unit, UnitInput, UnitReference, UnitStatus,
} from './types';

/** Microservice 1 — Supermarkets */
export const supermarketsApi = {
  list: (search?: string) => http.get<Supermarket[]>(`/api/supermarkets${qs({ search })}`),
  get: (id: string) => http.get<Supermarket>(`/api/supermarkets/${id}`),
  create: (input: SupermarketInput) => http.post<Supermarket>('/api/supermarkets', input),
  update: (id: string, input: SupermarketInput) => http.put<Supermarket>(`/api/supermarkets/${id}`, input),
  remove: (id: string) => http.del(`/api/supermarkets/${id}`),
  addUnit: (id: string, input: UnitInput) => http.post<Unit>(`/api/supermarkets/${id}/units`, input),
  updateUnit: (unitId: string, input: UnitInput) => http.put<Unit>(`/api/units/${unitId}`, input),
  setUnitStatus: (unitId: string, status: UnitStatus) => http.patch<Unit>(`/api/units/${unitId}/status`, { status }),
  units: (params: { status?: UnitStatus } = {}) => http.get<Unit[]>(`/api/units${qs(params)}`),
};

/** Microservice 2 — Product catalogue */
export const productsApi = {
  list: (params: { search?: string; categoryId?: string; status?: string; page?: number; pageSize?: number } = {}) =>
    http.get<Paged<Product>>(`/api/products${qs(params)}`),
  get: (id: string) => http.get<Product>(`/api/products/${id}`),
  create: (input: ProductInput) => http.post<Product>('/api/products', input),
  update: (id: string, input: ProductInput) => http.put<Product>(`/api/products/${id}`, input),
  remove: (id: string) => http.del(`/api/products/${id}`),
  categories: () => http.get<Category[]>('/api/categories'),
};

/** Microservice 3 — Prices & offers */
export const pricesApi = {
  list: (params: { productId?: string; unitId?: string; status?: string; offersOnly?: boolean; onlyCurrent?: boolean } = {}) =>
    http.get<Price[]>(`/api/prices${qs(params)}`),
  get: (id: string) => http.get<Price>(`/api/prices/${id}`),
  create: (input: PriceInput) => http.post<Price>('/api/prices', input),
  update: (id: string, input: PriceInput) => http.put<Price>(`/api/prices/${id}`, input),
  remove: (id: string) => http.del(`/api/prices/${id}`),
  history: (id: string) => http.get<PriceHistory[]>(`/api/prices/${id}/history`),
  review: (id: string, approve: boolean) => http.patch<Price>(`/api/prices/${id}/review`, { approve }),
  offers: () => http.get<Price[]>('/api/offers'),
  productRefs: () => http.get<ProductReference[]>('/api/references/products?active=true'),
  unitRefs: () => http.get<UnitReference[]>('/api/references/units?active=true'),
};

/** Microservice 4 — Shopping lists & comparison */
export const listsApi = {
  list: () => http.get<ShoppingList[]>('/api/shopping-lists'),
  get: (id: string) => http.get<ShoppingList>(`/api/shopping-lists/${id}`),
  create: (input: ShoppingListInput) => http.post<ShoppingList>('/api/shopping-lists', input),
  update: (id: string, input: ShoppingListInput) => http.put<ShoppingList>(`/api/shopping-lists/${id}`, input),
  remove: (id: string) => http.del(`/api/shopping-lists/${id}`),
  addItem: (id: string, productId: string, quantity: number) => http.post<ShoppingList>(`/api/shopping-lists/${id}/items`, { productId, quantity }),
  updateItem: (id: string, itemId: string, quantity: number) => http.put<ShoppingList>(`/api/shopping-lists/${id}/items/${itemId}`, { quantity }),
  removeItem: (id: string, itemId: string) => http.del(`/api/shopping-lists/${id}/items/${itemId}`) as unknown as Promise<ShoppingList>,
  compare: (id: string, params: { latitude?: number; longitude?: number; radiusKm?: number; sortBy?: ComparisonSort }) =>
    http.get<Comparison>(`/api/shopping-lists/${id}/comparison${qs(params)}`),
};

/** Notifications worker (Teams) */
export const notificationsApi = {
  list: (take = 20) => http.get<DeliveryRecord[]>(`/api/notifications?take=${take}`),
  status: () => http.get<NotificationStatus>('/api/notifications/status'),
  test: () => http.post<{ delivered: boolean }>('/api/notifications/test'),
};
