import { useEffect, useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import type { CaseMember } from '../../types/api';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Modal } from '../ui/Modal';

interface InviteMemberModalProps {
  open: boolean;
  members: CaseMember[];
  onClose: () => void;
  onInvite: (email: string) => Promise<void>;
}

export function InviteMemberModal({ open, members, onClose, onInvite }: InviteMemberModalProps) {
  const [email, setEmail] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) setError(null);
  }, [open]);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const cleaned = email.trim();
    if (!cleaned || !cleaned.includes('@')) {
      setError('Ingresa un correo electrónico válido.');
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await onInvite(cleaned);
      setEmail('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'No fue posible enviar la invitación.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal
      open={open}
      title="Participantes del caso"
      description="Invita a una persona por correo para revisar folios y hechos de este expediente."
      onClose={onClose}
    >
      <form onSubmit={handleSubmit} className="space-y-3">
        {error ? (
          <div
            role="alert"
            className="rounded-md border border-state-dispute-border bg-state-dispute-bg px-3 py-2 text-xs text-state-dispute"
          >
            {error}
          </div>
        ) : null}

        <div className="flex flex-col gap-2 sm:flex-row">
          <input
            type="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            placeholder="correo@dominio.com"
            aria-label="Correo electrónico para invitar"
            className="h-11 flex-1 rounded-md border border-border-strong bg-surface px-3 text-base text-ink placeholder:text-ink-muted focus:border-focus focus-visible:outline-2 focus-visible:outline-focus sm:h-9 sm:text-sm"
          />
          <Button type="submit" variant="primary" disabled={submitting}>
            {submitting ? 'Invitando…' : 'Invitar'}
          </Button>
        </div>
      </form>

      {members.length > 0 ? (
        <div className="mt-5 border-t border-border pt-4">
          <h3 className="text-xs font-medium text-ink-secondary">Acceso actual</h3>
          <ul className="mt-2 divide-y divide-border">
            {members.map((member) => (
              <li key={member.id} className="flex items-center justify-between gap-2 py-2 text-sm">
                <div className="min-w-0">
                  <p className="truncate font-medium text-ink">
                    {member.full_name ?? member.email}
                  </p>
                  {member.full_name ? (
                    <p className="truncate text-xs text-ink-muted">{member.email}</p>
                  ) : null}
                </div>
                <Badge tone={member.status === 'active' ? 'neutral' : 'review'}>
                  {member.role === 'owner'
                    ? 'Titular'
                    : member.status === 'invited'
                      ? 'Invitado'
                      : 'Colaborador'}
                </Badge>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </Modal>
  );
}
