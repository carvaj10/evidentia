import type { ApiErrorPayload } from '../types/api';
import { loadErrorCatalog, resolveErrorMessage } from './errorCatalog';

const CSRF_COOKIE_NAMES = ['XSRF-TOKEN', 'csrf_token', '__Host-csrf'];
const MUTATING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);
const EVIDENTIA_CLIENT_HEADER = 'web';

type UnauthorizedListener = () => void;
let unauthorizedListener: UnauthorizedListener | null = null;

export function registerUnauthorizedHandler(handler: UnauthorizedListener | null): void {
  unauthorizedListener = handler;
}

export function getApiBaseUrl(): string {
  if (typeof window !== 'undefined' && window.location.protocol === 'file:') {
    return '';
  }
  const raw = import.meta.env.VITE_API_URL?.trim() ?? '';
  return raw.replace(/\/+$/, '');
}

export function resolveApiUrl(path: string): string {
  if (/^https?:\/\//i.test(path)) return path;
  const base = getApiBaseUrl();
  if (!base) return path;
  return path.startsWith('/') ? `${base}${path}` : `${base}/${path}`;
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly fieldErrors?: Record<string, string[]>;
  readonly traceId?: string;

  constructor(
    status: number,
    code: string,
    message: string,
    fieldErrors?: Record<string, string[]>,
    traceId?: string,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.fieldErrors = fieldErrors;
    this.traceId = traceId;
  }
}

function readCookie(name: string): string | null {
  if (typeof document === 'undefined') return null;
  const escaped = name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const match = document.cookie.match(new RegExp(`(?:^|; )${escaped}=([^;]*)`));
  if (!match?.[1]) return null;
  try {
    return decodeURIComponent(match[1]);
  } catch {
    return match[1];
  }
}

export function getCsrfToken(): string | null {
  for (const name of CSRF_COOKIE_NAMES) {
    const val = readCookie(name);
    if (val) return val;
  }
  if (typeof document !== 'undefined') {
    const meta = document.querySelector<HTMLMetaElement>('meta[name="csrf-token"]');
    if (meta?.content) return meta.content;
  }
  return null;
}

interface BackendErrorItem {
  code?: string;
  type?: string;
  message?: string;
  description?: string;
  parameters?: Record<string, unknown>;
}

interface ExtendedErrorPayload extends Omit<ApiErrorPayload, 'errors'> {
  trace_id?: string;
  errors?: Record<string, string[]> | BackendErrorItem[];
}

function isAuthBootstrapPath(path: string): boolean {
  const clean = path.split('?')[0] ?? path;
  return (
    clean.endsWith('/api/auth/me') ||
    clean.endsWith('/api/me') ||
    clean.endsWith('/api/auth/google') ||
    clean.endsWith('/api/auth/logout')
  );
}

async function buildHttpError(response: Response, path: string, defaultCode?: string): Promise<ApiError> {
  await loadErrorCatalog();
  let payload: ExtendedErrorPayload = {};
  try {
    payload = (await response.json()) as ExtendedErrorPayload;
  } catch {
    // Non-JSON error body
  }

  if (response.status === 401 && !isAuthBootstrapPath(path)) {
    unauthorizedListener?.();
  }

  const fallbackCode =
    defaultCode ??
    (response.status === 401
      ? 'UNAUTHORIZED'
      : response.status === 403
        ? 'FORBIDDEN'
        : response.status === 404
          ? 'NOT_FOUND'
          : response.status === 422 || response.status === 400
            ? 'VALIDATION_ERROR'
            : 'UNKNOWN_ERROR');

  let firstBackendError: BackendErrorItem | undefined;
  let fieldErrors: Record<string, string[]> | undefined;
  const messages: string[] = [];

  if (Array.isArray(payload.errors)) {
    firstBackendError = payload.errors[0];
    const perField: Record<string, string[]> = {};
    for (const item of payload.errors) {
      if (!item || typeof item !== 'object') continue;
      const msg = resolveErrorMessage(
        item.code,
        item.message ?? item.description,
        undefined,
        item.parameters,
      );
      if (msg) messages.push(msg);
      const field = item.parameters?.field;
      if (typeof field === 'string' && field.trim().length > 0) {
        (perField[field] ??= []).push(msg);
      }
    }
    if (Object.keys(perField).length > 0) {
      fieldErrors = perField;
    }
  } else if (payload.errors && typeof payload.errors === 'object') {
    fieldErrors = payload.errors;
  }

  const code = firstBackendError?.code ?? payload.code ?? fallbackCode;
  const rawMessage =
    firstBackendError?.message ??
    firstBackendError?.description ??
    payload.message ??
    payload.detail;
  const message =
    messages.length > 0
      ? messages.join(' ')
      : resolveErrorMessage(code, rawMessage, undefined, firstBackendError?.parameters);
  return new ApiError(response.status, code, message, fieldErrors, payload.trace_id);
}

export interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  body?: unknown;
  signal?: AbortSignal;
}

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const method = options.method ?? 'GET';
  const isFormData = typeof FormData !== 'undefined' && options.body instanceof FormData;
  const headers = new Headers();
  headers.set('Accept', 'application/json');

  // CRITICAL: Never set Content-Type manually for FormData; browser sets multipart boundary.
  if (!isFormData && options.body !== undefined) {
    headers.set('Content-Type', 'application/json');
  }

  if (MUTATING_METHODS.has(method)) {
    // Mandatory anti-CSRF header required by the Evidentia .NET backend on all mutating calls.
    headers.set('X-Evidentia-Client', EVIDENTIA_CLIENT_HEADER);
    const csrfToken = getCsrfToken();
    if (csrfToken) {
      headers.set('X-CSRF-TOKEN', csrfToken);
    }
  }

  const targetUrl = resolveApiUrl(path);
  let response: Response;
  try {
    response = await fetch(targetUrl, {
      method,
      credentials: 'include',
      headers,
      body:
        options.body === undefined
          ? undefined
          : isFormData
            ? (options.body as FormData)
            : JSON.stringify(options.body),
      signal: options.signal,
    });
  } catch (err) {
    if (err instanceof DOMException && err.name === 'AbortError') {
      throw err;
    }
    throw new ApiError(0, 'NETWORK_ERROR', resolveErrorMessage('NETWORK_ERROR', undefined));
  }

  if (!response.ok) {
    throw await buildHttpError(response, path);
  }

  if (response.status === 204 || response.headers.get('content-length') === '0') {
    return undefined as T;
  }

  const contentType = response.headers.get('content-type') ?? '';
  if (contentType.includes('application/json')) {
    return (await response.json()) as T;
  }

  if (contentType.includes('text/html')) {
    throw new ApiError(
      response.status,
      'INVALID_RESPONSE',
      resolveErrorMessage('INVALID_RESPONSE', undefined),
    );
  }

  return undefined as T;
}

function getAllowedApiOrigin(): string | null {
  const base = getApiBaseUrl();
  if (!base) return null;
  try {
    return new URL(base).origin;
  } catch {
    return null;
  }
}

export function isSafeSameOriginUrl(url: string): boolean {
  if (!url || url.includes('\\')) return false;
  if (typeof window !== 'undefined' && window.location.protocol === 'file:') {
    return url.startsWith('/') && !url.startsWith('//');
  }
  try {
    const parsed = new URL(url, window.location.origin);
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') return false;
    const allowedApiOrigin = getAllowedApiOrigin();
    return (
      parsed.origin === window.location.origin ||
      (allowedApiOrigin !== null && parsed.origin === allowedApiOrigin)
    );
  } catch {
    return false;
  }
}

export function assertSafeSameOriginUrl(url: string): string {
  if (!isSafeSameOriginUrl(url)) {
    throw new ApiError(400, 'INVALID_URL', 'URL de descarga no permitida.');
  }
  return url;
}

export async function downloadBinaryFile(url: string, fallbackFileName: string): Promise<void> {
  const resolved = resolveApiUrl(url);
  const safeUrl = assertSafeSameOriginUrl(resolved);

  let response: Response;
  try {
    response = await fetch(safeUrl, {
      method: 'GET',
      credentials: 'include',
    });
  } catch (err) {
    if (err instanceof ApiError) throw err;
    throw new ApiError(0, 'NETWORK_ERROR', resolveErrorMessage('NETWORK_ERROR', undefined));
  }

  if (!response.ok) {
    throw await buildHttpError(response, url, 'DOWNLOAD_FAILED');
  }

  const blob = await response.blob();
  const disposition = response.headers.get('content-disposition');
  let fileName = fallbackFileName;
  if (disposition) {
    const match = disposition.match(/filename\*?=(?:UTF-8''|")?([^";]+)/i);
    if (match?.[1]) {
      const raw = match[1].replace(/"/g, '');
      try {
        fileName = decodeURIComponent(raw);
      } catch {
        fileName = raw;
      }
    }
  }

  const objectUrl = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = objectUrl;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
}
