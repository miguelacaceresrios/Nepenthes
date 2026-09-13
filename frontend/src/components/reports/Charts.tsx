import { Bar, BarChart, CartesianGrid, ComposedChart, LabelList, Line, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import type { PaymentMethodBreakdown, ReportGranularity, SalesPeriodPoint, TopProductRow } from '@/lib/api';
import { formatCompactMoney, formatDate, formatNumber, formatPercent, type LocaleSettings } from '@/lib/format';
import { PAYMENT_METHOD_LABELS } from '@/lib/labels';

// Paleta categórica validada (slots 1 y 2) y cromo recesivo; ver global.css.
const SERIES_1 = '#2a78d6';
const SERIES_2 = '#eb6834';
const GRID = '#e1e0d9';
const AXIS_TEXT = '#898781';
const SURFACE = '#fcfcfb';

const AXIS_TICK = { fill: AXIS_TEXT, fontSize: 12 };

function periodLabel(date: string, granularity: ReportGranularity): string {
  if (granularity === 'Month') return formatDate(date, { month: 'short', year: '2-digit' });
  return formatDate(date, { day: 'numeric', month: 'short' });
}

function LegendKey({ color, label, variant }: { color: string; label: string; variant: 'bar' | 'line' }) {
  return (
    <span className="inline-flex items-center gap-1.5 text-xs text-stone-600">
      <span className={variant === 'bar' ? 'size-2.5 rounded-sm' : 'h-0.5 w-3.5 rounded-full'} style={{ backgroundColor: color }} aria-hidden />
      {label}
    </span>
  );
}

interface SalesTrendChartProps {
  data: SalesPeriodPoint[];
  granularity: ReportGranularity;
  settings: LocaleSettings;
  money: (value: number) => string;
}

/** Ingresos (columnas) y ganancia bruta (línea) sobre un único eje monetario. */
export function SalesTrendChart({ data, granularity, settings, money }: SalesTrendChartProps) {
  return (
    <figure>
      <div className="mb-2 flex gap-4 px-1">
        <LegendKey color={SERIES_1} label="Ingresos" variant="bar" />
        <LegendKey color={SERIES_2} label="Ganancia bruta" variant="line" />
      </div>
      <div className="h-72" aria-hidden>
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap="20%">
            <CartesianGrid vertical={false} stroke={GRID} />
            <XAxis
              dataKey="periodStart"
              tickFormatter={(value: string) => periodLabel(value, granularity)}
              tick={AXIS_TICK}
              tickLine={false}
              axisLine={{ stroke: GRID }}
              minTickGap={16}
            />
            <YAxis tickFormatter={(value: number) => formatCompactMoney(value, settings)} tick={AXIS_TICK} tickLine={false} axisLine={false} width={72} />
            <Tooltip
              cursor={{ fill: 'rgba(137, 135, 129, 0.08)' }}
              content={({ active, payload, label }) => {
                const point = payload?.[0]?.payload as SalesPeriodPoint | undefined;
                if (!active || !point) return null;
                return (
                  <div className="rounded-lg bg-white px-3 py-2 text-xs shadow-lg ring-1 ring-stone-200">
                    <p className="mb-1 font-medium text-stone-900">{periodLabel(String(label), granularity)}</p>
                    <p className="flex items-center justify-between gap-6 text-stone-600">
                      <LegendKey color={SERIES_1} label="Ingresos" variant="bar" />
                      <span className="font-medium text-stone-900 tabular">{money(point.revenue)}</span>
                    </p>
                    <p className="flex items-center justify-between gap-6 text-stone-600">
                      <LegendKey color={SERIES_2} label="Ganancia bruta" variant="line" />
                      <span className="font-medium text-stone-900 tabular">{money(point.grossProfit)}</span>
                    </p>
                    <p className="mt-1 text-stone-500">
                      {formatNumber(point.salesCount)} ventas · {formatNumber(point.unitsSold)} unidades
                    </p>
                  </div>
                );
              }}
            />
            <Bar dataKey="revenue" name="Ingresos" fill={SERIES_1} radius={[4, 4, 0, 0]} maxBarSize={24} />
            <Line
              dataKey="grossProfit"
              name="Ganancia bruta"
              type="monotone"
              stroke={SERIES_2}
              strokeWidth={2}
              dot={false}
              activeDot={{ r: 4, fill: SERIES_2, stroke: SURFACE, strokeWidth: 2 }}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
      <table className="sr-only">
        <caption>Ingresos y ganancia bruta por periodo</caption>
        <thead>
          <tr>
            <th>Periodo</th>
            <th>Ingresos</th>
            <th>Ganancia bruta</th>
          </tr>
        </thead>
        <tbody>
          {data.map((point) => (
            <tr key={point.periodStart}>
              <td>{periodLabel(point.periodStart, granularity)}</td>
              <td>{money(point.revenue)}</td>
              <td>{money(point.grossProfit)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </figure>
  );
}

/** Ranking de unidades vendidas: una sola serie, valor al final de cada barra. */
export function TopProductsChart({ data, money }: { data: TopProductRow[]; money: (value: number) => string }) {
  const height = Math.max(data.length * 40, 120);

  return (
    <figure>
      <div style={{ height }} aria-hidden>
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} layout="vertical" margin={{ top: 0, right: 40, bottom: 0, left: 0 }}>
            <XAxis type="number" hide />
            <YAxis
              type="category"
              dataKey="productName"
              width={200}
              tick={{ fill: '#52514e', fontSize: 12 }}
              tickLine={false}
              axisLine={false}
              tickFormatter={(value: string) => (value.length > 28 ? `${value.slice(0, 27)}…` : value)}
            />
            <Tooltip
              cursor={{ fill: 'rgba(137, 135, 129, 0.08)' }}
              content={({ active, payload }) => {
                const row = payload?.[0]?.payload as TopProductRow | undefined;
                if (!active || !row) return null;
                return (
                  <div className="rounded-lg bg-white px-3 py-2 text-xs shadow-lg ring-1 ring-stone-200">
                    <p className="font-medium text-stone-900">{row.productName}</p>
                    <p className="text-stone-600">
                      {formatNumber(row.unitsSold)} unidades · {money(row.revenue)}
                    </p>
                    <p className="text-stone-500">Ganancia bruta {money(row.grossProfit)}</p>
                  </div>
                );
              }}
            />
            <Bar dataKey="unitsSold" fill={SERIES_1} radius={[0, 4, 4, 0]} barSize={20}>
              <LabelList dataKey="unitsSold" position="right" fill="#52514e" fontSize={12} />
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>
      <table className="sr-only">
        <caption>Productos más vendidos</caption>
        <tbody>
          {data.map((row) => (
            <tr key={row.productId}>
              <td>{row.productName}</td>
              <td>{row.unitsSold} unidades</td>
            </tr>
          ))}
        </tbody>
      </table>
    </figure>
  );
}

/** Parte de un todo con tres categorías: barras-medidor con etiqueta y porcentaje explícitos. */
export function PaymentMethodBars({ data, money }: { data: PaymentMethodBreakdown[]; money: (value: number) => string }) {
  return (
    <ul className="space-y-4">
      {data.map((row) => (
        <li key={row.paymentMethod}>
          <div className="mb-1 flex items-baseline justify-between gap-3 text-sm">
            <span className="font-medium text-stone-800">{PAYMENT_METHOD_LABELS[row.paymentMethod]}</span>
            <span className="text-stone-600 tabular">
              {money(row.revenue)} · {formatPercent(row.revenueSharePercent)}
            </span>
          </div>
          <div className="h-2 overflow-hidden rounded-full bg-brand-100">
            <div className="h-full rounded-full" style={{ width: `${Math.min(row.revenueSharePercent, 100)}%`, backgroundColor: SERIES_1 }} />
          </div>
          <p className="mt-0.5 text-xs text-stone-500">{formatNumber(row.salesCount)} ventas</p>
        </li>
      ))}
    </ul>
  );
}
