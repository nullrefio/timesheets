import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'

const css = readFileSync(new URL('./index.css', import.meta.url), 'utf8')

/** Reads the colour tokens out of index.css, so the contrast of every pairing is checked in both themes. */
function block(selector: string): Record<string, string> {
  const start = css.indexOf(`${selector} {`)
  if (start < 0) throw new Error(`no ${selector} block`)
  const body = css.slice(start, css.indexOf('\n}', start))
  const out: Record<string, string> = {}
  for (const m of body.matchAll(/--([a-z0-9-]+):\s*(#[0-9a-fA-F]{6}|var\(--[a-z0-9-]+\))\s*;/g))
    out[m[1]] = m[2]
  return out
}

/** A token that points at another (`var(--color-primary)`) is read as the colour it points at. */
function resolve(tokens: Record<string, string>): Record<string, string> {
  const pick = (value: string): string => {
    const ref = /^var\(--([a-z0-9-]+)\)$/.exec(value)
    return ref ? pick(tokens[ref[1]]) : value
  }
  return Object.fromEntries(Object.entries(tokens).map(([k, v]) => [k, pick(v)]))
}

const lightRaw = block(':root')
const light = resolve(lightRaw)
const dark = resolve({ ...lightRaw, ...block(":root[data-theme='dark']") })
const themes = { light, dark } as const

function channel(v: number): number {
  const s = v / 255
  return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4
}
function luminance(hex: string): number {
  const n = parseInt(hex.slice(1), 16)
  return (
    0.2126 * channel((n >> 16) & 255) + 0.7152 * channel((n >> 8) & 255) + 0.0722 * channel(n & 255)
  )
}
export function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x)
  return (hi + 0.05) / (lo + 0.05)
}

describe('contrast helper', () => {
  it('matches the WCAG reference values', () => {
    expect(contrast('#000000', '#ffffff')).toBeCloseTo(21, 0)
    expect(contrast('#777777', '#ffffff')).toBeCloseTo(4.48, 1)
  })
})

type Pair = [fg: string, bg: string, min: number, why: string]

const TEXT = 4.5
const GRAPHIC = 3 // WCAG 1.4.11: marks you need to read the chart

const PAIRS: Pair[] = [
  ['color-text', 'color-bg', TEXT, 'body text'],
  ['color-text', 'color-surface', TEXT, 'text on cards'],
  ['color-text', 'color-surface-2', TEXT, 'text on columns and wells'],
  ['color-text-muted', 'color-bg', TEXT, 'muted text'],
  ['color-text-muted', 'color-surface', TEXT, 'muted text on cards'],
  ['color-text-muted', 'color-surface-2', TEXT, 'muted text on columns'],
  ['color-primary', 'color-surface', TEXT, 'links'],
  ['color-primary-text', 'color-primary', TEXT, 'primary buttons and the active segment'],
  ['color-neutral-text', 'color-neutral-bg', TEXT, 'neutral badge and tags'],
  ['color-info-text', 'color-info-bg', TEXT, 'info badge'],
  ['color-success-text', 'color-success-bg', TEXT, 'success badge'],
  ['color-warning-text', 'color-warning-bg', TEXT, 'warning badge'],
  ['color-danger-text', 'color-danger-bg', TEXT, 'danger badge and late tag'],
  ['color-sidebar-text', 'color-sidebar-bg', TEXT, 'sidebar links'],
  ['color-sidebar-muted', 'color-sidebar-bg', TEXT, 'sidebar group labels'],
  ['color-sidebar-active-text', 'color-sidebar-active', TEXT, 'active sidebar link'],
  ['color-focus', 'color-surface', GRAPHIC, 'focus ring'],
  ['color-border', 'color-surface', 1.2, 'card edge (decorative; content is not carried by it)'],
  ...['draft', 'submitted', 'rejected', 'approved', 'invoiced'].map((s): Pair => [
    `color-status-${s}`,
    'color-surface',
    GRAPHIC,
    `${s} column edge and pipeline segment`,
  ]),
  ...['regular', 'ot', 'dt', 'call', 'billed', 'paid'].map((s): Pair => [
    `color-chart-${s}`,
    'color-surface',
    GRAPHIC,
    `${s} chart series`,
  ]),
]

/** `color-mix(in srgb, fg 16%, bg)`, as the status badges tint their background. */
function mix(fg: string, bg: string, pct: number): string {
  const a = parseInt(fg.slice(1), 16)
  const b = parseInt(bg.slice(1), 16)
  const part = (shift: number) =>
    Math.round((((a >> shift) & 255) * pct + ((b >> shift) & 255) * (100 - pct)) / 100)
  return `#${[16, 8, 0].map((sh) => part(sh).toString(16).padStart(2, '0')).join('')}`
}

describe.each(Object.entries(themes))('%s theme status badges', (_name, tokens) => {
  it.each(['draft', 'submitted', 'rejected', 'approved', 'invoiced'])(
    'text on the %s badge tint is readable',
    (status) => {
      const tint = mix(tokens[`color-status-${status}`], tokens['color-surface'], 16)
      expect(contrast(tokens['color-text'], tint)).toBeGreaterThanOrEqual(TEXT)
    },
  )
})

describe.each(Object.entries(themes))('%s theme contrast', (_name, tokens) => {
  it.each(PAIRS)('%s on %s is at least %d (%s)', (fg, bg, min) => {
    expect(tokens[fg], `${fg} is defined`).toBeDefined()
    expect(tokens[bg], `${bg} is defined`).toBeDefined()
    expect(contrast(tokens[fg], tokens[bg])).toBeGreaterThanOrEqual(min)
  })
})
