import { eye, hoop, type Loose, part, puffs, turned } from '../../towns/kit.ts'
import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, letters, long, PACKS, row, some, upright, type V3 } from '../kit.ts'
import { bush, leafOf, toadstool } from '../tree.ts'
import { mid, type Odd, PEWTER, PINK, RED, shelves, table, TAU, WHITE, YELLOW } from './kit.ts'

// What stands in the card shops of Green alone (world/shops/lands/green.ts): owls, snails, a worm that reads, and things that are grown.

const BARK = hex('#7a5638'), DEEP = hex('#4f3826'), HEART = hex('#e2b878'), PLANK = hex('#b08650'), MOSS = hex('#6f9a3a'), ROPE = hex('#d8c08a'), NUT = hex('#c88a4a'), HONEY = hex('#f0a830'), LEAF: [RGB, RGB] = [hex('#4f8f3a'), hex('#7ab84a')], TAWNY = hex('#a8764a'), ASH = hex('#8a8f98'), PALE = hex('#f0e0c0')
const ball = (m: Model, x: number, y: number, z: number, a: number, b: number, c: number, color: RGB, fine = 1) => m.soft(x, y, z, a, b, c, color, mid, 0, undefined, 14, fine)
const ease = (u: number) => u * u * (3 - 2 * u), clip = (u: number) => Math.max(0, Math.min(1, u))
/** To and fro between 0 and 1, resting at either end. */
const ferry = (t: number, long: number, still = 0.3) => { const u = (t / long) % 1, k = (1 - still) / 2; return u < k ? ease(u / k) : u < 0.5 ? 1 : u < 0.5 + k ? 1 - ease((u - 0.5) / k) : 0 }

/** An owl without its head, from its feet, looking south. */
function owl(m: Model, x: number, y: number, z: number, k: number, c: RGB) {
  ball(m, x, y + 0.34 * k, z, 0.25 * k, 0.33 * k, 0.21 * k, c, 2); ball(m, x, y + 0.31 * k, z + 0.07 * k, 0.18 * k, 0.26 * k, 0.16 * k, PALE, 2)
  for (let j = 0; j < 3; j++) for (let i = -1; i < 2; i++) if (j !== 2 || i) m.box(x + (i * 0.09 - 0.022) * k, y + (0.2 + j * 0.1) * k, z + (0.222 - Math.abs(i) * 0.02 - Math.abs(j - 1) * 0.012) * k, 0.044 * k, 0.03 * k, 0.012 * k, lit(c, 0.8))
  for (const s of [-1, 1]) { ball(m, x + s * 0.22 * k, y + 0.33 * k, z, 0.075 * k, 0.25 * k, 0.15 * k, lit(c, 0.8)); m.box(x + (s * 0.09 - 0.05) * k, y, z + 0.1 * k, 0.1 * k, 0.04 * k, 0.12 * k, hex('#e8a83a')) }
}
/** Its head, about where it turns. */
function owlHead(m: Model, k: number, c: RGB, iris: RGB = hex('#f0a020')) {
  ball(m, 0, 0.14 * k, 0, 0.26 * k, 0.21 * k, 0.2 * k, c, 2)
  for (const s of [-1, 1]) { ball(m, s * 0.105 * k, 0.15 * k, 0.1 * k, 0.125 * k, 0.125 * k, 0.1 * k, PALE, 2); eye(m, s * 0.105 * k, 0.155 * k, 0.203 * k, 0.082 * k, iris); disc(m, s * 0.105 * k, 0.155 * k, 0.214 * k, 0.028 * k, INK, undefined, 7); m.tube([s * 0.12 * k, 0.28 * k, 0.02 * k], [s * 0.23 * k, 0.42 * k, 0], 0.055 * k, 0.004, 5, lit(c, 0.85)) }
  m.tube([0, 0.12 * k, 0.18 * k], [0, 0.03 * k, 0.26 * k], 0.04 * k, 0.004, 5, hex('#e8a83a'))
}
/** Its eyelids, both or the one, for when they are shut. */
const lids = (k: number, c: RGB, which = [-1, 1]) => (m: Model) => { for (const s of which) { disc(m, s * 0.105 * k, 0.155 * k, 0.226 * k, 0.09 * k, lit(c, 1.12), undefined, 12); m.box((s * 0.105 - 0.06) * k, 0.135 * k, 0.228 * k, 0.12 * k, 0.016 * k, 0.005, INK) } }
/** A snail, going east. */
function snail(m: Model, k: number, shell: RGB, n: string) {
  const c = hex('#d8c08a'); ball(m, 0.03 * k, 0.045 * k, 0, 0.27 * k, 0.05 * k, 0.09 * k, c); m.tube([0.2 * k, 0.05 * k, 0], [0.29 * k, 0.19 * k, 0], 0.06 * k, 0.05 * k, 6, c)
  for (const s of [-1, 1]) { m.tube([0.29 * k, 0.2 * k, s * 0.025 * k], [0.35 * k, 0.34 * k, s * 0.06 * k], 0.013 * k, 0.01 * k, 4, c); ball(m, 0.35 * k, 0.35 * k, s * 0.06 * k, 0.026 * k, 0.026 * k, 0.026 * k, INK, 0) }
  m.tube([-0.05 * k, 0.21 * k, -0.08 * k], [-0.05 * k, 0.21 * k, 0.08 * k], 0.18 * k, 0.18 * k, 12, shell); disc(m, -0.05 * k, 0.21 * k, 0.084 * k, 0.145 * k, lit(shell, 1.25), undefined, 12); disc(m, -0.05 * k, 0.21 * k, 0.087 * k, 0.105 * k, CREAM, undefined, 10); letters(m, n, -0.075 * k, 0.16 * k, 0.092 * k, 0.02 * k, INK)
}
/** A jar with something in it. */
const jar = (m: Model, x: number, y: number, z: number, k: number, c: RGB) => { m.tube([x, y, z], [x, y + 0.2 * k, z], 0.085 * k, 0.085 * k, 8, c); m.tube([x, y + 0.2 * k, z], [x, y + 0.235 * k, z], 0.09 * k, 0.09 * k, 8, lit(BARK, 1.2)); m.box(x - 0.05 * k, y + 0.06 * k, z + 0.083 * k, 0.1 * k, 0.08 * k, 0.008, CREAM) }
const pot = (m: Model, x: number, y: number, z: number, k: number) => { turned(m, [[0.085 * k, y], [0.12 * k, y + 0.16 * k], [0.14 * k, y + 0.16 * k], [0.14 * k, y + 0.21 * k]], hex('#c0683a'), 9, x, z); disc(m, x, y + 0.212 * k, z, 0.12 * k, hex('#4a3022'), undefined, 9, 0.12 * k) }
/** A card that hangs by its top and can be seen from both sides. */
function hung(m: Model, x: number, y: number, z: number, turn: number, c: RGB, k = 1) {
  const u = Math.cos(turn) * 0.085 * k, w = Math.sin(turn) * 0.085 * k, at = (a: number, b: number, o = 0): V3 => [x + u * a - Math.sin(turn) * o, y - b * 0.24 * k, z + w * a + Math.cos(turn) * o]
  m.quad(at(-1, 1), at(1, 1), at(1, 0), at(-1, 0), INK); m.quad(at(-0.86, 0.95, 0.004), at(0.86, 0.95, 0.004), at(0.86, 0.05, 0.004), at(-0.86, 0.05, 0.004), c); m.quad(at(-0.66, 0.5, 0.008), at(0.66, 0.5, 0.008), at(0.66, 0.14, 0.008), at(-0.66, 0.14, 0.008), mix(c, WHITE, 0.6)); m.quad(at(1, 1, -0.004), at(-1, 1, -0.004), at(-1, 0, -0.004), at(1, 0, -0.004), hex('#5a3424'))
}
const word = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB) => letters(m, text, x - long(text, k) / 2, y, z, k, c)

/** How fast each of the snails is: how long one takes to the finish, in seconds, and how far on it is when the shop opens. */
const RACERS: [string, RGB, number, number][] = [['1', RED, 260, 0.34], ['2', hex('#3f86c8'), 410, 0.62], ['3', YELLOW, 330, 0.12]]

export const GREENERY: Record<string, Odd> = {
  // An acorn as large as a barrel on a stump, with keys, and a drawer that opens by itself. One tile.
  'green till': {
    still(m) {
      m.tube([0, 0, 0], [0, 0.12, 0], 0.46, 0.38, 11, lit(BARK, 0.85)); m.tube([0, 0.12, 0], [0, 0.56, 0], 0.38, 0.4, 11, BARK); disc(m, 0, 0.565, 0, 0.4, HEART, undefined, 14, 0.4); m.box(-0.2, 0.26, 0.3, 0.4, 0.2, 0.1, DEEP)
      turned(m, [[0.05, 0.56], [0.24, 0.62], [0.33, 0.8], [0.34, 1.0], [0.31, 1.1]], NUT, 14); turned(m, [[0.38, 1.08], [0.37, 1.2], [0.27, 1.32], [0.12, 1.39], [0, 1.4]], DEEP, 14); m.tube([0, 1.38, 0], [0.05, 1.54, 0], 0.035, 0.045, 6, BARK)
      for (let j = 0; j < 3; j++) for (let i = 0; i < 11; i++) { const a = ((i + (j % 2) * 0.5) / 11) * TAU, k = [0.38, 0.35, 0.26][j], y = [1.12, 1.22, 1.32][j]; ball(m, Math.cos(a) * k, y, Math.sin(a) * k, 0.055, 0.045, 0.055, lit(BARK, 0.9 + (i % 2) * 0.2), 0) }
      m.box(-0.18, 0.7, 0.18, 0.36, 0.05, 0.22, DEEP); for (let j = 0; j < 2; j++) for (let i = 0; i < 4; i++) m.tube([-0.12 + i * 0.08, 0.75 + (1 - j) * 0.04, 0.27 + j * 0.08], [-0.12 + i * 0.08, 0.79 + (1 - j) * 0.04, 0.27 + j * 0.08], 0.027, 0.03, 7, some(mid, [CREAM]))
      m.box(-0.17, 0.9, 0.29, 0.34, 0.15, 0.05, DEEP); word(m, 'SWAP', 0, 0.925, 0.345, 0.02, hex('#d8ff8a'))
    },
    parts: () => [
      part([0, 0.28, 0.12], m => { m.box(-0.18, 0, 0, 0.36, 0.03, 0.32, PLANK); m.box(-0.18, 0, 0.3, 0.36, 0.16, 0.03, lit(PLANK, 1.1)); for (const s of [-0.18, 0.155]) m.box(s, 0, 0, 0.025, 0.12, 0.3, PLANK); ball(m, 0, 0.08, 0.345, 0.03, 0.03, 0.03, GOLD, 0); for (let i = 0; i < 6; i++) { m.tube([-0.11 + (i % 3) * 0.11, 0.03, 0.08 + Math.floor(i / 3) * 0.12], [-0.11 + (i % 3) * 0.11, 0.09, 0.08 + Math.floor(i / 3) * 0.12], 0.045, 0.045, 8, i % 2 ? NUT : hex('#d8b070')) } }, (o, t) => { const u = t % 7; o.position.z += u < 3.2 ? 0.27 * clip(u * 7) * (1 - ease(clip((u - 2.4) / 0.7))) : 0 }),
      part([0, 1.6, 0], m => { m.tube([0, 0, 0], [0, 0.09, 0], 0.075, 0.03, 8, GOLD); ball(m, 0, 0, 0, 0.022, 0.022, 0.022, DEEP, 0) }, (o, t) => { const u = t % 7; o.rotation.z = u < 1 ? Math.sin(u * 34) * 0.5 * (1 - u) : 0 }),
    ],
  },
  // The judge: an owl on a stump with a rulebook, which turns its head as far as only owls can. One tile, and best against a wall.
  'green owl': {
    still(m, _, r) {
      m.tube([0, 0, 0], [0, 0.1, 0], 0.4, 0.3, 9, lit(BARK, 0.85)); m.tube([0, 0.1, 0], [0, 0.82, 0], 0.3, 0.26, 9, BARK); disc(m, 0, 0.825, 0, 0.26, HEART, undefined, 12, 0.26); m.tube([-0.2, 0.55, 0.1], [-0.52, 0.86, 0.12], 0.06, 0.035, 6, BARK); for (let i = 0; i < 5; i++) leafOf(m, [-0.5 + r() * 0.1, 0.86 + r() * 0.08, 0.14], [-0.16 + r() * 0.22, -0.12, 0.14], 0.06, [0, 0.4, 0.9], LEAF[i % 2])
      m.box(-0.23, 0.3, 0.27, 0.46, 0.24, 0.03, DEEP); word(m, 'JUDGE', 0, 0.36, 0.304, 0.021, CREAM)
      owl(m, 0, 0.83, 0, 1.15, TAWNY); m.box(0.12, 0.83, 0.17, 0.24, 0.06, 0.17, RED); m.box(0.13, 0.84, 0.18, 0.235, 0.04, 0.165, CREAM)
      // A collar of black and white, as marshals have.
      for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.2 - 0.03, 1.46, Math.sin(a) * 0.17 - 0.03, 0.06, 0.07, 0.06, i % 2 ? INK : WHITE) }
    },
    parts: () => { const turn = (o: Loose, t: number) => { const u = t % 13; o.rotation.y = u < 7 ? Math.sin(t * 0.9) * 0.5 : u < 8 ? ease(u - 7) * TAU : 0; o.rotation.z = u > 10 && u < 12.5 ? Math.sin(((u - 10) / 2.5) * Math.PI) * 0.45 : 0 }; return [
      part([0, 1.5, 0], m => owlHead(m, 1.15, TAWNY), turn), part([0, 1.5, 0], lids(1.15, TAWNY), (o, t) => { turn(o, t); o.visible = t % 4.3 < 0.16 || (t % 13 > 9 && t % 13 < 9.2) }),
    ] },
  },
  // A toadstool with a table about its foot, cups on it, and a kettle. Three tiles by two, against the wall.
  'green tea': {
    still(m, _, r) {
      m.tube([0, 0, -0.1], [0, 1.72, -0.1], 0.24, 0.17, 12, CREAM); m.tube([0, 1.24, -0.1], [0, 1.32, -0.1], 0.36, 0.17, 12, lit(CREAM, 0.92)); m.tube([0, 1.68, -0.1], [0, 1.8, -0.1], 0.45, 1.24, 22, lit(CREAM, 0.82)); for (let i = 0; i < 22; i++) { const a = (i / 22) * TAU; m.tube([Math.cos(a) * 0.45, 1.67, -0.1 + Math.sin(a) * 0.45], [Math.cos(a) * 1.18, 1.77, -0.1 + Math.sin(a) * 1.18], 0.012, 0.012, 3, lit(CREAM, 0.68)) }
      m.soft(0, 1.8, -0.1, 1.26, 0.55, 1.05, RED, mid); for (let i = 0; i < 15; i++) { const a = i * 2.4, q = Math.sqrt((i + 0.4) / 15) * 0.94, y = Math.sqrt(1 - q * q); ball(m, Math.cos(a) * q * 1.26, 1.8 + 0.55 * y, -0.1 + Math.sin(a) * q * 1.05, 0.13, 0.05, 0.12, CREAM) }
      m.tube([0, 0.58, 0.02], [0, 0.65, 0.02], 0.98, 1.0, 22, PLANK); m.tube([0, 0.65, 0.02], [0, 0.66, 0.02], 0.9, 0.9, 22, hex('#e8d8b0')); for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + 0.8; m.tube([Math.cos(a) * 0.8, 0, Math.sin(a) * 0.7], [Math.cos(a) * 0.6, 0.6, Math.sin(a) * 0.55], 0.05, 0.05, 6, BARK) }
      for (const [x, z, c] of [[-0.62, 0.42, RED], [0.24, 0.74, YELLOW], [0.74, 0.32, hex('#3f86c8')]] as [number, number, RGB][]) { m.tube([x, 0.66, z], [x, 0.67, z], 0.12, 0.12, 10, WHITE); m.tube([x, 0.67, z], [x, 0.76, z], 0.05, 0.075, 9, c); disc(m, x, 0.762, z, 0.062, hex('#8a4a24'), undefined, 8, 0.062) }
      m.tube([-0.2, 0.66, 0.72], [-0.2, 0.68, 0.72], 0.17, 0.17, 12, WHITE); for (let i = 0; i < 5; i++) ball(m, -0.2 + Math.cos(i * 1.26) * 0.08, 0.72, 0.72 + Math.sin(i * 1.26) * 0.08, 0.05, 0.035, 0.05, HEART, 0)
      for (let i = 0; i < 3; i++) card(m, 0.46 + i * 0.03, 0.665 + i * 0.006, 0.62 - i * 0.04, some(r, FRAMES), i === 1)
      m.tube([0.0, 1.32, 0.62], [0.0, 1.76, 0.62], 0.008, 0.008, 3, DEEP); m.box(-0.07, 1.14, 0.55, 0.14, 0.18, 0.14, hex('#ffe28a'), 'glow'); m.box(-0.09, 1.11, 0.53, 0.18, 0.03, 0.18, DEEP); m.spire(-0.09, 1.32, 0.53, 0.18, 0.18, 0.1, DEEP)
      toadstool(m, 1.3, 0, 0.3, 0.8); toadstool(m, -1.32, 0, 0.2, 0.62, hex('#e8b04a')); toadstool(m, -1.16, 0, 0.4, 0.4)
    },
    parts: () => [
      part([-0.42, 0.66, 0.66], m => { const c = hex('#3f8f8c'); ball(m, 0, 0.1, 0, 0.13, 0.11, 0.12, c, 2); m.tube([0.1, 0.09, 0], [0.22, 0.19, 0], 0.035, 0.02, 6, c); hoop(m, -0.13, 0.11, 0, 0.06, 0.015, c, false, 8); m.tube([0, 0.2, 0], [0, 0.22, 0], 0.07, 0.04, 8, lit(c, 1.2)); ball(m, 0, 0.24, 0, 0.022, 0.022, 0.022, GOLD, 0) }, (o, t) => { const u = t % 5; o.rotation.z = u < 1.6 ? Math.sin(t * 40) * 0.05 * Math.sin((u / 1.6) * Math.PI) : 0 }),
      ...puffs(3, [-0.19, 0.9, 0.66], 0.6, 0.07, WHITE, 2.6, 0.12),
    ],
  },
  // Shelves in a hollow log, and somebody who goes through all of it. Three tiles along a wall.
  'green bookworm': {
    still(m, of, r) {
      shelves(m, 3, of, [0.12, 0.72, 1.32], 1.86); const books = ['#8a3a42', '#3f6a8a', '#c8a03a', '#4a7a4a', '#6a4a7a', '#b8683a'].map(hex)
      for (const y of [0.12, 0.72, 1.32]) for (let x = -1.34; x < 1.24;) { const w = 0.06 + r() * 0.07, h = 0.3 + r() * 0.14, c = lit(some(r, books), 0.85 + r() * 0.3); if (r() < 0.08) { x += 0.12; continue } m.box(x, y, -0.3, w - 0.008, h, 0.28, c); m.box(x, y + h * 0.72, -0.018, w - 0.008, 0.03, 0.005, GOLD); if (r() < 0.3) disc(m, x + w / 2, y + h * (0.3 + r() * 0.3), -0.015, 0.026, INK, undefined, 7); x += w }
      for (let i = 0; i < 12; i++) toadstool(m, -1.45 + r() * 0.12 + (i % 2) * 2.75, 0, -0.1 + r() * 0.2, 0.25 + r() * 0.3, some(r, [RED, hex('#e8b04a')]), 1, 0)
      for (let i = 0; i < 22; i++) leafOf(m, [-1.5 + i * 0.14, 1.97, -0.05], [(r() - 0.5) * 0.12, -0.14 - r() * 0.2, 0.1], 0.06, [0, 0.4, 0.9], lit(LEAF[i % 2], 0.9 + r() * 0.2))
      m.box(-0.5, 1.94, 0.03, 1, 0.24, 0.04, DEEP); word(m, 'QUIET', 0, 1.985, 0.074, 0.03, CREAM)
    },
    // It goes along the middle shelf and back, by inches: every other part of it stands up while the last ones catch up.
    parts: () => Array.from({ length: 7 }, (_, i) => part([0, 1.17, 0.13], m => {
      const c = i % 2 ? hex('#a8d05a') : hex('#8ab848'); ball(m, 0, 0, 0, 0.1, 0.095, 0.095, c); if (i) { ball(m, 0, -0.08, 0.05, 0.03, 0.03, 0.03, lit(c, 0.7), 0); return }
      ball(m, 0, 0.04, 0.01, 0.13, 0.125, 0.12, c, 2); for (const s of [-1, 1]) { hoop(m, s * 0.062, 0.06, 0.125, 0.052, 0.01, INK, false, 9); disc(m, s * 0.062, 0.06, 0.12, 0.045, WHITE, undefined, 9); disc(m, s * 0.062 + 0.01, 0.055, 0.128, 0.02, INK, undefined, 7); m.tube([s * 0.05, 0.14, 0], [s * 0.09, 0.25, 0.02], 0.012, 0.012, 4, DEEP); ball(m, s * 0.09, 0.26, 0.02, 0.025, 0.025, 0.025, RED, 0) } m.box(-0.03, -0.03, 0.12, 0.06, 0.012, 0.01, INK)
    }, (o, t) => { const long = 46, u = (t / long) % 1, there = u < 0.5, k = there ? u * 2 : 2 - u * 2, s = there ? 1 : -1, inch = t * 2.4; o.position.x = -0.62 + k * 1.24 + s * (0.42 - i * 0.15 + Math.sin(inch - i * 0.55) * 0.035); o.position.y += Math.max(0, Math.sin(inch - i * 0.95)) * (i ? 0.07 : 0.03); o.rotation.y = i ? 0 : s * 0.5 })),
  },
  // A swing on a bough, and whoever got there first. Two tiles, with one free before it.
  'green swing': {
    still(m, _, r) {
      for (const s of [-1, 1]) { m.tube([s * 0.92, 0, -0.1], [s * 0.8, 2.12, -0.05], 0.1, 0.075, 7, BARK); m.tube([s * 0.92, 0, -0.1], [s * 1.08, 0, 0.12], 0.08, 0.03, 5, BARK) }
      m.tube([-1.1, 2.06, -0.05], [1.12, 2.2, -0.05], 0.09, 0.065, 7, BARK); for (const [x, k] of [[-0.98, 0.3], [-0.5, 0.2], [0.3, 0.19], [0.98, 0.32]]) bush(m, r, LEAF, x, 2.28, -0.05, k, 22, 0.17)
      disc(m, 0, 0.012, 0.1, 0.62, lit(BARK, 0.9), undefined, 12, 0.3)
    },
    parts: () => [part([0, 2.1, -0.05], m => {
      for (const s of [-1, 1]) { m.tube([s * 0.34, 0, 0], [s * 0.34, -1.55, 0], 0.018, 0.018, 4, ROPE); hoop(m, s * 0.34, 0, 0, 0.09, 0.02, ROPE, false, 7) } m.box(-0.44, -1.58, -0.13, 0.88, 0.05, 0.26, PLANK)
      // A hedgehog.
      ball(m, 0, -1.37, -0.03, 0.2, 0.18, 0.18, hex('#6a4a34'), 2); for (let i = 0; i < 34; i++) { const a = i * 2.4, u = -0.1 + (i / 34) * 1.05, w = Math.sqrt(1 - u * u), d: V3 = [Math.cos(a) * w, u, Math.min(0.25, Math.sin(a) * w)]; m.tube([d[0] * 0.18, -1.37 + d[1] * 0.16, -0.05 + d[2] * 0.17], [d[0] * 0.29, -1.37 + d[1] * 0.27, -0.07 + d[2] * 0.26], 0.03, 0.002, 4, i % 3 ? DEEP : HEART) }
      ball(m, 0, -1.4, 0.12, 0.12, 0.11, 0.1, PALE, 2); ball(m, 0, -1.4, 0.225, 0.032, 0.028, 0.028, INK); for (const s of [-1, 1]) { m.box(s * 0.052 - 0.016, -1.36, 0.2, 0.032, 0.036, 0.014, INK); ball(m, s * 0.1, -1.29, 0.09, 0.04, 0.04, 0.02, TAWNY, 0); m.tube([s * 0.08, -1.52, 0.1], [s * 0.09, -1.55, 0.2], 0.035, 0.035, 5, PALE) }
    }, (o, t) => { o.rotation.x = Math.sin(t * 1.9) * 0.3 })],
  },
  // A great opening in the wall with the forest in it, and a line with a basket that goes over to the next tree. Five tiles along a wall.
  'green view': {
    still(m, _, r) {
      const x0 = -2.2, x1 = 2.2, y0 = 0.78, y1 = 2.42, w = x1 - x0, sky = ['#f8e8b0', '#d8eec8', '#a8dcf0', '#86c8ec'].map(hex)
      m.box(x0 - 0.1, 0, -0.38, w + 0.2, y0, 0.3, DEEP); for (let i = 0; i < 15; i++) { const u = x0 - 0.08 + (i * (w + 0.16)) / 15; m.box(u, 0, -0.08, (w + 0.16) / 15 - 0.02, y0 - 0.06, 0.03, lit(mix(PLANK, BARK, r() * 0.7), 0.85 + r() * 0.2)) }
      sky.forEach((c, i) => m.quad([x0, y0 + (i * (y1 - y0)) / 4, -0.38], [x1, y0 + (i * (y1 - y0)) / 4, -0.38], [x1, y0 + ((i + 1) * (y1 - y0)) / 4, -0.38], [x0, y0 + ((i + 1) * (y1 - y0)) / 4, -0.38], lit(c, 1.1))); disc(m, 1.1, y0 + 0.62, -0.376, 0.24, hex('#fff6c8'), 'glow', 18)
      const line = (n: number, y: number, k: number, z: number, c: RGB) => { for (let i = 0; i < n; i++) { const x = x0 + 0.1 + ((i + r() * 0.6) * (w - 0.3)) / n; disc(m, x, y + r() * 0.1, z + i * 0.0004, k * (0.8 + r() * 0.4), lit(c, 0.92 + r() * 0.14), undefined, 9) } m.quad([x0, y0, z], [x1, y0, z], [x1, y + 0.02, z], [x0, y + 0.02, z], lit(c, 0.94)) }
      line(12, y0 + 0.46, 0.2, -0.37, hex('#8ac0a0')); line(10, y0 + 0.28, 0.24, -0.355, hex('#5a9a6a')); line(9, y0 + 0.06, 0.26, -0.33, hex('#2f6a44'))
      // Next door: another tree, with another house in it.
      m.box(-1.56, y0, -0.348, 0.14, 0.8, 0.008, hex('#5a4030')); disc(m, -1.5, y0 + 1.0, -0.35, 0.42, hex('#4a8a4a'), undefined, 13); disc(m, -1.2, y0 + 0.86, -0.349, 0.24, hex('#5f9f50'), undefined, 11); m.box(-1.72, y0 + 0.72, -0.34, 0.46, 0.3, 0.01, hex('#b08650')); m.tri([-1.8, y0 + 1.02, -0.338], [-1.18, y0 + 1.02, -0.338], [-1.49, y0 + 1.26, -0.338], hex('#c8503a')); m.box(-1.62, y0 + 0.8, -0.328, 0.09, 0.12, 0.004, hex('#ffe28a'), 'glow'); m.box(-1.42, y0 + 0.72, -0.328, 0.1, 0.2, 0.004, DEEP)
      m.tube([-1.3, y0 + 1.12, -0.3], [2.2, y0 + 1.42, -0.3], 0.012, 0.012, 3, ROPE)
      // Its frame, of boughs, with leaves; and a spyglass on the sill.
      for (const [a, b, k] of [[[x0 - 0.02, 0, -0.16], [x0, y1 + 0.05, -0.16], 0.13], [[x1 + 0.02, 0, -0.16], [x1, y1 + 0.05, -0.16], 0.13], [[x0 - 0.15, y1 + 0.02, -0.16], [x1 + 0.15, y1 + 0.08, -0.16], 0.1], [[0.7, y0, -0.22], [0.66, y1, -0.22], 0.045], [[-0.72, y0, -0.22], [-0.68, y1, -0.22], 0.045]] as [V3, V3, number][]) m.tube(a, b, k, k * 0.85, 7, BARK)
      m.box(x0 - 0.1, y0 - 0.06, -0.3, w + 0.2, 0.07, 0.42, PLANK); for (let i = 0; i < 40; i++) { const u = i / 40, x = x0 - 0.05 + u * (w + 0.1); leafOf(m, [x, y1 + 0.14, -0.08], [(r() - 0.5) * 0.2, -0.16 - r() * (0.12 + 0.4 * Math.abs(u - 0.5) ** 1.5), 0.1], 0.07, [0, 0.35, 0.93], lit(LEAF[r() < 0.45 ? 1 : 0], 0.9 + r() * 0.25)) }
      m.tube([1.5, y0, -0.02], [1.5, y0 + 0.24, -0.02], 0.03, 0.03, 6, DEEP); m.tube([1.68, y0 + 0.2, 0.12], [1.42, y0 + 0.32, -0.1], 0.05, 0.06, 9, hex('#d8a34a')); m.tube([1.42, y0 + 0.32, -0.1], [1.26, y0 + 0.4, -0.24], 0.07, 0.08, 9, hex('#8a5a38')); pot(m, -1.86, y0, -0.04, 0.8); for (let i = 0; i < 7; i++) leafOf(m, [-1.86, y0 + 0.2, -0.04], [Math.cos(i * 0.9) * 0.16, 0.14 + (i % 3) * 0.05, Math.sin(i * 0.9) * 0.14 + 0.03], 0.035, [0, 0.4, 0.9], LEAF[i % 2])
    },
    parts: () => [
      part([0, 0.78, -0.29], m => { m.tube([0, 0, 0], [0, -0.16, 0], 0.008, 0.008, 3, DEEP); hoop(m, 0, 0, 0, 0.035, 0.012, INK, false, 6); m.box(-0.12, -0.3, -0.02, 0.24, 0.14, 0.07, hex('#c89a5a')); m.box(-0.13, -0.19, -0.025, 0.26, 0.03, 0.08, BARK); for (let i = 0; i < 3; i++) m.box(-0.09 + i * 0.065, -0.17, 0, 0.055, 0.08, 0.02, PACKS[i * 2]) }, (o, t) => { const u = ferry(t, 30, 0.2), x = -1.1 + u * 3.05; o.position.x = x; o.position.y += 1.12 + ((x + 1.3) / 3.5) * 0.3; o.rotation.z = Math.sin(t * 2.2) * 0.1; const k = 0.62 + u * 0.55; o.scale.set(k, k, 1) }),
      ...[0, 1, 2].map(i => part([0, 1.95 + i * 0.14, -0.374 + i * 0.001], m => { for (let j = 0; j < 4; j++) disc(m, -0.18 + j * 0.12, (j % 2) * 0.05, j * 0.0002, 0.1, hex('#ffffff'), undefined, 9) }, (o, t) => { const u = (t / (70 + i * 25) + i * 0.37) % 1; o.position.x = -1.95 + u * 3.9; o.scale.setScalar(Math.min(1, u * 8, (1 - u) * 8) * (1 - i * 0.18) + 0.001) })),
    ],
  },
  // A small tree that bears cards, in half a barrel, and a can that waters it. Three tiles by two.
  'green cardtree': {
    still(m, _, r) {
      m.tube([0, 0, 0], [0, 0.42, 0], 0.62, 0.72, 16, lit(PLANK, 0.85)); for (const y of [0.1, 0.32]) m.tube([0, y, 0], [0, y + 0.05, 0], 0.655 + y * 0.22, 0.665 + y * 0.22, 16, PEWTER); for (let i = 0; i < 16; i++) { const a = (i / 16) * TAU; m.tube([Math.cos(a) * 0.625, 0, Math.sin(a) * 0.625], [Math.cos(a) * 0.725, 0.42, Math.sin(a) * 0.725], 0.008, 0.008, 3, DEEP) } disc(m, 0, 0.425, 0, 0.66, hex('#4a3022'), undefined, 16, 0.66)
      const top: V3 = [0.05, 1.2, 0]; m.tube([0, 0.4, 0], [0.09, 0.8, 0], 0.13, 0.1, 8, BARK); m.tube([0.09, 0.8, 0], top, 0.1, 0.08, 8, BARK); for (let i = 0; i < 4; i++) { const a = i * 1.57 + 0.4; m.tube([0, 0.5, 0], [Math.cos(a) * 0.3, 0.42, Math.sin(a) * 0.3], 0.07, 0.03, 5, BARK) }
      m.box(-0.5, 0.42, 0.42, 0.03, 0.34, 0.03, DEEP); m.box(-0.72, 0.62, 0.45, 0.46, 0.24, 0.025, CREAM); word(m, 'RARE', -0.49, 0.69, 0.479, 0.024, INK); m.box(-0.7, 0.735, 0.482, 0.42, 0.018, 0.004, RED)
      // The one that waters, on its post; a basket for what is ripe; and what fell off early.
      m.tube([1.12, 0, -0.1], [1.12, 1.5, -0.1], 0.06, 0.045, 6, BARK); m.tube([1.12, 1.42, -0.1], [0.92, 1.5, -0.1], 0.03, 0.03, 5, BARK); m.tube([-1.12, 0, 0.12], [-1.12, 0.3, 0.12], 0.24, 0.3, 11, hex('#c89a5a')); m.tube([-1.12, 0.28, 0.12], [-1.12, 0.33, 0.12], 0.32, 0.32, 11, BARK); for (let i = 0; i < 7; i++) card(m, -1.12 + (r() - 0.5) * 0.3, 0.335 + i * 0.006, 0.12 + (r() - 0.5) * 0.26, some(r, FRAMES), r() < 0.5); for (let i = 0; i < 4; i++) card(m, [-0.5, 0.75, 0.9, -0.2][i], 0.008, [0.82, 0.55, 0.76, 0.86][i], some(r, FRAMES), i % 2 > 0)
    },
    parts: (_, r) => [
      ...[0, 1, 2].map(j => { const a = j * 2.1 + 0.5, at: V3 = [0.05 + Math.cos(a) * 0.05, 1.12 + j * 0.04, Math.sin(a) * 0.04]; return part(at, m => {
        for (let i = 0; i < 3; i++) { const b = a + (i - 1) * 0.62, u: V3 = [Math.cos(b) * (0.5 + (i % 2) * 0.16), 0.42 + (i % 2) * 0.26, Math.sin(b) * 0.46]; m.tube([0, 0, 0], u, 0.045, 0.02, 5, BARK); for (let k = 0; k < 6; k++) { const q = 0.45 + (k / 6) * 0.68, c = b + (r() - 0.5) * 1.1; hung(m, u[0] * q + Math.cos(c) * 0.17, u[1] * q + 0.14 + r() * 0.12, u[2] * q + Math.sin(c) * 0.17, (r() - 0.5) * 1.3, r() < 0.5 ? FRAMES[4] : some(r, FRAMES), 1 + r() * 0.2) } for (let k = 0; k < 9; k++) { const q = 0.4 + r() * 0.7; leafOf(m, [u[0] * q, u[1] * q + 0.06, u[2] * q], [(r() - 0.5) * 0.34, 0.02 + r() * 0.1, 0.05 + r() * 0.14], 0.055, [0, 0.6, 0.8], lit(LEAF[k % 2], 0.95 + r() * 0.2)) } }
      }, (o, t) => { o.rotation.z = Math.sin(t * 0.9 + j * 1.3) * 0.045; o.rotation.x = Math.sin(t * 0.7 + j) * 0.03 }) }),
      part([0.92, 1.46, -0.02], m => { const c = hex('#5a9a8a'); m.tube([0.02, -0.36, 0], [0.02, -0.12, 0], 0.13, 0.12, 10, c); m.tube([-0.08, -0.3, 0], [-0.32, -0.12, 0], 0.03, 0.025, 5, c); m.tube([-0.31, -0.13, 0], [-0.36, -0.09, 0], 0.03, 0.065, 8, lit(c, 1.15)); hoop(m, 0.02, -0.1, 0, 0.11, 0.014, lit(c, 0.8), false, 9) }, (o, t) => { const u = t % 8; o.rotation.z = u < 3 ? Math.sin(clip(u / 3) * Math.PI) * 0.6 : Math.sin(t * 1.4) * 0.04 }),
      ...Array.from({ length: 6 }, (_, i) => part([0.56, 1.2, -0.02], m => ball(m, 0, 0, 0, 0.018, 0.034, 0.018, hex('#a8e0f8'), 0), (o, t) => { const u = t % 8, f = (t * 1.6 + i / 6) % 1; o.visible = u > 0.8 && u < 2.5; o.position.y -= f * f * 0.75; o.position.x -= f * 0.12 + (i % 3) * 0.03 })),
    ],
  },
  // Pots in rows, and what comes up in them. Three tiles along a wall.
  'green pots': {
    still(m, of, r) {
      table(m, 2.8, 0.46, 0.62, PLANK, BARK); m.box(-1.36, 0.16, -0.22, 2.72, 0.05, 0.42, of.wood); for (const s of [-1, 1]) m.box(s * 1.34 - 0.04, 0.6, -0.3, 0.08, 0.86, 0.08, BARK); m.box(-1.4, 1.2, -0.36, 2.8, 0.05, 0.3, PLANK)
      const names = ['OAK', 'ELF', 'BEAR', 'ELK']; for (let i = 0; i < 4; i++) { const x = -1.08 + i * 0.6; if (i !== 2) { pot(m, x, 0.62, 0, 1.1); m.tube([x, 0.84, 0], [x, 0.95 + i * 0.05, 0], 0.014, 0.012, 4, MOSS); for (const s of [-1, 1]) leafOf(m, [x, 0.92, 0], [s * 0.16, 0.05, 0.05], 0.05, [0, 0.6, 0.8], LEAF[1]); if (i % 3 === 0) upright(m, x, 0.98, 0.04, FRAMES[i ? 0 : 4], 0.95) } m.box(x - 0.15, 0.625, 0.17, 0.3, 0.12, 0.02, CREAM); word(m, names[i], x, 0.65, 0.193, 0.015, INK) }
      for (let i = 0; i < 6; i++) { const x = -1.18 + i * 0.47; pot(m, x, 1.25, -0.2, 0.75 + r() * 0.25); for (let j = 0; j < 6; j++) { const a = j * 1.05; leafOf(m, [x, 1.42, -0.2], [Math.cos(a) * 0.13, 0.13 + r() * 0.13, Math.sin(a) * 0.08 + 0.04], 0.03 + r() * 0.02, [0, 0.4, 0.9], lit(LEAF[j % 2], 0.85 + r() * 0.35)) } if (i % 2) ball(m, x, 1.62, -0.18, 0.05, 0.05, 0.05, some(r, [PINK, YELLOW, RED, WHITE]), 0) }
      for (let i = 0; i < 4; i++) { const x = -1.1 + i * 0.66; if (i % 2) { m.box(x - 0.2, 0.21, -0.15, 0.4, 0.26, 0.28, hex('#d8c08a')); m.box(x - 0.13, 0.29, 0.132, 0.26, 0.1, 0.006, LEAF[0]) } else { pot(m, x, 0.21, 0, 1.1); pot(m, x, 0.32, 0, 1.12) } } m.tube([1.2, 0.62, 0.02], [1.2, 0.8, 0.02], 0.08, 0.09, 8, hex('#5a9a8a')); m.tube([1.12, 0.66, 0.06], [1.02, 0.82, 0.12], 0.02, 0.03, 5, hex('#5a9a8a'))
    },
    // One of them comes up while one looks, has a card for a moment, and starts again.
    parts: () => { const grown = (t: number) => (t % 14) / 14; return [
      part([0.12, 0.62, 0], m => pot(m, 0, 0, 0, 1.1), (o, t) => { const u = grown(t); o.rotation.z = u > 0.62 && u < 0.7 ? Math.sin(t * 50) * 0.07 : 0 }),
      part([0.12, 0.85, 0], m => { m.tube([0, 0, 0], [0, 0.22, 0], 0.016, 0.012, 4, MOSS); for (const s of [-1, 1]) leafOf(m, [0, 0.1, 0], [s * 0.17, 0.06, 0.05], 0.05, [0, 0.6, 0.8], LEAF[1]) }, (o, t) => { const u = grown(t), k = u < 0.6 ? ease(clip(u / 0.6)) : u > 0.94 ? 1 - clip((u - 0.94) / 0.05) : 1; o.scale.setScalar(k * 1.1 + 0.001) }),
      part([0.12, 1.08, 0.03], m => upright(m, 0, 0, 0, FRAMES[4], 1.15), (o, t) => { const u = grown(t), k = u < 0.68 ? 0 : u > 0.92 ? 1 - clip((u - 0.92) / 0.04) : clip((u - 0.68) / 0.04) * (1 + 0.25 * Math.sin(clip((u - 0.68) / 0.08) * Math.PI)); o.scale.setScalar(k + 0.001); o.visible = k > 0.01; o.rotation.z = Math.sin(t * 2) * 0.06 }),
    ] },
  },
  // Two owls at a game, in the middle of the day. Three tiles by two.
  'green night': {
    still(m, _, r) {
      m.tube([0, 0, 0], [0, 0.5, 0], 0.42, 0.34, 11, BARK); m.tube([0, 0.5, 0], [0, 0.58, 0], 0.72, 0.74, 18, DEEP); for (let i = 0; i < 5; i++) disc(m, 0, 0.584 + i * 0.002, 0, 0.72 - i * 0.14, lit(HEART, i % 2 ? 0.86 : 1), undefined, 18, 0.72 - i * 0.14)
      for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) card(m, s * 0.24, 0.596, -0.3 + i * 0.17, s < 0 ? FRAMES[4] : FRAMES[2], i === 2); for (let i = 0; i < 2; i++) card(m, s * 0.46, 0.596, -0.1 + i * 0.18, s < 0 ? FRAMES[4] : FRAMES[2]); m.tube([s * 1.12, 0, 0], [s * 1.12, 0.62, 0], 0.26, 0.2, 9, BARK); m.tube([s * 1.12, 0.62, -0.3], [s * 1.12, 0.62, 0.3], 0.07, 0.06, 7, lit(BARK, 1.15)) }
      m.tube([0, 0.59, -0.5], [0, 0.72, -0.5], 0.05, 0.045, 7, CREAM); m.box(-0.02, 0.73, -0.52, 0.04, 0.08, 0.04, hex('#ffd060'), 'glow'); for (let i = 0; i < 9; i++) { const x = (r() - 0.5) * 2.4, z = 0.42 + r() * 0.36; m.tri([x, 0.03, z], [x + 0.05, 0.035, z + 0.05], [x + 0.18, 0.03, z - 0.02], i % 2 ? PALE : ASH) }
      m.box(-0.42, 0.0, 0.7, 0.84, 0.26, 0.03, DEEP); m.box(-0.39, 0.03, 0.732, 0.78, 0.2, 0.005, CREAM); word(m, 'ASLEEP', 0, 0.08, 0.742, 0.026, INK)
    },
    parts: () => [...([[-1, TAWNY, 0], [1, ASH, 1.6]] as [number, RGB, number][]).flatMap(([s, c, late]) => {
      const nod = (o: Loose, t: number) => { o.rotation.y = -s * 0.95; o.position.y += Math.sin(t * 1.1 + late) * 0.018; o.rotation.x = 0.2 + Math.sin(t * 1.1 + late) * 0.06 }, awake = (t: number) => s < 0 && t % 9 > 5.4 && t % 9 < 7.2
      return [
        part([s * 1.12, 0.67, 0], m => { owl(m, 0, 0, 0, 1.15, c); for (let i = 0; i < 4; i++) hung(m, 0.05 + i * 0.05, 0.5 - Math.abs(i - 1.5) * 0.02, 0.27, (i - 1.5) * 0.12, hex('#8a5a38'), 0.8) }, (o, t) => { o.rotation.y = -s * 0.95; const k = 1 + Math.sin(t * 1.1 + late) * 0.02; o.scale.set(k, 1, k) }),
        part([s * 1.12, 1.32, 0], m => owlHead(m, 1.15, c), nod), part([s * 1.12, 1.32, 0], lids(1.15, c, [1]), nod), part([s * 1.12, 1.32, 0], lids(1.15, c, [-1]), (o, t) => { nod(o, t); o.visible = !awake(t) }),
      ]
    }), ...[0, 1, 2].map(i => part([1.12, 1.75, 0.1], m => letters(m, 'Z', 0, 0, 0, 0.034, CREAM, 'glow'), (o, t) => { const u = (t / 3.6 + i / 3) % 1; o.position.x += u * 0.25 + Math.sin(u * 7) * 0.05; o.position.y += u * 0.7; o.scale.setScalar(0.5 + u * 0.8); o.visible = u < 0.9 }))],
  },
  // A nest as wide as a bed, and one egg that is taking its time. Three tiles by two.
  'green nest': {
    still(m, _, r) {
      disc(m, 0, 0.02, 0, 1.3, lit(DEEP, 0.9), undefined, 22, 0.86); for (let i = 0; i < 190; i++) { const a = r() * TAU, b = a + 0.25 + r() * 0.4, y = 0.04 + r() * 0.46, k = 1.1 + y * 0.42 + (r() - 0.5) * 0.12, at = (q: number, u: number): V3 => [Math.cos(q) * k, u, Math.sin(q) * k * 0.66]; m.tube(at(a, y), at(b, y + (r() - 0.5) * 0.12), 0.034, 0.02, 3, lit(some(r, [ROPE, BARK, HEART, PLANK]), 0.75 + r() * 0.35)) }
      disc(m, 0, 0.2, 0, 1.16, lit(BARK, 0.7), undefined, 20, 0.76); for (let i = 0; i < 26; i++) { const a = r() * TAU, k = r(); m.soft(Math.cos(a) * k * 0.95, 0.24, Math.sin(a) * k * 0.6, 0.2, 0.05, 0.12, some(r, [CREAM, WHITE, hex('#d8e8c0')]), mid, 0, undefined, 14, 0) }
      ball(m, -0.78, 0.36, 0.1, 0.26, 0.12, 0.22, RED, 2); ball(m, 0.74, 0.36, 0.18, 0.27, 0.12, 0.22, hex('#3f86c8'), 2); for (const [x, y, z, i] of [[-1.05, 0.5, 0.42, 4], [0.95, 0.5, 0.48, 3], [0.3, 0.44, 0.7, 1]]) upright(m, x, y, z, FRAMES[i], 1.1); hung(m, -0.4, 0.42, 0.79, 0.1, FRAMES[4], 1.2); m.tube([1.24, 0.3, -0.1], [1.3, 0.95, -0.1], 0.025, 0.02, 4, BARK); m.box(1.02, 0.86, -0.08, 0.6, 0.2, 0.025, CREAM); word(m, 'SOON', 1.32, 0.905, -0.052, 0.024, INK)
    },
    parts: () => { const c = hex('#a8d8c8'), rock = (o: Loose, t: number) => { const u = t % 6.5; o.rotation.z = u < 1.5 ? Math.sin(u * 16) * 0.13 * (1.5 - u) : 0; o.position.y += u < 0.25 ? Math.sin((u / 0.25) * Math.PI) * 0.09 : 0 }; return [
      part([0, 0.24, -0.08], m => { turned(m, [[0.2, 0], [0.38, 0.14], [0.44, 0.36], [0.41, 0.58], [0.3, 0.8], [0.16, 0.92], [0, 0.97]], c, 18); for (let i = 0; i < 16; i++) { const a = i * 2.4, y = 0.12 + ((i * 7) % 16) * 0.045, k = 0.44 * Math.sqrt(Math.max(0.1, 1 - ((y - 0.38) / 0.62) ** 2)); ball(m, Math.cos(a) * k, y, Math.sin(a) * k, 0.045, 0.045, 0.045, hex('#5fa890'), 0) } const crack: V3[] = [[-0.2, 0.62, 0.36], [-0.1, 0.54, 0.41], [-0.02, 0.64, 0.4], [0.09, 0.55, 0.41], [0.18, 0.62, 0.37]]; for (let i = 0; i < 4; i++) m.tube(crack[i], crack[i + 1], 0.012, 0.012, 3, INK) }, rock),
    ] },
  },
  // A hive of straw with its shelf of honey, and those who work here. Two tiles along a wall.
  'green hive': {
    still(m, of) {
      shelves(m, 2, of, [0.1, 0.62], 0.62, 0.56); for (let i = 0; i < 6; i++) jar(m, -0.72 + i * 0.29, 0.1, -0.02 - (i % 2) * 0.12, 1.25, lit(HONEY, 0.85 + (i % 3) * 0.13)); m.box(-0.94, 0.42, 0.21, 1.88, 0.2, 0.03, DEEP); word(m, 'HONEY', 0, 0.45, 0.244, 0.028, HONEY)
      const y = 0.7, x = -0.32; for (let i = 0; i < 8; i++) { const a = Math.sqrt(Math.max(0, 1 - (i / 8.2) ** 2)) * 0.42; m.tube([x, y + i * 0.1, -0.08], [x, y + i * 0.1 + 0.1, -0.08], a, Math.sqrt(Math.max(0, 1 - ((i + 1) / 8.2) ** 2)) * 0.42 + 0.03, 14, lit(hex('#d8a850'), i % 2 ? 0.88 : 1.04)) } disc(m, x, y + 0.16, 0.345, 0.075, INK, undefined, 10); m.box(x - 0.13, y + 0.02, 0.3, 0.26, 0.03, 0.12, BARK)
      jar(m, 0.34, 0.69, -0.02, 1.5, HONEY); jar(m, 0.62, 0.69, -0.1, 1.2, lit(HONEY, 0.85)); m.tube([0.34, 1.04, -0.02], [0.44, 1.24, 0.02], 0.016, 0.016, 4, BARK); m.box(0.5, 0.69, 0.06, 0.26, 0.02, 0.16, CREAM); card(m, 0.63, 0.712, 0.14, FRAMES[4]); ball(m, 0.63, 0.725, 0.14, 0.05, 0.012, 0.06, HONEY)
    },
    parts: () => Array.from({ length: 6 }, (_, i) => part([-0.32, 1.1, 0.1], m => { ball(m, 0, 0, 0, 0.05, 0.036, 0.036, YELLOW); m.tube([-0.012, 0, 0], [0.012, 0, 0], 0.041, 0.041, 7, INK); ball(m, 0.045, 0.005, 0, 0.026, 0.026, 0.026, INK, 0); for (const s of [-1, 1]) { m.tri([0, 0.03, s * 0.01], [-0.04, 0.09, s * 0.07], [0.03, 0.09, s * 0.06], WHITE); m.tri([0, 0.03, s * 0.01], [0.03, 0.09, s * 0.06], [-0.04, 0.09, s * 0.07], WHITE) } }, (o, t) => { const a = t * (1.1 + (i % 3) * 0.35) * (i % 2 ? 1 : -1) + i * 1.05, k = 0.5 + (i % 3) * 0.16; o.position.x += Math.cos(a) * k * (i % 2 ? 1.35 : 1); o.position.z += Math.max(0.16, Math.sin(a) * k * 0.6 + 0.2); o.position.y += Math.sin(t * 2.1 + i * 2) * 0.22 + (i - 2) * 0.09; o.rotation.y = -a - (i % 2 ? Math.PI / 2 : -Math.PI / 2) })),
  },
  // Three snails on a course of three tiles, who started some time ago.
  'green snails': {
    still(m) {
      m.box(-1.42, 0, -0.42, 2.84, 0.3, 0.84, BARK); m.box(-1.38, 0.3, -0.38, 2.76, 0.03, 0.76, MOSS); for (const z of [-0.4, -0.14, 0.12, 0.38]) m.box(-1.42, 0.3, z - 0.015, 2.84, 0.07, 0.03, HEART); for (let j = 0; j < 3; j++) for (let i = 0; i < 12; i++) m.box(-1.36 + i * 0.23, 0.33, -0.27 + j * 0.26 - 0.1, 0.012, 0.006, 0.2, lit(MOSS, 0.8))
      for (let i = 0; i < 2; i++) for (let j = 0; j < 6; j++) m.box(1.12 + i * 0.07, 0.332, -0.38 + j * 0.126, 0.07, 0.006, 0.126, (i + j) % 2 ? INK : WHITE)
      for (const z of [-0.44, 0.44]) m.tube([1.16, 0, z], [1.16, 1.02, z], 0.03, 0.025, 5, DEEP); m.box(1.12, 0.84, -0.44, 0.04, 0.2, 0.88, CREAM)
      m.box(-1.2, 0.05, 0.42, 1.3, 0.2, 0.02, CREAM); letters(m, 'ROUND 1', -1.12, 0.09, 0.445, 0.026, INK); for (let i = 0; i < 9; i++) toadstool(m, 0.3 + i * 0.12, 0, 0.5 + (i % 2) * 0.05, 0.24 + (i % 3) * 0.08, i % 3 ? RED : hex('#e8b04a'), 1, 0)
    },
    parts: () => [...RACERS.map(([n, c, long, from], i) => part([-1.1, 0.33, -0.27 + i * 0.26], m => snail(m, 0.92, c, n), (o, t) => { const u = (t / long + from) % 1; o.position.x += u * 2.2; const k = 1 + Math.sin(t * 1.6 + i * 2) * 0.045; o.scale.set(k, 2 - k, 1) })), part([1.16, 1.02, -0.44], m => { m.tri([0, -0.02, 0], [0.32, -0.1, 0], [0, -0.2, 0], RED); m.tri([0, -0.02, 0], [0, -0.2, 0], [0.32, -0.1, 0], RED); m.tube([0, -0.2, 0], [0, 0.03, 0], 0.012, 0.012, 4, DEEP) }, (o, t) => { o.position.y += 0.18; o.rotation.y = -0.3 + Math.sin(t * 2.4) * 0.35 })],
  },
  // A clock that a woodpecker has moved into. One tile, along a wall.
  'green clock': {
    still(m, _, r) {
      m.box(-0.36, 0, -0.38, 0.72, 0.16, 0.5, DEEP); m.tube([0, 0.16, -0.14], [0, 1.72, -0.14], 0.33, 0.27, 11, BARK); m.box(-0.14, 0.42, 0.09, 0.28, 0.62, 0.07, DEEP); m.box(-0.11, 0.45, 0.155, 0.22, 0.56, 0.01, INK)
      m.tube([0, 1.36, 0.08], [0, 1.36, 0.16], 0.27, 0.27, 16, HEART); disc(m, 0, 1.36, 0.165, 0.23, CREAM, undefined, 18); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.19 - 0.012, 1.36 + Math.sin(a) * 0.19 - 0.012, 0.167, 0.024, 0.024, 0.005, i % 3 ? BARK : RED) }
      m.tube([-0.12, 1.7, -0.12], [-0.3, 2.16, -0.1], 0.13, 0.05, 6, BARK); m.tube([0.12, 1.7, -0.12], [0.24, 2.0, -0.1], 0.12, 0.05, 6, BARK); bush(m, r, LEAF, -0.3, 2.2, -0.08, 0.26, 22, 0.17); bush(m, r, LEAF, 0.26, 2.08, -0.08, 0.2, 18, 0.15); for (let i = 0; i < 6; i++) disc(m, -0.05 + r() * 0.24, 1.72 + r() * 0.05, 0.12 + i * 0.001, 0.018, INK, undefined, 6)
    },
    parts: () => [
      part([0, 1.36, 0.175], m => m.box(-0.012, -0.03, 0, 0.024, 0.19, 0.008, INK), (o, t) => { o.rotation.z = -t * 0.105 }), part([0, 1.36, 0.185], m => m.box(-0.016, -0.02, 0, 0.032, 0.12, 0.008, INK), (o, t) => { o.rotation.z = 0.7 - t * 0.00875 }),
      part([0, 1.0, 0.18], m => { m.tube([0, 0, 0], [0, -0.4, 0], 0.01, 0.01, 4, GOLD); ball(m, 0, -0.44, 0, 0.07, 0.085, 0.04, NUT); ball(m, 0, -0.385, 0, 0.075, 0.035, 0.045, DEEP) }, (o, t) => { o.rotation.z = Math.sin(t * 3.14) * 0.2 }),
      part([0.36, 1.5, 0.05], m => { m.tube([0.02, -0.16, 0], [0.05, 0.14, 0], 0.085, 0.07, 8, INK); ball(m, 0.035, 0.0, 0.03, 0.06, 0.14, 0.06, WHITE); ball(m, 0.03, 0.2, 0, 0.085, 0.08, 0.075, WHITE); ball(m, 0.05, 0.26, 0, 0.09, 0.06, 0.055, RED); m.tube([-0.03, 0.2, 0], [-0.2, 0.18, 0], 0.028, 0.004, 5, hex('#e8b04a')); m.box(0.0, 0.2, 0.066, 0.028, 0.028, 0.012, INK); m.tube([0.03, -0.14, 0], [-0.02, -0.34, 0], 0.05, 0.02, 5, INK) }, (o, t) => { const u = t % 5; o.rotation.z = u < 1.4 ? Math.max(0, Math.sin(u * 38)) * 0.42 - 0.1 : -0.1 + Math.sin(t * 1.2) * 0.04 }),
    ],
  },
  // What has been won here: carved, for the most part, by the winners. Three tiles along a wall.
  'green prizes': {
    still(m, of, r) {
      shelves(m, 3, of, [0.12, 0.74, 1.32], 1.8); row(m, -1.34, 0.12, -0.28, 2.6, r, PACKS, 0.3, 0.4)
      // A hedgehog of pine, cups turned from a bough, a leaf in gold, and a snail for the last to finish.
      const cup = (x: number, y: number, k: number, c: RGB) => { m.box(x - 0.09 * k, y, -0.2, 0.18 * k, 0.06 * k, 0.18 * k, DEEP); turned(m, [[0.03 * k, y + 0.06 * k], [0.03 * k, y + 0.14 * k], [0.1 * k, y + 0.2 * k], [0.13 * k, y + 0.36 * k]], c, 9, x, -0.11); for (const s of [-1, 1]) hoop(m, x + s * 0.13 * k, y + 0.27 * k, -0.11, 0.055 * k, 0.014 * k, c, false, 7) }
      cup(-1.12, 0.74, 1, HEART); cup(-0.72, 0.74, 0.8, lit(NUT, 1.1)); cup(-0.38, 0.74, 0.62, HEART); m.box(0.0, 0.74, -0.2, 0.3, 0.05, 0.2, DEEP); m.tube([0.15, 0.79, -0.1], [0.15, 0.94, -0.1], 0.015, 0.015, 4, GOLD); for (const [a, b] of [[-0.16, 0.12], [0.16, 0.12], [0, 0.24]]) leafOf(m, [0.15, 0.93, -0.09], [a, b, 0.02], 0.07, [0, 0.1, 1], GOLD)
      m.box(0.48, 0.74, -0.2, 0.3, 0.05, 0.2, DEEP); for (let i = 0; i < 12; i++) { const a = (i / 12) * Math.PI; m.tube([0.63, 0.86, -0.1], [0.63 + Math.cos(a) * 0.17, 0.86 + Math.sin(a) * 0.17, -0.1], 0.03, 0.004, 4, i % 2 ? BARK : HEART) } ball(m, 0.5, 0.84, -0.08, 0.07, 0.05, 0.05, HEART); m.box(0.46, 0.85, -0.035, 0.02, 0.02, 0.01, INK)
      m.box(0.92, 0.74, -0.22, 0.4, 0.05, 0.22, DEEP); m.tube([1.1, 0.93, -0.17], [1.1, 0.93, -0.05], 0.12, 0.12, 11, HEART); disc(m, 1.1, 0.93, -0.045, 0.08, NUT, undefined, 10); ball(m, 1.12, 0.81, -0.1, 0.18, 0.03, 0.06, HEART); m.tube([1.25, 0.82, -0.1], [1.3, 0.95, -0.1], 0.03, 0.025, 5, HEART)
      for (let i = 0; i < 6; i++) { const x = -1.14 + i * 0.45, c = [YELLOW, PEWTER, hex('#c8803a')][i % 3]; for (const s of [-1, 1]) m.tri([x, 1.42, -0.05], s > 0 ? [x + 0.1, 1.32, -0.045] : [x - 0.02, 1.32, -0.045], s > 0 ? [x + 0.02, 1.32, -0.045] : [x - 0.1, 1.32, -0.045], c); for (let j = 0; j < 8; j++) { const a = (j / 8) * TAU; leafOf(m, [x, 1.52, -0.05], [Math.cos(a) * 0.13, Math.sin(a) * 0.13, 0.01], 0.05, [0, 0, 1], lit(c, 0.9 + (j % 2) * 0.2)) } disc(m, x, 1.52, -0.02, 0.055, CREAM, undefined, 9); letters(m, String(i + 1), x - 0.02, 1.49, -0.015, 0.012, INK) }
      // Antlers over all of it, with a card stuck on.
      ball(m, 0, 1.94, -0.26, 0.17, 0.12, 0.08, BARK); for (const s of [-1, 1]) { const p: V3[] = [[s * 0.08, 1.96, -0.2], [s * 0.4, 2.06, -0.18], [s * 0.72, 2.3, -0.18]]; m.tube(p[0], p[1], 0.045, 0.036, 6, PALE); m.tube(p[1], p[2], 0.036, 0.012, 6, PALE); m.tube(p[1], [s * 0.44, 2.36, -0.16], 0.03, 0.008, 5, PALE); m.tube([s * 0.56, 2.18, -0.18], [s * 0.84, 2.16, -0.14], 0.026, 0.008, 5, PALE) } hung(m, 0.44, 2.4, -0.13, 0.15, FRAMES[3], 1.2)
    },
  },
  // What a thing is worth today, in other things. Two tiles along a wall.
  'green board': {
    still(m, _, r) {
      for (const s of [-1, 1]) m.tube([s * 0.8, 0, -0.18], [s * 0.76, 2.1, -0.24], 0.065, 0.05, 6, BARK); const n = 16, k = (i: number): V3 => { const a = (i / n) * TAU; return [Math.sign(Math.cos(a)) * Math.abs(Math.cos(a)) ** 0.5 * 0.92, 1.36 + Math.sign(Math.sin(a)) * Math.abs(Math.sin(a)) ** 0.6 * 0.66 * (1 + 0.04 * Math.sin(i * 2.7)), -0.13] }
      for (let i = 0; i < n; i++) { const a = k(i), b = k(i + 1), f = (p: V3, u: number, z: number): V3 => [p[0] * u, 1.36 + (p[1] - 1.36) * u, z]; m.quad([a[0], a[1], -0.25], a, b, [b[0], b[1], -0.25], BARK); m.quad(f(a, 0.94, -0.12), a, b, f(b, 0.94, -0.12), BARK); m.tri([0, 1.36, -0.12], f(a, 0.94, -0.12), f(b, 0.94, -0.12), HEART) }
      word(m, 'TODAY', 0, 1.74, -0.105, 0.03, RED); const lines: [string, string][] = [['1 BEAR', '2 ELVES'], ['1 WURM', '9 ELVES'], ['1 ELF', '1 NUT']]; lines.forEach(([a, b], i) => { const y = 1.47 - i * 0.23; letters(m, a, -0.78, y, -0.105, 0.025, DEEP); letters(m, '-', -0.07, y, -0.105, 0.026, DEEP); m.box(-0.07, y + 0.085, -0.107, 0.07, 0.014, 0.003, DEEP); letters(m, b, 0.1, y, -0.105, 0.025, DEEP) })
      for (let i = 0; i < 9; i++) leafOf(m, [-0.9 + i * 0.22, 2.02 + Math.sin(i) * 0.03, -0.16], [(r() - 0.5) * 0.24, 0.13 + r() * 0.06, 0.02], 0.06, [0, 0.35, 0.93], lit(LEAF[i % 2], 1)); m.box(-0.5, 0.0, -0.1, 1, 0.34, 0.36, lit(PLANK, 0.9)); m.box(-0.45, 0.06, 0.262, 0.9, 0.22, 0.01, BARK); word(m, 'NUTS', 0, 0.1, 0.278, 0.026, CREAM); for (let i = 0; i < 14; i++) { const x = -0.38 + r() * 0.76, z = -0.02 + r() * 0.2; ball(m, x, 0.37, z, 0.05, 0.055, 0.05, NUT, 0); ball(m, x, 0.41, z, 0.052, 0.025, 0.052, DEEP, 0) }
    },
  },
  // What one eats up here, and a pot of it on the fire. Three tiles along a wall.
  'green larder': {
    still(m, of, r) {
      m.box(-1.42, 0, -0.38, 2.84, 0.66, 0.58, of.wood); for (let i = 0; i < 4; i++) { m.box(-1.36 + i * 0.69, 0.08, 0.2, 0.63, 0.48, 0.012, lit(of.wood, 1.16)); ball(m, -0.8 + i * 0.69, 0.34, 0.225, 0.025, 0.025, 0.02, of.dark, 0) } m.box(-1.46, 0.66, -0.4, 2.92, 0.06, 0.66, HEART)
      m.box(-1.4, 1.34, -0.4, 1.9, 0.05, 0.28, of.wood); for (const x of [-1.3, 0.4]) m.box(x - 0.03, 1.14, -0.38, 0.06, 0.2, 0.2, of.dark); for (let i = 0; i < 7; i++) jar(m, -1.26 + i * 0.27, 1.39, -0.25, 0.9 + r() * 0.35, some(r, [HONEY, hex('#a83a5a'), hex('#7a3a8a'), hex('#8ab848'), hex('#c8783a')]))
      // A berry pie with a lattice, mushrooms on sticks, nut brittle, and a cheese with one bite out of it.
      m.tube([-1.06, 0.72, 0], [-1.06, 0.79, 0], 0.2, 0.24, 14, HEART); disc(m, -1.06, 0.792, 0, 0.21, hex('#7a2f5a'), undefined, 14, 0.21); for (let i = -1; i < 2; i++) { m.box(-1.25, 0.795, i * 0.1 - 0.018, 0.38, 0.018, 0.036, HEART); m.box(-1.06 + i * 0.1 - 0.018, 0.8, -0.19, 0.036, 0.018, 0.38, HEART) }
      for (let i = 0; i < 4; i++) { const x = -0.62 + i * 0.11; m.tube([x, 0.72, 0.02], [x + 0.02, 1.08, -0.06], 0.009, 0.009, 4, ROPE); for (let j = 0; j < 3; j++) ball(m, x + 0.008 + j * 0.004, 0.83 + j * 0.1, -0.01 - j * 0.02, 0.05, 0.036, 0.05, j % 2 ? hex('#c8783a') : PALE) } m.box(-0.72, 0.72, -0.08, 0.6, 0.06, 0.2, of.dark)
      m.box(0.0, 0.72, -0.1, 0.36, 0.03, 0.26, PEWTER); for (let i = 0; i < 6; i++) { m.box(0.02 + (i % 3) * 0.112, 0.75, -0.08 + Math.floor(i / 3) * 0.12, 0.1, 0.045, 0.105, HONEY); ball(m, 0.07 + (i % 3) * 0.112, 0.8, -0.03 + Math.floor(i / 3) * 0.12, 0.026, 0.02, 0.026, DEEP, 0) }
      m.tube([0.95, 0.72, -0.08], [0.95, 0.76, -0.08], 0.3, 0.3, 12, PEWTER); for (let i = 0; i < 4; i++) m.box(0.95 + Math.cos(i * 1.57 + 0.4) * 0.16 - 0.03, 0.76, -0.08 + Math.sin(i * 1.57 + 0.4) * 0.16 - 0.03, 0.06, 0.07, 0.06, hex('#ff8a3a'), 'glow')
      for (let i = 0; i < 4; i++) { const x = 0.7 + i * 0.2; m.tube([x, 2.0, -0.3], [x, 1.76 - (i % 2) * 0.1, -0.24], 0.012, 0.012, 3, ROPE); for (let j = 0; j < 3; j++) ball(m, x + (j - 1) * 0.045, 1.7 - (i % 2) * 0.1 - (j % 2) * 0.08, -0.22, 0.06, 0.055, 0.055, i % 2 ? hex('#c8783a') : hex('#e8dcc0')) } m.tube([0.56, 2.0, -0.3], [1.44, 2.02, -0.3], 0.03, 0.03, 5, BARK)
    },
    parts: () => [
      part([0.95, 0.83, -0.08], m => { turned(m, [[0.12, 0], [0.24, 0.06], [0.26, 0.2], [0.22, 0.28], [0.24, 0.31]], hex('#4a4a54'), 12); disc(m, 0, 0.29, 0, 0.21, hex('#7a9a3a'), undefined, 12, 0.21); for (let i = 0; i < 5; i++) ball(m, Math.cos(i * 2.4) * 0.1, 0.295, Math.sin(i * 2.4) * 0.1, 0.045, 0.025, 0.045, i % 2 ? hex('#c8783a') : PALE, 0); for (const s of [-1, 1]) hoop(m, s * 0.25, 0.2, 0, 0.045, 0.014, INK, false, 7) }, (o, t) => { o.rotation.z = Math.sin(t * 23) * 0.012 }),
      part([0.95, 1.12, -0.08], m => { m.tube([0, -0.1, 0], [0.12, 0.34, 0], 0.016, 0.014, 4, HEART) }, (o, t) => { o.position.x += Math.cos(t * 1.7) * 0.09; o.position.z += Math.sin(t * 1.7) * 0.09; o.rotation.y = -t * 1.7 }), ...puffs(4, [0.95, 1.2, -0.08], 0.75, 0.1, hex('#eef4e0'), 3.4, 0.14),
    ],
  },
  // Somebody large who has put a head through the wall to see what everybody is doing. Three tiles along a wall.
  'green wurm': {
    still(m, _, r) {
      // The leaves are torn about it.
      for (let i = 0; i < 54; i++) { const a = (i / 54) * TAU, k = 0.86 + r() * 0.3; leafOf(m, [Math.cos(a) * k * 1.08, 1.24 + Math.sin(a) * k * 0.9, -0.3], [Math.cos(a) * 0.24, Math.sin(a) * 0.24, Math.sin(a) > -0.2 ? 0.03 : 0.2 + r() * 0.16], 0.1, [0, Math.sin(a) > -0.2 ? 0.1 : 0.3, 0.95], lit(LEAF[r() < 0.4 ? 1 : 0], 0.75 + r() * 0.4)) } for (let i = 0; i < 22; i++) { const a = (i / 22) * TAU; m.tri([0, 1.24, -0.32], [Math.cos(a) * 0.98, 1.24 + Math.sin(a) * 0.84, -0.32], [Math.cos(a + 0.29) * 0.98, 1.24 + Math.sin(a + 0.29) * 0.84, -0.32], hex('#1a2a1c')) }
      for (let i = 0; i < 12; i++) { const x = (r() - 0.5) * 2.6; leafOf(m, [x, 0.02, -0.1 + r() * 0.5], [0.16 * (r() - 0.5) + 0.08, 0.02, 0.16], 0.06, [0, 1, 0], lit(LEAF[i % 2], 0.9)) }
      // Its bowl, and what is left of a shelf that had been here.
      turned(m, [[0.2, 0], [0.42, 0.16], [0.46, 0.26]], hex('#8a5a38'), 14, 0.0, 0.16); disc(m, 0, 0.25, 0.16, 0.42, hex('#4a3022'), undefined, 14, 0.42); for (let i = 0; i < 5; i++) ball(m, Math.cos(i * 1.3) * 0.22, 0.32, 0.16 + Math.sin(i * 1.3) * 0.18, 0.13, 0.12, 0.13, i % 2 ? hex('#a8d06a') : hex('#d8e8a0')); m.box(-0.29, 0, 0.6, 0.58, 0.17, 0.025, DEEP); word(m, 'GUEST', 0, 0.035, 0.63, 0.02, CREAM)
      for (const s of [-1, 1]) { m.box(s * 1.24 - 0.17, 0, -0.3, 0.34, 0.5, 0.4, PLANK); m.box(s * 1.24 - 0.2, 0.5, -0.33, 0.4, 0.05, 0.46, HEART); m.tube([s * 1.24, 0.55, -0.1], [s * 1.24, 0.68, -0.1], 0.05, 0.05, 7, DEEP); m.box(s * 1.24 - 0.06, 0.68, -0.16, 0.12, 0.16, 0.12, hex('#ffe28a'), 'glow'); m.spire(s * 1.24 - 0.08, 0.84, -0.18, 0.16, 0.16, 0.1, DEEP) }
    },
    parts: () => { const c = hex('#5f9f3a'), pale = hex('#d8d890'), sway = (o: Loose, t: number) => { o.rotation.y = Math.sin(t * 0.55) * 0.24; o.position.y += Math.sin(t * 0.9) * 0.04; o.rotation.z = Math.sin(t * 0.43) * 0.05 }, chew = (t: number) => (t % 9 < 5 ? Math.abs(Math.sin(t * 2.6)) : 0.12); return [
      part([0, 1.24, -0.3], m => {
        for (let i = 0; i < 3; i++) m.tube([0, 0.02, i * 0.12 - 0.05], [0, 0.03, i * 0.12 + 0.09], 0.62 - i * 0.03, 0.55 - i * 0.03, 18, lit(c, i % 2 ? 0.78 : 0.95)); m.soft(0, 0.12, 0.42, 0.56, 0.4, 0.42, c, mid); m.soft(0, 0.06, 0.7, 0.44, 0.24, 0.24, lit(c, 1.12), mid)
        for (const s of [-1, 1]) { ball(m, s * 0.3, 0.42, 0.56, 0.17, 0.16, 0.13, lit(c, 1.1), 2); eye(m, s * 0.3, 0.44, 0.695, 0.125, hex('#e8b020')); disc(m, s * 0.29, 0.44, 0.712, 0.045, INK, undefined, 8); disc(m, s * 0.13, 0.15, 0.932, 0.045, lit(c, 0.45), undefined, 9); m.tube([s * 0.36, 0.42, 0.28], [s * 0.62, 0.74, 0.12], 0.08, 0.01, 6, PALE); for (let i = 0; i < 3; i++) m.tube([s * (0.09 + i * 0.12), -0.1, 0.86 - i * 0.06], [s * (0.09 + i * 0.12), -0.21, 0.88 - i * 0.06], 0.035, 0.004, 5, WHITE) }
        for (let i = 0; i < 4; i++) m.tube([0, 0.5 - i * 0.02, 0.42 - i * 0.16], [0, 0.72 - i * 0.03, 0.34 - i * 0.16], 0.09, 0.005, 5, hex('#c8a03a')); for (let i = 0; i < 6; i++) ball(m, Math.cos(i * 2.4) * 0.3, 0.3 + (i % 3) * 0.05, 0.5 - (i % 2) * 0.2, 0.07, 0.04, 0.07, lit(c, 0.7), 0)
      }, sway),
      part([0, 1.24, -0.3], m => { m.soft(0, -0.2, 0.5, 0.42, 0.15, 0.4, pale, mid); m.soft(0, -0.13, 0.52, 0.34, 0.08, 0.34, hex('#a8404a'), mid); for (const s of [-1, 1]) for (let i = 0; i < 2; i++) m.tube([s * (0.16 + i * 0.13), -0.14, 0.8 - i * 0.08], [s * (0.16 + i * 0.13), -0.04, 0.82 - i * 0.08], 0.032, 0.004, 5, WHITE); for (let i = 0; i < 4; i++) leafOf(m, [0.2 - i * 0.05, -0.08, 0.86], [0.12 - i * 0.05, -0.18, 0.08], 0.05, [0, 0.2, 1], LEAF[1]) }, (o, t) => { sway(o, t); o.position.y -= chew(t) * 0.1 }),
      part([0, 1.24, -0.3], m => { for (const s of [-1, 1]) { disc(m, s * 0.3, 0.44, 0.735, 0.135, lit(c, 1.2), undefined, 12); m.box(s * 0.3 - 0.09, 0.41, 0.738, 0.18, 0.02, 0.006, INK) } }, (o, t) => { sway(o, t); o.visible = t % 4.7 < 0.2 }),
    ] },
  },
  // Somebody asleep between two saplings. Two tiles.
  'green hammock': {
    still(m, _, r) { for (const s of [-1, 1]) { m.tube([s * 1.3, 0, 0], [s * 1.24, 1.6, 0], 0.09, 0.06, 6, BARK); bush(m, r, LEAF, s * 1.24, 1.74, 0, 0.36, 34, 0.17); m.tube([s * 1.26, 1.25, 0], [s * 1.1, 1.17, 0], 0.02, 0.02, 4, ROPE) } m.box(-0.9, 0, 0.32, 0.2, 0.07, 0.12, hex('#8a3a42')); m.box(-0.62, 0, 0.36, 0.12, 0.07, 0.2, hex('#8a3a42')); m.tube([0.8, 0, 0.3], [0.8, 0.1, 0.3], 0.05, 0.06, 8, WHITE) },
    parts: () => [part([0, 1.17, 0], m => {
      const n = 10, at = (i: number, s: number): V3 => { const t = i / n; return [-1.1 + t * 2.2, -Math.sin(t * Math.PI) * 0.62, s * 0.34 * Math.sin(Math.min(1, Math.min(t, 1 - t) * 5) * 1.57)] }
      for (let i = 0; i < n; i++) { const c = i % 2 ? CREAM : hex('#d8704a'); m.quad(at(i, 1), at(i + 1, 1), at(i + 1, -1), at(i, -1), c); m.quad(at(i, -1), at(i + 1, -1), at(i + 1, 1), at(i, 1), lit(c, 0.7)) }
      ball(m, 0.1, -0.46, 0, 0.55, 0.16, 0.24, hex('#5a7a9a'), 2); ball(m, -0.55, -0.28, 0, 0.17, 0.16, 0.17, hex('#c98f63'), 2); m.box(-0.7, -0.16, -0.15, 0.3, 0.04, 0.3, hex('#8a3a42')); m.box(-0.69, -0.17, -0.14, 0.28, 0.015, 0.28, CREAM); m.tube([0.6, -0.4, 0.1], [0.85, -0.26, 0.12], 0.07, 0.06, 6, DEEP); m.tube([0.05, -0.55, 0.3], [0.02, -0.92, 0.38], 0.05, 0.04, 5, hex('#5a7a9a')); ball(m, 0.02, -0.95, 0.38, 0.05, 0.05, 0.05, hex('#c98f63')); for (let i = 0; i < 3; i++) card(m, 0.0 + i * 0.16, -0.29, 0.02 + (i % 2) * 0.05, FRAMES[i + 2], i === 1)
    }, (o, t) => { o.rotation.x = Math.sin(t * 1.25) * 0.16 })],
  },
  // For the children who built this room: a horn to speak through, a rope to come down by, and the rules. Two tiles along a wall.
  'green rules': {
    still(m, _, r) {
      m.box(-0.9, 0.9, -0.36, 1.3, 1.16, 0.05, lit(PLANK, 1.1)); for (const y of [0.98, 1.92]) m.box(-0.96, y, -0.31, 1.42, 0.09, 0.03, BARK); const lines = ['NO', 'GROWN', 'UPS']; lines.forEach((l, i) => word(m, l, -0.25 + (i % 2) * 0.05, 1.68 - i * 0.24, -0.305, 0.036, [RED, hex('#2f5fa8'), RED][i]))
      m.tube([0.72, 0, -0.2], [0.72, 1.1, -0.2], 0.05, 0.05, 6, BARK); m.tube([0.72, 1.1, -0.2], [0.72, 1.2, 0.02], 0.05, 0.06, 7, PEWTER); m.tube([0.72, 1.2, 0.02], [0.72, 1.24, 0.24], 0.06, 0.19, 12, PEWTER); disc(m, 0.72, 1.24, 0.235, 0.15, INK, undefined, 12); m.box(-0.8, 0, -0.34, 1.1, 0.5, 0.42, lit(hex('#3f86c8'), 0.85)); m.box(-0.84, 0.5, -0.36, 1.18, 0.07, 0.48, PLANK); letters(m, 'KEEP', -0.52, 0.18, 0.09, 0.034, CREAM); for (let i = 0; i < 9; i++) m.box(-0.74 + r() * 0.9, 0.57, -0.26 + r() * 0.24, 0.07, 0.07, 0.07, some(r, [RED, YELLOW, WHITE, hex('#3f86c8')])); toadstool(m, 0.16, 0.57, -0.1, 0.6)
    },
    parts: () => [part([-0.42, 0.57, -0.08], m => { m.tube([0, 0, 0], [0, 0.05, 0], 0.1, 0.1, 8, PEWTER); m.box(-0.05, 0.05, -0.04, 0.1, 0.16, 0.08, hex('#c8a03a')); ball(m, 0, 0.27, 0, 0.07, 0.07, 0.065, PALE); m.tube([0, 0.32, 0], [0, 0.42, 0], 0.06, 0.002, 7, RED); for (const s of [-1, 1]) m.tube([s * 0.05, 0.17, 0], [s * 0.15, 0.22, 0.02], 0.02, 0.016, 4, hex('#c8a03a')) }, (o, t) => { o.rotation.y = Math.floor(t * 2) * 0.55; o.position.y += (t * 2) % 1 < 0.2 ? 0.015 : 0 })],
  },
}
