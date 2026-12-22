import { expect, test } from '@playwright/test';

test.describe('Tratamento de erros na interface', () => {
  test('falha de serviço mostra erro e permite tentar novamente', async ({ page }) => {
    let fail = true;
    await page.route('**/api/shopping-lists/*/comparison**', (route) => fail
      ? route.fulfill({ status: 503, contentType: 'application/problem+json', body: JSON.stringify({ title: 'Dependência indisponível', status: 503, detail: "O serviço 'Preços e Ofertas' está indisponível no momento." }) })
      : route.continue());
    await page.goto('/comparador');
    await expect(page.getByTestId('error-state')).toContainText("O serviço 'Preços e Ofertas' está indisponível");
    fail = false;
    await page.getByRole('button', { name: 'Tentar novamente' }).click();
    await expect(page.getByTestId('ranking')).toBeVisible();
  });

  test('servidor fora do ar mostra mensagem de conexão', async ({ page }) => {
    await page.route('**/api/products**', (route) => route.abort('connectionrefused'));
    await page.goto('/produtos');
    await expect(page.getByTestId('error-state')).toContainText('Não foi possível conectar ao servidor');
  });

  test('indicador de carregamento é exibido enquanto a API responde', async ({ page }) => {
    await page.route('**/api/supermarkets**', async (route) => { await new Promise((r) => setTimeout(r, 1200)); await route.continue(); });
    await page.goto('/supermercados');
    await expect(page.getByTestId('loading')).toBeVisible();
    await expect(page.getByTestId('supermarket-list')).toBeVisible();
  });

  test('rota inexistente mostra página não encontrada', async ({ page }) => {
    await page.goto('/nao-existe');
    await expect(page.getByText('Página não encontrada')).toBeVisible();
  });
});
