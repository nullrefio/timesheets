import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { ToastContext } from './toastContext'
import type { Tone } from './toastContext'

interface ToastItem {
  id: number
  tone: Tone
  text: string
}

const LIFETIME_MS = { success: 4000, error: 8000 } as const

/** Short messages after an action: polite for success, assertive for a failure. Each one can be dismissed. */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<ToastItem[]>([])
  const next = useRef(1)
  const timers = useRef(new Map<number, number>())

  const dismiss = useCallback((id: number) => {
    window.clearTimeout(timers.current.get(id))
    timers.current.delete(id)
    setItems((list) => list.filter((t) => t.id !== id))
  }, [])

  const show = useCallback(
    (text: string, tone: Tone = 'success') => {
      const id = next.current++
      setItems((list) => [...list.slice(-2), { id, tone, text }])
      timers.current.set(
        id,
        window.setTimeout(() => dismiss(id), LIFETIME_MS[tone]),
      )
    },
    [dismiss],
  )

  useEffect(() => {
    const pending = timers.current
    return () => pending.forEach((t) => window.clearTimeout(t))
  }, [])

  const api = useMemo(() => ({ show }), [show])
  // Each toast carries its own live-region role, so nothing is on the page (or announced) until there is something to say.
  const render = (list: ToastItem[]) =>
    list.map((t) => (
      <div
        key={t.id}
        role={t.tone === 'error' ? 'alert' : 'status'}
        className={`toast toast-${t.tone}`}
      >
        <span>{t.text}</span>
        <button
          type="button"
          className="toast-x"
          aria-label="Dismiss"
          onClick={() => dismiss(t.id)}
        >
          ×
        </button>
      </div>
    ))

  return (
    <ToastContext.Provider value={api}>
      {children}
      <div className="toasts">{render(items)}</div>
    </ToastContext.Provider>
  )
}
