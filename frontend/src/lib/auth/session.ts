export type UserRole = 'Admin' | 'Cashier';

export interface SessionUser {
  id: number;
  name: string;
  username: string;
  role: UserRole;
  mustChangePassword: boolean;
}

export const ACCESS_COOKIE = 'gd_access';
export const REFRESH_COOKIE = 'gd_refresh';

const EXPIRY_MARGIN_MS = 5_000;

/**
 * Lee los claims del JWT de la cookie para decidir la navegación (a qué pantalla va cada rol).
 * No verifica la firma a propósito: la API valida el token en cada petición de datos,
 * así que un token manipulado solo mostraría una pantalla vacía sin acceso a nada.
 */
export function readSessionFromToken(token: string | undefined, nowMs = Date.now()): SessionUser | null {
  const payloadSegment = token?.split('.')[1];
  if (!payloadSegment) return null;

  try {
    const payload = JSON.parse(Buffer.from(payloadSegment, 'base64url').toString('utf8')) as Record<string, unknown>;
    const role = payload.role;

    if (typeof payload.exp !== 'number' || payload.exp * 1000 <= nowMs + EXPIRY_MARGIN_MS) return null;
    if (role !== 'Admin' && role !== 'Cashier') return null;

    return {
      id: Number(payload.sub),
      name: String(payload.name ?? ''),
      username: String(payload.username ?? ''),
      role,
      mustChangePassword: payload.pwd_change === 'true',
    };
  } catch {
    return null;
  }
}

/**
 * Renueva la sesión desde el servidor de Astro cuando el access token expiró durante la navegación.
 * Devuelve los Set-Cookie de la API para reenviarlos al navegador.
 */
export async function refreshSession(
  refreshToken: string,
  clientAddress: string | undefined,
): Promise<{ user: SessionUser | null; setCookies: string[] }> {
  const apiUrl = process.env.API_INTERNAL_URL ?? 'http://localhost:5080';
  const headers: Record<string, string> = { cookie: `${REFRESH_COOKIE}=${refreshToken}` };
  if (clientAddress) headers['x-forwarded-for'] = clientAddress;

  try {
    const response = await fetch(`${apiUrl}/api/auth/refresh`, { method: 'POST', headers });
    const setCookies = response.headers.getSetCookie();
    if (!response.ok) return { user: null, setCookies };

    const accessToken = setCookies
      .find((cookie) => cookie.startsWith(`${ACCESS_COOKIE}=`))
      ?.slice(ACCESS_COOKIE.length + 1)
      .split(';')[0];

    return { user: readSessionFromToken(accessToken), setCookies };
  } catch {
    return { user: null, setCookies: [] };
  }
}

export function homePathFor(user: SessionUser): string {
  if (user.mustChangePassword) return '/cambiar-contrasena';
  return user.role === 'Admin' ? '/admin/dashboard' : '/pos';
}

/** Solo acepta rutas internas para evitar redirecciones abiertas desde ?next=. */
export function safeNextPath(next: string | null | undefined): string | null {
  return next && next.startsWith('/') && !next.startsWith('//') && !next.startsWith('/login') ? next : null;
}
