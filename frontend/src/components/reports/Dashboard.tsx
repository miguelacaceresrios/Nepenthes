import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, ArrowDownRight, ArrowUpRight, Minus } from 'lucide-react';
import { useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Card, EmptyState, Spinner, StatCard } from '@/components/ui/Display';
import { DateRangeFilter, type DateRange } from '@/components/ui/Filters';
import { api, type ReportGranularity } from '@/lib/api';
import { addDays, daysBetween, formatNumber, formatPercent, todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { PaymentMethodBars, SalesTrendChart, TopProductsChart } from './Charts';

export function granularityFor(range: DateRange): ReportGranularity {
  const days = daysBetween(range.from, range.to);
  if (days <= 31) return 'Day';
  if (days <= 120) return 'Week';
  return 'Month';
}

function Delta({ current, previous }: { current: number; previous: number }) {
  if (previous === 0) {
    return <span className="text-stone-500">Sin datos del periodo anterior</span>;
  }

  const change = ((current - previous) / Math.abs(previous)) * 100;
  const rounded = Math.round(change * 10) / 10;

  if (rounded === 0) {
    return (
      <span className="inline-flex items-center gap-1 text-stone-500">
        <Minus className="size-3.5" aria-hidden /> Igual que el periodo anterior
      </span>
    );
  }

  const up = rounded > 0;
  const Icon = up ? ArrowUpRight : ArrowDownRight;
  return (
    <span className={up ? 'inline-flex items-center gap-1 text-[#006300]' : 'inline-flex items-center gap-1 text-red-700'}>
      <Icon className="size-3.5" aria-hidden />
      {up ? '+' : ''}
      {formatPercent(rounded)} vs periodo anterior
    </span>
  );
}

function DashboardContent() {
  const { settings, money } = useSettings();
  const today = todayIn(settings.timeZoneId);
  const [range, setRange] = useState<DateRange>({ from: addDays(today, -29), to: today });
  const granularity = granularityFor(range);

  const dashboardQuery = useQuery({
    queryKey: ['reports', 'dashboard', range, granularity],
    queryFn: () => api.reports.dashboard({ ...range, granularity }),
    placeholderData: (previous) => previous,
  });

  const data = dashboardQuery.data;

  return (
    <div className="space-y-4">
      <DateRangeFilter value={range} today={today} onChange={setRange} />

      {!data ? (
        <Spinner />
      ) : (
        <div className={dashboardQuery.isFetching ? 'space-y-4 opacity-70 transition-opacity' : 'space-y-4'}>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard label="Ingresos" value={money(data.summary.revenue)} hint={<Delta current={data.summary.revenue} previous={data.previousSummary.revenue} />} />
            <StatCard
              label="Ganancia bruta"
              value={money(data.summary.grossProfit)}
              hint={`Margen ${formatPercent(data.summary.grossMarginPercent)} · costo ${money(data.summary.costOfGoodsSold)}`}
            />
            <StatCard
              label="Ganancia neta"
              value={money(data.summary.netProfit)}
              hint={`Mermas y ajustes: ${money(data.summary.wasteCost + data.summary.adjustmentLossCost)}`}
            />
            <StatCard
              label="Ventas"
              value={formatNumber(data.summary.salesCount)}
              hint={<Delta current={data.summary.salesCount} previous={data.previousSummary.salesCount} />}
            />
          </div>

          <div className="grid grid-cols-1 gap-4 xl:grid-cols-3">
            <Card title="Ventas en el tiempo" className="xl:col-span-2">
              <div className="p-4">
                {data.summary.salesCount === 0 ? (
                  <EmptyState title="Sin ventas en este periodo" />
                ) : (
                  <SalesTrendChart data={data.salesSeries} granularity={granularity} settings={settings} money={money} />
                )}
              </div>
            </Card>

            <div className="space-y-4">
              <Card title="Inventario">
                <div className="space-y-3 p-4">
                  <div className="flex items-start gap-3">
                    <span className={data.lowStockCount > 0 ? 'rounded-lg bg-amber-50 p-2 text-amber-700 ring-1 ring-amber-200' : 'rounded-lg bg-stone-50 p-2 text-stone-400 ring-1 ring-stone-200'}>
                      <AlertTriangle className="size-5" aria-hidden />
                    </span>
                    <div>
                      <p className="text-2xl font-semibold text-stone-900">{formatNumber(data.lowStockCount)}</p>
                      <p className="text-sm text-stone-600">{data.lowStockCount === 1 ? 'producto en bajo stock' : 'productos en bajo stock'}</p>
                    </div>
                  </div>
                  <a href="/admin/reportes?tab=low-stock" className="inline-block text-sm font-medium text-brand-700 hover:underline">
                    Ver qué reponer →
                  </a>
                </div>
              </Card>
              <Card title="Métodos de pago">
                <div className="p-4">
                  <PaymentMethodBars data={data.paymentMethods} money={money} />
                </div>
              </Card>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 xl:grid-cols-3">
            <Card title="Productos más vendidos" className="xl:col-span-2" actions={<a href="/admin/reportes?tab=top-products" className="text-sm font-medium text-brand-700 hover:underline">Ver ranking completo</a>}>
              <div className="p-4">
                {data.topProducts.length === 0 ? <EmptyState title="Sin ventas en este periodo" /> : <TopProductsChart data={data.topProducts} money={money} />}
              </div>
            </Card>
            <Card title="Resumen del periodo">
              <dl className="divide-y divide-stone-100 text-sm">
                {[
                  ['Unidades vendidas', formatNumber(data.summary.unitsSold)],
                  ['Ticket promedio', money(data.summary.averageTicket)],
                  ['Costo de lo vendido', money(data.summary.costOfGoodsSold)],
                  ['Mermas', money(data.summary.wasteCost)],
                  ['Ajustes negativos', money(data.summary.adjustmentLossCost)],
                  ['Margen neto', formatPercent(data.summary.netMarginPercent)],
                  ['Alertas de stock abiertas', formatNumber(data.openAlertCount)],
                ].map(([label, value]) => (
                  <div key={label} className="flex justify-between gap-3 px-4 py-2.5">
                    <dt className="text-stone-600">{label}</dt>
                    <dd className="font-medium text-stone-900 tabular">{value}</dd>
                  </div>
                ))}
              </dl>
            </Card>
          </div>
        </div>
      )}
    </div>
  );
}

export default withProviders(DashboardContent);
