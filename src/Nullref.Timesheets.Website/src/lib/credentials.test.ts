import { describe, expect, it } from 'vitest'
import { expiryStanding, verificationText } from './credentials'

describe('expiryStanding', () => {
  it.each([
    [null, 'No expiry', 'neutral'],
    [-3, 'Expired 3 days ago', 'danger'],
    [-1, 'Expired 1 day ago', 'danger'],
    [0, 'Expires today', 'danger'],
    [1, 'Expires in 1 day', 'danger'],
    [7, 'Expires in 7 days', 'danger'],
    [8, 'Expires in 8 days', 'warning'],
    [30, 'Expires in 30 days', 'warning'],
    [31, 'Valid, 31 days left', 'success'],
  ])('%s days reads %s', (days, text, tone) => {
    expect(expiryStanding(days)).toEqual({ text, tone })
  })
})

describe('verificationText', () => {
  it('says who checked it, or what is missing', () => {
    expect(verificationText({ verifiedByName: 'Dana', hasDocument: true })).toBe('Checked by Dana')
    expect(verificationText({ verifiedByName: null, hasDocument: true })).toBe(
      'Waiting for the agency to check it',
    )
    expect(verificationText({ verifiedByName: null, hasDocument: false })).toBe('No document yet')
  })
})
