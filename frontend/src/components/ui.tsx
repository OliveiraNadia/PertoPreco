import { useEffect, type ButtonHTMLAttributes, type InputHTMLAttributes, type ReactNode, type SelectHTMLAttributes } from 'react';
import { AlertTriangle, Inbox, Loader2, RefreshCw, X } from 'lucide-react';

type Variant = 'primary' | 'secondary' | 'ghost' | 'danger';
export function Button({ variant = 'primary', loading, icon, children, className = '', ...rest }:
  ButtonHTMLAttributes<HTMLButtonElement> & { variant?: Variant; loading?: boolean; icon?: ReactNode }) {
  return (
    <button className={`btn btn-${variant} ${className}`} disabled={loading || rest.disabled} {...rest}>
      {loading ? <Loader2 size={16} className="spin" /> : icon}
      {children && <span>{children}</span>}
    </button>
  );
}

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <header className="page-header">
      <div>
        <h1>{title}</h1>
        {subtitle && <p className="muted">{subtitle}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </header>
  );
}

export function Card({ title, actions, children, className = '', testId }: { title?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string; testId?: string }) {
  return (
    <section className={`card ${className}`} data-testid={testId}>
      {(title || actions) && (
        <div className="card-head">
          {title && <h2>{title}</h2>}
          {actions}
        </div>
      )}
      {children}
    </section>
  );
}

export type BadgeTone = 'green' | 'gray' | 'amber' | 'red' | 'blue' | 'orange' | 'violet';
export const Badge = ({ tone = 'gray', children }: { tone?: BadgeTone; children: ReactNode }) => <span className={`badge badge-${tone}`}>{children}</span>;

export const Spinner = ({ label = 'Carregando…' }: { label?: string }) => (
  <div className="state" role="status" data-testid="loading"><Loader2 className="spin" size={28} /><span>{label}</span></div>
);

export const EmptyState = ({ title, hint, action }: { title: string; hint?: string; action?: ReactNode }) => (
  <div className="state empty" data-testid="empty-state"><Inbox size={32} /><strong>{title}</strong>{hint && <span className="muted">{hint}</span>}{action}</div>
);

export const ErrorState = ({ error, onRetry }: { error: Error; onRetry?: () => void }) => (
  <div className="state error" role="alert" data-testid="error-state">
    <AlertTriangle size={30} />
    <strong>Não foi possível carregar os dados</strong>
    <span className="muted">{error.message}</span>
    {onRetry && <Button variant="secondary" icon={<RefreshCw size={16} />} onClick={onRetry}>Tentar novamente</Button>}
  </div>
);

interface FieldProps { label: string; error?: string; hint?: string; children: ReactNode; className?: string }
export const Field = ({ label, error, hint, children, className = '' }: FieldProps) => (
  <label className={`field ${error ? 'has-error' : ''} ${className}`}>
    <span className="field-label">{label}</span>
    {children}
    {error ? <span className="field-error" role="alert">{error}</span> : hint ? <span className="field-hint">{hint}</span> : null}
  </label>
);
export const Input = (props: InputHTMLAttributes<HTMLInputElement>) => <input className="input" {...props} />;
export const Select = ({ children, ...props }: SelectHTMLAttributes<HTMLSelectElement>) => <select className="input" {...props}>{children}</select>;

export function Modal({ title, open, onClose, children, footer, wide }: { title: string; open: boolean; onClose: () => void; children: ReactNode; footer?: ReactNode; wide?: boolean }) {
  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [open, onClose]);
  if (!open) return null;
  return (
    <div className="modal-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`modal ${wide ? 'modal-wide' : ''}`} role="dialog" aria-modal="true" aria-label={title}>
        <div className="modal-head">
          <h2>{title}</h2>
          <button className="icon-btn" aria-label="Fechar" onClick={onClose}><X size={18} /></button>
        </div>
        <div className="modal-body">{children}</div>
        {footer && <div className="modal-foot">{footer}</div>}
      </div>
    </div>
  );
}

export function ConfirmDialog({ open, title, message, confirmLabel = 'Confirmar', onConfirm, onClose, loading }:
  { open: boolean; title: string; message: ReactNode; confirmLabel?: string; onConfirm: () => void; onClose: () => void; loading?: boolean }) {
  return (
    <Modal open={open} title={title} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancelar</Button><Button variant="danger" loading={loading} onClick={onConfirm} data-testid="confirm-button">{confirmLabel}</Button></>}>
      <p>{message}</p>
    </Modal>
  );
}

export function StatCard({ label, value, icon, hint, tone = 'green', testId }: { label: string; value: ReactNode; icon: ReactNode; hint?: string; tone?: BadgeTone; testId?: string }) {
  return (
    <div className="stat" data-testid={testId}>
      <div className={`stat-icon tone-${tone}`}>{icon}</div>
      <div>
        <div className="stat-value">{value}</div>
        <div className="stat-label">{label}</div>
        {hint && <div className="stat-hint">{hint}</div>}
      </div>
    </div>
  );
}
