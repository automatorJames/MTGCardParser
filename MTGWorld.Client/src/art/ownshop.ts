import type { OwnShop } from '../world/ownshop/types.ts'
import { EMBLEM_ART, PAINTS, PAPERS } from '../world/ownshop/look.ts'
import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { hex, lit, mix, Pixels, type RGB } from './pixels.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, letters, long, row } from './stores/kit.ts'
import { LETTERS } from './swag/kit.ts'

// What stands in the player's own shop, and the sign outside it. What there is of it changes with the shop (render/insides/ownshop.ts).

const WOOD = hex('#8a5c3a'), DARK = hex('#553824'), PALE = hex('#b98a58'), IRON = hex('#4a4650'), CLOTH = hex('#7a3f52'), WICKER = hex('#b88a4e')

export function emblemPixels(n: number, c: RGB = hex('#ffe6a8')): Pixels {
  const p = new Pixels(8, 8)
  EMBLEM_ART[n].split('/').forEach((line, y) => [...line].forEach((b, x) => { if (b === '#') p.rect(x, y, 1, 1, c) }))
  return p
}

/** A strip of wallpaper to be laid side by side, 32 pixels square. */
export function paperPixels(n: number): Pixels {
  const { ground, ink, figure } = PAPERS[n], p = new Pixels(32, 32), g = hex(ground), i = hex(ink), dot = (x: number, y: number, w: number, h: number, c: RGB) => p.rect(x, y, w, h, c)
  dot(0, 0, 32, 32, g)
  const twice = (put: (x: number, y: number, second: boolean) => void) => { put(3, 3, false); put(19, 19, true) }
  if (figure === 'plain') for (let y = 0; y < 32; y += 4) for (let x = (y / 4) % 2 ? 2 : 0; x < 32; x += 8) dot(x, y, 2, 1, i)
  if (figure === 'stripe') for (let x = 0; x < 32; x += 8) { dot(x, 0, 3, 32, i); for (let y = 2; y < 32; y += 8) { dot(x + 4, y, 3, 2, i); dot(x + 5, y + 2, 1, 3, i) } }
  if (figure === 'sheep') twice((x, y) => { dot(x, y + 2, 8, 5, i); dot(x + 1, y + 1, 6, 7, i); dot(x + 7, y + 2, 3, 3, hex('#3a3a44')); for (const u of [1, 5]) dot(x + u, y + 8, 1, 2, hex('#3a3a44')) })
  if (figure === 'mana') { const c = ['#f6efb0', '#5a94c8', '#4a4048', '#c85a42', '#5a9a5c'].map(hex); for (let k = 0; k < 8; k++) { const x = (k % 4) * 8 + (k > 3 ? 4 : 0), y = k > 3 ? 20 : 4; dot(x + 1, y, 3, 5, c[k % 5]); dot(x, y + 1, 5, 3, c[k % 5]) } }
  if (figure === 'moth') twice((x, y) => { dot(x, y + 1, 4, 4, i); dot(x + 6, y + 1, 4, 4, i); dot(x + 1, y + 5, 3, 2, i); dot(x + 6, y + 5, 3, 2, i); dot(x + 4, y + 1, 2, 7, mix(i, INK, 0.5)); dot(x + 1, y + 2, 1, 1, g); dot(x + 8, y + 2, 1, 1, g) })
  if (figure === 'stars') { const r = rng(9); for (let k = 0; k < 11; k++) { const x = 2 + Math.floor(r() * 27), y = 2 + Math.floor(r() * 27); dot(x, y, 1, 1, i); if (k < 4) { dot(x - 1, y, 3, 1, i); dot(x, y - 1, 1, 3, i) } } }
  return p
}

/** The counter, seen from in front: drawers on the player's side, panels on the customers', and the honesty box with its slot. */
export function counterModel(shop: OwnShop): Model {
  const m = new Model(), w = 2.8, paint = hex(PAINTS[shop.paint])
  m.box(-w / 2, 0, -0.4, w, 0.72, 0.8, WOOD); m.box(-w / 2 - 0.07, 0.72, -0.48, w + 0.14, 0.08, 0.98, PALE)
  for (let i = 0; i < 4; i++) { const x = -w / 2 + 0.1 + i * 0.68; m.box(x, 0.12, 0.4, 0.56, 0.48, 0.03, paint); m.box(x + 0.06, 0.18, 0.43, 0.44, 0.36, 0.012, lit(paint, 1.12)) }
  m.box(-w / 2, 0, -0.42, w, 0.08, 0.86, DARK)
  // The box, with a slot, and a coin on it that nobody has ever taken.
  m.box(0.86, 0.8, -0.2, 0.36, 0.26, 0.28, CLOTH); m.box(0.84, 1.06, -0.22, 0.4, 0.04, 0.32, lit(CLOTH, 0.8)); m.box(0.96, 1.1, -0.08, 0.16, 0.008, 0.035, INK); m.box(0.9, 0.86, 0.08, 0.28, 0.13, 0.01, CREAM)
  if (shop.till) for (let i = 0; i < Math.min(5, 1 + Math.floor(Math.log10(shop.till) * 2)); i++) m.tube([1.3, 0.8 + i * 0.022, 0.02], [1.3, 0.82 + i * 0.022, 0.02], 0.055, 0.055, 9, GOLD)
  m.tube([-1.22, 0.8, -0.24], [-1.22, 0.84, -0.24], 0.1, 0.1, 10, GOLD); m.blob(-1.22, 0.86, -0.24, 0.075, 0.06, 0.075, GOLD, () => 0.5, 0)
  return m
}

/** A card standing on a shelf, leaning back a little: the frame in its color, a picture of no two alike, and its text. */
function stood(m: Model, x: number, y: number, z: number, c: RGB, n: number) {
  const w = 0.29, h = 0.41, r = rng(n), sky = mix(c, hex('#1d1a2c'), 0.25 + r() * 0.35), land = mix(hex(PAINTS[Math.floor(r() * PAINTS.length)]), c, 0.35)
  const face = (u0: number, v0: number, u1: number, v1: number, o: number, f: RGB) => { const at = (u: number, v: number): [number, number, number] => [x + u * w, y + v * h, z - v * h * 0.18 + o]; m.quad(at(u0, v0), at(u1, v0), at(u1, v1), at(u0, v1), f) }
  face(-0.5, 0, 0.5, 1, 0, INK); face(-0.43, 0.05, 0.43, 0.95, 0.004, c); face(-0.35, 0.44, 0.35, 0.82, 0.008, sky); face(-0.35, 0.44, 0.35, 0.5 + r() * 0.14, 0.01, land); face(-0.1 - r() * 0.12, 0.48, 0.04 + r() * 0.16, 0.6 + r() * 0.16, 0.012, lit(land, 1.45)); face(-0.35, 0.1, 0.35, 0.38, 0.008, mix(c, CREAM, 0.7))
}

/** One shelf unit on the wall behind, 2.7 wide, with four cards on each of its three boards and a tag under each. */
export function caseModel(shop: OwnShop, nth: number): Model {
  const m = new Model(), w = 2.7, high = 1.66, paint = hex(PAINTS[shop.paint])
  m.box(-w / 2, 0, -0.3, w, high, 0.05, DARK)
  for (const x of [-w / 2, w / 2 - 0.07]) m.box(x, 0, -0.3, 0.07, high, 0.5, WOOD)
  m.box(-w / 2 - 0.05, high, -0.33, w + 0.1, 0.07, 0.57, paint)
  for (let k = 0; k < 3; k++) {
    const y = 1.17 - k * 0.52
    m.box(-w / 2 + 0.05, y - 0.05, -0.28, w - 0.1, 0.05, 0.47, PALE); m.box(-w / 2 + 0.05, y - 0.13, 0.17, w - 0.1, 0.09, 0.03, WOOD)
    for (let i = 0; i < 4; i++) {
      const ware = shop.shelf[nth * 12 + k * 4 + i], x = -w / 2 + 0.38 + i * 0.65
      if (!ware) continue
      stood(m, x, y, 0.02, ware.color === 6 ? GOLD : FRAMES[ware.color], ware.copy)
      if (ware.days >= 4) m.box(x - 0.15, y + 0.4, -0.04, 0.3, 0.012, 0.03, hex('#b8b0a4'))
      m.box(x - 0.13, y - 0.125, 0.2, 0.26, 0.085, 0.012, ware.price > 99 ? GOLD : CREAM)
      const text = String(ware.price), one = Math.min(0.012, 0.22 / (text.length * 4))
      letters(m, text, x - long(text, one) / 2, y - 0.125 + (0.085 - one * 5) / 2, 0.214, one, INK)
    }
  }
  return m
}
/** Where a shelf might go: two crates and a chalk line. */
export function cratesModel(): Model {
  const m = new Model()
  const crate = (x: number, y: number, z: number, k: number) => { const d = k * 0.8; m.box(x, y, z, k, d, d, DARK); for (let i = 0; i < 4; i++) { m.box(x + 0.01, y + i * d * 0.25 + 0.01, z + d, k - 0.02, d * 0.21, 0.015, PALE); m.box(x + 0.01, y + d, z + i * d * 0.25 + 0.01, k - 0.02, 0.012, d * 0.21, lit(PALE, 1.08)) } for (const u of [0, 0.88]) m.box(x + u * k, y, z + d + 0.015, k * 0.12, d, 0.015, WOOD) }
  crate(-0.85, 0, -0.28, 0.66); crate(0.05, 0, -0.22, 0.6); crate(-0.5, 0.53, -0.25, 0.5)
  for (const [x, y, w, h] of [[-1.2, 0.9, 0.02, 0.8], [1.18, 0.1, 0.02, 1.6], [-1.2, 1.7, 2.4, 0.02]]) m.box(x, y, -0.3, w, h, 0.004, CREAM)
  return m
}

/** Norbert: a pole, four hooks, three feet, a hat, a scarf, and an air of quiet competence. */
export function norbertModel(): Model {
  const m = new Model(), r = () => 0.5
  for (let i = 0; i < 3; i++) { const a = i * 2.09 + 0.5; m.tube([0, 0.16, 0], [Math.cos(a) * 0.3, 0.02, Math.sin(a) * 0.3], 0.035, 0.03, 6, WOOD) }
  m.tube([0, 0.1, 0], [0, 1.62, 0], 0.045, 0.035, 8, WOOD); m.blob(0, 1.66, 0, 0.07, 0.07, 0.07, PALE, r, 0)
  for (let i = 0; i < 4; i++) { const a = i * 1.57 + 0.6, x = Math.cos(a), z = Math.sin(a); m.tube([0, 1.32, 0], [x * 0.22, 1.36, z * 0.22], 0.022, 0.02, 5, PALE); m.tube([x * 0.22, 1.36, z * 0.22], [x * 0.26, 1.47, z * 0.26], 0.02, 0.024, 5, PALE) }
  // A bowler on top, and a hat on one hook.
  m.tube([0, 1.68, 0], [0, 1.7, 0], 0.22, 0.22, 14, INK); m.tube([0, 1.7, 0], [0, 1.86, 0], 0.14, 0.12, 12, INK); m.box(-0.145, 1.71, 0.02, 0.29, 0.035, 0.13, CLOTH)
  m.blob(0.27, 1.45, 0.16, 0.13, 0.08, 0.12, hex('#b8863a'), r, 0)
  // The scarf.
  m.tube([0, 1.16, 0], [0, 1.28, 0], 0.085, 0.085, 10, hex('#b2443a')); m.box(-0.11, 0.72, 0.05, 0.09, 0.5, 0.035, hex('#b2443a')); m.box(0.0, 0.84, 0.07, 0.09, 0.4, 0.035, hex('#c85a4a')); m.box(-0.11, 0.8, 0.088, 0.09, 0.06, 0.004, CREAM)
  return m
}

export function windowModel(locked: boolean): Model {
  const m = new Model(), w = 1.3
  m.box(-w / 2, 0.85, -0.18, w, 1.2, 0.08, DARK)
  for (const [x, y] of [[-0.58, 0.93], [0.03, 0.93], [-0.58, 1.5], [0.03, 1.5]]) m.box(x, y, -0.1, 0.55, 0.5, 0.012, hex('#9fc4e0'), 'glow')
  m.box(-w / 2 - 0.08, 0.78, -0.16, w + 0.16, 0.07, 0.26, PALE)
  for (const s of [-1, 1]) m.box(s * 0.62 - 0.11, 0.86, -0.08, 0.22, 1.2, 0.05, hex('#c98a5a'))
  m.box(-0.75, 2.02, -0.1, 1.5, 0.06, 0.08, WOOD)
  if (locked) { m.box(-0.2, 1.24, -0.06, 0.4, 0.36, 0.13, GOLD); m.box(-0.035, 1.34, 0.075, 0.07, 0.13, 0.01, INK); for (const x of [-0.13, 0.13]) m.tube([x, 1.6, 0], [x, 1.78, 0], 0.032, 0.032, 6, IRON); m.tube([-0.13, 1.78, 0], [0.13, 1.78, 0], 0.032, 0.032, 6, IRON) }
  // Under it, a chest of drawers with last year's calendar on it.
  m.box(-0.75, 0, -0.15, 1.5, 0.62, 0.42, WOOD); for (let i = 0; i < 2; i++) for (const x of [-0.7, 0.03]) { m.box(x, 0.06 + i * 0.28, 0.27, 0.66, 0.24, 0.02, PALE); m.box(x + 0.29, 0.16 + i * 0.28, 0.29, 0.08, 0.04, 0.02, GOLD) }
  row(m, -0.62, 0.62, -0.08, 1.2, rng(4), undefined, 0.22, 0.17)
  return m
}

export function basketModel(dog: boolean): Model {
  const m = new Model(), r = rng(3)
  for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI * 2, b = ((i + 1) / 12) * Math.PI * 2; for (const [y, k] of [[0.05, 0.38], [0.15, 0.41], [0.24, 0.42]]) if (y < 0.2 || Math.sin(a) < 0.6) m.tube([Math.cos(a) * k, y, Math.sin(a) * k * 0.8], [Math.cos(b) * k, y, Math.sin(b) * k * 0.8], 0.055, 0.055, 5, lit(WICKER, 0.86 + (i % 2) * 0.2)) }
  disc(m, 0, 0.1, 0, 0.36, CLOTH, undefined, 14, 0.29)
  if (!dog) return m
  // Asleep, nose on paws.
  const coat = hex('#c98f56'), dark = hex('#6a4530')
  m.soft(-0.06, 0.24, -0.04, 0.26, 0.15, 0.17, coat, r); m.soft(0.2, 0.25, 0.1, 0.13, 0.11, 0.11, lit(coat, 1.1), r); m.soft(0.31, 0.21, 0.16, 0.07, 0.055, 0.06, CREAM, r); m.box(0.355, 0.225, 0.17, 0.035, 0.03, 0.04, INK)
  m.soft(0.13, 0.35, 0.14, 0.045, 0.11, 0.035, dark, r); m.soft(0.2, 0.25, 0.01, 0.045, 0.09, 0.03, dark, r); m.soft(0.24, 0.14, 0.24, 0.12, 0.04, 0.05, CREAM, r); m.soft(-0.28, 0.24, 0.12, 0.13, 0.05, 0.05, dark, r); m.box(0.245, 0.27, 0.205, 0.05, 0.012, 0.01, INK)
  return m
}

/** The cushion for something large; and the something, curled up on it, with its tail over its nose. */
export function cushionModel(): Model {
  const m = new Model(), r = rng(8)
  m.soft(0, 0.1, 0, 0.92, 0.15, 0.44, CLOTH, r); for (const [x, z] of [[-0.86, -0.36], [0.86, -0.36], [-0.86, 0.38], [0.86, 0.38]]) m.blob(x, 0.1, z, 0.07, 0.07, 0.07, GOLD, r, 0)
  return m
}
export function dragonModel(): Model {
  const m = new Model(), r = rng(5), hide = hex('#4f8a5a'), belly = hex('#c8c07a'), back = hex('#356846')
  m.soft(-0.2, 0.42, -0.06, 0.52, 0.31, 0.34, hide, r); m.soft(-0.62, 0.32, 0.06, 0.26, 0.2, 0.24, hide, r)
  // The neck comes round to the front, and the head lies on it.
  m.tube([0.2, 0.42, -0.02], [0.56, 0.3, 0.1], 0.17, 0.13, 8, hide); m.soft(0.66, 0.27, 0.2, 0.2, 0.13, 0.15, lit(hide, 1.08), r); m.soft(0.52, 0.22, 0.34, 0.18, 0.085, 0.1, lit(hide, 1.12), r); m.box(0.4, 0.2, 0.4, 0.2, 0.012, 0.045, belly)
  for (const x of [0.41, 0.48]) m.box(x, 0.265, 0.425, 0.025, 0.025, 0.02, INK)
  m.box(0.6, 0.3, 0.345, 0.09, 0.014, 0.01, INK)
  for (const z of [0.1, 0.27]) m.tube([0.74, 0.36, z], [0.86, 0.5, z - 0.06], 0.035, 0.008, 6, CREAM)
  m.tube([-0.74, 0.22, 0.14], [-0.3, 0.14, 0.42], 0.11, 0.08, 7, hide); m.tube([-0.3, 0.14, 0.42], [0.2, 0.13, 0.45], 0.08, 0.035, 7, hide); m.spire(0.18, 0.08, 0.38, 0.14, 0.12, 0.12, back)
  // Folded wings, and a row of spines.
  for (const [x, z, k] of [[-0.34, 0.2, 1], [-0.2, -0.28, 0.9]]) { m.tri([x - 0.32 * k, 0.4, z], [x + 0.36 * k, 0.46, z + 0.05], [x - 0.02, 0.86 * k, z - 0.04], back); m.tri([x + 0.36 * k, 0.46, z + 0.05], [x - 0.32 * k, 0.4, z], [x - 0.02, 0.86 * k, z - 0.04], back) }
  for (let i = 0; i < 5; i++) m.spire(-0.58 + i * 0.19, 0.6 + Math.sin(((i + 0.6) / 5) * 3) * 0.1, -0.1, 0.09, 0.07, 0.13, belly)
  return m
}

export function binModel(): Model {
  const m = new Model(), r = rng(12)
  for (const x of [-0.75, 0.67]) for (const z of [-0.3, 0.24]) m.box(x, 0, z, 0.08, 0.4, 0.08, DARK)
  m.box(-0.8, 0.4, -0.36, 1.6, 0.06, 0.72, WOOD); for (const [x, z, w, d] of [[-0.8, -0.36, 1.6, 0.05], [-0.8, 0.31, 1.6, 0.05], [-0.8, -0.36, 0.05, 0.72], [0.75, -0.36, 0.05, 0.72]]) m.box(x, 0.46, z, w, 0.15, d, PALE)
  for (let i = 0; i < 26; i++) card(m, -0.62 + r() * 1.24, 0.5 + i * 0.004, -0.2 + r() * 0.4, r() < 0.55 ? FRAMES[4] : r() < 0.4 ? null : FRAMES[Math.floor(r() * 6)], r() < 0.5, 1.15)
  m.soft(0.34, 0.63, 0.06, 0.12, 0.05, 0.08, hex('#5a78a8'), r); for (let i = 0; i < 3; i++) m.soft(0.46, 0.63, 0.0 + i * 0.05, 0.05, 0.025, 0.02, hex('#5a78a8'), r)
  return m
}

/** The frame a trophy hangs in, 0.62 wide, facing south; its picture goes in front of it. */
export function frameModel(): Model { const m = new Model(); m.box(-0.36, -0.36, 0, 0.72, 0.72, 0.03, GOLD); m.box(-0.31, -0.31, 0.03, 0.62, 0.62, 0.01, hex('#2f2a3a')); return m }

/** What can be written of a name in the small letters there are, in as few lines as it fits on. */
export function signLines(name: string, most = 13): string[] {
  const words = [...name.toUpperCase().replaceAll('\u2019', "'")].filter(c => c === ' ' || LETTERS[c]).join('').split(' ').filter(Boolean), lines: string[] = []
  for (const w of words) { const last = lines[lines.length - 1]; if (last !== undefined && last.length + w.length < most) lines[lines.length - 1] = `${last} ${w}`; else lines.push(w.slice(0, 2 * most)) }
  return lines.slice(0, 3)
}
const run = (s: string, k: number) => s.split(' ').reduce((n, w) => n + long(w, k) + k * 3, -k * 3)
const put = (m: Model, s: string, x: number, y: number, z: number, k: number, c: RGB) => { for (const w of s.split(' ')) { letters(m, w, x, y, z, k, c); x += long(w, k) + k * 3 } }
/** The board over the door of the player's shop, by the middle of its foot; it is as wide as it may be and no more. */
export function boardModel(shop: Pick<OwnShop, 'name' | 'emblem' | 'paint'>): Model {
  const m = new Model(), lines = signLines(shop.name), paint = hex(PAINTS[shop.paint]), gold = hex('#ffe6a8'), wide = 2.7, room = wide - 0.75
  const k = Math.min(0.055, ...lines.map(l => room / (run(l, 1) || 1))), high = Math.max(0.62, lines.length * k * 7 + 0.18)
  m.box(-wide / 2 - 0.05, -0.05, 0, wide + 0.1, high + 0.1, 0.06, GOLD); m.box(-wide / 2, 0, 0.05, wide, high, 0.04, paint)
  const e = 0.055
  EMBLEM_ART[shop.emblem].split('/').forEach((line, y) => [...line].forEach((b, x) => { if (b === '#') m.box(-wide / 2 + 0.1 + x * e, high / 2 + (3 - y) * e, 0.09, e, e, 0.012, gold) }))
  lines.forEach((l, i) => put(m, l, 0.3 - run(l, k) / 2, high / 2 + (lines.length / 2 - i - 1) * k * 7 + k, 0.094, k, gold))
  return m
}
/** A post with a board on it: for sale. */
export function forSaleModel(): Model {
  const m = new Model()
  m.box(-0.04, 0, -0.04, 0.08, 1.5, 0.08, WOOD); m.box(-0.04, 1.34, -0.04, 0.9, 0.07, 0.07, WOOD)
  for (const x of [0.16, 0.7]) m.tube([x, 1.34, 0], [x, 1.2, 0], 0.012, 0.012, 4, IRON)
  m.box(0.02, 0.7, -0.03, 0.82, 0.52, 0.05, CREAM); m.box(0.02, 0.7, 0.02, 0.82, 0.05, 0.012, hex('#b2443a')); m.box(0.02, 1.17, 0.02, 0.82, 0.05, 0.012, hex('#b2443a'))
  letters(m, 'FOR', 0.43 - long('FOR', 0.026) / 2, 0.98, 0.026, 0.026, hex('#8a2f28')); letters(m, 'SALE', 0.43 - long('SALE', 0.026) / 2, 0.8, 0.026, 0.026, hex('#8a2f28'))
  return m
}
