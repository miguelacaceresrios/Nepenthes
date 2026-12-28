import type {
  AuditAction,
  CashMovementType,
  MovementType,
  PaymentMethod,
  PurchaseStatus,
  SaleStatus,
  StockAdjustmentKind,
  UserRole,
} from '@/lib/api';

export const PAYMENT_METHOD_LABELS: Record<PaymentMethod, string> = {
  Cash: 'Efectivo',
  Transfer: 'Transferencia',
  Card: 'Tarjeta',
};

export const SALE_STATUS_LABELS: Record<SaleStatus, string> = {
  Completed: 'Completada',
  Voided: 'Anulada',
};

export const CASH_MOVEMENT_LABELS: Record<CashMovementType, string> = {
  In: 'Entrada',
  Out: 'Salida',
  Refund: 'Devolución',
};

export const PURCHASE_STATUS_LABELS: Record<PurchaseStatus, string> = {
  Received: 'Recibida',
  Voided: 'Anulada',
};

export const MOVEMENT_TYPE_LABELS: Record<MovementType, string> = {
  PurchaseReceipt: 'Entrada por compra',
  Sale: 'Venta',
  SaleVoid: 'Anulación de venta',
  PurchaseVoid: 'Anulación de compra',
  AdjustmentIn: 'Ajuste de entrada',
  AdjustmentOut: 'Ajuste de salida',
  Waste: 'Merma',
};

export const ADJUSTMENT_KIND_LABELS: Record<StockAdjustmentKind, { label: string; description: string }> = {
  Entry: { label: 'Entrada', description: 'Unidades que ingresan sin compra (p. ej. devolución de un préstamo).' },
  Exit: { label: 'Salida', description: 'Consumo interno, obsequio o devolución al proveedor.' },
  Waste: { label: 'Merma', description: 'Producto vencido, dañado o perdido. Resta de la ganancia neta.' },
  PhysicalCount: { label: 'Conteo físico', description: 'Indica cuántas unidades contaste y el sistema registra la diferencia.' },
};

export const ROLE_LABELS: Record<UserRole, string> = {
  Admin: 'Administrador',
  Cashier: 'Cajero',
};

export const AUDIT_ACTION_LABELS: Record<AuditAction, string> = {
  SaleVoided: 'Venta anulada',
  PurchaseVoided: 'Compra anulada',
  ProductPriceChanged: 'Precio modificado',
  StockAdjusted: 'Ajuste de stock',
  WasteRecorded: 'Merma registrada',
  UserCreated: 'Usuario creado',
  UserUpdated: 'Usuario modificado',
  UserRoleChanged: 'Rol modificado',
  UserActivated: 'Usuario activado',
  UserDeactivated: 'Usuario desactivado',
  PasswordReset: 'Contraseña restablecida',
  LoginFailed: 'Inicio de sesión fallido',
  UserLockedOut: 'Cuenta bloqueada',
  SettingsUpdated: 'Configuración modificada',
  CashShiftClosed: 'Turno de caja cerrado',
  CashMovementRecorded: 'Movimiento de caja',
};
