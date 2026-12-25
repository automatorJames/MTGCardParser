import type { Beast, BeastView } from '../beasts/tools.ts'
import { hex, lit, mix, Pixels, type Fill, type RGB } from '../pixels.ts'
import { fbm, rng } from '../../world/rng.ts'

// What the painters of swag share: a few colors dithered into one another, tapering limbs, stamps of creatures drawn elsewhere, and small letters.

/** Where a piece is got. */
export type From = 'shop' | 'guardian' | 'draft' | 'set' | 'night' | 'bounty'
export interface Swag {
  key: string
  name: string
  /** In coins. */
  price: number
  from: From
  blurb: string
  paint(p: Pixels): void
}
/** How large each kind is painted. A sleeve is a card back with eight pixels more on every side. */
export const SIZES = { mats: [384, 216], backs: [126, 176], sleeves: [142, 192], boxes: [32, 32], dice: [24, 24] } as const satisfies Record<string, readonly [number, number]>
export type SwagKind = keyof typeof SIZES

export type Pt = [number, number]
export const TAU = Math.PI * 2
export const colors = (s: string): RGB[] => s.split(' ').map(c => hex('#' + c))
export const clamp = (t: number, lo = 0, hi = 1) => Math.min(hi, Math.max(lo, t))

const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]
/** A threshold between 0 and 1 in an even weave: what to compare with to mix two colors by whole pixels. */
export const weave = (x: number, y: number) => (BAYER[(Math.floor(y) & 3) * 4 + (Math.floor(x) & 3)] + 0.5) / 16
/** The color a part of the way along a row of them, dithered where two meet. The smaller soft is, the narrower the seam and the flatter the bands. */
export function ramp(cols: RGB[], t: number, x: number, y: number, soft = 0.5): RGB {
  const u = clamp(t) * (cols.length - 1), i = Math.min(cols.length - 2, Math.floor(u)), f = (u - i - 0.5) / soft + 0.5
  return cols[i + (f > weave(x, y) ? 1 : 0)]
}
export const all = (p: Pixels, f: Fill) => p.rect(0, 0, p.w, p.h, f)
export const cloudy = (x: number, y: number, size: number, seed: number, octaves = 3) => fbm(x / size, y / size, seed, octaves)

/** What lies at a pixel, for painting over it with a thought for what was there. */
export const under = (p: Pixels, x: number, y: number): RGB => { const k = (clamp(Math.floor(y), 0, p.h - 1) * p.w + clamp(Math.floor(x), 0, p.w - 1)) * 4; return [p.data[k], p.data[k + 1], p.data[k + 2]] }
/** A fill that tints what it covers. */
export const tint = (p: Pixels, c: RGB, t: number): Fill => (x, y) => mix(under(p, x, y), c, t)

/** Points along a smooth curve through the given ones. */
export function curve(pts: Pt[], step = 0.6): Pt[] {
  const out: Pt[] = []
  for (let i = 0; i + 1 < pts.length; i++) {
    const a = pts[Math.max(0, i - 1)], b = pts[i], c = pts[i + 1], d = pts[Math.min(pts.length - 1, i + 2)], n = Math.max(2, Math.ceil(Math.hypot(c[0] - b[0], c[1] - b[1]) / step))
    for (let k = 0; k < n; k++) {
      const t = k / n, f = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t)
      out.push([f(0), f(1)])
    }
  }
  out.push(pts[pts.length - 1])
  return out
}
/** Which way a curve goes at one of its points, as a unit. */
export const along = (c: Pt[], i: number): Pt => { const a = c[Math.max(0, i - 3)], b = c[Math.min(c.length - 1, i + 3)], n = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; return [(b[0] - a[0]) / n, (b[1] - a[1]) / n] }

/** A round, tapering limb along a curve, lit from above and the left, from the shades [ink, dark, mid, light]. */
export function limb(p: Pixels, c: Pt[], r0: number, r1: number, [ink, lo, mid, hi]: RGB[]) {
  const r = (i: number) => r0 + (r1 - r0) * (i / Math.max(1, c.length - 1)), n = c.length
  const run = (grow: number, dx: number, f: RGB, k = 1) => { for (let i = 0; i < n; i++) { const R = r(i) * k + grow; if (R > 0.4) p.ellipse(c[i][0] - dx * r(i), c[i][1] - dx * r(i), R, R, f) } }
  run(1, 0, ink); run(0, 0, lo); run(-0.2, 0.2, mid, 0.8); run(-0.3, 0.42, hi, 0.34)
}

/** One creature's picture, outlined, as the world draws it. */
export function creature(b: Beast, view: BeastView, step = 0): Pixels {
  const p = new Pixels(b.w, b.h)
  b.paint(p, view, step); p.outline(); b.spark?.(p, view, step)
  return p
}
export interface How { flip?: boolean; /** How many pixels one of its own takes; below 1 it shrinks. */ size?: number; /** Turned to stand on its head. */ over?: boolean; ink?(c: RGB, u: number, v: number): RGB | null }
/** Puts one picture into another, its upper left corner at x, y. */
export function stamp(p: Pixels, s: Pixels, x: number, y: number, how: How = {}) {
  const k = how.size ?? 1, w = Math.round(s.w * k), h = Math.round(s.h * k)
  for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
    const u0 = Math.floor((i + 0.5) / k), v0 = Math.floor((j + 0.5) / k), u = !!how.flip !== !!how.over ? s.w - 1 - u0 : u0, v = how.over ? s.h - 1 - v0 : v0
    if (!s.solid(u, v)) continue
    const c = under(s, u, v), f = how.ink ? how.ink(c, u, v) : c
    if (f) p.set(x + i, y + j, f)
  }
}
/** Paints apart, outlines, and puts the result down: so a small thing has its edge even over a busy ground. */
export function piece(p: Pixels, draw: (q: Pixels) => void, dark = 0.32) {
  const q = new Pixels(p.w, p.h)
  draw(q); q.outline(dark)
  for (let k = 0; k < q.data.length; k += 4) if (q.data[k + 3]) p.data.set(q.data.subarray(k, k + 4), k)
}
/** The upper half again below, turned right around: a card back that has no wrong way up. */
export function turned(p: Pixels) {
  const n = p.w * p.h
  for (let i = 0; i < n >> 1; i++) p.data.set(p.data.subarray(i * 4, i * 4 + 4), (n - 1 - i) * 4)
}
/** The left half again on the right. */
export function mirrored(p: Pixels) {
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w >> 1; x++) p.data.set(p.data.subarray((y * p.w + x) * 4, (y * p.w + x) * 4 + 4), (y * p.w + p.w - 1 - x) * 4)
}
/** Cuts the corners round. */
export function rounded(p: Pixels, r: number) {
  for (let y = 0; y < r; y++) for (let x = 0; x < r; x++) if (Math.hypot(r - x - 0.5, r - y - 0.5) > r) for (const [u, v] of [[x, y], [p.w - 1 - x, y], [x, p.h - 1 - y], [p.w - 1 - x, p.h - 1 - y]]) p.data.fill(0, (v * p.w + u) * 4, (v * p.w + u) * 4 + 4)
}
/** The outline of a box. */
export function frame(p: Pixels, x: number, y: number, w: number, h: number, f: Fill, wide = 1) {
  p.rect(x, y, w, wide, f); p.rect(x, y + h - wide, w, wide, f); p.rect(x, y + wide, wide, h - wide * 2, f); p.rect(x + w - wide, y + wide, wide, h - wide * 2, f)
}
/** A small star: a point, a plus, or one with long rays. */
export function star(p: Pixels, x: number, y: number, r: number, c: RGB, dim = lit(c, 0.6)) {
  for (let i = 1; i <= r; i++) for (const [u, v] of [[i, 0], [-i, 0], [0, i], [0, -i]]) p.set(x + u, y + v, i === r && r > 1 ? dim : c)
  p.set(x, y, c)
}
/** So many places at random, none nearer to another than gap, where ok allows it. */
export function strewn(seed: number, n: number, w: number, h: number, gap: number, ok: (x: number, y: number) => boolean = () => true): Pt[] {
  const r = rng(seed), out: Pt[] = []
  for (let i = 0; i < n * 40 && out.length < n; i++) { const x = Math.floor(r() * w), y = Math.floor(r() * h); if (ok(x, y) && out.every(o => Math.hypot(o[0] - x, o[1] - y) >= gap)) out.push([x, y]) }
  return out
}
/** A leaf from its stem at x, y out along an angle, with a rib. */
export function leaf(p: Pixels, x: number, y: number, a: number, long: number, wide: number, f: RGB, rib = lit(f, 0.72)) {
  const u = Math.cos(a), v = Math.sin(a), hi = lit(f, 1.2)
  for (let i = 0; i <= long; i += 0.5) { const t = i / long, w = Math.sin(Math.PI * Math.pow(t, 0.75)) * wide; for (let j = -w; j <= w; j += 0.5) p.set(x + u * i - v * j, y + v * i + u * j, j < 0 ? hi : f) }
  for (let i = 0; i < long * 0.85; i += 0.5) p.set(x + u * i, y + v * i, rib)
}

export const LETTERS: Record<string, string> = {
  A: '.#./#.#/###/#.#/#.#', B: '##./#.#/##./#.#/##.', C: '.##/#../#../#../.##', D: '##./#.#/#.#/#.#/##.', E: '###/#../##./#../###', F: '###/#../##./#../#..', G: '.##/#../#.#/#.#/.##', H: '#.#/#.#/###/#.#/#.#', I: '#/#/#/#/#', J: '..#/..#/..#/#.#/.#.',
  K: '#.#/#.#/##./#.#/#.#', L: '#../#../#../#../###', M: '#...#/##.##/#.#.#/#...#/#...#', N: '#..#/##.#/#.##/#..#/#..#', O: '.#./#.#/#.#/#.#/.#.', P: '##./#.#/##./#../#..', Q: '.##./#..#/#..#/#.##/.###', R: '##./#.#/##./#.#/#.#', S: '.##/#../.#./..#/##.', T: '###/.#./.#./.#./.#.',
  U: '#.#/#.#/#.#/#.#/###', V: '#.#/#.#/#.#/#.#/.#.', W: '#...#/#...#/#.#.#/##.##/#...#', X: '#.#/#.#/.#./#.#/#.#', Y: '#.#/#.#/.#./.#./.#.', Z: '###/..#/.#./#../###', 0: '###/#.#/#.#/#.#/###', 1: '.#/##/.#/.#/.#', 2: '##./..#/.#./#../###', 3: '##./..#/.#./..#/##.', 4: '#.#/#.#/###/..#/..#',
  5: '###/#../##./..#/##.', 6: '.##/#../###/#.#/###', 7: '###/..#/.#./.#./.#.', 8: '###/#.#/###/#.#/###', 9: '###/#.#/###/..#/##.', '.': '././././#', ',': './././#/#', '!': '#/#/#/./#', '?': '##./..#/.#./.../.#.', '-': '../../##/../..', ':': './#/./#/.', "'": '#/#/././.', '&': '.#../#.#./.#../#.#./.#.#', '(': '.#/#./#./#./.#', ')': '#./.#/.#/.#/#.', '/': '..#/..#/.#./#../#..', ' ': '../../../../..',
}
/** How wide a line of small letters comes out. */
export const wide = (s: string, k = 1) => [...s].reduce((n, c) => n + (LETTERS[c].indexOf('/') + 1) * k, -k)
/** Small capitals, five high, or any whole number of times that. */
export function text(p: Pixels, s: string, x: number, y: number, f: Fill, k = 1) {
  for (const c of s) { const rows = LETTERS[c].split('/'); rows.forEach((row, j) => [...row].forEach((b, i) => { if (b === '#') p.rect(x + i * k, y + j * k, k, k, f) })); x += (rows[0].length + 1) * k }
}
export const centered = (p: Pixels, s: string, cx: number, y: number, f: Fill, k = 1) => text(p, s, Math.round(cx - wide(s, k) / 2), y, f, k)
