import type { DeliveryStatus, Message, NotificationChannel } from './api'
import { humanize } from './format'

/** What the person reads for each delivery state. The words come from here only. */
export const DELIVERY_LABEL: Record<DeliveryStatus, string> = {
  Unknown: 'Unknown',
  Pending: 'Sending',
  Sent: 'Sent',
  Stored: 'In your inbox',
  Failed: 'Not delivered',
}

export const CHANNEL_LABEL: Record<NotificationChannel, string> = {
  Unknown: 'Unknown',
  Email: 'Email',
  Sms: 'Text',
}

/** `Approval requested` from the kind name the API sends. */
export const kindLabel = (message: Pick<Message, 'kind'>): string => humanize(message.kind)

/** The line under a timesheet's history for one message: where it went and what became of it. */
export function deliverySummary(message: Message): string {
  const channel = CHANNEL_LABEL[message.channel]
  const status = DELIVERY_LABEL[message.deliveryStatus]
  const provider = message.providerStatus ? `, ${message.providerStatus}` : ''
  return `${channel} to ${message.recipientName}: ${status}${provider}`
}

export const isUnread = (message: Pick<Message, 'readUtc'>): boolean => !message.readUtc
