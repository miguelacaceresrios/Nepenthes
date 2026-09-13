import { defineMiddleware } from 'astro:middleware';
import { homePathFor } from '@/lib/auth/routes';
import { ACCESS_COOKIE, REFRESH_COOKIE, readSessionFromToken, refreshSession, type SessionUser } from '@/lib/auth/session';

const PUBLIC_PAGES = new Set(['/login']);
const PASSWORD_CHANGE_PAGE = '/cambiar-contrasena';

export const onRequest = defineMiddleware(async (context, next) => {
  const { pathname, search } = context.url;

  if (pathname.startsWith('/api/') || pathname.startsWith('/_astro/') || pathname.startsWith('/_image') || pathname.includes('.')) {
    return next();
  }

  let user: SessionUser | null = readSessionFromToken(context.cookies.get(ACCESS_COOKIE)?.value);
  let setCookies: string[] = [];

  const refreshToken = context.cookies.get(REFRESH_COOKIE)?.value;
  if (!user && refreshToken) {
    ({ user, setCookies } = await refreshSession(refreshToken, clientAddressOf(context)));
  }

  context.locals.user = user;
  const respond = (response: Response) => appendCookies(response, setCookies);

  if (PUBLIC_PAGES.has(pathname)) {
    return respond(user ? redirect(homePathFor(user)) : await next());
  }

  if (!user) {
    return respond(redirect(`/login?next=${encodeURIComponent(pathname + search)}`));
  }

  if (user.mustChangePassword && pathname !== PASSWORD_CHANGE_PAGE) {
    return respond(redirect(PASSWORD_CHANGE_PAGE));
  }

  if (pathname === '/' || (pathname.startsWith('/admin') && user.role !== 'Admin')) {
    return respond(redirect(homePathFor(user)));
  }

  return respond(await next());
});

function redirect(location: string): Response {
  return new Response(null, { status: 302, headers: { Location: location } });
}

function appendCookies(response: Response, cookies: string[]): Response {
  if (cookies.length === 0) return response;

  const headers = new Headers(response.headers);
  for (const cookie of cookies) headers.append('set-cookie', cookie);
  return new Response(response.body, { status: response.status, statusText: response.statusText, headers });
}

function clientAddressOf(context: { clientAddress: string }): string | undefined {
  try {
    return context.clientAddress;
  } catch {
    return undefined;
  }
}
