import { expect, test } from '@playwright/test';
import { entrarComoAdmin, entrarSinTurno, producto } from './apoyo';

interface Turno {
  id: number;
  salesCount: number;
  expectedAmount: number | null;
}

test('un cajero abre su turno, vende, saca dinero y cierra con una diferencia', async ({ page }) => {
  await entrarSinTurno(page);
  await page.getByLabel('Base en efectivo').fill('50.000');
  await page.getByRole('button', { name: 'Abrir turno' }).click();

  const agua = await producto(page.request, 'AGU-600');
  await page.getByRole('button', { name: /Agua sin gas 600/ }).click();
  await page.getByLabel('Recibido').fill('10.000');
  await page.getByRole('button', { name: /^Cobrar/ }).click();
  await page.getByRole('button', { name: 'Nueva venta' }).click();

  await page.getByRole('button', { name: 'Entrada o salida' }).click();
  const salida = page.getByRole('dialog', { name: 'Entrada o salida de efectivo' });
  await salida.getByLabel('Monto').fill('20000');
  await salida.getByLabel('Motivo').fill('Pago del domicilio');
  await salida.getByRole('button', { name: 'Registrar' }).click();
  await expect(salida).toBeHidden();

  // Quien va a contar no recibe de la API cuánto debería haber.
  const actual = (await (await page.request.get('/api/cash-shifts/current')).json()) as Turno;
  expect(actual.expectedAmount).toBeNull();

  const esperado = 50_000 + agua.salePrice - 20_000;
  await page.getByRole('button', { name: 'Cerrar turno' }).click();
  const cierre = page.getByRole('dialog');
  await cierre.getByLabel('Efectivo contado').fill(String(esperado - 1_000));
  await cierre.getByRole('button', { name: 'Cerrar turno' }).click();
  await expect(cierre.getByText(/Faltan.*1\.000/)).toBeVisible();
  await cierre.getByRole('button', { name: 'Listo' }).click();
  await expect(page.getByRole('heading', { name: 'Abre tu turno de caja' })).toBeVisible();

  await page.goto('/caja');
  await expect(page.getByRole('row', { name: /T-\d+/ }).first()).toContainText(/1\.000/);
});

test('cerrar mientras entran ventas: cada venta queda en la cuenta o se rechaza', async ({ page }) => {
  await entrarComoAdmin(page);
  const agua = await producto(page.request, 'AGU-600');
  const turno = (await (await page.request.get('/api/cash-shifts/current')).json()) as Turno;
  const vender = (paymentMethod: string) =>
    page.request.post('/api/sales', { data: { items: [{ productId: agua.id, quantity: 1 }], paymentMethod, amountReceived: null, replacesSaleId: null } });

  const ventas = ['Cash', 'Card', 'Cash', 'Card', 'Cash', 'Card'].map(vender);
  const cierre = await page.request.post(`/api/cash-shifts/${turno.id}/close`, { data: { countedAmount: 0, note: null } });
  const respuestas = await Promise.all(ventas);
  expect(cierre.ok()).toBe(true);

  for (const rechazada of respuestas.filter((respuesta) => !respuesta.ok())) {
    expect(((await rechazada.json()) as { code: string }).code).toBe('cash_shift.required');
  }

  const cobradas = respuestas.map((respuesta, i) => respuesta.ok() && i % 2 === 0).filter(Boolean).length;
  const final = (await (await page.request.get(`/api/cash-shifts/${turno.id}`)).json()) as { shift: Turno };
  expect(final.shift.salesCount).toBe(turno.salesCount + respuestas.filter((respuesta) => respuesta.ok()).length);
  expect(final.shift.expectedAmount).toBe(100_000 + cobradas * agua.salePrice);
});
