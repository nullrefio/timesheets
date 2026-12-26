import type { AuditEntry } from '../lib/api'

/** An audit entry for tests; override whatever the test is about. */
export const entry = (id: string, over: Partial<AuditEntry> = {}): AuditEntry => ({
  entryId: id,
  occurredUtc: '2026-10-05T08:00:00',
  actorName: 'Ada Admin',
  actorRole: 'Admin',
  ipAddress: '203.0.113.7',
  source: 'Change',
  entityKind: 'RateCard',
  entityId: 'r1',
  action: 'Rate card changed',
  summary: 'Changed rate card "Standard".',
  changes: [{ field: 'Regular bill rate', before: '70.00', after: '72.50' }],
  ...over,
})
