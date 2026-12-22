import { expect, test } from '@playwright/test';
import { seedProductAndUnit, toastSuccess, unique } from './helpers';

test.describe('Preços e ofertas', () => {
  test('publica preço associado a produto e unidade, edita como oferta e consulta histórico', async ({ page, request }) => {
    const name = unique('Granola UI');
    const { unit } = await seedProductAndUnit(request, name);

    await page.goto('/precos');
    await page.getByTestId('new-price').click();
    const dialog = page.getByRole('dialog', { name: 'Novo preço' });
    await dialog.locator('select[name="productId"]').selectOption({ label: `${name} — UI (1 kg)` });
    await dialog.locator('select[name="unitId"]').selectOption({ label: `${unit.supermarketName} — ${unit.name}` });
    await dialog.locator('input[name="amount"]').fill('12,90');
    await page.getByTestId('save-price').click();
    await toastSuccess(page, 'Preço publicado.');

    await page.getByRole('combobox', { name: 'Filtrar por unidade' }).selectOption({ label: `${unit.supermarketName} — ${unit.name}` });
    const row = page.getByTestId('price-table').getByRole('row').filter({ hasText: name });
    await expect(row).toContainText('R$ 12,90');
    await expect(row).toContainText('Vigente');

    await row.getByRole('button', { name: 'Editar preço' }).click();
    const edit = page.getByRole('dialog', { name: 'Editar preço' });
    await edit.locator('input[name="isOffer"]').check();
    await edit.locator('input[name="amount"]').fill('9,90');
    await edit.locator('input[name="regularAmount"]').fill('12,90');
    await edit.locator('input[name="offerTitle"]').fill('Oferta UI');
    await page.getByTestId('save-price').click();
    await toastSuccess(page, 'Preço atualizado.');
    await expect(row).toContainText('R$ 9,90');
    await expect(row).toContainText('Oferta UI');

    await row.getByRole('button', { name: 'Histórico' }).click();
    const history = page.getByRole('dialog', { name: /Histórico/ });
    await expect(history.getByRole('row')).toHaveCount(3);
    await expect(history).toContainText('Criado');
    await expect(history).toContainText('Alterado (oferta)');
  });

  test('valida preço maior que zero e preço normal da oferta', async ({ page }) => {
    await page.goto('/precos');
    await page.getByTestId('new-price').click();
    const dialog = page.getByRole('dialog');
    await dialog.locator('input[name="amount"]').fill('0');
    await dialog.locator('input[name="isOffer"]').check();
    await dialog.locator('input[name="regularAmount"]').fill('0');
    await page.getByTestId('save-price').click();
    await expect(dialog.getByText('O preço deve ser maior que zero.')).toBeVisible();
    await expect(dialog.getByText('Selecione o produto.')).toBeVisible();
    await expect(dialog.getByText(/preço normal deve ser maior/)).toBeVisible();
  });

  test('mostra preço em revisão (CT15) e desatualizado (CT10) da carga inicial', async ({ page }) => {
    await page.goto('/precos');
    await expect(page.getByTestId('price-table')).toContainText('Em revisão');
    await expect(page.getByTestId('price-table')).toContainText('Desatualizado');
  });
});
