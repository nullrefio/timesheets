import type { Assignment, SaveAssignment } from './api'

/**
 * The body that saves an assignment exactly as it is, with some fields changed. The update replaces the whole assignment, so every caller
 * starts from this to avoid dropping a field it was not editing (the account manager, say).
 */
export function assignmentBody(
  a: Assignment,
  changes: Partial<SaveAssignment> = {},
): SaveAssignment {
  return {
    clinicianId: a.clinicianId,
    facilityId: a.facilityId,
    startDate: a.startDate,
    endDate: a.endDate,
    overtimeRule: a.overtimeRule,
    periodAnchorDate: a.periodAnchorDate ?? null,
    status: a.status,
    title: a.title,
    externalSource: a.externalSource,
    externalReference: a.externalReference,
    notes: a.notes,
    accountManagerUserId: a.accountManagerUserId ?? null,
    ...changes,
  }
}
