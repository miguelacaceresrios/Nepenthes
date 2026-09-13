import { useEffect, useState, type ReactNode } from 'react';
import { errorMessage } from '@/lib/api/client';
import { Button } from './Button';
import { Dialog } from './Dialog';
import { Field, FormError, Textarea } from './Form';

interface ConfirmDialogProps {
  open: boolean;
  title: string;
  description: ReactNode;
  confirmLabel: string;
  tone?: 'primary' | 'danger';
  onConfirm: () => Promise<unknown>;
  onClose: () => void;
}

export function ConfirmDialog({ open, title, description, confirmLabel, tone = 'primary', onConfirm, onClose }: ConfirmDialogProps) {
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) setError(null);
  }, [open]);

  async function confirm() {
    setPending(true);
    setError(null);
    try {
      await onConfirm();
      onClose();
    } catch (exception) {
      setError(errorMessage(exception));
    } finally {
      setPending(false);
    }
  }

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={title}
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={pending}>
            Cancelar
          </Button>
          <Button variant={tone} onClick={confirm} loading={pending}>
            {confirmLabel}
          </Button>
        </>
      }
    >
      <div className="space-y-3 text-sm text-stone-700">
        <div>{description}</div>
        <FormError message={error} />
      </div>
    </Dialog>
  );
}

interface ReasonDialogProps {
  open: boolean;
  title: string;
  description: ReactNode;
  confirmLabel: string;
  minLength?: number;
  onConfirm: (reason: string) => Promise<unknown>;
  onClose: () => void;
}

/** Confirmación de acciones sensibles que exigen un motivo auditable. */
export function ReasonDialog({ open, title, description, confirmLabel, minLength = 5, onConfirm, onClose }: ReasonDialogProps) {
  const [reason, setReason] = useState('');
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (open) {
      setReason('');
      setError(null);
    }
  }, [open]);

  const tooShort = reason.trim().length < minLength;

  async function confirm() {
    if (tooShort) return;
    setPending(true);
    setError(null);
    try {
      await onConfirm(reason.trim());
      onClose();
    } catch (exception) {
      setError(errorMessage(exception));
    } finally {
      setPending(false);
    }
  }

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={title}
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={pending}>
            Cancelar
          </Button>
          <Button variant="danger" onClick={confirm} loading={pending} disabled={tooShort}>
            {confirmLabel}
          </Button>
        </>
      }
    >
      <div className="space-y-4">
        <div className="text-sm text-stone-700">{description}</div>
        <Field label="Motivo" required hint={`Queda registrado en la auditoría. Mínimo ${minLength} caracteres.`}>
          {(id, describedBy) => (
            <Textarea
              id={id}
              aria-describedby={describedBy}
              rows={3}
              maxLength={250}
              value={reason}
              onChange={(event) => setReason(event.target.value)}
              placeholder="Ej.: el cliente devolvió el producto"
              autoFocus
            />
          )}
        </Field>
        <FormError message={error} />
      </div>
    </Dialog>
  );
}
