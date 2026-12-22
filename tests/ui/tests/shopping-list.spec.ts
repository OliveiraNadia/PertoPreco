import { expect, test } from '@playwright/test';
import { toastSuccess, unique } from './helpers';

test.describe('Lista de compras', () => {
  test('cria lista, inclui produtos, altera quantidades e remove itens', async ({ page }) => {
    const name = unique('Lista UI');
    await page.goto('/listas');
    await page.getByTestId('new-list').click();
    await page.getByRole('dialog').locator('input[name="listName"]').fill(name);
    await page.getByTestId('save-list').click();
    await toastSuccess(page, `Lista "${name}" criada.`);
    const detail = page.getByTestId('list-detail');
    await expect(detail).toContainText(name);
    await expect(detail.getByTestId('empty-state')).toBeVisible();

    for (const term of ['Arroz', 'Feijão']) {
      await page.getByTestId('add-product-search').fill(term);
      await page.getByTestId('search-result').filter({ hasText: term }).first().click();
      await toastSuccess(page, /adicionado à lista/);
    }
    const items = page.getByTestId('list-item');
    await expect(items).toHaveCount(2);

    const arroz = items.filter({ hasText: 'Arroz' });
    await arroz.getByRole('button', { name: /Aumentar/ }).click();
    await expect(arroz.getByTestId('item-quantity')).toHaveText('2');
    await arroz.getByRole('button', { name: /Aumentar/ }).click();
    await expect(arroz.getByTestId('item-quantity')).toHaveText('3');
    await arroz.getByRole('button', { name: /Diminuir/ }).click();
    await expect(arroz.getByTestId('item-quantity')).toHaveText('2');

    await items.filter({ hasText: 'Feijão' }).getByRole('button', { name: /Remover/ }).click();
    await toastSuccess(page, /removido/);
    await expect(items).toHaveCount(1);

    await page.reload(); // persisted in PostgreSQL
    await page.getByTestId('list-pick').filter({ hasText: name }).click();
    await expect(page.getByTestId('list-item')).toHaveCount(1);
    await expect(page.getByTestId('list-item').getByTestId('item-quantity')).toHaveText('2');

    await page.getByRole('button', { name: 'Excluir lista' }).click();
    await page.getByTestId('confirm-button').click();
    await toastSuccess(page, `Lista "${name}" excluída.`);
  });
});
