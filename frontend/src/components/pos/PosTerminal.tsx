import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Banknote, CreditCard, Landmark, Minus, Plus, Printer, RotateCcw, ShoppingCart, Trash2, X } from 'lucide-react';
import { useCallback, useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react';
import { OpenShiftForm, ShiftActions, useCurrentShift } from '@/components/cash/CurrentShift';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { Dialog } from '@/components/ui/Dialog';
import { Badge, Spinner, StockBadge } from '@/components/ui/Display';
import { SearchInput } from '@/components/ui/Filters';
import { Input } from '@/components/ui/Form';
import { api, type PaymentMethod, type PosProduct, type SaleDetail } from '@/lib/api';
import { ApiError, errorMessage } from '@/lib/api/client';
import { cn } from '@/lib/cn';
import { parseMoney } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { PAYMENT_METHOD_LABELS } from '@/lib/labels';
import { newRequestId } from '@/lib/requestId';
import { toast } from '@/lib/toast';

interface CartLine {
  productId: number;
  quantity: number;
}

const PAYMENT_METHODS: Array<{ id: PaymentMethod; icon: typeof Banknote; shortcut: string }> = [
  { id: 'Cash', icon: Banknote, shortcut: 'F6' },
  { id: 'Transfer', icon: Landmark, shortcut: 'F7' },
  { id: 'Card', icon: CreditCard, shortcut: 'F8' },
];

function normalize(text: string): string {
  return text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
}

/** Montos sugeridos para pago en efectivo: exacto y redondeos a billetes habituales. */
function cashSuggestions(total: number, decimals: number): number[] {
  const denominations = decimals === 0 ? [1_000, 5_000, 10_000, 20_000, 50_000, 100_000] : [1, 5, 10, 20, 50, 100];
  const rounded = denominations.map((denomination) => Math.ceil(total / denomination) * denomination);
  return [...new Set([total, ...rounded])].filter((amount) => amount >= total).slice(0, 4);
}

function PosTerminalContent({ correctionSaleId }: { correctionSaleId?: number }) {
  const { settings, money } = useSettings();
  const queryClient = useQueryClient();
  const searchRef = useRef<HTMLInputElement>(null);

  const [search, setSearch] = useState('');
  const [categoryId, setCategoryId] = useState<number | null>(null);
  const [cart, setCart] = useState<CartLine[]>([]);
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('Cash');
  const [amountReceivedText, setAmountReceivedText] = useState('');
  const [completedSale, setCompletedSale] = useState<SaleDetail | null>(null);
  const [replacesSaleId, setReplacesSaleId] = useState<number | undefined>(correctionSaleId);

  const shiftQuery = useCurrentShift();
  const productsQuery = useQuery({ queryKey: ['products', 'pos'], queryFn: api.products.pos, refetchInterval: 60_000 });
  const categoriesQuery = useQuery({ queryKey: ['categories', 'active'], queryFn: () => api.categories.list(false) });
  const correctionQuery = useQuery({
    queryKey: ['sales', replacesSaleId],
    queryFn: () => api.sales.get(replacesSaleId!),
    enabled: replacesSaleId !== undefined,
  });

  const products = useMemo(() => productsQuery.data ?? [], [productsQuery.data]);
  const productById = useMemo(() => new Map(products.map((product) => [product.id, product])), [products]);

  const visibleProducts = useMemo(() => {
    const term = normalize(search.trim());
    return products.filter(
      (product) =>
        (categoryId === null || product.categoryId === categoryId) &&
        (!term ||
          normalize(product.name).includes(term) ||
          normalize(product.brandName).includes(term) ||
          product.sku.toLowerCase().includes(term) ||
          product.barcode === search.trim()),
    );
  }, [products, search, categoryId]);

  const lines = cart
    .map((line) => ({ ...line, product: productById.get(line.productId) }))
    .filter((line): line is CartLine & { product: PosProduct } => line.product !== undefined);

  const total = lines.reduce((sum, line) => sum + line.product.salePrice * line.quantity, 0);
  const unitCount = lines.reduce((sum, line) => sum + line.quantity, 0);
  const amountReceived = paymentMethod === 'Cash' ? parseMoney(amountReceivedText, settings.currencyDecimals) : null;
  const change = amountReceived !== null ? amountReceived - total : null;
  const exceedsStock = lines.some((line) => line.quantity > line.product.currentStock);
  const insufficientCash = amountReceived !== null && amountReceived < total;

  // Corrección: precarga los productos de la venta anulada una sola vez.
  const prefilledRef = useRef(false);
  useEffect(() => {
    const sale = correctionQuery.data;
    if (!sale || prefilledRef.current || products.length === 0) return;
    prefilledRef.current = true;

    if (sale.status !== 'Voided') {
      toast.warning(`La venta ${sale.number} no está anulada; anúlala antes de corregirla.`);
      setReplacesSaleId(undefined);
      return;
    }

    setCart(sale.items.filter((item) => productById.has(item.productId)).map((item) => ({ productId: item.productId, quantity: item.quantity })));
    setPaymentMethod(sale.paymentMethod);
  }, [correctionQuery.data, products.length, productById]);

  // Un identificador por venta: si se pierde la respuesta y se vuelve a cobrar, el servidor devuelve la misma venta.
  const requestIdRef = useRef<string | null>(null);
  const isCartEmpty = cart.length === 0;
  useEffect(() => {
    if (isCartEmpty) requestIdRef.current = null;
  }, [isCartEmpty]);

  const saleMutation = useMutation({
    mutationFn: api.sales.register,
    onSuccess: (sale) => {
      requestIdRef.current = null;
      setCompletedSale(sale);
      setCart([]);
      setAmountReceivedText('');
      setPaymentMethod('Cash');
      if (replacesSaleId !== undefined) {
        setReplacesSaleId(undefined);
        window.history.replaceState(null, '', '/pos');
      }
      void queryClient.invalidateQueries({ queryKey: ['products'] });
    },
    onError: (error) => {
      toast.error(errorMessage(error));
      if (error instanceof ApiError && error.code === 'cash_shift.required') {
        void queryClient.invalidateQueries({ queryKey: ['cash-shifts'] });
      }
      if (error instanceof ApiError && error.code === 'inventory.insufficient_stock') {
        void queryClient.invalidateQueries({ queryKey: ['products', 'pos'] });
      }
    },
  });

  const canCharge = Boolean(shiftQuery.data) && lines.length > 0 && !exceedsStock && !insufficientCash && !saleMutation.isPending;

  const addProduct = useCallback(
    (product: PosProduct) => {
      if (product.currentStock <= 0) {
        toast.warning(`"${product.name}" no tiene stock.`);
        return;
      }

      const existing = cart.find((line) => line.productId === product.id);
      if (existing && existing.quantity >= product.currentStock) {
        toast.warning(`Solo hay ${product.currentStock} unidades de "${product.name}".`);
        return;
      }

      setCart(
        existing
          ? cart.map((line) => (line.productId === product.id ? { ...line, quantity: line.quantity + 1 } : line))
          : [...cart, { productId: product.id, quantity: 1 }],
      );
    },
    [cart],
  );

  function setQuantity(productId: number, quantity: number) {
    setCart((current) =>
      quantity <= 0 ? current.filter((line) => line.productId !== productId) : current.map((line) => (line.productId === productId ? { ...line, quantity } : line)),
    );
  }

  const charge = useCallback(() => {
    if (!canCharge) return;
    saleMutation.mutate({
      items: lines.map((line) => ({ productId: line.productId, quantity: line.quantity })),
      paymentMethod,
      amountReceived,
      replacesSaleId: replacesSaleId ?? null,
      requestId: (requestIdRef.current ??= newRequestId()),
    });
  }, [canCharge, saleMutation, lines, paymentMethod, amountReceived, replacesSaleId]);

  function startNewSale() {
    setCompletedSale(null);
    window.setTimeout(() => searchRef.current?.focus(), 0);
  }

  // Lector de código de barras: escribe el código y envía Enter.
  function handleSearchKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Escape') {
      setSearch('');
      return;
    }
    if (event.key !== 'Enter') return;

    event.preventDefault();
    const term = search.trim();
    if (!term) return;

    const exactMatch = products.find((product) => product.barcode === term || product.sku.toLowerCase() === term.toLowerCase());
    const target = exactMatch ?? (visibleProducts.length === 1 ? visibleProducts[0] : undefined);
    if (target) {
      addProduct(target);
      setSearch('');
    } else if (visibleProducts.length === 0) {
      toast.warning(`No se encontró "${term}".`);
    }
  }

  useEffect(() => {
    function onKeyDown(event: globalThis.KeyboardEvent) {
      if (completedSale) return;
      if (event.key === 'F2') {
        event.preventDefault();
        searchRef.current?.focus();
      } else if (event.key === 'F9' || (event.key === 'Enter' && (event.ctrlKey || event.metaKey))) {
        event.preventDefault();
        charge();
      } else {
        const method = PAYMENT_METHODS.find((item) => item.shortcut === event.key);
        if (method) {
          event.preventDefault();
          setPaymentMethod(method.id);
        }
      }
    }

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [charge, completedSale]);

  const categories = categoriesQuery.data ?? [];

  if (shiftQuery.data === null) return <OpenShiftForm />;

  return (
    <div className="grid grid-cols-1 gap-4 lg:h-[calc(100dvh-5.5rem)] lg:grid-cols-[minmax(0,1fr)_400px]">
      {/* Catálogo */}
      <section className="flex min-h-0 flex-col rounded-xl bg-white shadow-xs ring-1 ring-stone-200">
        <div className="space-y-3 border-b border-stone-100 p-4">
          <div className="flex items-center gap-3">
            <h1 className="text-lg font-semibold text-stone-900">Punto de venta</h1>
            <span className="hidden text-xs text-stone-400 2xl:inline">F2 buscar · F6/F7/F8 método de pago · F9 cobrar</span>
            {shiftQuery.data && <ShiftActions shift={shiftQuery.data} className="ml-auto" />}
          </div>
          <SearchInput
            inputRef={searchRef}
            value={search}
            onChange={setSearch}
            onKeyDown={handleSearchKeyDown}
            autoFocus
            placeholder="Buscar por nombre, marca o escanear código…"
          />
          <div className="-mx-1 flex gap-1.5 overflow-x-auto px-1 pb-1" role="group" aria-label="Categorías">
            <CategoryChip label="Todas" selected={categoryId === null} onClick={() => setCategoryId(null)} />
            {categories.map((category) => (
              <CategoryChip key={category.id} label={category.name} selected={categoryId === category.id} onClick={() => setCategoryId(category.id)} />
            ))}
          </div>
        </div>

        <div className="min-h-0 flex-1 overflow-y-auto p-4">
          {productsQuery.isLoading ? (
            <Spinner label="Cargando productos…" />
          ) : visibleProducts.length === 0 ? (
            <p className="py-12 text-center text-sm text-stone-500">No hay productos que coincidan con la búsqueda.</p>
          ) : (
            <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-4 2xl:grid-cols-5">
              {visibleProducts.map((product) => {
                const inCart = cart.find((line) => line.productId === product.id)?.quantity ?? 0;
                const soldOut = product.currentStock <= 0;
                return (
                  <li key={product.id}>
                    <button
                      type="button"
                      onClick={() => addProduct(product)}
                      disabled={soldOut}
                      className={cn(
                        'relative flex h-full min-h-32 w-full flex-col rounded-xl p-3 text-left ring-1 transition',
                        soldOut
                          ? 'cursor-not-allowed bg-stone-50 opacity-60 ring-stone-200'
                          : 'bg-white ring-stone-200 hover:-translate-y-0.5 hover:shadow-md hover:ring-brand-400 active:translate-y-0',
                        inCart > 0 && 'ring-2 ring-brand-500',
                      )}
                    >
                      {inCart > 0 && (
                        <span className="absolute -top-2 -right-2 flex size-6 items-center justify-center rounded-full bg-brand-600 text-xs font-semibold text-white shadow">
                          {inCart}
                        </span>
                      )}
                      <span className="line-clamp-2 text-sm leading-snug font-medium text-stone-900">{product.name}</span>
                      <span className="mt-0.5 truncate text-xs text-stone-500">
                        {product.brandName} · {product.unitOfMeasureAbbreviation}
                      </span>
                      <span className="mt-auto flex flex-wrap items-end justify-between gap-x-2 gap-y-1 pt-3">
                        <span className="text-base font-semibold text-stone-900">{money(product.salePrice)}</span>
                        <StockBadge stock={product.currentStock} minimum={product.minimumStock} />
                      </span>
                    </button>
                  </li>
                );
              })}
            </ul>
          )}
        </div>
      </section>

      {/* Venta actual */}
      <section id="venta-actual" className="flex min-h-0 scroll-mt-16 flex-col rounded-xl bg-white shadow-xs ring-1 ring-stone-200" aria-label="Venta actual">
        <header className="flex items-center gap-2 border-b border-stone-100 px-4 py-3">
          <ShoppingCart className="size-5 text-stone-500" aria-hidden />
          <h2 className="font-semibold text-stone-900">Venta actual</h2>
          {unitCount > 0 && <Badge tone="info">{unitCount} und.</Badge>}
          {lines.length > 0 && (
            <Button variant="ghost" size="sm" className="ml-auto" onClick={() => setCart([])} icon={<Trash2 className="size-4" />}>
              Vaciar
            </Button>
          )}
        </header>

        {replacesSaleId !== undefined && (
          <div className="flex items-center gap-2 border-b border-amber-200 bg-amber-50 px-4 py-2 text-sm text-amber-900">
            <RotateCcw className="size-4 shrink-0" aria-hidden />
            <span className="flex-1">Corrigiendo la venta {correctionQuery.data?.number ?? `#${replacesSaleId}`}</span>
            <button
              type="button"
              className="rounded p-0.5 hover:bg-amber-100"
              aria-label="Cancelar corrección"
              onClick={() => {
                setReplacesSaleId(undefined);
                setCart([]);
                window.history.replaceState(null, '', '/pos');
              }}
            >
              <X className="size-4" />
            </button>
          </div>
        )}

        <div className="min-h-40 flex-1 overflow-y-auto">
          {lines.length === 0 ? (
            <div className="flex h-full flex-col items-center justify-center px-6 py-10 text-center text-sm text-stone-500">
              <ShoppingCart className="mb-2 size-8 text-stone-300" aria-hidden />
              Toca un producto o escanea su código para agregarlo.
            </div>
          ) : (
            <ul className="divide-y divide-stone-100">
              {lines.map((line) => (
                <li key={line.productId} className="flex items-center gap-3 px-4 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-medium text-stone-900">{line.product.name}</p>
                    <p className={cn('text-xs', line.quantity > line.product.currentStock ? 'text-red-700' : 'text-stone-500')}>
                      {money(line.product.salePrice)} c/u
                      {line.quantity > line.product.currentStock && ` · solo hay ${line.product.currentStock}`}
                    </p>
                  </div>
                  <div className="flex items-center rounded-lg ring-1 ring-stone-200">
                    <button type="button" className="p-2 text-stone-600 hover:bg-stone-100" onClick={() => setQuantity(line.productId, line.quantity - 1)} aria-label={`Quitar una unidad de ${line.product.name}`}>
                      <Minus className="size-4" />
                    </button>
                    <span className="w-8 text-center text-sm font-semibold tabular">{line.quantity}</span>
                    <button
                      type="button"
                      className="p-2 text-stone-600 hover:bg-stone-100 disabled:opacity-40"
                      onClick={() => setQuantity(line.productId, line.quantity + 1)}
                      disabled={line.quantity >= line.product.currentStock}
                      aria-label={`Agregar una unidad de ${line.product.name}`}
                    >
                      <Plus className="size-4" />
                    </button>
                  </div>
                  <span className="w-24 text-right text-sm font-semibold tabular">{money(line.product.salePrice * line.quantity)}</span>
                </li>
              ))}
            </ul>
          )}
        </div>

        <footer className="space-y-4 border-t border-stone-200 bg-stone-50/60 p-4">
          <div className="flex items-baseline justify-between">
            <span className="text-sm font-medium text-stone-600">Total</span>
            <span className="text-3xl font-semibold tracking-tight text-stone-900">{money(total)}</span>
          </div>

          <div className="grid grid-cols-3 gap-2" role="radiogroup" aria-label="Método de pago">
            {PAYMENT_METHODS.map(({ id, icon: Icon, shortcut }) => (
              <button
                key={id}
                type="button"
                role="radio"
                aria-checked={paymentMethod === id}
                onClick={() => setPaymentMethod(id)}
                className={cn(
                  'flex flex-col items-center gap-1 rounded-lg px-2 py-2.5 text-xs font-medium ring-1 transition-colors',
                  paymentMethod === id ? 'bg-brand-50 text-brand-800 ring-2 ring-brand-500' : 'bg-white text-stone-700 ring-stone-200 hover:bg-stone-50',
                )}
              >
                <Icon className="size-5" aria-hidden />
                {PAYMENT_METHOD_LABELS[id]}
                <span className="hidden text-[10px] text-stone-400 md:block">{shortcut}</span>
              </button>
            ))}
          </div>

          {paymentMethod === 'Cash' && lines.length > 0 && (
            <div className="space-y-2">
              <label className="flex items-center gap-3 text-sm">
                <span className="w-20 shrink-0 text-stone-600">Recibido</span>
                <Input
                  inputMode="decimal"
                  placeholder={`Exacto: ${money(total)}`}
                  value={amountReceivedText}
                  onChange={(event) => setAmountReceivedText(event.target.value)}
                  invalid={insufficientCash}
                  className="text-right tabular"
                />
              </label>
              <div className="flex flex-wrap gap-1.5">
                {cashSuggestions(total, settings.currencyDecimals).map((amount) => (
                  <button
                    key={amount}
                    type="button"
                    onClick={() => setAmountReceivedText(String(amount))}
                    className="rounded-md bg-white px-2 py-1 text-xs font-medium text-stone-700 ring-1 ring-stone-200 hover:bg-stone-100"
                  >
                    {amount === total ? 'Exacto' : money(amount)}
                  </button>
                ))}
              </div>
              {change !== null && (
                <p className={cn('flex justify-between text-sm font-medium', insufficientCash ? 'text-red-700' : 'text-stone-800')}>
                  <span>{insufficientCash ? 'Falta' : 'Cambio'}</span>
                  <span className="tabular">{money(Math.abs(change))}</span>
                </p>
              )}
            </div>
          )}

          <Button size="lg" className="h-14 w-full text-lg" onClick={charge} disabled={!canCharge} loading={saleMutation.isPending}>
            Cobrar {lines.length > 0 && money(total)}
          </Button>
        </footer>
      </section>

      {lines.length > 0 && (
        <a
          href="#venta-actual"
          className="fixed inset-x-4 bottom-4 z-20 flex items-center justify-between rounded-xl bg-brand-600 px-4 py-3 text-white shadow-lg lg:hidden"
        >
          <span className="flex items-center gap-2 text-sm font-medium">
            <ShoppingCart className="size-4" aria-hidden /> Ver venta · {unitCount} und.
          </span>
          <span className="font-semibold">{money(total)}</span>
        </a>
      )}

      <Dialog
        open={completedSale !== null}
        onClose={startNewSale}
        title="Venta registrada"
        size="sm"
        footer={
          completedSale && (
            <>
              <Button variant="secondary" icon={<Printer className="size-4" />} onClick={() => window.open(api.sales.ticketUrl(completedSale.id), '_blank', 'noopener')}>
                Imprimir ticket
              </Button>
              <Button onClick={startNewSale} autoFocus>
                Nueva venta
              </Button>
            </>
          )
        }
      >
        {completedSale && (
          <div className="space-y-3 text-center">
            <p className="text-sm text-stone-500">{completedSale.number}</p>
            <p className="text-4xl font-semibold tracking-tight text-stone-900">{money(completedSale.total)}</p>
            <p className="text-sm text-stone-600">{PAYMENT_METHOD_LABELS[completedSale.paymentMethod]}</p>
            {completedSale.changeGiven !== null && completedSale.changeGiven > 0 && (
              <p className="rounded-lg bg-emerald-50 px-3 py-2 text-lg font-semibold text-emerald-800 ring-1 ring-emerald-200">
                Cambio: {money(completedSale.changeGiven)}
              </p>
            )}
          </div>
        )}
      </Dialog>
    </div>
  );
}

function CategoryChip({ label, selected, onClick }: { label: string; selected: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={selected}
      className={cn(
        'shrink-0 rounded-full px-3.5 py-1.5 text-sm font-medium whitespace-nowrap transition-colors',
        selected ? 'bg-stone-900 text-white' : 'bg-stone-100 text-stone-700 hover:bg-stone-200',
      )}
    >
      {label}
    </button>
  );
}

export default withProviders(PosTerminalContent);
