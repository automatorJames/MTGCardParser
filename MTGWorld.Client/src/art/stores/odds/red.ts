import { hoop, part, type Part, puffs, turned, wheel } from '../../towns/kit.ts'
import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { hash2 } from '../../../world/rng.ts'
import { candle, card, CREAM, disc, FRAMES, game, GOLD, INK, letters, long, PACKS, row, sign, some, type V3 } from '../kit.ts'
import { BLUE, BONE, GREEN, mid, type Odd, PEWTER, RED, shelves, SKIN, skull, stool, table, TAU, WHITE, YELLOW } from './kit.ts'

// What stands in the card shops of the red lands alone (world/shops/lands/red.ts): the smiths' things first, and then the goblins'.
// What goes by the clock here does so in rounds: beat says how far one is into its round, and which round it is.

const IRON = hex('#4c4a54'), STEEL = hex('#8c8c98'), SOOT = hex('#4a3438'), EMBER = hex('#c84416'), HOT = hex('#f07a24'), CORE = hex('#ffd860'), BRASS = hex('#d8983a'), TEAL = hex('#3f8f8c'), STEAM = hex('#d8d0cc'), SMOKE = hex('#8a7c7c'), RAW = hex('#c08a54')
const beat = (t: number, round: number, off = 0): [number, number] => { const n = Math.floor((t + off) / round); return [t + off - n * round, n] }
const ease = (u: number) => { const v = Math.max(0, Math.min(1, u)); return v * v * (3 - 2 * v) }
/** Flames that stand at a spot, so wide and so high. */
const blaze = (n: number, at: V3, wide: number, high: number, seed = 0): Part[] => Array.from({ length: n }, (_, i) => part([at[0] + (n < 2 ? 0 : (i / (n - 1) - 0.5) * wide), at[1], at[2] + (i % 2) * 0.05], m => { const k = 0.55 + hash2(i, seed, 3) * 0.45, w = (wide / Math.max(2, n)) * 0.8; m.tube([0, 0, 0], [0, high * k, 0], w, 0, 5, HOT, 'glow'); m.tube([0, 0, w * 0.6], [0.01, high * k * 0.6, w * 0.5], w * 0.55, 0, 5, CORE, 'glow') }, (o, t) => { const u = Math.floor(t * 9 + i * 1.7); o.scale.set(1 + hash2(u, i, 5) * 0.2, 0.8 + hash2(u, i, 6) * 0.45, 1); o.rotation.z = (hash2(u, i, 7) - 0.5) * 0.22 }))
const chains = (m: Model, a: V3, b: V3, c: RGB = STEEL) => { const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) / 0.12); for (let i = 0; i < n; i++) { const p = (t: number): V3 => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; m.tube(p(i / n), p((i + 0.8) / n), i % 2 ? 0.028 : 0.017, i % 2 ? 0.028 : 0.017, 4, c) } }
const keg = (m: Model, x: number, z: number, h: number, k: number, c: RGB, y = 0) => { m.tube([x, y, z], [x, y + h / 2, z], k * 0.86, k, 10, c); m.tube([x, y + h / 2, z], [x, y + h, z], k, k * 0.86, 10, c); for (const u of [0.18, 0.76]) m.tube([x, y + h * u, z], [x, y + h * (u + 0.07), z], k * 0.985, k * 0.985, 10, IRON) }
const coals = (m: Model, x: number, y: number, z: number, w: number, d: number, n: number, r: () => number) => { m.box(x - w / 2, y - 0.02, z - d / 2, w, 0.02, d, EMBER, 'glow'); for (let i = 0; i < n; i++) m.soft(x + (r() - 0.5) * (w - 0.08), y + 0.01, z + (r() - 0.5) * (d - 0.06), 0.055 + r() * 0.03, 0.05, 0.05, r() < 0.55 ? hex('#3a262a') : r() < 0.5 ? HOT : hex('#8a3420'), r, 0, undefined, 14, 1) }
/** A helmet that has been through something, on whatever is at that height. */
function helm(m: Model, x: number, y: number, z: number, k: number, c: RGB, kind: number) {
  m.tube([x, y, z], [x, y + 0.12 * k, z], 0.17 * k, 0.17 * k, 10, c); m.soft(x, y + 0.12 * k, z, 0.17 * k, 0.16 * k, 0.17 * k, lit(c, 1.08), mid, 0, undefined, 14, 1); m.tube([x, y + 0.09 * k, z], [x, y + 0.13 * k, z], 0.182 * k, 0.182 * k, 10, lit(c, 0.7))
  m.box(x - 0.1 * k, y + 0.02 * k, z + 0.15 * k, 0.2 * k, 0.05 * k, 0.03 * k, INK)
  if (kind === 0) for (const s of [-1, 1]) { m.tube([x + s * 0.15 * k, y + 0.15 * k, z], [x + s * 0.3 * k, y + 0.2 * k, z], 0.05 * k, 0.04 * k, 6, BONE); m.tube([x + s * 0.3 * k, y + 0.2 * k, z], [x + s * 0.33 * k, y + 0.38 * k, z], 0.04 * k, 0.004, 6, BONE) }
  else if (kind === 1) { m.tube([x, y + 0.26 * k, z], [x, y + 0.4 * k, z], 0.02 * k, 0.02 * k, 5, GOLD); for (let i = 0; i < 4; i++) m.soft(x, y + 0.42 * k - i * 0.02 * k, z - i * 0.07 * k, 0.05 * k, 0.08 * k, 0.06 * k, RED, mid, 0, undefined, 14, 1) }
  else if (kind === 2) candle(m, x, y + 0.27 * k, z, 0.1 * k)
  else m.tube([x, y + 0.26 * k, z], [x, y + 0.36 * k, z], 0.05 * k, 0.002, 6, lit(c, 1.3))
}
/** A die by its middle, with pips on the three sides that are seen. */
function die(m: Model, k: number, c: RGB, ink: RGB, skin?: 'glow') {
  m.box(-k / 2, -k / 2, -k / 2, k, k, k, c, skin)
  const pip = (u: number, v: number, on: 0 | 1 | 2 | 3 | 4 | 5) => { const a = u * k * 0.27, b = v * k * 0.27, e = k / 2, q = k * 0.09, f = 0.004; if (on === 0) m.box(a - q, e, b - q, q * 2, f, q * 2, ink); else if (on === 1) m.box(a - q, b - q, e, q * 2, q * 2, f, ink); else if (on === 2) m.box(e, a - q, b - q, f, q * 2, q * 2, ink); else if (on === 3) m.box(a - q, -e - f, b - q, q * 2, f, q * 2, ink); else if (on === 4) m.box(a - q, b - q, -e - f, q * 2, q * 2, f, ink); else m.box(-e - f, a - q, b - q, f, q * 2, q * 2, ink) }
  ;[[[-1, -1], [1, 1], [0, 0]], [[-1, -1], [1, 1], [-1, 1], [1, -1], [0, 0]], [[-1, 1], [1, -1]], [[-1, -1], [1, 1], [-1, 1], [1, -1]], [[0, 0]], [[-1, -1], [1, 1], [-1, 1], [1, -1], [-1, 0], [1, 0]]].forEach((all, on) => { for (const [u, v] of all) pip(u, v, on as 0) })
}

const SMITHS: Record<string, Odd> = {
  // Two tiles by one, along the wall. It is still ringing from the last time.
  gong: {
    still(m, of) {
      for (const s of [-1, 1]) { m.box(s * 0.92 - 0.2, 0, -0.32, 0.4, 0.1, 0.64, IRON); m.box(s * 0.92 - 0.07, 0.1, -0.08, 0.14, 2.1, 0.16, of.wood); m.box(s * 0.92 - 0.09, 0.5, -0.1, 0.18, 0.07, 0.2, STEEL); m.tube([s * 0.92, 2.28, 0], [s * 1.12, 2.55, 0], 0.07, 0.01, 6, of.cloth) }
      m.box(-1.08, 2.16, -0.1, 2.16, 0.14, 0.2, of.wood); m.box(-1.1, 2.3, -0.12, 2.2, 0.05, 0.24, of.cloth); m.box(-0.86, 0.1, -0.03, 1.72, 0.07, 0.07, IRON)
      sign(m, 'WON? HIT IT', 0, 2.36, -0.04, 0.034, CREAM, of.dark, RED)
      // The beater, which has been mended more often than the gong.
      m.tube([0.84, 0.1, 0.32], [0.66, 0.98, 0.2], 0.025, 0.025, 5, RAW); m.soft(0.65, 1.03, 0.19, 0.11, 0.11, 0.11, CREAM, mid, 0, undefined, 14, 1); m.tube([0.77, 0.45, 0.28], [0.73, 0.62, 0.26], 0.035, 0.035, 5, WHITE)
    },
    parts: () => [part([0, 2.2, 0], m => {
      for (const s of [-1, 1]) chains(m, [s * 0.42, 0, 0], [s * 0.4, -0.42, 0])
      m.tube([0, -0.98, -0.05], [0, -0.98, 0.05], 0.7, 0.7, 26, lit(BRASS, 0.8)); disc(m, 0, -0.98, 0.052, 0.69, lit(BRASS, 0.86), undefined, 26); disc(m, 0, -0.98, 0.056, 0.58, BRASS, undefined, 24); disc(m, 0, -0.98, 0.06, 0.4, lit(BRASS, 1.14), undefined, 20); disc(m, 0, -0.98, 0.064, 0.36, BRASS, undefined, 20)
      m.soft(0, -0.98, 0.05, 0.15, 0.15, 0.07, lit(BRASS, 1.3), mid, 0, undefined, 14, 1); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.49 - 0.025, -0.98 + Math.sin(a) * 0.49 - 0.025, 0.06, 0.05, 0.05, 0.02, lit(BRASS, 1.35)) }
      // A crack, and a plate riveted over the worst of it.
      let p: V3 = [0.26, -0.5, 0.07]; for (const q of [[0.3, -0.62, 0.07], [0.22, -0.7, 0.07], [0.29, -0.84, 0.07]] as V3[]) { m.tube(p, q, 0.012, 0.012, 3, INK); p = q }
      m.box(-0.5, -1.36, 0.06, 0.26, 0.18, 0.02, STEEL); for (const [u, v] of [[-0.48, -1.34], [-0.29, -1.34], [-0.48, -1.23], [-0.29, -1.23]]) m.box(u, v, 0.08, 0.03, 0.03, 0.01, IRON)
    }, (o, t) => { const [u] = beat(t, 13); o.rotation.x = Math.sin(u * 5) * Math.exp(-u * 0.32) * 0.3; o.position.x += Math.sin(u * 41) * Math.exp(-u * 0.9) * 0.02 })],
  },
  // Three by two. The top is on a hinge, the hinge is on a spring, and what is on it is nailed down.
  flip: {
    still(m, of) {
      m.box(-1.3, 0, -0.75, 2.6, 0.02, 1.7, of.dark); for (let i = 0; i < 13; i++) m.box(-1.3 + i * 0.2, 0.02, 0.86, 0.1, 0.006, 0.09, i % 2 ? INK : YELLOW)
      for (const s of [-1, 1]) { m.box(s * 0.88 - 0.06, 0, -0.52, 0.12, 0.62, 0.12, IRON); m.box(s * 0.88 - 0.06, 0, 0.36, 0.12, 0.52, 0.12, IRON); m.box(s * 0.88 - 0.05, 0.1, -0.45, 0.1, 0.08, 0.86, IRON); hoop(m, s * 0.6, 0.2, -0.36, 0.09, 0.025, STEEL, true, 8); hoop(m, s * 0.6, 0.3, -0.36, 0.09, 0.025, STEEL, true, 8); hoop(m, s * 0.6, 0.4, -0.36, 0.09, 0.025, STEEL, true, 8) }
      m.tube([-0.95, 0.62, -0.46], [0.95, 0.62, -0.46], 0.045, 0.045, 7, STEEL); wheelOn(m, 1.04, 0.62, -0.46)
      sign(m, 'BE ANGRY HERE', 0, 0.12, 0.5, 0.029, YELLOW, INK, INK)
    },
    parts: () => [
      part([0, 0.66, -0.46], m => {
        m.box(-0.98, 0, -0.04, 1.96, 0.07, 1.0, RAW); m.box(-0.9, 0.07, 0.04, 1.8, 0.012, 0.84, hex('#3f7a5a')); m.box(-0.98, -0.06, 0.88, 1.96, 0.08, 0.08, IRON)
        const g = [7, 2, 5]; game(m, 0, 0.085, 0.46, () => (g[0] = (g[0] * 37 + 11) % 101) / 101, true); m.tube([-0.72, 0.07, 0.7], [-0.72, 0.22, 0.7], 0.07, 0.07, 8, STEEL); m.box(0.62, 0.08, 0.68, 0.22, 0.1, 0.16, PACKS[1]); for (const [x, z] of [[-0.42, 0.46], [0.42, 0.46], [-0.17, 0.3], [0.17, 0.6]]) m.box(x - 0.012, 0.09, z - 0.012, 0.024, 0.03, 0.024, PEWTER)
        // From below it is a table that has been told about this before.
        letters(m, 'AGAIN?', -long('AGAIN?', 0.05) / 2, 0.02, 0.965, 0.0001, CREAM)
      }, (o, t) => { const [u] = beat(t, 8); o.rotation.x = u < 0.22 ? -1.95 * (u / 0.22) : u < 0.5 ? -1.95 + Math.sin((u - 0.22) * 11) * 0.16 : u < 1.6 ? -1.95 : u < 4.2 ? -1.95 * (1 - ease((u - 1.6) / 2.6)) : Math.sin((u - 4.2) * 24) * Math.exp(-(u - 4.2) * 5) * 0.03 }),
      ...Array.from({ length: 6 }, (_, i) => part([0, 0.8, 0], m => { m.box(-0.07, -0.004, -0.1, 0.14, 0.008, 0.2, FRAMES[i % 5]); m.box(-0.045, 0.005, -0.07, 0.09, 0.003, 0.07, CREAM) }, (o, t) => { const [u, n] = beat(t, 8), v = u - 0.1, h = 1.9 * v - 1.5 * v * v; o.visible = v > 0 && h > -0.72; o.position.x += (hash2(i, n, 1) - 0.5) * 1.6 * v; o.position.y += h; o.position.z += (-0.1 - hash2(i, n, 2) * 0.5) * v; o.rotation.x = v * (5 + i); o.rotation.z = v * (3 - i) })),
    ],
  },
  // One tile: water for whatever is too hot, which is mostly heads.
  quench: {
    still(m, of) {
      keg(m, 0, 0, 0.78, 0.42, of.wood); disc(m, 0, 0.72, 0, 0.35, BLUE, undefined, 14, 0.35); disc(m, 0.05, 0.724, 0.05, 0.2, lit(BLUE, 1.4), undefined, 10, 0.12); m.tube([0, 0.72, 0], [0, 0.8, 0], 0.39, 0.39, 12, of.metal); m.tube([0, 0.721, 0], [0, 0.722, 0], 0.35, 0.35, 12, BLUE)
      disc(m, 0, 0.802, 0, 0.35, lit(BLUE, 0.9), undefined, 14, 0.35); disc(m, 0.06, 0.806, 0.06, 0.2, lit(BLUE, 1.35), undefined, 10, 0.1); sign(m, 'HEADS', 0, 0.24, 0.4, 0.03, CREAM, of.dark, INK); m.box(0.28, 0.74, 0.12, 0.2, 0.02, 0.3, WHITE); m.box(0.4, 0.44, 0.26, 0.06, 0.32, 0.16, WHITE)
    },
    parts: () => puffs(4, [0, 0.85, 0], 1.3, 0.16, STEAM, 4, 0.16),
  },
  // Two tiles, along the wall: a brass horn that goes out through it.
  horn: {
    still(m, of) {
      m.box(-0.8, 0, -0.36, 1.6, 0.4, 0.5, of.dark); m.box(-0.84, 0.4, -0.38, 1.68, 0.05, 0.56, of.wood); m.tube([-0.3, 0.45, -0.1], [-0.3, 0.9, -0.1], 0.05, 0.05, 6, IRON)
      m.tube([-0.3, 1.02, 0.5], [-0.3, 1.0, 0.06], 0.4, 0.13, 16, BRASS); m.tube([-0.3, 1.02, 0.52], [-0.3, 1.02, 0.47], 0.43, 0.43, 18, lit(BRASS, 1.25)); disc(m, -0.3, 1.02, 0.525, 0.36, hex('#3a2424'), undefined, 16); disc(m, -0.3, 1.02, 0.53, 0.18, INK, undefined, 12)
      const run: V3[] = [[-0.3, 1.0, 0.06], [-0.3, 1.0, -0.14], [0.1, 1.05, -0.2], [0.5, 1.2, -0.2], [0.62, 1.6, -0.2], [0.62, 2.1, -0.22], [0.5, 2.3, -0.42]]; for (let i = 1; i < run.length; i++) { m.tube(run[i - 1], run[i], 0.12, 0.12, 9, lit(BRASS, i % 2 ? 0.92 : 1.05)); hoop(m, ...run[i], 0.05, 0.09, lit(BRASS, 1.2), false, 5) }
      sign(m, 'SHOUT HERE', -0.34, 1.62, -0.36, 0.029, CREAM, of.dark, INK); for (let i = 0; i < 3; i++) m.box(0.2 + i * 0.16, 0.45, 0.0, 0.1, 0.12, 0.1, [RED, YELLOW, WHITE][i])
    },
    parts: () => puffs(3, [-0.3, 1.02, 0.55], 0.7, 0.08, STEAM, 2.6, 0.5),
  },
  // One tile: a sack that has had it coming since round one.
  sack: {
    still(m, of) { m.box(-0.4, 0, -0.36, 0.8, 0.09, 0.72, IRON); m.box(-0.36, 0.09, -0.3, 0.13, 2.1, 0.13, of.wood); m.box(-0.38, 2.1, -0.32, 0.95, 0.13, 0.17, of.wood); m.tube([-0.26, 1.6, -0.24], [0.1, 2.12, -0.24], 0.04, 0.04, 5, of.wood); for (let i = 0; i < 3; i++) m.box(-0.1 + i * 0.14, 0.09, 0.2 - i * 0.05, 0.09, 0.03, 0.12, FRAMES[i + 1]) },
    parts: () => [part([0.32, 2.1, -0.2], m => { chains(m, [0, 0, 0], [0, -0.4, 0]); const c = hex('#c8a878'); m.tube([0, -0.5, 0], [0, -0.4, 0], 0.2, 0.05, 9, lit(c, 0.8)); turned(m, [[0.2, -0.5], [0.25, -0.8], [0.27, -1.2], [0.22, -1.42], [0.05, -1.48]], c, 11); m.tube([0, -0.58, 0], [0, -0.54, 0], 0.225, 0.22, 11, RED); for (const s of [-1, 1]) { disc(m, s * 0.09, -0.86, 0.262, 0.045, INK, undefined, 8); m.quad([s * 0.09 - 0.06, -0.8 + (s < 0 ? 0.05 : 0), 0.266], [s * 0.09 + 0.06, -0.8 + (s > 0 ? 0.05 : 0), 0.266], [s * 0.09 + 0.06, -0.77 + (s > 0 ? 0.05 : 0), 0.266], [s * 0.09 - 0.06, -0.77 + (s < 0 ? 0.05 : 0), 0.266], INK) } m.box(-0.08, -1.04, 0.268, 0.16, 0.025, 0.006, INK); m.box(0.08, -1.24, 0.24, 0.12, 0.12, 0.03, TEAL); m.box(-0.2, -1.32, 0.2, 0.1, 0.1, 0.03, RED) }, (o, t) => { const [u] = beat(t, 5), k = Math.exp(-u * 0.55); o.rotation.z = Math.sin(u * 3.6) * 0.42 * k; o.rotation.x = Math.sin(u * 2.9) * 0.12 * k; o.rotation.y = Math.sin(u * 1.3) * 0.5 * k })],
  },
  // Three tiles, along the wall: what is left of cards, in jars, with their names on.
  urns: {
    still(m, of, r) {
      shelves(m, 3, of, [0.14, 0.72, 1.28], 1.9, 0.44)
      for (let j = 0; j < 3; j++) for (let i = 0; i < 7; i++) {
        const x = -1.16 + i * 0.385 + (r() - 0.5) * 0.04, y = [0.14, 0.72, 1.28][j], k = 0.105 + r() * 0.025, h = 0.24 + r() * 0.1
        if ((i + j * 3) % 8 === 5) { turned(m, [[0.05, y], [0.12, y + 0.12], [0.09, y + 0.26], [0.12, y + 0.3]], [TEAL, RED, BRASS][j], 9, x, -0.14); continue }
        m.tube([x, y, -0.14], [x, y + h, -0.14], k, k, 9, hex('#b8c4c8')); m.tube([x, y + 0.02, -0.14], [x, y + 0.06 + r() * 0.12, -0.14], k * 1.03, k * 1.03, 9, r() < 0.2 ? HOT : lit(hex('#6a6068'), 0.7 + r() * 0.7), r() < 0.12 ? 'glow' : undefined); m.tube([x, y + h, -0.14], [x, y + h + 0.05, -0.14], k * 0.8, k * 0.8, 8, some(r, [RAW, RED, of.dark])); m.box(x - 0.07, y + h * 0.5, k - 0.135, 0.14, 0.08, 0.008, CREAM); m.box(x - 0.045, y + h * 0.5 + 0.03, k - 0.126, 0.09, 0.018, 0.003, INK)
      }
      sign(m, 'THEY BURNED WELL', 0, 1.99, -0.32, 0.034, SOOT, BRASS, CORE, 'glow'); candle(m, -1.25, 1.97, -0.16, 0.18); candle(m, 1.25, 1.97, -0.16, 0.12)
    },
    parts: () => puffs(2, [0.4, 1.7, 0], 0.9, 0.07, SMOKE, 3.4, 0.16),
  },
  // Two by two: under a glass bell, a card that has been on fire since the shop opened.
  relic: {
    still(m, of) {
      m.tube([0, 0, 0], [0, 0.1, 0], 0.95, 0.92, 18, SOOT, 'brick'); m.tube([0, 0.1, 0], [0, 0.2, 0], 0.72, 0.68, 16, IRON); m.tube([0, 0.2, 0], [0, 0.72, 0], 0.36, 0.44, 12, lit(SOOT, 1.4), 'brick'); m.tube([0, 0.72, 0], [0, 0.82, 0], 0.52, 0.52, 18, BRASS); disc(m, 0, 0.826, 0, 0.46, of.cloth, undefined, 18, 0.46); disc(m, 0, 0.83, 0, 0.24, INK, undefined, 14, 0.24)
      m.box(-0.36, 0.3, 0.4, 0.72, 0.24, 0.03, BRASS); letters(m, 'STILL HOT', -long('STILL HOT', 0.019) / 2, 0.375, 0.434, 0.019, INK); m.tube([0, 1.82, 0], [0, 1.9, 0], 0.05, 0.05, 8, BRASS); m.soft(0, 1.92, 0, 0.055, 0.055, 0.055, BRASS, mid, 0, undefined, 14, 1)
      for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU + Math.PI / 4, x = Math.cos(a) * 0.86, z = Math.sin(a) * 0.86; m.tube([x, 0, z], [x, 0.5, z], 0.028, 0.022, 6, BRASS); m.soft(x, 0.53, z, 0.045, 0.045, 0.045, BRASS, mid, 0, undefined, 14, 1); const b = a + TAU / 4, X = Math.cos(b) * 0.86, Z = Math.sin(b) * 0.86, u: V3 = [(x + X) / 2 * 1.04, 0.32, (z + Z) / 2 * 1.04]; m.tube([x, 0.47, z], u, 0.02, 0.02, 5, RED); m.tube(u, [X, 0.47, Z], 0.02, 0.02, 5, RED) }
    },
    parts: () => [
      part([0, 1.24, 0], m => { m.box(-0.15, -0.2, -0.008, 0.3, 0.4, 0.016, INK); for (const s of [-1, 1]) { m.box(-0.125, -0.175, s * 0.011 - 0.003, 0.25, 0.35, 0.006, FRAMES[3]); m.box(-0.09, 0.0, s * 0.015 - 0.003, 0.18, 0.13, 0.006, CORE, 'glow'); m.box(-0.09, -0.14, s * 0.015 - 0.003, 0.18, 0.1, 0.006, CREAM) } m.tri([0.02, 0.21, 0.02], [0.16, 0.02, 0.02], [0.16, 0.21, 0.02], INK); m.tri([0.16, 0.02, -0.02], [0.02, 0.21, -0.02], [0.16, 0.21, -0.02], INK); m.tube([0.03, 0.18, 0], [0.15, 0.04, 0], 0.012, 0.012, 4, HOT, 'glow') }, (o, t) => { o.position.y += Math.sin(t * 1.2) * 0.04; o.rotation.y = Math.sin(t * 0.5) * 0.7 }),
      ...blaze(1, [0.1, 1.42, 0], 0.12, 0.2, 4),
      ...Array.from({ length: 5 }, (_, i) => part([0, 0.9, 0], m => m.box(-0.012, -0.012, -0.012, 0.024, 0.024, 0.024, CORE, 'glow'), (o, t) => { const u = (t * 0.3 + i * 0.21) % 1; o.position.x += Math.sin(i * 2.4 + t) * 0.2; o.position.z += Math.cos(i * 1.7 + t * 0.8) * 0.16; o.position.y += u * 0.8 })),
      part([0, 0.83, 0], m => { m.tube([0, 0, 0], [0, 0.72, 0], 0.4, 0.4, 18, WHITE); m.tube([0, 0.72, 0], [0, 0.92, 0], 0.4, 0.26, 18, WHITE); m.tube([0, 0.92, 0], [0, 1.0, 0], 0.26, 0.04, 18, WHITE) }, () => {}, 0.16),
    ],
  },
  // Five tiles, along the wall: a hearth with a dragon's head over it, which is said to be stuffed.
  hearth: {
    still(m, of, r) {
      const B = hex('#8a6058'), D = hex('#a8322c'), pale = hex('#e8b078'), dark = lit(D, 0.62)
      for (const s of [-1, 1]) { m.box(s * 1.42 - 0.42, 0, -0.42, 0.84, 1.2, 0.72, B, 'brick'); m.box(s * 1.42 - 0.46, 0, -0.42, 0.92, 0.16, 0.82, lit(B, 0.75), 'brick'); m.box(s * 2.1 - 0.24, 0, -0.38, 0.48, 0.4, 0.5, of.wood); for (let i = 0; i < 6; i++) m.tube([s * 2.1 - 0.17 + (i % 3) * 0.17, 0.4 + Math.floor(i / 3) * 0.15, -0.36], [s * 2.1 - 0.17 + (i % 3) * 0.17, 0.4 + Math.floor(i / 3) * 0.15, 0.14], 0.075, 0.075, 7, lit(RAW, 0.8 + r() * 0.3)) }
      m.box(-1, 0, -0.42, 2, 1.0, 0.06, hex('#3a1a18')); m.box(-1.0, 1.0, -0.42, 2, 0.24, 0.72, lit(B, 0.85), 'brick'); m.box(-2.0, 1.22, -0.42, 4, 0.13, 0.86, of.dark); m.box(-1.0, 0, -0.36, 2, 0.05, 0.7, INK); m.quad([-0.85, 0.08, -0.35], [0.85, 0.08, -0.35], [0.85, 0.75, -0.35], [-0.85, 0.75, -0.35], hex('#a83a14'), 'glow'); coals(m, 0, 0.1, -0.05, 1.6, 0.4, 16, r)
      for (const [x, k] of [[-0.35, 0.1], [0.3, 0.11]]) m.tube([x - 0.42, 0.18, 0.0], [x + 0.42, 0.2, -0.08], k, k, 7, lit(RAW, 0.55)); m.box(-1.1, 0, 0.44, 2.2, 0.05, 0.05, BRASS); for (let i = 0; i < 9; i++) m.box(-1.08 + i * 0.265, 0, 0.44, 0.04, 0.26, 0.04, BRASS); m.box(-1.1, 0.26, 0.43, 2.2, 0.04, 0.06, BRASS)
      // The plaque, the neck and the head, which is turned a little to the door.
      m.box(-1.02, 1.4, -0.42, 2.04, 1.32, 0.09, of.wood); m.box(-0.94, 1.48, -0.34, 1.88, 1.16, 0.03, lit(of.wood, 1.25)); m.tube([0, 2.0, -0.34], [0, 2.02, 0.12], 0.5, 0.38, 13, D); m.tube([0, 1.9, -0.3], [0, 1.86, 0.14], 0.44, 0.32, 12, pale)
      m.soft(0, 2.06, 0.3, 0.42, 0.33, 0.4, D, mid); m.soft(0, 1.93, 0.72, 0.27, 0.18, 0.38, lit(D, 1.08), mid); m.soft(0, 2.0, 0.96, 0.21, 0.13, 0.15, lit(D, 1.15), mid, 0, undefined, 14, 1)
      for (const s of [-1, 1]) {
        m.tube([s * 0.24, 2.3, 0.14], [s * 0.5, 2.62, -0.04], 0.09, 0.07, 7, BONE); m.tube([s * 0.5, 2.62, -0.04], [s * 0.46, 2.95, -0.1], 0.07, 0.008, 7, lit(BONE, 1.05)); m.tube([s * 0.36, 2.1, 0.14], [s * 0.62, 2.2, 0.0], 0.05, 0.006, 5, BONE)
        m.tri([s * 0.36, 2.06, 0.12], [s * 0.84, 2.24, -0.06], [s * 0.4, 1.74, 0.06], dark); m.tri([s * 0.84, 2.24, -0.06], [s * 0.36, 2.06, 0.12], [s * 0.4, 1.74, 0.06], dark)
        m.soft(s * 0.21, 2.28, 0.46, 0.13, 0.07, 0.15, dark, mid, 0, undefined, 14, 1); m.soft(s * 0.1, 2.08, 1.04, 0.045, 0.035, 0.05, INK, mid, 0, undefined, 14, 1)
        for (let i = 0; i < 4; i++) m.tube([s * (0.23 - i * 0.03), 1.86, 0.62 + i * 0.12], [s * (0.23 - i * 0.03), 1.74, 0.62 + i * 0.12], 0.03, 0.002, 4, WHITE)
      }
      for (let i = 0; i < 4; i++) m.tube([0, 2.36 - i * 0.02, 0.22 - i * 0.14], [0, 2.52 - i * 0.02, 0.14 - i * 0.14], 0.05, 0.004, 4, dark)
      sign(m, 'RUNNER-UP', 0.76, 1.37, 0.28, 0.02, BRASS, of.dark, INK)
      candle(m, -1.7, 1.35, 0.1, 0.2); candle(m, -1.5, 1.35, 0.0, 0.13); candle(m, 1.72, 1.35, 0.05, 0.17); turned(m, [[0.1, 1.35], [0.12, 1.4], [0.04, 1.45], [0.13, 1.66], [0.14, 1.7]], GOLD, 10, -1.22, 0.05); skull(m, 1.4, 1.35, 0.02, 0.24)
    },
    parts: () => [
      ...blaze(4, [0, 0.12, 0.02], 1.2, 0.62, 2),
      part([0, 1.86, 0.4], m => { m.soft(0, -0.08, 0.3, 0.21, 0.07, 0.34, hex('#e8b078'), mid, 0, undefined, 14, 1); m.box(-0.07, -0.05, 0.4, 0.14, 0.03, 0.3, hex('#d85a6a')); for (const s of [-1, 1]) for (let i = 0; i < 3; i++) m.tube([s * 0.15, -0.04, 0.3 + i * 0.12], [s * 0.15, 0.05, 0.3 + i * 0.12], 0.022, 0.002, 4, WHITE) }, (o, t) => { const [u] = beat(t, 11); o.rotation.x = 0.1 + (u > 8.6 && u < 10.4 ? Math.sin(((u - 8.6) / 1.8) * Math.PI) * 0.34 : 0) }),
      ...[-1, 1].map(s => part([s * 0.205, 2.17, 0.61], m => { disc(m, 0, 0, 0, 0.085, CORE, 'glow', 12); m.box(-0.014, -0.075, 0.006, 0.028, 0.15, 0.006, INK) }, (o, t) => { const [u] = beat(t, 6.3); o.position.x += s * 0.03; o.rotation.y = s * 0.35; o.scale.set(1, u < 0.14 ? 0.1 : 1, 1) })),
      ...[-1, 1].flatMap(s => puffs(2, [s * 0.1, 2.12, 1.06], 0.55, 0.06, SMOKE, 3.2 + s * 0.4, 0.24)),
    ],
  },
  // Three by one, for two who sit to the west and the east: the table for the last round.
  slab: {
    still(m, of, r) {
      m.box(-1.95, 0.004, -0.95, 3.9, 0.012, 1.9, of.cloth); m.box(-1.84, 0.008, -0.84, 3.68, 0.012, 1.68, lit(of.cloth, 0.6)); m.box(-1.7, 0.012, -0.7, 3.4, 0.012, 1.4, of.cloth); for (let i = 0; i < 13; i++) for (const s of [-1, 1]) m.box(s * 1.98 - 0.05, 0.004, -0.93 + i * 0.15, 0.1, 0.01, 0.05, BRASS)
      for (const s of [-1, 1]) { m.box(s * 0.62 - 0.14, 0, -0.34, 0.28, 0.56, 0.68, SOOT, 'brick'); m.box(s * 0.62 - 0.18, 0, -0.38, 0.36, 0.1, 0.76, IRON) }
      const k = hex('#3a3440'); m.box(-0.94, 0.56, -0.5, 1.88, 0.13, 1.0, k); for (const [a, b] of [[[-0.94, 0.6, 0.505], [-0.5, 0.65, 0.505]], [[-0.5, 0.65, 0.505], [-0.2, 0.58, 0.505]], [[-0.2, 0.58, 0.505], [0.3, 0.66, 0.505]], [[0.3, 0.66, 0.505], [0.94, 0.61, 0.505]]] as [V3, V3][]) m.tube(a, b, 0.012, 0.012, 4, HOT, 'glow')
      m.box(-0.8, 0.69, -0.42, 1.6, 0.006, 0.84, lit(k, 1.35)); game(m, 0, 0.7, -0.02, r, true); for (const s of [-1, 1]) { m.tube([s * 0.82, 0.69, -0.4], [s * 0.82, 0.75, -0.4], 0.06, 0.08, 8, BRASS); m.box(s * 0.82 - 0.025, 0.75, -0.425, 0.05, 0.11, 0.05, CORE, 'glow') }
      // Two seats made of swords that nobody will be needing.
      for (const s of [-1, 1]) { m.box(s * 1.5 - 0.24, 0, -0.24, 0.48, 0.36, 0.48, IRON); m.box(s * 1.5 - 0.22, 0.36, -0.22, 0.44, 0.05, 0.44, of.cloth); const x = s * 1.76; for (let i = 0; i < 5; i++) { const z = -0.2 + i * 0.1, h = 0.95 + (2 - Math.abs(i - 2)) * 0.16; m.box(x - 0.025, 0, z - 0.03, 0.05, h, 0.06, lit(STEEL, 0.9 + (i % 2) * 0.2)); m.box(x - 0.03, h, z - 0.045, 0.06, 0.035, 0.09, BRASS); m.box(x - 0.02, h + 0.035, z - 0.02, 0.04, 0.1, 0.04, of.dark) } }
    },
  },
  // Three tiles, along the wall. They are lent out for the length of a match.
  helms: {
    still(m, of, r) {
      shelves(m, 3, of, [0.12, 0.62, 1.14], 1.64, 0.46); const c = [STEEL, BRASS, IRON, hex('#b06a4a'), TEAL]
      for (let j = 0; j < 3; j++) for (let i = 0; i < 5; i++) helm(m, -1.08 + i * 0.54, [0.12, 0.62, 1.14][j], -0.12, 0.92, c[(i * 2 + j) % 5], (i + j * 2) % 4)
      sign(m, 'HELMETS LENT FREE', -0.2, 1.73, -0.3, 0.03, CREAM, of.dark, RED); m.box(1.12, 1.71, -0.24, 0.24, 0.2, 0.24, RED); m.box(1.17, 1.91, -0.13, 0.14, 0.006, 0.03, INK); void r
    },
  },
  // Two tiles, along the wall, and three high.
  striker: {
    still(m, of) {
      m.box(-0.5, 0, -0.4, 1.0, 0.16, 0.7, IRON); m.box(-0.28, 0.16, -0.38, 0.56, 2.5, 0.1, CREAM); for (const s of [-1, 1]) m.box(s * 0.3 - 0.05, 0.16, -0.4, 0.1, 2.56, 0.16, of.cloth)
      const bands: [string, RGB][] = [['OH', hex('#7a8ab8')], ['AWW', TEAL], ['HMM', GREEN], ['OOF', YELLOW], ['OW', hex('#e8883a')], ['BOLT', RED]]; bands.forEach(([w, c], i) => { m.box(-0.25, 0.3 + i * 0.385, -0.275, 0.5, 0.36, 0.012, c); letters(m, w, -0.225, 0.42 + i * 0.385, -0.26, 0.021, WHITE) }); m.box(0.12, 0.2, -0.27, 0.05, 2.42, 0.03, INK)
      m.box(-0.36, 2.68, -0.4, 0.72, 0.08, 0.2, of.dark); m.tube([0, 2.76, -0.3], [0, 2.82, -0.3], 0.03, 0.03, 5, of.metal)
      // The peg to be hit, and the hammer, which two have to lift.
      m.box(-0.34, 0, 0.32, 0.68, 0.08, 0.36, of.wood); m.tube([0, 0.08, 0.5], [0, 0.2, 0.5], 0.12, 0.14, 9, RED); m.tube([0.82, 0.02, 0.28], [0.62, 1.05, -0.28], 0.03, 0.03, 6, RAW); m.box(0.64, 0.0, 0.16, 0.36, 0.24, 0.24, IRON); m.box(0.62, 0.05, 0.14, 0.06, 0.14, 0.28, STEEL)
    },
    parts: () => [
      part([0.145, 0.25, -0.21], m => { m.box(-0.09, -0.04, -0.03, 0.18, 0.08, 0.06, RED); m.box(-0.05, -0.02, 0.03, 0.1, 0.04, 0.01, GOLD) }, (o, t) => { const [u, n] = beat(t, 5.5), top = n % 5 === 4 ? 2.32 : 0.5 + hash2(n, 3, 9) * 1.3, up = 0.35 + top * 0.12; o.position.y += u < up ? top * (1 - (1 - u / up) ** 2) : u < up + 0.9 ? top * Math.max(0, 1 - ((u - up) / 0.9) ** 2) : Math.abs(Math.sin((u - up - 0.9) * 9)) * 0.06 * Math.exp(-(u - up - 0.9) * 3) }),
      part([0, 3.0, -0.3], m => { turned(m, [[0.2, -0.18], [0.17, -0.12], [0.13, 0.04], [0.05, 0.1]], GOLD, 12); m.soft(0, -0.19, 0, 0.05, 0.05, 0.05, BRASS, mid, 0, undefined, 14, 1) }, (o, t) => { const [u, n] = beat(t, 5.5), v = u - 0.62; o.rotation.z = n % 5 === 4 && v > 0 ? Math.sin(v * 17) * Math.exp(-v * 1.1) * 0.5 : 0 }),
    ],
  },
  // Three by two: dice, cast one at a time from what was left in the pot.
  caster: {
    still(m, of, r) {
      m.box(-1.4, 0, -0.62, 1.3, 0.62, 1.05, SOOT, 'brick'); m.box(-1.44, 0.62, -0.66, 1.38, 0.09, 1.13, IRON); for (const s of [0, 1]) m.box(-1.4 + s * 1.16, 0.71, -0.58, 0.12, 1.65, 0.16, IRON); m.box(-1.46, 2.3, -0.62, 1.42, 0.18, 0.26, IRON); for (let i = 0; i < 6; i++) m.box(-1.38 + i * 0.24, 2.36, -0.35, 0.05, 0.05, 0.02, STEEL)
      m.box(-0.98, 0.71, -0.3, 0.46, 0.1, 0.46, STEEL); m.box(-0.9, 0.81, -0.22, 0.3, 0.02, 0.3, HOT, 'glow'); m.box(-1.28, 0.14, 0.435, 0.9, 0.34, 0.01, hex('#3a1a18')); m.box(-1.2, 0.18, 0.44, 0.74, 0.2, 0.01, HOT, 'glow'); for (let i = 0; i < 6; i++) m.box(-1.2 + i * 0.145, 0.14, 0.446, 0.03, 0.34, 0.02, IRON)
      // The belt they come out on, and those that have come out wrong.
      m.box(-0.06, 0.46, -0.24, 1.3, 0.08, 0.44, INK); for (let i = 0; i < 7; i++) m.tube([0.02 + i * 0.19, 0.5, -0.28], [0.02 + i * 0.19, 0.5, 0.24], 0.05, 0.05, 7, STEEL); for (const x of [0.1, 1.1]) for (const z of [-0.22, 0.14]) m.box(x, 0, z, 0.07, 0.46, 0.07, IRON)
      m.box(1.02, 0, -0.62, 0.46, 0.34, 0.34, of.wood); m.box(1.0, 0, 0.32, 0.5, 0.26, 0.44, of.wood); for (let i = 0; i < 11; i++) { const k = 0.1 + r() * 0.04; m.box(1.05 + r() * 0.32, 0.22 + r() * 0.1, 0.36 + r() * 0.26, k, k, k, some(r, [RED, CREAM, BLUE, GOLD, GREEN])) } sign(m, 'ALL SIXES', 1.18, 0.05, 0.75, 0.021, CREAM, of.dark, RED)
      m.box(0.0, 0, -0.62, 0.86, 0.5, 0.26, of.wood); row(m, 0.04, 0.5, -0.6, 0.78, r, PACKS, 0.2, 0.26); m.tube([-0.4, 0.71, -0.4], [-0.4, 1.35, -0.42], 0.05, 0.05, 6, BRASS); disc(m, -0.4, 1.42, -0.36, 0.12, CREAM, undefined, 12); m.tube([-0.4, 1.42, -0.42], [-0.4, 1.42, -0.365], 0.14, 0.14, 12, BRASS)
    },
    parts: () => [
      part([-0.75, 1.5, -0.08], m => { m.tube([0, 0.2, 0], [0, 0.9, -0.1], 0.07, 0.07, 8, STEEL); m.box(-0.24, 0, -0.24, 0.48, 0.24, 0.48, IRON); m.box(-0.27, 0.16, -0.27, 0.54, 0.06, 0.54, BRASS); m.box(-0.14, -0.05, -0.14, 0.28, 0.05, 0.28, STEEL) }, (o, t) => { const [u] = beat(t, 5); o.position.y -= u < 0.18 ? (u / 0.18) * 0.62 : u < 0.9 ? 0.62 : (1 - ease((u - 0.9) / 1.4)) * 0.62 }),
      part([-0.75, 0.93, -0.08], m => die(m, 0.22, HOT, CORE, 'glow'), (o, t) => { const [u] = beat(t, 5); o.visible = u > 0.95 && u < 3.1; const v = Math.max(0, u - 1.5); o.position.x += Math.min(0.95, v * 0.7); o.position.y -= v * 0.7 > 0.62 ? 0.28 : 0 }),
      part([0.2, 0.65, -0.08], m => die(m, 0.22, RED, CREAM), (o, t) => { const [u] = beat(t, 5); o.visible = u >= 3.1 || u < 0.5; const v = u >= 3.1 ? u - 3.1 : u + 1.9; o.position.x += Math.min(1.02, v * 0.44); o.position.y -= v > 2.3 ? (v - 2.3) * 1.6 : 0; o.position.z += v > 2.3 ? (v - 2.3) * 3 : 0 }),
      ...puffs(3, [-0.75, 1.0, 0.05], 1.0, 0.09, STEAM, 2.5, 0.3), ...blaze(3, [-0.85, 0.16, 0.42], 0.6, 0.2, 6),
    ],
  },
  // Two by four: four play along it, and there are coals down the middle of it.
  grate: {
    still(m, of, r) {
      for (const z of [-1.55, 0, 1.55]) { m.box(-0.62, 0, z - 0.12, 1.24, 0.5, 0.24, SOOT, 'brick'); m.box(-0.68, 0, z - 0.16, 1.36, 0.08, 0.32, IRON) }
      for (const s of [-1, 1]) {
        m.box(s * 0.56 - 0.36, 0.58, -1.9, 0.72, 0.12, 3.8, lit(RAW, 0.78)); m.box(s * 0.92 - 0.02, 0.57, -1.92, 0.04, 0.14, 3.84, IRON); m.box(s * 0.22 - 0.03, 0.56, -1.9, 0.06, 0.18, 3.8, IRON)
        for (const g of [-0.95, 0.9]) { const c = some(r, FRAMES.slice(0, 5)); for (let i = 0; i < 4; i++) card(m, s * 0.76, 0.702, g - 0.36 + i * 0.2, mix(c, hex('#8a7a58'), 0.45), true); for (let i = 0; i < 3; i++) card(m, s * 0.48, 0.702, g - 0.26 + i * 0.22, r() < 0.8 ? c : FRAMES[5], true); m.box(s * 0.76 - 0.09, 0.7, g + 0.46, 0.18, 0.07, 0.13, hex('#5a3424')); m.box(s * 0.5, 0.7, g + 0.5, 0.05, 0.05, 0.05, CREAM) }
        m.box(s * 1.42 - 0.17, 0.3, -1.6, 0.34, 0.07, 3.2, of.wood); for (const z of [-1.3, 0, 1.3]) m.box(s * 1.42 - 0.12, 0, z - 0.05, 0.24, 0.3, 0.1, IRON)
        m.tube([s * 0.68, 0.7, 0.0], [s * 0.68, 0.88, 0.0], 0.075, 0.075, 8, s > 0 ? STEEL : TEAL)
      }
      coals(m, 0, 0.6, 0, 0.38, 3.7, 34, r); for (let i = 0; i < 19; i++) m.box(-0.2, 0.7, -1.8 + i * 0.2, 0.4, 0.018, 0.028, IRON)
      // Supper, on sticks.
      for (const [z, c] of [[-1.5, hex('#b8623a')], [-1.32, hex('#d8a05a')], [0.02, hex('#b8623a')], [0.2, GREEN], [1.62, hex('#d8a05a')]] as [number, RGB][]) { m.tube([-0.3, 0.75, z], [0.34, 0.75, z], 0.01, 0.01, 4, PEWTER); for (let i = 0; i < 4; i++) m.box(-0.16 + i * 0.085, 0.72, z - 0.035, 0.07, 0.07, 0.07, i % 2 ? c : lit(c, 0.75)) }
    },
    parts: () => [...blaze(2, [0, 0.62, -0.55], 0.16, 0.24, 8), ...blaze(2, [0, 0.62, 1.15], 0.16, 0.2, 9), ...puffs(3, [0, 0.8, 0.1], 0.9, 0.08, SMOKE, 3.4, 0.2)],
  },
  // Three by one, with a bench on either side: for eating at, and for one more duel.
  feast: {
    still(m, of, r) {
      table(m, 2.7, 0.84, 0.66, lit(RAW, 0.8), of.dark); m.box(-0.3, 0.662, -0.42, 0.6, 0.008, 0.84, of.cloth); for (const s of [-1, 1]) { m.box(-1.25, 0.32, s * 0.86 - 0.14, 2.5, 0.06, 0.28, of.wood); for (const x of [-1, 0.9]) m.box(x, 0, s * 0.86 - 0.1, 0.1, 0.32, 0.2, of.dark) }
      // A pie with a bite out of it, plates, mugs, and two decks that are kept well away from the gravy.
      m.tube([0, 0.67, -0.05], [0, 0.76, -0.05], 0.24, 0.28, 14, hex('#c88a4a')); disc(m, 0, 0.765, -0.05, 0.25, hex('#e8b46a'), undefined, 14, 0.25); m.tri([0, 0.772, -0.05], [0.12, 0.772, 0.21], [0.27, 0.772, 0.06], hex('#8a3a24'))
      for (const [x, z] of [[-0.95, 0.2], [-0.95, -0.22], [0.9, 0.2], [0.9, -0.22]]) { m.tube([x, 0.66, z], [x, 0.68, z], 0.13, 0.15, 11, WHITE); if (r() < 0.7) m.soft(x, 0.7, z, 0.07, 0.035, 0.05, hex('#a85a34'), mid, 0, undefined, 14, 1); m.tube([x + 0.24, 0.66, z], [x + 0.24, 0.83, z], 0.055, 0.06, 8, STEEL); m.tube([x + 0.24, 0.82, z], [x + 0.24, 0.86, z], 0.06, 0.045, 8, CREAM) }
      for (let i = 0; i < 5; i++) card(m, -0.5 + (i % 2) * 0.14, 0.662, -0.22 + i * 0.11, FRAMES[(i * 2) % 5]); m.box(0.42, 0.66, 0.04, 0.14, 0.09, 0.2, hex('#5a3424')); candle(m, 0.36, 0.66, -0.26, 0.16)
    },
  },
  // Five by two, along the wall: the fire that feeds everybody.
  grill: {
    still(m, of, r) {
      const B = hex('#8a6058'); m.box(-2.3, 0, -0.9, 4.6, 0.66, 1.4, B, 'brick'); m.box(-2.36, 0.66, -0.9, 4.72, 0.1, 1.46, hex('#d8c8b0'))
      // Coals under a grate to the west, a hood over it all, and a pot in the east.
      coals(m, -0.75, 0.78, -0.2, 2.3, 0.8, 30, r); for (let i = 0; i < 16; i++) m.box(-1.86 + i * 0.147, 0.86, -0.62, 0.025, 0.02, 0.86, IRON); for (const z of [-0.62, 0.22]) m.box(-1.92, 0.82, z, 2.36, 0.06, 0.05, IRON)
      for (let i = 0; i < 9; i++) { const x = -1.7 + i * 0.16, z = -0.02 + (i % 2) * 0.03; m.tube([x, 0.9, z - 0.13], [x + 0.03, 0.9, z + 0.13], 0.038, 0.038, 6, lit(hex('#c8603a'), 0.8 + r() * 0.35)) } for (const x of [-0.05, 0.18]) m.soft(x, 0.9, 0.02, 0.09, 0.03, 0.07, hex('#7a3a28'), mid, 0, undefined, 14, 1)
      for (const s of [-1, 1]) m.box(-0.75 + s * 1.16 - 0.03, 0.76, -0.5, 0.06, 0.72, 0.06, IRON)
      m.quad([-2.1, 1.95, 0.1], [0.6, 1.95, 0.1], [0.15, 2.5, -0.5], [-1.65, 2.5, -0.5], hex('#a86a3a')); m.quad([0.6, 1.95, 0.1], [0.6, 1.95, -0.9], [0.15, 2.5, -0.9], [0.15, 2.5, -0.5], hex('#8a5230')); m.quad([-2.1, 1.95, -0.9], [-2.1, 1.95, 0.1], [-1.65, 2.5, -0.5], [-1.65, 2.5, -0.9], hex('#8a5230')); m.box(-2.14, 1.88, -0.9, 2.78, 0.09, 1.04, BRASS); m.box(-1.3, 2.5, -0.9, 1.1, 0.4, 0.38, B, 'brick')
      for (const [x, l] of [[-1.9, 0.3], [-1.72, 0.36], [0.4, 0.32]]) { m.box(x, 1.88 - l, 0.12, 0.02, l, 0.015, STEEL); m.soft(x + 0.01, 1.88 - l, 0.13, 0.05, 0.04, 0.03, STEEL, mid, 0, undefined, 14, 1) }
      m.tube([1.25, 0.76, -0.2], [1.25, 0.84, -0.2], 0.3, 0.3, 12, IRON); turned(m, [[0.3, 0.84], [0.4, 0.98], [0.4, 1.18], [0.34, 1.26], [0.38, 1.3]], IRON, 14, 1.25, -0.2); m.tube([1.25, 1.24, -0.2], [1.25, 1.27, -0.2], 0.34, 0.34, 14, hex('#b83a1c')); for (let i = 0; i < 6; i++) m.box(1.05 + r() * 0.4, 1.27, -0.4 + r() * 0.36, 0.06, 0.02, 0.06, some(r, [hex('#e8883a'), hex('#7a2a1a'), GREEN])); m.tube([1.4, 1.2, -0.2], [1.62, 1.72, -0.1], 0.02, 0.02, 5, RAW)
      m.tube([2.0, 0.76, 0.1], [2.0, 0.96, 0.1], 0.16, 0.13, 10, RAW); for (let i = 0; i < 5; i++) m.box(1.8 + (i % 3) * 0.12, 0.76, -0.55 + (i % 2) * 0.16, 0.1, 0.1 + (i % 2) * 0.05, 0.12, some(r, [CREAM, YELLOW, RED])); for (let i = 0; i < 4; i++) m.tube([0.7, 0.76 + i * 0.03, 0.2], [0.7, 0.785 + i * 0.03, 0.2], 0.14, 0.15, 11, WHITE)
      m.box(1.02, 1.62, -0.93, 1.16, 0.86, 0.05, of.dark); m.box(1.07, 1.67, -0.885, 1.06, 0.76, 0.01, hex('#34403c')); letters(m, 'CHILI', 1.16, 2.22, -0.87, 0.034, YELLOW); letters(m, 'HOT', 1.16, 2.04, -0.87, 0.028, CREAM); letters(m, 'HOTTER', 1.16, 1.87, -0.87, 0.028, hex('#f0a860')); letters(m, 'CLOSED', 1.16, 1.7, -0.87, 0.028, hex('#e86a4a'))
    },
    parts: () => [
      part([-0.75, 1.36, -0.46], m => { m.tube([-1.28, 0, 0], [1.3, 0, 0], 0.02, 0.02, 5, PEWTER); m.box(1.24, -0.12, -0.02, 0.05, 0.14, 0.04, PEWTER); m.tube([1.26, -0.12, 0], [1.44, -0.12, 0], 0.025, 0.025, 5, RAW); m.tube([-0.5, 0, 0], [0.46, 0, 0], 0.2, 0.22, 10, hex('#a8562e')); m.soft(-0.5, 0, 0, 0.13, 0.19, 0.19, hex('#a8562e'), mid, 0, undefined, 14, 1); m.soft(0.48, 0, 0, 0.13, 0.21, 0.21, hex('#944826'), mid, 0, undefined, 14, 1); for (const s of [-1, 1]) { m.tube([0.4, 0.15 * s, 0.1], [0.72, 0.26 * s, 0.14], 0.075, 0.045, 7, hex('#944826')); m.tube([0.7, 0.25 * s, 0.14], [0.82, 0.29 * s, 0.15], 0.025, 0.03, 5, BONE) } for (let i = 0; i < 4; i++) m.tube([-0.36 + i * 0.22, 0, 0], [-0.33 + i * 0.22, 0, 0], 0.225, 0.225, 10, hex('#d8a878')) }, (o, t) => { o.rotation.x = t * 0.7 }),
      ...blaze(5, [-0.8, 0.8, -0.4], 1.9, 0.3, 1), ...puffs(4, [1.2, 1.35, -0.15], 0.6, 0.1, STEAM, 3.6, 0.12), ...puffs(3, [-0.9, 0.95, 0.1], 1.0, 0.09, SMOKE, 3, 0.25),
    ],
  },
  // Two tiles, on the wall: sauces, in the order of regret.
  sauces: {
    still(m, of, r) {
      m.box(-0.9, 0, -0.4, 1.8, 0.62, 0.5, of.wood); for (const x of [-0.82, 0.03]) { m.box(x, 0.07, 0.1, 0.79, 0.48, 0.014, lit(of.wood, 1.2)); m.box(x + 0.35, 0.28, 0.114, 0.09, 0.04, 0.02, BRASS) } m.box(-0.94, 0.62, -0.42, 1.88, 0.06, 0.58, of.dark); for (const y of [1.16, 1.68]) m.box(-0.9, y, -0.4, 1.8, 0.05, 0.3, of.wood)
      const c = [hex('#e8c040'), hex('#e8a030'), hex('#e87a2a'), hex('#d8502a'), hex('#b8281e'), hex('#7a1a1a')]
      for (let j = 0; j < 3; j++) for (let i = 0; i < 6; i++) { if (!j && i > 3) continue; const x = -0.76 + i * 0.3, y = [0.68, 1.21, 1.73][j], h = 0.2 + r() * 0.08, z = j ? -0.24 : -0.06, k = 0.068 + r() * 0.02; m.tube([x, y, z], [x, y + h, z], k, k, 8, c[(i + j) % 6]); m.tube([x, y + h, z], [x, y + h + 0.07, z], k * 0.9, 0.025, 8, c[(i + j) % 6]); m.tube([x, y + h + 0.07, z], [x, y + h + 0.12, z], 0.03, 0.03, 6, i % 2 ? of.dark : GREEN); m.box(x - 0.05, y + 0.05, z + k - 0.006, 0.1, 0.1, 0.012, CREAM); if (i + j > 5) m.box(x - 0.02, y + 0.08, z + k + 0.006, 0.04, 0.045, 0.004, INK) }
      sign(m, 'SAUCE', 0, 2.1, -0.38, 0.04, RED, of.dark, CREAM); m.box(0.4, 0.68, -0.26, 0.42, 0.03, 0.36, IRON); m.box(0.4, 1.06, -0.26, 0.42, 0.03, 0.36, IRON); for (let i = 0; i < 5; i++) for (const z of [-0.25, 0.08]) m.box(0.405 + i * 0.099, 0.7, z, 0.014, 0.37, 0.014, IRON)
    },
    parts: () => [part([0.61, 0.71, -0.08], m => { m.tube([0, 0, 0], [0, 0.18, 0], 0.075, 0.075, 8, HOT, 'glow'); m.tube([0, 0.18, 0], [0, 0.25, 0], 0.07, 0.025, 8, HOT, 'glow'); m.tube([0, 0.25, 0], [0, 0.3, 0], 0.032, 0.032, 6, INK); m.box(-0.045, 0.04, 0.07, 0.09, 0.09, 0.01, CREAM); m.box(-0.02, 0.06, 0.08, 0.04, 0.05, 0.004, RED) }, (o, t) => { const [u] = beat(t, 4.6); if (u < 1.3) { o.position.x += Math.sin(u * 47) * 0.03; o.rotation.z = Math.sin(u * 39) * 0.14; o.position.y += Math.abs(Math.sin(u * 23)) * 0.02 } else o.rotation.z = 0 })],
  },
  // One tile: a lizard of the hot kind, asleep where it is warmest.
  salamander: {
    still(m, of, r) { for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5; m.tube([Math.cos(a) * 0.36, 0, Math.sin(a) * 0.32], [Math.cos(a) * 0.24, 0.36, Math.sin(a) * 0.22], 0.03, 0.03, 5, IRON) } m.tube([0, 0.3, 0], [0, 0.52, 0], 0.3, 0.46, 14, IRON); hoop(m, 0, 0.53, 0, 0.45, 0.03, STEEL, true, 16); disc(m, 0, 0.5, 0, 0.42, EMBER, 'glow', 14, 0.42); for (let i = 0; i < 12; i++) { const a = r() * TAU, d = 0.18 + r() * 0.2; m.soft(Math.cos(a) * d, 0.52, Math.sin(a) * d, 0.07, 0.05, 0.06, r() < 0.6 ? hex('#3a262a') : HOT, r, 0, undefined, 14, 1) } m.tube([0.44, 0, 0.3], [0.44, 0.14, 0.3], 0.1, 0.12, 9, TEAL); m.tube([0.44, 0.13, 0.3], [0.44, 0.15, 0.3], 0.1, 0.1, 9, hex('#c8763a')); void of },
    parts: () => { const c = hex('#f0a030'), spot = hex('#4a2a2a'); return [
      part([0, 0.56, 0], m => { m.soft(0, 0.1, -0.04, 0.27, 0.13, 0.17, c, mid); for (const [x, z] of [[-0.12, 0.05], [0.06, -0.02], [0.16, 0.08], [-0.02, 0.1]]) m.soft(x, 0.2, z - 0.05, 0.045, 0.03, 0.035, spot, mid, 0, undefined, 14, 1); const tail: V3[] = [[0.22, 0.08, -0.06], [0.36, 0.05, 0.08], [0.24, 0.04, 0.24], [0.04, 0.05, 0.27]]; for (let i = 1; i < 4; i++) m.tube(tail[i - 1], tail[i], 0.09 - i * 0.02, 0.07 - i * 0.02, 7, lit(c, 0.95)); for (const s of [-1, 1]) m.soft(-0.16 + s * 0.02, 0.03, 0.1 + s * 0.05, 0.07, 0.03, 0.045, c, mid, 0, undefined, 14, 1) }, (o, t) => { o.scale.set(1, 1 + Math.sin(t * 1.5) * 0.07, 1) }),
      part([-0.24, 0.66, 0.1], m => { m.soft(0, 0, 0, 0.14, 0.085, 0.12, lit(c, 1.08), mid); m.soft(-0.02, -0.02, 0.1, 0.09, 0.05, 0.06, lit(c, 1.18), mid, 0, undefined, 14, 1); for (const s of [-1, 1]) { m.soft(s * 0.075, 0.065, 0.05, 0.04, 0.035, 0.035, c, mid, 0, undefined, 14, 1); m.box(s * 0.075 - 0.035, 0.06, 0.082, 0.07, 0.014, 0.012, INK) } }, (o, t) => { o.position.y += Math.sin(t * 1.5 - 0.5) * 0.01; const [u] = beat(t, 9); o.rotation.z = u < 1 ? Math.sin(u * TAU) * 0.12 : 0 }),
      ...blaze(1, [0.04, 0.62, 0.27], 0.12, 0.17, 3), ...puffs(2, [-0.26, 0.7, 0.2], 0.5, 0.035, SMOKE, 3, 0.1),
    ] },
  },
  // Two tiles, on the wall: what to do about a fire, in three buckets.
  buckets: {
    still(m, of) {
      m.box(-0.92, 1.5, -0.4, 1.84, 0.14, 0.07, of.wood); sign(m, 'IN CASE OF FIRE', 0, 1.78, -0.39, 0.027, RED, of.dark, WHITE)
      ;(['SAND', 'WATER', 'FIRE'] as const).forEach((w, i) => { const x = -0.6 + i * 0.6; m.tube([x, 1.55, -0.3], [x, 1.55, -0.14], 0.02, 0.02, 5, IRON); for (const s of [-1, 1]) m.tube([x, 1.53, -0.15], [x + s * 0.2, 1.24, -0.12], 0.012, 0.012, 4, STEEL); m.tube([x, 0.86, -0.12], [x, 1.24, -0.12], 0.16, 0.225, 12, RED); m.tube([x, 1.22, -0.12], [x, 1.26, -0.12], 0.235, 0.235, 12, STEEL); disc(m, x, 1.265, -0.12, 0.2, [hex('#e0c080'), BLUE, EMBER][i], i > 1 ? 'glow' : undefined, 12, 0.2); if (i === 1) { m.soft(x + 0.03, 1.27, -0.08, 0.06, 0.02, 0.035, HOT, mid, 0, undefined, 14, 1); m.tri([x - 0.02, 1.28, -0.08], [x - 0.09, 1.28, -0.04], [x - 0.09, 1.28, -0.12], HOT) } letters(m, w, x - long(w, 0.021) / 2, 1.02, 0.09, 0.021, WHITE) })
      m.box(-0.9, 0, -0.36, 1.8, 0.5, 0.46, of.wood); m.box(-0.94, 0.5, -0.38, 1.88, 0.05, 0.52, of.dark); for (let i = 0; i < 5; i++) m.box(-0.8 + i * 0.36, 0.55, -0.22, 0.2, 0.1 + (i % 3) * 0.05, 0.24, PACKS[(i * 2) % 7]); for (let i = 0; i < 4; i++) m.box(-0.84 + i * 0.43, 0.08, 0.1, 0.38, 0.34, 0.012, lit(of.wood, 1.18))
    },
    parts: () => blaze(3, [0.6, 1.26, -0.12], 0.26, 0.32, 5),
  },
}

function wheelOn(m: Model, x: number, y: number, z: number) { m.tube([x, y, z], [x + 0.06, y, z], 0.16, 0.16, 10, BRASS); m.tube([x + 0.04, y + 0.12, z], [x + 0.2, y + 0.12, z], 0.025, 0.025, 5, RAW) }

/** Pins like small fat goblins, and where they stand. */
const PINS: V3[] = [[0, 0.06, -1.35], [-0.24, 0.06, -1.6], [0.24, 0.06, -1.6], [-0.46, 0.06, -1.85], [0, 0.06, -1.85], [0.46, 0.06, -1.85]]

const GOBLINS: Record<string, Odd> = {
  // A table on chains, for two in the west and the east: the floor has let people down.
  swing: {
    still(m, of) { for (const s of [-1, 1]) { m.box(s * 1.42 - 0.2, 0, -0.2, 0.4, 0.34, 0.4, lit(RAW, 0.8)); for (const y of [0.06, 0.2]) m.box(s * 1.42 - 0.21, y, -0.21, 0.42, 0.04, 0.42, of.wood); m.box(s * 1.42 - 0.17, 0.34, -0.17, 0.34, 0.04, 0.34, s > 0 ? TEAL : of.cloth) } for (let i = 0; i < 16; i++) if (i % 4 !== 3) { const a = (i / 16) * TAU; m.box(Math.cos(a) * 0.72 - 0.05, 0.004, Math.sin(a) * 0.4 - 0.02, 0.1, 0.005, 0.04, CREAM) } },
    parts: (of, r) => { const off = r() * 9; return [part([0, 3.3, 0], m => {
      const y = -2.6; chains(m, [0, 0.4, 0], [0, -1.62, 0]); for (const s of [-1, 1]) for (const z of [-1, 1]) chains(m, [s * 0.05, -1.66, z * 0.03], [s * 0.78, y + 0.06, z * 0.38]); hoop(m, 0, -1.64, 0, 0.07, 0.03, IRON, false, 8)
      for (let i = 0; i < 5; i++) m.box(-0.86, y, -0.44 + i * 0.18, 1.72, 0.07, 0.165, lit([RAW, of.wood, hex('#8a6a4a'), RAW, hex('#a87a4a')][i], 0.95)); for (const s of [-1, 1]) m.box(s * 0.7 - 0.05, y - 0.05, -0.46, 0.1, 0.05, 0.92, IRON); m.box(0.3, y + 0.07, 0.24, 0.26, 0.015, 0.2, STEEL)
      game(m, 0, y + 0.075, -0.02, (() => { let n = 5 + Math.floor(off * 10); return () => (n = (n * 37 + 11) % 101) / 101 })(), true); candle(m, 0, y + 0.07, -0.36, 0.1)
    }, (o, t) => { const u = t + off; o.rotation.z = Math.sin(u * 1.5) * 0.05; o.rotation.x = Math.sin(u * 1.13 + 1) * 0.03; o.rotation.y = Math.sin(u * 0.6) * 0.05 })] },
  },
  // A door laid over two kegs of powder. The fuse is long, and has been burning for years.
  keg: {
    still(m, of, r) {
      for (const s of [-1, 1]) { keg(m, s * 0.42, 0, 0.62, 0.32, hex('#a83a2a')); m.box(s * 0.42 - 0.2, 0.22, 0.31, 0.4, 0.17, 0.02, CREAM); letters(m, 'BOOM', s * 0.42 - long('BOOM', 0.022) / 2, 0.25, 0.334, 0.022, INK); keg(m, s * 1.42, 0, 0.36, 0.23, lit(RAW, 0.85)); m.tube([s * 1.42, 0.36, 0], [s * 1.42, 0.39, 0], 0.19, 0.19, 10, of.cloth) }
      m.box(-0.9, 0.62, -0.46, 1.8, 0.07, 0.92, hex('#3f7a78')); for (const [x, w] of [[-0.8, 0.62], [-0.08, 0.36], [0.38, 0.42]]) for (const z of [-0.36, 0.06]) m.box(x, 0.69, z, w, 0.012, 0.32, lit(hex('#3f7a78'), 1.2)); m.soft(0.8, 0.72, 0, 0.05, 0.04, 0.05, BRASS, mid, 0, undefined, 14, 1)
      game(m, -0.05, 0.704, 0, r, true); m.tube([-0.8, 0.69, -0.34], [-0.8, 0.82, -0.34], 0.05, 0.05, 7, STEEL)
      for (let i = 0; i < FUSE.length - 1; i++) m.tube(FUSE[i], FUSE[i + 1], 0.018, 0.018, 4, CREAM); m.box(0.02, 0, 0.62, 0.3, 0.02, 0.2, BONE); void of
    },
    parts: () => [part([0, 0, 0], m => { for (let i = 0; i < 6; i++) { const a = (i / 6) * TAU; m.tube([0, 0, 0], [Math.cos(a) * 0.1, 0.04 + Math.sin(a) * 0.09, 0.03], 0.02, 0.002, 3, i % 2 ? CORE : HOT, 'glow') } m.soft(0, 0, 0, 0.035, 0.035, 0.035, WHITE, mid, 0, undefined, 14, 1) }, (o, t) => { const [u] = beat(t, 21), v = Math.min(0.96, u / 20) * (FUSE.length - 1), i = Math.floor(v), f = v - i, a = FUSE[i], b = FUSE[Math.min(FUSE.length - 1, i + 1)]; o.position.x += a[0] + (b[0] - a[0]) * f; o.position.y += a[1] + (b[1] - a[1]) * f + 0.03; o.position.z += a[2] + (b[2] - a[2]) * f; o.rotation.z = Math.floor(t * 14) * 1.3; o.scale.setScalar(0.8 + (Math.floor(t * 14) % 3) * 0.25) })],
  },
  // Three by five: a lane, a great die, and six who have been told that it's an honor.
  alley: {
    still(m, of, r) {
      for (let i = 0; i < 6; i++) m.box(-0.75 + i * 0.25, 0, -2.2, 0.245, 0.06, 4.5, lit(hex('#d0a064'), 0.9 + r() * 0.2)); for (const s of [-1, 1]) { m.box(s * 0.92 - 0.16, 0, -2.2, 0.32, 0.03, 4.5, EMBER, 'glow'); for (let i = 0; i < 8; i++) m.box(s * 0.92 - 0.1 + r() * 0.1, 0.03, -2.1 + i * 0.55, 0.1, 0.006, 0.2, CORE, 'glow'); m.box(s * 1.18 - 0.1, 0, -2.2, 0.2, 0.2, 4.5, SOOT, 'brick'); m.box(s * 1.18 - 0.12, 0.2, -2.2, 0.24, 0.04, 4.52, IRON) }
      m.box(-0.75, 0.06, 1.5, 1.5, 0.006, 0.05, RED); for (let i = 0; i < 5; i++) m.tri([-0.5 + i * 0.25, 0.066, 0.7], [-0.44 + i * 0.25, 0.066, 0.7], [-0.47 + i * 0.25, 0.066, 0.5], RED)
      // The mouth at the end, which gives nothing back.
      m.box(-1.3, 0, -2.36, 2.6, 1.7, 0.2, hex('#5f8a42')); m.box(-0.78, 0.06, -2.15, 1.56, 0.78, 0.02, hex('#3a1a20')); for (let i = 0; i < 6; i++) { m.tri([-0.78 + i * 0.26, 0.84, -2.12], [-0.52 + i * 0.26, 0.84, -2.12], [-0.65 + i * 0.26, 0.66 - (i % 2) * 0.06, -2.12], CREAM) }
      for (const s of [-1, 1]) { disc(m, s * 0.42, 1.18, -2.14, 0.22, YELLOW, 'glow', 14); disc(m, s * 0.42 + 0.04, 1.14, -2.13, 0.08, INK, undefined, 9); m.box(s * 0.42 - 0.24, 1.34, -2.13, 0.48, 0.07, 0.03, hex('#3f6a30')); m.tri(s > 0 ? [1.3, 1.5, -2.2] : [-1.3, 0.9, -2.2], s > 0 ? [1.3, 0.9, -2.2] : [-1.3, 1.5, -2.2], [s * 1.85, 1.5, -2.2], hex('#5f8a42')); m.box(s * 0.12 - 0.04, 0.95, -2.13, 0.08, 0.06, 0.02, hex('#3f6a30')) }
      sign(m, 'THROW & DUCK', 0, 1.78, -2.24, 0.036, INK, of.metal, CORE, 'glow')
      for (let i = 0; i < 3; i++) { const k = 0.26, x = 0.98 + (i % 2) * 0.12, y = 0.24; m.box(x - 0.2, y, 1.2 + i * 0.36, k, k, k, [CREAM, RED, TEAL][i]); m.box(x - 0.2 + k * 0.4, y + k, 1.2 + i * 0.36 + k * 0.4, k * 0.2, 0.005, k * 0.2, INK); for (const u of [0.2, 0.65]) m.box(x - 0.2 + k * u, y + k * u, 1.2 + i * 0.36 + k, k * 0.18, k * 0.18, 0.004, i ? CREAM : INK) }
    },
    parts: () => [
      part([0, 0.28, 0], m => die(m, 0.44, CREAM, INK), (o, t) => { const [u, n] = beat(t, 9), v = u / 1.9; o.visible = v < 1.06; o.position.z += 1.9 - v * 4; o.position.x += (hash2(n, 2, 3) - 0.5) * 0.5 * v; const step = (v * 4) / 0.44; o.rotation.x = -(Math.floor(step) + ease(step - Math.floor(step))) * (Math.PI / 2); o.position.y += Math.abs(Math.sin(step * Math.PI)) * 0.09 }),
      ...PINS.map((at, i) => part(at, m => { const c = lit(SKIN, 0.9 + (i % 3) * 0.12); turned(m, [[0.09, 0], [0.13, 0.12], [0.1, 0.28], [0.05, 0.32]], [RED, TEAL, hex('#d8a040')][i % 3], 9); m.soft(0, 0.4, 0, 0.1, 0.095, 0.095, c, mid, 0, undefined, 14, 1); for (const s of [-1, 1]) { m.tri(s > 0 ? [0.08, 0.45, 0] : [-0.08, 0.36, 0], s > 0 ? [0.08, 0.36, 0] : [-0.08, 0.45, 0], [s * 0.22, 0.46, 0], c); m.box(s * 0.04 - 0.014, 0.4, 0.09, 0.028, 0.035, 0.01, INK) } }, (o, t) => { const [u, n] = beat(t, 9), hit = 1.42 + Math.max(0, -1.35 - at[2]) * 0.45, down = hash2(n, i, 11) < 0.72, v = u - hit; if (down && v > 0 && u < 6.4) { o.rotation.x = -Math.min(1.5, v * 7); o.rotation.z = (hash2(n, i, 12) - 0.5) * Math.min(1, v * 5) * 1.6; o.position.y += Math.max(0, 0.9 * v - 3 * v * v) + Math.min(0.08, v) } else { o.rotation.x = 0; o.rotation.z = u > 6.4 && u < 7.4 ? Math.sin((u - 6.4) * 22) * 0.16 * (7.4 - u) : u > 0.2 && u < hit ? Math.sin(t * 34 + i) * 0.05 : 0 } })),
    ],
  },
  // Four by two, along the wall: puts a deck in order, and then in another.
  shuffler: {
    still(m, of) {
      m.box(-1.9, 0, -0.8, 3.8, 0.14, 1.3, IRON); m.tube([-1.3, 0.14, -0.2], [-1.3, 1.3, -0.2], 0.5, 0.5, 16, hex('#b8683a')); m.tube([-1.3, 1.3, -0.2], [-1.3, 1.52, -0.2], 0.5, 0.2, 16, lit(hex('#b8683a'), 1.1)); for (const y of [0.3, 1.1]) hoop(m, -1.3, y, -0.2, 0.51, 0.035, IRON, true, 16); m.tube([-1.3, 1.5, -0.2], [-1.3, 2.3, -0.2], 0.1, 0.1, 9, IRON); m.tube([-1.3, 2.3, -0.2], [-1.3, 2.42, -0.2], 0.16, 0.16, 9, IRON)
      m.box(-1.52, 0.3, 0.27, 0.44, 0.3, 0.04, IRON); m.box(-1.47, 0.34, 0.31, 0.34, 0.2, 0.01, HOT, 'glow'); m.tube([-1.3, 0.9, 0.24], [-1.3, 0.9, 0.31], 0.17, 0.17, 14, BRASS); disc(m, -1.3, 0.9, 0.315, 0.14, CREAM, undefined, 14); m.box(-1.2, 0.86, 0.316, 0.05, 0.08, 0.004, RED)
      // The box where it is done, with a mouth on either side.
      m.box(-0.55, 0.14, -0.6, 1.5, 0.95, 0.95, TEAL); m.box(-0.6, 1.09, -0.65, 1.6, 0.08, 1.05, of.dark); for (const [x, y] of [[-0.5, 0.2], [0.84, 0.2], [-0.5, 0.98], [0.84, 0.98]]) m.box(x, y, 0.35, 0.06, 0.06, 0.02, BRASS); sign(m, 'SHUFFLES', 0.2, 0.2, 0.35, 0.032, CREAM, of.dark, INK)
      m.tube([-0.85, 0.7, -0.2], [-0.5, 0.7, -0.2], 0.09, 0.09, 8, BRASS); for (const [x, c] of [[-0.25, BRASS], [0.65, STEEL]] as [number, RGB][]) { m.tube([x, 1.17, -0.12], [x, 1.4, -0.12], 0.12, 0.3, 4, c, undefined, Math.PI / 4); m.tube([x, 1.395, -0.12], [x, 1.4, -0.12], 0.26, 0.26, 4, INK, undefined, Math.PI / 4) }
      m.box(1.1, 0.14, -0.5, 0.75, 0.42, 0.8, of.wood); for (let i = 0; i < 9; i++) m.box(1.18 + (i % 3) * 0.2, 0.56, -0.4 + Math.floor(i / 3) * 0.2, 0.14, 0.03 + ((i * 5) % 4) * 0.03, 0.18, FRAMES[(i * 3) % 5]); m.tube([1.62, 0.14, 0.42], [1.62, 0.9, 0.42], 0.03, 0.03, 5, IRON); m.soft(1.62, 0.94, 0.42, 0.08, 0.08, 0.08, RED, mid, 0, undefined, 14, 1)
    },
    parts: () => [
      ...([[-0.12, 0.74, 0.27, 11, BRASS, 1], [0.38, 0.74, 0.2, 8, STEEL, -1.375], [0.68, 0.86, 0.14, 6, RED, 1.9]] as [number, number, number, number, RGB, number][]).map(([x, y, k, teeth, c, pace]) => part([x, y, 0.4], m => wheel(m, k, 0.04, teeth, c, IRON), (o, t) => { o.rotation.z = t * pace })),
      ...Array.from({ length: 8 }, (_, i) => part([0.2, 1.42, -0.12], m => { m.box(-0.075, -0.004, -0.105, 0.15, 0.008, 0.21, FRAMES[i % 5]); m.box(-0.05, 0.005, -0.07, 0.1, 0.003, 0.08, CREAM) }, (o, t) => { const u = (t * 0.42 + i / 8) % 1, s = i % 2 ? 1 : -1; o.position.x += s * (0.45 - u * 0.9); o.position.y += Math.sin(u * Math.PI) * (0.62 + (i % 3) * 0.14); o.position.z += Math.sin(i * 2) * 0.06; o.rotation.z = -s * u * 6.3; o.rotation.x = 0.5 })),
      ...puffs(4, [-1.3, 2.45, -0.2], 0.8, 0.13, STEAM, 2.6, 0.3), ...puffs(2, [0.98, 1.0, 0.1], 0.5, 0.07, STEAM, 1.7, 0.4),
      part([-1.3, 0.9, 0.325], m => m.box(-0.01, 0, 0, 0.02, 0.12, 0.006, INK), (o, t) => { o.rotation.z = -1.1 + Math.sin(t * 7) * 0.14 + Math.sin(t * 0.9) * 0.3 }),
    ],
  },
  // Three tiles, along the wall: where the next thing is being thought of, too fast.
  bench: {
    still(m, of, r) {
      table(m, 2.7, 0.62, 0.72, lit(RAW, 0.85), of.dark); m.box(-1.25, 0.12, -0.3, 2.5, 0.05, 0.5, of.wood); row(m, -1.2, 0.17, -0.26, 2.4, r, [STEEL, IRON, RED, TEAL, RAW], 0.36, 0.34)
      // Plans, drawn by somebody in a hurry.
      m.box(-1.15, 1.2, -0.36, 1.3, 0.98, 0.012, hex('#2f5f98')); const w = hex('#dcecff'), l = (a: [number, number], b: [number, number]) => m.tube([a[0], a[1], -0.343], [b[0], b[1], -0.343], 0.009, 0.009, 3, w); hoop(m, -0.75, 1.55, -0.343, 0.14, 0.009, w, false, 14); hoop(m, -0.2, 1.55, -0.343, 0.14, 0.009, w, false, 14); l([-0.75, 1.69], [-0.5, 1.9]); l([-0.5, 1.9], [-0.2, 1.69]); l([-0.5, 1.9], [-0.5, 2.06]); l([-0.95, 1.36], [0.02, 1.36]); l([-0.6, 1.5], [-0.35, 1.58]); letters(m, 'FAST', 0.0 - long('FAST', 0.02), 2.02, -0.345, 0.02, w); letters(m, 'BRAKES?', -1.08, 1.24, -0.345, 0.017, hex('#f0a0a0')); for (const x of [-1.12, 0.08]) m.box(x, 2.12, -0.345, 0.05, 0.05, 0.03, RED)
      m.box(0.35, 1.3, -0.4, 0.95, 0.72, 0.04, of.wood); for (let i = 0; i < 6; i++) { const x = 0.44 + i * 0.145, h = 0.2 + (i % 3) * 0.1; m.box(x, 1.9, -0.36, 0.03, 0.03, 0.05, IRON); m.box(x + 0.002, 1.9 - h, -0.34, 0.026, h, 0.02, i % 2 ? RAW : STEEL); m.box(x - 0.03, 1.86 - h, -0.345, 0.09, 0.08, 0.04, i % 2 ? STEEL : IRON) }
      m.box(-1.2, 0.72, -0.2, 0.2, 0.18, 0.3, IRON); m.box(-1.16, 0.9, -0.16, 0.12, 0.05, 0.36, STEEL); keg(m, 0.95, -0.08, 0.3, 0.14, RED, 0.72); m.tube([0.95, 1.02, -0.08], [1.02, 1.14, -0.04], 0.012, 0.012, 4, CREAM); for (let i = 0; i < 7; i++) { const x = -0.8 + r() * 1.5, z = -0.18 + r() * 0.34; if (i % 2) hoop(m, x, 0.745, z, 0.05 + r() * 0.03, 0.018, i % 3 ? BRASS : STEEL, true, 8); else m.box(x, 0.72, z, 0.12, 0.03, 0.05, some(r, [STEEL, BRASS, IRON])) }
    },
    parts: () => [part([0.45, 0.72, 0.02], m => { m.box(-0.1, 0.05, -0.07, 0.2, 0.14, 0.14, TEAL); m.box(-0.07, 0.19, -0.05, 0.14, 0.1, 0.1, STEEL); for (const s of [-1, 1]) { m.box(s * 0.05 - 0.02, 0, -0.05, 0.05, 0.05, 0.12, IRON); m.box(s * 0.035 - 0.012, 0.23, 0.05, 0.026, 0.026, 0.01, CORE, 'glow') } m.tube([0.1, 0.12, 0], [0.18, 0.12, 0], 0.012, 0.012, 4, BRASS); m.box(0.17, 0.08, -0.03, 0.02, 0.08, 0.06, BRASS) }, (o, t) => { const u = Math.sin(t * 0.55); o.position.x += u * 0.32; o.rotation.y = Math.cos(t * 0.55) > 0 ? 0.7 : -0.7; o.rotation.z = Math.sin(t * 13) * 0.07; o.position.y += Math.abs(Math.sin(t * 13)) * 0.012 }), ...blaze(1, [1.03, 1.15, -0.04], 0.07, 0.12, 2)],
  },
  // Two by two: a mountain made of old rulebooks, with something in it that shouldn't be in a toy.
  volcano: {
    still(m, of, r) {
      m.box(-0.95, 0, -0.9, 1.9, 0.34, 1.8, of.wood); m.box(-0.99, 0.34, -0.94, 1.98, 0.06, 1.88, of.dark); m.box(-0.9, 0.4, -0.85, 1.8, 0.03, 1.7, hex('#7a9a4a')); m.box(-0.9, 0.43, 0.5, 1.8, 0.01, 0.35, BLUE)
      const M = hex('#6a4a44'); let k = 0.72; for (let i = 0; i < 6; i++) { m.tube([0, 0.43 + i * 0.16, -0.12], [0, 0.6 + i * 0.16, -0.12], k, k - 0.1, 11, lit(M, 0.9 + (i % 2) * 0.16)); k -= 0.105 } m.tube([0, 1.36, -0.12], [0, 1.42, -0.12], 0.2, 0.22, 11, lit(M, 0.7)); disc(m, 0, 1.425, -0.12, 0.18, CORE, 'glow', 11, 0.18)
      for (const [a, n] of [[1.2, 4], [2.2, 3], [0.3, 3]] as [number, number][]) for (let i = 0; i < n; i++) { const d = 0.24 + i * 0.13, y = 1.36 - i * 0.19; m.tube([Math.cos(a) * d, y, -0.12 + Math.sin(a) * d], [Math.cos(a + 0.12) * (d + 0.13), y - 0.19, -0.12 + Math.sin(a + 0.12) * (d + 0.13)], 0.045, 0.05, 5, i ? HOT : CORE, 'glow') }
      // A village at its foot, whose people have all got something in their hands to run away with.
      for (const [x, z, c] of [[-0.66, 0.36, RED], [-0.44, 0.52, TEAL], [0.6, 0.4, YELLOW], [0.72, 0.1, RED], [-0.76, 0.04, BLUE]] as [number, number, RGB][]) { m.box(x - 0.08, 0.43, z - 0.07, 0.16, 0.13, 0.14, CREAM); m.spire(x - 0.1, 0.56, z - 0.09, 0.2, 0.18, 0.12, c); m.box(x - 0.02, 0.43, z + 0.072, 0.04, 0.07, 0.004, INK) } for (let i = 0; i < 6; i++) { const x = -0.3 + i * 0.13, z = 0.66 + (i % 2) * 0.08; m.box(x, 0.44, z, 0.035, 0.09, 0.03, SKIN); m.box(x - 0.01, 0.53, z, 0.055, 0.03, 0.04, [RED, CREAM, TEAL][i % 3]) }
      for (let i = 0; i < 5; i++) { const x = 0.35 + r() * 0.5, z = -0.75 + r() * 0.3; m.tube([x, 0.43, z], [x, 0.68, z], 0.08, 0.005, 6, GREEN) }
      sign(m, 'DO NOT FEED', 0, 0.06, 0.9, 0.024, CREAM, of.dark, RED)
    },
    parts: () => [
      ...Array.from({ length: 7 }, (_, i) => part([0, 1.42, -0.12], m => m.soft(0, 0, 0, 0.05, 0.05, 0.05, i % 2 ? HOT : CORE, mid, 0, undefined, 14, 1), (o, t) => { const [u, n] = beat(t, 6, i * 0.05), v = u - 3.8, a = hash2(i, n, 4) * TAU, h = 2.3 * v - 2.6 * v * v; o.visible = v > 0 && h > -0.9; o.position.x += Math.cos(a) * 0.62 * v; o.position.z += Math.sin(a) * 0.62 * v; o.position.y += h })),
      ...puffs(4, [0, 1.45, -0.12], 1.1, 0.13, SMOKE, 3.2, 0.3), ...blaze(2, [0, 1.42, -0.12], 0.18, 0.22, 7),
    ],
  },
  // Four by two: it does fly. It is the other part that they are still working on.
  glider: {
    still(m, of) {
      // A slide on trestles that points at the hole in the wall, with a bow drawn across it.
      for (const s of [-1, 1]) { m.tube([1.7, 0.16, s * 0.3], [-1.5, 1.0, s * 0.3], 0.05, 0.05, 6, RAW); m.box(-1.36, 0, s * 0.3 - 0.05, 0.1, 0.95, 0.1, of.wood); m.box(0.1, 0, s * 0.3 - 0.05, 0.1, 0.56, 0.1, of.wood); m.tube([-1.3, 0.1, s * 0.3], [0.12, 0.5, s * 0.3], 0.03, 0.03, 5, of.dark) } for (let i = 0; i < 9; i++) { const u = i / 8; m.box(1.6 - u * 3.0 - 0.05, 0.19 + u * 0.79, -0.34, 0.1, 0.03, 0.68, lit(RAW, 0.8 + (i % 2) * 0.2)) }
      m.tube([-0.9, 0.9, -1.0], [-1.25, 0.94, 0], 0.04, 0.055, 6, IRON); m.tube([-1.25, 0.94, 0], [-0.9, 0.9, 1.0], 0.055, 0.04, 6, IRON); for (const s of [-1, 1]) m.tube([-0.9, 0.9, s * 1.0], [0.72, 0.52, 0], 0.012, 0.012, 3, CREAM)
      m.box(1.3, 0, 0.42, 0.5, 0.42, 0.4, of.wood); m.box(1.27, 0.42, 0.4, 0.56, 0.05, 0.44, of.dark); helm(m, 1.42, 0.47, 0.6, 0.8, STEEL, 3); helm(m, 1.7, 0.47, 0.62, 0.7, BRASS, 0); sign(m, 'ONE WAY', 0.55, 0.05, 0.62, 0.03, YELLOW, INK, INK)
    },
    parts: of => [
      part([0.0, 1.5, 0], m => {
        // The basket, in which somebody has left their boots.
        m.tube([-0.62, 0, 0], [0.5, 0, 0], 0.17, 0.2, 9, hex('#a8703a')); m.tube([-0.62, 0, 0], [-0.86, 0.02, 0], 0.17, 0.05, 9, RED); m.box(-0.18, 0.14, -0.13, 0.42, 0.08, 0.26, INK); for (const s of [-1, 1]) { m.tube([0.02, 0.12, s * 0.07], [0.02, 0.34, s * 0.07], 0.045, 0.05, 6, of.dark); m.soft(-0.04, 0.36, s * 0.07, 0.09, 0.045, 0.045, of.dark, mid, 0, undefined, 14, 1) }
        m.tube([0.5, 0, 0], [1.05, 0.12, 0], 0.12, 0.04, 7, hex('#a8703a')); m.tri([0.86, 0.1, 0], [1.25, 0.14, 0.3], [1.2, 0.14, 0], TEAL); m.tri([1.25, 0.14, 0.3], [0.86, 0.1, 0], [1.2, 0.14, 0], TEAL); m.tri([0.86, 0.1, 0], [1.2, 0.14, 0], [1.25, 0.14, -0.3], TEAL); m.tri([1.2, 0.14, 0], [0.86, 0.1, 0], [1.25, 0.14, -0.3], TEAL); m.tri([0.86, 0.12, 0], [1.22, 0.14, 0], [1.22, 0.5, 0], RED); m.tri([1.22, 0.14, 0], [0.86, 0.12, 0], [1.22, 0.5, 0], RED)
      }, (o, t) => { o.position.y += Math.sin(t * 1.4) * 0.05; o.rotation.z = -0.2 + Math.sin(t * 1.4 + 0.6) * 0.03 }),
      ...[-1, 1].map(s => part([-0.1, 1.64, s * 0.14], m => { const rib = (i: number): V3 => [0.36 - i * 0.24 - (i === 3 ? 0.04 : 0), 0.2 - Math.abs(i - 1.5) * 0.02, s * (1.25 - Math.abs(i - 2) * 0.18)], root = (i: number): V3 => [0.3 - i * 0.18, 0, 0]; for (let i = 0; i < 4; i++) m.tube(root(i), rib(i), 0.018, 0.012, 4, RAW); for (let i = 0; i < 3; i++) { const c = i % 2 ? CREAM : of.cloth, a = root(i), b = root(i + 1), d = rib(i + 1), e = rib(i); m.quad(a, b, d, e, c); m.quad(e, d, b, a, lit(c, 0.85)) } m.box(-0.1, 0.09, s * 0.62 - 0.08, 0.16, 0.012, 0.16, TEAL) }, (o, t) => { const u = Math.sin(t * 3.1); o.rotation.x = -s * (0.16 + u * 0.3); o.position.y += Math.sin(t * 1.4) * 0.05; o.rotation.z = -0.2 })),
      part([-0.92, 1.7, 0], m => { for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU; m.quad([0, 0, 0], [0.02, Math.cos(a) * 0.34 - Math.sin(a) * 0.06, Math.sin(a) * 0.34 + Math.cos(a) * 0.06], [0, Math.cos(a) * 0.36, Math.sin(a) * 0.36], [-0.02, Math.cos(a) * 0.3 + Math.sin(a) * 0.06, Math.sin(a) * 0.3 - Math.cos(a) * 0.06], RAW); m.quad([-0.02, Math.cos(a) * 0.3 + Math.sin(a) * 0.06, Math.sin(a) * 0.3 - Math.cos(a) * 0.06], [0, Math.cos(a) * 0.36, Math.sin(a) * 0.36], [0.02, Math.cos(a) * 0.34 - Math.sin(a) * 0.06, Math.sin(a) * 0.34 + Math.cos(a) * 0.06], [0, 0, 0], lit(RAW, 0.8)) } m.soft(-0.02, 0, 0, 0.05, 0.05, 0.05, BRASS, mid, 0, undefined, 14, 1) }, (o, t) => { o.position.y += Math.sin(t * 1.4) * 0.05; o.rotation.x = t * 5 }),
    ],
  },
  // Two tiles, on the wall: where they came down.
  landings: {
    still(m, of) {
      m.box(-0.92, 1.02, -0.4, 1.84, 1.26, 0.05, of.wood); m.box(-0.86, 1.08, -0.35, 1.72, 1.14, 0.01, hex('#e8d8a8')); m.box(-0.86, 1.08, -0.345, 0.5, 0.36, 0.008, hex('#8ab8c8')); for (const [x, y] of [[-0.2, 1.78], [0.0, 1.72], [0.16, 1.8]]) m.tri([x - 0.12, y - 0.1, -0.336], [x + 0.12, y - 0.1, -0.336], [x, y + 0.12, -0.336], hex('#b8785a')); for (const [x, y] of [[0.55, 1.3], [0.66, 1.36], [0.48, 1.38]]) disc(m, x, y, -0.334, 0.07, hex('#8aa85a'), undefined, 8)
      const home: V3 = [0.3, 1.5, -0.33]; m.box(home[0] - 0.05, home[1] - 0.05, -0.336, 0.1, 0.1, 0.01, INK); [[-0.64, 1.26], [-0.1, 1.92], [0.68, 1.95], [0.62, 1.2], [0.14, 1.38], [-0.45, 1.62], [0.4, 1.66]].forEach(([x, y], i) => { for (let j = 1; j < 6; j++) m.box(home[0] + ((x - home[0]) * j) / 6 - 0.008, home[1] + ((y - home[1]) * j) / 6 + Math.sin((j / 6) * Math.PI) * 0.1 - 0.008, -0.33, 0.016, 0.016, 0.004, i % 2 ? RED : INK); m.tube([x - 0.045, y - 0.045, -0.328], [x + 0.045, y + 0.045, -0.328], 0.011, 0.011, 3, RED); m.tube([x + 0.045, y - 0.045, -0.328], [x - 0.045, y + 0.045, -0.328], 0.011, 0.011, 3, RED) })
      letters(m, 'LANDINGS', -0.8, 2.08, -0.334, 0.022, INK); m.box(-0.86, 0, -0.36, 1.72, 0.5, 0.42, of.wood); m.box(-0.9, 0.5, -0.38, 1.8, 0.05, 0.48, of.dark); for (let i = 0; i < 4; i++) { const x = -0.66 + i * 0.42; if (i % 2) { m.tube([x, 0.55, -0.16], [x, 0.63, -0.16], 0.12, 0.14, 9, WHITE); m.soft(x, 0.65, -0.16, 0.12, 0.06, 0.1, WHITE, mid, 0, undefined, 14, 1) } else { m.box(x - 0.13, 0.55, -0.28, 0.26, 0.2, 0.22, WHITE); m.box(x - 0.025, 0.6, -0.055, 0.05, 0.11, 0.008, RED); m.box(x - 0.055, 0.63, -0.055, 0.11, 0.05, 0.008, RED) } }
    },
  },
  // Three by three: a table in a cage, with a bell on it. Those who play sit inside, to the west and the east.
  cage: {
    still(m, of, r) {
      const k = 1.62, d = 1.32; m.box(-k, 0.004, -d, k * 2, 0.02, d * 2, hex('#c8a878')); m.box(-k + 0.1, 0.022, -d + 0.1, k * 2 - 0.2, 0.006, d * 2 - 0.2, hex('#a8885a')); disc(m, 0, 0.032, 0, 0.95, of.cloth, undefined, 22, 0.78); disc(m, 0, 0.036, 0, 0.82, hex('#c8a878'), undefined, 22, 0.66)
      const tall = (z: number) => (z > 0.9 ? 0.5 : z > 0 ? 0.95 : 1.75)
      for (const s of [-1, 1]) { for (const [z, h] of [[-d, 1.95], [0, 1.35], [d, 0.72]]) { m.box(s * k - 0.06, 0, z - 0.06, 0.12, h, 0.12, IRON); m.box(s * k - 0.08, h, z - 0.08, 0.16, 0.05, 0.16, STEEL); m.tube([s * k, h + 0.05, z], [s * k, h + 0.2, z], 0.05, 0.004, 5, STEEL) } for (let i = 1; i < 11; i++) { const z = -d + (i / 11) * d * 2; m.box(s * k - 0.012, 0.06, z - 0.012, 0.024, tall(z) * 0.98, 0.024, STEEL) } m.tube([s * k, 1.8, -d], [s * k, 1.05, 0.02], 0.025, 0.025, 5, IRON); m.tube([s * k, 1.0, 0], [s * k, 0.55, d], 0.025, 0.025, 5, IRON); m.box(s * k - 0.02, 0.06, -d, 0.04, 0.04, d * 2, IRON) }
      for (let i = 1; i < 18; i++) m.box(-k + (i / 18) * k * 2 - 0.012, 0.06, -d - 0.012, 0.024, 1.74, 0.024, STEEL); for (const y of [0.06, 0.95, 1.78]) m.box(-k, y, -d - 0.02, k * 2, 0.045, 0.04, IRON)
      // Its front is a chain, so that one can see, and get out.
      for (const s of [-1, 1]) { chains(m, [s * k, 0.6, d], [s * 1.0, 0.36, d]); chains(m, [s * 1.0, 0.36, d], [s * 0.42, 0.5, d]); m.box(s * 0.42 - 0.04, 0, d - 0.04, 0.08, 0.56, 0.08, IRON) } sign(m, 'NO BITING', 0, 1.36, -d + 0.03, 0.042, YELLOW, INK, INK)
      // The table, patched with a shield.
      m.tube([0, 0.03, 0], [0, 0.6, 0], 0.26, 0.2, 8, of.wood); m.tube([0, 0.6, 0], [0, 0.68, 0], 0.76, 0.76, 9, lit(RAW, 0.85)); m.tube([0, 0.61, 0], [0, 0.67, 0], 0.785, 0.785, 9, IRON); game(m, 0, 0.684, -0.02, r, true); for (const s of [-1, 1]) stool(m, s * 1.18, 0, s > 0 ? TEAL : of.cloth, 0.19)
    },
    parts: () => [part([1.62, 2.42, -1.32], m => { turned(m, [[0.17, -0.3], [0.15, -0.24], [0.11, -0.08], [0.04, -0.02]], BRASS, 11); m.soft(0, -0.31, 0, 0.045, 0.045, 0.045, IRON, mid, 0, undefined, 14, 1); m.tube([0, -0.02, 0], [0, 0.05, 0], 0.02, 0.02, 4, IRON); m.tube([0, 0.05, 0], [0, 0.05, 0.001], 0.02, 0.02, 4, IRON) }, (o, t) => { const [u] = beat(t, 12); o.rotation.z = Math.sin(u * 9) * Math.exp(-u * 0.7) * 0.6 })],
  },
  // Two by two: steps of crates to watch from, with what the last ones left on them.
  stands: {
    still(m, of, r) {
      for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) { const x = -0.93 + i * 0.62, z = 0.42 - j * 0.6, h = 0.3 + j * 0.32, c = lit([RAW, of.wood, hex('#a8824e'), hex('#8a5a3a')][(i * 2 + j) % 4], 0.85 + r() * 0.2); m.box(x, 0, z - 0.28, 0.6, h, 0.58, c); m.box(x - 0.005, 0.04, z + 0.3, 0.61, 0.05, 0.012, lit(c, 0.7)); m.box(x - 0.005, h - 0.09, z + 0.3, 0.61, 0.05, 0.012, lit(c, 0.7)); if ((i + j) % 3 === 0) m.quad([x + 0.12, 0.1, z + 0.306], [x + 0.2, 0.1, z + 0.306], [x + 0.48, h - 0.1, z + 0.306], [x + 0.4, h - 0.1, z + 0.306], lit(c, 0.75)) }
      m.box(-0.8, 0.3, 0.3, 0.34, 0.06, 0.3, of.cloth); m.soft(0.6, 0.69, -0.18, 0.2, 0.07, 0.18, TEAL, mid, 0, undefined, 14, 1); m.tube([-0.16, 0.62, -0.05], [-0.16, 0.84, -0.05], 0.1, 0.13, 9, RED); for (let i = 0; i < 9; i++) m.soft(-0.16 + (r() - 0.5) * 0.2, 0.86 + r() * 0.06, -0.05 + (r() - 0.5) * 0.18, 0.04, 0.035, 0.04, hex('#f6e2a0'), mid, 0, undefined, 14, 1); m.tube([0.2, 0.3, 0.44], [0.2, 0.46, 0.44], 0.06, 0.06, 8, STEEL); for (let i = 0; i < 5; i++) m.box(-0.5 + r() * 1.2, 0.302, 0.24 + r() * 0.3, 0.05, 0.02, 0.05, hex('#f6e2a0'))
      // A great hand of felt, for pointing at whoever is losing.
      m.tube([0.62, 0.94, -0.78], [0.62, 1.2, -0.78], 0.05, 0.05, 6, SKIN); m.box(0.44, 1.18, -0.85, 0.36, 0.34, 0.13, GREEN); m.box(0.46, 1.5, -0.85, 0.12, 0.4, 0.13, GREEN); m.box(0.32, 1.24, -0.85, 0.13, 0.14, 0.13, GREEN); letters(m, '2', 0.57, 1.24, -0.715, 0.04, WHITE)
    },
    parts: of => [part([-0.72, 0.94, -0.72], m => { m.tube([0, 0, 0], [0, 1.15, 0], 0.025, 0.02, 5, RAW); for (const z of [0.012, -0.012]) { const q: V3[] = [[0, 0.62, z], [0.72, 0.68, z], [0.72, 1.06, z], [0, 1.14, z]]; if (z > 0) m.quad(q[0], q[1], q[2], q[3], of.cloth); else m.quad(q[3], q[2], q[1], q[0], of.cloth) } letters(m, 'GO GRUB', 0.06, 0.8, 0.016, 0.026, CREAM) }, (o, t) => { o.rotation.z = -0.12 + Math.sin(t * 3.2) * 0.2; o.rotation.y = Math.sin(t * 3.2 + 0.8) * 0.2 })],
  },
  // Three by two: this week's takings, and who sees to them at night, which is also when it's day.
  hoard: {
    still(m, of, r) {
      m.box(-1.45, 0.004, -0.8, 2.9, 0.012, 1.65, of.cloth); m.box(-1.35, 0.01, -0.7, 2.7, 0.012, 1.45, lit(of.cloth, 0.7))
      m.soft(0, 0.0, -0.1, 1.3, 0.42, 0.72, lit(GOLD, 0.85), r, 0.08); m.soft(-0.5, 0.1, -0.25, 0.7, 0.45, 0.5, GOLD, r, 0.08); m.soft(0.7, 0.02, 0.05, 0.6, 0.3, 0.45, lit(GOLD, 0.95), r, 0.08)
      for (let i = 0; i < 60; i++) { const a = r() * TAU, d = 0.35 + r() * 0.75, x = Math.cos(a) * d * 1.25, z = -0.08 + Math.sin(a) * d * 0.72, y = Math.max(0.03, 0.44 * Math.sqrt(Math.max(0, 1 - (x / 1.3) ** 2 - ((z + 0.1) / 0.72) ** 2))); m.tube([x, y, z], [x + (r() - 0.5) * 0.02, y + 0.02, z], 0.05, 0.05, 7, lit(GOLD, 0.95 + r() * 0.35)) }
      for (let i = 0; i < 9; i++) card(m, -1.1 + r() * 2.3, 0.05 + r() * 0.02, 0.45 + r() * 0.25, some(r, FRAMES), r() < 0.5); turned(m, [[0.12, 0.3], [0.05, 0.36], [0.05, 0.44], [0.13, 0.56], [0.14, 0.68]], BRASS, 10, 1.02, -0.22); m.tube([-1.12, 0.26, -0.1], [-1.12, 0.36, -0.1], 0.14, 0.15, 10, lit(GOLD, 1.2)); for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU; m.box(-1.12 + Math.cos(a) * 0.13 - 0.02, 0.36, -0.1 + Math.sin(a) * 0.13 - 0.02, 0.04, 0.09, 0.04, lit(GOLD, 1.25)) }
      m.box(-1.5, 0, -0.85, 0.5, 0.32, 0.34, of.wood); m.box(-1.52, 0.32, -0.87, 0.54, 0.06, 0.38, of.dark); keg(m, 1.25, -0.6, 0.6, 0.24, of.wood)
    },
    parts: () => { const c = hex('#3f9a86'), pale = hex('#d8e8b0'), dark = lit(c, 0.7); return [
      part([0.05, 0.34, -0.12], m => { m.soft(0, 0.16, 0, 0.56, 0.26, 0.36, c, mid); for (let i = 0; i < 7; i++) { const u = -0.45 + i * 0.15; m.tube([u, 0.38 - Math.abs(u) * 0.22, -0.02], [u + 0.05, 0.54 - Math.abs(u) * 0.3, -0.04], 0.05, 0.004, 4, hex('#f0b040')) } for (const [x, z] of [[-0.3, 0.3], [0.34, 0.28]]) m.soft(x, 0.03, z, 0.15, 0.07, 0.11, c, mid, 0, undefined, 14, 1)
        // One wing over itself, like a blanket.
        const w: V3 = [0.16, 0.42, 0.05], tip: V3[] = [[-0.34, 0.3, 0.3], [-0.06, 0.16, 0.42], [0.24, 0.12, 0.44], [0.5, 0.22, 0.3]]; for (let i = 0; i < 3; i++) { m.tri(w, tip[i], tip[i + 1], i % 2 ? dark : lit(c, 0.84)); m.tri(tip[i + 1], tip[i], w, dark) } for (const p of tip) m.tube(w, p, 0.02, 0.012, 4, lit(c, 1.2)) }, (o, t) => { const u = Math.sin(t * 1.15); o.scale.set(1 + u * 0.012, 1 + u * 0.06, 1 + u * 0.02) }),
      part([-0.55, 0.44, 0.28], m => { m.tube([0.2, 0.06, -0.24], [0.06, 0.04, -0.06], 0.14, 0.12, 8, c); m.soft(0, 0.04, 0, 0.19, 0.13, 0.16, lit(c, 1.06), mid); m.soft(-0.06, 0, 0.15, 0.13, 0.08, 0.13, lit(c, 1.14), mid, 0, undefined, 14, 1); m.soft(-0.05, -0.05, 0.12, 0.12, 0.04, 0.12, pale, mid, 0, undefined, 14, 1); for (const s of [-1, 1]) { m.tube([s * 0.1 + 0.03, 0.13, -0.06], [s * 0.16 + 0.1, 0.3, -0.16], 0.035, 0.005, 5, BONE); m.box(s * 0.095 - 0.05, 0.075, 0.12, 0.08, 0.016, 0.014, INK); m.box(-0.06 + s * 0.045 - 0.012, 0.04, 0.27, 0.024, 0.02, 0.01, INK) } }, (o, t) => { o.position.y += Math.sin(t * 1.15 - 0.5) * 0.015; const [u] = beat(t, 14); o.rotation.z = u < 0.8 ? Math.sin((u / 0.8) * TAU) * 0.12 : 0 }),
      part([0.52, 0.4, -0.1], m => { const p: V3[] = [[0, 0, 0], [0.34, -0.06, 0.12], [0.42, -0.14, 0.36], [0.2, -0.24, 0.55]]; for (let i = 1; i < 4; i++) m.tube(p[i - 1], p[i], 0.13 - i * 0.03, 0.1 - i * 0.03, 7, c); m.tri([0.24, -0.22, 0.52], [0.02, -0.24, 0.52], [0.12, -0.25, 0.7], hex('#f0b040')) }, (o, t) => { o.rotation.y = Math.sin(t * 0.8) * 0.08 }),
      ...puffs(3, [-0.62, 0.5, 0.56], 0.8, 0.065, SMOKE, 3.4, 0.22),
    ] },
  },
}

/** Two rounds about the kegs, for a fuse that is always nearly there. */
const FUSE: V3[] = [...Array.from({ length: 22 }, (_, i): V3 => { const a = 0.9 + (i / 21) * TAU * 1.4, k = 1 - i * 0.013; return [Math.cos(a) * 1.0 * k, 0.02, Math.sin(a) * 0.72 * k] }), [0.0, 0.3, -0.36], [0.02, 0.56, -0.2]]

export const REDS: Record<string, Odd> = { ...SMITHS, ...GOBLINS }
