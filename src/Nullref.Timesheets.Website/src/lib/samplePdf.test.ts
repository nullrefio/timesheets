import { describe, expect, it } from 'vitest'
import type { Credential } from './api'
import { buildPdf, sampleCredentialLines, sampleFileName } from './samplePdf'

const CREDENTIAL = {
  credentialId: 'k1',
  clinicianId: 'c1',
  clinicianName: 'Casey (Nurse)',
  credentialTypeId: 't1',
  typeName: 'RN licence',
  requiresState: true,
  state: 'TX',
  number: 'A-123',
  expiresDate: '2026-11-03',
  hasDocument: true,
  fileName: 'rn.pdf',
  verifiedByName: null,
} as Credential

async function text(blob: Blob) {
  return new TextDecoder().decode(await blob.arrayBuffer())
}

describe('sample credential document', () => {
  it('is a PDF that says it is a sample', async () => {
    const pdf = await text(buildPdf('SAMPLE DOCUMENT', sampleCredentialLines(CREDENTIAL)))
    expect(pdf.startsWith('%PDF-1.4')).toBe(true)
    expect(pdf.trimEnd().endsWith('%%EOF')).toBe(true)
    expect(pdf).toContain('(SAMPLE DOCUMENT) Tj')
    expect(pdf).toContain('Credential: RN licence')
    expect(pdf).toContain('State: TX')
    // Parentheses in a name are escaped so they cannot end the string early.
    expect(pdf).toContain('Casey \\(Nurse\\)')
  })

  it('writes cross-reference offsets that point at each object', async () => {
    const pdf = await text(buildPdf('SAMPLE DOCUMENT', ['one', 'two']))
    const start = Number(/startxref\n(\d+)/.exec(pdf)?.[1])
    expect(pdf.slice(start, start + 4)).toBe('xref')
    const entries = [...pdf.slice(start).matchAll(/^(\d{10}) 00000 n $/gm)].map((m) => Number(m[1]))
    expect(entries).toHaveLength(6)
    entries.forEach((offset, i) => expect(pdf.slice(offset, offset + 7)).toBe(`${i + 1} 0 obj`))
  })

  it('names the file after the credential', () => {
    expect(sampleFileName({ typeName: 'RN licence' })).toBe('sample-rn-licence.pdf')
  })
})
