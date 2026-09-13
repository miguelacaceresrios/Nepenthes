import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Ban, ClipboardPlus, Eye } from 'lucide-react';
import { useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Button, buttonClasses } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { Dialog } from '@/components/ui/Dialog';
import { ReasonDialog } from '@/components/ui/Dialogs';
import { Badge, Card, Spinner } from '@/components/ui/Display';
import { FilterField, Toolbar } from '@/components/ui/Filters';
import { Input, Select } from '@/components/ui/Form';
import { api, type PurchaseStatus, type PurchaseSummary } from '@/lib/api';
import { formatDate } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { PURCHASE_STATUS_LABELS } from '@/lib/labels';
import { toast } from '@/lib/toast';

function PurchasesListContent() {
  const { money, dateTime } = useSettings();
  const queryClient = useQueryClient();

  const [supplierId, setSupplierId] = useState('');
  const [status, setStatus] = useState<PurchaseStatus | ''>('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [page, setPage] = useState(1);
  const [detailId, setDetailId] = useState<number | null>(null);
  const [voiding, setVoiding] = useState<PurchaseSummary | null>(null);

  const filters = { supplierId: supplierId ? Number(supplierId) : undefined, status: status || undefined, from: from || undefined, to: to || undefined, page, pageSize: 25 };
  const purchasesQuery = useQuery({ queryKey: ['purchases', filters], queryFn: () => api.purchases.search(filters), placeholderData: (previous) => previous });
  const suppliersQuery = useQuery({ queryKey: ['suppliers', 'options'], queryFn: api.suppliers.options });
  const detailQuery = useQuery({ queryKey: ['purchases', 'detail', detailId], queryFn: () => api.purchases.get(detailId!), enabled: detailId !== null });

  const columns: Column<PurchaseSummary>[] = [
    { header: '#', cell: (purchase) => <span className="font-medium text-stone-900">{purchase.id}</span> },
    { header: 'Fecha', cell: (purchase) => formatDate(purchase.purchaseDate) },
    { header: 'Proveedor', cell: (purchase) => purchase.supplierName },
    { header: 'Factura', cell: (purchase) => purchase.supplierInvoiceNumber ?? '—' },
    { header: 'Productos', align: 'right', cell: (purchase) => purchase.itemCount },
    { header: 'Total', align: 'right', cell: (purchase) => <span className={purchase.status === 'Voided' ? 'text-stone-400 line-through' : 'font-medium'}>{money(purchase.total)}</span> },
    { header: 'Estado', cell: (purchase) => <Badge tone={purchase.status === 'Voided' ? 'danger' : 'success'}>{PURCHASE_STATUS_LABELS[purchase.status]}</Badge> },
    { header: 'Registró', cell: (purchase) => purchase.registeredByName },
    {
      header: 'Acciones',
      align: 'right',
      cell: (purchase) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setDetailId(purchase.id)} icon={<Eye className="size-4" />} aria-label={`Ver compra ${purchase.id}`} />
          {purchase.status === 'Received' && (
            <Button variant="ghost" size="sm" className="text-red-700 hover:bg-red-50" onClick={() => setVoiding(purchase)} icon={<Ban className="size-4" />} aria-label={`Anular compra ${purchase.id}`} />
          )}
        </div>
      ),
    },
  ];

  const result = purchasesQuery.data;
  const detail = detailQuery.data;
  const resetPage = () => setPage(1);

  return (
    <>
      <Card>
        <Toolbar>
          <FilterField label="Proveedor" className="min-w-56">
            <Select value={supplierId} onChange={(event) => { setSupplierId(event.target.value); resetPage(); }}>
              <option value="">Todos</option>
              {(suppliersQuery.data ?? []).map((supplier) => (
                <option key={supplier.id} value={supplier.id}>
                  {supplier.name}
                </option>
              ))}
            </Select>
          </FilterField>
          <FilterField label="Estado">
            <Select value={status} onChange={(event) => { setStatus(event.target.value as PurchaseStatus | ''); resetPage(); }}>
              <option value="">Todos</option>
              <option value="Received">Recibidas</option>
              <option value="Voided">Anuladas</option>
            </Select>
          </FilterField>
          <FilterField label="Desde">
            <Input type="date" value={from} max={to || undefined} onChange={(event) => { setFrom(event.target.value); resetPage(); }} />
          </FilterField>
          <FilterField label="Hasta">
            <Input type="date" value={to} min={from || undefined} onChange={(event) => { setTo(event.target.value); resetPage(); }} />
          </FilterField>
          <a href="/admin/compras/nueva" className={buttonClasses('primary', 'md', 'ml-auto')}>
            <ClipboardPlus className="size-4" /> Registrar compra
          </a>
        </Toolbar>
        <DataTable
          columns={columns}
          rows={result?.items}
          rowKey={(purchase) => purchase.id}
          loading={purchasesQuery.isFetching}
          emptyTitle="No hay compras registradas"
          rowClassName={(purchase) => (purchase.status === 'Voided' ? 'bg-stone-50/60' : undefined)}
        />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <Dialog open={detailId !== null} onClose={() => setDetailId(null)} title={`Compra #${detailId ?? ''}`} size="lg">
        {!detail ? (
          <Spinner />
        ) : (
          <div className="space-y-4 text-sm">
            <dl className="grid grid-cols-1 gap-x-4 gap-y-2 sm:grid-cols-2">
              <div>
                <dt className="text-stone-500">Proveedor</dt>
                <dd className="font-medium">{detail.supplierName}</dd>
              </div>
              <div>
                <dt className="text-stone-500">Factura</dt>
                <dd>{detail.supplierInvoiceNumber ?? '—'}</dd>
              </div>
              <div>
                <dt className="text-stone-500">Fecha de compra</dt>
                <dd>{formatDate(detail.purchaseDate)}</dd>
              </div>
              <div>
                <dt className="text-stone-500">Registrada por</dt>
                <dd>
                  {detail.registeredByName} · {dateTime(detail.createdAt)}
                </dd>
              </div>
              {detail.notes && (
                <div className="sm:col-span-2">
                  <dt className="text-stone-500">Notas</dt>
                  <dd>{detail.notes}</dd>
                </div>
              )}
            </dl>
            <div className="overflow-x-auto">
              <table className="w-full">
                <thead className="border-b border-stone-200 text-xs text-stone-500">
                  <tr>
                    <th className="py-1.5 text-left font-medium">Producto</th>
                    <th className="py-1.5 text-right font-medium">Cant.</th>
                    <th className="py-1.5 text-right font-medium">Costo unit.</th>
                    <th className="py-1.5 text-right font-medium">Total</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-stone-100">
                  {detail.items.map((item) => (
                    <tr key={item.productId}>
                      <td className="py-1.5">
                        {item.productName} <span className="text-xs text-stone-500">{item.sku}</span>
                      </td>
                      <td className="py-1.5 text-right tabular">{item.quantity}</td>
                      <td className="py-1.5 text-right tabular">{money(item.unitCost)}</td>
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
            </div>
            {detail.status === 'Voided' && (
              <div className="rounded-lg bg-red-50 p-3 text-red-900 ring-1 ring-red-200">
                Anulada por {detail.voidedByName} · {detail.voidedAt && dateTime(detail.voidedAt)}. Motivo: {detail.voidReason}
              </div>
            )}
          </div>
        )}
      </Dialog>

      <ReasonDialog
        open={voiding !== null}
        onClose={() => setVoiding(null)}
        title={`Anular compra #${voiding?.id ?? ''}`}
        description="Se retirarán del inventario las unidades de esta compra. Si alguna ya se vendió, la anulación no será posible."
        confirmLabel="Anular compra"
        onConfirm={async (reason) => {
          await api.purchases.void(voiding!.id, reason);
          toast.success(`Compra #${voiding!.id} anulada.`);
          await Promise.all([queryClient.invalidateQueries({ queryKey: ['purchases'] }), queryClient.invalidateQueries({ queryKey: ['products'] })]);
        }}
      />
    </>
  );
}

export default withProviders(PurchasesListContent);
