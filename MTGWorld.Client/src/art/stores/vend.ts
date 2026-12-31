import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner, RoomArt } from './house.ts'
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
    floor(m, a) {
      const { w, h, counter, door, look } = a, globe = counter && w === 13
      if (FLOORS[look]) { FLOORS[look](m, a, c, light); return }
      if (globe) { tiles(m, w, h, 1, (i, j, r) => lit(mix(STEEL, DARK, 0.18 + r() * 0.12), (i + j) % 2 ? 0.95 : 1.05), 0.03); for (const [k, col, y] of [[2.75, light, 0.006], [2.66, lit(DARK, 1.1), 0.008], [2.3, c, 0.01], [2.18, lit(DARK, 0.9), 0.012]] as [number, RGB, number][]) disc(m, 6.5, y, 4.7, k, col, col === light ? 'glow' : undefined, 36, k * 0.86) }
      else { tiles(m, w, h, 0.5, (i, j, r) => ((i + j) % 2 ? lit(r() < 0.06 ? c : hex('#cfd6d8'), 0.86 + r() * 0.1) : lit(r() < 0.08 ? c : hex('#a2adb6'), 0.9 + r() * 0.08)), 0.012) }
      // Arrows on the floor from the door, for those who have never bought anything.
      if (door !== undefined) for (let i = 0; i < 3; i++) { const z = h - 2.1 - i * 0.55, mid = door + 0.5; if (!globe || z > 7.5) m.tri([mid - 0.24, 0.02, z], [mid + 0.24, 0.02, z], [mid, 0.02, z - 0.32], mix(light, DARK, 0.25)) }
    },
    back(m, a) {
      const { w, top, look } = a, r = rng(seed + 71 + w)
      if (BACKS[look]) { BACKS[look](m, a, c, light); return }
      m.box(0, 0, 0.68, w, top, 0.32, lit(c, 0.75)); m.box(1, 0, 1, w - 2, 0.3, 0.05, DARK)
      for (let x = 1; x < w - 1; x += 1.0) { m.box(x + 0.02, 0.32, 1, 0.96, 1.5, 0.03, lit(PALE, 0.78 + r() * 0.08)); m.box(x + 0.02, 1.86, 1, 0.96, 0.9, 0.03, lit(c, 0.95 + r() * 0.12)); for (const [u, v] of [[0.08, 0.4], [0.86, 0.4], [0.08, 1.7], [0.86, 1.7]]) m.box(x + u, v, 1.03, 0.04, 0.04, 0.01, STEEL) }
      m.box(1, 1.8, 1.03, w - 2, 0.05, 0.03, light, 'glow'); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, STEEL)
      // Pipes that leave the wall and think better of it.
      for (const [x, y, wide] of [[1.5, 2.3, 1.9], [w - 3.4, 2.45, 1.9]]) { m.tube([x, y, 1.18], [x + wide, y, 1.18], 0.1, 0.1, 8, STEEL); for (const u of [x, x + wide]) { m.tube([u, y - 0.6, 1.18], [u, y + 0.06, 1.18], 0.1, 0.1, 8, STEEL); m.tube([u, y - 0.12, 1.18], [u, y - 0.04, 1.18], 0.13, 0.13, 8, PALE) } disc(m, x + wide / 2, y, 1.34, 0.15, WHITE, undefined, 12); m.tube([x + wide / 2, y, 1.27], [x + wide / 2, y, 1.335], 0.17, 0.17, 12, DARK); m.tube([x + wide / 2, y, 1.345], [x + wide / 2 + 0.07, y + 0.07, 1.345], 0.012, 0.006, 3, hex('#d8443a')) }
    },
    about(m, w, h, _, upper) {
      const r = rng(seed + 73)
      // Upstairs a line of light runs round, with pictures of cards that were never made under it.
      if (upper) { for (const s of [-1, 1]) { const x = s < 0 ? 1.01 : w - 1.02; m.box(x, 2.05, 1, 0.01, 0.05, h * 0.42, light, 'glow'); for (const z of [1.5, 2.6]) { const q = some(r, FRAMES), y = 0.95, i = s < 0 ? 0.012 : -0.012; m.box(x, y, z, 0.012, 0.9, 0.68, PALE); m.box(x + i, y + 0.05, z + 0.05, 0.012, 0.8, 0.58, q); m.box(x + i * 2, y + 0.4, z + 0.1, 0.012, 0.38, 0.48, mix(q, WHITE, 0.55)); m.box(x + i * 2, y + 0.1, z + 0.1, 0.012, 0.22, 0.48, CREAM) } } return }
      for (const s of [-1, 1]) { const x = s < 0 ? 1.01 : w - 1.03; m.box(x, 0, 1, 0.02, 0.3, h - 1.8, DARK); for (let z = 1.4; z < h * 0.52; z += 0.9) { m.box(x, 0.9, z, 0.02, 0.9, 0.62, PALE); for (let i = 0; i < 6; i++) m.box(x + (s < 0 ? 0.02 : -0.01), 1.5 - (i % 3) * 0.2, z + 0.1 + Math.floor(i / 3) * 0.24, 0.012, 0.09, 0.14, r() < 0.5 ? light : r() < 0.5 ? LIME : DARK, r() < 0.9 ? 'glow' : undefined) } }
    },
  }
}

// The floors and walls of the other rooms, by their look: a carpet that was never meant to be seen by day, tiles that are wiped down, iron
// plates, a deck of dark glass under a long window, and something soft to walk on in socks.

const NIGHT = hex('#1b1836')
/** A thing in light on the wall behind, or in wool on the floor: a zigzag, a ring, a triangle, a star. at puts a spot of it where it goes. */
function squiggle(line: (a: [number, number], b: [number, number]) => void, n: number, k: number) {
  const go = (p: [number, number][]) => p.slice(1).forEach((q, i) => line([p[i][0] * k, p[i][1] * k], [q[0] * k, q[1] * k]))
  if (n % 4 === 0) go([[-1, -0.3], [-0.5, 0.35], [0, -0.3], [0.5, 0.35], [1, -0.3]])
  else if (n % 4 === 1) go(Array.from({ length: 11 }, (_, i): [number, number] => [Math.cos((i / 10) * 6.283) * 0.55, Math.sin((i / 10) * 6.283) * 0.55]))
  else if (n % 4 === 2) go([[-0.6, -0.45], [0.6, -0.45], [0, 0.6], [-0.6, -0.45]])
  else go(Array.from({ length: 11 }, (_, i): [number, number] => { const a = Math.PI / 2 + (i / 10) * 6.283, d = i % 2 ? 0.28 : 0.65; return [Math.cos(a) * d, Math.sin(a) * d] }))
}
const WOOL = ['#c8508a', '#3f9aa8', '#c8a040', '#7a5ac0', '#5a9a50'].map(hex)
type Look = (m: Model, a: RoomArt, c: RGB, light: RGB) => void
const FLOORS: Record<string, Look> = {
  arcade(m, { w, h, seed }) {
    const r = rng(seed * 3 + w), end = h - 0.72
    m.box(1, -0.05, 1, w - 2, 0.05, end - 1, NIGHT)
    for (let z = 1.5, j = 0; z < end - 0.3; z += 0.85, j++) for (let x = 1.45 + (j % 2) * 0.5; x < w - 1.3; x += 1.05) {
      const n = Math.floor(r() * 5), a = r() * 6.283, q = some(r, WOOL), X = x + (r() - 0.5) * 0.2, Z = z + (r() - 0.5) * 0.15, y = 0.004
      if (n === 4) { for (let i = 0; i < 4; i++) disc(m, X + Math.cos(a + i * 2.1) * 0.22 * (i ? 1 : 0), y, Z + Math.sin(a + i * 2.1) * 0.2 * (i ? 1 : 0), 0.05, q, undefined, 7, 0.05); continue }
      squiggle(([x0, z0], [x1, z1]) => { const t = (u: number, v: number): V3 => [X + u * Math.cos(a) - v * Math.sin(a), y, Z + u * Math.sin(a) + v * Math.cos(a)], l = Math.hypot(x1 - x0, z1 - z0), nx = (-(z1 - z0) / l) * 0.024, nz = ((x1 - x0) / l) * 0.024; m.quad(t(x0 - nx, z0 - nz), t(x0 + nx, z0 + nz), t(x1 + nx, z1 + nz), t(x1 - nx, z1 - nz), q) }, n, 0.27)
    }
  },
  diner(m, { w, h }, c) { tiles(m, w, h, 0.7, (i, j, r) => lit((i + j) % 2 ? hex('#e6ded0') : mix(c, hex('#e6ded0'), 0.45), 0.92 + r() * 0.08), 0.02) },
  works(m, { w, h, seed }, c) {
    tiles(m, w, h, 1.4, (_, __, r) => lit(mix(STEEL, DARK, 0.42), 0.9 + r() * 0.2), 0.05); m.box(1, -0.07, 1, w - 2, 0.03, h - 1.72, INK)
    const r = rng(seed + w * 5); for (let i = 0; i < w * 0.6; i++) disc(m, 1.5 + r() * (w - 3), 0.004 + i * 0.0005, 2.4 + r() * (h - 4.4), 0.08 + r() * 0.14, mix(STEEL, DARK, 0.68), undefined, 9, 0.06 + r() * 0.08)
    for (let x = 1.1; x < w - 1.3; x += 0.42) m.quad([x, 0.008, 2.32], [x + 0.2, 0.008, 2.32], [x + 0.32, 0.008, 2.18], [x + 0.12, 0.008, 2.18], hex('#d8a83a')); for (const z of [2.14, 2.34]) m.box(1.05, 0, z, w - 2.1, 0.008, 0.03, lit(c, 1.1))
    // Paint that tells the machines which way they go home.
    const z = h - 2.1; m.box(1.05, 0, z, w - 2.1, 0.006, 0.05, lit(c, 1.25)); m.box(1.05, 0, z + 0.5, w - 2.1, 0.006, 0.05, lit(c, 1.25)); for (let x = 1.6; x < w - 1.4; x += 1.1) { m.tri([x, 0.008, z + 0.44], [x + 0.26, 0.008, z + 0.275], [x, 0.008, z + 0.11], lit(c, 1.25)); m.box(x - 0.24, 0, z + 0.24, 0.24, 0.008, 0.07, lit(c, 1.25)) }
  },
  deck(m, { w, h }, c, light) {
    tiles(m, w, h, 1, (_, __, r) => lit(mix(hex('#3c4660'), c, 0.16), 0.9 + r() * 0.16), 0.035); m.box(1, -0.062, 1, w - 2, 0.02, h - 1.72, lit(light, 0.55), 'glow')
  },
  soft(m, { w, h }, c) {
    m.box(1, -0.05, 1, w - 2, 0.05, h - 1.72, lit(mix(c, hex('#4a4668'), 0.5), 0.9)); m.box(1.5, 0, 2.3, w - 3, 0.02, h - 3.9, lit(c, 1.05)); m.box(1.65, 0.004, 2.45, w - 3.3, 0.022, h - 4.2, mix(c, hex('#4a4668'), 0.35))
    for (let x = 2.1; x < w - 1.9; x += 0.8) for (let z = 2.9, j = 0; z < h - 2.1; z += 0.6, j++) disc(m, x + (j % 2) * 0.4 - 0.2, 0.029, z, 0.07, mix(c, CREAM, 0.55), undefined, 8, 0.07)
  },
}
const BACKS: Record<string, Look> = {
  arcade(m, { w, top, seed }, c, light) {
    const r = rng(seed + w), wall = mix(NIGHT, c, 0.3); m.box(0, 0, 0.68, w, top, 0.32, wall); m.box(1, 0, 1, w - 2, 0.4, 0.04, DARK); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, STEEL)
    m.box(1, 0.42, 1.0, w - 2, 0.04, 0.03, PINK, 'glow'); m.box(1, top - 0.12, 1.0, w - 2, 0.05, 0.04, light, 'glow')
    const many = Math.floor((w - 2) / 1.35), y = 2.3; for (let i = 0; i < many; i++) { const x = 1 + ((i + 0.5) * (w - 2)) / many, q = [PINK, light, hex('#ffd24a'), LIME][(i + seed) % 4], n = i + seed + Math.floor(r() * 2); squiggle(([a, b], [p, q2]) => m.tube([x + a, y + b, 1.05], [x + p, y + q2, 1.05], 0.022, 0.022, 4, q, 'glow'), n, 0.3) }
  },
  diner(m, { w, top }, c, light) {
    m.box(0, 0, 0.68, w, top, 0.32, mix(c, CREAM, 0.35)); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, PALE)
    for (let y = 0; y < 1.0; y += 0.25) for (let x = 1; x < w - 1; x += 0.5) m.box(x + 0.01 + ((y * 4) % 2 ? -0.0 : 0), y + 0.01, 1, 0.48, 0.23, 0.02, lit(hex('#efe9dc'), 0.94 + ((x * 7 + y * 13) % 3) * 0.03)); m.box(1, 1.0, 1, w - 2, 0.09, 0.06, PALE); m.box(1, 1.12, 1, w - 2, 0.035, 0.03, light, 'glow'); m.box(1, 2.3, 1, w - 2, 0.12, 0.03, c)
    for (let x = 1.2; x < w - 1.2; x += 0.4) disc(m, x, 2.62, 1.012, 0.1, x % 0.8 < 0.4 ? c : hex('#efe9dc'), undefined, 10)
  },
  works(m, { w, top, seed }, c, light) {
    const r = rng(seed + w * 2); m.box(0, 0, 0.68, w, top, 0.32, lit(mix(c, DARK, 0.45), 0.95)); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, STEEL); for (let x = 1; x < w - 1; x += 0.25) m.box(x, 0.3, 1, 0.12, top - 0.3, 0.025, lit(mix(c, DARK, 0.45), 1.08 + r() * 0.08)); m.box(1, 0, 1, w - 2, 0.3, 0.05, DARK)
    for (const [y, k, q] of [[top - 0.22, 0.09, hex('#c87a3a')], [top - 0.46, 0.06, STEEL]] as [number, number, RGB][]) { m.tube([1, y, 1.13], [w - 1, y, 1.13], k, k, 8, q); for (let x = 1.6; x < w - 1; x += 1.7) m.tube([x, y, 1.13], [x + 0.08, y, 1.13], k * 1.35, k * 1.35, 8, PALE) }
    m.box(1, 0.86, 1.02, w - 2, 0.035, 0.02, light, 'glow')
  },
  // A window as long as the wall, on the land outside at night: towers that nobody has moved into, and a moon with a number on it.
  deck(m, { w, top, seed }, c, light) {
    const r = rng(seed + w * 7), lo = 0.62, hi = top - 0.22; m.box(0, 0, 0.68, w, lo, 0.32, lit(c, 0.7)); m.box(0, hi, 0.68, w, top - hi, 0.32, lit(c, 0.7)); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, STEEL); m.box(1, lo - 0.06, 0.95, w - 2, 0.08, 0.16, PALE); m.box(1, hi, 0.98, w - 2, 0.05, 0.08, light, 'glow')
    const sky = [hex('#8a5a90'), hex('#5f4a86'), hex('#403a70'), hex('#2a2a58'), hex('#1c1c40')], a = (hi - lo) / sky.length; sky.forEach((q, i) => m.box(1, lo + i * a, 0.7, w - 2, a, 0.02, q, 'glow'))
    for (let i = 0; i < w * 5; i++) { const s = r() < 0.2 ? 0.035 : 0.02; m.box(1.1 + r() * (w - 2.2), lo + 0.75 + r() * (hi - lo - 0.8), 0.722, s, s, 0.004, r() < 0.3 ? light : WHITE, 'glow') }
    const mx = w > 20 ? 8.8 : w * 0.66; disc(m, mx, hi - 0.5, 0.73, 0.33, hex('#b4b0a0'), 'glow', 22); for (const [u, v, k] of [[-0.12, 0.08, 0.06], [0.1, -0.1, 0.08], [0.14, 0.14, 0.04]]) disc(m, mx + u, hi - 0.5 + v, 0.733, k, hex('#8e8a82'), 'glow', 10)
    for (let deep = 0; deep < 2; deep++) for (let x = 1; x < w - 1.1;) { const wide = Math.min(0.28 + r() * 0.42, w - 1 - x), high = (deep ? 0.25 : 0.55) + r() * (deep ? 0.4 : 0.6), q = deep ? hex('#0e0e22') : hex('#2e2a56'), z = 0.735 + deep * 0.012; m.box(x, lo, z, wide - 0.02, high, 0.006, q, 'glow'); for (let v = 0.08; v < high - 0.08; v += 0.1) for (let u = 0.05; u < wide - 0.08; u += 0.1) if (r() < 0.16) m.box(x + u, lo + v, z + 0.007, 0.035, 0.045, 0.002, r() < 0.7 ? hex('#ffd890') : light, 'glow'); if (r() < 0.3) { m.box(x + wide / 2, lo + high, z, 0.015, 0.16, 0.004, q, 'glow'); m.box(x + wide / 2 - 0.01, lo + high + 0.16, z, 0.035, 0.035, 0.004, hex('#ff5a5a'), 'glow') } x += wide }
    for (let i = 0, n = Math.round((w - 2) / 1.9); i <= n; i++) m.box(1 + (i * (w - 2)) / n - 0.05, lo, 0.8, 0.1, hi - lo, 0.2, PALE); for (let x = 1.2; x < w - 1.4; x += 0.6) m.box(x, 0.12, 1, 0.4, 0.3, 0.02, lit(c, 0.95))
  },
  soft(m, { w, top, seed }, c, light) {
    const r = rng(seed + w), q = mix(c, hex('#4a4668'), 0.35); m.box(0, 0, 0.68, w, top, 0.32, lit(q, 0.8)); m.box(0.7, top, 0.62, w - 1.4, 0.16, 0.46, PALE); m.box(1, 0, 1, w - 2, 0.2, 0.04, DARK)
    for (let y = 0.24, j = 0; y < top - 0.3; y += 0.5, j++) for (let x = 1.02; x < w - 1.05; x += 0.62) { const wide = Math.min(0.58, w - 1.02 - x); m.box(x, y, 1, wide, 0.46, 0.045, lit(q, 0.98 + r() * 0.1)); m.box(x + wide / 2 - 0.02, y + 0.21, 1.045, 0.04, 0.04, 0.012, mix(q, CREAM, 0.5)) }
    m.box(1, top - 0.1, 1, w - 2, 0.035, 0.04, light, 'glow')
  },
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
