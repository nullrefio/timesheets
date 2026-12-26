import { useState } from 'react'
import { ApiError } from '../lib/api'
import {
  useDownloadPayrollCsv,
  useExportPayrollBatch,
  usePayrollLayouts,
  usePayrollPreview,
} from '../lib/queries'
import { saveBlob } from '../lib/download'
import { ConfirmDialog, ErrorState, Field } from './ui'
import { SkeletonRows } from './Skeletons'

/**
 * Choose how a payroll batch is written for the provider and download it. There is no data preview: only what stops the layout, what is
 * worth a look, and the file's name and size.
 * A draft is locked when it is exported; an exported batch can be downloaded in any layout again.
 */
export function PayrollExportDialog({
  batchId,
  isDraft,
  open,
  onClose,
}: {
  batchId: string
  isDraft: boolean
  open: boolean
  onClose: () => void
}) {
  const layouts = usePayrollLayouts()
  const [layout, setLayout] = useState('Generic')
  const preview = usePayrollPreview(batchId, layout, open)
  const exportBatch = useExportPayrollBatch()
  const csv = useDownloadPayrollCsv()
  const chosen = layouts.data?.find((l) => l.key === layout)
  const p = preview.data
  const busy = exportBatch.isPending || csv.isPending
  const error = exportBatch.error ?? csv.error

  const download = () =>
    csv.mutate(
      { id: batchId, layout },
      {
        onSuccess: (blob) => {
          saveBlob(blob, p?.fileName ?? 'payroll.csv')
          onClose()
        },
      },
    )
  const confirm = () =>
    isDraft ? exportBatch.mutate({ id: batchId, layout }, { onSuccess: download }) : download()

  return (
    <ConfirmDialog
      open={open}
      title={isDraft ? 'Export this batch' : 'Download this batch'}
      confirmLabel={isDraft ? 'Export and download' : 'Download'}
      busy={busy}
      disabled={!p || p.problems.length > 0 || p.totalRows === 0}
      onCancel={onClose}
      onConfirm={confirm}
      consequence={
        <>
          {isDraft && (
            <p>
              Exporting locks the batch and the weeks in it, so they cannot go into another batch.
              Changes need a new batch.
            </p>
          )}
          <Field label="Layout">
            {(id) => (
              <select id={id} value={layout} onChange={(e) => setLayout(e.target.value)}>
                {(layouts.data ?? []).map((l) => (
                  <option key={l.key} value={l.key}>
                    {l.displayName}
                  </option>
                ))}
              </select>
            )}
          </Field>
          {chosen && <p className="muted">{chosen.description}</p>}
          {preview.isPending && <SkeletonRows rows={1} label="Checking the layout..." />}
          {preview.isError && (
            <p role="alert" className="state state-error">
              {preview.error instanceof ApiError
                ? preview.error.message
                : 'Could not check the layout.'}
            </p>
          )}
          {p && p.problems.length > 0 && (
            <div role="alert" className="state state-error">
              <p>This layout cannot be written yet:</p>
              <ul>
                {p.problems.map((x) => (
                  <li key={x}>{x}</li>
                ))}
              </ul>
            </div>
          )}
          {p && p.warnings.length > 0 && (
            <div role="status" className="state">
              <p>Worth a look:</p>
              <ul>
                {p.warnings.map((x) => (
                  <li key={x}>{x}</li>
                ))}
              </ul>
            </div>
          )}
          {p && (
            <p className="muted small">
              {p.fileName}: {p.totalRows} {p.totalRows === 1 ? 'row' : 'rows'}
            </p>
          )}
          {error != null && <ErrorState error={error} />}
        </>
      }
    />
  )
}
