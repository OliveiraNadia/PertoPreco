import { expect, test } from '@playwright/test';
import { ean, toastSuccess, unique } from './helpers';

test.describe('Catálogo de produtos', () => {
  test('cadastra, pesquisa por nome e EAN, edita e inativa', async ({ page }) => {
    const name = unique('Biscoito UI');
    const code = ean();
    await page.goto('/produtos');
    await page.getByTestId('new-product').click();
    const dialog = page.getByRole('dialog', { name: 'Novo produto' });
    await dialog.locator('input[name="name"]').fill(name);
    await dialog.locator('input[name="brand"]').fill('Marca UI');
    await dialog.locator('input[name="ean"]').fill(code);
    await dialog.locator('input[name="packageSize"]').fill('140');
    await dialog.locator('select[name="packageUnit"]').selectOption('g');
    await page.getByTestId('save-product').click();
    await toastSuccess(page, `Produto ${name} cadastrado.`);

    await page.getByTestId('product-search').fill(name);
    const row = page.getByTestId('product-table').getByRole('row').filter({ hasText: name });
    await expect(row).toContainText('140 g');
    await page.getByTestId('product-search').fill(code);
    await expect(page.getByTestId('product-table').getByRole('row')).toHaveCount(2); // header + exact product (CT05)

    await page.getByRole('button', { name: `Editar ${name}` }).click();
    await page.getByRole('dialog').locator('input[name="packageSize"]').fill('200');
    await page.getByTestId('save-product').click();
    await toastSuccess(page, 'Produto atualizado.');
    await expect(row).toContainText('200 g');

    await page.getByRole('button', { name: `Inativar ${name}` }).click();
    await page.getByTestId('confirm-button').click();
    await toastSuccess(page, `${name} foi inativado.`);
    await expect(page.getByTestId('empty-state')).toBeVisible();
  });

  test('CT06 — pesquisa sem resultado mostra estado vazio', async ({ page }) => {
    await page.goto('/produtos');
    await page.getByTestId('product-search').fill('xyzarroz');
    await expect(page.getByTestId('empty-state')).toContainText('Nenhum produto encontrado');
    await expect(page.getByTestId('empty-state')).toContainText('código de barras');
  });

  test('EAN inválido e EAN duplicado são rejeitados com mensagem', async ({ page }) => {
    await page.goto('/produtos');
    await page.getByTestId('new-product').click();
    const dialog = page.getByRole('dialog');
    await dialog.locator('input[name="name"]').fill('Produto Duplicado');
    await dialog.locator('input[name="brand"]').fill('X');
    await dialog.locator('input[name="ean"]').fill('7899100000010');
    await dialog.locator('input[name="packageSize"]').fill('1');
    await page.getByTestId('save-product').click();
    await expect(dialog.getByText(/EAN\/GTIN inválido/)).toBeVisible();

    await dialog.locator('input[name="ean"]').fill('7899100000019'); // already used by "Arroz Branco Tipo 1"
    await page.getByTestId('save-product').click();
    await expect(page.getByTestId('toast-error')).toContainText('Já existe um produto com o EAN 7899100000019');
  });
});
