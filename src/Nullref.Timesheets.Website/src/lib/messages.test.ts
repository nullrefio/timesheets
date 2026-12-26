import { describe, expect, it } from 'vitest'
import type { Message } from './api'
import { deliverySummary, isUnread, kindLabel } from './messages'

const base: Message = {
  messageId: 'm1',
  kind: 'ApprovalRequested',
  channel: 'Email',
  recipientName: 'Dana Reyes',
  recipientAddress: 'dana@example.test',
  subject: 'Please approve',
  preview: 'Hours for the week of Oct 5.',
  createdUtc: '2026-10-05T08:00:00',
  readUtc: null,
  deliveryStatus: 'Sent',
  providerStatus: null,
  relatedEntityType: null,
  relatedEntityId: null,
  recipientUserId: null,
}

describe('messages', () => {
  it('words the kind from its name', () => {
    expect(kindLabel(base)).toBe('Approval requested')
  })

  it('summarises how a message travelled', () => {
    expect(deliverySummary(base)).toBe('Email to Dana Reyes: Sent')
    expect(
      deliverySummary({
        ...base,
        channel: 'Sms',
        deliveryStatus: 'Failed',
        providerStatus: 'undelivered',
      }),
    ).toBe('Text to Dana Reyes: Not delivered, undelivered')
    expect(deliverySummary({ ...base, deliveryStatus: 'Stored' })).toBe(
      'Email to Dana Reyes: In your inbox',
    )
  })

  it('is unread until a read time is set', () => {
    expect(isUnread(base)).toBe(true)
    expect(isUnread({ ...base, readUtc: '2026-10-05T09:00:00' })).toBe(false)
  })
})
