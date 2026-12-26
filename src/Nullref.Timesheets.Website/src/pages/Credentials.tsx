import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { Credential, CredentialType } from '../lib/api'
import { ApiError, fetchCredentialDocument } from '../lib/api'
import { expiryStanding, verificationText } from '../lib/credentials'
import { saveBlob } from '../lib/download'
import { sampleCredentialPdf, sampleFileName } from '../lib/samplePdf'
import { usePaging } from '../lib/paging'
import { formatDate } from '../lib/format'
import {
  useAddCredential,
  useClinicianCredentials,
  useClinicians,
  useCredentialTypes,
  useDeleteCredential,
  useExpiringCredentials,
  useUpdateCredential,
  useUploadCredentialDocument,
  useVerifyCredential,
} from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import { Pager } from '../components/Pager'
import {
  Button,
  Card,
  EmptyState,
  ErrorState,
  Field,
  InfoDialog,
  PageHeader,
} from '../components/ui'

/** A clinician keeps their own credentials here; agency staff watch what is expiring and keep any clinician's. */
export default function Credentials() {
  const { can } = useAuth()
  const staff = can('ClinicianView')
  return staff ? <StaffView /> : <MyCredentials />
}

function MyCredentials() {
  const clinicians = useClinicians()
  const own = clinicians.data?.[0]
  return (
    <div className="stack">
      <PageHeader
        title="My credentials"
        subtitle="Keep your licences and certificates current. Upload a renewal before the old one expires so your shifts are not held up."
      />
      {clinicians.isPending && <SkeletonRows rows={3} label="Loading your credentials..." />}
      {clinicians.isError && (
        <ErrorState error={clinicians.error} retry={() => void clinicians.refetch()} />
      )}
      {clinicians.data && !own && (
        <EmptyState>No clinician record is linked to your account.</EmptyState>
      )}
      {own && <ClinicianCredentials clinicianId={own.clinicianId} staff={false} />}
    </div>
  )
}

function StaffView() {
  const { can } = useAuth()
  const clinicians = useClinicians()
  // The chosen clinician's credentials open in a dialog over the page, not at the bottom of it.
  const [picked, setPicked] = useState<{ id: string; name: string } | null>(null)
  // While an add or edit form is showing, the dialog's own Close button is hidden: Cancel goes back to the list.
  const [formOpen, setFormOpen] = useState(false)
  const pick = (id: string, name?: string) => {
    const c = clinicians.data?.find((x) => x.clinicianId === id)
    setPicked({ id, name: name ?? (c ? `${c.firstName} ${c.lastName}` : 'Clinician') })
  }
  return (
    <div className="stack">
      <PageHeader
        title="Credentials"
        subtitle="Licences and certificates, what is about to expire, and the documents waiting to be checked."
      />
      <Expiring onPick={pick} />
      <Card title="A clinician's credentials">
        <Field label="Clinician">
          {(id) => (
            <select
              id={id}
              value=""
              onChange={(e) => {
                if (e.target.value) pick(e.target.value)
              }}
            >
              <option value="">Choose a clinician</option>
              {clinicians.data?.map((c) => (
                <option key={c.clinicianId} value={c.clinicianId}>
                  {c.lastName}, {c.firstName}
                </option>
              ))}
            </select>
          )}
        </Field>
      </Card>
      {picked && (
        <InfoDialog
          title={`Credentials: ${picked.name}`}
          onClose={() => setPicked(null)}
          hideClose={formOpen}
        >
          <ClinicianCredentials
            key={picked.id}
            clinicianId={picked.id}
            staff
            canManage={can('ClinicianManage')}
            onFormOpen={setFormOpen}
          />
        </InfoDialog>
      )}
    </div>
  )
}

function Expiring({ onPick }: { onPick: (clinicianId: string, name: string) => void }) {
  const [days, setDays] = useState(30)
  const paging = usePaging()
  const expiring = useExpiringCredentials({ Days: days, ...paging.query })
  return (
    <Card
      title="Credentials expiring"
      actions={
        <select
          aria-label="Window"
          value={days}
          onChange={(e) => {
            setDays(Number(e.target.value))
            paging.firstPage()
          }}
        >
          <option value={30}>Next 30 days</option>
          <option value={60}>Next 60 days</option>
          <option value={90}>Next 90 days</option>
        </select>
      }
    >
      {expiring.isPending && <SkeletonRows rows={3} label="Loading expiring credentials..." />}
      {expiring.isError && (
        <ErrorState error={expiring.error} retry={() => void expiring.refetch()} />
      )}
      {expiring.data &&
        (expiring.data.items.length === 0 ? (
          <EmptyState>Nothing expires in the next {days} days, and nothing has lapsed.</EmptyState>
        ) : (
          <>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Clinician</th>
                    <th>Credential</th>
                    <th>Expires</th>
                    <th>Standing</th>
                  </tr>
                </thead>
                <tbody>
                  {expiring.data.items.map((c) => {
                    const standing = expiryStanding(c.daysToExpiry)
                    return (
                      <tr key={c.credentialId}>
                        <td>
                          <Button
                            variant="quiet"
                            onClick={() => onPick(c.clinicianId, c.clinicianName)}
                          >
                            {c.clinicianName}
                          </Button>
                        </td>
                        <td>{c.typeName}</td>
                        <td>{formatDate(c.expiresDate)}</td>
                        <td>
                          <Standing days={c.daysToExpiry} text={standing.text} />
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pager page={expiring.data} onPage={paging.setPage} onSize={paging.setSize} />
          </>
        ))}
    </Card>
  )
}

function Standing({ days, text }: { days: number | null | undefined; text: string }) {
  const tone = expiryStanding(days).tone
  const symbol = { neutral: '○', info: '◔', success: '✓', warning: '!', danger: '✕' }[tone]
  return (
    <span className={`badge badge-${tone}`}>
      <span aria-hidden="true">{symbol}</span> {text}
    </span>
  )
}

function ClinicianCredentials({
  clinicianId,
  staff,
  canManage = true,
  onFormOpen,
}: {
  clinicianId: string
  staff: boolean
  canManage?: boolean
  /** Told whether the add or edit form is showing instead of the list. */
  onFormOpen?: (open: boolean) => void
}) {
  const credentials = useClinicianCredentials(clinicianId)
  const types = useCredentialTypes()
  const remove = useDeleteCredential()
  const verify = useVerifyCredential()
  const toast = useToast()
  // One thing at a time: the list, the form for a new credential, or the form for one being edited.
  const [view, setView] = useState<
    { kind: 'list' } | { kind: 'add' } | { kind: 'edit'; id: string }
  >({
    kind: 'list',
  })

  const typeFor = (id: string) => types.data?.find((t) => t.credentialTypeId === id)
  const toList = () => setView({ kind: 'list' })
  const formShowing = view.kind !== 'list'
  useEffect(() => {
    onFormOpen?.(formShowing)
    return () => onFormOpen?.(false)
  }, [formShowing, onFormOpen])

  if (view.kind === 'add') {
    return (
      <CredentialForm
        clinicianId={clinicianId}
        credential={null}
        types={types.data ?? []}
        typeFor={typeFor}
        onDone={toList}
      />
    )
  }
  const editTarget =
    view.kind === 'edit' ? credentials.data?.find((c) => c.credentialId === view.id) : undefined
  if (editTarget) {
    return (
      <CredentialForm
        clinicianId={clinicianId}
        credential={editTarget}
        types={types.data ?? []}
        typeFor={typeFor}
        onDone={toList}
      />
    )
  }

  return (
    <Card
      title={staff ? 'Credentials on file' : 'Your credentials'}
      actions={
        canManage || !staff ? (
          <Button variant="primary" onClick={() => setView({ kind: 'add' })}>
            Add credential
          </Button>
        ) : undefined
      }
    >
      {credentials.isPending && <SkeletonRows rows={3} label="Loading credentials..." />}
      {credentials.isError && (
        <ErrorState error={credentials.error} retry={() => void credentials.refetch()} />
      )}
      {credentials.data &&
        (credentials.data.length === 0 ? (
          <EmptyState>No credentials on file yet.</EmptyState>
        ) : (
          <ul className="stack list-plain">
            {credentials.data.map((c) => (
              <li key={c.credentialId} className="stack">
                <div className="row row-between">
                  <strong>
                    {c.typeName}
                    {c.state ? ` (${c.state})` : ''}
                    {c.number ? ` #${c.number}` : ''}
                  </strong>
                  <Standing days={c.daysToExpiry} text={expiryStanding(c.daysToExpiry).text} />
                </div>
                <div className="muted">
                  {c.expiresDate ? `Expires ${formatDate(c.expiresDate)}. ` : ''}
                  {verificationText(c)}
                </div>
                <div className="row">
                  {(canManage || !c.verifiedByName) && (
                    <Button onClick={() => setView({ kind: 'edit', id: c.credentialId })}>
                      {staff ? 'Edit' : 'Renew or edit'}
                    </Button>
                  )}
                  {c.hasDocument && (
                    <Button variant="quiet" onClick={() => void downloadDocument(c)}>
                      Download document
                    </Button>
                  )}
                  {staff && canManage && c.hasDocument && !c.verifiedByName && (
                    <Button
                      variant="primary"
                      busy={verify.isPending}
                      onClick={() =>
                        verify.mutate(c.credentialId, {
                          onSuccess: () => toast.show('The document is marked as checked.'),
                        })
                      }
                    >
                      Mark as checked
                    </Button>
                  )}
                  {(canManage || !c.verifiedByName) && (
                    <Button
                      variant="quiet"
                      aria-label={`Delete ${c.typeName}`}
                      onClick={() => remove.mutate(c.credentialId)}
                    >
                      Delete
                    </Button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        ))}
      {(remove.error ?? verify.error) != null && (
        <ErrorState error={(remove.error ?? verify.error)!} />
      )}
    </Card>
  )
}

/**
 * Downloads the credential's document. When the server has nothing to give (the demonstration data has no uploaded files), a clearly
 * labelled sample PDF carrying the credential's details is downloaded instead, so the button always does something.
 */
async function downloadDocument(c: Credential) {
  try {
    const file = await fetchCredentialDocument(c.credentialId)
    if (file.size > 0) {
      saveBlob(file, c.fileName ?? 'credential')
      return
    }
  } catch (error) {
    // Only "there is no file" earns the sample; a refusal or an outage is still an error.
    if (!(error instanceof ApiError && error.status === 404)) throw error
  }
  saveBlob(sampleCredentialPdf(c), sampleFileName(c))
}

function CredentialForm({
  clinicianId,
  credential,
  types,
  typeFor,
  onDone,
}: {
  clinicianId: string
  credential: Credential | null
  types: CredentialType[]
  typeFor: (id: string) => CredentialType | undefined
  onDone?: () => void
}) {
  const add = useAddCredential()
  const update = useUpdateCredential()
  const upload = useUploadCredentialDocument()
  const toast = useToast()
  const [typeId, setTypeId] = useState(credential?.credentialTypeId ?? '')
  const [state, setState] = useState(credential?.state ?? '')
  const [number, setNumber] = useState(credential?.number ?? '')
  const [issued, setIssued] = useState(credential?.issuedDate ?? '')
  const [expires, setExpires] = useState(credential?.expiresDate ?? '')
  const [file, setFile] = useState<File | null>(null)

  const type = typeFor(typeId)
  const busy = add.isPending || update.isPending || upload.isPending
  const error = add.error ?? update.error ?? upload.error

  const submit = (e: FormEvent) => {
    e.preventDefault()
    const body = {
      credentialTypeId: typeId,
      state: type?.requiresState ? state.trim().toUpperCase() : null,
      number: number.trim() || null,
      issuedDate: issued || null,
      expiresDate: expires || null,
    }
    const attach = (id: string) =>
      file ? upload.mutateAsync({ id, file }) : Promise.resolve(undefined)
    const saved = credential
      ? update.mutateAsync({ id: credential.credentialId, body })
      : add.mutateAsync({ clinicianId, body })
    void saved
      .then((c) => attach(c.credentialId))
      .then(() => {
        toast.show(credential ? 'The credential is updated.' : 'The credential is added.')
        if (!credential) {
          setTypeId('')
          setState('')
          setNumber('')
          setIssued('')
          setExpires('')
        }
        setFile(null)
        onDone?.()
      })
      .catch(() => undefined)
  }

  return (
    <form
      className="stack"
      onSubmit={submit}
      aria-label={credential ? `Edit ${credential.typeName}` : 'Add a credential'}
    >
      <h3>{credential ? `Edit ${credential.typeName}` : 'Add a credential'}</h3>
      <Field label="Type">
        {(id) => (
          <select id={id} required value={typeId} onChange={(e) => setTypeId(e.target.value)}>
            <option value="">Choose a type</option>
            {types
              .filter((t) => t.isActive || t.credentialTypeId === typeId)
              .map((t) => (
                <option key={t.credentialTypeId} value={t.credentialTypeId}>
                  {t.name}
                </option>
              ))}
          </select>
        )}
      </Field>
      {type?.requiresState && (
        <Field label="State" hint="The two-letter state that issued it.">
          {(id) => (
            <input
              id={id}
              required
              maxLength={2}
              value={state}
              onChange={(e) => setState(e.target.value)}
            />
          )}
        </Field>
      )}
      <Field label="Number">
        {(id) => <input id={id} value={number} onChange={(e) => setNumber(e.target.value)} />}
      </Field>
      <Field label="Issued">
        {(id) => (
          <input id={id} type="date" value={issued} onChange={(e) => setIssued(e.target.value)} />
        )}
      </Field>
      <Field label="Expires" hint="Leave blank if it does not expire.">
        {(id) => (
          <input id={id} type="date" value={expires} onChange={(e) => setExpires(e.target.value)} />
        )}
      </Field>
      <Field
        label="Document"
        hint="A PDF, JPEG or PNG up to 5 MB. A new document replaces the old one."
      >
        {(id) => (
          <input
            id={id}
            type="file"
            accept="application/pdf,image/jpeg,image/png"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
          />
        )}
      </Field>
      {error != null && <ErrorState error={error} />}
      <div className="row">
        <Button type="submit" variant="primary" busy={busy}>
          {credential ? 'Save' : 'Add credential'}
        </Button>
        {onDone && <Button onClick={onDone}>Cancel</Button>}
      </div>
    </form>
  )
}
