import { useEffect, useId, useRef } from 'react'
import type { ButtonHTMLAttributes, ReactNode } from 'react'
import { ApiError } from '../lib/api'

export function Spinner({ label = 'Loading' }: { label?: string }) {
  return (
    <div className="state" role="status" aria-live="polite">
      <span className="spinner" aria-hidden="true" /> {label}...
    </div>
  )
}

/** Shows the server's own message. Never substitutes made-up data (standards.md §26). */
export function ErrorState({ error, retry }: { error: unknown; retry?: () => void }) {
  const message =
    error instanceof ApiError
      ? error.message
      : 'Something went wrong. Check your connection and try again.'
  return (
    <div className="state state-error" role="alert">
      <p>{message}</p>
      {retry && (
        <button type="button" className="btn" onClick={retry}>
          Try again
        </button>
      )}
    </div>
  )
}

export function EmptyState({ children }: { children: ReactNode }) {
  return <div className="state state-empty">{children}</div>
}

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'danger' | 'quiet'
  size?: 'sm' | 'lg'
  busy?: boolean
}

export function Button({
  variant,
  size,
  busy,
  disabled,
  children,
  className,
  ...rest
}: ButtonProps) {
  const classes = [
    'btn',
    variant ? `btn-${variant}` : '',
    size ? `btn-${size}` : '',
    className ?? '',
  ]
    .filter(Boolean)
    .join(' ')
  return (
    <button
      type="button"
      {...rest}
      className={classes}
      disabled={disabled || busy}
      aria-busy={busy || undefined}
    >
      {busy ? 'Working...' : children}
    </button>
  )
}

/**
 * An on/off switch for a yes-or-no setting or filter (a native checkbox with the switch role, so the keyboard and screen readers
 * behave as for any checkbox). Use this, not a bare checkbox, for every binary filter.
 */
export function Toggle({
  checked,
  onChange,
  label,
  ariaLabel,
  disabled,
  id,
  className,
}: {
  checked: boolean
  onChange: (checked: boolean) => void
  label?: ReactNode
  /** Needed when there is no visible `label`, as in a table cell. */
  ariaLabel?: string
  disabled?: boolean
  id?: string
  className?: string
}) {
  return (
    <label className={['toggle', className ?? ''].filter(Boolean).join(' ')}>
      <input
        id={id}
        type="checkbox"
        role="switch"
        checked={checked}
        disabled={disabled}
        aria-label={ariaLabel}
        onChange={(e) => onChange(e.target.checked)}
      />
      <span className="toggle-track" aria-hidden="true" />
      {label !== undefined && <span className="toggle-label">{label}</span>}
    </label>
  )
}

export function Field({
  label,
  hint,
  inline,
  children,
}: {
  label: string
  hint?: string
  /** Puts the label beside the control, for a short filter such as "Sort by". */
  inline?: boolean
  children: (id: string) => ReactNode
}) {
  const id = useId()
  return (
    <div className={inline ? 'field field-inline' : 'field'}>
      <label htmlFor={id}>{label}</label>
      {children(id)}
      {hint && <small>{hint}</small>}
    </div>
  )
}

/** The title row every page opens with: h1, an optional subtitle, and an actions slot on the right. */
export function PageHeader({
  title,
  subtitle,
  actions,
}: {
  title: ReactNode
  subtitle?: ReactNode
  actions?: ReactNode
}) {
  return (
    <header className="page-head">
      <div>
        <h1>{title}</h1>
        {subtitle && <p className="page-sub">{subtitle}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </header>
  )
}

export function Card({
  title,
  actions,
  children,
}: {
  title?: string
  actions?: ReactNode
  children: ReactNode
}) {
  return (
    <section className="card">
      {(title || actions) && (
        <header className="card-head">
          {title && <h2>{title}</h2>}
          {actions}
        </header>
      )}
      {children}
    </section>
  )
}

/**
 * Irreversible actions go behind this, and the text says what will really happen (standards.md §26).
 * Built on the native dialog element so focus is trapped and Escape closes it.
 */
/** A dialog that only informs: a title, content and one Close button. */
export function InfoDialog({
  title,
  children,
  onClose,
  hideClose,
}: {
  title: string
  children: ReactNode
  onClose: () => void
  /** Leaves out the Close button while the content offers its own way back. */
  hideClose?: boolean
}) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const dialog = ref.current
    if (!dialog || dialog.open) return
    if (dialog.showModal) dialog.showModal()
    else dialog.setAttribute('open', '')
  }, [])

  return (
    <dialog
      ref={ref}
      className="dialog dialog-wide"
      aria-labelledby="info-dialog-title"
      onCancel={onClose}
    >
      <h2 id="info-dialog-title">{title}</h2>
      <div className="dialog-body">
        <div className="stack">{children}</div>
        {!hideClose && (
          <div className="row row-end">
            <Button onClick={onClose}>Close</Button>
          </div>
        )}
      </div>
    </dialog>
  )
}

/** A modal dialog around a form that brings its own buttons. It opens when it is shown; Escape calls `onClose`. */
export function FormDialog({
  title,
  children,
  onClose,
}: {
  title: string
  children: ReactNode
  onClose: () => void
}) {
  const ref = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  useEffect(() => {
    const dialog = ref.current
    if (!dialog || dialog.open) return
    if (dialog.showModal) dialog.showModal()
    else dialog.setAttribute('open', '')
  }, [])

  return (
    <dialog
      ref={ref}
      className="dialog dialog-wide"
      aria-labelledby={titleId}
      onCancel={(e) => {
        e.preventDefault()
        onClose()
      }}
    >
      <h2 id={titleId}>{title}</h2>
      <div className="dialog-body">{children}</div>
    </dialog>
  )
}

export function ConfirmDialog({
  open,
  title,
  consequence,
  confirmLabel,
  danger,
  busy,
  disabled,
  onConfirm,
  onCancel,
}: {
  open: boolean
  title: string
  consequence: ReactNode
  confirmLabel: string
  danger?: boolean
  busy?: boolean
  disabled?: boolean
  onConfirm: () => void
  onCancel: () => void
}) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => {
    const dialog = ref.current
    if (!dialog) return
    if (open && !dialog.open) {
      if (dialog.showModal) dialog.showModal()
      else dialog.setAttribute('open', '')
    }
    if (!open && dialog.open) {
      if (dialog.close) dialog.close()
      else dialog.removeAttribute('open')
    }
  }, [open])

  return (
    <dialog ref={ref} className="dialog" aria-labelledby="dialog-title" onCancel={onCancel}>
      <h2 id="dialog-title">{title}</h2>
      <div className="dialog-body">
        <div className="stack">{consequence}</div>
        <div className="row row-end">
          <Button onClick={onCancel}>Cancel</Button>
          <Button
            variant={danger ? 'danger' : 'primary'}
            busy={busy}
            disabled={disabled}
            onClick={onConfirm}
          >
            {confirmLabel}
          </Button>
        </div>
      </div>
    </dialog>
  )
}
