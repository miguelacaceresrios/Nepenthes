import { expect, test, type Page } from '@playwright/test';
import { entrarComoAdmin, entrarComoCajero } from './apoyo';

// Capturas del README. Solo con CAPTURAS=1; quedan en e2e/capturas.
test.skip(!process.env.CAPTURAS, 'define CAPTURAS=1 para generarlas');

const guardar = async (page: Page, nombre: string) => {
  await page.waitForLoadState('networkidle');
  await page.waitForTimeout(1500); // animación de las gráficas
  await page.screenshot({ path: `capturas/${nombre}.png` });
};

test('punto de venta', async ({ page }) => {
  await entrarComoCajero(page);
  for (const nombre of [/Agua sin gas 600/, /Agua sin gas 600/, /Gatorade Naranja/, /Monster Energy/]) {
    await page.getByRole('button', { name: nombre }).first().click();
  }
  await page.getByLabel('Recibido').fill('20000');
  await expect(page.getByText('Cambio')).toBeVisible();
  await guardar(page, 'venta');
});

test('administración', async ({ page }) => {
  await entrarComoAdmin(page);
  for (const [ruta, nombre] of [['/admin/dashboard', 'resumen'], ['/admin/inventario', 'inventario'], ['/admin/reportes', 'reportes'], ['/admin/productos', 'productos']] as const) {
    await page.goto(ruta);
    await guardar(page, nombre);
  }
});
