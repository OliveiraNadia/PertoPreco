import { expect, type APIRequestContext, type Page } from '@playwright/test';

let seq = Date.now() % 100_000_000;

/** Valid CNPJ with check digits. */
export function cnpj(): string {
  const n = `${String(++seq).padStart(8, '0')}0001`.split('').map(Number);
  for (const w of [[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]]) {
    const r = w.reduce((a, x, i) => a + x * n[i], 0) % 11;
    n.push(r < 2 ? 0 : 11 - r);
  }
  return n.join('');
}

/** Valid EAN-13. */
export function ean(): string {
  const b = `7895${String(++seq).padStart(8, '0')}`;
  const sum = b.split('').reduce((a, c, i) => a + Number(c) * (i % 2 === 0 ? 1 : 3), 0);
  return b + ((10 - (sum % 10)) % 10);
}

export const unique = (prefix: string) => `${prefix} ${Date.now().toString(36).slice(-5)}`;

export async function toastSuccess(page: Page, text: string | RegExp) {
  await expect(page.getByTestId('toast-success').filter({ hasText: text })).toBeVisible();
}

/** Creates an active product + approved unit through the gateway and waits until Prices has replicated them (events). */
export async function seedProductAndUnit(api: APIRequestContext, name: string) {
  const categories = await (await api.get('/api/categories')).json();
  const product = await (await api.post('/api/products', {
    data: { name, brand: 'UI', ean: ean(), categoryId: categories[0].id, packageSize: 1, packageUnit: 'kg' },
  })).json();
  const supermarket = await (await api.post('/api/supermarkets', { data: { name: `Rede ${name}`, cnpj: cnpj() } })).json();
  // Far from the demo area (Campinas) so the seeded comparison is not affected.
  const unit = await (await api.post(`/api/supermarkets/${supermarket.id}/units`, {
    data: { name: `Loja ${name}`, address: 'Av. UI, 1', city: 'Campinas', state: 'SP', zipCode: '13010000', latitude: -22.9056, longitude: -47.0608 },
  })).json();
  await api.patch(`/api/units/${unit.id}/status`, { data: { status: 'Active' } });
  await expect.poll(async () => {
    const [p, u] = await Promise.all([api.get('/api/references/products?active=true'), api.get('/api/references/units?active=true')]);
    const ps = await p.json(); const us = await u.json();
    return ps.some((x: { productId: string }) => x.productId === product.id) && us.some((x: { unitId: string }) => x.unitId === unit.id);
  }, { message: 'references replicated to Prices via RabbitMQ', timeout: 15_000 }).toBe(true);
  return { product, supermarket, unit };
}
