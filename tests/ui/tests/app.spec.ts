import { expect, test } from '@playwright/test';

test.describe('Abertura da aplicação', () => {
  test('dashboard carrega indicadores reais das APIs', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveTitle(/PertoPreço/);
    await expect(page.getByRole('heading', { name: /Compare o total da sua lista/ })).toBeVisible();
    for (const id of ['stat-products', 'stat-supermarkets', 'stat-prices', 'stat-offers', 'stat-lists']) {
      await expect(page.getByTestId(id).locator('.stat-value')).toHaveText(/^[1-9]\d*$/);
    }
    await expect(page.getByTestId('offers-card')).toContainText('Patrocinado');
  });

  test('navegação lateral leva a todas as telas', async ({ page }) => {
    await page.goto('/');
    const nav = page.getByRole('navigation', { name: 'Navegação principal' });
    for (const [link, heading] of [['Supermercados', 'Supermercados'], ['Produtos', 'Catálogo de produtos'], ['Preços e ofertas', 'Preços e ofertas'],
      ['Listas de compras', 'Listas de compras'], ['Comparador', 'Comparador de preços']]) {
      await nav.getByRole('link', { name: link }).click();
      await expect(page.getByRole('heading', { level: 1, name: heading })).toBeVisible();
    }
  });
});
