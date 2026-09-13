import { useQuery } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { DataTable, type Column } from '@/components/ui/DataTable';
import { Card, StockBadge } from '@/components/ui/Display';
import { FilterField, SearchInput, Toolbar } from '@/components/ui/Filters';
import { Checkbox, Select } from '@/components/ui/Form';
import { api, type PosProduct } from '@/lib/api';
import { useSettings } from '@/lib/hooks';

function StockLookupContent() {
  const { money } = useSettings();
  const [search, setSearch] = useState('');
  const [categoryId, setCategoryId] = useState('');
  const [lowStockOnly, setLowStockOnly] = useState(false);

  const productsQuery = useQuery({ queryKey: ['products', 'pos'], queryFn: api.products.pos, refetchInterval: 60_000 });
  const categoriesQuery = useQuery({ queryKey: ['categories', 'active'], queryFn: () => api.categories.list(false) });

  const products = productsQuery.data ?? [];
  const filtered = useMemo(() => {
    const term = search.trim().toLowerCase();
    return (productsQuery.data ?? []).filter(
      (product) =>
        (!categoryId || product.categoryId === Number(categoryId)) &&
        (!lowStockOnly || product.isLowStock) &&
        (!term || product.name.toLowerCase().includes(term) || product.brandName.toLowerCase().includes(term) || product.sku.toLowerCase().includes(term) || product.barcode === term),
    );
  }, [productsQuery.data, search, categoryId, lowStockOnly]);

  const lowCount = products.filter((product) => product.isLowStock).length;

  const columns: Column<PosProduct>[] = [
    {
      header: 'Producto',
      cell: (product) => (
        <div>
          <p className="font-medium text-stone-900">{product.name}</p>
          <p className="text-xs text-stone-500">
            {product.sku} · {product.brandName}
          </p>
        </div>
      ),
    },
    { header: 'Categoría', cell: (product) => product.categoryName },
    { header: 'Precio', align: 'right', cell: (product) => money(product.salePrice) },
    { header: 'Mínimo', align: 'right', cell: (product) => `${product.minimumStock} ${product.unitOfMeasureAbbreviation}` },
    { header: 'Stock', align: 'right', cell: (product) => <StockBadge stock={product.currentStock} minimum={product.minimumStock} /> },
  ];

  return (
    <Card>
      <Toolbar>
        <SearchInput value={search} onChange={setSearch} placeholder="Buscar producto, marca o código" autoFocus />
        <FilterField label="Categoría">
          <Select value={categoryId} onChange={(event) => setCategoryId(event.target.value)}>
            <option value="">Todas</option>
            {(categoriesQuery.data ?? []).map((category) => (
              <option key={category.id} value={category.id}>
                {category.name}
              </option>
            ))}
          </Select>
        </FilterField>
        <Checkbox label={`Solo bajo stock (${lowCount})`} checked={lowStockOnly} onChange={(event) => setLowStockOnly(event.target.checked)} className="h-10" />
      </Toolbar>
      <DataTable
        columns={columns}
        rows={productsQuery.data ? filtered : undefined}
        rowKey={(product) => product.id}
        loading={productsQuery.isLoading}
        emptyTitle="No hay productos que coincidan"
      />
    </Card>
  );
}

export default withProviders(StockLookupContent);
