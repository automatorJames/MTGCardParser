import type { Beast, BeastView } from '../beasts/tools.ts'
import { legs, orb, sink } from '../beasts/tools.ts'
import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import type { LookArt } from './index.ts'

// Cats: a coat and a pose, cat/<coat>/<pose>. One of their pixels is as large as one of a person's.

interface Coat { fur: RGB; stripe?: RGB; bib?: RGB; patch?: [RGB, RGB]; eye: RGB }
const PINK = hex('#e89aa0'), DARK = hex('#20182a')
const COATS: Record<string, Coat> = {
  orange: { fur: hex('#e0893a'), stripe: hex('#b55f22'), bib: hex('#f6e3c4'), eye: hex('#6fae4a') },
  black: { fur: hex('#3b3546'), eye: hex('#ffd84a') },
  gray: { fur: hex('#8f94a3'), stripe: hex('#646a7c'), eye: hex('#8ecb5a') },
  calico: { fur: hex('#f4ece0'), patch: [hex('#d9843a'), hex('#453a45')], eye: hex('#6fae4a') },
  tuxedo: { fur: hex('#3a3644'), bib: hex('#f7f3ea'), eye: hex('#9fdc6a') },
  cream: { fur: hex('#ecd9b4'), stripe: hex('#8a6748'), eye: hex('#58a8e0') },
  brown: { fur: hex('#8a6242'), stripe: hex('#5b3d28'), bib: hex('#d9bf98'), eye: hex('#e0b83a') },
  white: { fur: hex('#f7f4ee'), eye: hex('#58a8e0') },
}

function head(p: Pixels, c: Coat, x: number, y: number, view: BeastView, shut: boolean) {
  const { fur } = c, side = view === 'side'
  // Ears first, so that the head is before them.
  for (const s of side ? [-1, 2] : [-3, 3]) { p.poly([[x + s - 1.8, y - 1], [x + s + (side ? -0.4 : Math.sign(s) * 0.8), y - 6], [x + s + 1.8, y - 1]], fur); if (view !== 'back') p.set(x + s, y - 3, PINK) }
  orb(p, x, y, 4.6, 3.6, fur)
  if (c.patch && view !== 'back') { p.rect(x - 4, y - 3, 3, 4, c.patch[0]); p.rect(x + 2, y - 3, 2, 2, c.patch[1]) }
  if (c.stripe) for (const u of [-1, 1]) p.rect(x + u, y - 4, 1, 2, c.stripe)
  if (view === 'back') { if (c.patch) p.rect(x - 1, y - 3, 4, 3, c.patch[1]); return }
  if (c.bib) p.rect(side ? x + 2 : x - 2, y + 1, 3, 2, c.bib)
  const lid = c.fur[0] < 90 ? mix(c.fur, [255, 255, 255], 0.6) : DARK, eyes = side ? [x + 2] : [x - 3, x + 2]
  for (const u of eyes) { if (shut) p.rect(u, y, 2, 1, lid); else { p.rect(u, y - 1, 2, 2, c.eye); p.rect(side ? u + 1 : u + (u < x ? 1 : 0), y - 1, 1, 2, DARK) } }
  p.set(side ? x + 4 : x - 0.5, y + 1, PINK)
  if (!side) p.set(x + 0.5, y + 1, PINK)
}
const bands = (p: Pixels, c: Coat, x: number, y: number, n: number, tall: number) => { if (c.stripe) for (let i = 0; i < n; i++) for (let j = 0; j < tall; j++) if (p.solid(x + i * 3, y + j)) p.set(x + i * 3, y + j, c.stripe) }
const patches = (p: Pixels, c: Coat, x: number, y: number) => { if (c.patch) for (let j = -3; j < 4; j++) for (let i = -3; i < 7; i++) { const a = Math.hypot(i, j), b = Math.hypot(i - 5, j - 1); if (p.solid(x + i, y + j) && (a < 2.6 || b < 2.2)) p.set(x + i, y + j, c.patch[a < 2.6 ? 0 : 1]) } }

function walk(p: Pixels, c: Coat, view: BeastView, step: number) {
  const s = legs(step), y = 12 + sink(step), sock = c.bib ?? c.fur, dim = lit(c.fur, 0.74)
  if (view === 'side') {
    p.line(6, y - 1, 2, y - 5, c.fur, 2); p.line(2, y - 5, 3 + s, y - 9, c.stripe ?? c.fur, 2)
    for (const [x, d, f] of [[7, -s, dim], [16, s, dim], [9, s, c.fur], [18, -s, c.fur]] as [number, number, RGB][]) { p.rect(x + d, y + 1, 2, 17 - y, f); p.rect(x + d, 17, 2, 1, sock) }
    orb(p, 13, y, 7, 3.4, c.fur)
    bands(p, c, 8, y - 4, 4, 4); patches(p, c, 9, y - 1)
    head(p, c, 21, y - 5, view, false)
    return
  }
  const x = 13
  if (view === 'front') { p.line(x + 3, y - 4, x + 5, y - 9 - s, lit(c.fur, 0.85), 2) }
  for (const d of [-1, 1]) { p.rect(x + d * 3 - 1, y, 2, 5 - (d * s > 0 ? 1 : 0), d > 0 ? dim : c.fur); p.rect(x + d * 3 - 1, 16 - (d * s > 0 ? 1 : 0), 2, 1, sock) }
  orb(p, x, y - 1, 4.4, 4, c.fur)
  if (view === 'front') { if (c.bib) p.rect(x - 1, y - 1, 3, 3, c.bib); head(p, c, x, y - 5, view, false) } else { head(p, c, x, y - 6, view, false); orb(p, x, y - 1, 4.4, 3.6, c.fur); patches(p, c, x - 1, y - 1); p.line(x, y - 2, x + 1 + s, y - 9, c.stripe ?? lit(c.fur, 1.15), 2) }
}

function sit(p: Pixels, c: Coat, view: BeastView, shut: boolean) {
  const dim = lit(c.fur, 0.78), sock = c.bib ?? lit(c.fur, 1.12)
  if (view === 'side') {
    p.line(7, 16, 3, 16, dim, 2); p.line(3, 16, 2, 13, c.stripe ?? dim, 2)
    orb(p, 11, 13.4, 5, 4.2, c.fur); p.poly([[9, 12], [15, 7], [18, 9], [17, 17], [11, 17]], c.fur)
    bands(p, c, 8, 10, 3, 4); patches(p, c, 9, 13)
    if (c.bib) p.rect(16, 10, 2, 4, c.bib)
    p.rect(15, 14, 2, 4, c.fur); p.rect(15, 17, 3, 1, sock)
    head(p, c, 17, 6, view, shut)
    return
  }
  const x = 13
  p.line(x + 4, 16, x + 7, 15, dim, 2); p.line(x + 7, 15, x + 7, 12, c.stripe ?? dim, 2)
  orb(p, x, 13, 5, 4.8, c.fur)
  if (view === 'front') { if (c.bib) p.ellipse(x, 12.4, 2.4, 3, c.bib); patches(p, c, x - 3, 14); for (const u of [x - 3, x + 1]) { p.rect(u, 14, 2, 4, lit(c.fur, 1.06)); p.rect(u, 17, 2, 1, sock) } head(p, c, x, 6, view, shut) }
  else { head(p, c, x, 6, view, shut); orb(p, x, 13, 5, 4.8, c.fur); bands(p, c, x - 3, 9, 3, 3); patches(p, c, x - 1, 12) }
}

/** Curled up, from wherever one looks. */
function sleep(p: Pixels, c: Coat) {
  const dim = lit(c.fur, 0.76)
  orb(p, 12, 13.6, 8, 4, c.fur)
  bands(p, c, 6, 10, 4, 4); patches(p, c, 8, 12)
  for (const u of [15, 19]) p.poly([[u - 1.8, 12], [u, 7], [u + 1.8, 12]], c.fur)
  orb(p, 17, 13.4, 4, 3, c.fur)
  if (c.patch) p.rect(17, 11, 3, 2, c.patch[1])
  const lid = c.fur[0] < 90 ? mix(c.fur, [255, 255, 255], 0.6) : DARK
  p.rect(15, 14, 2, 1, lid); p.rect(19, 14, 1, 1, lid); p.set(18, 15, PINK)
  p.line(5, 15, 9, 17, dim, 2); p.line(9, 17, 15, 17, c.stripe ?? dim, 1)
}

export function catLook(rest: string): LookArt | undefined {
  const [coat, pose] = rest.split('/'), c = COATS[coat]
  if (!c) return
  const beast: Beast = { w: 28, h: 20, body: 27, paint(p, view, step) {
    // A pixel lower than it is thought out, so that there is room over the ears for their outline.
    const q = new Pixels(p.w, p.h)
    if (pose === 'sleep') sleep(q, c); else if (pose === 'walk') walk(q, c, view, step); else sit(q, c, view, pose === 'glad')
    p.data.set(q.data.subarray(0, p.w * (p.h - 1) * 4), p.w * 4)
  } }
  return { look: `cat/${rest}`, beast }
}
