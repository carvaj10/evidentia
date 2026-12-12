import { Component, type ErrorInfo, type ReactNode } from 'react';
import { Button } from './Button';

interface ErrorBoundaryProps {
  children: ReactNode;
}

interface ErrorBoundaryState {
  hasError: boolean;
}

export class ErrorBoundary extends Component<ErrorBoundaryProps, ErrorBoundaryState> {
  state: ErrorBoundaryState = { hasError: false };

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }

  componentDidCatch(_error: Error, _info: ErrorInfo): void {
    // Error captured by boundary; UI falls back gracefully.
  }

  private handleReload = () => {
    window.location.reload();
  };

  render(): ReactNode {
    if (this.state.hasError) {
      return (
        <main className="flex min-h-dvh items-center justify-center bg-canvas px-4 py-12 text-ink">
          <section
            role="alert"
            className="w-full max-w-md rounded-[var(--radius-md)] border border-border bg-surface p-6 shadow-sm"
          >
            <h1 className="text-base font-semibold text-ink">Ocurrió un problema inesperado</h1>
            <p className="mt-2 text-sm leading-relaxed text-ink-secondary">
              La vista no pudo renderizarse correctamente. Recarga la aplicación para continuar con
              tu expediente.
            </p>
            <div className="mt-5">
              <Button variant="primary" size="sm" onClick={this.handleReload}>
                Recargar aplicación
              </Button>
            </div>
          </section>
        </main>
      );
    }

    return this.props.children;
  }
}
