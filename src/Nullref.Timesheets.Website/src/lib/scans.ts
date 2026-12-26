import type { TimesheetDocument } from './api'

/** Same limit as the server: PDF, JPG, PNG or HEIC up to 10 MB. */
export const MAX_SCAN_BYTES = 10 * 1024 * 1024
export const SCAN_ACCEPT =
  '.pdf,.jpg,.jpeg,.png,.heic,application/pdf,image/jpeg,image/png,image/heic'

const ALLOWED = /\.(pdf|jpe?g|png|heic)$/i

/** A sentence for a file the server would refuse, or null when it can be sent. The server checks the bytes again. */
export function scanProblem(file: { name: string; size: number }): string | null {
  if (!ALLOWED.test(file.name)) return 'Choose a PDF, JPG, PNG or HEIC file.'
  if (file.size > MAX_SCAN_BYTES)
    return 'That file is larger than 10 MB. Choose a smaller photo or PDF.'
  if (file.size === 0) return 'That file is empty.'
  return null
}

export function formatSize(bytes: number): string {
  if (bytes < 1024 * 1024) return `${Math.max(1, Math.round(bytes / 1024))} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

/** Whether the browser can show the scan itself (HEIC photos cannot be shown, only downloaded). */
export function canPreview(doc: Pick<TimesheetDocument, 'contentType'>): boolean {
  return (
    doc.contentType === 'application/pdf' ||
    doc.contentType === 'image/jpeg' ||
    doc.contentType === 'image/png'
  )
}
