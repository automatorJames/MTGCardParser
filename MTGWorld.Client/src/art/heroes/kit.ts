import { hex } from '../pixels.ts'
import type { Build } from '../people/build.ts'
import type { Kit } from '../people/parts.ts'
import { bright, globe, limb, type Pt, type Ramp, ramp } from '../people/pen.ts'
import type { Leg } from '../people/stance.ts'

// What the heroes' own files share.

/** One of a color's two callings. */
export interface Calling {
  name: string
  /** Who that is, in a line, for the menu. */
  line: string
  man: Build
  woman: Build
}

export const INK = hex('#1d1426')

/** Does something at each shoulder that is to be seen, the far one first: where it is, which way is outward (0 from the side), and whether it is the near one. */
export function shoulders(k: Kit, f: (x: number, y: number, out: -1 | 0 | 1, near: boolean) => void) {
  const { s } = k
  for (const a of s.arms) if (!s.side || a.near) f(Math.round(a.shoulder[0]), Math.round(a.shoulder[1]), s.side ? 0 : a.o < 0 ? -1 : 1, a.near)
}
/** A plate over each shoulder, so wide and high, with a rim of another metal. */
export function pauldrons(k: Kit, r: Ramp, rim: Ramp, rx = 4.6, ry = 4) {
  shoulders(k, (x, y, out) => {
    const cx = x + out * 1.4, cy = y - 0.5
    k.p.ellipse(cx, cy, rx + 0.9, ry + 0.9, (_, v) => (v > cy + 1 ? null : r[0]))
    k.p.ellipse(cx, cy, rx, ry, (u, v) => (v > cy + ry * 0.45 ? rim[u < cx ? 3 : 1] : globe(r, cx, cy, rx, ry, true)(u, v)))
    k.p.rect(cx - rx + 1, cy + ry * 0.45 + 1, rx * 2 - 2, 1, r[0])
  })
}
/** A metal knee. */
export const kneecap = (k: Kit, l: Leg, r: Ramp, size = 2.3) => { if (l.toe !== 'hidden' && !k.s.back) k.p.ellipse(l.knee[0] + (k.s.side ? 1 : 0), l.knee[1], size, size, globe(bright(r), l.knee[0], l.knee[1], size, size)) }
/** A cut stone in its setting. */
export function gem(k: Kit, x: number, y: number, c: string, w = 2, h = 2) { const r = ramp(hex(c)); k.p.rect(x, y, w, h, r[2]); k.p.set(x, y, r[4]); k.p.set(x + w - 1, y + h - 1, r[1]) }
/** Something tapering to a point: a spike, a horn, a thorn. Points after the first two bend it. */
export function spike(k: Kit, pts: readonly Pt[], wide: number, r: Ramp) { const n = pts.length - 1; for (let i = 0; i < n; i++) limb(k.p, pts[i], pts[i + 1], wide * (1 - i / n) + 0.6 * (i / n), wide * (1 - (i + 1) / n) + 0.6 * ((i + 1) / n), r, false) }
