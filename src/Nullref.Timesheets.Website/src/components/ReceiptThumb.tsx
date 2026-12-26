import { useEffect, useState } from 'react'
import type { Expense } from '../lib/api'
import { useReceiptFile } from '../lib/queries'

type Receipt = Expense['receipts'][number]

/**
 * A receipt as a small preview: a thumbnail for a photo, a labelled tile for a PDF. Either opens the file in a new tab. The file is
 * fetched with the bearer token (an `<img src>` cannot send it), so it arrives as a blob and is shown through an object URL.
 */
export function ReceiptThumb({
  timesheetId,
  expenseId,
  receipt,
}: {
  timesheetId: string
  expenseId: string
  receipt: Receipt
}) {
  const file = useReceiptFile(timesheetId, expenseId, receipt.receiptId)
  const [url, setUrl] = useState<string | null>(null)

  useEffect(() => {
    if (!file.data) return
    const made = URL.createObjectURL(file.data)
    setUrl(made)
    return () => URL.revokeObjectURL(made)
  }, [file.data])

  const isImage = receipt.contentType.startsWith('image/')

  return (
    <a
      className="receipt-thumb"
      href={url ?? undefined}
      target="_blank"
      rel="noreferrer"
      aria-label={`Open receipt ${receipt.fileName}`}
      aria-disabled={url === null || undefined}
    >
      {isImage && url ? (
        <img src={url} alt={`Receipt: ${receipt.fileName}`} width={48} height={64} />
      ) : (
        <span className="receipt-tile" aria-hidden="true">
          {file.isError ? '!' : isImage ? '…' : 'PDF'}
        </span>
      )}
      <span className="receipt-name">{receipt.fileName}</span>
    </a>
  )
}
