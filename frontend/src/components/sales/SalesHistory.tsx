import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, Eye, Pencil, Printer } from 'lucide-react';
import { useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { Dialog } from '@/components/ui/Dialog';
import { ReasonDialog } from '@/components/ui/Dialogs';
import { Badge, Card, Spinner, StatCard } from '@/components/ui/Display';
import { DateRangeFilter, FilterField, Toolbar, type DateRange } from '@/components/ui/Filters';
import { Select } from '@/components/ui/Form';
import { api, type PaymentMethod, type SaleStatus, type SaleSummary } from '@/lib/api';
import { formatNumber, todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { PAYMENT_METHOD_LABELS, SALE_STATUS_LABELS } from '@/lib/labels';
import { toast } from '@/lib/toast';

type PendingAction = { kind: 'void' | 'correct'; sale: SaleSummary };

function SalesHistoryContent({ isAdmin, cashierVoidWindowMinutes }: { isAdmin: boolean; cashierVoidWindowMinutes: number }) {
  const { settings, money, dateTime } = useSettings();
  const queryClient = useQueryClient();
  const today = todayIn(settings.timeZoneId);

  const [range, setRange] = useState<DateRange>({ from: today, to: today });
  const [status, setStatus] = useState<SaleStatus | ''>('');
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod | ''>('');
  const [page, setPage] = useState(1);
  const [detailSaleId, setDetailSaleId] = useState<number | null>(null);
  const [pendingAction, setPendingAction] = useState<PendingAction | null>(null);

  const filters = { ...range, status: status || undefined, paymentMethod: paymentMethod || undefined, page, pageSize: 25 };
  const salesQuery = useQuery({ queryKey: ['sales', 'search', filters], queryFn: () => api.sales.search(filters), placeholderData: (previous) => previous });
  const detailQuery = useQuery({ queryKey: ['sales', detailSaleId], queryFn: () => api.sales.get(detailSaleId!), enabled: detailSaleId !== null });

  const result = salesQuery.data;

  async function voidSale(sale: SaleSummary, reason: string, thenCorrect: boolean) {
    await api.sales.void(sale.id, reason);
    await Promise.all([queryClient.invalidateQueries({ queryKey: ['sales'] }), queryClient.invalidateQueries({ queryKey: ['products'] })]);

    if (thenCorrect) {
      window.location.assign(`/pos?corrige=${sale.id}`);
    } else {
      toast.success(`Venta ${sale.number} anulada. El stock fue devuelto.`);
    }
  }

  const columns: Column<SaleSummary>[] = [
    { header: 'Venta', cell: (sale) => <span className="font-medium text-stone-900">{sale.number}</span> },
    { header: 'Fecha', cell: (sale) => <span className="whitespace-nowrap">{dateTime(sale.soldAt)}</span> },
    ...(isAdmin ? [{ header: 'Cajero', cell: (sale: SaleSummary) => sale.cashierName }] : []),
    { header: 'Pago', cell: (sale) => PAYMENT_METHOD_LABELS[sale.paymentMethod] },
    { header: 'Unid.', align: 'right', cell: (sale) => sale.unitCount },
    { header: 'Total', align: 'right', cell: (sale) => <span className={sale.status === 'Voided' ? 'text-stone-400 line-through' : 'font-medium'}>{money(sale.total)}</span> },
    { header: 'Estado', cell: (sale) => <Badge tone={sale.status === 'Voided' ? 'danger' : 'success'}>{SALE_STATUS_LABELS[sale.status]}</Badge> },
    {
      header: 'Acciones',
      align: 'right',
      cell: (sale) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setDetailSaleId(sale.id)} icon={<Eye className="size-4" />} aria-label={`Ver ${sale.number}`} />
          <a href={api.sales.ticketUrl(sale.id)} target="_blank" rel="noopener" className="inline-flex size-8 items-center justify-center rounded-lg text-stone-700 hover:bg-stone-100" aria-label={`Ticket de ${sale.number}`}>
            <Printer className="size-4" />
          </a>
          {sale.canVoid && (
            <>
              <Button variant="ghost" size="sm" onClick={() => setPendingAction({ kind: 'correct', sale })} icon={<Pencil className="size-4" />} aria-label={`Corregir ${sale.number}`} />
              <Button variant="ghost" size="sm" className="text-red-700 hover:bg-red-50" onClick={() => setPendingAction({ kind: 'void', sale })} icon={<Ban className="size-4" />} aria-label={`Anular ${sale.number}`} />
            </>
          )}
        </div>
      ),
    },
  ];

  const detail = detailQuery.data;

  return (
    <div className="space-y-4">
      {result && (
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <StatCard label="Total vendido" value={money(result.totals.completedTotal)} hint="Ventas completadas del periodo" />
          <StatCard label="Ventas completadas" value={formatNumber(result.totals.completedCount)} />
          <StatCard label="Ventas anuladas" value={formatNumber(result.totals.voidedCount)} />
        </div>
      )}

      <Card>
        <Toolbar>
          <DateRangeFilter
            value={range}
            today={today}
            onChange={(value) => {
              setRange(value);
              setPage(1);
            }}
          />
          <FilterField label="Estado">
            <Select value={status} onChange={(event) => { setStatus(event.target.value as SaleStatus | ''); setPage(1); }}>
              <option value="">Todos</option>
              <option value="Completed">Completadas</option>
              <option value="Voided">Anuladas</option>
            </Select>
          </FilterField>
          <FilterField label="Método de pago">
            <Select value={paymentMethod} onChange={(event) => { setPaymentMethod(event.target.value as PaymentMethod | ''); setPage(1); }}>
              <option value="">Todos</option>
              {Object.entries(PAYMENT_METHOD_LABELS).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </FilterField>
        </Toolbar>
        {!isAdmin && (
          <p className="border-b border-stone-100 bg-stone-50 px-4 py-2 text-xs text-stone-500">
            Puedes anular o corregir tus ventas durante los {cashierVoidWindowMinutes} minutos siguientes a registrarlas. Después, pide ayuda a un administrador.
          </p>
        )}
        <DataTable
          columns={columns}
          rows={result?.page.items}
          rowKey={(sale) => sale.id}
          loading={salesQuery.isFetching}
          emptyTitle="No hay ventas en este periodo"
          rowClassName={(sale) => (sale.status === 'Voided' ? 'bg-stone-50/60' : undefined)}
        />
        {result && <Pagination page={result.page.page} totalPages={result.page.totalPages} totalCount={result.page.totalCount} onPageChange={setPage} />}
      </Card>

      <Dialog open={detailSaleId !== null} onClose={() => setDetailSaleId(null)} title={detail ? `Venta ${detail.number}` : 'Venta'} size="md">
        {!detail ? (
          <Spinner />
        ) : (
          <div className="space-y-4 text-sm">
            <dl className="grid grid-cols-2 gap-x-4 gap-y-2">
              <dt className="text-stone-500">Fecha</dt>
              <dd>{dateTime(detail.soldAt)}</dd>
              <dt className="text-stone-500">Cajero</dt>
              <dd>{detail.cashierName}</dd>
              <dt className="text-stone-500">Método de pago</dt>
              <dd>{PAYMENT_METHOD_LABELS[detail.paymentMethod]}</dd>
              {detail.amountReceived !== null && (
                <>
                  <dt className="text-stone-500">Recibido / cambio</dt>
                  <dd>
                    {money(detail.amountReceived)} / {money(detail.changeGiven ?? 0)}
                  </dd>
                </>
              )}
              {detail.replacesSaleNumber && (
                <>
                  <dt className="text-stone-500">Corrige a</dt>
                  <dd>{detail.replacesSaleNumber}</dd>
                </>
              )}
            </dl>

            <table className="w-full">
              <thead className="border-b border-stone-200 text-xs text-stone-500">
                <tr>
                  <th className="py-1.5 text-left font-medium">Producto</th>
                  <th className="py-1.5 text-right font-medium">Cant.</th>
                  <th className="py-1.5 text-right font-medium">Precio</th>
                  <th className="py-1.5 text-right font-medium">Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-stone-100">
                {detail.items.map((item) => (
                  <tr key={item.productId}>
                    <td className="py-1.5">{item.productName}</td>
                    <td className="py-1.5 text-right tabular">{item.quantity}</td>
                    <td className="py-1.5 text-right tabular">{money(item.unitPrice)}</td>
                    <td className="py-1.5 text-right tabular">{money(item.lineTotal)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr className="border-t border-stone-200 font-semibold">
                  <td className="py-2" colSpan={3}>
                    Total
                  </td>
                  <td className="py-2 text-right tabular">{money(detail.total)}</td>
                </tr>
              </tfoot>
            </table>

            {detail.status === 'Voided' && (
              <div className="rounded-lg bg-red-50 p-3 text-red-900 ring-1 ring-red-200">
                <p className="font-medium">
                  Anulada por {detail.voidedByName} · {detail.voidedAt && dateTime(detail.voidedAt)}
                </p>
                <p className="mt-0.5">Motivo: {detail.voidReason}</p>
                {detail.replacedBySaleNumber && <p className="mt-0.5">Corregida con la venta {detail.replacedBySaleNumber}.</p>}
              </div>
            )}
          </div>
        )}
      </Dialog>

      <ReasonDialog
        open={pendingAction !== null}
        onClose={() => setPendingAction(null)}
        title={pendingAction?.kind === 'correct' ? `Corregir venta ${pendingAction.sale.number}` : `Anular venta ${pendingAction?.sale.number ?? ''}`}
        description={
          pendingAction?.kind === 'correct'
            ? 'La venta se anulará, el stock volverá al inventario y se abrirá el punto de venta con sus productos para registrarla de nuevo.'
            : `Se anulará la venta por ${pendingAction ? money(pendingAction.sale.total) : ''} y el stock volverá al inventario. Esta acción no se puede deshacer.`
        }
        confirmLabel={pendingAction?.kind === 'correct' ? 'Anular y corregir' : 'Anular venta'}
        onConfirm={(reason) => voidSale(pendingAction!.sale, reason, pendingAction!.kind === 'correct')}
      />
    </div>
  );
}

export default withProviders(SalesHistoryContent);
