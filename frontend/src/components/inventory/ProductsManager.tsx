import { useQuery, useQueryClient } from '@tanstack/react-query';
import { PackagePlus, Pencil, Power, SlidersHorizontal } from 'lucide-react';
import { useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { ConfirmDialog } from '@/components/ui/Dialogs';
import { Badge, Card, StockBadge } from '@/components/ui/Display';
import { FilterField, SearchInput, Toolbar } from '@/components/ui/Filters';
import { Checkbox, Select } from '@/components/ui/Form';
import { api, type Product } from '@/lib/api';
import { formatPercent } from '@/lib/format';
import { useDebouncedValue, useSettings } from '@/lib/hooks';
import { toast } from '@/lib/toast';
import { ProductFormDialog } from './ProductFormDialog';
import { StockAdjustmentDialog } from './StockAdjustmentDialog';

function ProductsManagerContent() {
  const { money } = useSettings();
  const queryClient = useQueryClient();

  const [search, setSearch] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [lowStockOnly, setLowStockOnly] = useState(false);
  const [includeInactive, setIncludeInactive] = useState(false);
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Product | null | undefined>(undefined);
  const [adjustingProductId, setAdjustingProductId] = useState<number | null>(null);
  const [togglingProduct, setTogglingProduct] = useState<Product | null>(null);

  const debouncedSearch = useDebouncedValue(search);
  const filters = { search: debouncedSearch, categoryId: categoryId ? Number(categoryId) : undefined, lowStockOnly, includeInactive, page, pageSize: 25 };

  const productsQuery = useQuery({ queryKey: ['products', 'admin', filters], queryFn: () => api.products.search(filters), placeholderData: (previous) => previous });
  const categoriesQuery = useQuery({ queryKey: ['categories', 'all'], queryFn: () => api.categories.list(true) });

  const refresh = () => queryClient.invalidateQueries({ queryKey: ['products'] });

  const columns: Column<Product>[] = [
    {
      header: 'Producto',
      cell: (product) => (
        <div className="min-w-48">
          <p className="font-medium text-stone-900">{product.name}</p>
          <p className="text-xs text-stone-500">
            {product.sku} · {product.brandName}
          </p>
        </div>
      ),
    },
    { header: 'Categoría', cell: (product) => product.categoryName },
    { header: 'Costo', align: 'right', cell: (product) => money(product.costPrice) },
    { header: 'Precio', align: 'right', cell: (product) => <span className="font-medium">{money(product.salePrice)}</span> },
    {
      header: 'Margen',
      align: 'right',
      cell: (product) => {
        const margin = product.salePrice > 0 ? ((product.salePrice - product.costPrice) / product.salePrice) * 100 : 0;
        return <span className={margin < 0 ? 'text-red-700' : undefined}>{formatPercent(margin)}</span>;
      },
    },
    { header: 'Stock', align: 'right', cell: (product) => <StockBadge stock={product.currentStock} minimum={product.minimumStock} /> },
    { header: 'Mín.', align: 'right', cell: (product) => product.minimumStock },
    { header: 'Estado', cell: (product) => (product.isActive ? <Badge tone="success">Activo</Badge> : <Badge>Inactivo</Badge>) },
    {
      header: 'Acciones',
      align: 'right',
      cell: (product) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setEditing(product)} icon={<Pencil className="size-4" />} aria-label={`Editar ${product.name}`} />
          <Button variant="ghost" size="sm" onClick={() => setAdjustingProductId(product.id)} disabled={!product.isActive} icon={<SlidersHorizontal className="size-4" />} aria-label={`Ajustar stock de ${product.name}`} />
          <Button variant="ghost" size="sm" onClick={() => setTogglingProduct(product)} icon={<Power className="size-4" />} aria-label={product.isActive ? `Desactivar ${product.name}` : `Activar ${product.name}`} />
        </div>
      ),
    },
  ];

  const result = productsQuery.data;

  return (
    <>
      <Card>
        <Toolbar>
          <SearchInput
            value={search}
            onChange={(value) => {
              setSearch(value);
              setPage(1);
            }}
            placeholder="Buscar por nombre, SKU o código de barras"
          />
          <FilterField label="Categoría">
            <Select value={categoryId} onChange={(event) => { setCategoryId(event.target.value); setPage(1); }}>
              <option value="">Todas</option>
              {(categoriesQuery.data ?? []).map((category) => (
                <option key={category.id} value={category.id}>
                  {category.name}
                </option>
              ))}
            </Select>
          </FilterField>
          <div className="flex h-10 items-center gap-4">
            <Checkbox label="Bajo stock" checked={lowStockOnly} onChange={(event) => { setLowStockOnly(event.target.checked); setPage(1); }} />
            <Checkbox label="Incluir inactivos" checked={includeInactive} onChange={(event) => { setIncludeInactive(event.target.checked); setPage(1); }} />
          </div>
          <Button className="ml-auto" onClick={() => setEditing(null)} icon={<PackagePlus className="size-4" />}>
            Nuevo producto
          </Button>
        </Toolbar>
        <DataTable
          columns={columns}
          rows={result?.items}
          rowKey={(product) => product.id}
          loading={productsQuery.isFetching}
          emptyTitle="No hay productos"
          emptyDescription="Ajusta los filtros o crea el primer producto."
          rowClassName={(product) => (product.isActive ? undefined : 'opacity-60')}
        />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <ProductFormDialog
        open={editing !== undefined}
        product={editing ?? null}
        onClose={() => setEditing(undefined)}
        onSaved={(product) => {
          toast.success(editing ? `"${product.name}" actualizado.` : `"${product.name}" creado.`);
          setEditing(undefined);
          void refresh();
        }}
      />

      <StockAdjustmentDialog
        open={adjustingProductId !== null}
        productId={adjustingProductId ?? undefined}
        onClose={() => setAdjustingProductId(null)}
        onSaved={(result) => {
          toast.success(`Ajuste registrado: stock ${result.stockBefore} → ${result.stockAfter}.`);
          setAdjustingProductId(null);
          void refresh();
          void queryClient.invalidateQueries({ queryKey: ['alerts'] });
        }}
      />

      <ConfirmDialog
        open={togglingProduct !== null}
        onClose={() => setTogglingProduct(null)}
        title={togglingProduct?.isActive ? 'Desactivar producto' : 'Activar producto'}
        description={
          togglingProduct?.isActive
            ? `"${togglingProduct.name}" dejará de aparecer en el punto de venta. Su historial se conserva.`
            : `"${togglingProduct?.name}" volverá a estar disponible para la venta.`
        }
        confirmLabel={togglingProduct?.isActive ? 'Desactivar' : 'Activar'}
        tone={togglingProduct?.isActive ? 'danger' : 'primary'}
        onConfirm={async () => {
          await api.products.setStatus(togglingProduct!.id, !togglingProduct!.isActive);
          await refresh();
        }}
      />
    </>
  );
}

export default withProviders(ProductsManagerContent);
