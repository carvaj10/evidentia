import { useEffect, useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import type { CreateCasePayload } from '../../types/api';
import { Button } from '../ui/Button';
import { Modal } from '../ui/Modal';

interface CreateCaseModalProps {
  open: boolean;
  onClose: () => void;
  onSubmit: (payload: CreateCasePayload) => Promise<void>;
}

export function CreateCaseModal({ open, onClose, onSubmit }: CreateCaseModalProps) {
  const [title, setTitle] = useState('');
  const [counterparty, setCounterparty] = useState('');
  const [referenceNumber, setReferenceNumber] = useState('');
  const [description, setDescription] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) setError(null);
  }, [open]);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const trimmedTitle = title.trim();
    if (!trimmedTitle) {
      setError('Ingresa un título para identificar el caso.');
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await onSubmit({
        title: trimmedTitle,
        counterparty: counterparty.trim() || undefined,
        reference_number: referenceNumber.trim() || undefined,
        description: description.trim() || undefined,
      });
      setTitle('');
      setCounterparty('');
      setReferenceNumber('');
      setDescription('');
      onClose();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No fue posible crear el caso.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal
      open={open}
      title="Nuevo caso"
      description="Ponle un nombre y cuéntanos qué pasó con tus palabras. Podrás cambiarlo después."
      onClose={onClose}
    >
      <form onSubmit={handleSubmit} className="space-y-4">
        {error ? (
          <div
            role="alert"
            className="rounded-md border border-state-dispute-border bg-state-dispute-bg px-3 py-2 text-xs text-state-dispute"
          >
            {error}
          </div>
        ) : null}

        <div>
          <label htmlFor="case-title" className="block text-xs font-medium text-ink">
            Título del caso <span className="text-state-dispute">*</span>
          </label>
          <input
            id="case-title"
            type="text"
            required
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            placeholder="Ej. Devolución de depósito de arriendo"
            className="mt-1 h-11 w-full rounded-md border border-border-strong bg-surface px-3 text-base text-ink placeholder:text-ink-muted focus:border-focus focus-visible:outline-2 focus-visible:outline-focus sm:h-9 sm:text-sm"
          />
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label htmlFor="case-counterparty" className="block text-xs font-medium text-ink">
              Contraparte
            </label>
            <input
              id="case-counterparty"
              type="text"
              value={counterparty}
              onChange={(e) => setCounterparty(e.target.value)}
              placeholder="Persona o entidad"
              className="mt-1 h-11 w-full rounded-md border border-border-strong bg-surface px-3 text-base text-ink placeholder:text-ink-muted focus:border-focus focus-visible:outline-2 focus-visible:outline-focus sm:h-9 sm:text-sm"
            />
          </div>

          <div>
            <label htmlFor="case-ref" className="block text-xs font-medium text-ink">
              Radicado o referencia
            </label>
            <input
              id="case-ref"
              type="text"
              value={referenceNumber}
              onChange={(e) => setReferenceNumber(e.target.value)}
              placeholder="Opcional"
              className="mt-1 h-11 w-full rounded-md border border-border-strong bg-surface px-3 text-base text-ink tabular-nums placeholder:text-ink-muted focus:border-focus focus-visible:outline-2 focus-visible:outline-focus sm:h-9 sm:text-sm"
            />
          </div>
        </div>

        <div>
          <label htmlFor="case-description" className="block text-xs font-medium text-ink">
            Resumen breve
          </label>
          <textarea
            id="case-description"
            rows={3}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            placeholder="Contexto inicial del conflicto y objetivo de la reclamación"
            className="mt-1 w-full resize-none rounded-md border border-border-strong bg-surface px-3 py-2 text-base text-ink placeholder:text-ink-muted focus:border-focus focus-visible:outline-2 focus-visible:outline-focus sm:text-sm"
          />
        </div>

        <div className="flex flex-col-reverse gap-2 pt-2 sm:flex-row sm:justify-end">
          <Button variant="secondary" onClick={onClose} disabled={submitting}>
            Cancelar
          </Button>
          <Button type="submit" variant="primary" disabled={submitting}>
            {submitting ? 'Creando…' : 'Crear caso'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}
