import { expect, test } from '@playwright/test';

test('layout responsivo: menu móvel e comparador em tela pequena', async ({ page }) => {
  await page.goto('/?list=30000000-0000-0000-0000-000000000001');
  const menu = page.getByRole('button', { name: 'Abrir menu' });
  await expect(menu).toBeVisible();
  await menu.click();
  await page.getByRole('link', { name: 'Comparador', exact: true }).click();
  await page.getByTestId('compare-list-select').selectOption({ label: 'Compra do mês (5 itens)' });
  await expect(page.getByRole('heading', { level: 1, name: 'Comparador de preços' })).toBeVisible();
  await expect(page.getByTestId('store-card').first()).toBeVisible();
});
