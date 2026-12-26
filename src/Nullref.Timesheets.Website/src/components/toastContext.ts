import { createContext, useContext } from 'react'

export type Tone = 'success' | 'error'

export interface ToastApi {
  show: (text: string, tone?: Tone) => void
}

export const ToastContext = createContext<ToastApi | null>(null)

export function useToast(): ToastApi {
  const value = useContext(ToastContext)
  if (!value) throw new Error('useToast needs a ToastProvider')
  return value
}
