export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
  traceId?: string;
}

export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly problem: ProblemDetails,
  ) {
    super(problem.detail ?? problem.title ?? `Error ${status}`);
    this.name = 'ApiError';
  }

  get code(): string | undefined {
    return this.problem.code;
  }

  get fieldErrors(): Record<string, string[]> {
    return this.problem.errors ?? {};
  }
}

/** Objeto plano de filtros; se omiten los valores vacíos. */
export type QueryParams = object;

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  query?: QueryParams;
  signal?: AbortSignal;
}

const SESSION_ENDPOINTS = ['/api/auth/login', '/api/auth/refresh'];

let refreshInFlight: Promise<boolean> | null = null;

export function buildUrl(path: string, query?: QueryParams): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query ?? {}) as Array<[string, unknown]>) {
    if (value !== undefined && value !== null && value !== '') params.set(key, String(value));
  }

  const queryString = params.toString();
  return queryString ? `${path}?${queryString}` : path;
}

/** Una sola renovación compartida aunque varias peticiones reciban 401 a la vez. */
export function refreshSession(): Promise<boolean> {
  refreshInFlight ??= fetch('/api/auth/refresh', { method: 'POST', credentials: 'same-origin' })
    .then((response) => response.ok)
    .catch(() => false)
    .finally(() => {
      refreshInFlight = null;
    });

  return refreshInFlight;
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const response = await send(path, options, false);
  if (response.status === 204) return undefined as T;
  return (await response.json()) as T;
}

/** Verifica (y renueva si hace falta) la sesión antes de navegar a una descarga autenticada. */
export async function ensureSession(): Promise<void> {
  await apiRequest('/api/auth/me');
}

export function errorMessage(error: unknown): string {
  if (error instanceof ApiError) return error.message;
  if (error instanceof TypeError) return 'No hay conexión con el servidor. Revisa la red e intenta de nuevo.';
  return 'Ocurrió un error inesperado.';
}

async function send(path: string, options: RequestOptions, isRetry: boolean): Promise<Response> {
  const hasBody = options.body !== undefined;
  const response = await fetch(buildUrl(path, options.query), {
    method: options.method ?? 'GET',
    credentials: 'same-origin',
    signal: options.signal,
    headers: hasBody ? { Accept: 'application/json', 'Content-Type': 'application/json' } : { Accept: 'application/json' },
    body: hasBody ? JSON.stringify(options.body) : undefined,
  });

  if (response.ok) return response;

  const problem = await readProblem(response);

  if (response.status === 401 && !isRetry && !SESSION_ENDPOINTS.includes(path)) {
    if (await refreshSession()) return send(path, options, true);
    redirectToLogin();
  }

  if (response.status === 403 && problem.code === 'auth.password_change_required') {
    window.location.assign('/cambiar-contrasena');
  }

  throw new ApiError(response.status, problem);
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    const text = await response.text();
    return text ? (JSON.parse(text) as ProblemDetails) : { status: response.status };
  } catch {
    return { status: response.status, detail: 'El servidor devolvió una respuesta no válida.' };
  }
}

function redirectToLogin(): void {
  if (window.location.pathname === '/login') return;
  const next = encodeURIComponent(window.location.pathname + window.location.search);
  window.location.assign(`/login?next=${next}`);
}
