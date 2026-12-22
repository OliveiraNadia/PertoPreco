import type { ProblemDetails } from './types';

/** Error carrying the RFC 7807 ProblemDetails returned by the APIs. */
export class ApiError extends Error {
  constructor(public status: number, public problem: ProblemDetails) {
    super(ApiError.describe(status, problem));
  }

  /** Field-level validation errors keyed by camelCase field name. */
  get fieldErrors(): Record<string, string> {
    const out: Record<string, string> = {};
    for (const [key, messages] of Object.entries(this.problem.errors ?? {})) {
      const field = key.replace(/^\$\./, '').replace(/^./, (c) => c.toLowerCase());
      out[field] = messages[0];
    }
    return out;
  }

  static describe(status: number, p: ProblemDetails): string {
    if (status === 0) return 'Não foi possível conectar ao servidor. Verifique se os serviços estão em execução.';
    const fieldMessages = Object.values(p.errors ?? {}).flat();
    if (p.detail && !p.detail.startsWith('Um ou mais campos')) return p.detail;
    if (fieldMessages.length) return fieldMessages.join(' ');
    return p.title ?? `Erro ${status}`;
  }
}

async function request<T>(method: string, url: string, body?: unknown): Promise<T> {
  let response: Response;
  try {
    response = await fetch(url, {
      method,
      headers: body !== undefined ? { 'Content-Type': 'application/json', Accept: 'application/json' } : { Accept: 'application/json' },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    });
  } catch {
    throw new ApiError(0, {});
  }
  if (response.status === 204) return undefined as T;
  const text = await response.text();
  const data = text ? safeJson(text) : undefined;
  if (!response.ok) throw new ApiError(response.status, (data as ProblemDetails) ?? { title: response.statusText });
  return data as T;
}

function safeJson(text: string): unknown {
  try { return JSON.parse(text); } catch { return { detail: text }; }
}

export const http = {
  get: <T>(url: string) => request<T>('GET', url),
  post: <T>(url: string, body?: unknown) => request<T>('POST', url, body ?? {}),
  put: <T>(url: string, body: unknown) => request<T>('PUT', url, body),
  patch: <T>(url: string, body: unknown) => request<T>('PATCH', url, body),
  del: (url: string) => request<void>('DELETE', url),
};

export function qs(params: Record<string, string | number | boolean | undefined | null | string[]>): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v === undefined || v === null || v === '') continue;
    if (Array.isArray(v)) v.forEach((x) => sp.append(k, x));
    else sp.append(k, String(v));
  }
  const s = sp.toString();
  return s ? `?${s}` : '';
}
