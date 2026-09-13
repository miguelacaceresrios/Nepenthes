/** Reglas de navegación compartidas por el middleware (servidor) y los formularios de acceso (navegador). */

interface RoutableUser {
  role: 'Admin' | 'Cashier';
  mustChangePassword: boolean;
}

export function homePathFor(user: RoutableUser): string {
  if (user.mustChangePassword) return '/cambiar-contrasena';
  return user.role === 'Admin' ? '/admin/dashboard' : '/pos';
}

/** Solo acepta rutas internas para evitar redirecciones abiertas desde ?next=. */
export function safeNextPath(next: string | null | undefined): string | null {
  return next && next.startsWith('/') && !next.startsWith('//') && !next.startsWith('/login') ? next : null;
}
