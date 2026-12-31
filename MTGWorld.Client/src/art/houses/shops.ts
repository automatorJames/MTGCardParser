import type { House } from '../../world/area.ts'
import { rng } from '../../world/rng.ts'
import { signOf } from '../../world/shops/names.ts'
import { WONDERS } from './wonders.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Built } from './build.ts'
import { Builder, type Pointed, type Rect, type V3 } from './kit.ts'
import { cardFan, hangSign, paintSign } from './signs.ts'
import type { Look } from './street.ts'

// The card shops: the largest house of every town. Each land has five outlines for them (OUTLINES), one after the other as its towns are counted, and each of them comes in one story or
// two and in every width. All have in common what makes one want to go in: a double door under an awning, windows as large as the wall allows with things to see in
// them, light, a board with the name (signs.ts), and over it the hand with the cards. The grandest have a wonder of their land on the roof.

/** Four tiles deep, with the front wall half a tile back, as in all houses. */
const DEEP = 4, Z = DEEP - 0.5, L = 0.15, B = 0.15
const WOOD = hex('#8a5f3a'), BONE = hex('#f3ead4'), CREAM = hex('#f6efdf'), GOLD = hex('#e6b94c'), INK = hex('#2d2835'), IRON = hex('#4a4854')
const CARDS = ['#f3ead0', '#3f86c8', '#4a4152', '#d0503a', '#4a9a52', '#e2b33c'].map(c => hex(c))

export type Outline =
  | 'gable' | 'gatehouse' | 'longhall' | 'arcade' | 'corner' | 'leaning' | 'rotunda' | 'steps' | 'domes'
  | 'galleon' | 'hull' | 'toadstools' | 'trunk' | 'mound' | 'mill' | 'ribs' | 'skull' | 'tents' | 'boiler' | 'sawtooth' | 'station' | 'machine' | 'deckbox'
/** By the lands. */
export const OUTLINES: readonly (readonly Outline[])[] = [
  ['gable', 'gatehouse', 'longhall', 'arcade', 'corner'],
  ['galleon', 'station', 'corner', 'hull', 'arcade'],
  ['leaning', 'rotunda', 'gatehouse', 'gable', 'corner'],
  ['steps', 'domes', 'skull', 'gatehouse', 'corner'],
  ['toadstools', 'trunk', 'longhall', 'mound', 'gable'],
  ['mound', 'mill', 'gable', 'arcade', 'rotunda'],
  ['ribs', 'tents', 'skull', 'domes', 'steps'],
  ['boiler', 'sawtooth', 'station', 'corner', 'gable'],
  ['machine', 'deckbox', 'rotunda', 'station', 'arcade'],
]
/** What the nth shop of a land is built like: no two in a row are alike, and once all have been, they come in another order. */
export const outlineOf = (region: number, nth: number): Outline => { const all = OUTLINES[region]; return all[(nth + Math.floor(nth / all.length) * 2) % all.length] }

/** Where the board hangs, by the middle of its foot, and how large it may be; where the wrist comes out that holds the cards, if it isn't from the top of the board; where there is room for a wonder; and where chimneys come out, and from how high. */
interface Up { board: { y: number; z: number; w: number; h: number; x?: number }; fan?: { x: number; y: number; z: number }; wonder: V3; flues: V3[] }

export function buildShop(house: Pick<House, 'region' | 'w' | 'splendor' | 'shop'>, look: Look): Built {
  const { region, w } = house, splendor = house.splendor ?? 0, nth = house.shop ?? 0, r = rng(look.seed), b = new Builder(region, r), { c } = b, mid = w / 2, R = w - L, smoke: V3[] = []
  for (let i = 0; i < 4; i++) r()
  const two = splendor > 1, sign = signOf(region, nth, look.name), painted = paintSign(sign), { wall, roof } = look, flip = nth % 2 ? -1 : 1, skin = region === 7 || region === 3 ? 'brick' : 'plain'
  // The awning has a color of the board's, whichever is the more lively.
  const lively = (o: RGB) => Math.max(...o) - Math.min(...o), [cloth] = [hex(sign.board), hex(sign.rim), look.bright].sort((p, q) => lively(q) - lively(p))
  const LOW = 2.25, HIGH = two ? 3.8 : LOW, glow = lit(mix(c.glow, hex('#ffd890'), 0.55), 0.84)

  const block = (q: Rect, y0: number, y1: number, color = wall) => {
    b.box(q.x0, y0, q.z0, q.x1 - q.x0, y1 - y0, q.z1 - q.z0, color, skin)
    if (y0 < 0.05) b.box(q.x0 - 0.04, 0, q.z0 - 0.04, q.x1 - q.x0 + 0.08, 0.2, q.z1 - q.z0 + 0.08, c.stone, 'brick')
    b.dress(q, y0, y1, color)
    const y = y0 + 0.55, kind = look.window === 'wide' ? 'square' : look.window
    if (y1 - y0 > 1) for (const [x, a] of [[q.x1, Math.PI / 2], [q.x0, -Math.PI / 2]]) for (const z of q.z1 - q.z0 > 2.4 ? [q.z0 + 0.9, q.z1 - 0.8] : [(q.z0 + q.z1) / 2]) b.turned(x, z, a, () => b.window(kind, x, y, z))
  }
  const crenels = (q: Rect, y: number, color = lit(wall, 1.05)) => {
    const n = Math.max(3, Math.round((q.x1 - q.x0) / 0.36) | 1), s = (q.x1 - q.x0 + 0.12) / n
    b.box(q.x0 - 0.06, y, q.z1 - 0.07, q.x1 - q.x0 + 0.12, 0.18, 0.15, color); for (const x of [q.x0 - 0.06, q.x1 - 0.07]) b.box(x, y, q.z0, 0.13, 0.18, q.z1 - q.z0, color)
    for (let i = 0; i < n; i += 2) b.box(q.x0 - 0.06 + i * s, y + 0.18, q.z1 - 0.07, s, 0.17, 0.15, color)
    b.box(q.x0, y, q.z0, q.x1 - q.x0, 0.05, q.z1 - q.z0, lit(roof, 1.05), 'roof')
  }
  /** The windows of the upper floor, but for those the board would hide. */
  const upstairs = (x0: number, x1: number, z: number, y: number, many = Math.floor((x1 - x0) / 0.95), kind = look.window) => { const half = Math.min((w - 0.4) / 2, (painted.w * Math.min(0.064, (painted.h > 38 ? 2.1 : 1.55) / painted.h)) / 2); for (let i = 0; i < many; i++) { const x = x0 + ((i + 0.5) / many) * (x1 - x0); if (y > 4 || Math.abs(x - mid) > half + 0.15) b.window(kind, x, y, z, { box: look.boxes || splendor > 1 ? look.bright : undefined }) } }

  /** What there is to see in a window: cards on stands, dice, small beasts, boxes of packs, jars of sweets, and a string of cards over it all. */
  const wares = (x0: number, x1: number, y: number, z: number, high: number) => {
    const n = Math.max(2, Math.floor((x1 - x0) / 0.3)), s = (x1 - x0) / n
    for (let i = 0; i < n; i++) {
      const x = x0 + (i + 0.5) * s, what = Math.floor(r() * 6), k = CARDS[Math.floor(r() * 6)], o = CARDS[Math.floor(r() * 6)]
      if (what < 2) { b.box(x - 0.1, y, z, 0.2, 0.29, 0.03, INK); b.box(x - 0.08, y + 0.02, z + 0.03, 0.16, 0.25, 0.012, k); b.box(x - 0.06, y + 0.13, z + 0.042, 0.12, 0.11, 0.01, o) }
      else if (what === 2) { b.ball(x, y + 0.11, z + 0.04, 0.12, k); b.box(x - 0.02, y + 0.09, z + 0.14, 0.04, 0.05, 0.02, CREAM) }
      else if (what === 3) { b.box(x - 0.12, y, z, 0.24, 0.12, 0.12, k); for (let u = 0; u < 3; u++) b.box(x - 0.1 + u * 0.07, y + 0.08, z + 0.02 + u * 0.01, 0.055, 0.14, 0.05, CARDS[(i + u * 2) % 6]) }
      else if (what === 4) { b.ball(x, y + 0.1, z + 0.04, 0.1, k, 0.9); b.ball(x + 0.07, y + 0.2, z + 0.06, 0.06, k); b.tri([x - 0.02, y + 0.14, z + 0.05], [x - 0.02, y + 0.14, z + 0.02], [x - 0.15, y + 0.33, z + 0.04], lit(k, 1.2)); b.tri([x - 0.02, y + 0.14, z + 0.05], [x - 0.15, y + 0.33, z + 0.04], [x - 0.12, y + 0.14, z + 0.05], lit(k, 1.2)) }
      else { b.tube([x, y, z + 0.05], [x, y + 0.2, z + 0.05], 0.085, 0.085, 7, mix(k, CREAM, 0.35)); b.tube([x, y + 0.2, z + 0.05], [x, y + 0.24, z + 0.05], 0.06, 0.05, 7, GOLD) }
    }
    if (high > 0.75) { const top = y + high - 0.1; for (let i = 0; i < n; i++) { const x = x0 + (i + 0.5) * s, d = Math.sin(((i + 0.5) / n) * Math.PI) * 0.08; b.box(x - 0.065, top - 0.2 - d, z + 0.02, 0.13, 0.18, 0.015, CARDS[(i * 5 + nth) % 6]) } b.box(x0, top - 0.02, z + 0.02, x1 - x0, 0.015, 0.015, INK) }
  }
  /** One of the large windows: a box that stands out a hand's breadth, lit from within. */
  const show = (x: number, z: number, wide: number, high = 1.18, y = 0.32) => {
    const x0 = x - wide / 2, x1 = x + wide / 2
    b.box(x0 - 0.08, y - 0.14, z - 0.02, wide + 0.16, 0.14, 0.26, lit(c.trim, 1.18)); b.box(x0 - 0.08, y + high, z - 0.02, wide + 0.16, 0.09, 0.26, c.trim); for (const u of [x0 - 0.08, x1]) b.box(u, y, z - 0.02, 0.08, high, 0.24, c.trim)
    b.box(x0, y, z - 0.01, wide, high, 0.03, glow, 'glow'); wares(x0 + 0.05, x1 - 0.05, y, z + 0.05, high)
    const n = Math.max(1, Math.round(wide / 0.75)); for (let i = 1; i < n; i++) b.box(x0 + (i / n) * wide - 0.02, y, z + 0.2, 0.04, high, 0.03, c.trim)
    b.box(x0, y + high * 0.72, z + 0.2, wide, 0.03, 0.03, c.trim)
  }
  /** The front of the ground floor from one side to the other: the door and the two windows. */
  const front = (z = Z, x0 = L, x1 = R, high = 1.18) => {
    b.door('double', mid, z, look.door); b.box(mid - 0.62, 1.5, z, 1.24, 0.1, 0.12, c.trim)
    const wide = mid - 0.72 - x0 - 0.12; if (wide > 0.4) { show(x0 + 0.1 + wide / 2, z, wide, high); show(x1 - 0.1 - wide / 2, z, wide, high) }
  }
  /** The awning, in one of three cuts. */
  const awning = (y = 2.05, x0 = L, x1 = R, z = Z, out = 0.5) => {
    const n = Math.round((x1 - x0) / 0.27) | 1, s = (x1 - x0) / n, cut = nth % 3, drop = 0.2
    for (let i = 0; i < n; i++) {
      const x = x0 + i * s, k = i % 2 ? CREAM : cloth, mid2: V3[] = [[x, y - drop * 0.3, z + out * 0.6], [x + s, y - drop * 0.3, z + out * 0.6]]
      if (cut === 1) { b.quad(mid2[0], mid2[1], [x + s, y, z], [x, y, z], k); b.quad([x, y - drop, z + out], [x + s, y - drop, z + out], mid2[1], mid2[0], k) } else b.quad([x, y - drop, z + out], [x + s, y - drop, z + out], [x + s, y, z], [x, y, z], k)
      if (cut === 2) { b.tri([x, y - drop, z + out], [x + s / 2, y - drop - 0.15, z + out], [x + s, y - drop, z + out], k); b.tri([x + s, y - drop, z + out], [x + s / 2, y - drop - 0.15, z + out], [x, y - drop, z + out], lit(k, 0.8)) } else b.box(x, y - drop - 0.12, z + out - 0.02, s, 0.13, 0.025, k)
    }
    // From beneath it is seen by nobody but the light.
    b.quad([x1, y - drop - 0.01, z + out], [x0, y - drop - 0.01, z + out], [x0, y - 0.02, z], [x1, y - 0.02, z], lit(cloth, 0.6))
  }
  /** A round roof or a pointed one, as this land has them, or as it is said. */
  const cap = (x: number, z: number, y: number, rad: number, rise: number, kind: Pointed = look.pointed, color = roof) => b.round(kind, x, z, y, rad, rise, color, 12)
  const flag = (x: number, y: number, z: number, high = 0.8, color = cloth) => { b.tube([x, y, z], [x, y + high, z], 0.03, 0.025, 5, c.trim); b.ball(x, y + high + 0.03, z, 0.055, GOLD); for (const s of [0, 0.012]) { const f: [V3, V3, V3] = [[x + 0.03, y + high - 0.34, z + s], [x + 0.55 * flip, y + high - 0.17, z + s], [x + 0.03, y + high - 0.02, z + s]]; if ((s > 0) === (flip > 0)) b.tri(...f, color); else b.tri(f[2], f[1], f[0], color) } }
  const chimney = (x: number, z: number, from: number, to: number) => { smoke.push(b.chimney(region === 2 ? 'crooked' : region === 7 || region === 8 ? 'pipe' : region === 3 ? 'pots' : 'square', x, z, from, to)) }
  const full: Rect = { x0: L, z0: B, x1: R, z1: Z }, flat = (y: number, z: number, m = w - 0.4) => ({ y, z, w: m, h: painted.h > 38 ? 2.1 : 1.55 }), over = (z = 0.3) => flat(LOW - 0.1, Z + z)

  const make: Record<Outline, () => Up> = {
    /** A great gable to the street, with the hand in it. */
    gable() {
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1))
      const rise = Math.min(2.5, w * 0.42) + (region === 2 ? 0.5 : 0), kind = region === 5 ? 'gambrel' : region === 2 ? 'flared' : region === 4 ? 'thatch' : 'gable'
      b.ridged(kind, full, HIGH, rise, roof, lit(wall, 1.05), true, 0.24)
      for (const s of [-1, 1]) b.beam([mid + s * (w / 2 + 0.12), HIGH - 0.02, Z + 0.24], [mid, HIGH + rise + 0.08, Z + 0.24], 0.07, c.trim)
      if (region === 0) for (const s of [-1, 1]) { b.beam([mid + s * 0.2, HIGH + 0.1, Z + 0.01], [mid + s * (w * 0.28), HIGH + rise * 0.4, Z + 0.01], 0.05, c.trim) }
      if (region === 7) { b.disc(mid, HIGH + rise * 0.62, Z, 0.42, 0.06, c.spire, 'plain', 14); b.disc(mid, HIGH + rise * 0.62, Z + 0.05, 0.32, 0.03, glow, 'glow', 14) }
      return { board: over(0.7), wonder: [mid, HIGH + rise - 0.1, 1.1], flues: [[mid + flip * (w * 0.3), 1, HIGH + 0.6]] }
    },
    /** Two round towers behind a wall with teeth. */
    gatehouse() {
      const tall = HIGH + 1.35
      block({ ...full, z0: 1.2 }, 0, HIGH); front(); awning(); crenels({ ...full, z0: 1.2 }, HIGH); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'arched')
      for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 0.95); b.tube([x, 0, 1.15], [x, tall, 1.15], 0.92, 0.82, 11, lit(wall, 0.95), 'brick'); b.tube([x, tall - 0.25, 1.15], [x, tall, 1.15], 0.84, 0.95, 11, c.trim); cap(x, 1.15, tall, 1.02, region === 2 ? 2.1 : 1.6, region === 3 ? 'mansard' : region === 2 ? 'witch' : 'cone'); b.window('arched', x, tall - 0.95, 1.98); flag(x, tall + (region === 2 ? 2 : region === 3 ? 1.5 : 1.55), 1.15, 0.6) }
      return { board: over(0.3), wonder: [mid, HIGH + 0.1, 1.5], flues: [] }
    },
    /** Long and low, under a roof as high again as its walls, with dormers. */
    longhall() {
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85)
      b.ridged(region === 4 ? 'thatch' : look.ridged, full, HIGH, 2.1, roof, wall, false, 0.22)
      for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 0.75), y = HIGH + 0.45, z = Z - 0.35; b.box(x - 0.42, y, z - 1, 0.84, 0.75, 1.02, wall); b.ridged('gable', { x0: x - 0.42, z0: z - 1.2, x1: x + 0.42, z1: z + 0.02 }, y + 0.75, 0.5, lit(roof, 1.12), wall, true, 0.12); b.window('square', x, y + 0.14, z + 0.02) }
      for (const x of [L - 0.2, R + 0.2]) for (const s of [-1, 1]) b.beam([x, HIGH + 1.8, 1.8 + s * 0.3], [x, HIGH + 2.6, 1.8 - s * 0.3], 0.06, c.trim)
      return { board: over(0.32), wonder: [mid - flip * w * 0.22, HIGH + 1.9, 1.7], flues: [[mid + flip * w * 0.3, 1.2, HIGH + 1.2]] }
    },
    /** A walk under a balcony all along the front, on pillars. */
    arcade() {
      const q = { ...full, z1: Z - 0.55 }, y = LOW
      block(q, 0, HIGH); front(q.z1, L, R); b.box(L, 0, q.z1, R - L, 0.1, 1.05, lit(WOOD, 1.15)); for (let i = 1; i < 6; i++) b.box(L, 0.1, q.z1 + i * 0.17, R - L, 0.004, 0.02, lit(WOOD, 0.75)); b.box(L - 0.05, y - 0.05, q.z1, R - L + 0.1, 0.12, 1.0, lit(c.trim, 1.25))
      const n = w > 5 ? 5 : 4; for (let i = 0; i <= n; i++) { const x = L + 0.1 + (i / n) * (R - L - 0.2); if (Math.abs(x - mid) < 0.5) continue; if (region === 0 || region === 8) { b.tube([x, 0.1, DEEP - 0.12], [x, y - 0.1, DEEP - 0.12], 0.13, 0.1, 8, lit(c.stone, 1.12)); b.box(x - 0.16, y - 0.16, DEEP - 0.28, 0.32, 0.1, 0.32, c.stone) } else { b.box(x - 0.05, 0.1, DEEP - 0.17, 0.1, y - 0.1, 0.1, c.trim); for (const s of [-1, 1]) b.beam([x, y - 0.4, DEEP - 0.12], [x + s * 0.3, y - 0.08, DEEP - 0.12], 0.035, c.trim) } }
      // Cloths between the pillars, and lanterns.
      const cn = Math.round((R - L) / 0.27) | 1, s = (R - L) / cn; for (let i = 0; i < cn; i++) b.box(L + i * s, y - 0.28, DEEP - 0.04, s, 0.24, 0.025, i % 2 ? CREAM : cloth)
      for (const u of [-1, 1]) { const x = mid + u * 0.95; b.box(x - 0.08, y - 0.5, DEEP - 0.35, 0.16, 0.22, 0.16, glow, 'glow'); b.box(x - 0.1, y - 0.28, DEEP - 0.37, 0.2, 0.05, 0.2, IRON) }
      if (two) { upstairs(L, R, q.z1, y + 0.55); for (let i = 0; i <= 16; i++) b.box(L + (i * (R - L - 0.05)) / 16, y + 0.05, DEEP - 0.1, 0.05, 0.3, 0.05, c.trim); b.box(L, y + 0.33, DEEP - 0.12, R - L, 0.06, 0.09, c.trim) }
      if (region === 1 || region === 8) { b.hipped(region === 1 ? 'onion' : 'dome', q, HIGH, two ? 1.6 : 1.8, roof, 0.16) } else b.hipped(region === 5 ? 'mansard' : 'tent', q, HIGH, 2, roof, 0.2)
      if (!two) for (const u of [-1, 1]) { const x = mid + u * (w / 2 - 0.7); b.box(x - 0.42, HIGH + 0.05, q.z1 - 0.7, 0.84, 0.72, 0.75, wall); b.window('round', x, HIGH + 0.17, q.z1 + 0.05); b.ridged('gable', { x0: x - 0.42, z0: q.z1 - 0.9, x1: x + 0.42, z1: q.z1 + 0.05 }, HIGH + 0.77, 0.45, lit(roof, 1.12), wall, true, 0.1) }
      return { board: flat(y + 0.06, DEEP + 0.02), wonder: [mid, HIGH + 1.75, 1.3], flues: [[mid + flip * w * 0.3, 0.9, HIGH + 0.4]] }
    },
    /** With a tower on one corner; by the water it is a lighthouse. */
    corner() {
      const tx = mid + flip * (w / 2 - 1.05), tall = HIGH + (region === 1 ? 2.2 : 1.7), z = 1.25, back = { ...full, x0: flip > 0 ? L : 1.2, x1: flip > 0 ? w - 1.2 : R }
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85)
      crenels(full, HIGH, lit(wall, 1.03)); b.ridged(look.ridged, { ...back, z1: Z - 0.6 }, HIGH + 0.05, 1.5, roof, wall)
      if (region === 1) {
        for (let i = 0; i < 5; i++) { const y0 = (i / 5) * tall, y1 = ((i + 1) / 5) * tall; b.tube([tx, y0, z], [tx, y1, z], 1 - i * 0.06, 0.94 - i * 0.06, 12, i % 2 ? CREAM : cloth) }
        b.tube([tx, tall, z], [tx, tall + 0.1, z], 0.95, 0.95, 12, c.trim); b.tube([tx, tall + 0.1, z], [tx, tall + 0.75, z], 0.5, 0.5, 10, hex('#fff2b0'), 'glow'); for (let i = 0; i < 8; i++) { const a = (i * Math.PI) / 4; b.box(tx + Math.cos(a) * 0.82 - 0.03, tall + 0.1, z + Math.sin(a) * 0.82 - 0.03, 0.06, 0.35, 0.06, c.trim); b.box(tx + Math.cos(a) * 0.52 - 0.03, tall + 0.1, z + Math.sin(a) * 0.52 - 0.03, 0.06, 0.65, 0.06, c.trim) } cap(tx, z, tall + 0.75, 0.68, 0.65, 'dome', cloth)
      } else if (region === 3 || region === 7) {
        b.tube([tx, 0, z], [tx, tall + 0.6, z], 1, 0.62, 10, lit(c.stone, 0.95), 'brick'); b.tube([tx, tall + 0.55, z], [tx, tall + 0.75, z], 0.74, 0.74, 10, c.trim); b.tube([tx, tall + 0.7, z], [tx, tall + 0.78, z], 0.52, 0.52, 10, glow, 'glow'); smoke.push([tx, tall + 0.9, z]); for (const y of [HIGH + 0.4, HIGH + 1.2]) b.window('arched', tx, y, z + 0.86 - (y - HIGH) * 0.1)
      } else {
        b.box(tx - 0.85, 0, z - 0.85, 1.7, tall, 1.7, lit(wall, 0.96), 'brick'); b.box(tx - 0.95, tall, z - 0.95, 1.9, 0.12, 1.9, c.trim); for (const [i, y] of [HIGH + 0.45].entries()) b.window('arched', tx, y + i, z + 0.86)
        b.hipped(region === 2 ? 'witch' : look.pointed, { x0: tx - 0.85, z0: z - 0.85, x1: tx + 0.85, z1: z + 0.85 }, tall + 0.12, region === 2 ? 2.1 : 1.6, lit(roof, 1.08), 0.14); flag(tx, tall + (region === 2 ? 2.1 : 1.6), z, 0.6)
      }
      return { board: over(0.3), wonder: [mid - flip * w * 0.24, HIGH + 1.3, 1.4], flues: region === 3 || region === 7 ? [] : [[mid - flip * w * 0.36, 0.9, HIGH + 0.5]] }
    },
    /** Narrow at the foot, broad above, and nothing upright but the door. */
    leaning() {
      const q = { x0: L + 0.3, z0: B, x1: R - 0.3, z1: Z - 0.25 }, h = HIGH + 0.75, lean = (draw: () => void) => b.moved(draw, ([x, y, z]) => { const up = Math.max(0, y - 1.5); return [x + flip * Math.sin(up * 1.1) * 0.2 + (x - mid) * up * 0.025, y - (x - mid) * flip * Math.min(1, up) * 0.055, z] })
      block(q, 0, LOW); front(q.z1, q.x0, q.x1); awning(2.05, q.x0, q.x1, q.z1)
      lean(() => {
        block(full, LOW, h, lit(wall, 1.06)); for (let i = 0; i < 7; i++) b.box(L + 0.08 + i * ((R - L - 0.28) / 6), LOW - 0.16, q.z1 - 0.1, 0.13, 0.16, 0.42, c.trim); if (two) upstairs(L, R, Z, LOW + 1.05, Math.floor(w / 1.1), 'arched')
        b.ridged('flared', full, h, two ? 2.3 : 2.6, roof, lit(wall, 1.06), true, 0.26); for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 0.45); b.box(x - 0.3, h - 0.1, 1.4, 0.6, 0.8, 0.8, wall); b.hipped('witch', { x0: x - 0.3, z0: 1.4, x1: x + 0.3, z1: 2.2 }, h + 0.7, 1.25, lit(roof, 1.15), 0.12); b.window('slit', x, h + 0.05, 2.2) }
      })
      return { board: over(0.7), wonder: [mid + flip * 0.2, h + 2, 1.1], flues: [[mid - flip * w * 0.24, 1.3, h + 0.7]] }
    },
    /** A round hall under one large roof, between two wings. */
    rotunda() {
      const rad = Math.min(1.6, w / 2 - 0.65), z = 1.75, tall = HIGH + (region === 8 ? 0.7 : 0.95)
      block({ ...full, z0: 0.9 }, 0, HIGH); front(); awning(); crenels({ ...full, z0: 0.9 }, HIGH); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'round')
      b.tube([mid, 0, z], [mid, tall, z], rad, rad * 0.96, 14, lit(wall, 0.97), skin); b.tube([mid, tall - 0.14, z], [mid, tall + 0.02, z], rad + 0.05, rad + 0.08, 14, c.trim)
      if (region === 8) { cap(mid, z, tall, rad + 0.06, 0.9, 'dome'); b.tube([mid, tall + 0.7, z], [mid, tall + 1.25, z], 0.75, 0.75, 12, wall); for (let i = 0; i < 8; i++) b.turned(mid, z, (i * Math.PI) / 4, () => b.disc(mid, tall + 1.0, z + 0.73, 0.15, 0.04, glow, 'glow', 8)); cap(mid, z, tall + 1.25, 0.82, 0.6, 'dome', c.spire) }
      else { cap(mid, z, tall, rad + 0.3, region === 2 ? 3 : 1.9, region === 2 ? 'witch' : region === 5 ? 'cone' : 'onion'); if (region === 2) b.tube([mid, tall + 0.02, z], [mid, tall + 0.07, z], rad + 0.42, rad + 0.42, 14, cloth) }
      return { board: over(0.3), wonder: [mid - flip * rad * 0.7, tall + 0.8, z - 0.5], flues: [[mid + flip * (w / 2 - 0.5), 1.3, HIGH]] }
    },
    /** One on top of another, each smaller, with a terrace round it. */
    steps() {
      const tiers = two ? 3 : 2
      let y = 0; for (let i = 0; i < tiers; i++) { const m = i * 0.72, q = { x0: L + m, z0: B + i * 0.2, x1: R - m, z1: Z - i * 0.72 }, h = i ? 1.2 : LOW; block(q, y, y + h, lit(wall, 1 + i * 0.05)); if (i) upstairs(q.x0, q.x1, q.z1, y + 0.35, Math.max(2, Math.floor((q.x1 - q.x0) / 0.95)), 'arched'); crenels(q, y + h, lit(wall, 1.1)); y += h }
      front(); awning(); const m = (tiers - 1) * 0.72; b.hipped('dome', { x0: L + m + 0.35, z0: 0.5, x1: R - m - 0.35, z1: Z - m - 0.4 }, y + 0.05, 1.05, roof, 0.1)
      for (const s of [-1, 1]) for (let i = 0; i < 3; i++) { const x = mid + s * (w / 2 - 0.45 - i * 0.02); b.tube([x, LOW + 0.05, Z - 0.35], [x, LOW + 0.32, Z - 0.35], 0.12, 0.17, 7, hex('#b8643e')); b.ball(x, LOW + 0.48, Z - 0.35, 0.2, hex('#5f9a48'), 0.9) }
      return { board: over(), wonder: [mid, y + 0.9, 1.4], flues: [[mid + flip * (w / 2 - 0.55), 0.9, LOW]] }
    },
    /** Three ovens in a row, or three tents of clay. */
    domes() {
      const n = 3, s = (R - L) / n
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'arched'); b.box(L - 0.06, HIGH, B - 0.06, R - L + 0.12, 0.12, Z - B + 0.12, c.trim)
      for (let i = 0; i < n; i++) { const x = L + (i + 0.5) * s, big = i === 1 ? 1.25 : 1; b.round('dome', x, 1.7, HIGH + 0.1, (s / 2) * big * 1.02, 1.3 * big, i === 1 ? roof : lit(roof, 1.14), 12, region === 3 ? 'brick' : 'roof'); if (i !== 1) { b.tube([x, HIGH + 1.2, 1.7], [x, HIGH + 1.75, 1.7], 0.2, 0.15, 8, c.stone, 'brick'); smoke.push([x, HIGH + 1.85, 1.7]); b.disc(x, HIGH + 0.45, 1.7 + s / 2 - 0.12, 0.2, 0.12, glow, 'glow', 9) } }
      return { board: over(0.3), wonder: [mid, HIGH + 1.6, 1.5], flues: [] }
    },
    /** The stern of a great ship, with the rest of it gone. */
    galleon() {
      const h = HIGH + 0.7, out = (y: number) => 0.32 * Math.max(0, (y - 1.4) / (h - 1.4)), hull = lit(WOOD, 0.92), q = { x0: L + 0.35, z0: B + 0.1, x1: R - 0.35, z1: Z - 0.05 }
      b.moved(() => { b.box(q.x0, 0, q.z0, q.x1 - q.x0, h, q.z1 - q.z0, hull); for (let y = 0.22; y < h; y += 0.24) b.box(q.x0 - 0.015, y, q.z0 - 0.015, q.x1 - q.x0 + 0.03, 0.03, q.z1 - q.z0 + 0.03, lit(hull, 0.78)); for (const y of [LOW - 0.1, h - 0.08]) b.box(q.x0 - 0.06, y, q.z0, q.x1 - q.x0 + 0.12, 0.13, q.z1 - q.z0 + 0.1, GOLD) }, ([x, y, z]) => [x + ((x - mid) / (w / 2)) * out(y) * 1.1, y, z + (z > 2 ? out(y) * 0.45 : 0)])
      front(q.z1 + 0.08, q.x0, q.x1); awning(2.05, q.x0, q.x1, q.z1 + 0.05); if (two) { const n = Math.floor((q.x1 - q.x0) / 0.62); for (let i = 0; i < n; i++) b.window('arched', q.x0 + ((i + 0.5) / n) * (q.x1 - q.x0), 3.05, q.z1 + 0.13, { w: 0.4 }) }
      for (const x of [L + 0.12, R - 0.12]) { b.tube([x, h, Z + 0.1], [x, h + 0.35, Z + 0.1], 0.05, 0.05, 5, GOLD); b.tube([x, h + 0.35, Z + 0.1], [x, h + 0.72, Z + 0.1], 0.17, 0.2, 6, glow, 'glow'); b.tube([x, h + 0.72, Z + 0.1], [x, h + 0.9, Z + 0.1], 0.24, 0, 6, GOLD) }
      b.box(L + 0.05, h, B, R - L - 0.1, 0.06, Z - B, lit(WOOD, 1.25)); for (const s of [-1, 1]) for (let z = 0.4; z < Z; z += 0.5) b.box(mid + s * (w / 2 - 0.3) - 0.03, h, z, 0.06, 0.34, 0.06, c.trim); for (const x of [L + 0.08, R - 0.17]) b.box(x, h + 0.32, B, 0.09, 0.07, Z - B, GOLD)
      // A mast, with a sail rolled up on it.
      b.tube([mid, h, 1.2], [mid, h + 2.3, 1.2], 0.12, 0.07, 7, WOOD); b.tube([mid - w * 0.36, h + 1.7, 1.2], [mid + w * 0.36, h + 1.7, 1.2], 0.05, 0.05, 6, WOOD); for (let i = 0; i < 6; i++) b.tube([mid - w * 0.34 + i * w * 0.113, h + 1.58, 1.24], [mid - w * 0.34 + (i + 0.94) * w * 0.113, h + 1.58, 1.24], 0.15, 0.15, 7, CREAM); flag(mid, h + 2.2, 1.2, 0.6); for (const s of [-1, 1]) b.beam([mid + s * (w / 2 - 0.3), h, 1.3], [mid, h + 2, 1.2], 0.018, INK)
      return { board: flat(LOW, Z + 0.34, w - 0.5), wonder: [mid - flip * w * 0.25, h + 0.1, 1.6], flues: [] }
    },
    /** A boat turned over, on walls. */
    hull() {
      block({ ...full, x0: L + 0.15, x1: R - 0.15 }, 0, HIGH); front(Z, L + 0.15, R - 0.15); awning(); if (two) upstairs(L + 0.2, R - 0.2, Z, 2.85, Math.floor(w / 1.1), 'round')
      const n = 12, side = (i: number): [number, number, number] => { const t = i / n, u = 1 - Math.abs(t * 2 - 1) ** 2.6; return [-0.12 + t * (w + 0.24), Math.max(0.03, u), t] }
      const ring = (i: number, k: number): V3 => { const [x, u, t] = side(i), a = (k / 7) * Math.PI; return [x, HIGH - 0.05 + Math.sin(a) * (0.6 + 1.25 * u) + Math.abs(t * 2 - 1) ** 3 * 0.45 * (k % 7 ? 1 : 0.4), 1.85 + Math.cos(a) * 1.9 * (0.12 + 0.88 * u)] }
      for (let i = 0; i < n; i++) for (let k = 0; k < 7; k++) b.quad(ring(i, k), ring(i + 1, k), ring(i + 1, k + 1), ring(i, k + 1), k === 0 || k === 6 ? cloth : k === 1 || k === 5 ? CREAM : k % 2 ? roof : lit(roof, 1.12), 'plain')
      for (let i = 0; i < n; i++) { const a = ring(i, 3.5), e = ring(i + 1, 3.5); b.beam([a[0], a[1] + 0.03, a[2]], [e[0], e[1] + 0.03, e[2]], 0.09, c.trim) }
      return { board: over(0.34), wonder: [mid - flip * w * 0.22, HIGH + 1.75, 1.7], flues: [[mid + flip * w * 0.27, 1.2, HIGH + 1.3]] }
    },
    /** Three toadstools that grew together, hollowed out with their consent. */
    toadstools() {
      const stem = hex('#efe4cb'), reds = [hex('#c8432f'), hex('#d88a2f'), hex('#8a5aa0'), hex('#3f8a8a')], red = reds[nth % 4], other = reds[(nth + 1) % 4], h = HIGH + 0.75, side = w / 2 - 0.98
      const spots = (x: number, z: number, y: number, rad: number, rise: number) => { for (const [a, d] of [[0.5, 0.62], [1.35, 0.8], [2.2, 0.6], [2.9, 0.82], [1.0, 0.32], [4.2, 0.6], [5.5, 0.6]]) b.ball(x + Math.cos(a) * d * rad, y + rise * 0.99 * Math.sqrt(1 - d * d * 0.86), z + Math.sin(a) * d * rad, rad * 0.14, hex('#fbf4e2'), 0.4) }
      for (const s of [-1, 1]) { const x = mid + s * side, y = HIGH - 0.35 + (s === flip ? 0.4 : 0); b.tube([x, 0, 1.7], [x, y, 1.7], 0.98, 0.8, 11, lit(stem, 0.95)); b.round('cap', x, 1.8, y, 1.36, 1.15, other, 13, 'plain'); spots(x, 1.8, y, 1.36, 1.15) }
      b.tube([mid, 0, 1.75], [mid, 0.6, 1.75], 1.75, 1.42, 13, lit(stem, 0.96)); b.tube([mid, 0.6, 1.75], [mid, h, 1.75], 1.42, 1.2, 13, stem); const rad = 1.95; b.round('cap', mid, 1.7, h, rad, 2.1, red, 15, 'plain'); spots(mid, 1.7, h, rad, 2.1); b.tube([mid, h - 0.5, 1.75], [mid, h - 0.12, 1.75], 1.22, 1.42, 13, lit(stem, 1.05))
      const q = { x0: L + 0.1, z0: 1.8, x1: R - 0.1, z1: Z }; b.box(q.x0, 0, q.z0, q.x1 - q.x0, 2.1, q.z1 - q.z0, lit(stem, 1.02)); b.dress(q, 0, 2.1, stem); front(Z, L + 0.1, R - 0.1); awning(); if (two) upstairs(mid - 1.1, mid + 1.1, 3.06, 2.85, 2, 'round')
      return { board: over(0.32), wonder: [mid - flip * 0.8, h + 1.3, 1.3], flues: [[mid + flip * side, 1.2, HIGH + 0.9]] }
    },
    /** In the foot of a tree that must have been the largest there was. */
    trunk() {
      const bark = hex('#7a5636'), leaf = [hex('#4f9a48'), hex('#6fae4a'), hex('#c8862f')][nth % 3], h = HIGH + 0.9, z = 1.9
      b.tube([mid, 0, z], [mid, 0.7, z], 2, 1.55, 11, lit(bark, 0.92)); b.tube([mid, 0.7, z], [mid, h, z], 1.55, 1.15, 11, bark); for (let i = 0; i < 9; i++) { const a = i * 0.7 + 0.2; b.beam([mid + Math.cos(a) * 1.5, 0.5, z + Math.sin(a) * 1.35], [mid + Math.cos(a) * 1.16, h - 0.1, z + Math.sin(a) * 1.12], 0.08, lit(bark, i % 2 ? 0.8 : 1.15)) }
      for (let i = 0; i < 9; i++) { const a = i * 0.7 + 0.3, d = w * 0.28; b.blob(mid + Math.cos(a) * d, h + 0.35 + (i % 2) * 0.35, z - 0.05 + Math.sin(a) * 0.95, 0.95, 0.72, 0.85, lit(leaf, 0.86 + r() * 0.2), r, 0.12) } b.blob(mid, h + 1.2, z, 1.5, 0.95, 1.2, lit(leaf, 1.12), r, 0.1)
      const q = { x0: L, z0: 1.5, x1: R, z1: Z }; block(q, 0, 2.1); b.ridged('thatch', { ...q, z1: Z + 0.05 }, 2.1, 0.95, roof, wall, false, 0.18); front(); awning()
      for (const s of two ? [-1, 1] : [flip]) { const x = mid + s * (w / 2 - 0.85), y = HIGH + (s > 0 ? 0.35 : 0.05), o = 2; b.box(x - 0.62, y - 0.08, o - 0.65, 1.24, 0.08, 1.35, lit(WOOD, 1.3)); b.box(x - 0.5, y, o - 0.6, 1, 0.85, 1, wall); b.ridged('gable', { x0: x - 0.5, z0: o - 0.6, x1: x + 0.5, z1: o + 0.4 }, y + 0.85, 0.6, lit(roof, 1.12), wall, true, 0.15); b.window('square', x, y + 0.18, o + 0.4); b.beam([x, y - 0.05, o + 0.5], [mid + s * 0.9, y - 1, o], 0.08, WOOD) }
      return { board: over(), wonder: [mid, h + 1.8, z], flues: [[mid - flip * (w / 2 - 0.5), 1.9, 2]] }
    },
    /** Under a hill, with a front of stone and whatever grows there growing on it. */
    mound() {
      const turf = region === 5 ? hex('#8d7a72') : hex('#6fa84c'), rise = two ? 4 : 3, z = 1.7
      b.moved(() => b.round('dome', mid, z, 0, w / 2 + 0.05, rise, turf, 16, 'plain'), ([x, y, o]) => [x, y, z + (o - z) * Math.min(1, 1.68 / (w / 2))])
      for (let i = 0; i < 20; i++) { const a = r() * 6.28, d = 0.2 + r() * 0.75, y = rise * Math.sqrt(Math.max(0, 1 - d * d)) - 0.05, k = region === 5 ? [hex('#b0609c'), hex('#c98ac0'), hex('#8a5a8a')][i % 3] : i % 3 ? lit(turf, 1.18) : look.bright; b.ball(mid + Math.cos(a) * d * (w / 2), y, z + Math.sin(a) * d * 1.62, region === 5 ? 0.19 : 0.13, k, 0.8) }
      const q = { x0: L + 0.12, z0: 1.7, x1: R - 0.12, z1: Z }; block(q, 0, LOW, mix(wall, c.stone, 0.35)); b.box(q.x0 - 0.08, LOW, q.z0, q.x1 - q.x0 + 0.16, 0.14, q.z1 - q.z0 + 0.08, turf); front(Z, q.x0, q.x1); awning(2.05, q.x0, q.x1)
      if (two) for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 1.15); b.box(x - 0.5, LOW + 0.1, 1.6, 1, 0.95, 1.2, wall); b.ridged('barrel', { x0: x - 0.5, z0: 1.3, x1: x + 0.5, z1: 2.8 }, LOW + 1.05, 0.5, roof, wall, true, 0.12); b.window('round', x, LOW + 0.45, 2.8) }
      return { board: over(), wonder: [mid - flip * w * 0.12, rise - 0.15, 1.3], flues: [[mid + flip * w * 0.27, 1.2, rise * 0.72]] }
    },
    /** With a windmill grown out of one end. */
    mill() {
      const tx = mid + flip * (w / 2 - 1.2), z = 1.4, tall = HIGH + 2, hub: V3 = [tx, tall - 0.1, z + 1.15]
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85); b.ridged('gambrel', full, HIGH, 1.6, roof, wall, false, 0.2)
      b.tube([tx, 0, z], [tx, tall, z], 1.15, 0.78, 11, lit(wall, 1.04)); b.tube([tx, HIGH + 1.1, z], [tx, HIGH + 1.2, z], 0.98, 0.96, 11, c.trim); cap(tx, z, tall, 0.95, 1.1); b.tube([tx, tall - 0.1, z + 0.5], hub, 0.1, 0.1, 6, c.trim); b.ball(...hub, 0.13, GOLD)
      for (let i = 0; i < 4; i++) { const a = 0.5 + i * 1.571, u = Math.cos(a), v = Math.sin(a), at = (d: number, s: number, o = 0): V3 => [hub[0] + u * d - v * s, hub[1] + v * d + u * s, hub[2] + o]; b.beam(at(0, 0), at(1.55, 0), 0.045, c.trim); const p = [at(0.35, 0.03, 0.03), at(1.5, 0.03, 0.03), at(1.5, 0.36, 0.03), at(0.35, 0.28, 0.03)] as const; b.quad(p[0], p[1], p[2], p[3], i % 2 ? CREAM : cloth); b.quad(p[3], p[2], p[1], p[0], CREAM) }
      return { board: over(0.32), wonder: [mid - flip * w * 0.28, HIGH + 1.4, 1.5], flues: [[mid - flip * w * 0.4, 1.3, HIGH + 1]] }
    },
    /** In what is left of something very large. */
    ribs() {
      const q = { ...full, x0: L + 0.25, x1: R - 0.25, z0: 0.4 }, top = HIGH + 1.75
      block(q, 0, HIGH); front(Z, q.x0, q.x1); awning(); if (two) upstairs(q.x0, q.x1, Z, 2.85, Math.floor(w / 1.2), 'round'); b.ridged('barrel', q, HIGH, 1.25, roof, wall)
      const n = w + 1, p = (x: number, t: number): V3 => [x, Math.sin(t * Math.PI) ** 0.8 * top, 1.85 + Math.cos(t * Math.PI) * 1.85]
      for (let i = 0; i < n; i++) { const x = L + 0.1 + (i * (R - L - 0.2)) / (n - 1), from = Math.abs(x - mid) < w / 2 - 0.4 ? 3 : 0; for (let k = from; k < 10; k++) b.tube(p(x, k / 10), p(x, (k + 1) / 10), 0.15 - Math.abs(k - 4.5) * 0.008, 0.15 - Math.abs(k - 3.5) * 0.008, 6, lit(BONE, 0.92 + (k % 2) * 0.08)) }
      b.tube([L - 0.1, top - 0.02, 1.85], [R + 0.1, top - 0.02, 1.85], 0.18, 0.18, 7, lit(BONE, 0.95)); for (let x = L; x < R; x += 0.42) b.tube([x, top, 1.85], [x, top + 0.34, 1.78], 0.12, 0.05, 5, BONE)
      return { board: over(0.34), wonder: [mid - flip * w * 0.2, top + 0.1, 1.7], flues: [[mid + flip * w * 0.2, 0.7, HIGH + 0.4]] }
    },
    /** Between the jaws of a dragon, who has stopped minding. */
    skull() {
      const bone = region === 3 ? hex('#ead3b0') : BONE, y = HIGH, z = 1.9
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'arched'); crenels(full, HIGH)
      b.soft(mid, y + 0.85, z - 0.35, w * 0.33, 0.95, 1.25, bone, r); b.soft(mid, y + 0.42, z + 0.75, w * 0.2, 0.5, 1.05, lit(bone, 1.04), r)
      for (const s of [-1, 1]) {
        b.ball(mid + s * w * 0.17, y + 1.05, z + 0.62, 0.34, INK); b.ball(mid + s * w * 0.17, y + 1.05, z + 0.78, 0.22, glow); b.disc(mid + s * w * 0.17, y + 1.05, z + 0.93, 0.13, 0.08, glow, 'glow', 9); b.ball(mid + s * 0.16, y + 0.55, z + 1.72, 0.09, INK)
        const horn: V3[] = [[mid + s * w * 0.25, y + 1.35, z - 0.7], [mid + s * w * 0.4, y + 1.75, z - 0.95], [mid + s * w * 0.46, y + 2.4, z - 0.9], [mid + s * w * 0.42, y + 2.95, z - 0.6]]; horn.slice(1).forEach((e, i) => b.tube(horn[i], e, 0.27 - i * 0.08, 0.19 - i * 0.08, 7, lit(bone, 0.86 - i * 0.1)))
        for (let i = 0; i < 3; i++) b.tube([mid + s * (0.25 + i * 0.22), y + 0.25, z + 1.55 - i * 0.12], [mid + s * (0.25 + i * 0.22), y - 0.08, z + 1.62 - i * 0.12], 0.09, 0, 5, CREAM)
      }
      return { board: over(0.34), fan: { x: mid, y: y + 1.95, z: z + 0.1 }, wonder: [mid, y + 1.5, 0.9], flues: [[mid + flip * (w / 2 - 0.4), 0.7, HIGH]] }
    },
    /** A few poles, a good deal of cloth. */
    tents() {
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'round')
      const tent = (x: number, z: number, y: number, rad: number, rise: number, k: RGB) => { const n = 14; for (let i = 0; i < n; i++) { const p = (j: number, s: number, up: number): V3 => { const a = (j / n) * Math.PI * 2; return [x + Math.cos(a) * rad * s, y + rise * up, z + Math.sin(a) * rad * s] }, o = i % 2 ? CREAM : k; for (const [s0, u0, s1, u1] of [[1.12, 0, 0.66, 0.2], [0.66, 0.2, 0.3, 0.56], [0.3, 0.56, 0.02, 1]]) b.quad(p(i + 1, s0, u0), p(i, s0, u0), p(i, s1, u1), p(i + 1, s1, u1), o); b.quad(p(i + 1, 1.12, -0.09), p(i, 1.12, -0.09), p(i, 1.12, 0), p(i + 1, 1.12, 0), lit(k, 0.85)) } flag(x, y + rise - 0.05, z, 0.6, k) }
      for (const s of [-1, 1]) tent(mid + s * (w / 2 - 1.05), 1.35, HIGH + 0.08, 1.08, 1.75, s === flip ? cloth : roof); tent(mid, 1.95, HIGH + 0.1, 1.4, 2.35, s0(roof)); b.box(L, HIGH, B, R - L, 0.1, Z - B, c.trim)
      return { board: over(0.34), wonder: [mid + 0.05, HIGH + 1.9, 1.3], flues: [] }
    },
    /** A boiler on its side, on a wall of brick, with three stacks. */
    boiler() {
      const y = HIGH + 0.95, rad = 1.3, z = 1.7
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'round'); b.box(L - 0.05, HIGH, B, R - L + 0.1, 0.14, Z - B + 0.05, c.trim)
      b.tube([L + 0.1, y, z], [R - 0.1, y, z], rad, rad, 16, roof); for (const x of [L + 0.02, R - 0.1]) { b.tube([x, y, z], [x + 0.08, y, z], rad + 0.07, rad + 0.07, 16, lit(roof, 0.8)) } for (let i = 1; i < 4; i++) { const x = L + (i / 4) * (R - L); b.tube([x - 0.06, y, z], [x + 0.06, y, z], rad + 0.05, rad + 0.05, 16, c.spire) }
      for (let i = 0; i < 3; i++) { const x = mid + (i - 1) * w * 0.29, h = y + rad + 0.55 + (i === 1 ? 0.6 : 0.15); b.tube([x, y + rad - 0.25, z - 0.4], [x, h, z - 0.4], 0.2, 0.17, 9, lit(IRON, 1.15)); b.tube([x, h, z - 0.4], [x, h + 0.14, z - 0.4], 0.27, 0.27, 9, c.spire); smoke.push([x, h + 0.25, z - 0.4]) }
      for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 0.8); b.disc(x, y + 0.1, z + rad - 0.05, 0.36, 0.12, c.spire, 'plain', 12); b.disc(x, y + 0.1, z + rad + 0.05, 0.28, 0.04, glow, 'glow', 12); b.beam([x, y + 0.1, z + rad + 0.12], [x + 0.14 * s, y + 0.26, z + rad + 0.12], 0.02, hex('#c8301f')) }
      return { board: over(0.34), wonder: [mid - flip * w * 0.2, y + rad - 0.1, 1.9], flues: [] }
    },
    /** A mill with a roof like a saw, and a great wheel in its wall. */
    sawtooth() {
      const n = w > 5 ? 3 : 2, s = (R - L) / n
      block(full, 0, HIGH + 0.3); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 0.95), 'wide'); b.box(L - 0.05, HIGH + 0.25, B, R - L + 0.1, 0.12, Z - B + 0.06, c.trim)
      for (let i = 0; i < n; i++) { const x0 = L + i * s, x1 = x0 + s, y = HIGH + 0.36, t = 1.2, [lo, hi] = flip > 0 ? [x0, x1] : [x1, x0]; const q: [V3, V3, V3, V3] = [[lo, y, Z + 0.05], [hi, y + t, Z + 0.05], [hi, y + t, B], [lo, y, B]]; b.quad(...q, roof, 'roof'); b.quad(q[3], q[2], q[1], q[0], roof, 'roof'); for (const z of [Z, B]) { const p: [V3, V3, V3] = [[lo, y, z], [hi, y, z], [hi, y + t, z]]; b.tri(...p, wall, 'brick'); b.tri(p[2], p[1], p[0], wall, 'brick') } const g: [V3, V3, V3, V3] = [[hi, y + 0.1, Z - 0.1], [hi, y + 0.1, B + 0.1], [hi, y + t - 0.1, B + 0.1], [hi, y + t - 0.1, Z - 0.1]].map(p => [p[0] + flip * 0.01, p[1], p[2]] as V3) as [V3, V3, V3, V3]; if (flip > 0) b.quad(...g, glow, 'glow'); else b.quad(g[3], g[2], g[1], g[0], glow, 'glow') }
      const x = mid - flip * (w / 2 - 0.6); b.box(x - 0.36, 0, 0.3, 0.72, HIGH + 2.5, 0.72, lit(wall, 0.92), 'brick'); b.box(x - 0.44, HIGH + 2.4, 0.22, 0.88, 0.16, 0.88, c.trim); smoke.push([x, HIGH + 2.75, 0.65])
      return { board: over(0.32), wonder: [mid + flip * w * 0.12, HIGH + 1.2, 1.3], flues: [] }
    },
    /** A hall for trains, or for boats, with glass in the great arch of its front. */
    station() {
      const rise = Math.min(2.3, w * 0.4), y = HIGH
      block(full, 0, HIGH); front(); awning(); if (two) upstairs(L, R, Z, 2.85, Math.floor(w / 1.1), 'arched'); b.ridged('barrel', full, y, rise, roof, wall, true, 0.18)
      const arc = (a: number, k: number, z: number): V3 => [mid + Math.cos(a) * (w / 2 - 0.15) * k, y + Math.sin(a) * rise * k, z], n = 14
      for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI, e = ((i + 1) / n) * Math.PI; b.tri([mid, y, Z + 0.02], arc(a, 0.8, Z + 0.02), arc(e, 0.8, Z + 0.02), glow, 'glow'); b.quad(arc(a, 0.8, Z + 0.04), arc(a, 0.93, Z + 0.04), arc(e, 0.93, Z + 0.04), arc(e, 0.8, Z + 0.04), c.trim); b.beam(arc(a, 1.02, Z + 0.1), arc(e, 1.02, Z + 0.1), 0.06, c.spire) }
      for (let i = 1; i < 7; i++) b.beam([mid, y, Z + 0.05], arc((i / 7) * Math.PI, 0.82, Z + 0.05), 0.025, c.trim); b.box(L, y - 0.03, Z, R - L, 0.1, 0.1, c.trim)
      for (const s of [-1, 1]) { const x = mid + s * (w / 2 - 0.28); b.box(x - 0.24, HIGH, Z - 0.42, 0.48, 0.75, 0.48, wall, skin); b.hipped(region === 1 ? 'cone' : 'dome', { x0: x - 0.24, z0: Z - 0.42, x1: x + 0.24, z1: Z + 0.06 }, HIGH + 0.75, 0.5, c.spire, 0.08) }
      return { board: over(0.62), wonder: [mid - flip * w * 0.2, y + rise - 0.25, 1.2], flues: [[mid + flip * w * 0.26, 0.9, y + rise * 0.7]] }
    },
    /** The largest vending machine anybody has heard of. One goes in at the slot. */
    machine() {
      const h = LOW + (two ? 2 : 1.55), body = mix(cloth, wall, 0.25), q = { ...full, z0: 0.6 }
      b.box(q.x0, 0, q.z0, w - 0.3, h, q.z1 - q.z0, body); b.box(q.x0 - 0.05, 0, q.z0 - 0.05, w - 0.2, 0.22, q.z1 - q.z0 + 0.1, IRON); for (const y of [LOW - 0.12, h - 0.1]) b.box(q.x0 - 0.05, y, q.z0 - 0.05, w - 0.2, 0.12, q.z1 - q.z0 + 0.12, c.trim); for (const x of [L - 0.03, R - 0.11]) b.box(x, 0, Z - 0.08, 0.14, h, 0.14, lit(wall, 1.05))
      front(); awning()
      // Behind the glass, cards in rows, each with its number; and beside it the keys and the slot.
      const g0 = flip > 0 ? L + 0.25 : L + 1.35, g1 = flip > 0 ? R - 1.35 : R - 0.25, y0 = LOW + 0.1, y1 = h - 0.25, rows = Math.max(1, Math.floor((y1 - y0) / 0.46)), n = Math.floor((g1 - g0) / 0.34)
      b.box(g0 - 0.08, y0 - 0.08, Z, g1 - g0 + 0.16, y1 - y0 + 0.16, 0.06, c.trim); b.box(g0, y0, Z + 0.03, g1 - g0, y1 - y0, 0.05, glow, 'glow')
      for (let j = 0; j < rows; j++) for (let i = 0; i < n; i++) { const x = g0 + ((i + 0.5) / n) * (g1 - g0), y = y0 + (j / rows) * (y1 - y0) + 0.09, k = CARDS[Math.floor(r() * 6)]; b.box(x - 0.115, y, Z + 0.08, 0.23, 0.32, 0.03, INK); b.box(x - 0.09, y + 0.025, Z + 0.11, 0.18, 0.27, 0.012, k); b.box(x - 0.065, y + 0.13, Z + 0.122, 0.13, 0.12, 0.01, CARDS[Math.floor(r() * 6)]) }
      const kx = flip > 0 ? R - 0.72 : L + 0.72; b.box(kx - 0.36, y0, Z, 0.72, y1 - y0, 0.08, IRON); b.box(kx - 0.27, y1 - 0.36, Z + 0.08, 0.54, 0.24, 0.02, hex('#8affc0'), 'glow'); for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) b.box(kx - 0.25 + i * 0.19, y1 - 0.58 - j * 0.17, Z + 0.08, 0.13, 0.12, 0.05, j === 2 && i === 2 ? hex('#d64a3c') : CREAM)
      return { board: flat(h - 0.12, Z + 0.1), wonder: [mid - flip * w * 0.22, h, 1.4], flues: [[mid + flip * w * 0.33, 1, h - 0.2]] }
    },
    /** A box for a deck, with the lid open and the cards standing out of it. */
    deckbox() {
      const h = HIGH + 0.35, side = mix(cloth, INK, 0.12), q = { ...full, z0: 1 }
      b.box(q.x0, 0, q.z0, w - 0.3, h, Z - 1, side); for (const y of [0, LOW - 0.1, h - 0.1]) b.box(q.x0 - 0.05, y, q.z0 - 0.05, w - 0.2, y ? 0.12 : 0.2, Z - 0.9, y ? GOLD : IRON); for (const x of [L - 0.04, R - 0.12]) b.box(x, 0, Z - 0.1, 0.16, h, 0.15, GOLD)
      front(); awning(); if (two) upstairs(L, R, Z, 2.6, Math.floor(w / 1.1), 'round')
      for (let i = 0; i < 5; i++) { const z = 1.25 + i * 0.36, k = CARDS[(i + nth) % 6], up = h + 1.75 - i * 0.26 + (i % 2) * 0.1, m = 0.4 + (i % 2) * 0.12; b.box(L + m, h - 0.2, z, w - 0.3 - m * 2, up - h + 0.2, 0.12, INK); b.box(L + m + 0.09, h - 0.2, z + 0.12, w - 0.48 - m * 2, up - h + 0.11, 0.02, k); b.box(L + m + 0.24, up - 0.42, z + 0.135, w - 0.78 - m * 2, 0.2, 0.02, lit(k, 0.82)) }
      b.moved(() => { b.box(L, 0, -0.08, w - 0.3, 1.5, 0.1, side); b.box(L + 0.12, 0.12, 0.02, w - 0.54, 1.26, 0.02, lit(side, 0.75)); b.disc(mid, 0.8, 0.03, 0.36, 0.04, GOLD, 'plain', 12) }, ([x, y, z]) => [x, h - 0.1 + y * 0.94 - z * 0.3, 0.95 + z - y * 0.36])
      return { board: over(0.34), wonder: [mid - flip * w * 0.2, h + 1.6, 1.4], flues: [] }
    },
  }
  function s0(o: RGB) { return lit(o, 1.1) }

  const outline = outlineOf(region, nth), at = make[outline](), { board } = at
  for (const [x, z, from] of at.flues) chimney(x, z, from, from + 1.45)

  // The board with the name, with a lamp to either side of it; and over it what every card shop has.
  const hung = hangSign(b, painted, board.x ?? mid, board.y, board.z, board.w, board.h), half = hung.w / 2, bx = board.x ?? mid
  for (const s of [-1, 1]) { const x = bx + s * half * 0.62, y = board.y + hung.h; b.beam([x, y - 0.1, board.z - 0.08], [x, y + 0.13, board.z + 0.02], 0.02, IRON); b.beam([x, y + 0.13, board.z + 0.02], [x, y + 0.12, board.z + 0.03], 0.02, IRON); b.tube([x, y + 0.13, board.z + 0.03], [x, y + 0.03, board.z + 0.04], 0.03, 0.07, 7, IRON); b.box(x - 0.045, y + 0.0, board.z - 0.0, 0.09, 0.04, 0.09, hex('#ffe9a8'), 'glow') }
  const fan = at.fan ?? { x: bx, y: board.y + hung.h + 0.46, z: board.z - 0.2 }, wrist = fan.y
  b.tube([fan.x, wrist - (at.fan ? 0.75 : 0.5), fan.z - 0.12], [fan.x, wrist - 0.3, fan.z], 0.3, 0.26, 8, c.trim); cardFan(b, region, fan.x, wrist, fan.z, [0.9, 0.95, 0.95, 1.05][splendor], [3, 5, 5, 7][splendor])

  // What there is before the front: a crate of cards at so much apiece on one side and a bench on the other, clear of the door and of the draft's board.
  const crate = (x: number) => { b.box(x - 0.34, 0.02, Z + 0.1, 0.68, 0.36, 0.36, lit(WOOD, 1.1)); for (const y of [0.1, 0.24]) b.box(x - 0.35, y, Z + 0.45, 0.7, 0.05, 0.02, lit(WOOD, 0.7)); for (let i = 0; i < 9; i++) b.box(x - 0.3 + i * 0.067, 0.3, Z + 0.15, 0.045, 0.2 + (i % 3) * 0.02, 0.26, CARDS[(i * 7 + nth) % 6]) }
  const bench = (x: number) => { b.box(x - 0.42, 0.3, Z + 0.12, 0.84, 0.06, 0.3, WOOD); b.box(x - 0.42, 0.4, Z + 0.08, 0.84, 0.3, 0.05, lit(WOOD, 1.15)); for (const u of [-0.36, 0.28]) b.box(x + u, 0, Z + 0.14, 0.08, 0.3, 0.26, lit(WOOD, 0.7)); b.box(x - 0.2, 0.36, Z + 0.2, 0.16, 0.02, 0.2, CARDS[nth % 6]); b.box(x + 0.02, 0.36, Z + 0.22, 0.16, 0.02, 0.2, CARDS[(nth + 2) % 6]) }
  if (outline !== 'arcade') { crate(flip > 0 ? L + 0.45 : R - 0.45); if (w > 5) bench(flip > 0 ? R - 0.55 : L + 0.55) }
  // Little flags on a string from the board to the corners, for all but the plainest.
  if (splendor) for (const s of [-1, 1]) { const a: V3 = [bx + s * half * 0.9, board.y + hung.h - 0.05, board.z - 0.2], e: V3 = [mid + s * (w / 2 + 0.1), Math.max(LOW + 0.5, HIGH - 0.1), board.z - 0.1], n = half > w / 2 - 0.7 ? 3 : 6, q = (t: number): V3 => [a[0] + (e[0] - a[0]) * t, a[1] + (e[1] - a[1]) * t - Math.sin(t * Math.PI) * 0.28, a[2] + (e[2] - a[2]) * t]; for (let i = 0; i < n; i++) { const u = q(i / n), v = q((i + 1) / n), o = CARDS[(i + (s > 0 ? 0 : 3)) % 6]; b.beam(u, v, 0.01, INK); b.tri([u[0], u[1], u[2]], [(u[0] + v[0]) / 2, (u[1] + v[1]) / 2 - 0.22, (u[2] + v[2]) / 2], [v[0], v[1], v[2]], o); b.tri([v[0], v[1], v[2]], [(u[0] + v[0]) / 2, (u[1] + v[1]) / 2 - 0.22, (u[2] + v[2]) / 2], [u[0], u[1], u[2]], o) } }
  if (splendor === 3) WONDERS[region](b, ...at.wonder, flip, smoke)
  return { model: b, smoke }
}
