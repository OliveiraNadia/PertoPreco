import { expect, test } from '@playwright/test';
import { cnpj, toastSuccess, unique } from './helpers';

test.describe('Cadastro de supermercados', () => {
  test('cadastra supermercado, adiciona unidade e aprova', async ({ page }) => {
    const name = unique('Mercado UI');
    await page.goto('/supermercados');
    await page.getByTestId('new-supermarket').click();
    const dialog = page.getByRole('dialog', { name: 'Novo supermercado' });
    await dialog.locator('input[name="name"]').fill(name);
    await dialog.locator('input[name="cnpj"]').fill(cnpj());
    await dialog.locator('input[name="email"]').fill('ui@teste.demo');
    await page.getByTestId('save-supermarket').click();
    await toastSuccess(page, `Supermercado ${name} cadastrado.`);

    const card = page.getByTestId('supermarket-card').filter({ hasText: name });
    await expect(card).toBeVisible();
    await card.getByRole('button', { name: 'Unidade' }).click();
    const unitDialog = page.getByRole('dialog');
    await unitDialog.locator('input[name="unitName"]').fill(`${name} Centro`);
    await unitDialog.locator('input[name="address"]').fill('Av. Teste, 100 - Centro');
    await unitDialog.locator('input[name="city"]').fill('Campinas');
    await unitDialog.locator('input[name="zipCode"]').fill('13010-000');
    await unitDialog.locator('input[name="latitude"]').fill('-22.9056');
    await unitDialog.locator('input[name="longitude"]').fill('-47.0608');
    await page.getByTestId('save-unit').click();
    await toastSuccess(page, /Unidade cadastrada/);

    await expect(card).toContainText('Aguardando aprovação');
    await card.getByRole('button', { name: 'Aprovar' }).click();
    await toastSuccess(page, /aprovada e ativa/);
    await expect(card.getByRole('cell', { name: 'Ativa', exact: true })).toBeVisible();
  });

  test('edita e inativa supermercado (exclusão lógica)', async ({ page, request }) => {
    const name = unique('Mercado Editar');
    await request.post('/api/supermarkets', { data: { name, cnpj: cnpj() } });
    await page.goto('/supermercados');
    await page.getByRole('button', { name: `Editar ${name}` }).click();
    await page.getByRole('dialog').locator('input[name="phone"]').fill('(11) 4000-0000');
    await page.getByTestId('save-supermarket').click();
    await toastSuccess(page, 'Supermercado atualizado.');
    const card = page.getByTestId('supermarket-card').filter({ hasText: name });
    await expect(card).toContainText('(11) 4000-0000');

    await page.getByRole('button', { name: `Inativar ${name}` }).click();
    await page.getByTestId('confirm-button').click();
    await toastSuccess(page, `${name} foi inativado.`);
    await expect(card).toContainText('Inativo');
  });

  test('valida CNPJ no formulário', async ({ page }) => {
    await page.goto('/supermercados');
    await page.getByTestId('new-supermarket').click();
    await page.getByRole('dialog').locator('input[name="name"]').fill('Mercado Inválido');
    await page.getByRole('dialog').locator('input[name="cnpj"]').fill('11.111.111/1111-11');
    await page.getByTestId('save-supermarket').click();
    await expect(page.getByRole('dialog').getByText('CNPJ inválido.')).toBeVisible();
  });
});
