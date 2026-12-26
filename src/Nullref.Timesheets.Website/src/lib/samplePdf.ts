import type { Credential } from './api'
import { formatDate, formatUtc } from './format'
import { verificationText } from './credentials'

/** PDF text is Latin-1 in a literal string: keep printable ASCII, escape the three characters that matter, and turn the rest into `?`. */
function pdfText(text: string): string {
  let out = ''
  for (const ch of text) {
    const code = ch.codePointAt(0) ?? 63
    if (ch === '\\' || ch === '(' || ch === ')') out += `\\${ch}`
    else out += code >= 32 && code < 127 ? ch : '?'
  }
  return out
}

/**
 * A one-page PDF with a bold title and plain lines, written by hand so no library is needed. Offsets in the cross-reference table are
 * counted from the finished text (all ASCII, so a character is a byte).
 */
export function buildPdf(title: string, lines: readonly string[]): Blob {
  const content = [
    '0.8 0.1 0.1 RG 3 w 40 40 532 712 re S',
    'BT /F2 30 Tf 0.8 0.1 0.1 rg 72 690 Td',
    `(${pdfText(title)}) Tj ET`,
    'BT /F1 12 Tf 0 g 72 640 Td 20 TL',
    ...lines.map((line) => `(${pdfText(line)}) Tj T*`),
    'ET',
  ].join('\n')

  const objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 5 0 R /F2 6 0 R >> >> /Contents 4 0 R >>',
    `<< /Length ${content.length} >>\nstream\n${content}\nendstream`,
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>',
  ]

  let body = '%PDF-1.4\n'
  const offsets: number[] = []
  objects.forEach((object, i) => {
    offsets.push(body.length)
    body += `${i + 1} 0 obj\n${object}\nendobj\n`
  })
  const xref = body.length
  const pad = (n: number) => String(n).padStart(10, '0')
  body += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`
  for (const offset of offsets) body += `${pad(offset)} 00000 n \n`
  body += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`
  return new Blob([body], { type: 'application/pdf' })
}

/** The words on a credential's sample document: clearly not a real document, then what the system holds about the credential. */
export function sampleCredentialLines(c: Credential): string[] {
  return [
    'This is a SAMPLE DOCUMENT made by the demonstration.',
    'No real file was uploaded for this credential.',
    '',
    `Clinician: ${c.clinicianName}`,
    `Credential: ${c.typeName}`,
    ...(c.state ? [`State: ${c.state}`] : []),
    `Number: ${c.number ?? 'not recorded'}`,
    `Issued: ${c.issuedDate ? formatDate(c.issuedDate) : 'not recorded'}`,
    `Expires: ${c.expiresDate ? formatDate(c.expiresDate) : 'does not expire'}`,
    `Status: ${verificationText(c)}`,
    ...(c.verifiedUtc ? [`Checked on: ${formatUtc(c.verifiedUtc)}`] : []),
    `Document name on file: ${c.fileName ?? 'none'}`,
  ]
}

export function sampleCredentialPdf(c: Credential): Blob {
  return buildPdf('SAMPLE DOCUMENT', sampleCredentialLines(c))
}

export function sampleFileName(c: Pick<Credential, 'typeName'>): string {
  return `sample-${c.typeName
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '')}.pdf`
}
