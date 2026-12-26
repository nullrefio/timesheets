import { describe, expect, it } from 'vitest'
import { MAX_SCAN_BYTES, canPreview, formatSize, scanProblem } from './scans'

describe('scanProblem', () => {
  it('accepts the four file types up to 10 MB', () => {
    for (const name of ['a.pdf', 'a.JPG', 'a.jpeg', 'a.png', 'IMG_1.HEIC'])
      expect(scanProblem({ name, size: 1000 })).toBeNull()
    expect(scanProblem({ name: 'a.pdf', size: MAX_SCAN_BYTES })).toBeNull()
  })

  it('refuses other types, empty files and files over 10 MB', () => {
    expect(scanProblem({ name: 'a.docx', size: 1000 })).toMatch(/PDF, JPG, PNG or HEIC/)
    expect(scanProblem({ name: 'a.pdf', size: MAX_SCAN_BYTES + 1 })).toMatch(/10 MB/)
    expect(scanProblem({ name: 'a.pdf', size: 0 })).toMatch(/empty/)
  })
})

describe('scan display', () => {
  it('formats sizes', () => {
    expect(formatSize(200)).toBe('1 KB')
    expect(formatSize(3 * 1024 * 1024)).toBe('3.0 MB')
  })

  it('previews everything but HEIC', () => {
    expect(canPreview({ contentType: 'image/png' })).toBe(true)
    expect(canPreview({ contentType: 'application/pdf' })).toBe(true)
    expect(canPreview({ contentType: 'image/heic' })).toBe(false)
  })
})
