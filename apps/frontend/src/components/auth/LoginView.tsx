import { useCallback, useEffect, useRef, useState } from 'react';
import bg3dLogin from '../../assets/bg-3d-login.webp';
import bg3dPedestal from '../../assets/bg-3d-pedestal.webp';
import { ApiError } from '../../api/client';
import { authApi } from '../../api/endpoints';
import { Button } from '../ui/Button';
import { EvidentiaLogo } from '../ui/EvidentiaLogo';

interface GoogleCredentialResponse {
  credential?: string;
}

interface GoogleIdentityAccounts {
  id: {
    initialize: (config: {
      client_id: string;
      callback: (response: GoogleCredentialResponse) => void;
    }) => void;
    renderButton: (
      parent: HTMLElement,
      options: {
        type?: 'standard' | 'icon';
        theme?: 'outline' | 'filled_black' | 'filled_blue';
        size?: 'large' | 'medium' | 'small';
        text?: 'signin_with' | 'continue_with' | 'signup_with';
        shape?: 'rectangular' | 'pill';
        width?: number;
        locale?: string;
      },
    ) => void;
    prompt: () => void;
    disableAutoSelect?: () => void;
  };
}

declare global {
  interface Window {
    google?: {
      accounts?: GoogleIdentityAccounts;
    };
  }
}

interface LoginViewProps {
  error: string | null;
  onRetry: () => void;
}

function isLocalEnvironment(): boolean {
  if (typeof window === 'undefined') return false;
  const host = window.location.hostname;
  return (
    import.meta.env.DEV ||
    host === 'localhost' ||
    host === '127.0.0.1' ||
    window.location.protocol === 'file:'
  );
}

export function LoginView({ error, onRetry }: LoginViewProps) {
  const [submitting, setSubmitting] = useState(false);
  const [localError, setLocalError] = useState<string | null>(null);
  const [devEmail, setDevEmail] = useState('demo@evidentia.test');
  const [showDevForm, setShowDevForm] = useState(false);
  const [gisReady, setGisReady] = useState(false);
  const googleButtonRef = useRef<HTMLDivElement | null>(null);
  const onRetryRef = useRef(onRetry);
  const submittingRef = useRef(false);

  onRetryRef.current = onRetry;

  const googleClientId = import.meta.env.VITE_GOOGLE_CLIENT_ID?.trim() ?? '';
  const allowDevSignIn = isLocalEnvironment();

  const submitCredential = useCallback(async (credential: string) => {
    if (submittingRef.current) return;
    submittingRef.current = true;
    setSubmitting(true);
    setLocalError(null);
    try {
      await authApi.signInWithGoogle(credential);
      onRetryRef.current();
    } catch (err) {
      const msg =
        err instanceof ApiError ? err.message : 'No fue posible iniciar sesión. Intenta de nuevo.';
      setLocalError(msg);
    } finally {
      submittingRef.current = false;
      setSubmitting(false);
    }
  }, []);

  useEffect(() => {
    if (!googleClientId || typeof window === 'undefined' || window.location.protocol === 'file:') {
      return;
    }

    let cancelled = false;
    const initGis = () => {
      if (cancelled || !window.google?.accounts?.id || !googleButtonRef.current) return;
      window.google.accounts.id.initialize({
        client_id: googleClientId,
        callback: (res) => {
          if (res.credential) {
            void submitCredential(res.credential);
          }
        },
      });
      googleButtonRef.current.innerHTML = '';
      window.google.accounts.id.renderButton(googleButtonRef.current, {
        type: 'standard',
        theme: 'filled_black',
        size: 'large',
        text: 'continue_with',
        shape: 'rectangular',
        width: 332,
        locale: 'es',
      });
      setGisReady(true);
    };

    if (window.google?.accounts?.id) {
      initGis();
      return;
    }

    const existing = document.querySelector<HTMLScriptElement>(
      'script[src="https://accounts.google.com/gsi/client"]',
    );
    if (existing) {
      existing.addEventListener('load', initGis);
      return () => {
        cancelled = true;
        existing.removeEventListener('load', initGis);
      };
    }

    const script = document.createElement('script');
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.defer = true;
    script.onload = initGis;
    script.onerror = () => {
      if (!cancelled) {
        setLocalError('No fue posible cargar Google Identity Services. Verifica tu conexión.');
      }
    };
    document.head.appendChild(script);

    return () => {
      cancelled = true;
    };
  }, [googleClientId, submitCredential]);

  const handleFallbackGoogleLogin = () => {
    if (window.google?.accounts?.id && googleClientId) {
      setLocalError(null);
      window.google.accounts.id.prompt();
      return;
    }
    if (!googleClientId) {
      setLocalError(
        allowDevSignIn
          ? 'VITE_GOOGLE_CLIENT_ID no está configurado. Usa el acceso local de desarrollo o configura el Client ID en .env.local.'
          : 'El acceso con Google no está configurado en este entorno (falta VITE_GOOGLE_CLIENT_ID).',
      );
      if (allowDevSignIn) setShowDevForm(true);
      return;
    }
    setLocalError('Google Identity Services aún está cargando. Espera un momento e intenta de nuevo.');
  };

  const handleRetryClick = () => {
    setLocalError(null);
    onRetry();
  };

  const handleDevSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const cleaned = devEmail.trim();
    if (!cleaned) return;
    const credential = cleaned.startsWith('dev:') ? cleaned : `dev:${cleaned}`;
    void submitCredential(credential);
  };

  const displayError = localError ?? error;

  return (
    <main className="relative flex min-h-dvh flex-col justify-between overflow-hidden bg-canvas px-6 py-8 text-ink">
      <div aria-hidden="true" className="pointer-events-none fixed inset-0 select-none overflow-hidden">
        <img
          src={bg3dLogin}
          alt=""
          className="h-full w-full object-cover object-center opacity-75"
        />
        <div className="absolute inset-0 bg-[radial-gradient(ellipse_at_center,var(--color-canvas)_22%,transparent_72%)] opacity-85" />
      </div>
      <header className="relative z-10 mx-auto flex w-full max-w-5xl items-center justify-between">
        <div className="flex items-center gap-2">
          <EvidentiaLogo
            variant="3d"
            className="h-7 w-7 rounded-[7px] ring-1 ring-white/15 shadow-[0_4px_14px_rgba(0,0,0,0.85)]"
          />
          <span className="brand-wordmark text-[15px] font-semibold">Evidentia</span>
        </div>
      </header>

      <section className="glass-panel-elevated relative z-10 mx-auto flex w-full max-w-[388px] flex-col items-center overflow-hidden rounded-2xl px-7 py-10 text-center">
        <div
          aria-hidden="true"
          className="pointer-events-none absolute inset-x-0 bottom-0 z-0 h-44 select-none opacity-45 [mask-image:radial-gradient(ellipse_at_bottom,black_0%,transparent_72%)] [-webkit-mask-image:radial-gradient(ellipse_at_bottom,black_0%,transparent_72%)]"
        >
          <img src={bg3dPedestal} alt="" className="h-full w-full object-cover object-bottom" />
        </div>
        <EvidentiaLogo
          variant="3d"
          className="relative z-10 mb-6 h-[74px] w-[74px] rounded-[18px] ring-1 ring-white/20 shadow-[0_20px_48px_rgba(0,0,0,0.9),0_0_28px_rgba(255,255,255,0.08)]"
        />

        <h1 className="font-display text-platinum relative z-10 text-[28px] font-semibold leading-[1.15] text-balance">
          Inicia sesión en Evidentia
        </h1>
        <p className="relative z-10 mt-2.5 max-w-[30ch] text-sm leading-[1.55] text-balance text-ink-secondary">
          Sube tus pruebas de un problema (un contrato incumplido, un cobro injusto) y la IA te dice qué demuestran y cómo reclamar.
        </p>

        {displayError ? (
          <div
            role="alert"
            className="relative z-10 mt-5 w-full rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-3.5 py-2.5 text-left text-xs leading-relaxed text-state-dispute"
          >
            <p>{displayError}</p>
            <button
              type="button"
              onClick={handleRetryClick}
              className="mt-1.5 font-medium underline underline-offset-2"
            >
              Reintentar
            </button>
          </div>
        ) : null}

        <div className="relative z-10 mt-7 flex w-full flex-col gap-3">
          {googleClientId ? (
            <div
              ref={googleButtonRef}
              className={gisReady ? 'flex w-full justify-center' : 'hidden'}
            />
          ) : null}

          {!gisReady ? (
            <Button
              variant="primary"
              disabled={submitting}
              onClick={handleFallbackGoogleLogin}
              className="h-10 w-full justify-center text-sm sm:h-10 sm:text-sm"
            >
              <svg width="15" height="15" viewBox="0 0 24 24" aria-hidden="true" className="shrink-0">
                <path
                  fill="currentColor"
                  d="M21.35 11.1h-9.18v2.98h5.27c-.23 1.48-1.66 4.35-5.27 4.35-3.17 0-5.76-2.63-5.76-5.87s2.59-5.87 5.76-5.87c1.81 0 3.02.77 3.71 1.44l2.53-2.44C16.78 4.18 14.68 3.25 12.17 3.25 7.21 3.25 3.2 7.28 3.2 12.25s4.01 9 8.97 9c5.18 0 8.62-3.64 8.62-8.77 0-.59-.06-1.04-.14-1.38Z"
                />
              </svg>
              Continuar con Google
            </Button>
          ) : null}

          {allowDevSignIn ? (
            <div className="pt-1">
              {!showDevForm ? (
                <button
                  type="button"
                  onClick={() => setShowDevForm(true)}
                  className="text-xs text-ink-muted transition-colors hover:text-ink"
                >
                  Acceso local de desarrollo
                </button>
              ) : (
                <form
                  onSubmit={handleDevSubmit}
                  className="mt-1 flex flex-col gap-2 rounded-[var(--radius-sm)] border border-border-subtle bg-surface-subtle p-3 text-left"
                >
                  <label htmlFor="dev-email" className="text-[11px] font-medium text-ink-secondary">
                    Correo local (envía <code className="font-mono">dev:correo</code>)
                  </label>
                  <div className="flex gap-2">
                    <input
                      id="dev-email"
                      type="email"
                      required
                      value={devEmail}
                      onChange={(e) => setDevEmail(e.target.value)}
                      placeholder="demo@evidentia.test"
                      className="h-9 min-w-0 flex-1 rounded-[var(--radius-sm)] border border-border bg-canvas px-2.5 text-xs text-ink placeholder:text-ink-muted focus:border-border-strong focus:outline-none"
                    />
                    <Button type="submit" variant="secondary" disabled={submitting} className="h-9 px-3 text-xs">
                      Entrar
                    </Button>
                  </div>
                </form>
              )}
            </div>
          ) : null}
        </div>
      </section>

      <footer className="relative z-10 mx-auto flex w-full max-w-5xl items-center justify-center text-xs text-ink-muted">
        <span className="text-center">Evidentia ordena y analiza tus pruebas con IA. No reemplaza la asesoría de un abogado.</span>
      </footer>
    </main>
  );
}
