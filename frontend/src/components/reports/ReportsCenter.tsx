import { useQuery } from '@tanstack/react-query';
import { FileSpreadsheet, FileText } from 'lucide-react';
import { useState, type ReactNode } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Button, buttonClasses } from '@/components/ui/Button';
import { DataTable, type Column } from '@/components/ui/DataTable';
import { Card, EmptyState, Spinner, StatCard } from '@/components/ui/Display';
import { DateRangeFilter, FilterField, Tabs, type DateRange } from '@/components/ui/Filters';
import { Select } from '@/components/ui/Form';
import {
  api,
  type ExportFormat,
  type InventoryRotationReport,
  type LowStockRow,
  type ProfitReport,
  type ReportGranularity,
  type ReportKind,
  type SalesPeriodPoint,
  type TopProductRow,
} from '@/lib/api';
import { ensureSession, errorMessage } from '@/lib/api/client';
import { addDays, formatDate, formatNumber, formatPercent, todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { MOVEMENT_TYPE_LABELS, PAYMENT_METHOD_LABELS } from '@/lib/labels';
import { toast } from '@/lib/toast';
import { SalesTrendChart, TopProductsChart } from './Charts';
import { granularityFor } from './Dashboard';

type TabId = 'sales' | 'top-products' | 'profit' | 'rotation' | 'low-stock';

const TABS: Array<{ id: TabId; label: string; kind: ReportKind }> = [
  { id: 'sales', label: 'Ventas', kind: 'Sales' },
  { id: 'top-products', label: 'Más vendidos', kind: 'TopProducts' },
  { id: 'profit', label: 'Ganancias', kind: 'Profit' },
  { id: 'rotation', label: 'Rotación de inventario', kind: 'InventoryRotation' },
  { id: 'low-stock', label: 'Bajo stock', kind: 'LowStock' },
];

const GRANULARITY_LABELS: Record<ReportGranularity, string> = { Day: 'Por día', Week: 'Por semana', Month: 'Por mes' };

function ReportsCenterContent({ initialTab }: { initialTab?: string }) {
  const { settings } = useSettings();
  const today = todayIn(settings.timeZoneId);
  const [tab, setTab] = useState<TabId>(TABS.some((item) => item.id === initialTab) ? (initialTab as TabId) : 'sales');
  const [range, setRange] = useState<DateRange>({ from: addDays(today, -29), to: today });
  const [granularity, setGranularity] = useState<ReportGranularity>(granularityFor(range));
  const [top, setTop] = useState(10);
  const [exporting, setExporting] = useState<ExportFormat | null>(null);

  const kind = TABS.find((item) => item.id === tab)!.kind;
  const query = { ...range, granularity, top };

  function changeTab(next: TabId) {
    setTab(next);
    window.history.replaceState(null, '', `?tab=${next}`);
  }

  async function exportReport(format: ExportFormat) {
    setExporting(format);
    try {
      await ensureSession();
      window.location.assign(api.reports.exportUrl(kind, format, query));
    } catch (exception) {
      toast.error(errorMessage(exception));
    } finally {
      window.setTimeout(() => setExporting(null), 1500);
    }
  }

  return (
    <Card>
      <div className="px-4 pt-2">
        <Tabs tabs={TABS} value={tab} onChange={changeTab} />
      </div>
      <div className="flex flex-wrap items-end gap-3 border-b border-stone-100 p-4">
        {tab !== 'low-stock' && (
          <DateRangeFilter
            value={range}
            today={today}
            onChange={(value) => {
              setRange(value);
              setGranularity(granularityFor(value));
            }}
          />
        )}
        {tab === 'sales' && (
          <FilterField label="Agrupar">
            <Select value={granularity} onChange={(event) => setGranularity(event.target.value as ReportGranularity)}>
              {Object.entries(GRANULARITY_LABELS).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </FilterField>
        )}
        {tab === 'top-products' && (
          <FilterField label="Mostrar">
            <Select value={top} onChange={(event) => setTop(Number(event.target.value))}>
              {[10, 20, 50].map((value) => (
                <option key={value} value={value}>
                  Top {value}
                </option>
              ))}
            </Select>
          </FilterField>
        )}
        <div className="ml-auto flex gap-2">
          <Button variant="secondary" onClick={() => exportReport('Xlsx')} loading={exporting === 'Xlsx'} icon={<FileSpreadsheet className="size-4" />}>
            Excel
          </Button>
          <Button variant="secondary" onClick={() => exportReport('Pdf')} loading={exporting === 'Pdf'} icon={<FileText className="size-4" />}>
            PDF
          </Button>
        </div>
      </div>

      {tab === 'sales' && <SalesReportView query={query} />}
      {tab === 'top-products' && <TopProductsView query={query} />}
      {tab === 'profit' && <ProfitView query={query} />}
      {tab === 'rotation' && <RotationView query={query} />}
      {tab === 'low-stock' && <LowStockView />}
    </Card>
  );
}

type ViewProps = { query: DateRange & { granularity: ReportGranularity; top: number } };

function Section({ children }: { children: ReactNode }) {
  return <div className="space-y-4 p-4">{children}</div>;
}

function SalesReportView({ query }: ViewProps) {
  const { settings, money } = useSettings();
  const report = useQuery({ queryKey: ['reports', 'sales', query], queryFn: () => api.reports.sales(query), placeholderData: (previous) => previous });
  if (!report.data) return <Spinner />;
  const { summary, series, paymentMethods } = report.data;

  const columns: Column<SalesPeriodPoint>[] = [
    { header: query.granularity === 'Week' ? 'Semana desde' : query.granularity === 'Month' ? 'Mes' : 'Día', cell: (point) => formatDate(point.periodStart, query.granularity === 'Month' ? { month: 'long', year: 'numeric' } : { dateStyle: 'medium' }) },
    { header: 'Ventas', align: 'right', cell: (point) => formatNumber(point.salesCount) },
    { header: 'Unidades', align: 'right', cell: (point) => formatNumber(point.unitsSold) },
    { header: 'Ingresos', align: 'right', cell: (point) => money(point.revenue) },
    { header: 'Ganancia bruta', align: 'right', cell: (point) => money(point.grossProfit) },
  ];

  return (
    <Section>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard label="Ingresos" value={money(summary.revenue)} />
        <StatCard label="Ganancia bruta" value={money(summary.grossProfit)} hint={`Margen ${formatPercent(summary.grossMarginPercent)}`} />
        <StatCard label="Ventas" value={formatNumber(summary.salesCount)} hint={`${formatNumber(summary.unitsSold)} unidades`} />
        <StatCard label="Ticket promedio" value={money(summary.averageTicket)} />
      </div>
      {summary.salesCount > 0 && <SalesTrendChart data={series} granularity={query.granularity} settings={settings} money={money} />}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        <div className="overflow-hidden rounded-lg ring-1 ring-stone-200 lg:col-span-2">
          <DataTable columns={columns} rows={series} rowKey={(point) => point.periodStart} />
        </div>
        <div className="overflow-hidden rounded-lg ring-1 ring-stone-200">
          <table className="min-w-full divide-y divide-stone-200 text-sm">
            <thead className="bg-stone-50 text-xs font-semibold tracking-wide text-stone-600 uppercase">
              <tr>
                <th className="px-4 py-2.5 text-left">Método</th>
                <th className="px-4 py-2.5 text-right">Ingresos</th>
                <th className="px-4 py-2.5 text-right">%</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100 bg-white">
              {paymentMethods.map((row) => (
                <tr key={row.paymentMethod}>
                  <td className="px-4 py-2.5">
                    {PAYMENT_METHOD_LABELS[row.paymentMethod]} <span className="text-xs text-stone-500">({row.salesCount})</span>
                  </td>
                  <td className="px-4 py-2.5 text-right tabular">{money(row.revenue)}</td>
                  <td className="px-4 py-2.5 text-right tabular">{formatPercent(row.revenueSharePercent)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </Section>
  );
}

function TopProductsView({ query }: ViewProps) {
  const { money } = useSettings();
  const report = useQuery({ queryKey: ['reports', 'top', query], queryFn: () => api.reports.topProducts(query), placeholderData: (previous) => previous });
  if (!report.data) return <Spinner />;
  const products = report.data.products;

  if (products.length === 0) return <EmptyState title="Sin ventas en este periodo" />;

  const columns: Column<TopProductRow>[] = [
    { header: '#', cell: (row) => products.indexOf(row) + 1 },
    { header: 'Producto', cell: (row) => <span className="font-medium text-stone-900">{row.productName}</span> },
    { header: 'Categoría', cell: (row) => row.categoryName },
    { header: 'Unidades', align: 'right', cell: (row) => formatNumber(row.unitsSold) },
    { header: 'Ingresos', align: 'right', cell: (row) => money(row.revenue) },
    { header: 'Ganancia bruta', align: 'right', cell: (row) => money(row.grossProfit) },
    { header: '% ingresos', align: 'right', cell: (row) => formatPercent(row.revenueSharePercent) },
  ];

  return (
    <Section>
      <TopProductsChart data={products.slice(0, 10)} money={money} />
      <div className="overflow-hidden rounded-lg ring-1 ring-stone-200">
        <DataTable columns={columns} rows={products} rowKey={(row) => row.productId} />
      </div>
    </Section>
  );
}

function ProfitView({ query }: ViewProps) {
  const { money, dateTime } = useSettings();
  const report = useQuery({ queryKey: ['reports', 'profit', query], queryFn: () => api.reports.profit(query), placeholderData: (previous) => previous });
  if (!report.data) return <Spinner />;
  const { summary, byCategory, losses }: ProfitReport = report.data;

  return (
    <Section>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <StatCard label="Ingresos" value={money(summary.revenue)} hint={`Costo de lo vendido ${money(summary.costOfGoodsSold)}`} />
        <StatCard label="Ganancia bruta" value={money(summary.grossProfit)} hint={`Margen bruto ${formatPercent(summary.grossMarginPercent)}`} />
        <StatCard label="Ganancia neta" value={money(summary.netProfit)} hint={`Margen neto ${formatPercent(summary.netMarginPercent)}`} />
      </div>
      <p className="rounded-lg bg-stone-50 px-4 py-3 text-sm text-stone-600 ring-1 ring-stone-200">
        <strong className="text-stone-800">Cómo se calcula:</strong> ganancia bruta = ingresos − costo de lo vendido (al costo del momento de la venta). Ganancia neta = bruta −
        mermas ({money(summary.wasteCost)}) − ajustes negativos de inventario ({money(summary.adjustmentLossCost)}). Las ventas anuladas no cuentan.
      </p>
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
        <div className="overflow-hidden rounded-lg ring-1 ring-stone-200">
          <p className="border-b border-stone-100 bg-white px-4 py-2.5 text-sm font-semibold">Por categoría</p>
          <DataTable
            columns={[
              { header: 'Categoría', cell: (row) => row.categoryName },
              { header: 'Ingresos', align: 'right', cell: (row) => money(row.revenue) },
              { header: 'Ganancia', align: 'right', cell: (row) => money(row.grossProfit) },
              { header: 'Margen', align: 'right', cell: (row) => formatPercent(row.grossMarginPercent) },
            ]}
            rows={byCategory}
            rowKey={(row) => row.categoryName}
            emptyTitle="Sin ventas"
          />
        </div>
        <div className="overflow-hidden rounded-lg ring-1 ring-stone-200">
          <p className="border-b border-stone-100 bg-white px-4 py-2.5 text-sm font-semibold">Mermas y ajustes negativos</p>
          <DataTable
            columns={[
              { header: 'Fecha', cell: (row) => <span className="whitespace-nowrap">{dateTime(row.occurredAt)}</span> },
              { header: 'Producto', cell: (row) => row.productName },
              { header: 'Tipo', cell: (row) => MOVEMENT_TYPE_LABELS[row.type] },
              { header: 'Cant.', align: 'right', cell: (row) => row.quantity },
              { header: 'Costo', align: 'right', cell: (row) => money(row.totalCost) },
            ]}
            rows={losses}
            rowKey={(row) => `${row.occurredAt}-${row.productId}`}
            emptyTitle="Sin pérdidas registradas"
          />
        </div>
      </div>
    </Section>
  );
}

function RotationView({ query }: ViewProps) {
  const { money } = useSettings();
  const report = useQuery({ queryKey: ['reports', 'rotation', query], queryFn: () => api.reports.inventoryRotation(query), placeholderData: (previous) => previous });
  if (!report.data) return <Spinner />;
  const data: InventoryRotationReport = report.data;

  return (
    <Section>
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <StatCard label="Valor actual del inventario" value={money(data.currentInventoryValue)} hint="Stock actual × costo promedio" />
        <StatCard label="Productos analizados" value={formatNumber(data.products.length)} />
        <StatCard label="Con bajo stock" value={formatNumber(data.products.filter((row) => row.isLowStock).length)} />
      </div>
      <p className="rounded-lg bg-stone-50 px-4 py-3 text-sm text-stone-600 ring-1 ring-stone-200">
        <strong className="text-stone-800">Rotación</strong> = costo de lo vendido ÷ inventario promedio a costo. Una rotación de 2 en 30 días significa que el stock se renovó
        dos veces; <strong className="text-stone-800">días de inventario</strong> estima cuántos días dura el stock al ritmo de venta del periodo.
      </p>
      <div className="overflow-hidden rounded-lg ring-1 ring-stone-200">
        <DataTable
          columns={[
            {
              header: 'Producto',
              cell: (row) => (
                <div>
                  <p className="font-medium text-stone-900">{row.productName}</p>
                  <p className="text-xs text-stone-500">{row.sku}</p>
                </div>
              ),
            },
            { header: 'Vendidas', align: 'right', cell: (row) => formatNumber(row.unitsSold) },
            { header: 'Stock inicial → final', align: 'right', cell: (row) => `${row.openingStock} → ${row.closingStock}` },
            { header: 'Inv. promedio', align: 'right', cell: (row) => money(row.averageInventoryValue) },
            { header: 'Rotación', align: 'right', cell: (row) => (row.turnoverRate === null ? '—' : formatNumber(row.turnoverRate, 2)) },
            { header: 'Días de inventario', align: 'right', cell: (row) => (row.daysOfInventory === null ? '—' : formatNumber(row.daysOfInventory, 1)) },
            { header: 'Stock actual', align: 'right', cell: (row) => <span className={row.isLowStock ? 'font-medium text-amber-800' : undefined}>{row.currentStock}</span> },
          ]}
          rows={data.products}
          rowKey={(row) => row.productId}
          emptyTitle="Sin productos"
        />
      </div>
    </Section>
  );
}

function LowStockView() {
  const { dateTime } = useSettings();
  const report = useQuery({ queryKey: ['reports', 'low-stock'], queryFn: api.reports.lowStock });
  if (!report.data) return <Spinner />;

  const columns: Column<LowStockRow>[] = [
    {
      header: 'Producto',
      cell: (row) => (
        <div>
          <p className="font-medium text-stone-900">{row.productName}</p>
          <p className="text-xs text-stone-500">
            {row.sku} · {row.brandName}
          </p>
        </div>
      ),
    },
    { header: 'Categoría', cell: (row) => row.categoryName },
    { header: 'Stock', align: 'right', cell: (row) => <span className={row.currentStock === 0 ? 'font-semibold text-red-700' : 'font-semibold text-amber-800'}>{row.currentStock}</span> },
    { header: 'Mínimo', align: 'right', cell: (row) => row.minimumStock },
    { header: 'Sugerido', align: 'right', cell: (row) => <span className="font-medium">{row.suggestedOrderQuantity}</span> },
    { header: 'En alerta desde', cell: (row) => (row.alertSince ? dateTime(row.alertSince) : '—') },
    {
      header: '',
      align: 'right',
      cell: (row) => (
        <a href={`/admin/compras/nueva?producto=${row.productId}`} className={buttonClasses('secondary', 'sm')}>
          Registrar compra
        </a>
      ),
    },
  ];

  return (
    <>
      <p className="border-b border-stone-100 px-4 py-3 text-sm text-stone-600">La cantidad sugerida lleva el stock al doble del mínimo configurado.</p>
      <DataTable columns={columns} rows={report.data} rowKey={(row) => row.productId} emptyTitle="Ningún producto está en bajo stock" emptyDescription="Todo el inventario activo está sobre su mínimo." />
    </>
  );
}

export default withProviders(ReportsCenterContent);
