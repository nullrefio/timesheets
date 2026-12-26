import { useEffect, useState } from 'react'
import type { TimesheetDocument } from '../lib/api'
import {
  useDeleteTimesheetDocument,
  useTimesheetDocumentFile,
  useUploadTimesheetDocument,
} from '../lib/queries'
import { SCAN_ACCEPT, canPreview, formatSize, scanProblem } from '../lib/scans'
import { PdfPreview } from './PdfPreview'
import { Button, Card, ErrorState, FormDialog } from './ui'

/**
 * The facility's paper timesheet, kept with the week. A scan is always stored; when it could be read, the week grid offers to fill
 * itself from it (as unsaved suggestions). `onView` opens a scan in a dialog so the hours can be checked against it.
 */
export function ScanCard({
  sheetId,
  scans,
  editable,
  viewing,
  onView,
}: {
  sheetId: string
  scans: readonly TimesheetDocument[]
  editable: boolean
  viewing: string | null
  onView: (documentId: string | null) => void
}) {
  const upload = useUploadTimesheetDocument()
  const remove = useDeleteTimesheetDocument()
  const [fileError, setFileError] = useState<string | null>(null)

  if (!editable && scans.length === 0) return null

  function pick(files: FileList | null) {
    const file = files?.[0]
    setFileError(null)
    if (!file) return
    const problem = scanProblem(file)
    if (problem) {
      setFileError(problem)
      return
    }
    upload.mutate({ id: sheetId, file }, { onSuccess: (doc) => onView(doc.documentId) })
  }

  return (
    <Card title="Facility timesheet">
      <div className="stack">
        {editable && (
          <div className="row">
            <label className="btn">
              Upload facility timesheet
              <input
                className="skip"
                type="file"
                accept={SCAN_ACCEPT}
                onChange={(ev) => {
                  pick(ev.target.files)
                  ev.target.value = ''
                }}
              />
            </label>
            <span className="muted">
              PDF, JPG, PNG or HEIC, up to 10 MB. It stays with this week as backup.
            </span>
          </div>
        )}
        {upload.isPending && <p role="status">Uploading and reading the scan…</p>}
        {fileError && <p role="alert">{fileError}</p>}
        {upload.isError && <ErrorState error={upload.error} />}
        {remove.isError && <ErrorState error={remove.error} />}
        {scans.length === 0 ? (
          <p className="muted">No scan attached.</p>
        ) : (
          <ul className="list" aria-label="Scans">
            {scans.map((scan) => (
              <li key={scan.documentId}>
                <div className="row row-between">
                  <div>
                    <strong>{scan.fileName}</strong>{' '}
                    <span className="muted">{formatSize(scan.sizeBytes)}</span>
                    {scan.extractionMessage && (
                      <div className="muted">{scan.extractionMessage}</div>
                    )}
                  </div>
                  <div className="row">
                    <Button
                      variant="quiet"
                      aria-pressed={viewing === scan.documentId}
                      onClick={() => onView(viewing === scan.documentId ? null : scan.documentId)}
                    >
                      {viewing === scan.documentId ? 'Hide scan' : 'View scan'}
                    </Button>
                    {editable && (
                      <Button
                        variant="quiet"
                        aria-label={`Remove ${scan.fileName}`}
                        busy={remove.isPending && remove.variables?.documentId === scan.documentId}
                        onClick={() => {
                          if (viewing === scan.documentId) onView(null)
                          remove.mutate({ id: sheetId, documentId: scan.documentId })
                        }}
                      >
                        Remove
                      </Button>
                    )}
                  </div>
                </div>
              </li>
            ))}
          </ul>
        )}
      </div>
    </Card>
  )
}

/** The scan beside the week grid. A photo or PDF is shown; a HEIC photo cannot be, so it is offered as a download. */
export function ScanViewer({
  sheetId,
  scan,
  onClose,
}: {
  sheetId: string
  scan: TimesheetDocument
  onClose: () => void
}) {
  const file = useTimesheetDocumentFile(sheetId, scan.documentId)
  const [url, setUrl] = useState<string | null>(null)

  useEffect(() => {
    if (!file.data) return
    const made = URL.createObjectURL(file.data)
    setUrl(made)
    return () => URL.revokeObjectURL(made)
  }, [file.data])

  return (
    <FormDialog title={scan.fileName} onClose={onClose}>
      <div className="scan-viewer">
        {file.isError && <ErrorState error={file.error} />}
        {file.isPending && <p role="status">Loading the scan…</p>}
        {file.data && canPreview(scan) && scan.contentType === 'application/pdf' && (
          <PdfPreview blob={file.data} title={`Scan: ${scan.fileName}`} />
        )}
        {url && canPreview(scan) && scan.contentType !== 'application/pdf' && (
          <img src={url} alt={`Scan of the facility timesheet: ${scan.fileName}`} />
        )}
        {url && !canPreview(scan) && (
          <p>
            This photo cannot be shown in the browser.{' '}
            <a href={url} download={scan.fileName}>
              Download {scan.fileName}
            </a>{' '}
            to read it, and type the hours in the grid.
          </p>
        )}
      </div>
      <div className="row row-end">
        <Button onClick={onClose}>Close scan</Button>
      </div>
    </FormDialog>
  )
}
