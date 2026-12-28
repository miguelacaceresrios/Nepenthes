import { apiRequest, buildUrl } from './client';
import type { components } from './schema';

type Schemas = components['schemas'];

export type PaymentMethod = Schemas['PaymentMethod'];
export type SaleStatus = Schemas['SaleStatus'];
export type PurchaseStatus = Schemas['PurchaseStatus'];
export type MovementType = Schemas['MovementType'];
export type StockAdjustmentKind = Schemas['StockAdjustmentKind'];
export type UserRole = Schemas['UserRole'];
export type AuditAction = Schemas['AuditAction'];
export type ReportGranularity = Schemas['ReportGranularity'];
export type ReportKind = Schemas['ReportKind'];
export type ExportFormat = Schemas['ExportFormat'];

export type SessionUser = Schemas['SessionUserDto'];
export type LoginRequest = Schemas['LoginRequest'];
export type LoginResponse = Schemas['LoginResponse'];
export type SessionResponse = Schemas['SessionResponse'];
export type ChangePasswordRequest = Schemas['ChangePasswordRequest'];

export type BusinessSettings = Schemas['BusinessSettingsDto'];
export type UpdateBusinessSettingsRequest = Schemas['UpdateBusinessSettingsRequest'];

export type Category = Schemas['CategoryDto'];
export type SaveCategoryRequest = Schemas['SaveCategoryRequest'];
export type Brand = Schemas['BrandDto'];
export type SaveBrandRequest = Schemas['SaveBrandRequest'];
export type UnitOfMeasure = Schemas['UnitOfMeasureDto'];
export type SaveUnitOfMeasureRequest = Schemas['SaveUnitOfMeasureRequest'];

export type PosProduct = Schemas['PosProductDto'];
export type Product = Schemas['ProductDto'];
export type CreateProductRequest = Schemas['CreateProductRequest'];
export type UpdateProductRequest = Schemas['UpdateProductRequest'];

export type InventoryMovement = Schemas['InventoryMovementDto'];
export type StockAdjustmentRequest = Schemas['StockAdjustmentRequest'];
export type StockAdjustmentResult = Schemas['StockAdjustmentResultDto'];
export type StockAlert = Schemas['StockAlertDto'];
export type StockAlertCount = Schemas['StockAlertCountDto'];

export type RegisterSaleRequest = Schemas['RegisterSaleRequest'];
export type SaleSummary = Schemas['SaleSummaryDto'];
export type SaleDetail = Schemas['SaleDetailDto'];
export type SaleSearchResult = Schemas['SaleSearchResult'];

export type CashMovementType = Schemas['CashMovementType'];
export type CashMovementRequest = Schemas['CashMovementRequest'];
export type CashShift = Schemas['CashShiftDto'];
export type CashShiftDetail = Schemas['CashShiftDetailDto'];
export type CloseCashShiftRequest = Schemas['CloseCashShiftRequest'];

export type Supplier = Schemas['SupplierDto'];
export type SupplierOption = Schemas['SupplierOptionDto'];
export type SaveSupplierRequest = Schemas['SaveSupplierRequest'];
export type PurchaseSummary = Schemas['PurchaseSummaryDto'];
export type PurchaseDetail = Schemas['PurchaseDetailDto'];
export type RegisterPurchaseRequest = Schemas['RegisterPurchaseRequest'];

export type User = Schemas['UserDto'];
export type CreateUserRequest = Schemas['CreateUserRequest'];
export type UpdateUserRequest = Schemas['UpdateUserRequest'];

export type Dashboard = Schemas['DashboardDto'];
export type ProfitSummary = Schemas['ProfitSummary'];
export type SalesPeriodPoint = Schemas['SalesPeriodPoint'];
export type TopProductRow = Schemas['TopProductRow'];
export type PaymentMethodBreakdown = Schemas['PaymentMethodBreakdown'];
export type SalesReport = Schemas['SalesReportDto'];
export type TopProductsReport = Schemas['TopProductsReportDto'];
export type ProfitReport = Schemas['ProfitReportDto'];
export type InventoryRotationReport = Schemas['InventoryRotationReportDto'];
export type LowStockRow = Schemas['LowStockRow'];

export type AuditLog = Schemas['AuditLogDto'];

export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PageQuery {
  page?: number;
  pageSize?: number;
}

export interface DateRangeQuery {
  from?: string;
  to?: string;
}

export interface ReportQuery extends DateRangeQuery {
  granularity?: ReportGranularity;
  top?: number;
}

const json = (body: unknown) => ({ method: 'POST' as const, body });
const put = (body: unknown) => ({ method: 'PUT' as const, body });
const status = (isActive: boolean) => ({ method: 'PATCH' as const, body: { isActive } });

export const api = {
  auth: {
    login: (body: LoginRequest) => apiRequest<LoginResponse>('/api/auth/login', json(body)),
    logout: () => apiRequest<void>('/api/auth/logout', { method: 'POST' }),
    me: () => apiRequest<SessionUser>('/api/auth/me'),
    changePassword: (body: ChangePasswordRequest) => apiRequest<SessionResponse>('/api/auth/change-password', json(body)),
  },

  settings: {
    get: () => apiRequest<BusinessSettings>('/api/settings'),
    update: (body: UpdateBusinessSettingsRequest) => apiRequest<BusinessSettings>('/api/settings', put(body)),
  },

  categories: {
    list: (includeInactive = false) => apiRequest<Category[]>('/api/categories', { query: { includeInactive } }),
    create: (body: SaveCategoryRequest) => apiRequest<Category>('/api/categories', json(body)),
    update: (id: number, body: SaveCategoryRequest) => apiRequest<Category>(`/api/categories/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/categories/${id}/status`, status(isActive)),
  },

  brands: {
    list: (includeInactive = false) => apiRequest<Brand[]>('/api/brands', { query: { includeInactive } }),
    create: (body: SaveBrandRequest) => apiRequest<Brand>('/api/brands', json(body)),
    update: (id: number, body: SaveBrandRequest) => apiRequest<Brand>(`/api/brands/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/brands/${id}/status`, status(isActive)),
  },

  units: {
    list: (includeInactive = false) => apiRequest<UnitOfMeasure[]>('/api/units-of-measure', { query: { includeInactive } }),
    create: (body: SaveUnitOfMeasureRequest) => apiRequest<UnitOfMeasure>('/api/units-of-measure', json(body)),
    update: (id: number, body: SaveUnitOfMeasureRequest) => apiRequest<UnitOfMeasure>(`/api/units-of-measure/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/units-of-measure/${id}/status`, status(isActive)),
  },

  products: {
    pos: () => apiRequest<PosProduct[]>('/api/products/pos'),
    search: (query: PageQuery & { search?: string; categoryId?: number; brandId?: number; lowStockOnly?: boolean; includeInactive?: boolean }) =>
      apiRequest<Page<Product>>('/api/products', { query }),
    get: (id: number) => apiRequest<Product>(`/api/products/${id}`),
    create: (body: CreateProductRequest) => apiRequest<Product>('/api/products', json(body)),
    update: (id: number, body: UpdateProductRequest) => apiRequest<Product>(`/api/products/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/products/${id}/status`, status(isActive)),
    /** Recorre todas las páginas; el catálogo de un gimnasio es pequeño. */
    all: async (includeInactive = false): Promise<Product[]> => {
      const products: Product[] = [];
      for (let page = 1; ; page++) {
        const result = await api.products.search({ page, pageSize: 100, includeInactive });
        products.push(...result.items);
        if (page >= result.totalPages) return products;
      }
    },
  },

  inventory: {
    movements: (query: PageQuery & DateRangeQuery & { productId?: number; type?: MovementType }) =>
      apiRequest<Page<InventoryMovement>>('/api/inventory/movements', { query }),
    adjust: (body: StockAdjustmentRequest) => apiRequest<StockAdjustmentResult>('/api/inventory/adjustments', json(body)),
  },

  alerts: {
    open: () => apiRequest<StockAlert[]>('/api/stock-alerts'),
    count: () => apiRequest<StockAlertCount>('/api/stock-alerts/count'),
    acknowledge: (id: number) => apiRequest<void>(`/api/stock-alerts/${id}/acknowledge`, { method: 'POST' }),
  },

  sales: {
    search: (query: PageQuery & DateRangeQuery & { status?: SaleStatus; paymentMethod?: PaymentMethod; cashierId?: number }) =>
      apiRequest<SaleSearchResult>('/api/sales', { query }),
    get: (id: number) => apiRequest<SaleDetail>(`/api/sales/${id}`),
    register: (body: RegisterSaleRequest) => apiRequest<SaleDetail>('/api/sales', json(body)),
    void: (id: number, reason: string) => apiRequest<SaleDetail>(`/api/sales/${id}/void`, json({ reason })),
    ticketUrl: (id: number, download = false) => buildUrl(`/api/sales/${id}/ticket`, { download: download || undefined }),
  },

  cashShifts: {
    /** Nulo si el usuario no tiene un turno abierto (la API responde 204). */
    current: async () => (await apiRequest<CashShift | undefined>('/api/cash-shifts/current')) ?? null,
    search: (query: PageQuery & DateRangeQuery & { cashierId?: number }) => apiRequest<Page<CashShift>>('/api/cash-shifts', { query }),
    get: (id: number) => apiRequest<CashShiftDetail>(`/api/cash-shifts/${id}`),
    open: (openingAmount: number) => apiRequest<CashShift>('/api/cash-shifts', json({ openingAmount })),
    addMovement: (body: CashMovementRequest) => apiRequest<CashShiftDetail>('/api/cash-shifts/current/movements', json(body)),
    close: (id: number, body: CloseCashShiftRequest) => apiRequest<CashShiftDetail>(`/api/cash-shifts/${id}/close`, json(body)),
  },

  suppliers: {
    search: (query: PageQuery & { search?: string; includeInactive?: boolean }) => apiRequest<Page<Supplier>>('/api/suppliers', { query }),
    options: () => apiRequest<SupplierOption[]>('/api/suppliers/options'),
    get: (id: number) => apiRequest<Supplier>(`/api/suppliers/${id}`),
    create: (body: SaveSupplierRequest) => apiRequest<Supplier>('/api/suppliers', json(body)),
    update: (id: number, body: SaveSupplierRequest) => apiRequest<Supplier>(`/api/suppliers/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/suppliers/${id}/status`, status(isActive)),
  },

  purchases: {
    search: (query: PageQuery & DateRangeQuery & { supplierId?: number; status?: PurchaseStatus }) =>
      apiRequest<Page<PurchaseSummary>>('/api/purchases', { query }),
    get: (id: number) => apiRequest<PurchaseDetail>(`/api/purchases/${id}`),
    register: (body: RegisterPurchaseRequest) => apiRequest<PurchaseDetail>('/api/purchases', json(body)),
    void: (id: number, reason: string) => apiRequest<PurchaseDetail>(`/api/purchases/${id}/void`, json({ reason })),
  },

  users: {
    search: (query: PageQuery & { search?: string; role?: UserRole; includeInactive?: boolean }) => apiRequest<Page<User>>('/api/users', { query }),
    create: (body: CreateUserRequest) => apiRequest<User>('/api/users', json(body)),
    update: (id: number, body: UpdateUserRequest) => apiRequest<User>(`/api/users/${id}`, put(body)),
    setStatus: (id: number, isActive: boolean) => apiRequest<void>(`/api/users/${id}/status`, status(isActive)),
    resetPassword: (id: number, newPassword: string) => apiRequest<void>(`/api/users/${id}/reset-password`, json({ newPassword })),
  },

  reports: {
    dashboard: (query: ReportQuery) => apiRequest<Dashboard>('/api/reports/dashboard', { query: { ...query } }),
    sales: (query: ReportQuery) => apiRequest<SalesReport>('/api/reports/sales', { query: { ...query } }),
    topProducts: (query: ReportQuery) => apiRequest<TopProductsReport>('/api/reports/top-products', { query: { ...query } }),
    profit: (query: ReportQuery) => apiRequest<ProfitReport>('/api/reports/profit', { query: { ...query } }),
    inventoryRotation: (query: ReportQuery) => apiRequest<InventoryRotationReport>('/api/reports/inventory-rotation', { query: { ...query } }),
    lowStock: () => apiRequest<LowStockRow[]>('/api/reports/low-stock'),
    exportUrl: (report: ReportKind, format: ExportFormat, query: ReportQuery) =>
      buildUrl('/api/reports/export', { report, format, ...query }),
  },

  auditLogs: {
    search: (query: PageQuery & DateRangeQuery & { action?: AuditAction; userId?: number }) =>
      apiRequest<Page<AuditLog>>('/api/audit-logs', { query }),
  },
};
