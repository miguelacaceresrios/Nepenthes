import { z } from 'zod';

const PASSWORD_RULES = z
  .string()
  .min(8, 'Mínimo 8 caracteres.')
  .max(64, 'Máximo 64 caracteres.')
  .regex(/[A-Za-zÁÉÍÓÚáéíóúÑñ]/, 'Debe contener al menos una letra.')
  .regex(/[0-9]/, 'Debe contener al menos un número.');

const requiredText = (max: number, message = 'Este campo es obligatorio.') => z.string().trim().min(1, message).max(max, `Máximo ${max} caracteres.`);
const optionalText = (max: number) => z.string().trim().max(max, `Máximo ${max} caracteres.`);
const money = (label: string) =>
  z.number({ error: `Ingresa ${label}.` }).min(0, `${label[0]!.toUpperCase()}${label.slice(1)} no puede ser negativo.`).max(100_000_000, 'Valor demasiado alto.');
const wholeNumber = (label: string, min = 0) =>
  z.number({ error: `Ingresa ${label}.` }).int('Debe ser un número entero.').min(min, `Debe ser mayor o igual a ${min}.`).max(100_000, 'Valor demasiado alto.');
const selection = (label: string) => z.number({ error: `Selecciona ${label}.` }).int().positive(`Selecciona ${label}.`);

export const loginSchema = z.object({
  username: requiredText(40, 'Ingresa tu usuario.'),
  password: z.string().min(1, 'Ingresa tu contraseña.'),
});

export const changePasswordSchema = z
  .object({
    currentPassword: z.string().min(1, 'Ingresa tu contraseña actual.'),
    newPassword: PASSWORD_RULES,
    confirmPassword: z.string(),
  })
  .refine((values) => values.newPassword === values.confirmPassword, { path: ['confirmPassword'], message: 'Las contraseñas no coinciden.' })
  .refine((values) => values.newPassword !== values.currentPassword, { path: ['newPassword'], message: 'Debe ser distinta de la actual.' });

export const productSchema = z.object({
  sku: requiredText(30).regex(/^[A-Za-z0-9._-]+$/, 'Solo letras, números, punto, guion y guion bajo.'),
  barcode: optionalText(50).regex(/^[0-9A-Za-z-]*$/, 'Solo letras, números y guiones.'),
  name: requiredText(120),
  categoryId: selection('una categoría'),
  brandId: selection('una marca'),
  unitOfMeasureId: selection('una unidad'),
  costPrice: money('el precio de compra'),
  salePrice: money('el precio de venta'),
  minimumStock: wholeNumber('el stock mínimo'),
  initialStock: wholeNumber('el stock inicial'),
});

export const stockAdjustmentSchema = z.object({
  productId: selection('un producto'),
  kind: z.enum(['Entry', 'Exit', 'Waste', 'PhysicalCount']),
  quantity: wholeNumber('la cantidad'),
  reason: requiredText(250, 'Describe el motivo.').min(5, 'Mínimo 5 caracteres.'),
});

export const supplierSchema = z.object({
  name: requiredText(120),
  taxId: optionalText(20).regex(/^[0-9A-Za-z.\- ]*$/, 'Solo letras, números, puntos y guiones.'),
  contactName: optionalText(100),
  phone: optionalText(30).regex(/^[0-9+()\- ]*$/, 'Solo números, espacios y + ( ) -.'),
  email: z.union([z.literal(''), z.email('Correo no válido.').max(120)]),
  address: optionalText(200),
  notes: optionalText(500),
});

export const purchaseSchema = z
  .object({
    supplierId: selection('un proveedor'),
    supplierInvoiceNumber: optionalText(40),
    purchaseDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, 'Selecciona la fecha.'),
    notes: optionalText(500),
    items: z
      .array(
        z.object({
          productId: selection('un producto'),
          quantity: wholeNumber('la cantidad', 1),
          unitCost: money('el costo'),
        }),
      )
      .min(1, 'Agrega al menos un producto.'),
  })
  .refine((values) => new Set(values.items.map((item) => item.productId)).size === values.items.length, {
    path: ['items'],
    message: 'Un producto no puede repetirse en la misma compra.',
  });

/** Al editar no se envía contraseña; se restablece aparte. */
export const userFormSchema = (isNew: boolean) =>
  z.object({
    fullName: requiredText(100),
    username: requiredText(40).min(3, 'Mínimo 3 caracteres.').regex(/^[A-Za-z0-9._-]+$/, 'Solo letras, números, punto, guion y guion bajo.'),
    password: isNew ? PASSWORD_RULES : z.string().optional(),
    role: z.enum(['Admin', 'Cashier']),
  });

export const resetPasswordSchema = z.object({ newPassword: PASSWORD_RULES });

export const settingsSchema = z.object({
  businessName: requiredText(120),
  taxId: optionalText(30),
  address: optionalText(200),
  phone: optionalText(30),
  currencyCode: z.string().regex(/^[A-Za-z]{3}$/, 'Código ISO de 3 letras.'),
  timeZoneId: requiredText(60),
  ticketFooter: optionalText(250),
});

export const catalogItemSchema = z.object({
  name: requiredText(60),
  secondary: optionalText(250),
});

/** Convierte cadenas vacías de campos opcionales en null para la API. */
export function emptyToNull(value: string | undefined | null): string | null {
  const trimmed = value?.trim();
  return trimmed ? trimmed : null;
}
