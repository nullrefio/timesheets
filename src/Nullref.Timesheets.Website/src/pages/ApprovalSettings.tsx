import { useState } from 'react'
import type { Facility, SaveFacility } from '../lib/api'
import {
  useFacilities,
  useFacilityApprovers,
  useSaveFacility,
  useSetApproverRank,
} from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import { Card, EmptyState, ErrorState, Field, PageHeader, Toggle } from '../components/ui'

/** The facility form values, unchanged, so a change to one setting does not touch the others. */
const toSave = (f: Facility): SaveFacility => ({
  name: f.name,
  timeZoneId: f.timeZoneId,
  weekStartDay: f.weekStartDay,
  addressLine1: f.addressLine1,
  city: f.city,
  state: f.state,
  postalCode: f.postalCode,
  latitude: f.latitude,
  longitude: f.longitude,
  geofenceMeters: f.geofenceMeters,
  billingContactName: f.billingContactName,
  billingContactEmail: f.billingContactEmail,
  paymentTermsDays: f.paymentTermsDays,
  defaultBreakMinutes: f.defaultBreakMinutes,
  approverAttestation: f.approverAttestation,
  externalSource: f.externalSource,
  externalReference: f.externalReference,
  isActive: f.isActive,
})

/** Who approves at each facility (primary or backup), and whether an approver may approve by replying YES to the text. */
export default function ApprovalSettings() {
  const facilities = useFacilities()
  const [facilityId, setFacilityId] = useState('')
  const facility = facilities.data?.find((f) => f.facilityId === facilityId)
  return (
    <div className="stack">
      <PageHeader
        title="Approval settings"
        subtitle="Backups are asked after a timesheet has waited four days. Account managers are alerted after six."
      />
      <Card>
        {facilities.isPending && <SkeletonRows label="Loading facilities..." />}
        {facilities.isError && (
          <ErrorState error={facilities.error} retry={() => void facilities.refetch()} />
        )}
        {facilities.data && (
          <div className="stack">
            <Field label="Facility">
              {(id) => (
                <select id={id} value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
                  <option value="">Choose a facility</option>
                  {facilities.data.map((f) => (
                    <option key={f.facilityId} value={f.facilityId}>
                      {f.name}
                    </option>
                  ))}
                </select>
              )}
            </Field>
            {facility && <FacilityApproval facility={facility} />}
          </div>
        )}
      </Card>
    </div>
  )
}

function FacilityApproval({ facility }: { facility: Facility }) {
  const toast = useToast()
  const approvers = useFacilityApprovers(facility.facilityId)
  const rank = useSetApproverRank()
  const save = useSaveFacility()
  return (
    <div className="stack">
      <Toggle
        checked={facility.smsReplyApproval}
        disabled={save.isPending}
        onChange={(on) =>
          save.mutate(
            {
              facilityId: facility.facilityId,
              body: { ...toSave(facility), smsReplyApproval: on },
            },
            { onSuccess: () => toast.show('Saved.') },
          )
        }
        label="Approvers may approve by replying YES to the text message"
      />
      <p>
        A YES approves only when exactly one timesheet is waiting on that approver, and never where
        approvers are asked to sign with their name.
      </p>
      {approvers.isPending && <SkeletonRows label="Loading approvers..." />}
      {approvers.isError && (
        <ErrorState error={approvers.error} retry={() => void approvers.refetch()} />
      )}
      {approvers.data &&
        (approvers.data.filter((a) => a.isActive).length === 0 ? (
          <EmptyState>No approvers are linked to this facility.</EmptyState>
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Approver</th>
                  <th>Email</th>
                  <th>Backup</th>
                </tr>
              </thead>
              <tbody>
                {approvers.data
                  .filter((a) => a.isActive)
                  .map((a) => (
                    <tr key={a.appUserId}>
                      <td>{a.displayName}</td>
                      <td>{a.email}</td>
                      <td>
                        <Toggle
                          ariaLabel={`${a.displayName} is a backup`}
                          checked={a.isBackup}
                          disabled={rank.isPending}
                          onChange={(on) =>
                            rank.mutate({
                              facilityId: facility.facilityId,
                              userId: a.appUserId,
                              isBackup: on,
                            })
                          }
                        />
                      </td>
                    </tr>
                  ))}
              </tbody>
            </table>
          </div>
        ))}
    </div>
  )
}
