import { expect, type APIRequestContext, type Cookie, type Page } from '@playwright/test';

const CLAVE_NUEVA = 'Clave67890';
const CAJERO = { usuario: 'cajero', clave: process.env.DEMO_CASHIER_PASSWORD ?? 'Cajero12345' };
const ADMIN = { usuario: 'admin', clave: process.env.ADMIN_PASSWORD ?? 'Admin12345' };

export interface Producto {
  id: number;
  sku: string;
  name: string;
  salePrice: number;
  currentStock: number;
}

export const entrarComoCajero = (page: Page) => entrar(page, CAJERO, /\/pos$/);
export const entrarComoAdmin = (page: Page) => entrar(page, ADMIN, /\/admin\/dashboard$/);

// El inicio de sesión admite 10 intentos por minuto: cada usuario entra una vez y sus cookies se reutilizan.
const sesiones = new Map<string, Cookie[]>();

/** El primer ingreso de cada usuario obliga a cambiar la contraseña temporal. */
async function entrar(page: Page, { usuario, clave }: { usuario: string; clave: string }, inicio: RegExp) {
  const guardada = sesiones.get(usuario);
  if (guardada) {
    await page.context().addCookies(guardada);
    await page.goto('/');
    await expect(page).toHaveURL(inicio);
    return;
  }

  await page.goto('/login');
  // Los formularios son islas de React: antes de hidratarse, enviarlos recarga la página.
  await page.waitForLoadState('networkidle');
  await page.getByLabel('Usuario').fill(usuario);
  await page.getByLabel('Contraseña').fill(clave);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/cambiar-contrasena/);
  await page.waitForLoadState('networkidle');
  await page.getByLabel('Contraseña actual').fill(clave);
  await page.getByLabel('Nueva contraseña', { exact: true }).fill(CLAVE_NUEVA);
  await page.getByLabel('Confirmar nueva contraseña').fill(CLAVE_NUEVA);
  await page.locator('form button[type=submit]').click();
  await expect(page).toHaveURL(inicio);
  sesiones.set(usuario, await page.context().cookies());
}

export async function producto(api: APIRequestContext, sku: string): Promise<Producto> {
  const respuesta = await api.get('/api/products/pos');
  expect(respuesta.ok()).toBe(true);
  const encontrado = ((await respuesta.json()) as Producto[]).find((item) => item.sku === sku);
  expect(encontrado, `falta ${sku} en el catálogo de ejemplo`).toBeDefined();
  return encontrado!;
}
