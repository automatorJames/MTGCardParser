import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { card, CREAM, disc, FRAMES, game, GOLD, INK, letters, long, PACKS, some, tiles, upright, type V3 } from './kit.ts'

// The store of the land without a color: a machine that has eaten the shop it stood in. Enamel, steel and rows of little lights.

const STEEL = hex('#8e98a4'), DARK = hex('#3a424e'), PALE = hex('#c8d0d6'), GLASS = hex('#16303c'), WHITE = hex('#e8f4f8')
/** The enamel, and the lights. */
const PAINT: [RGB, RGB][] = [['#3f7f88', '#58e8e0'], ['#b85a3a', '#ffb84a'], ['#6a5a98', '#d08aff'], ['#4f7a4a', '#a8f060'], ['#a83a52', '#ff7a9a'], ['#38588a', '#7ab8ff']].map(([a, b]) => [hex(a), hex(b)])
const paint = (seed: number) => PAINT[seed % PAINT.length]
const PINK = hex('#e060b0'), LIME = hex('#58e088')

export const vendManner = (seed: number): Manner => {
  const [c, light] = paint(seed)
  return {
    wall: lit(c, 0.8), cap: STEEL, stone: lit(STEEL, 0.8), lamp: light, mat: [DARK, c], step: lit(STEEL, 0.9), runner: c, top: 2.8, low: 0.45, ground: { seed: 7, skin: 'plain' },
    floor(m, { w, h, counter, door }) {
      const globe = counter && w === 13
      if (globe) { tiles(m, w, h, 1, (i, j, r) => lit(mix(STEEL, DARK, 0.35 + r() * 0.12), (i + j) % 2 ? 0.95 : 1.05), 0.03); for (const [k, col, y] of [[2.75, light, 0.006], [2.66, lit(DARK, 1.1), 0.008], [2.3, c, 0.01], [2.18, lit(DARK, 0.9), 0.012]] as [number, RGB, number][]) disc(m, 6.5, y, 4.7, k, col, col === light ? 'glow' : undefined, 36, k * 0.86) }
      else { tiles(m, w, h, 0.5, (i, j, r) => ((i + j) % 2 ? lit(r() < 0.06 ? c : hex('#cfd6d8'), 0.86 + r() * 0.1) : lit(r() < 0.1 ? c : hex('#7f8c96'), 0.9 + r() * 0.1)), 0.012) }
      // Arrows on the floor from the door, for those who have never bought anything.
      if (door !== undefined) for (let i = 0; i < 3; i++) { const z = h - 2.1 - i * 0.55, mid = door + 0.5; if (!globe || z > 7.5) m.tri([mid - 0.24, 0.02, z], [mid + 0.24, 0.02, z], [mid, 0.02, z - 0.32], mix(light, DARK, 0.25)) }
    },
    back(m, { w, top }) {
      const r = rng(seed + 71 + w)
      m.box(0, 0, 0.68, w, top, 0.32, lit(c, 0.75)); m.box(1, 0, 1, w - 2, 0.3, 0.05, DARK)
      for (let x = 1; x < w - 1; x += 1.0) { m.box(x + 0.02, 0.32, 1, 0.96, 1.5, 0.03, lit(PALE, 0.78 + r() * 0.08)); m.box(x + 0.02, 1.86, 1, 0.96, 0.9, 0.03, lit(c, 0.95 + r() * 0.12)); for (const [u, v] of [[0.08, 0.4], [0.86, 0.4], [0.08, 1.7], [0.86, 1.7]]) m.box(x + u, v, 1.03, 0.04, 0.04, 0.01, STEEL) }
      m.box(1, 1.8, 1.03, w - 2, 0.05, 0.03, light, 'glow'); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, STEEL)
      // Pipes that leave the wall and think better of it.
      for (const [x, y, wide] of [[1.5, 2.3, 1.9], [w - 3.4, 2.45, 1.9]]) { m.tube([x, y, 1.18], [x + wide, y, 1.18], 0.1, 0.1, 8, STEEL); for (const u of [x, x + wide]) { m.tube([u, y - 0.6, 1.18], [u, y + 0.06, 1.18], 0.1, 0.1, 8, STEEL); m.tube([u, y - 0.12, 1.18], [u, y - 0.04, 1.18], 0.13, 0.13, 8, PALE) } disc(m, x + wide / 2, y, 1.34, 0.15, WHITE, undefined, 12); m.tube([x + wide / 2, y, 1.27], [x + wide / 2, y, 1.335], 0.17, 0.17, 12, DARK); m.tube([x + wide / 2, y, 1.345], [x + wide / 2 + 0.07, y + 0.07, 1.345], 0.012, 0.006, 3, hex('#d8443a')) }
    },
    about(m, w, h, _, upper) {
      const r = rng(seed + 73)
      if (upper) return
      for (const s of [-1, 1]) { const x = s < 0 ? 1.01 : w - 1.03; m.box(x, 0, 1, 0.02, 0.3, h - 1.8, DARK); for (let z = 1.4; z < h * 0.52; z += 0.9) { m.box(x, 0.9, z, 0.02, 0.9, 0.62, PALE); for (let i = 0; i < 6; i++) m.box(x + (s < 0 ? 0.02 : -0.01), 1.5 - (i % 3) * 0.2, z + 0.1 + Math.floor(i / 3) * 0.24, 0.012, 0.09, 0.14, r() < 0.5 ? light : r() < 0.5 ? LIME : DARK, r() < 0.9 ? 'glow' : undefined) } }
    },
  }
}

/** What lies in one of the machine's cells: most often a card, sometimes something that shouldn't be there. */
function cell(m: Model, x: number, y: number, z: number, w: number, h: number, r: () => number, light: RGB) {
  m.box(x, y, z, w, h, 0.02, GLASS); m.box(x, y, z + 0.02, w, 0.025, 0.14, STEEL); m.quad([x + 0.02, y + h - 0.035, z + 0.05], [x + w - 0.02, y + h - 0.035, z + 0.05], [x + w - 0.02, y + h - 0.01, z + 0.05], [x + 0.02, y + h - 0.01, z + 0.05], light, 'glow')
  const n = r(), u = x + w / 2, v = y + 0.03
  if (n < 0.74) for (const o of [0.09, 0.05]) upright(m, u, v, z + 0.14 - o + 0.03, some(r, FRAMES), Math.min(1.15, h / 0.36))
  else if (n < 0.88) for (const s of [-0.5, 0.5]) { const p = some(r, PACKS); m.box(u + s * 0.17 - 0.07, v, z + 0.06, 0.14, 0.27, 0.05, p); m.box(u + s * 0.17 - 0.045, v + 0.08, z + 0.11, 0.09, 0.1, 0.005, mix(p, CREAM, 0.7)) }
  else if (n < 0.92) { m.box(u - 0.12, v, z + 0.05, 0.24, 0.1, 0.08, hex('#d8a05a')); m.box(u - 0.12, v + 0.045, z + 0.045, 0.24, 0.025, 0.09, hex('#7ac04a')) } else if (n < 0.96) { m.soft(u, v + 0.09, z + 0.09, 0.09, 0.09, 0.07, hex('#e8a03a'), r) } else { m.tube([u, v, z + 0.09], [u, v + 0.16, z + 0.09], 0.05, 0.05, 8, PINK); m.tube([u, v + 0.16, z + 0.09], [u + 0.03, v + 0.28, z + 0.09], 0.008, 0.008, 3, WHITE) }
}
const word = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB, glow = true) => letters(m, text, x - long(text, k) / 2, y, z, k, c, glow ? 'glow' : undefined)

export const VEND: PieceArt[] = [
  { piece: 'vend wall', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 9), [c, light] = paint(seed), k = 4.75, z = 0.2
    m.box(-k, 0, -0.5, k * 2, 2.75, 0.7, c); m.box(-k - 0.06, 2.75, -0.5, k * 2 + 0.12, 0.12, 0.78, STEEL); m.box(-k - 0.05, 0, -0.5, k * 2 + 0.1, 0.16, 0.8, DARK); for (const x of [-k, k - 0.12]) m.box(x, 0.16, 0.16, 0.12, 2.59, 0.08, PALE)
    // The cells, each with its lamp and its number, and the flap below that swallows wrists.
    const nx = 18, a = (k * 2 - 1.95) / nx
    for (let j = 0; j < 4; j++) for (let i = 0; i < nx; i++) { const x = -k + 0.2 + i * a; cell(m, x, 0.78 + j * 0.4, z, a - 0.03, 0.36, r, light); m.box(x + 0.02, 0.755 + j * 0.4, z + 0.16, 0.08, 0.02, 0.01, WHITE, 'glow') }
    m.box(-k + 0.17, 0.26, z, 7.6, 0.4, 0.06, DARK); m.box(-1.55, 0.3, z + 0.05, 3.1, 0.32, 0.03, INK); m.box(-1.5, 0.42, z + 0.09, 3, 0.18, 0.02, STEEL); word(m, 'PUSH', 0.2, 0.46, z + 0.115, 0.018, INK, false); for (let i = 0; i < 3; i++) card(m, -0.75 + i * 0.4, 0.31, z + 0.16, some(r, FRAMES), i === 1)
    for (const s of [-1, 1]) for (let i = 0; i < 9; i++) m.box(s < 0 ? -k + 0.3 + i * 0.22 : 0.75 + i * 0.22, 0.34, z + 0.06, 0.14, 0.24, 0.01, INK)
    // Buttons, a slot for coins, a slot for hopes, and a screen with a face on it.
    const x = k - 1.62; m.box(x, 0.24, z, 1.45, 2.1, 0.1, PALE); m.box(x + 0.14, 1.52, z + 0.09, 1.17, 0.7, 0.03, INK); m.box(x + 0.19, 1.57, z + 0.115, 1.07, 0.6, 0.012, GLASS)
    for (const s of [-1, 1]) m.box(x + 0.725 + s * 0.23 - 0.05, 1.83, z + 0.13, 0.1, 0.17, 0.005, light, 'glow'); for (let i = -2; i <= 2; i++) m.box(x + 0.725 + i * 0.09 - 0.045, 1.67 + (Math.abs(i) > 1 ? 0.05 : 0), z + 0.13, 0.09, 0.035, 0.005, light, 'glow')
    for (let j = 0; j < 4; j++) for (let i = 0; i < 3; i++) m.box(x + 0.16 + i * 0.2, 0.72 + j * 0.18, z + 0.1, 0.15, 0.13, 0.03, j === 0 ? [LIME, WHITE, hex('#e05a4a')][i] : WHITE)
    m.box(x + 0.88, 1.12, z + 0.1, 0.42, 0.28, 0.03, STEEL); m.box(x + 1.06, 1.16, z + 0.13, 0.04, 0.2, 0.01, INK); m.box(x + 0.88, 0.72, z + 0.1, 0.42, 0.24, 0.03, GOLD); m.box(x + 0.94, 0.82, z + 0.13, 0.3, 0.035, 0.01, INK); m.box(x + 0.15, 0.34, z + 0.1, 1.1, 0.2, 0.02, DARK); word(m, 'NO', x + 0.72, 0.38, z + 0.125, 0.018, light)
    m.box(-2.6, 2.87, -0.1, 5.2, 0.62, 0.22, DARK); m.box(-2.52, 2.93, 0.1, 5.04, 0.5, 0.03, INK); word(m, 'CARDS! CARDS! CARDS!', 0, 3.04, 0.135, 0.037, light); for (let i = 0; i < 18; i++) m.box(-2.5 + i * 0.29, 3.49, 0.05, 0.07, 0.07, 0.07, i % 2 ? WHITE : light, 'glow')
    return m } },
  { piece: 'vend globe', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 14), [c, light] = paint(seed), y = 2.35, k = 1.32
    // Cards by the thousand under glass, on a painted foot, with a crank as long as an arm.
    m.tube([0, 0, 0], [0, 0.16, 0], 1.5, 1.42, 20, DARK); m.tube([0, 0.16, 0], [0, 0.3, 0], 1.32, 1.2, 20, STEEL); m.tube([0, 0.3, 0], [0, 1.1, 0], 1.0, 0.78, 16, c); m.tube([0, 1.1, 0], [0, 1.24, 0], 0.92, 1.0, 20, PALE)
    for (let i = 0; i < 190; i++) { const a = r() * 6.283, up = -0.9 + r() * 1.25, d = Math.sqrt(1 - Math.min(0.98, up * up)) * k * (0.82 + r() * 0.12), x = Math.cos(a) * d, z = Math.sin(a) * d, Y = y + up * k * 0.93, t = r() * 6.28, f = some(r, FRAMES), u = [Math.cos(t) * 0.1, (r() - 0.5) * 0.1, Math.sin(t) * 0.1], v = [Math.sin(t) * 0.06, 0.13, -Math.cos(t) * 0.06], p = (s: number, q: number): V3 => [x + u[0] * s + v[0] * q, Y + u[1] * s + v[1] * q, z + u[2] * s + v[2] * q]; m.quad(p(-1, -1), p(1, -1), p(1, 1), p(-1, 1), f); m.quad(p(-1, 1), p(1, 1), p(1, -1), p(-1, -1), mix(f, CREAM, 0.4)) }
    m.soft(0, y - 0.5, 0, 0.95, 0.72, 0.95, hex('#4a4258'), r)
    // The glass is only its edge and its gleam.
    for (let i = 0; i < 28; i++) for (const o of [0, 1]) { const a = (i / 28) * 6.283, b = ((i + 1) / 28) * 6.283; if (o) m.tube([Math.cos(a) * k, y + Math.sin(a) * k, 0], [Math.cos(b) * k, y + Math.sin(b) * k, 0], 0.022, 0.022, 4, WHITE); }
    for (let i = 0; i < 7; i++) { const p = (a: number): V3 => [-Math.cos(a) * k * 0.78, y + Math.sin(a) * k * 0.86, k * 0.62]; m.tube(p(0.35 + i * 0.09), p(0.44 + i * 0.09), 0.035, 0.035, 4, WHITE) }
    m.tube([0, y + k - 0.06, 0], [0, y + k + 0.1, 0], 0.42, 0.34, 14, c); m.soft(0, y + k + 0.18, 0, 0.13, 0.13, 0.13, light, r)
    // The front of the foot.
    m.box(-0.52, 0.42, 0.72, 1.04, 0.6, 0.24, PALE); disc(m, -0.22, 0.74, 0.97, 0.17, STEEL, undefined, 14); m.tube([-0.22, 0.74, 0.97], [-0.22, 0.74, 1.12], 0.045, 0.045, 6, DARK); m.tube([-0.4, 0.62, 1.12], [-0.04, 0.86, 1.12], 0.035, 0.035, 5, GOLD); m.soft(-0.02, 0.87, 1.12, 0.055, 0.055, 0.055, hex('#d8443a'), r)
    m.box(0.12, 0.48, 0.955, 0.3, 0.24, 0.02, INK); m.box(0.12, 0.44, 0.96, 0.3, 0.03, 0.22, STEEL); card(m, 0.27, 0.47, 1.08, FRAMES[3]); m.box(0.17, 0.8, 0.96, 0.2, 0.14, 0.02, GOLD); m.box(0.26, 0.82, 0.98, 0.02, 0.1, 0.006, INK)
    for (let i = 0; i < 16; i++) { const a = (i / 16) * 6.283; m.box(Math.cos(a) * 1.27 - 0.035, 0.3, Math.sin(a) * 1.27 - 0.035, 0.07, 0.07, 0.07, i % 2 ? light : WHITE, 'glow') }
    return m } },
  { piece: 'vend booth', model: (_, seed) => {
    const m = new Model(), [c] = paint(seed), s = seed % 2 ? 1 : -1
    // Where a card is looked at harder than it has ever been: a chair, a lens and a screen that says a number.
    m.box(-0.82, 0, -0.8, 1.64, 0.1, 1.5, DARK); m.box(-0.8, 0.1, -0.78, 1.6, 2.1, 0.12, c); m.box(s < 0 ? 0.68 : -0.8, 0.1, -0.7, 0.12, 2.1, 0.75, lit(c, 0.9)); m.box(-0.86, 2.2, -0.82, 1.72, 0.14, 1.0, PALE); m.box(-0.7, 2.34, -0.05, 1.4, 0.4, 0.12, INK); word(m, 'GRADES', 0, 2.44, 0.08, 0.034, LIME)
    m.box(-0.62, 0.1, -0.62, 1.2, 0.66, 0.6, STEEL); m.box(-0.66, 0.76, -0.64, 1.28, 0.06, 0.68, PALE); m.box(-0.3, 0.82, -0.36, 0.56, 0.03, 0.34, INK); m.box(-0.26, 0.845, -0.32, 0.48, 0.01, 0.26, LIME, 'glow'); card(m, -0.02, 0.857, -0.19, FRAMES[1], false, 1.05)
    m.tube([0.46, 0.82, -0.45], [0.46, 1.42, -0.45], 0.035, 0.035, 6, DARK); m.tube([0.46, 1.42, -0.45], [0.04, 1.34, -0.2], 0.03, 0.03, 6, DARK); m.tube([0, 1.12, -0.19], [0, 1.4, -0.19], 0.17, 0.11, 12, STEEL); m.tube([0, 1.1, -0.19], [0, 1.13, -0.19], 0.15, 0.15, 12, hex('#8af0ff'), 'glow')
    m.box(-0.6, 1.42, -0.66, 0.86, 0.6, 0.06, INK); word(m, '9.5', -0.17, 1.6, -0.595, 0.045, LIME); m.box(-0.54, 1.49, -0.6, 0.6, 0.03, 0.006, LIME, 'glow'); for (let i = 0; i < 5; i++) m.box(0.4 + (i % 2) * 0.12, 1.55 + Math.floor(i / 2) * 0.14, -0.66, 0.07, 0.07, 0.03, [LIME, GOLD, hex('#e05a4a'), LIME, WHITE][i], 'glow')
    m.tube([-0.05, 0.1, 0.42], [-0.05, 0.42, 0.42], 0.05, 0.05, 6, DARK); m.tube([-0.05, 0.42, 0.42], [-0.05, 0.5, 0.42], 0.24, 0.24, 12, hex('#d8443a')); m.tube([-0.05, 0.4, 0.42], [-0.05, 0.43, 0.42], 0.26, 0.26, 12, PALE)
    return m } },
  { piece: 'vend mystery', model: () => {
    const m = new Model(), r = rng(5), P = hex('#8a3a90')
    m.box(-0.62, 0, -0.45, 1.24, 2.1, 0.75, P); m.box(-0.68, 0, -0.48, 1.36, 0.14, 0.84, DARK); m.box(-0.66, 2.1, -0.47, 1.32, 0.1, 0.8, GOLD)
    // A question mark as tall as a goblin.
    m.box(-0.5, 0.98, 0.3, 1.0, 1.0, 0.02, INK); const q = ['.###.', '#...#', '...#.', '..#..', '.....', '..#..']; q.forEach((l, j) => [...l].forEach((o, i) => { if (o === '#') m.box(-0.36 + i * 0.145, 1.76 - j * 0.145, 0.32, 0.135, 0.135, 0.03, GOLD, 'glow') }))
    for (let i = 0; i < 20; i++) { const t = i / 20, u = t < 0.25 ? [-0.55 + t * 4.4, 2.02] : t < 0.5 ? [0.55, 2.02 - (t - 0.25) * 4.4] : t < 0.75 ? [0.55 - (t - 0.5) * 4.4, 0.92] : [-0.55, 0.92 + (t - 0.75) * 4.4]; m.box(u[0] - 0.03, u[1] - 0.03, 0.3, 0.06, 0.06, 0.05, i % 2 ? PINK : WHITE, 'glow') }
    m.box(-0.42, 0.26, 0.3, 0.84, 0.32, 0.02, INK); m.box(-0.46, 0.22, 0.3, 0.92, 0.05, 0.2, GOLD); m.box(-0.1, 0.68, 0.3, 0.2, 0.15, 0.03, GOLD); m.box(-0.012, 0.7, 0.33, 0.024, 0.11, 0.006, INK)
    m.tube([0.62, 1.0, 0], [0.76, 1.0, 0], 0.07, 0.07, 8, DARK); m.tube([0.76, 1.0, 0], [0.84, 1.55, 0.05], 0.03, 0.03, 6, PALE); m.soft(0.84, 1.62, 0.05, 0.1, 0.1, 0.1, hex('#d8443a'), r)
    m.spire(-0.3, 2.2, -0.35, 0.6, 0.5, 0.34, P); m.soft(0, 2.62, -0.1, 0.12, 0.12, 0.12, GOLD, r)
    return m } },
  { piece: 'vend table', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 3), [c, light] = paint(seed)
    m.tube([0, 0, 0], [0, 0.06, 0], 0.42, 0.4, 14, DARK); m.tube([0, 0.06, 0], [0, 0.6, 0], 0.12, 0.12, 10, STEEL); m.box(-0.86, 0.6, -0.56, 1.72, 0.07, 1.12, STEEL); m.box(-0.82, 0.67, -0.52, 1.64, 0.012, 1.04, lit(c, 0.7)); for (const s of [-1, 1]) m.box(-0.84, 0.675, s * 0.53 - 0.012, 1.68, 0.012, 0.024, light, 'glow')
    game(m, 0, 0.684, 0, r, true); m.box(-0.13, 0.684, -0.5, 0.26, 0.2, 0.06, DARK); word(m, '20', 0, 0.75, -0.435, 0.016, light)
    for (const s of [-1, 1]) { m.tube([s * 1.45, 0, 0], [s * 1.45, 0.32, 0], 0.05, 0.05, 6, STEEL); m.tube([s * 1.45, 0.32, 0], [s * 1.45, 0.39, 0], 0.23, 0.23, 12, c); m.tube([s * 1.45, 0, 0], [s * 1.45, 0.03, 0], 0.2, 0.2, 12, DARK) }
    return m } },
  { piece: 'vend belt', model: (_, seed) => {
    const m = new Model(), [c, light] = paint(seed), k = 4.4
    // The cards that ride on it are laid by the room, since they move.
    m.box(-k, 0.62, -0.26, k * 2, 0.1, 0.56, INK); for (const z of [-0.32, 0.3]) m.box(-k, 0.58, z, k * 2, 0.2, 0.05, STEEL); for (let x = -k + 0.3; x < k; x += 1.25) { m.box(x, 0, -0.2, 0.1, 0.6, 0.4, DARK) } for (let x = -k + 0.1; x < k; x += 0.42) m.tube([x, 0.67, 0.35], [x, 0.67, 0.38], 0.05, 0.05, 8, PALE)
    for (const s of [-1, 1]) { m.box(s * (k + 0.05) - 0.45, 0, -0.45, 0.9, 1.5, 0.9, c); m.box(s * (k + 0.05) - 0.5, 1.5, -0.48, 1, 0.1, 0.96, PALE); m.box(s * (k - 0.42) - 0.02, 0.73, -0.25, 0.04, 0.42, 0.5, INK); word(m, s < 0 ? 'OUT' : 'IN', s * (k + 0.05), 1.05, 0.455, 0.035, light); m.tube([s * (k + 0.05), 1.6, -0.1], [s * (k + 0.05), 2.4, -0.3], 0.13, 0.13, 8, STEEL); m.box(s * (k + 0.05) - 0.3, 0.3, 0.45, 0.6, 0.4, 0.02, DARK); for (let i = 0; i < 4; i++) m.box(s * (k + 0.05) - 0.24, 0.36 + i * 0.08, 0.47, 0.48, 0.03, 0.01, STEEL) }
    // A screen above it that has a view of everybody.
    m.box(-0.75, 1.75, -0.42, 1.5, 0.85, 0.1, DARK); m.box(-0.68, 1.81, -0.32, 1.36, 0.73, 0.012, GLASS); for (const s of [-1, 1]) m.box(s * 0.28 - 0.06, 2.16, -0.305, 0.12, 0.2, 0.006, light, 'glow'); m.box(-0.28, 1.95, -0.305, 0.56, 0.04, 0.006, light, 'glow')
    return m } },
]
