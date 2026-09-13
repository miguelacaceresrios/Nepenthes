import { useQuery, useQueryClient } from '@tanstack/react-query';
import { SlidersHorizontal } from 'lucide-react';
import { useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { Badge, Card } from '@/components/ui/Display';
import { FilterField, Toolbar } from '@/components/ui/Filters';
import { Input, Select } from '@/components/ui/Form';
import { api, type InventoryMovement, type MovementType } from '@/lib/api';
import { todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { MOVEMENT_TYPE_LABELS } from '@/lib/labels';
import { toast } from '@/lib/toast';
import { StockAdjustmentDialog } from './StockAdjustmentDialog';

const MOVEMENT_TONES: Record<MovementType, 'success' | 'info' | 'warning' | 'danger' | 'neutral'> = {
  PurchaseReceipt: 'success',
  Sale: 'info',
  SaleVoid: 'neutral',
  PurchaseVoid: 'neutral',
  AdjustmentIn: 'success',
  AdjustmentOut: 'warning',
  Waste: 'danger',
};

function InventoryMovementsContent({ initialProductId }: { initialProductId?: number }) {
  const { settings, money, dateTime } = useSettings();
  const queryClient = useQueryClient();

  const [productId, setProductId] = useState(initialProductId ? String(initialProductId) : '');
  const [type, setType] = useState<MovementType | ''>('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [page, setPage] = useState(1);
  const [adjusting, setAdjusting] = useState(false);

  const filters = { productId: productId ? Number(productId) : undefined, type: type || undefined, from: from || undefined, to: to || undefined, page, pageSize: 30 };
  const movementsQuery = useQuery({ queryKey: ['movements', filters], queryFn: () => api.inventory.movements(filters), placeholderData: (previous) => previous });
  const productsQuery = useQuery({ queryKey: ['products', 'pos'], queryFn: api.products.pos });

  const updateFilter = <T,>(setter: (value: T) => void) => (value: T) => {
    setter(value);
    setPage(1);
  };

  const columns: Column<InventoryMovement>[] = [
    { header: 'Fecha', cell: (movement) => <span className="whitespace-nowrap">{dateTime(movement.occurredAt)}</span> },
    {
      header: 'Producto',
      cell: (movement) => (
        <div>
          <p className="font-medium text-stone-900">{movement.productName}</p>
          <p className="text-xs text-stone-500">{movement.sku}</p>
        </div>
      ),
    },
    { header: 'Tipo', cell: (movement) => <Badge tone={MOVEMENT_TONES[movement.type]}>{MOVEMENT_TYPE_LABELS[movement.type]}</Badge> },
    {
      header: 'Cantidad',
      align: 'right',
      cell: (movement) => (
        <span className={movement.quantity > 0 ? 'font-medium text-emerald-700' : 'font-medium text-stone-900'}>
          {movement.quantity > 0 ? `+${movement.quantity}` : movement.quantity}
        </span>
      ),
    },
    { header: 'Stock', align: 'right', cell: (movement) => <span className="text-stone-600">{movement.stockBefore} → <strong className="text-stone-900">{movement.stockAfter}</strong></span> },
    { header: 'Costo unit.', align: 'right', cell: (movement) => money(movement.unitCost) },
    {
      header: 'Detalle',
      cell: (movement) => (
        <div className="max-w-72 text-xs text-stone-600">
          {movement.saleNumber && <span className="font-medium text-stone-800">{movement.saleNumber} · </span>}
          {movement.purchaseId && <span className="font-medium text-stone-800">Compra #{movement.purchaseId} · </span>}
          {movement.reason}
        </div>
      ),
    },
    { header: 'Usuario', cell: (movement) => movement.userName },
  ];

  const result = movementsQuery.data;
  const today = todayIn(settings.timeZoneId);

  return (
    <>
      <Card>
        <Toolbar>
          <FilterField label="Producto" className="min-w-56">
            <Select value={productId} onChange={(event) => updateFilter(setProductId)(event.target.value)}>
              <option value="">Todos</option>
              {(productsQuery.data ?? []).map((product) => (
                <option key={product.id} value={product.id}>
                  {product.name}
                </option>
              ))}
            </Select>
          </FilterField>
          <FilterField label="Tipo">
            <Select value={type} onChange={(event) => updateFilter(setType)(event.target.value as MovementType | '')}>
              <option value="">Todos</option>
              {Object.entries(MOVEMENT_TYPE_LABELS).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </FilterField>
          <FilterField label="Desde">
            <Input type="date" value={from} max={to || today} onChange={(event) => updateFilter(setFrom)(event.target.value)} />
          </FilterField>
          <FilterField label="Hasta">
            <Input type="date" value={to} min={from} max={today} onChange={(event) => updateFilter(setTo)(event.target.value)} />
          </FilterField>
          <Button className="ml-auto" onClick={() => setAdjusting(true)} icon={<SlidersHorizontal className="size-4" />}>
            Registrar ajuste
          </Button>
        </Toolbar>
        <DataTable columns={columns} rows={result?.items} rowKey={(movement) => movement.id} loading={movementsQuery.isFetching} emptyTitle="Sin movimientos para estos filtros" />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <StockAdjustmentDialog
        open={adjusting}
        productId={productId ? Number(productId) : undefined}
        onClose={() => setAdjusting(false)}
        onSaved={(adjustment) => {
          toast.success(`Ajuste registrado: stock ${adjustment.stockBefore} → ${adjustment.stockAfter}.`);
          setAdjusting(false);
          void queryClient.invalidateQueries({ queryKey: ['movements'] });
          void queryClient.invalidateQueries({ queryKey: ['products'] });
          void queryClient.invalidateQueries({ queryKey: ['alerts'] });
        }}
      />
    </>
  );
}

export default withProviders(InventoryMovementsContent);
