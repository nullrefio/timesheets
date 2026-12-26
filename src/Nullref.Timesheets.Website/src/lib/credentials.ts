import type { Credential } from './api'
import type { Tone } from '../components/StatusBadge'

/** How a credential's expiry reads: the words and the tone (colour is never the only signal). */
export function expiryStanding(days: number | null | undefined): { text: string; tone: Tone } {
  if (days == null) return { text: 'No expiry', tone: 'neutral' }
  if (days < 0)
    return { text: `Expired ${-days} ${-days === 1 ? 'day' : 'days'} ago`, tone: 'danger' }
  if (days === 0) return { text: 'Expires today', tone: 'danger' }
  if (days <= 7)
    return { text: `Expires in ${days} ${days === 1 ? 'day' : 'days'}`, tone: 'danger' }
  if (days <= 30) return { text: `Expires in ${days} days`, tone: 'warning' }
  return { text: `Valid, ${days} days left`, tone: 'success' }
}

/** The words for a credential's verification: who checked it, or that it is waiting. */
export function verificationText(c: Pick<Credential, 'verifiedByName' | 'hasDocument'>): string {
  if (c.verifiedByName) return `Checked by ${c.verifiedByName}`
  return c.hasDocument ? 'Waiting for the agency to check it' : 'No document yet'
}
