import { expect, test } from '@playwright/test';

test.describe('Comparador de preços e ranking', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/comparador?list=30000000-0000-0000-0000-000000000001');
    await expect(page.getByTestId('ranking')).toBeVisible();
  });

  test('exibe ranking, total por loja, distância e economia (menor total)', async ({ page }) => {
    const cards = page.getByTestId('store-card');
    await expect(cards).toHaveCount(5);
    await expect(cards.nth(0)).toContainText('Economia Consolação');
    await expect(cards.nth(0)).toContainText('R$ 119,50');
    await expect(cards.nth(0)).toContainText('0,8 km');
    await expect(cards.nth(1)).toContainText('Família Liberdade');
    await expect(cards.nth(2)).toContainText('Bom Preço Paulista');
    await expect(page.locator('.store-card.highlight')).toHaveCount(3);
    await expect(page.getByTestId('max-savings')).toHaveText('R$ 2,02');
    await expect(page.getByTestId('savings-banner')).toContainText('1,7%');
    await expect(cards.nth(3)).toContainText('4 de 5 itens');
  });

  test('mostra preço por produto, sem preço e desatualizado', async ({ page }) => {
    const matrix = page.getByTestId('price-matrix');
    await expect(matrix).toContainText('sem preço');
    await expect(matrix).toContainText('desatualizado');
    await expect(matrix.getByRole('row', { name: /Total/ })).toContainText('R$ 119,50');
  });

  test('ordena por menor distância e por custo-benefício', async ({ page }) => {
    await page.getByRole('button', { name: 'Menor distância' }).click();
    await expect(page.getByTestId('store-card').first()).toContainText('Bom Preço Paulista');
    await page.getByRole('button', { name: 'Custo-benefício' }).click();
    await expect(page.getByTestId('store-card').first()).toContainText('Bom Preço Paulista');
  });

  test('raio maior inclui loja distante; raio pequeno sem lojas sugere ampliar (CT12)', async ({ page }) => {
    await page.getByTestId('radius').fill('10');
    await expect(page.getByTestId('store-card').first()).toContainText('Família Santana');
    await page.getByTestId('location-select').selectOption('santana');
    await page.getByTestId('radius').fill('1');
    await expect(page.getByTestId('store-card')).toHaveCount(1);
    // A point with no store within 1 km (Ibirapuera area).
    await page.getByTestId('location-select').selectOption('custom');
    await page.getByLabel('Latitude').fill('-23.5874');
    await page.getByLabel('Longitude').fill('-46.6576');
    await page.getByTestId('radius').fill('1');
    await expect(page.getByTestId('comparison-message')).toContainText('Tente ampliar o raio');
  });
});
