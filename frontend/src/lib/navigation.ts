import {
  Banknote,
  BarChart3,
  ClipboardList,
  History,
  LayoutDashboard,
  Package,
  PackageSearch,
  Settings,
  ShieldCheck,
  ShoppingCart,
  Tags,
  Truck,
  Users,
  Warehouse,
  type LucideIcon,
} from 'lucide-react';
import type { UserRole } from '@/lib/auth/session';

export interface NavItem {
  label: string;
  href: string;
  icon: LucideIcon;
}

export interface NavSection {
  title: string;
  items: NavItem[];
}

const OPERATIONS: NavSection = {
  title: 'Operación',
  items: [
    { label: 'Punto de venta', href: '/pos', icon: ShoppingCart },
    { label: 'Ventas', href: '/ventas', icon: History },
    { label: 'Caja', href: '/caja', icon: Banknote },
    { label: 'Consulta de stock', href: '/stock', icon: PackageSearch },
  ],
};

const ADMIN_SECTIONS: NavSection[] = [
  { title: 'Resumen', items: [{ label: 'Dashboard', href: '/admin/dashboard', icon: LayoutDashboard }] },
  OPERATIONS,
  {
    title: 'Inventario',
    items: [
      { label: 'Productos', href: '/admin/productos', icon: Package },
      { label: 'Movimientos y ajustes', href: '/admin/inventario', icon: Warehouse },
      { label: 'Catálogos', href: '/admin/catalogos', icon: Tags },
    ],
  },
  {
    title: 'Compras',
    items: [
      { label: 'Compras', href: '/admin/compras', icon: ClipboardList },
      { label: 'Proveedores', href: '/admin/proveedores', icon: Truck },
    ],
  },
  {
    title: 'Administración',
    items: [
      { label: 'Reportes', href: '/admin/reportes', icon: BarChart3 },
      { label: 'Usuarios', href: '/admin/usuarios', icon: Users },
      { label: 'Auditoría', href: '/admin/auditoria', icon: ShieldCheck },
      { label: 'Configuración', href: '/admin/configuracion', icon: Settings },
    ],
  },
];

export function navigationFor(role: UserRole): NavSection[] {
  if (role === 'Admin') return ADMIN_SECTIONS;
  return [{ ...OPERATIONS, items: OPERATIONS.items.map((item) => (item.href === '/ventas' ? { ...item, label: 'Mis ventas' } : item)) }];
}

export function isActivePath(currentPath: string, href: string): boolean {
  return currentPath === href || currentPath.startsWith(`${href}/`);
}
