import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { CredentialGate, CredentialRequirements, CredentialType } from '../lib/api'
import {
  useAssignmentRequirements,
  useAssignmentChoices,
  useCredentialTypes,
  useFacilities,
  useFacilityRequirements,
  useSaveAssignmentRequirements,
  useSaveCredentialType,
  useSaveFacilityRequirements,
} from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import {
  Button,
  Card,
  EmptyState,
  ErrorState,
  Field,
  FormDialog,
  PageHeader,
  Toggle,
} from '../components/ui'

/** The credential types, which ones each facility and assignment requires, and what a facility does about a gap. */
export default function CredentialSettings() {
  const { can } = useAuth()
  return (
    <div className="stack">
      <PageHeader
        title="Credential rules"
        subtitle="Which licences and certificates exist, and which ones a clinician must hold on the days they work."
      />
      <Types canManage={can('ClinicianManage')} />
      {can('FacilityView') && <FacilityRequirements canManage={can('FacilityManage')} />}
      {can('AssignmentView') && <AssignmentRequirements canManage={can('AssignmentManage')} />}
    </div>
  )
}

function Types({ canManage }: { canManage: boolean }) {
  const types = useCredentialTypes()
  const save = useSaveCredentialType()
  const toast = useToast()
  // The type being added (null id) or edited, shown in a dialog.
  const [editing, setEditing] = useState<CredentialType | 'new' | null>(null)
  const [name, setName] = useState('')
  const [requiresState, setRequiresState] = useState(false)

  const openForm = (type: CredentialType | 'new') => {
    setName(type === 'new' ? '' : type.name)
    setRequiresState(type === 'new' ? false : type.requiresState)
    setEditing(type)
  }
  const add = (e: FormEvent) => {
    e.preventDefault()
    const type = editing === 'new' ? null : editing
    save.mutate(
      {
        id: type?.credentialTypeId,
        body: { name, requiresState, isActive: type?.isActive ?? true },
      },
      {
        onSuccess: () => {
          toast.show(type ? 'The credential type is updated.' : 'The credential type is added.')
          setEditing(null)
        },
      },
    )
  }
  const toggle = (t: CredentialType) =>
    save.mutate({
      id: t.credentialTypeId,
      body: { name: t.name, requiresState: t.requiresState, isActive: !t.isActive },
    })

  return (
    <Card
      title="Credential types"
      actions={
        canManage ? (
          <Button variant="primary" onClick={() => openForm('new')}>
            Add type
          </Button>
        ) : undefined
      }
    >
      {types.isPending && <SkeletonRows rows={3} label="Loading credential types..." />}
      {types.isError && <ErrorState error={types.error} retry={() => void types.refetch()} />}
      {types.data &&
        (types.data.length === 0 ? (
          <EmptyState>No credential types yet.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table className="table-center">
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Issued by a state</th>
                  <th>In use</th>
                  <th className="num">
                    <span className="skip">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {types.data.map((t) => (
                  <tr key={t.credentialTypeId}>
                    <td>{t.name}</td>
                    <td>{t.requiresState ? 'Yes' : 'No'}</td>
                    <td>{t.isActive ? 'Yes' : 'No'}</td>
                    <td className="num">
                      {canManage && (
                        <div className="row row-end">
                          <Button
                            variant="quiet"
                            aria-label={`Edit ${t.name}`}
                            onClick={() => openForm(t)}
                          >
                            Edit
                          </Button>
                          <Button
                            variant="quiet"
                            aria-label={`${t.isActive ? 'Retire' : 'Restore'} ${t.name}`}
                            onClick={() => toggle(t)}
                          >
                            {t.isActive ? 'Retire' : 'Restore'}
                          </Button>
                        </div>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ))}
      {save.error != null && editing === null && <ErrorState error={save.error} />}
      {canManage && editing !== null && (
        <FormDialog
          title={editing === 'new' ? 'Add a credential type' : `Edit ${editing.name}`}
          onClose={() => setEditing(null)}
        >
          <form
            className="stack"
            onSubmit={add}
            aria-label={editing === 'new' ? 'Add a credential type' : 'Edit a credential type'}
          >
            <Field label="Name">
              {(id) => (
                <input id={id} required value={name} onChange={(e) => setName(e.target.value)} />
              )}
            </Field>
            <Toggle
              checked={requiresState}
              onChange={setRequiresState}
              label="Issued by a state (only the facility's state counts)"
            />
            {save.error != null && <ErrorState error={save.error} />}
            <div className="row row-end">
              <Button onClick={() => setEditing(null)}>Cancel</Button>
              <Button type="submit" variant="primary" busy={save.isPending}>
                {editing === 'new' ? 'Save type' : 'Save changes'}
              </Button>
            </div>
          </form>
        </FormDialog>
      )}
    </Card>
  )
}

function TypeChecks({
  types,
  chosen,
  onChange,
  disabled,
}: {
  types: CredentialType[]
  chosen: string[]
  onChange: (ids: string[]) => void
  disabled?: boolean
}) {
  return (
    <fieldset className="toggle-group" disabled={disabled}>
      <legend>Required credentials</legend>
      {types
        .filter((t) => t.isActive || chosen.includes(t.credentialTypeId))
        .map((t) => (
          <Toggle
            key={t.credentialTypeId}
            label={t.name}
            checked={chosen.includes(t.credentialTypeId)}
            onChange={(on) =>
              onChange(
                on
                  ? [...chosen, t.credentialTypeId]
                  : chosen.filter((x) => x !== t.credentialTypeId),
              )
            }
          />
        ))}
    </fieldset>
  )
}

function FacilityRequirements({ canManage }: { canManage: boolean }) {
  const facilities = useFacilities()
  const [facilityId, setFacilityId] = useState('')
  const requirements = useFacilityRequirements(facilityId)
  return (
    <Card title="Facility requirements">
      <Field label="Facility">
        {(id) => (
          <select id={id} value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
            <option value="">Choose a facility</option>
            {facilities.data?.map((f) => (
              <option key={f.facilityId} value={f.facilityId}>
                {f.name}
              </option>
            ))}
          </select>
        )}
      </Field>
      {requirements.isError && (
        <ErrorState error={requirements.error} retry={() => void requirements.refetch()} />
      )}
      {requirements.data && (
        <FacilityForm
          key={JSON.stringify(requirements.data)}
          facilityId={facilityId}
          requirements={requirements.data}
          canManage={canManage}
        />
      )}
    </Card>
  )
}

function FacilityForm({
  facilityId,
  requirements,
  canManage,
}: {
  facilityId: string
  requirements: CredentialRequirements
  canManage: boolean
}) {
  const types = useCredentialTypes()
  const save = useSaveFacilityRequirements()
  const toast = useToast()
  const [chosen, setChosen] = useState(requirements.required.map((t) => t.credentialTypeId))
  const [gate, setGate] = useState<CredentialGate>(requirements.credentialGate ?? 'Block')

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      { facilityId, body: { credentialTypeIds: chosen, credentialGate: gate } },
      { onSuccess: () => toast.show('The facility requirements are saved.') },
    )
  }

  return (
    <form className="stack" onSubmit={submit} aria-label="Facility credential requirements">
      <TypeChecks
        types={types.data ?? []}
        chosen={chosen}
        onChange={setChosen}
        disabled={!canManage}
      />
      <Field
        label="When a credential is missing or expired"
        hint="Block stops the clinician from submitting that week. Warn lets it through and shows the approver."
      >
        {(id) => (
          <select
            id={id}
            value={gate}
            disabled={!canManage}
            onChange={(e) => setGate(e.target.value as CredentialGate)}
          >
            <option value="Block">Block the submit</option>
            <option value="Warn">Warn only</option>
          </select>
        )}
      </Field>
      {save.error != null && <ErrorState error={save.error} />}
      {canManage && (
        <div className="row">
          <Button type="submit" variant="primary" busy={save.isPending}>
            Save requirements
          </Button>
        </div>
      )}
    </form>
  )
}

function AssignmentRequirements({ canManage }: { canManage: boolean }) {
  const assignments = useAssignmentChoices()
  const [assignmentId, setAssignmentId] = useState('')
  const requirements = useAssignmentRequirements(assignmentId)
  return (
    <Card title="Assignment requirements">
      <p className="muted">
        An assignment can require more than its facility does. The facility's requirements always
        apply too.
      </p>
      <Field label="Assignment">
        {(id) => (
          <select id={id} value={assignmentId} onChange={(e) => setAssignmentId(e.target.value)}>
            <option value="">Choose an assignment</option>
            {assignments.data?.map((a) => (
              <option key={a.assignmentId} value={a.assignmentId}>
                {a.clinicianName} at {a.facilityName}
              </option>
            ))}
          </select>
        )}
      </Field>
      {requirements.isError && (
        <ErrorState error={requirements.error} retry={() => void requirements.refetch()} />
      )}
      {requirements.data && (
        <AssignmentForm
          key={JSON.stringify(requirements.data)}
          assignmentId={assignmentId}
          requirements={requirements.data}
          canManage={canManage}
        />
      )}
    </Card>
  )
}

function AssignmentForm({
  assignmentId,
  requirements,
  canManage,
}: {
  assignmentId: string
  requirements: CredentialRequirements
  canManage: boolean
}) {
  const types = useCredentialTypes()
  const save = useSaveAssignmentRequirements()
  const toast = useToast()
  const [chosen, setChosen] = useState(requirements.required.map((t) => t.credentialTypeId))

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      { assignmentId, body: { credentialTypeIds: chosen } },
      { onSuccess: () => toast.show('The assignment requirements are saved.') },
    )
  }

  return (
    <form className="stack" onSubmit={submit} aria-label="Assignment credential requirements">
      {requirements.inherited.length > 0 && (
        <p>
          Also required by the facility: {requirements.inherited.map((t) => t.name).join(', ')}.
        </p>
      )}
      <TypeChecks
        types={types.data ?? []}
        chosen={chosen}
        onChange={setChosen}
        disabled={!canManage}
      />
      {save.error != null && <ErrorState error={save.error} />}
      {canManage && (
        <div className="row">
          <Button type="submit" variant="primary" busy={save.isPending}>
            Save requirements
          </Button>
        </div>
      )}
    </form>
  )
}
