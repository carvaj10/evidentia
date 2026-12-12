import type { ErrorCatalogResponse, Locale } from '../types/api';

type CatalogMap = Record<string, { es: string; en: string }>;

let catalogCache: CatalogMap | null = null;
let inflightRequest: Promise<CatalogMap> | null = null;

const FALLBACK_MESSAGES: Record<string, { es: string; en: string }> = {
  NETWORK_ERROR: {
    es: 'No fue posible completar la solicitud. Verifica tu conexión e intenta de nuevo.',
    en: 'Could not complete the request. Check your connection and try again.',
  },
  UNAUTHORIZED: {
    es: 'Tu sesión expiró o no está activa. Inicia sesión nuevamente.',
    en: 'Your session expired or is not active. Please sign in again.',
  },
  FORBIDDEN: {
    es: 'No tienes permisos para realizar esta acción en este caso.',
    en: 'You do not have permission to perform this action in this case.',
  },
  NOT_FOUND: {
    es: 'El recurso solicitado no se encontró.',
    en: 'The requested resource was not found.',
  },
  VALIDATION_ERROR: {
    es: 'Revisa los campos ingresados e intenta nuevamente.',
    en: 'Please review the entered fields and try again.',
  },
  DOWNLOAD_FAILED: {
    es: 'No fue posible descargar el archivo solicitado.',
    en: 'Could not download the requested file.',
  },
  INVALID_RESPONSE: {
    es: 'El servidor devolvió una respuesta inesperada. Intenta nuevamente.',
    en: 'The server returned an unexpected response. Please try again.',
  },
  UNKNOWN_ERROR: {
    es: 'Ocurrió un error al procesar la solicitud.',
    en: 'An error occurred while processing the request.',
  },
  'Security.ClientHeaderRequired': {
    es: 'Falta la cabecera de seguridad del cliente (X-Evidentia-Client). Recarga la página e intenta nuevamente.',
    en: 'Missing client security header (X-Evidentia-Client). Reload and try again.',
  },
  'Identity.GoogleSignInNotConfigured': {
    es: 'El inicio de sesión con Google no está configurado en el servidor (GOOGLE_CLIENT_ID).',
    en: 'Google Sign-In is not configured on the server (GOOGLE_CLIENT_ID).',
  },
  'Analyses.AiEngineUnavailable': {
    es: 'El motor de análisis de IA no está disponible en este momento. Verifica el servicio ai-engine e intenta de nuevo.',
    en: 'The AI analysis engine is currently unavailable. Check the ai-engine service and retry.',
  },
};

export function getPreferredLocale(): Locale {
  if (typeof navigator !== 'undefined' && navigator.language.toLowerCase().startsWith('en')) {
    return 'en';
  }
  return 'es';
}

function getCatalogBaseUrl(): string {
  if (typeof window !== 'undefined' && window.location.protocol === 'file:') {
    return '';
  }
  const raw = import.meta.env.VITE_API_URL?.trim() ?? '';
  return raw.replace(/\/+$/, '');
}

function normalizeCatalogPayload(data: unknown): CatalogMap | null {
  if (!data || typeof data !== 'object') return null;
  const out: CatalogMap = {};

  const ingestArray = (arr: unknown[]) => {
    for (const item of arr) {
      if (!item || typeof item !== 'object') continue;
      const rec = item as Record<string, unknown>;
      const code = typeof rec.code === 'string' ? rec.code : null;
      if (!code) continue;
      const es =
        (typeof rec.es === 'string' && rec.es) ||
        (typeof rec.message === 'string' && rec.message) ||
        (typeof rec.description === 'string' && rec.description) ||
        '';
      const en = (typeof rec.en === 'string' && rec.en) || es;
      if (es) out[code] = { es, en };
    }
  };

  if (Array.isArray(data)) {
    ingestArray(data);
    return Object.keys(out).length > 0 ? out : null;
  }

  const obj = data as Record<string, unknown>;
  if (Array.isArray(obj.items)) {
    ingestArray(obj.items);
    return Object.keys(out).length > 0 ? out : null;
  }
  if (Array.isArray(obj.errors)) {
    ingestArray(obj.errors);
    return Object.keys(out).length > 0 ? out : null;
  }

  const source =
    obj.errors && typeof obj.errors === 'object' && !Array.isArray(obj.errors)
      ? (obj.errors as Record<string, unknown>)
      : obj;

  for (const [code, val] of Object.entries(source)) {
    if (typeof val === 'string') {
      out[code] = { es: val, en: val };
    } else if (val && typeof val === 'object') {
      const entry = val as Record<string, unknown>;
      const es =
        (typeof entry.es === 'string' && entry.es) ||
        (typeof entry.message === 'string' && entry.message) ||
        '';
      const en = (typeof entry.en === 'string' && entry.en) || es;
      if (es) out[code] = { es, en };
    }
  }

  return Object.keys(out).length > 0 ? out : null;
}

export async function loadErrorCatalog(): Promise<CatalogMap> {
  if (catalogCache) return catalogCache;
  if (inflightRequest) return inflightRequest;

  const catalogUrl = `${getCatalogBaseUrl()}/api/error-catalog`;

  inflightRequest = fetch(catalogUrl, {
    method: 'GET',
    credentials: 'include',
    headers: { Accept: 'application/json' },
  })
    .then(async (res) => {
      if (!res.ok) return null;
      const data = (await res.json()) as ErrorCatalogResponse | CatalogMap | unknown[];
      return normalizeCatalogPayload(data);
    })
    .catch(() => null)
    .then((map) => {
      inflightRequest = null;
      if (map && Object.keys(map).length > 0) {
        catalogCache = map;
        return map;
      }
      return {};
    });

  return inflightRequest;
}

function interpolateParams(template: string, parameters?: Record<string, unknown>): string {
  if (!parameters) return template;
  return template.replace(/\{([^}]+)\}/g, (match, key: string) => {
    const val = parameters[key];
    return val === undefined || val === null ? match : String(val);
  });
}

export function resolveErrorMessage(
  code: string | undefined,
  serverMessage: string | undefined,
  locale: Locale = getPreferredLocale(),
  parameters?: Record<string, unknown>,
): string {
  if (code) {
    const fromCatalog = catalogCache?.[code]?.[locale] ?? catalogCache?.[code]?.es;
    if (fromCatalog) return interpolateParams(fromCatalog, parameters);

    const fromFallback = FALLBACK_MESSAGES[code]?.[locale];
    if (fromFallback) return interpolateParams(fromFallback, parameters);
  }

  if (serverMessage && serverMessage.trim().length > 0) {
    return interpolateParams(serverMessage, parameters);
  }

  return FALLBACK_MESSAGES.UNKNOWN_ERROR![locale];
}
