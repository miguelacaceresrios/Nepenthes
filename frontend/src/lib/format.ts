export interface LocaleSettings {
  currencyCode: string;
  currencyDecimals: number;
  timeZoneId: string;
}

const LOCALE_BY_CURRENCY: Record<string, string> = {
  COP: 'es-CO',
  MXN: 'es-MX',
  CLP: 'es-CL',
  PEN: 'es-PE',
  ARS: 'es-AR',
  UYU: 'es-UY',
  BOB: 'es-BO',
  PYG: 'es-PY',
  GTQ: 'es-GT',
  CRC: 'es-CR',
  DOP: 'es-DO',
  EUR: 'es-ES',
  USD: 'en-US',
};

const formatters = new Map<string, Intl.NumberFormat | Intl.DateTimeFormat>();

function cached<T extends Intl.NumberFormat | Intl.DateTimeFormat>(key: string, create: () => T): T {
  let formatter = formatters.get(key);
  if (!formatter) {
    formatter = create();
    formatters.set(key, formatter);
  }
  return formatter as T;
}

function localeFor(currencyCode: string): string {
  return LOCALE_BY_CURRENCY[currencyCode] ?? 'es-CO';
}

export function formatMoney(value: number, settings: LocaleSettings): string {
  const { currencyCode, currencyDecimals } = settings;
  return cached(
    `money:${currencyCode}:${currencyDecimals}`,
    () =>
      new Intl.NumberFormat(localeFor(currencyCode), {
        style: 'currency',
        currency: currencyCode,
        minimumFractionDigits: currencyDecimals,
        maximumFractionDigits: currencyDecimals,
      }),
  ).format(value);
}

export function formatCompactMoney(value: number, settings: LocaleSettings): string {
  return cached(
    `compact:${settings.currencyCode}`,
    () =>
      new Intl.NumberFormat(localeFor(settings.currencyCode), {
        style: 'currency',
        currency: settings.currencyCode,
        notation: 'compact',
        maximumFractionDigits: 1,
      }),
  ).format(value);
}

export function formatNumber(value: number, maximumFractionDigits = 0): string {
  return cached(`number:${maximumFractionDigits}`, () => new Intl.NumberFormat('es-CO', { maximumFractionDigits })).format(value);
}

/** Recibe el valor ya expresado en porcentaje (23.5 = 23,5 %). */
export function formatPercent(value: number): string {
  return `${formatNumber(value, 1)} %`;
}

export function formatDateTime(iso: string, timeZoneId: string): string {
  return cached(
    `datetime:${timeZoneId}`,
    () => new Intl.DateTimeFormat('es-CO', { dateStyle: 'short', timeStyle: 'short', timeZone: timeZoneId }),
  ).format(new Date(iso));
}

/** Formatea una fecha sin hora (yyyy-mm-dd) sin desplazarla por zona horaria. */
export function formatDate(date: string, options: Intl.DateTimeFormatOptions = { dateStyle: 'medium' }): string {
  const [year, month, day] = date.split('-').map(Number);
  return new Intl.DateTimeFormat('es-CO', { ...options, timeZone: 'UTC' }).format(new Date(Date.UTC(year!, month! - 1, day!)));
}

/** Fecha de hoy (yyyy-mm-dd) en la zona horaria del negocio. */
export function todayIn(timeZoneId: string): string {
  return cached(`iso-date:${timeZoneId}`, () => new Intl.DateTimeFormat('en-CA', { timeZone: timeZoneId })).format(new Date());
}

export function addDays(date: string, days: number): string {
  const [year, month, day] = date.split('-').map(Number);
  return new Date(Date.UTC(year!, month! - 1, day! + days)).toISOString().slice(0, 10);
}

export function startOfMonth(date: string): string {
  return `${date.slice(0, 7)}-01`;
}

export function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(`${to}T00:00:00Z`) - Date.parse(`${from}T00:00:00Z`)) / 86_400_000) + 1;
}

/**
 * Lee un monto escrito a mano. Sin decimales (COP), punto y coma solo separan miles: «10.000» son diez mil.
 * Con decimales, el último separador seguido de una o dos cifras es el decimal.
 */
export function parseMoney(text: string, decimals: number): number | null {
  const cleaned = text.replace(/[^\d.,]/g, '');
  if (!/\d/.test(cleaned)) return null;
  if (decimals === 0) return Number(cleaned.replace(/[.,]/g, ''));

  const match = /^(.*)[.,](\d{1,2})$/.exec(cleaned);
  return match ? Number(`${match[1]!.replace(/[.,]/g, '') || '0'}.${match[2]}`) : Number(cleaned.replace(/[.,]/g, ''));
}
