import { expect, test } from '@playwright/test';
import { entrarComoAdmin, entrarComoCajero, producto } from './apoyo';

test('un cajero vende con efectivo, imprime el ticket y anula la venta', async ({ page }) => {
  await entrarComoCajero(page);
  const antes = await producto(page.request, 'AGU-600');

  // Como el lector de código de barras: escribe el código y envía Enter.
  const buscador = page.getByPlaceholder(/escanear código/);
  for (let i = 0; i < 2; i++) {
    await buscador.fill('7702000000011');
    await buscador.press('Enter');
  }
  await page.getByLabel('Recibido').fill('10000');
  await page.getByRole('button', { name: /^Cobrar/ }).click();

  const recibo = page.getByRole('dialog', { name: 'Venta registrada' });
  await expect(recibo.getByText(/Cambio:.*5\.000/)).toBeVisible();
  const numero = (await recibo.locator('p').first().innerText()).trim();
  expect((await producto(page.request, 'AGU-600')).currentStock).toBe(antes.currentStock - 2);
  await recibo.getByRole('button', { name: 'Nueva venta' }).click();

  await page.goto('/ventas');
  const ticket = await page.request.get((await page.getByRole('link', { name: `Ticket de ${numero}` }).getAttribute('href'))!);
  expect(ticket.headers()['content-type']).toContain('application/pdf');
  expect((await ticket.body()).subarray(0, 5).toString()).toBe('%PDF-');

  await page.getByRole('button', { name: `Anular ${numero}` }).click();
  const anular = page.getByRole('dialog', { name: `Anular venta ${numero}` });
  await anular.getByLabel('Motivo').fill('El cliente cambió de opinión');
  await anular.getByRole('button', { name: 'Anular venta' }).click();
  await expect(page.getByRole('row', { name: new RegExp(numero) }).getByText('Anulada')).toBeVisible();
  expect((await producto(page.request, 'AGU-600')).currentStock).toBe(antes.currentStock);
});

test('un cajero no puede entrar a la administración', async ({ page }) => {
  await entrarComoCajero(page);
  expect((await page.request.get('/api/users')).status()).toBe(403);
  await page.goto('/admin/dashboard');
  await expect(page).not.toHaveURL(/admin/);
});

test('varias cajas venden lo mismo a la vez: se vende todo lo que hay y nada más', async ({ page }) => {
  await entrarComoAdmin(page);
  const inicial = await producto(page.request, 'VIT-500-ENE');
  expect(inicial.currentStock).toBeGreaterThan(0);

  // Doce ventas simultáneas, con stock para unas pocas.
  const porVenta = Math.max(1, Math.floor(inicial.currentStock / 5));
  const caben = Math.min(12, Math.floor(inicial.currentStock / porVenta));
  const respuestas = await Promise.all(
    Array.from({ length: 12 }, () =>
      page.request.post('/api/sales', {
        data: { items: [{ productId: inicial.id, quantity: porVenta }], paymentMethod: 'Card', amountReceived: null, replacesSaleId: null },
      }),
    ),
  );

  const rechazos = await Promise.all(respuestas.filter((r) => !r.ok()).map(async (r) => ((await r.json()) as { code: string }).code));
  expect(rechazos).toEqual(Array(12 - caben).fill('inventory.insufficient_stock'));
  expect((await producto(page.request, 'VIT-500-ENE')).currentStock).toBe(inicial.currentStock - porVenta * caben);
});
