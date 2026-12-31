import { mix, Pixels, type RGB } from '../pixels.ts'

// What people are painted with: colors in five tones, cloth, metal and hair to fill shapes with, and limbs.

export type Pt = readonly [x: number, y: number]
/** One color in five tones, from its deepest shadow to where the light falls on it. */
export type Ramp = readonly [deep: RGB, dark: RGB, mid: RGB, light: RGB, shine: RGB]

const NIGHT: RGB = [34, 18, 62], SUN: RGB = [255, 244, 214], DUSK: RGB = [168, 168, 220], GILT: RGB = [255, 233, 168], WHITE: RGB = [255, 253, 246], ROSE: RGB = [150, 52, 60]
const times = (c: RGB, f: number): RGB => [c[0] * f, c[1] * f, c[2] * f]
const kept = new Map<number, Ramp>()
const keep = (c: RGB, kind: number, make: () => Ramp): Ramp => {
  const key = ((Math.round(c[0]) << 16) | (Math.round(c[1]) << 8) | Math.round(c[2])) * 4 + kind
  let r = kept.get(key)
  if (!r) kept.set(key, (r = make()))
  return r
}
/** Cloth, leather and hair: shadows lean to violet and lights to the sun, but for what is nearly black, which shines a little blue. */
export const ramp = (c: RGB): Ramp => keep(c, 0, () => { const black = c[0] * 0.3 + c[1] * 0.59 + c[2] * 0.11 < 52, by = black ? DUSK : SUN, k = black ? 0.18 : 0.24; return [mix(times(c, 0.52), NIGHT, 0.24), mix(times(c, 0.8), NIGHT, 0.13), c, mix(c, by, k), mix(c, by, k * 2.1)] })
/** Metal: darker in the shade, and nearly white where it shines. */
export const metal = (c: RGB): Ramp => keep(c, 1, () => { const warm = c[0] > c[2] + 60, by = warm ? GILT : WHITE; return [mix(times(c, 0.34), NIGHT, 0.22), mix(times(c, 0.64), NIGHT, 0.12), c, mix(c, by, 0.42), mix(c, by, 0.86)] })
/** Skin, which is red in the shade. */
export const flesh = (c: RGB): Ramp => keep(c, 2, () => [mix(times(c, 0.58), ROSE, 0.24), mix(times(c, 0.82), ROSE, 0.14), c, mix(c, SUN, 0.3), mix(c, WHITE, 0.55)])
/** Metal polished till it shines, for limbs and small things. */
export const bright = (r: Ramp): Ramp => [r[0], r[1], r[3], r[4], r[4]]
/** The same, a tone darker, for whatever is on the far side. */
export const dim = (r: Ramp): Ramp => [times(r[0], 0.7), r[0], r[1], r[2], r[2]]

/** What a pixel belongs to, for tests that ask what covers what. */
export const PART = { rest: 0, face: 1, eye: 2, held: 4 } as const

/** Pixels that can be painted shifted, or turned about a line; and that remember, if asked, what was painted where. */
export class Pen extends Pixels {
  dx = 0
  dy = 0
  /** Turns whatever is painted about this line, from right to left. */
  axis: number | null = null
  part = 0
  /** For each pixel, the part it is of now; and in the four bits above, every part that was ever painted there. */
  seen: Uint8Array | null = null
  override set(x: number, y: number, c: RGB, alpha = 255) {
    x = Math.floor(x); y = Math.floor(y) + this.dy
    x = (this.axis === null ? x : this.axis * 2 - 1 - x) + this.dx
    if (x < 0 || y < 0 || x >= this.w || y >= this.h) return
    const at = y * this.w + x, k = at * 4, d = this.data
    d[k] = c[0]; d[k + 1] = c[1]; d[k + 2] = c[2]; d[k + 3] = alpha
    if (this.seen) this.seen[at] = (this.seen[at] & 0xf0) | (this.part << 4) | this.part
  }
  /** Whether something is painted there already, in the same shifted sums. */
  over(x: number, y: number): boolean {
    x = Math.floor(x); y = Math.floor(y) + this.dy
    return this.solid((this.axis === null ? x : this.axis * 2 - 1 - x) + this.dx, y)
  }
  /** The dark line about it all, as Pixels.outline draws it, but without a list; for there are many of these pictures. */
  override outline(dark = 0.32): this {
    const { w, h, data: d } = this, inked = new Uint8Array(w * h)
    for (let y = 0, at = 0; y < h; y++) for (let x = 0; x < w; x++, at++) {
      if (d[at * 4 + 3]) continue
      const n = y + 1 < h && d[(at + w) * 4 + 3] && !inked[at + w] ? at + w : y > 0 && d[(at - w) * 4 + 3] && !inked[at - w] ? at - w : x + 1 < w && d[at * 4 + 7] && !inked[at + 1] ? at + 1 : x > 0 && d[at * 4 - 1] && !inked[at - 1] ? at - 1 : -1
      if (n < 0) continue
      const k = at * 4, m = n * 4
      d[k] = 18 + (d[m] - 18) * dark; d[k + 1] = 12 + (d[m + 1] - 12) * dark; d[k + 2] = 28 + (d[m + 2] - 28) * dark; d[k + 3] = 255; inked[at] = 1
    }
    return this
  }
  /** Pixels by rows of letters, each with its color; a dot or a blank is left. */
  stamp(x: number, y: number, rows: readonly string[], inks: Record<string, RGB>, flip = false) {
    rows.forEach((row, j) => { for (let i = 0; i < row.length; i++) { const c = inks[row[flip ? row.length - 1 - i : i]]; if (c) this.set(x + i, y + j, c) } })
  }
}

type Shade = (x: number, y: number) => RGB
/** Something upright and round, lit from the left: from x, so wide. */
export const tube = (r: Ramp, x: number, w: number): Shade => u => { const t = (u + 0.5 - x) / w; return t < 0.2 ? r[3] : t < 0.7 ? r[2] : t < 0.92 ? r[1] : r[0] }
/** The same in metal: a streak of light, a dark band, and a little light coming back from the far edge. */
export const plate = (r: Ramp, x: number, w: number): Shade => u => { const t = (u + 0.5 - x) / w; return t < 0.1 ? r[2] : t < 0.26 ? r[4] : t < 0.42 ? r[3] : t < 0.66 ? r[2] : t < 0.88 ? r[1] : r[2] }
/** Something like a ball, lit from above and the left; gleam gives it a spot of light. */
export const globe = (r: Ramp, cx: number, cy: number, rx: number, ry: number, gleam = false): Shade => (x, y) => {
  const u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, t = -u * 0.55 - v * 0.75
  return gleam && Math.hypot(u + 0.36, v + 0.42) < 0.3 ? r[4] : t > 0.42 ? r[3] : t > -0.22 ? r[2] : t > -0.66 ? r[1] : r[0]
}

const FOLD = [3, 2, 2, 1, 2, 3, 2, 2, 2, 1, 2, 2, 1, 1, 2, 1, 0], FINE = [3, 2, 1, 3, 2, 2, 1, 2, 3, 2, 1, 2, 2, 1, 2, 1, 0]
/** Cloth hanging in folds between two edges that may lean and spread: left and right say where they are in a row, and the folds begin at from. */
export const drape = (r: Ramp, left: (y: number) => number, right: (y: number) => number, from: number, fine = false): Shade => (x, y) => {
  const l = left(y), t = Math.max(0, Math.min(0.999, (x + 0.5 - l) / Math.max(1, right(y) - l)))
  if (y < from) return t < 0.2 ? r[3] : t < 0.66 ? r[2] : r[1]
  return r[(fine ? FINE : FOLD)[Math.floor(t * 17)]]
}

/** A limb from one joint to the next, so wide at each end, round and lit from above and the left. What it lies over gets a dark edge along it. */
export function limb(p: Pen, a: Pt, b: Pt, w0: number, w1: number, r: Ramp, edge = true, fill = true) {
  const m = Math.max(w0, w1) / 2 + 1, ax = a[0], ay = a[1], dx = b[0] - ax, dy = b[1] - ay, long = dx * dx + dy * dy || 1
  const x0 = Math.floor(Math.min(ax, b[0]) - m), x1 = Math.max(ax, b[0]) + m, y1 = Math.max(ay, b[1]) + m
  for (let y = Math.floor(Math.min(ay, b[1]) - m); y <= y1; y++)
    for (let x = x0; x <= x1; x++) {
      const u = x + 0.5 - ax, v = y + 0.5 - ay, on = (u * dx + v * dy) / long, t = on < 0 ? 0 : on > 1 ? 1 : on, half = (w0 + (w1 - w0) * t) / 2
      const ox = (u - dx * t) / half, oy = (v - dy * t) / half, d = ox * ox + oy * oy
      if (d <= 1.0404) { if (!fill) continue; const s = -ox * 0.78 - oy * 0.55; p.set(x, y, s > 0.5 ? r[3] : s > -0.24 ? r[2] : s > -0.68 ? r[1] : r[0]) }
      else if (edge && (Math.sqrt(d) - 1) * half < 0.8 && p.over(x, y)) p.set(x, y, r[0])
    }
}
/** A limb with a joint in the middle. */
export function bent(p: Pen, a: Pt, b: Pt, c: Pt, w: readonly [number, number, number], r: Ramp) { limb(p, a, b, w[0], w[1], r, true, false); limb(p, b, c, w[1], w[2], r, true, false); limb(p, a, b, w[0], w[1], r, false); limb(p, b, c, w[1], w[2], r, false) }

/** Along a line through (x, y) that points along (ux, uy): a point so far on, and so far aside. */
export const along = (x: number, y: number, ux: number, uy: number) => (on: number, aside = 0): [number, number] => [x + ux * on - uy * aside, y + uy * on + ux * aside]
