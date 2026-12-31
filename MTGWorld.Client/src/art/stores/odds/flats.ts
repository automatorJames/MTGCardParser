import { hoop, part, type Part, puffs } from '../../towns/kit.ts'
import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { ammonite, BONE, CLAY, CRATE, jug, LAYERS, SAND, SHADE } from '../dig.ts'
import { card, CREAM, disc, FRAMES, GOLD, INK, letters, long, PACKS, row, some, upright, type V3 } from '../kit.ts'
import { ringModel, ringParts } from '../rings.ts'
import { BLUE, GREEN, mid, type Odd, PEWTER, PINK, RED, skull, stool, table, TAU, WHITE, YELLOW } from './kit.ts'

// What stands about in the shops of the flats, and nowhere else: what was dug up, what it was dug up with, and lizards.
// What stands along the wall has it 0.4 behind its middle; everything else is about the middle of the tiles it takes (world/shops/lands/flats.ts).

const WOOD = hex('#8a6240'), ROPE = hex('#d8c090'), BRASS = hex('#d8a040'), TERRA = hex('#d0a070')
/** A strip with words on it, by its middle. */
const label = (m: Model, text: string, x: number, y: number, z: number, k: number, c: RGB = CREAM, ink: RGB = INK) => { const w = long(text, k); m.box(x - w / 2 - k * 2, y, z, w + k * 4, k * 9, 0.015, c); letters(m, text, x - w / 2, y + k * 2, z + 0.018, k, ink) }
/** A crate of slats that faces south, by the middle of its foot at the back. */
function crate(m: Model, x: number, y: number, z: number, w: number, h: number, d: number, r: () => number) { m.box(x - w / 2, y, z, w, h, d, lit(CRATE, 0.82)); const n = Math.max(2, Math.round(h / 0.18)); for (let i = 0; i < n; i++) m.box(x - w / 2 + 0.01, y + (i * h) / n + 0.015, z + d, w - 0.02, h / n - 0.03, 0.015, lit(CRATE, 0.95 + r() * 0.16)); for (const s of [0, 1]) m.box(x - w / 2 + s * (w - 0.07), y, z + d + 0.01, 0.07, h, 0.02, lit(CRATE, 0.72)) }
/** A lizard on its belly that looks east, or west with s = -1. up is how high it holds its head. */
function lizard(m: Model, x: number, y: number, z: number, k: number, c: RGB, s = 1, up = 0.1) {
  const p = (u: number, v: number, w: number): V3 => [x + s * u * k, y + v * k, z + w * k]; m.soft(...p(0, 0.09, 0), 0.24 * k, 0.09 * k, 0.12 * k, c, mid); m.soft(...p(0.02, 0.07, 0.05), 0.17 * k, 0.05 * k, 0.09 * k, lit(c, 1.3), mid); m.tube(p(0.16, 0.1, 0), p(0.3, 0.1 + up, 0), 0.075 * k, 0.06 * k, 7, c); m.soft(...p(0.38, 0.13 + up, 0), 0.13 * k, 0.075 * k, 0.09 * k, lit(c, 1.08), mid)
  const tail: V3[] = [p(-0.18, 0.09, 0), p(-0.42, 0.05, 0.05), p(-0.62, 0.04, -0.02), p(-0.8, 0.05, 0.08)]; for (let i = 1; i < 4; i++) m.tube(tail[i - 1], tail[i], (0.085 - i * 0.02) * k, (0.065 - i * 0.02) * k, 6, lit(c, i % 2 ? 0.94 : 1.1))
  for (const t of [-1, 1]) { m.box(x + s * 0.4 * k - 0.018 * k, y + (0.16 + up) * k, z + t * 0.075 * k - 0.014 * k, 0.036 * k, 0.045 * k, 0.028 * k, INK); for (const u of [-0.14, 0.14]) { m.tube(p(u, 0.08, t * 0.09), p(u + 0.03, 0.06, t * 0.2), 0.03 * k, 0.024 * k, 5, c); m.tube(p(u + 0.03, 0.06, t * 0.2), p(u + 0.07, 0, t * 0.21), 0.024 * k, 0.03 * k, 5, c) } }
  for (let i = 0; i < 4; i++) m.tri(p(-0.13 + i * 0.09, 0.165, 0.012), p(-0.07 + i * 0.09, 0.165, 0.012), p(-0.11 + i * 0.09, 0.225, 0), lit(c, 0.7))
}
const LIZ = ['#7ab04a', '#e09a3a', '#4aa09a', '#c8605a'].map(hex)
/** Something that goes from 0 to 1 and stops there, and back again, in so many seconds: for lids and buckets. */
const ebb = (t: number, time: number, rest = 0.3) => { const u = (t % time) / time, go = (1 - rest * 2) / 2, k = u < go ? u / go : u < go + rest ? 1 : u < go * 2 + rest ? 1 - (u - go - rest) / go : 0; return k * k * (3 - 2 * k) }
const flame = (at: V3, k: number): Part[] => [[hex('#ff8a2a'), 1, 0], [hex('#ffd860'), 0.62, 0.03]].map(([c, q, z]) => part([at[0], at[1], at[2] + (z as number)], m => { const g = k * (q as number); m.tri([-g * 0.42, 0, 0], [g * 0.42, 0, 0], [0, g, 0], c as RGB, 'glow'); m.tri([-g * 0.4, 0, 0.01], [0, 0, 0.01], [-g * 0.24, g * 0.62, 0.01], c as RGB, 'glow'); m.tri([0, 0, 0.01], [g * 0.4, 0, 0.01], [g * 0.22, g * 0.7, 0.01], c as RGB, 'glow') }, (o, t) => { o.scale.set(1 + Math.sin(t * 9 + k) * 0.12, 1 + Math.sin(t * 13 + (q as number) * 4) * 0.2, 1); o.position.x += Math.sin(t * 7) * 0.02 }))

export const FLATS: Record<string, Odd> = {
  // A shaft that goes a good way down, and a bucket that comes up out of it with whatever they have found. Three tiles by two.
  winch: {
    still(m, _of, r) {
      m.box(-0.86, 0.002, -0.62, 1.72, 0.004, 1.24, INK); LAYERS.slice(1).forEach((c, i) => m.quad([-0.86, 0.01, -0.62 + (i + 1) * 0.1], [0.86, 0.01, -0.62 + (i + 1) * 0.1], [0.86, 0.01, -0.62 + i * 0.1], [-0.86, 0.01, -0.62 + i * 0.1], lit(c, 1 - i * 0.12)))
      for (const [x, c] of [[-0.55, FRAMES[3]], [0.2, FRAMES[1]], [0.58, FRAMES[4]]] as [number, RGB][]) m.quad([x, 0.014, -0.3], [x + 0.13, 0.014, -0.32], [x + 0.15, 0.014, -0.48], [x + 0.02, 0.014, -0.46], c)
      for (const s of [-1, 1]) { m.box(-1.08, 0, s > 0 ? 0.62 : -0.8, 2.16, 0.12, 0.18, WOOD); m.box(s > 0 ? 0.86 : -1.08, 0, -0.62, 0.22, 0.12, 1.24, lit(WOOD, 0.9)) } for (let i = 0; i < 9; i++) m.box(-1 + i * 0.24, 0.121, i % 2 ? 0.66 : -0.76, 0.05, 0.01, 0.05, INK)
      // The frame is of two legs that were long enough.
      for (const s of [-1, 1]) { for (const t of [-1, 1]) { m.tube([s * 1.22, 0, t * 0.72], [s * 1.06, 1.86, 0], 0.085, 0.065, 7, BONE); m.tube([s * 1.22, 0, t * 0.72], [s * 1.22, 0.12, t * 0.72], 0.13, 0.1, 7, lit(BONE, 0.92)) } m.tube([s * 1.15, 0.85, -0.38], [s * 1.15, 0.85, 0.38], 0.04, 0.04, 5, WOOD); m.tube([s * 1.06 - 0.06, 1.78, 0], [s * 1.06 + 0.06, 1.78, 0], 0.14, 0.14, 8, ROPE) }
      label(m, 'MIND THE HOLE', 0, 0.3, 0.76, 0.024, YELLOW); for (const s of [-1, 1]) m.box(s * 0.5 - 0.025, 0, 0.74, 0.05, 0.32, 0.03, WOOD)
      for (let i = 0; i < 5; i++) m.soft(-1.1 + r() * 0.35, 0.1 + i * 0.05, 0.85 + r() * 0.1, 0.17, 0.09, 0.12, lit(SAND, 0.85 + r() * 0.2), mid)
    },
    parts: () => {
      const down = (t: number) => 1.42 - ebb(t, 12, 0.18) * 1.75
      return [
        part([0, 1.82, 0], m => { m.tube([-1.3, 0, 0], [1.3, 0, 0], 0.045, 0.045, 7, WOOD); m.tube([-0.3, 0, 0], [0.3, 0, 0], 0.13, 0.13, 9, ROPE); for (const s of [-1, 1]) m.tube([s * 0.34, 0, 0], [s * 0.3, 0, 0], 0.19, 0.19, 10, WOOD); m.box(1.28, -0.03, -0.03, 0.05, 0.32, 0.06, WOOD); m.tube([1.28, 0.27, 0], [1.46, 0.27, 0], 0.03, 0.03, 6, RED) }, (o, t) => { o.rotation.x = -down(t) * 7 }),
        part([0, 1.7, 0], m => m.box(-0.015, -1, -0.015, 0.03, 1, 0.03, ROPE), (o, t) => { o.scale.set(1, Math.max(0.05, 1.7 - Math.max(0.02, down(t) + 0.34)), 1) }),
        part([0, 0, 0], m => { m.tube([0, 0, 0], [0, 0.3, 0], 0.18, 0.24, 11, WOOD); for (const y of [0.05, 0.22]) m.tube([0, y, 0], [0, y + 0.035, 0], 0.195 + y * 0.18, 0.2 + y * 0.18, 11, PEWTER); m.tube([-0.23, 0.28, 0], [0, 0.46, 0], 0.013, 0.013, 4, INK); m.tube([0.23, 0.28, 0], [0, 0.46, 0], 0.013, 0.013, 4, INK); for (let i = 0; i < 4; i++) upright(m, -0.13 + i * 0.085, 0.22 + (i % 2) * 0.05, 0.1 - (i % 2) * 0.12, FRAMES[(i * 2 + 1) % 5], 0.85) }, (o, t) => { const y = down(t); o.visible = y > -0.24; o.position.y = Math.max(-0.29, y - 0.12); o.rotation.y = Math.sin(t * 0.9) * 0.3 }),
      ]
    },
  },
  // What the frog holds, framed; and his desk, which is of his own size. Two tiles along the wall.
  lease: {
    still(m) {
      m.box(-0.78, 0.92, -0.4, 1.56, 1.2, 0.06, BRASS); m.box(-0.71, 0.99, -0.335, 1.42, 1.06, 0.01, hex('#2f6a5a')); m.box(-0.62, 1.05, -0.32, 1.24, 0.94, 0.01, hex('#f8f0d8')); letters(m, 'LEASE', -long('LEASE', 0.042) / 2, 1.73, -0.305, 0.042, hex('#2a5a4a'))
      for (let i = 0; i < 5; i++) m.box(-0.5, 1.6 - i * 0.075, -0.306, i === 4 ? 0.5 : 1 - (i % 2) * 0.12, 0.022, 0.003, hex('#8a7a62')); disc(m, 0.34, 1.21, -0.3, 0.115, RED, undefined, 12); disc(m, 0.34, 1.21, -0.295, 0.075, lit(RED, 1.25), undefined, 10)
      // His name: a foot, in green.
      for (const a of [0.5, 1.1, 1.7, 2.3]) m.tube([-0.3, 1.13, -0.3], [-0.3 + Math.cos(a) * 0.13, 1.13 + Math.sin(a) * 0.13, -0.3], 0.022, 0.03, 5, GREEN); m.box(-0.5, 1.095, -0.306, 0.45, 0.012, 0.003, INK)
      m.box(-0.62, 0.4, -0.3, 1.24, 0.06, 0.52, WOOD); for (const s of [-1, 1]) m.box(s * 0.5 - 0.11, 0, -0.26, 0.22, 0.4, 0.44, lit(WOOD, 0.85)); for (const s of [-1, 1]) for (const y of [0.06, 0.23]) m.box(s * 0.5 - 0.08, y, 0.181, 0.16, 0.13, 0.012, lit(WOOD, 1.15))
      m.box(-0.45, 0.46, -0.1, 0.3, 0.03, 0.22, CREAM); m.box(-0.42, 0.49, -0.08, 0.26, 0.03, 0.2, WHITE); m.tube([0.42, 0.46, 0], [0.42, 0.55, 0], 0.05, 0.045, 7, INK); m.tube([0.42, 0.54, 0], [0.55, 0.84, -0.04], 0.008, 0.03, 4, WHITE); m.tube([-0.02, 0.46, -0.16], [-0.02, 0.5, -0.16], 0.07, 0.07, 8, BRASS); m.tube([-0.02, 0.5, -0.16], [0.02, 0.72, -0.16], 0.012, 0.012, 4, BRASS); m.tube([0.02, 0.74, -0.16], [0.02, 0.68, -0.14], 0.04, 0.11, 8, hex('#3f8f6a'))
    },
    // He is in, on some days, and signs something.
    parts: () => [part([0.14, 0.46, 0.0], m => { const g = hex('#7aa85a'); m.soft(0, 0.12, 0, 0.16, 0.12, 0.14, g, mid); m.soft(0, 0.09, 0.07, 0.12, 0.09, 0.09, hex('#d8e0a0'), mid); for (const s of [-1, 1]) { m.soft(s * 0.075, 0.25, 0.04, 0.05, 0.05, 0.045, lit(g, 1.12), mid); disc(m, s * 0.075, 0.255, 0.09, 0.03, WHITE, undefined, 8); disc(m, s * 0.075, 0.255, 0.094, 0.015, INK, undefined, 6); m.soft(s * 0.16, 0.03, 0.08, 0.06, 0.03, 0.07, g, mid); hoop(m, s * 0.075, 0.255, 0.1, 0.042, 0.007, BRASS, false, 10) } m.box(-0.05, 0.13, 0.142, 0.1, 0.012, 0.006, INK) }, (o, t) => { const u = t % 5; o.position.y += u < 0.25 ? Math.sin((u / 0.25) * Math.PI) * 0.09 : 0; o.scale.set(1 + Math.sin(t * 2.4) * 0.03, 1 - Math.sin(t * 2.4) * 0.03, 1); o.rotation.y = Math.sin(t * 0.5) * 0.4 })],
  },
  // The sieve, which takes the sand out of the cards and, when it feels like it, the cards out of the sand. Three tiles by two.
  sieve: {
    still(m, _of, r) {
      for (const s of [-1, 1]) { for (const t of [-1, 1]) m.tube([s * 1.24, 0, t * 0.55], [s * 1.12, 1.95, 0], 0.06, 0.05, 6, WOOD); m.tube([s * 1.19, 0.55, -0.4], [s * 1.19, 0.55, 0.4], 0.035, 0.035, 5, WOOD) } m.tube([-1.25, 1.95, 0], [1.25, 1.95, 0], 0.06, 0.06, 7, lit(WOOD, 1.15)); for (const x of [-0.72, 0.72]) m.tube([x - 0.05, 1.95, 0], [x + 0.05, 1.95, 0], 0.085, 0.085, 8, PEWTER)
      m.tube([0, 0, 0.02], [0, 0.42, 0], 0.78, 0.06, 18, lit(SAND, 0.94)); m.tube([0.2, 0, 0.3], [0.2, 0.2, 0.28], 0.5, 0.04, 14, SAND)
      // Those that have been through it, squared up; and those that are to go through it still.
      crate(m, -1.05, 0, 0.42, 0.56, 0.32, 0.4, r); for (let i = 0; i < 6; i++) m.box(-1.27 + i * 0.075, 0.24, 0.5, 0.055, 0.22, 0.24, some(r, PACKS)); label(m, 'CLEAN', -1.05, 0.08, 0.855, 0.02); crate(m, 1.02, 0, 0.42, 0.56, 0.32, 0.4, r); m.soft(1.02, 0.34, 0.62, 0.25, 0.12, 0.17, SAND, mid); for (let i = 0; i < 4; i++) upright(m, 0.86 + i * 0.1, 0.34, 0.66 - (i % 2) * 0.08, some(r, FRAMES), 0.7); label(m, 'SANDY', 1.02, 0.08, 0.855, 0.02)
    },
    parts: (_, r) => {
      const swing = (t: number) => Math.sin(t * 3.4) * (t % 9 < 6.5 ? 0.17 : 0.03), cards = Array.from({ length: 7 }, () => [r() * 1.3 - 0.65, r() * 0.5 - 0.25, r() * 5] as const)
      return [
        part([0, 1.93, 0], m => { for (const x of [-0.72, 0.72]) for (const z of [-0.36, 0.36]) m.tube([x, 0, 0], [x, -0.86, z], 0.012, 0.012, 4, ROPE); const y = -1.0; m.box(-0.9, y, -0.46, 1.8, 0.17, 0.05, CRATE); m.box(-0.9, y, 0.41, 1.8, 0.17, 0.05, lit(CRATE, 1.08)); for (const s of [-1, 1]) m.box(s * 0.875 - 0.025, y, -0.46, 0.05, 0.17, 0.92, lit(CRATE, 0.9)); m.box(-0.88, y + 0.02, -0.44, 1.76, 0.008, 0.88, lit(SAND, 0.82)); for (let i = 1; i < 14; i++) m.box(-0.88 + i * 0.126, y + 0.029, -0.42, 0.012, 0.006, 0.84, SHADE); for (let i = 1; i < 7; i++) m.box(-0.86, y + 0.029, -0.42 + i * 0.12, 1.72, 0.006, 0.012, SHADE); label(m, 'SHAKE WELL', 0, y + 0.0, 0.462, 0.018, CREAM) }, (o, t) => { o.rotation.z = swing(t) }),
        ...cards.map(([x, z, off], i) => part([0, 1.93, 0], m => { const u = x, v = -0.95; m.box(u - 0.1, v, z - 0.135, 0.2, 0.012, 0.27, [...FRAMES, PACKS[5]][i]); m.box(u - 0.075, v + 0.012, z - 0.1, 0.15, 0.004, 0.12, CREAM) }, (o, t) => { o.rotation.z = swing(t); o.position.y += Math.max(0, Math.sin(t * 6.8 + off)) * (t % 9 < 6.5 ? 0.07 : 0) })),
        ...Array.from({ length: 14 }, (_, i) => part([-0.7 + (i % 7) * 0.23, 0, -0.2 + (i % 3) * 0.2], m => m.box(-0.015, 0, -0.015, 0.03, 0.05, 0.03, hex('#f6e4ae')), (o, t) => { const u = (t * 1.5 + i * 0.37) % 1; o.visible = t % 9 < 6.8; o.position.y = 0.92 - u * u * 0.75; o.position.x += Math.sin(swing(t)) * -0.5 }))
      ]
    },
  },
  // The camp's kitchen: a kettle on three legs over a fire, and a table with everything one may eat with sand on it. Three tiles along the wall.
  kettle: {
    still(m, of, r) {
      for (let i = 0; i < 9; i++) { const a = (i / 9) * TAU; m.soft(-0.82 + Math.cos(a) * 0.42, 0.06, 0.02 + Math.sin(a) * 0.32, 0.12, 0.09, 0.1, lit(hex('#a89a88'), 0.85 + r() * 0.3), mid) } for (const a of [0.4, 1.5, 2.6]) m.tube([-0.82 - Math.cos(a) * 0.26, 0.07, 0.02 - Math.sin(a) * 0.16], [-0.82 + Math.cos(a) * 0.26, 0.1, 0.02 + Math.sin(a) * 0.16], 0.045, 0.04, 6, SHADE)
      for (const [x, z] of [[-1.34, 0.34], [-0.3, 0.34], [-0.82, -0.36]]) m.tube([x, 0, z], [-0.82, 1.62, 0], 0.03, 0.025, 5, WOOD); m.tube([-0.82, 1.6, 0], [-0.82, 1.02, 0], 0.012, 0.012, 4, INK)
      m.box(-0.12, 0.54, -0.38, 1.5, 0.06, 0.72, CRATE); for (const x of [-0.06, 1.26]) for (const z of [-0.34, 0.24]) m.box(x, 0, z, 0.07, 0.54, 0.07, SHADE); m.box(-0.12, 0.34, 0.33, 1.5, 0.21, 0.012, of.cloth); for (let i = 0; i < 6; i++) m.tri([-0.12 + i * 0.25, 0.34, 0.342], [0.005 + i * 0.25, 0.22, 0.342], [0.13 + i * 0.25, 0.34, 0.342], i % 2 ? CREAM : of.cloth)
      // Flat bread, dates, a cheese with a bite out of it, and cups.
      for (let i = 0; i < 6; i++) m.tube([0.14, 0.6 + i * 0.035, -0.02], [0.14, 0.63 + i * 0.035, -0.02], 0.2, 0.19, 12, lit(hex('#dcae6a'), 0.88 + (i % 2) * 0.16)); m.tube([0.62, 0.6, 0.06], [0.62, 0.7, 0.06], 0.12, 0.2, 11, hex('#3f8f8c')); for (let i = 0; i < 9; i++) m.box(0.5 + (i % 4) * 0.065, 0.69 + Math.floor(i / 4) * 0.035, 0.0 + (i % 3) * 0.05, 0.065, 0.045, 0.04, lit(hex('#7a3f28'), 0.85 + r() * 0.4)); m.tube([1.08, 0.6, -0.02], [1.08, 0.74, -0.02], 0.2, 0.2, 14, hex('#f0d488')); m.box(1.14, 0.61, 0.08, 0.14, 0.14, 0.14, CREAM); for (let i = 0; i < 4; i++) m.tube([-0.02 + i * 0.13, 0.6, 0.26], [-0.02 + i * 0.13, 0.7, 0.26], 0.04, 0.05, 7, i % 2 ? CLAY : WHITE)
      // Pans and onions, on a line above.
      m.tube([-0.2, 1.78, -0.34], [1.36, 1.78, -0.34], 0.02, 0.02, 5, WOOD); for (const [x, k] of [[0.0, 0.14], [0.36, 0.18], [0.76, 0.12]]) { m.box(x - 0.012, 1.45, -0.33, 0.024, 0.33, 0.02, INK); m.tube([x, 1.38, -0.36], [x, 1.38, -0.3], k, k * 0.85, 12, x > 0.5 ? BRASS : hex('#c87848')) } for (let i = 0; i < 5; i++) m.soft(1.14 + (i % 2) * 0.1, 1.68 - i * 0.09, -0.32, 0.075, 0.07, 0.07, i % 2 ? hex('#c8704a') : hex('#e8d0a0'), mid)
    },
    parts: () => [
      ...flame([-0.82, 0.1, 0.1], 0.42), part([-0.82, 0.66, 0], m => { m.soft(0, 0.16, 0, 0.29, 0.21, 0.27, hex('#4a4650'), mid); m.tube([0.24, 0.16, 0.04], [0.44, 0.34, 0.08], 0.05, 0.03, 6, hex('#4a4650')); hoop(m, 0, 0.32, 0, 0.2, 0.016, PEWTER, false, 14); m.box(-0.26, 0.12, 0.25, 0.52, 0.04, 0.012, hex('#6a6674')) }, (o, t) => { o.rotation.z = Math.sin(t * 1.3) * 0.05 }),
      part([-0.82, 1.0, 0], m => { m.tube([0, 0, 0], [0, 0.05, 0], 0.17, 0.12, 11, hex('#5e5a68')); m.soft(0, 0.075, 0, 0.035, 0.03, 0.035, RED, mid) }, (o, t) => { const on = t % 4 < 2.4 ? 1 : 0; o.position.y += on * Math.abs(Math.sin(t * 17)) * 0.03; o.rotation.z = on * Math.sin(t * 23) * 0.1 }), ...puffs(5, [-0.36, 1.02, 0.08], 0.75, 0.075, hex('#f4ece0'), 2.8, 0.16),
    ],
  },
  // What has been packed, and what has packed itself. Three tiles along the wall.
  crates: {
    still(m, _of, r) {
      crate(m, -0.88, 0, -0.38, 0.98, 0.72, 0.66, r); crate(m, 0.16, 0, -0.38, 0.98, 0.6, 0.7, r); crate(m, 1.04, 0, -0.36, 0.68, 0.86, 0.6, r); crate(m, -0.72, 0.74, -0.38, 0.86, 0.56, 0.56, r); crate(m, 0.24, 0.62, -0.38, 0.8, 0.5, 0.56, r); crate(m, -0.3, 1.32, -0.38, 0.8, 0.42, 0.5, r)
      label(m, 'SKULLS', -0.88, 0.25, 0.31, 0.028); label(m, 'JUGS', 0.16, 0.18, 0.35, 0.03); label(m, 'LEFT', 1.04, 0.52, 0.27, 0.026, YELLOW); label(m, 'LEGS', 1.04, 0.25, 0.27, 0.026, YELLOW); label(m, 'EMPTY', -0.72, 0.9, 0.21, 0.028); label(m, 'RARES?', 0.24, 0.77, 0.21, 0.026); label(m, 'STRAW', -0.3, 1.42, 0.15, 0.028)
      for (let i = 0; i < 26; i++) { const x = -0.62 + r() * 0.64, z = -0.3 + r() * 0.36; m.tube([x, 1.7, z], [x + (r() - 0.5) * 0.24, 1.84 + r() * 0.1, z + 0.06], 0.012, 0.008, 3, r() < 0.5 ? YELLOW : hex('#d8b860')) } m.tube([1.04, 0.86, -0.1], [1.04, 1.5, -0.12], 0.06, 0.055, 7, BONE); for (const x of [0.97, 1.11]) m.soft(x, 1.53, -0.12, 0.09, 0.08, 0.08, BONE, mid); m.tube([0.86, 0.86, -0.1], [0.82, 1.32, -0.14], 0.055, 0.05, 7, lit(BONE, 0.93)); m.soft(0.82, 1.35, -0.14, 0.09, 0.075, 0.08, BONE, mid); skull(m, 0.5, 1.12, -0.14, 0.24)
    },
    // The empty one has a tail.
    parts: () => [part([-0.34, 0.86, 0.2], m => { const c = LIZ[1]; const p: V3[] = [[0, 0, 0], [0.05, 0.02, 0.14], [0.17, 0.03, 0.2], [0.3, 0.1, 0.18], [0.34, 0.22, 0.16]]; for (let i = 1; i < 5; i++) m.tube(p[i - 1], p[i], 0.075 - i * 0.012, 0.063 - i * 0.012, 7, lit(c, i % 2 ? 1 : 1.2)) }, (o, t) => { const calm = t % 6 > 3.6; o.rotation.y = Math.sin(t * (calm ? 0.8 : 5)) * (calm ? 0.1 : 0.42); o.rotation.z = Math.sin(t * 2.1) * 0.12 })],
  },
  // Three large jars, and somebody in the middle one. Two tiles along the wall.
  jars: {
    still(m, of) {
      const big = (x: number, z: number, k: number, c: RGB, trim: RGB) => { m.tube([x, 0, z], [x, 0.42 * k, z], 0.2 * k, 0.36 * k, 14, c); m.tube([x, 0.42 * k, z], [x, 0.9 * k, z], 0.36 * k, 0.24 * k, 14, lit(c, 1.05)); m.tube([x, 0.9 * k, z], [x, k, z], 0.2 * k, 0.26 * k, 14, lit(c, 0.88)); m.tube([x, k, z], [x, k + 0.005, z], 0.2 * k, 0.2 * k, 12, INK); m.tube([x, 0.48 * k, z], [x, 0.58 * k, z], 0.355 * k, 0.335 * k, 14, trim); for (let i = 0; i < 9; i++) { const a = (i / 9) * TAU; m.box(x + Math.cos(a) * 0.36 * k - 0.025, 0.36 * k, z + Math.sin(a) * 0.36 * k - 0.025, 0.05, 0.05, 0.05, trim) } }
      big(-0.58, -0.02, 1.0, CLAY, CREAM); big(0.12, -0.08, 1.35, TERRA, of.cloth); big(0.68, 0.06, 0.82, hex('#8a5a3a'), YELLOW); m.tube([-0.58, 1.0, -0.02], [-0.58, 1.07, -0.02], 0.3, 0.26, 12, WOOD); m.tube([-0.58, 1.07, -0.02], [-0.58, 1.14, -0.02], 0.06, 0.05, 7, WOOD); for (let i = 0; i < 4; i++) m.tube([0.68, 0.8, 0.06], [0.58 + i * 0.07, 1.28 + (i % 2) * 0.1, 0.02], 0.014, 0.02, 4, i % 2 ? CREAM : hex('#8ab050')); label(m, 'WATER', -0.58, 0.16, 0.33, 0.018)
    },
    parts: of => { const up = (t: number) => ebb(t + 2, 8, 0.24) * 0.2; return [
      part([0.12, 1.24, -0.08], m => { const c = LIZ[0]; m.soft(0, 0.02, 0, 0.2, 0.17, 0.19, c, mid); for (const s of [-1, 1]) { m.soft(s * 0.1, 0.11, 0.13, 0.07, 0.07, 0.05, WHITE, mid); m.box(s * 0.1 - 0.02, 0.08, 0.17, 0.04, 0.07, 0.02, INK); m.soft(s * 0.16, -0.02, 0.21, 0.05, 0.035, 0.05, lit(c, 1.15), mid) } }, (o, t) => { o.position.y += up(t) - 0.14; o.rotation.y = Math.sin(t * 1.4) * 0.5 }),
      part([0.12, 1.36, -0.08], m => { m.tube([0, 0, 0], [0, 0.08, 0], 0.37, 0.3, 14, of.wood); m.tube([0, 0.08, 0], [0, 0.17, 0], 0.07, 0.06, 8, of.dark) }, (o, t) => { const u = up(t); o.position.y += u * 1.15; o.rotation.z = u * 0.7 }),
    ] },
  },
  // A box of sand for the youngest, with something large in it that they have half dug out, and a beetle with a die of its own. Three tiles by two.
  sandbox: {
    still(m, _of, r) {
      for (const [x, z, w, d] of [[-1.42, -0.86, 2.84, 0.14], [-1.42, 0.72, 2.84, 0.14], [-1.42, -0.72, 0.14, 1.44], [1.28, -0.72, 0.14, 1.44]]) m.box(x, 0, z, w, 0.24, d, lit(CRATE, 0.95 + r() * 0.12)); for (const s of [-1, 1]) for (const t of [-1, 1]) m.box(s * 1.35 - 0.11, 0, t * 0.79 - 0.11, 0.22, 0.28, 0.22, lit(CRATE, 0.8)); m.box(-1.28, 0.05, -0.72, 2.56, 0.1, 1.44, lit(SAND, 1.04))
      for (const [x, z, k] of [[-0.9, -0.4, 0.34], [0.9, -0.42, 0.3], [0.1, -0.5, 0.42]]) m.soft(x, 0.13, z, k, k * 0.45, k * 0.75, SAND, mid)
      // The large thing: a back with plates, and a head, that smiles.
      const c = hex('#8a78b8'); for (let i = 0; i < 5; i++) { const x = -0.42 + i * 0.2, y = 0.3 + Math.sin(((i + 1) / 6) * Math.PI) * 0.2; m.soft(x, y - 0.14, -0.2, 0.17, 0.2, 0.17, c, mid); m.tri([x - 0.09, y + 0.03, -0.18], [x + 0.09, y + 0.03, -0.18], [x, y + 0.24, -0.2], YELLOW); m.tri([x + 0.09, y + 0.03, -0.2], [x - 0.09, y + 0.03, -0.2], [x, y + 0.24, -0.2], YELLOW) } m.tube([0.46, 0.26, -0.18], [0.72, 0.44, -0.08], 0.13, 0.11, 8, c); m.soft(0.82, 0.48, -0.03, 0.2, 0.15, 0.16, lit(c, 1.12), mid); disc(m, 0.86, 0.54, 0.128, 0.035, WHITE, undefined, 8); disc(m, 0.87, 0.54, 0.132, 0.018, INK, undefined, 6); m.box(0.84, 0.43, 0.115, 0.12, 0.015, 0.02, INK)
      // Castles, a pail, spades and a flag.
      for (const [x, z] of [[-0.94, 0.3], [-0.66, 0.42], [-1.02, 0.02]]) { m.tube([x, 0.14, z], [x, 0.34, z], 0.13, 0.1, 8, lit(SAND, 0.88)); for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU; m.box(x + Math.cos(a) * 0.07 - 0.025, 0.34, z + Math.sin(a) * 0.07 - 0.025, 0.05, 0.05, 0.05, lit(SAND, 0.92)) } } m.tube([-0.94, 0.34, 0.3], [-0.94, 0.66, 0.3], 0.01, 0.01, 4, WOOD); m.tri([-0.94, 0.66, 0.3], [-0.94, 0.52, 0.3], [-0.72, 0.59, 0.3], RED); m.tri([-0.94, 0.52, 0.3], [-0.94, 0.66, 0.3], [-0.72, 0.59, 0.3], RED)
      m.tube([1.02, 0.14, 0.42], [1.02, 0.36, 0.42], 0.11, 0.15, 10, BLUE); m.tube([1.02, 0.355, 0.42], [1.02, 0.36, 0.42], 0.13, 0.13, 10, SAND); m.tube([-0.3, 0.14, 0.5], [-0.24, 0.62, 0.42], 0.018, 0.018, 5, YELLOW); m.box(-0.31, 0.6, 0.4, 0.14, 0.03, 0.03, YELLOW); for (const [x, z, n] of [[0.62, 0.52, 1], [-0.08, -0.1, 3]]) card(m, x, 0.155, z, FRAMES[n], n > 1, 1.2)
    },
    parts: () => [part([0.24, 0.15, 0.36], m => { m.soft(-0.12, 0.05, 0, 0.075, 0.05, 0.055, hex('#2f4a5a'), mid); m.soft(-0.05, 0.045, 0, 0.035, 0.03, 0.035, INK, mid); for (const s of [-1, 1]) for (const u of [-0.16, -0.11, -0.07]) m.tube([u, 0.04, s * 0.04], [u + 0.01, 0, s * 0.1], 0.008, 0.008, 3, INK) }, (o, t) => { const a = t * 0.5; o.position.x += Math.cos(a) * 0.42; o.position.z += Math.sin(a) * 0.16; o.rotation.y = -a - Math.PI / 2 }), part([0.24, 0.22, 0.36], m => { m.box(-0.07, -0.07, -0.07, 0.14, 0.14, 0.14, RED); for (const s of [-1, 1]) { m.box(-0.02, s * 0.071 - 0.002, -0.02, 0.04, 0.004, 0.04, WHITE); m.box(s * 0.071 - 0.002, -0.05, -0.05, 0.004, 0.035, 0.035, WHITE); m.box(s * 0.071 - 0.002, 0.015, 0.015, 0.004, 0.035, 0.035, WHITE); m.box(-0.02, -0.02, s * 0.071 - 0.002, 0.04, 0.04, 0.004, WHITE) } }, (o, t) => { const a = t * 0.5 + 0.16; o.position.x += Math.cos(a) * 0.44; o.position.z += Math.sin(a) * 0.17; o.rotation.x = t * 1.6; o.rotation.z = Math.sin(t * 0.8) * 0.8 })],
  },
  // Norman, all of him, as far as anybody can tell: from his tail in the west to the cards he was holding. Eight tiles by two, along the wall.
  norman: {
    still(m, of) {
      const P: V3[] = [[-3.75, 0.42, 0.25], [-3.1, 0.36, 0.2], [-2.45, 0.62, 0.1], [-1.8, 1.02, 0], [-1.15, 1.3, -0.05], [-0.45, 1.42, -0.05], [0.25, 1.46, -0.05], [0.95, 1.4, 0], [1.55, 1.5, 0.05], [2.0, 1.78, 0.1], [2.4, 2.08, 0.15]], b = (a: V3, c: V3, k: number, q = k) => m.tube(a, c, k, q, 6, BONE), knob = (a: V3, k: number) => m.soft(...a, k, k, k, lit(BONE, 0.97), mid)
      m.box(-3.95, 0, -0.85, 7.9, 0.14, 1.75, lit(CRATE, 0.8)); m.box(-3.88, 0.14, -0.78, 7.76, 0.02, 1.61, SAND); for (let i = 0; i < 16; i++) m.box(-3.85 + i * 0.5, 0.02, 0.9, 0.44, 0.1, 0.015, lit(CRATE, 0.95 + (i % 3) * 0.07))
      // The back, one bone after another.
      for (let i = 1; i < P.length; i++) { const [p, q] = [P[i - 1], P[i]], f = i < 4 ? 0.045 + i * 0.02 : 0.12 - Math.max(0, i - 7) * 0.012; for (let j = 0; j < 3; j++) { const at = (u: number): V3 => [p[0] + (q[0] - p[0]) * u, p[1] + (q[1] - p[1]) * u, p[2] + (q[2] - p[2]) * u], c = at((j + 0.15) / 3), d = at((j + 0.85) / 3); m.tube(c, d, f, f * 0.9, 7, lit(BONE, 0.95 + (j % 2) * 0.06)); if (i > 2) m.tube(at((j + 0.5) / 3), [at((j + 0.5) / 3)[0] - 0.05, at((j + 0.5) / 3)[1] + f * 2.1, at(0.5)[2]], f * 0.42, 0.01, 4, BONE) } }
      // Ribs, one of which is a broom, as one was missing.
      for (let i = 0; i < 7; i++) { const x = -0.5 + i * 0.27, y = 1.38, k = 0.36 + Math.sin(((i + 1) / 8) * Math.PI) * 0.14; for (const s of [-1, 1]) if (i === 3 && s > 0) { m.tube([x, y, 0.1], [x + 0.1, 0.62, 0.54], 0.028, 0.028, 5, WOOD); m.tube([x + 0.1, 0.62, 0.54], [x + 0.13, 0.4, 0.58], 0.06, 0.13, 7, YELLOW) } else { const p: V3[] = [[x, y, 0], [x + 0.02, y - 0.12, s * k * 0.85], [x + 0.06, y - 0.48, s * k], [x + 0.12, y - 0.82, s * k * 0.4]]; for (let j = 1; j < 4; j++) b(p[j - 1], p[j], 0.045 - j * 0.004, 0.04 - j * 0.005) } }
      // Legs, and small arms to hold cards with.
      for (const s of [-1, 1]) { const z = s * 0.4, q = s > 0 ? 0.2 : -0.12, hip: V3 = [-1.2, 1.18, z * 0.4], knee: V3 = [-0.85 + q, 0.76, z * 1.1], heel: V3 = [-1.28 + q, 0.42, z * 1.1], toe: V3 = [-1.02 + q, 0.18, z * 1.15]; b(hip, knee, 0.11, 0.08); b(knee, heel, 0.075, 0.055); b(heel, toe, 0.055, 0.05); knob(hip, 0.15); knob(knee, 0.11); for (const v of [-0.12, 0, 0.12]) b(toe, [toe[0] + 0.28, 0.17, toe[2] + v], 0.04, 0.015); const sh: V3 = [1.45, 1.22, z * 0.7], el: V3 = [1.42, 0.82, z * 1.0], hand: V3 = [1.86, 0.92, s > 0 ? 0.5 : 0.24]; b(sh, el, 0.065, 0.05); b(el, hand, 0.05, 0.04); knob(sh, 0.1); knob(el, 0.07); for (const v of [-0.06, 0.02, 0.1]) b(hand, [hand[0] + 0.14, hand[1] + 0.05 + v, hand[2] + 0.04], 0.022, 0.01) }
      // His hand: he was about to win.
      for (let i = 0; i < 5; i++) { const a = (i - 2) * 0.24, x = 2.05, y = 0.86, z = 0.5 + i * 0.012, q = (u: number, v: number): V3 => [x + u * Math.cos(a) + v * Math.sin(a), y + v * Math.cos(a) - u * Math.sin(a), z]; m.quad(q(-0.12, 0.06), q(0.12, 0.06), q(0.12, 0.44), q(-0.12, 0.44), INK); const f = (u: number, v: number, V: number, o: number, c: RGB) => { const e = [q(-u, v), q(u, v), q(u, V), q(-u, V)].map(([a1, b1, c1]): V3 => [a1, b1, c1 + o]); m.quad(e[0], e[1], e[2], e[3], c) }; f(0.105, 0.075, 0.425, 0.003, FRAMES[i % 5]); f(0.08, 0.24, 0.395, 0.006, mix(FRAMES[i % 5], CREAM, 0.6)) }
      // Wings, folded against the wall, as there is no room for them.
      for (const [x0, x1] of [[0.7, -0.9], [0.95, -0.1]]) { const root: V3 = [x0, 1.45, -0.35], elbow: V3 = [x0 - 0.12, 2.4, -0.72]; b(root, elbow, 0.06, 0.045); knob(elbow, 0.075); for (let i = 0; i < 3; i++) b(elbow, [x1 - 1.15 + i * 0.5, 2.3 - i * 0.36, -0.74], 0.034, 0.012) }
      for (const [x, y] of [[-1.15, 1.2], [1.2, 1.3], [2.35, 1.95]]) { m.tube([x, 0.14, -0.1], [x, y, -0.05], 0.022, 0.022, 5, INK); m.tube([x, 0.14, -0.1], [x, 0.18, -0.1], 0.12, 0.1, 8, INK) }
      label(m, 'NORMAN', -2.75, 0.5, 0.62, 0.04, of.metal); for (const s of [-1, 1]) m.box(-2.75 + s * 0.3 - 0.02, 0.14, 0.61, 0.04, 0.4, 0.02, WOOD); label(m, 'PLEASE DO NOT DEAL HIM IN', 1.1, -0.02, 0.916, 0.021)
    },
    // His head, which nods in the draft, and his jaw.
    parts: () => { const sway = (t: number) => Math.sin(t * 0.7) * 0.07; return [
      part([2.42, 2.08, 0.18], m => { m.soft(0.22, 0.1, 0, 0.36, 0.22, 0.25, BONE, mid); m.tube([0.4, 0.06, 0.02], [0.98, -0.06, 0.04], 0.2, 0.1, 9, BONE); m.soft(0.98, -0.05, 0.04, 0.12, 0.09, 0.11, BONE, mid); for (const s of [-1, 1]) { m.soft(0.3, 0.13, s * 0.2, 0.1, 0.09, 0.06, INK, mid); m.soft(1.02, 0.0, 0.04 + s * 0.08, 0.025, 0.02, 0.02, INK, mid); const h: V3[] = [[0.02, 0.24, s * 0.14], [-0.24, 0.4, s * 0.2], [-0.52, 0.42, s * 0.18]]; m.tube(h[0], h[1], 0.07, 0.05, 6, lit(BONE, 0.88)); m.tube(h[1], h[2], 0.05, 0.008, 6, lit(BONE, 0.88)); for (let i = 0; i < 5; i++) m.tube([0.5 + i * 0.11, -0.05 - i * 0.012, s * (0.13 - i * 0.012) + 0.03], [0.5 + i * 0.11, -0.17 - i * 0.012, s * (0.13 - i * 0.012) + 0.03], 0.025, 0.003, 4, WHITE) } }, (o, t) => { o.rotation.z = sway(t) - 0.12; o.rotation.y = Math.sin(t * 0.43) * 0.12 - 0.35 }),
      part([2.42, 2.08, 0.18], m => { for (const s of [-1, 1]) { m.tube([0.2, -0.08, s * 0.16], [0.94, -0.24, 0.03 + s * 0.06], 0.05, 0.035, 6, lit(BONE, 0.95)); for (let i = 0; i < 4; i++) m.tube([0.46 + i * 0.12, -0.12 - i * 0.026, s * (0.12 - i * 0.015) + 0.02], [0.46 + i * 0.12, -0.03 - i * 0.026, s * (0.12 - i * 0.015) + 0.02], 0.02, 0.003, 4, WHITE) } m.tube([0.93, -0.24, -0.04], [0.93, -0.24, 0.1], 0.05, 0.05, 6, BONE) }, (o, t) => { const u = t % 7; o.rotation.z = sway(t) - 0.14 - (u < 1.6 ? Math.abs(Math.sin(u * 5.9)) * 0.2 : 0); o.rotation.y = Math.sin(t * 0.43) * 0.12 - 0.35 }),
    ] },
  },
  // A long glass on three legs, for seeing who is coming, and what they have in their hand. Two tiles by two.
  telescope: {
    still(m, of) { for (const a of [0.5, 2.6, 4.7]) { m.tube([Math.cos(a) * 0.62, 0, Math.sin(a) * 0.5], [0, 1.06, 0], 0.05, 0.045, 6, WOOD); m.tube([Math.cos(a) * 0.62, 0, Math.sin(a) * 0.5], [Math.cos(a) * 0.62, 0.05, Math.sin(a) * 0.5], 0.08, 0.07, 6, BRASS) } m.tube([0, 1.0, 0], [0, 1.14, 0], 0.11, 0.09, 9, BRASS); m.box(-0.95, 0, 0.35, 0.46, 0.24, 0.36, CRATE); m.box(-0.92, 0.24, 0.38, 0.4, 0.05, 0.3, of.cloth); m.box(0.5, 0, 0.5, 0.36, 0.05, 0.28, CREAM); m.box(0.53, 0.05, 0.52, 0.3, 0.012, 0.24, WHITE); m.tube([0.6, 0.07, 0.6], [0.8, 0.09, 0.7], 0.012, 0.012, 4, RED) },
    parts: () => [part([0, 1.2, 0], m => { const at = (u: number): V3 => [u * 0.94, u * 0.42, -u * 0.12]; m.tube(at(-0.72), at(-0.28), 0.065, 0.07, 10, BRASS); m.tube(at(-0.28), at(0.3), 0.09, 0.1, 11, hex('#7a3a2a')); m.tube(at(0.3), at(0.92), 0.12, 0.15, 12, BRASS); m.tube(at(0.9), at(0.96), 0.17, 0.17, 12, lit(BRASS, 1.2)); m.tube(at(0.962), at(0.967), 0.14, 0.14, 12, hex('#cdeef0')); m.tube(at(-0.76), at(-0.7), 0.085, 0.085, 10, INK); for (const u of [-0.28, 0.28]) m.tube(at(u), at(u + 0.05), 0.115, 0.115, 11, lit(BRASS, 1.2)) }, (o, t) => { o.rotation.y = Math.sin(t * 0.23) * 0.35 + 0.15; o.rotation.z = Math.sin(t * 0.31) * 0.05 })],
  },
  // A hammock between two ribs, and somebody in it who has a card on their belly. Three tiles by two.
  hammock: {
    still(m, of) {
      for (const s of [-1, 1]) { const p: V3[] = [[s * 1.2, 0, -0.1], [s * 1.42, 0.6, -0.1], [s * 1.36, 1.25, -0.1], [s * 1.08, 1.66, -0.1]]; for (let i = 1; i < 4; i++) m.tube(p[i - 1], p[i], 0.13 - i * 0.02, 0.11 - i * 0.02, 8, BONE); m.tube([s * 1.2, 0, -0.1], [s * 1.2, 0.08, -0.1], 0.24, 0.17, 9, lit(SAND, 0.9)); m.tube([s * 1.34, 1.2, -0.1], [s * 1.36, 1.3, -0.1], 0.12, 0.12, 8, ROPE) }
      m.box(0.62, 0, 0.42, 0.5, 0.36, 0.4, CRATE); m.box(0.6, 0.36, 0.4, 0.54, 0.04, 0.44, lit(CRATE, 1.15)); m.tube([0.78, 0.4, 0.6], [0.78, 0.6, 0.6], 0.06, 0.08, 9, hex('#f0a050')); m.tube([0.78, 0.6, 0.6], [0.86, 0.78, 0.58], 0.01, 0.01, 4, WHITE); m.tube([0.74, 0.7, 0.6], [0.74, 0.77, 0.6], 0.11, 0.005, 8, PINK); m.box(0.92, 0.4, 0.5, 0.15, 0.09, 0.2, of.cloth); m.tube([-0.9, 0, 0.5], [-0.9, 0.05, 0.5], 0.25, 0.23, 12, hex('#e8c880')); m.tube([-0.9, 0.05, 0.5], [-0.9, 0.17, 0.5], 0.13, 0.1, 10, hex('#e8c880')); m.tube([-0.9, 0.05, 0.5], [-0.9, 0.08, 0.5], 0.137, 0.13, 10, RED)
    },
    parts: of => [part([0, 1.24, -0.1], m => {
      const n = 12, at = (i: number): [number, number] => { const u = i / n; return [-1.2 + u * 2.4, -(Math.sin(u * Math.PI) ** 0.8) * 0.66] }, wide = (i: number) => 0.06 + Math.sin((i / n) * Math.PI) ** 0.6 * 0.3
      for (let i = 0; i < n; i++) { const [x, y] = at(i), [X, Y] = at(i + 1), a = wide(i), b = wide(i + 1), c = [of.cloth, CREAM, YELLOW, CREAM][i % 4]; for (const s of [-1, 1]) { m.quad([x, y, 0], [X, Y, 0], [X, Y + b * 0.42, s * b], [x, y + a * 0.42, s * a], c); m.quad([X, Y, 0], [x, y, 0], [x, y + a * 0.42, s * a], [X, Y + b * 0.42, s * b], lit(c, 0.86)) } } for (const s of [-1, 1]) m.tube([s * 1.14, 0, 0], [s * 1.34, 0.02, 0], 0.02, 0.02, 5, ROPE)
      // On its back, with dark glasses on.
      const c = LIZ[2]; m.soft(0.02, -0.5, 0.02, 0.36, 0.15, 0.19, c, mid); m.soft(0.02, -0.44, 0.06, 0.29, 0.12, 0.14, hex('#e8e0a8'), mid); m.soft(-0.5, -0.32, 0.03, 0.17, 0.12, 0.13, c, mid); m.box(-0.6, -0.27, 0.12, 0.2, 0.07, 0.05, INK); m.tube([0.34, -0.48, 0.06], [0.68, -0.26, 0.2], 0.09, 0.05, 6, c); m.tube([0.68, -0.26, 0.2], [0.78, -0.42, 0.36], 0.05, 0.012, 6, lit(c, 1.15)); for (const [x, z] of [[-0.2, 0.2], [0.24, 0.2]]) m.tube([x, -0.44, z], [x - 0.08, -0.32, z + 0.05], 0.04, 0.035, 5, c); m.box(-0.08, -0.33, -0.02, 0.2, 0.014, 0.26, FRAMES[4]); m.box(-0.055, -0.316, 0.02, 0.15, 0.004, 0.12, CREAM)
    }, (o, t) => { o.rotation.x = Math.sin(t * 1.15) * 0.16 })],
  },
  // Somebody in a painted box who was buried with a deck, and would like to know whose turn it is. Two tiles along the wall.
  sleeper: {
    still(m) {
      m.box(-0.62, 0, -0.38, 1.24, 0.12, 0.72, lit(SAND, 0.75)); m.box(-0.55, 0.12, -0.36, 1.1, 0.06, 0.6, GOLD); for (const [w, y, h] of [[0.62, 0.18, 0.4], [0.76, 0.58, 0.5], [0.88, 1.08, 0.5], [0.6, 1.58, 0.46]]) { m.box(-w / 2, y, -0.36, w, h, 0.34, hex('#a87830')); m.box(-w / 2 + 0.06, y, -0.022, w - 0.12, h, 0.004, INK) }
      // Who is in there: strips of linen, and a hand of cards held close.
      m.tube([0, 0.2, -0.12], [0, 1.52, -0.12], 0.2, 0.28, 9, hex('#d8ccb0')); m.soft(0, 1.7, -0.08, 0.18, 0.19, 0.15, hex('#d8ccb0'), mid); for (let i = 0; i < 6; i++) m.box(-0.2, 0.4 + i * 0.2, 0.03 + i * 0.012, 0.4, 0.025, 0.02, hex('#a89a7a')); for (const s of [-1, 1]) m.box(s * 0.07 - 0.03, 1.7, 0.06, 0.06, 0.05, 0.015, hex('#8affd0'), 'glow'); m.box(-0.14, 1.58, 0.058, 0.28, 0.02, 0.02, hex('#a89a7a')); for (let i = 0; i < 4; i++) upright(m, -0.12 + i * 0.09, 1.08 + (i % 2) * 0.02, 0.09 + i * 0.006, FRAMES[i], 0.8)
      for (const s of [-1, 1]) { m.tube([s * 0.82, 0, 0.02], [s * 0.82, 0.5, 0.02], 0.13, 0.17, 9, s < 0 ? CLAY : TERRA); m.tube([s * 0.82, 0.5, 0.02], [s * 0.82, 0.56, 0.02], 0.17, 0.14, 9, INK); if (s < 0) { m.soft(s * 0.82, 0.68, 0.03, 0.12, 0.13, 0.12, GREEN, mid); for (const u of [-1, 1]) m.soft(s * 0.82 + u * 0.06, 0.79, 0.09, 0.04, 0.04, 0.04, lit(GREEN, 1.25), mid) } else { m.soft(s * 0.82, 0.68, 0.03, 0.11, 0.12, 0.1, hex('#c8955a'), mid); m.soft(s * 0.82, 0.65, 0.13, 0.07, 0.06, 0.08, hex('#dcb080'), mid) } }
    },
    parts: () => [part([-0.44, 0.18, 0.0], m => {
      const x0 = 0.44, L = hex('#2f5680'), T = hex('#3f9a92'); for (const [w, y, h] of [[0.62, 0, 0.4], [0.76, 0.4, 0.5], [0.88, 0.9, 0.5]]) { m.box(x0 - w / 2, y, 0, w, h, 0.12, GOLD); m.box(x0 - w / 2 + 0.05, y, 0.12, w - 0.1, h, 0.02, y > 0.8 ? GOLD : L) } for (let i = 0; i < 6; i++) m.box(x0 - 0.24 - i * 0.01, 0.08 + i * 0.13, 0.142, 0.48 + i * 0.02, 0.05, 0.006, [T, GOLD, RED][i % 3])
      // The face of it, the striped cloth about that, arms across, a card in each hand.
      m.box(x0 - 0.32, 1.38, 0, 0.64, 0.5, 0.14, L); for (let i = 0; i < 5; i++) for (const s of [-1, 1]) m.box(x0 + s * 0.26 - 0.055, 1.38 + i * 0.1, 0.141, 0.11, 0.05, 0.012, GOLD); m.soft(x0, 1.6, 0.14, 0.18, 0.2, 0.1, hex('#d89a5a'), mid); m.box(x0 - 0.2, 1.75, 0.13, 0.4, 0.08, 0.1, GOLD); for (const s of [-1, 1]) { m.box(x0 + s * 0.075 - 0.045, 1.61, 0.226, 0.09, 0.035, 0.015, WHITE); m.box(x0 + s * 0.075 - 0.015, 1.61, 0.236, 0.03, 0.035, 0.01, INK) } m.box(x0 - 0.05, 1.5, 0.226, 0.1, 0.018, 0.012, hex('#8a4a30')); m.tube([x0, 1.42, 0.17], [x0, 1.24, 0.2], 0.035, 0.05, 6, L)
      for (const s of [-1, 1]) { m.tube([x0 + s * 0.34, 1.22, 0.14], [x0 - s * 0.16, 1.04, 0.2], 0.055, 0.05, 6, hex('#d89a5a')); m.tube([x0 + s * 0.12, 1.1, 0.19], [x0 + s * 0.02, 1.075, 0.2], 0.062, 0.062, 7, RED) } for (const s of [-1, 1]) upright(m, x0 + s * 0.24, 1.0, 0.24, s < 0 ? FRAMES[1] : FRAMES[3], 0.8)
    }, (o, t) => { o.rotation.y = -ebb(t, 13, 0.2) * 1.05 })],
  },
  // The whole dig on a table, with everybody in it as large as a grain of rice. Three tiles by two.
  model: {
    still(m, of, r) {
      table(m, 2.8, 1.76, 0.5, of.wood, of.dark); m.box(-1.32, 0.5, -0.8, 2.64, 0.1, 1.6, SAND); for (const [x, z, w, d] of [[-1.4, -0.88, 2.8, 0.08], [-1.4, 0.8, 2.8, 0.08], [-1.4, -0.8, 0.08, 1.6], [1.32, -0.8, 0.08, 1.6]]) m.box(x, 0.44, z, w, 0.22, d, of.wood)
      // Mesas behind, dunes, and the pit, which goes down in steps.
      for (const [x, z, k, h] of [[-0.95, -0.52, 0.3, 0.5], [-0.5, -0.6, 0.2, 0.34], [0.95, -0.5, 0.28, 0.42]]) for (let j = 0; j < 4; j++) m.tube([x, 0.6 + (j * h) / 4, z], [x, 0.6 + ((j + 1) * h) / 4, z], k * (1 - j * 0.09), k * (0.95 - j * 0.09), 8, lit(LAYERS[(j * 2 + 1) % 7], 1.05)); for (const [x, z, k] of [[0.98, 0.42, 0.3], [-1.0, 0.5, 0.28], [0.25, -0.58, 0.32]]) m.soft(x, 0.6, z, k, k * 0.26, k * 0.55, lit(SAND, 1.06), mid)
      for (let i = 0; i < 4; i++) m.box(-0.48 + i * 0.1, 0.602 + i * 0.002, -0.22 + i * 0.07, 0.96 - i * 0.2, 0.004, 0.64 - i * 0.14, lit(LAYERS[i + 2], 1 - i * 0.1)); card(m, 0, 0.615, 0.1, FRAMES[3], true, 1.6); m.tube([0.38, 0.62, 0.22], [0.52, 0.72, 0.3], 0.008, 0.008, 3, WOOD)
      // Tents, a palm by a drop of water, and flags.
      for (const [x, z, c] of [[-0.86, 0.12, RED], [-0.66, 0.5, of.cloth], [0.72, 0.02, YELLOW]] as [number, number, RGB][]) { m.spire(x - 0.1, 0.6, z - 0.1, 0.2, 0.2, 0.2, c); m.tube([x, 0.78, z], [x, 0.9, z], 0.005, 0.005, 3, INK); m.tri([x, 0.9, z], [x, 0.85, z], [x + 0.07, 0.875, z], CREAM) } disc(m, 0.62, 0.606, 0.52, 0.14, hex('#58c0c0'), undefined, 12, 0.09); m.tube([0.7, 0.6, 0.48], [0.76, 0.8, 0.47], 0.014, 0.011, 4, WOOD); for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU; m.tri([0.76, 0.81, 0.47], [0.76 + Math.cos(a) * 0.12, 0.76, 0.47 + Math.sin(a) * 0.12], [0.76 + Math.cos(a + 0.5) * 0.1, 0.78, 0.47 + Math.sin(a + 0.5) * 0.1], GREEN); m.tri([0.76 + Math.cos(a) * 0.12, 0.76, 0.47 + Math.sin(a) * 0.12], [0.76, 0.81, 0.47], [0.76 + Math.cos(a + 0.5) * 0.1, 0.78, 0.47 + Math.sin(a + 0.5) * 0.1], lit(GREEN, 0.8)) } for (let i = 0; i < 16; i++) m.box(-1.2 + r() * 2.4, 0.6, -0.3 + r() * 1.0, 0.03, 0.02, 0.03, lit(SAND, 0.8))
      label(m, 'YOU ARE HERE', -0.7, 0.45, 0.885, 0.016, CREAM)
    },
    parts: () => [
      ...([[-0.3, -0.14, RED, 0], [0.3, -0.1, BLUE, 1.3], [-0.24, 0.3, YELLOW, 2.2], [0.22, 0.32, GREEN, 3.1]] as [number, number, RGB, number][]).map(([x, z, c, off]) => part([x, 0.61, z], m => { m.box(-0.022, 0, -0.016, 0.044, 0.07, 0.032, c); m.soft(0, 0.09, 0, 0.022, 0.022, 0.022, hex('#e8b890'), mid, 0); m.tube([0, 0.1, 0], [0, 0.112, 0], 0.036, 0.03, 6, hex('#e8d090')); m.box(0.022, 0.03, -0.006, 0.06, 0.012, 0.012, WOOD) }, (o, t) => { o.rotation.z = -Math.max(0, Math.sin(t * 3.1 + off)) * 0.6 })),
      part([0, 0.6, 0], m => { const c = hex('#c8955a'); m.box(-0.06, 0.06, -0.025, 0.12, 0.05, 0.05, c); m.box(-0.03, 0.11, -0.02, 0.06, 0.035, 0.04, c); m.box(0.06, 0.08, -0.012, 0.024, 0.08, 0.024, c); m.box(0.065, 0.145, -0.015, 0.06, 0.028, 0.03, lit(c, 1.1)); for (const u of [-0.055, 0.035]) for (const s of [-0.022, 0.008]) m.box(u, 0, s, 0.016, 0.06, 0.016, c); m.box(-0.045, 0.1, -0.035, 0.05, 0.03, 0.07, RED) }, (o, t) => { const a = t * 0.17; o.position.x += Math.cos(a) * 1.14; o.position.z += Math.sin(a) * 0.36 + 0.3; o.position.y += Math.abs(Math.sin(t * 5)) * 0.01; o.rotation.y = -Math.atan2(Math.cos(a) * 0.36, -Math.sin(a) * 1.14) }),
    ],
  },
  // Lizards under glass, with a warm lamp each. Three tiles along the wall.
  lizards: {
    still(m, of, r) {
      m.box(-1.38, 0, -0.38, 2.76, 0.56, 0.66, of.wood); for (let i = 0; i < 4; i++) m.box(-1.3 + i * 0.67, 0.07, 0.28, 0.6, 0.42, 0.012, lit(of.wood, 1.14)); m.box(-1.42, 0.56, -0.4, 2.84, 0.05, 0.72, of.dark); m.box(-1.36, 0.61, -0.36, 2.72, 0.1, 0.62, SAND); m.box(-1.36, 0.61, -0.385, 2.72, 0.95, 0.02, hex('#f0b878')); for (let x = -1.36; x < 1.3; x += 0.34) m.tri([x, 0.8, -0.362], [x + 0.6, 0.8, -0.362], [x + 0.3, 1.02 + r() * 0.2, -0.362], lit(hex('#c87a52'), 0.9 + r() * 0.2))
      for (const x of [-1.37, -0.45, 0.45, 1.33]) for (const z of [-0.37, 0.23]) m.box(x, 0.61, z, 0.04, 0.98, 0.04, of.dark); m.box(-1.42, 1.56, -0.4, 2.84, 0.07, 0.72, of.dark); for (const x of [-0.92, 0, 0.92]) { m.tube([x, 1.56, -0.05], [x, 1.42, -0.05], 0.05, 0.15, 9, BRASS); m.tube([x, 1.42, -0.05], [x, 1.415, -0.05], 0.12, 0.12, 9, hex('#ffd890'), 'glow') }
      // A rock to lie on, a thing with needles, and a table of their size with a game on it.
      m.soft(-0.92, 0.74, -0.04, 0.3, 0.12, 0.2, hex('#b8865a'), r, 0.16); for (const [x, h] of [[-0.24, 0.42], [1.2, 0.36]]) { m.tube([x, 0.7, -0.18], [x, 0.7 + h, -0.18], 0.06, 0.055, 7, GREEN); m.soft(x, 0.7 + h, -0.18, 0.055, 0.05, 0.055, GREEN, mid); m.tube([x, 0.7 + h * 0.4, -0.18], [x + 0.12, 0.7 + h * 0.5, -0.18], 0.035, 0.035, 6, GREEN); m.tube([x + 0.12, 0.7 + h * 0.48, -0.18], [x + 0.12, 0.7 + h * 0.8, -0.18], 0.035, 0.03, 6, GREEN) } m.box(0.76, 0.71, -0.02, 0.32, 0.09, 0.2, WOOD); for (let i = 0; i < 4; i++) m.box(0.79 + (i % 2) * 0.16, 0.8, 0.01 + Math.floor(i / 2) * 0.09, 0.06, 0.006, 0.08, FRAMES[i + 1])
      for (const [x, t] of [[-0.92, 'RUTH'], [0, 'BIG RUTH'], [0.92, 'NOT RUTH']] as const) label(m, t, x, 0.4, 0.295, 0.022); for (let i = 0; i < 5; i++) { const x = -1.1 + i * 0.5; if (i % 2) jug(m, x, 1.63, -0.1, 0.34, some(r, [CLAY, TERRA])); else skull(m, x, 1.63, -0.1, 0.24) }
    },
    parts: () => [
      part([-0.92, 0.84, 0.0], m => lizard(m, 0, 0, 0, 0.62, LIZ[0], 1, 0.16), (o, t) => { o.scale.set(1, 1 + Math.sin(t * 2.6) * 0.08, 1); o.rotation.y = Math.sin(t * 0.2) > 0.6 ? 0.5 : 0.15 }),
      // Exercise.
      part([0.02, 0.71, 0.02], m => lizard(m, 0, 0, 0, 0.8, LIZ[1], -1, 0.14), (o, t) => { const on = t % 8 < 5; o.position.y += on ? Math.abs(Math.sin(t * 4.4)) * 0.09 : 0; o.rotation.z = on ? Math.abs(Math.sin(t * 4.4)) * -0.16 : 0 }),
      part([0.62, 0.71, 0.08], m => lizard(m, 0, 0, 0, 0.42, LIZ[2], 1, 0.2), (o, t) => { o.rotation.y = -0.1 + Math.sin(t * 1.1) * 0.1 }), part([1.2, 0.71, 0.1], m => lizard(m, 0, 0, 0, 0.42, LIZ[3], -1, 0.2), (o, t) => { o.rotation.y = Math.sin(t * 0.9 + 2) * 0.12; o.position.y += t % 6 > 5.4 ? Math.abs(Math.sin(t * 16)) * 0.05 : 0 }),
      part([0, 0.7, 0.262], m => m.box(-1.33, 0, 0, 2.66, 0.86, 0.01, WHITE), () => {}, 0.14),
    ],
  },
  // Where the finds are written down: a desk, a map on the wall with far too many crosses on it, and a bird that drinks. Three tiles along the wall.
  desk: {
    still(m, of, r) {
      m.box(-1.36, 0.56, -0.38, 2.72, 0.07, 0.8, WOOD); for (const s of [-1, 1]) { m.box(s * 0.98 - 0.34, 0, -0.34, 0.68, 0.56, 0.7, lit(WOOD, 0.85)); for (let i = 0; i < 3; i++) { m.box(s * 0.98 - 0.29, 0.04 + i * 0.17, 0.36, 0.58, 0.14, 0.015, lit(WOOD, 1.12)); m.box(s * 0.98 - 0.04, 0.09 + i * 0.17, 0.375, 0.08, 0.03, 0.02, BRASS) } }
      m.box(-1.22, 0.95, -0.4, 1.7, 1.12, 0.03, WOOD); m.box(-1.17, 1.0, -0.37, 1.6, 1.02, 0.01, hex('#ecd8a4')); for (let i = 0; i < 4; i++) disc(m, -0.95 + i * 0.4, 1.2 + (i % 2) * 0.42, -0.357 + i * 0.001, 0.17 + r() * 0.1, i % 2 ? hex('#dcbc7c') : hex('#c8a468'), undefined, 11); disc(m, 0.16, 1.24, -0.352, 0.09, hex('#58b0b8'), undefined, 9); for (let i = 0; i < 9; i++) { const x = -1.02 + (i % 5) * 0.3 + r() * 0.12, y = 1.14 + Math.floor(i / 5) * 0.42 + r() * 0.24, k = 0.05; m.quad([x - k, y - k, -0.348], [x - k + 0.025, y - k, -0.348], [x + k, y + k, -0.348], [x + k - 0.025, y + k, -0.348], RED); m.quad([x + k - 0.025, y - k, -0.348], [x + k, y - k, -0.348], [x - k + 0.025, y + k, -0.348], [x - k, y + k, -0.348], RED) }
      // Shelves of books beside it; a skull that minds the hat; papers, a lamp and a glass to look through.
      m.box(0.62, 1.12, -0.4, 0.74, 0.05, 0.26, WOOD); row(m, 0.64, 1.17, -0.38, 0.7, r, [CLAY, of.cloth, SHADE, BRASS], 0.2, 0.34); m.box(0.62, 1.62, -0.4, 0.74, 0.05, 0.26, WOOD); jug(m, 0.8, 1.67, -0.26, 0.34, CLAY); ammonite(m, 1.14, 1.82, -0.24, 0.14, hex('#e6d2a8')); skull(m, 1.08, 0.63, -0.02, 0.36); m.tube([1.08, 0.97, -0.02], [1.08, 1.0, -0.02], 0.33, 0.31, 13, hex('#e8d090')); m.tube([1.08, 1.0, -0.02], [1.08, 1.13, -0.02], 0.18, 0.15, 11, hex('#e8d090')); m.tube([1.08, 1.0, -0.02], [1.08, 1.04, -0.02], 0.187, 0.182, 11, RED)
      for (let i = 0; i < 6; i++) { const x = -0.95 + (i % 3) * 0.28, z = -0.04 + Math.floor(i / 3) * 0.16; m.quad([x, 0.633 + i * 0.002, z + 0.2], [x + 0.2, 0.633 + i * 0.002, z + 0.23], [x + 0.22, 0.633 + i * 0.002, z], [x + 0.02, 0.633 + i * 0.002, z - 0.03], i % 2 ? CREAM : WHITE) } hoop(m, -0.02, 0.65, 0.18, 0.11, 0.016, BRASS, true, 14); m.tube([0.07, 0.65, 0.24], [0.22, 0.65, 0.34], 0.018, 0.018, 5, WOOD); m.tube([-1.2, 0.63, 0], [-1.2, 0.67, 0], 0.1, 0.08, 9, BRASS); m.tube([-1.2, 0.67, 0], [-1.2, 0.86, 0], 0.05, 0.05, 8, hex('#ffe2a0'), 'glow'); m.tube([-1.2, 0.86, 0], [-1.2, 0.93, 0], 0.07, 0.03, 8, BRASS); m.tube([0.62, 0.63, 0.1], [0.62, 0.77, 0.1], 0.07, 0.085, 9, hex('#9fd8e8')); stool(m, 0, 0.42, of.cloth, 0.2)
    },
    parts: () => [part([0.4, 0.88, 0.1], m => { m.tube([0, 0.13, 0], [0, -0.13, 0], 0.018, 0.018, 5, hex('#f0a0a0')); m.soft(0, -0.16, 0, 0.055, 0.06, 0.055, RED, mid); m.soft(0.01, 0.16, 0, 0.05, 0.05, 0.05, RED, mid); m.tube([0.04, 0.16, 0], [0.13, 0.14, 0], 0.02, 0.005, 5, YELLOW); m.tube([0, 0.2, 0], [0, 0.29, 0], 0.045, 0.045, 7, INK); m.tube([0, 0.2, 0], [0, 0.21, 0], 0.07, 0.07, 8, INK); m.box(-0.06, -0.01, -0.012, 0.03, 0.11, 0.024, YELLOW) }, (o, t) => { const u = t % 4.2; o.rotation.z = u < 2.6 ? Math.sin(t * 6) * (0.1 + u * 0.12) - u * 0.18 : u < 3.3 ? -1.25 : -1.25 + (u - 3.3) * 1.39 })],
  },
  // The lizards' race, with the track it's run on. Three tiles by three.
  race: { still: () => {}, parts: () => [{ model: ringModel(6), at: [0, 0, 0], move: () => {} }, ...ringParts(6)] },
  // A long chair under a parasol, reserved. Two tiles by two.
  parasol: {
    still(m, of) {
      m.tube([-0.62, 0, -0.35], [-0.62, 0.1, -0.35], 0.26, 0.2, 10, lit(SAND, 0.75)); m.tube([-0.62, 0.1, -0.35], [-0.2, 1.72, -0.3], 0.035, 0.03, 6, WOOD); for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU, b = ((i + 1) / 12) * TAU, c = i % 2 ? of.cloth : CREAM, x = -0.14, z = -0.3, k = 0.86, T: V3 = [x, 1.98, z], A: V3 = [x + Math.cos(a) * k, 1.6, z + Math.sin(a) * k * 0.62], B: V3 = [x + Math.cos(b) * k, 1.6, z + Math.sin(b) * k * 0.62]; m.tri(T, B, A, c); m.tri(T, A, B, lit(c, 0.7)); m.quad(B, A, [A[0], 1.5, A[2]], [B[0], 1.5, B[2]], lit(c, 0.92)); m.quad(A, B, [B[0], 1.5, B[2]], [A[0], 1.5, A[2]], lit(c, 0.92)) }
      // The chair looks east.
      const s = (x: number, y: number, X: number, Y: number, c: RGB) => m.quad([x, y, 0.62], [X, Y, 0.62], [X, Y, 0.02], [x, y, 0.02], c); for (const z of [0.0, 0.6]) { m.box(-0.6, 0.22, z, 1.45, 0.05, 0.05, WOOD); for (const x of [-0.5, 0.72]) m.box(x, 0, z, 0.06, 0.24, 0.05, WOOD); m.tube([-0.5, 0.24, z + 0.025], [-0.92, 0.78, z + 0.025], 0.028, 0.028, 5, WOOD) } for (let i = 0; i < 6; i++) s(-0.5 + i * 0.22, 0.285, -0.28 + i * 0.22, 0.285, i % 2 ? CREAM : RED); for (let i = 0; i < 3; i++) s(-0.92 + i * 0.14, 0.79 - i * 0.17, -0.78 + i * 0.14, 0.62 - i * 0.17, i % 2 ? RED : CREAM)
      label(m, 'RESERVED', 0.45, 0.04, 0.68, 0.019)
    },
    parts: () => [part([0.05, 0.29, 0.32], m => { lizard(m, 0, 0, 0, 0.95, LIZ[3], -1, 0.2); m.box(-0.44, 0.29, 0.075, 0.13, 0.055, 0.025, INK); m.box(-0.42, 0.29, -0.09, 0.025, 0.055, 0.17, INK) }, (o, t) => { o.scale.set(1, 1 + Math.sin(t * 1.9) * 0.06, 1); o.rotation.y = Math.sin(t * 0.27) * 0.08 })],
  },
  // The glass by which the rounds are timed. It is turned over by itself, which nobody has looked into. One tile.
  hourglass: {
    still(m, of) { m.tube([0, 0, 0], [0, 0.12, 0], 0.4, 0.36, 12, of.dark); m.box(-0.45, 0.12, -0.05, 0.08, 0.86, 0.1, of.wood); m.box(0.37, 0.12, -0.05, 0.08, 0.86, 0.1, of.wood); for (const s of [-1, 1]) m.tube([s * 0.37, 0.94, 0], [s * 0.47, 0.94, 0], 0.07, 0.07, 8, BRASS); label(m, 'ROUND', 0, 0.01, 0.4, 0.022) },
    parts: () => {
      const T = 36, turn = (t: number) => { const u = t % T; return u < T - 1.6 ? 0 : (u - T + 1.6) / 1.6 }, left = (t: number) => Math.max(0, 1 - (t % T) / (T - 2)), spin = (t: number) => { const k = turn(t); return k * k * (3 - 2 * k) * Math.PI }, H = 0.56
      return [
        part([0, 0.94, 0], m => { for (const s of [-1, 1]) { m.tube([0, s * H, 0], [0, s * (H + 0.07), 0], 0.33, 0.33, 14, BRASS); for (const a of [0.8, 2.35, 3.93, 5.5]) m.tube([Math.cos(a) * 0.29, 0, Math.sin(a) * 0.29], [Math.cos(a) * 0.29, s * H, Math.sin(a) * 0.29], 0.022, 0.022, 5, BRASS) } m.tube([-0.36, 0, 0], [0.36, 0, 0], 0.025, 0.025, 6, BRASS) }, (o, t) => { o.rotation.z = spin(t) }),
        part([0, 0.94, 0], m => m.tube([0, 0.02, 0], [0, H - 0.06, 0], 0.02, 0.22, 12, hex('#e8a850')), (o, t) => { const k = turn(t) ? 1 : left(t); o.scale.setScalar(Math.max(0.001, k ** 0.5)); o.rotation.z = turn(t) ? spin(t) + Math.PI : 0 }),
        part([0, 0.94 - H, 0], m => m.tube([0, 0, 0], [0, H - 0.08, 0], 0.23, 0.02, 12, hex('#e8a850')), (o, t) => { o.visible = !turn(t); o.scale.setScalar(Math.max(0.001, (1 - left(t)) ** 0.5)) }),
        part([0, 0.94, 0], m => m.box(-0.008, -0.5, -0.008, 0.016, 0.5, 0.016, hex('#f6c870')), (o, t) => { o.visible = left(t) > 0 && !turn(t) }),
        part([0, 0.94, 0], m => { for (const s of [-1, 1]) m.tube([0, s * 0.01, 0], [0, s * H, 0], 0.03, 0.27, 14, WHITE) }, (o, t) => { o.rotation.z = spin(t) }, 0.25),
      ]
    },
  },
  // Three slabs with something in each: a shell, a fish, and a hand of cards. Three tiles by one.
  slabs: {
    still(m, of, r) {
      m.box(-1.4, 0, -0.38, 2.8, 0.2, 0.76, of.dark); m.box(-1.36, 0.2, -0.34, 2.72, 0.03, 0.68, of.cloth)
      const at = (x: number, u: number, v: number, o = 0): V3 => [x + u, 0.24 + v * 0.95, 0.14 - v * 0.3 + o]
      ;[-0.92, 0, 0.92].forEach((x, i) => { const c = LAYERS[[3, 0, 4][i]], e: [number, number][] = [[-0.4, 0], [0.38, 0], [0.42, 0.62 + r() * 0.2], [0.2, 1.05 - r() * 0.1], [-0.24, 1.02], [-0.42, 0.7]]; for (let j = 1; j < 5; j++) m.tri(at(x, ...e[0]), at(x, ...e[j]), at(x, ...e[j + 1]), c); for (let j = 0; j < 6; j++) { const [p, q] = [e[j], e[(j + 1) % 6]]; m.quad(at(x, ...q), at(x, ...p), at(x, p[0], p[1], -0.14), at(x, q[0], q[1], -0.14), lit(c, 0.78)) } })
      ammonite(m, -0.92, 0.74, 0.05, 0.27, hex('#f0dcb0')); { const x = 0, y = (v: number) => 0.24 + v * 0.95, z = (v: number) => 0.17 - v * 0.3, p = (u: number, v: number): V3 => [x + u, y(v), z(v)], b = hex('#7c4f40'); m.tube(p(-0.22, 0.52), p(0.3, 0.52), 0.022, 0.014, 5, b); for (let i = 0; i < 7; i++) for (const s of [-1, 1]) m.tube(p(-0.12 + i * 0.055, 0.52), p(-0.07 + i * 0.055, 0.52 + s * (0.17 - i * 0.018)), 0.011, 0.007, 4, b); m.tri(p(-0.33, 0.52), p(-0.16, 0.4), p(-0.16, 0.64), b); m.tri(p(0.27, 0.52), p(0.37, 0.4), p(0.37, 0.64), b); m.soft(...p(-0.22, 0.55), 0.025, 0.025, 0.02, CREAM, mid) }
      for (let i = 0; i < 5; i++) { const a = (i - 2) * 0.27, x = 0.92, q = (u: number, v: number, o: number): V3 => { const U = u * Math.cos(a) + v * Math.sin(a), V = 0.26 + (v * Math.cos(a) - u * Math.sin(a)); return at(x, U, V, o) }; const f = (u: number, v: number, V: number, o: number, c: RGB) => m.quad(q(-u, v, o), q(u, v, o), q(u, V, o), q(-u, V, o), c); f(0.085, 0.1, 0.42, 0.012 + i * 0.004, lit(LAYERS[5], 0.8)); f(0.07, 0.12, 0.4, 0.014 + i * 0.004, mix(FRAMES[i], LAYERS[4], 0.35)); f(0.05, 0.26, 0.38, 0.016 + i * 0.004, CREAM) } for (const x of [-0.92, 0, 0.92]) { m.box(x - 0.16, 0.06, 0.38, 0.32, 0.1, 0.012, of.metal); m.box(x - 0.12, 0.1, 0.393, 0.24, 0.018, 0.003, INK) }
    },
  },
  // Spades and brushes on their pegs, and the best of them, in gold, that has never been used. Two tiles along the wall.
  spades: {
    still(m, of) {
      m.box(-0.92, 1.62, -0.4, 1.84, 0.1, 0.06, WOOD); m.box(-0.92, 0, -0.38, 1.84, 0.34, 0.5, of.wood); m.box(-0.96, 0.34, -0.4, 1.92, 0.05, 0.56, of.dark); const spade = (x: number, y: number, z: number, k: number, c: RGB, grip: RGB) => { m.tube([x, y + 0.36 * k, z], [x, y + 1.02 * k, z], 0.022 * k, 0.022 * k, 6, grip); m.box(x - 0.09 * k, y + 1.02 * k, z - 0.018, 0.18 * k, 0.045 * k, 0.036, grip); m.box(x - 0.11 * k, y + 0.14 * k, z - 0.015, 0.22 * k, 0.26 * k, 0.03, c); m.tri([x - 0.11 * k, y + 0.14 * k, z + 0.015], [x, y, z + 0.015], [x + 0.11 * k, y + 0.14 * k, z + 0.015], c) }
      spade(-0.7, 0.62, -0.3, 1.0, PEWTER, WOOD); spade(0.7, 0.62, -0.3, 1.0, hex('#a86a4a'), WOOD); m.box(-0.34, 0.39, -0.3, 0.68, 0.16, 0.36, WHITE); m.box(-0.28, 0.55, -0.24, 0.56, 0.03, 0.26, RED); spade(0, 0.58, -0.1, 1.15, GOLD, lit(GOLD, 0.85)); m.box(-0.2, 0.43, 0.061, 0.4, 0.08, 0.01, GOLD)
      for (const [x, k, c] of [[-0.43, 0.75, CREAM], [0.42, 0.62, hex('#c89058')]] as [number, number, RGB][]) { m.box(x - 0.025, 1.18, -0.32, 0.05, 0.42, 0.03, WOOD); m.box(x - 0.09 * k - 0.02, 1.04, -0.33, 0.18 * k + 0.04, 0.15, 0.05, PEWTER); m.box(x - 0.09 * k, 0.86, -0.325, 0.18 * k, 0.19, 0.04, c) } for (let i = 0; i < 5; i++) m.tube([0.52 + (i % 3) * 0.12, 0.39, -0.02 - Math.floor(i / 3) * 0.12], [0.52 + (i % 3) * 0.12, 0.5, -0.02 - Math.floor(i / 3) * 0.12], 0.045, 0.05, 7, [CLAY, of.cloth, YELLOW, RED, TERRA][i]); m.tube([-0.66, 0.39, -0.06], [-0.66, 0.55, -0.06], 0.1, 0.12, 9, hex('#8a9aa0'))
    },
    parts: () => [part([0.06, 0.82, 0.02], m => { for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU; m.tri([Math.cos(a) * 0.12, Math.sin(a) * 0.12, 0], [Math.cos(a + 2.7) * 0.03, Math.sin(a + 2.7) * 0.03, 0], [Math.cos(a - 2.7) * 0.03, Math.sin(a - 2.7) * 0.03, 0], hex('#fff6c0'), 'glow') } }, (o, t) => { o.scale.setScalar(Math.max(0.01, Math.sin(t * 1.7))); o.rotation.z = t * 0.8; o.position.y += Math.floor(t / 3.7) % 2 ? -0.09 : 0.08 })],
  },
  // A bar with three barrels and one drink. Three tiles along the wall.
  waterbar: {
    still(m, of, r) {
      m.box(-1.36, 0, -0.1, 2.72, 0.58, 0.42, of.wood); for (let i = 0; i < 6; i++) m.box(-1.3 + i * 0.44, 0.08, 0.32, 0.38, 0.42, 0.014, i % 2 ? of.cloth : lit(of.cloth, 1.25)); m.box(-1.42, 0.58, -0.14, 2.84, 0.06, 0.52, of.dark); m.box(-1.36, 0, -0.4, 2.72, 0.86, 0.26, lit(of.wood, 0.8))
      for (let i = 0; i < 3; i++) { const x = -0.92 + i * 0.92, c = [WOOD, hex('#a06a3a'), hex('#7a5a44')][i]; m.tube([x, 1.22, -0.42], [x, 1.22, -0.08], 0.33, 0.35, 16, c); m.tube([x, 1.22, -0.08], [x, 1.22, 0.1], 0.35, 0.32, 16, lit(c, 1.12)); for (const z of [-0.3, 0.02]) m.tube([x, 1.22, z], [x, 1.22, z + 0.05], 0.36, 0.36, 16, PEWTER); m.tube([x, 0.98, 0.1], [x, 0.98, 0.24], 0.035, 0.035, 6, BRASS); m.tube([x, 0.98, 0.22], [x, 0.9, 0.22], 0.03, 0.022, 6, BRASS); m.box(x - 0.012, 1.0, 0.15, 0.024, 0.1, 0.024, BRASS); m.box(x - 0.05, 1.09, 0.15, 0.1, 0.025, 0.025, RED); label(m, ['WATER', 'WET WATER', 'MORE'][i], x, 1.24, 0.11, 0.02) }
      for (let i = 0; i < 3; i++) { const x = -0.92 + i * 0.92; m.tube([x, 0.64, 0.22], [x, 0.78, 0.22], 0.055, 0.075, 9, i === 1 ? hex('#a8dce0') : WHITE); m.tube([x, 0.76, 0.22], [x, 0.765, 0.22], 0.06, 0.06, 9, hex('#58b0c8')) } for (let i = 0; i < 6; i++) m.tube([-0.5 + (i % 2) * 0.13, 0.64 + Math.floor(i / 2) * 0.09, 0.1], [-0.5 + (i % 2) * 0.13, 0.74 + Math.floor(i / 2) * 0.09, 0.1], 0.045, 0.055, 7, some(r, [WHITE, CLAY, of.cloth])); m.box(0.32, 0.64, 0.02, 0.24, 0.24, 0.04, INK); for (let i = 0; i < 3; i++) m.box(0.35, 0.81 - i * 0.06, 0.062, 0.18 - i * 0.03, 0.02, 0.004, CREAM); jug(m, 1.26, 0.64, 0.06, 0.4, CLAY)
      for (const s of [-1, 1]) m.tube([s * 1.3, 1.5, -0.3], [s * 1.3, 1.92, -0.3], 0.03, 0.03, 5, BONE); m.tube([-1.34, 1.9, -0.3], [1.34, 1.9, -0.3], 0.035, 0.035, 6, BONE); for (let i = 0; i < 7; i++) m.tri([-1.2 + i * 0.36, 1.88, -0.27], [-1.02 + i * 0.36, 1.64, -0.27], [-0.88 + i * 0.36, 1.88, -0.27], [of.cloth, YELLOW, RED][i % 3])
    },
    parts: () => [0, 1, 2].map(i => part([-0.92 + i * 0.92, 0.9, 0.22], m => m.soft(0, 0, 0, 0.02, 0.028, 0.02, hex('#8adcf0'), mid), (o, t) => { const u = (t * (0.7 + i * 0.13) + i * 0.4) % 1; o.visible = u < 0.4; o.position.y -= (u / 0.4) ** 2 * 0.13 })),
  },
  // Something with needles that has been dealt in. One tile.
  cactus: {
    still(m, of) { m.tube([0, 0, 0], [0, 0.36, 0], 0.26, 0.33, 12, CLAY); m.tube([0, 0.3, 0], [0, 0.4, 0], 0.36, 0.36, 12, lit(CLAY, 1.15)); m.tube([0, 0.4, 0], [0, 0.41, 0], 0.31, 0.31, 12, SAND); m.tube([0, 0.18, 0], [0, 0.24, 0], 0.305, 0.315, 12, of.cloth) },
    parts: () => { const g = hex('#5f9a58'); return [part([0, 0.4, 0], m => { m.tube([0, 0, 0], [0, 1.0, 0], 0.2, 0.2, 10, g); m.soft(0, 1.0, 0, 0.2, 0.15, 0.2, g, mid); for (const s of [-1, 1]) { m.tube([s * 0.15, 0.42 + s * 0.06, 0], [s * 0.4, 0.48 + s * 0.06, 0], 0.1, 0.1, 8, g); m.tube([s * 0.4, 0.42 + s * 0.06, 0], [s * 0.42, 0.8 + s * 0.06, 0.02], 0.105, 0.095, 8, lit(g, 1.08)); m.soft(s * 0.42, 0.8 + s * 0.06, 0.02, 0.095, 0.08, 0.095, lit(g, 1.08), mid); m.box(s * 0.08 - 0.055, 0.86, 0.185, 0.11, 0.08, 0.03, INK) } m.box(-0.1, 0.9, 0.19, 0.2, 0.02, 0.03, INK); m.box(-0.07, 0.7, 0.19, 0.14, 0.02, 0.02, INK); for (let i = 0; i < 22; i++) { const a = -0.2 + (i % 6) * 0.68, y = 0.08 + Math.floor(i / 6) * 0.24; m.box(Math.cos(a) * 0.205 - 0.008, y, Math.sin(a) * 0.205 - 0.008, 0.016, 0.05, 0.016, CREAM) }
      m.tube([0, 1.1, 0], [0, 1.13, 0], 0.32, 0.3, 13, hex('#e8d090')); m.tube([0, 1.13, 0], [0, 1.3, 0], 0.17, 0.12, 11, hex('#e8d090')); m.tube([0, 1.13, 0], [0, 1.17, 0], 0.177, 0.17, 11, RED); m.soft(0.17, 1.2, 0.08, 0.06, 0.06, 0.05, PINK, mid); for (let i = 0; i < 4; i++) upright(m, 0.32 + i * 0.075, 0.9 + (i % 2) * 0.02, 0.1 - i * 0.008, FRAMES[(i * 2) % 5], 0.75) }, (o, t) => { o.rotation.z = Math.sin(t * 0.8) * 0.035; o.rotation.y = Math.sin(t * 0.37) * 0.22 })] },
  },
  // Goggles, boots, lamps and one another's hats, on hooks. Two tiles along the wall.
  hats: {
    still(m, of) {
      m.box(-0.92, 1.42, -0.4, 1.84, 0.12, 0.05, WOOD); m.box(-0.9, 0.36, -0.36, 1.8, 0.07, 0.46, CRATE); for (const x of [-0.84, 0.76]) m.box(x, 0, -0.32, 0.08, 0.36, 0.38, SHADE); for (const [x, k, c, b] of [[-0.62, 1, hex('#e8d090'), RED], [0.02, 1.12, hex('#c8a068'), INK], [0.64, 0.9, WHITE, of.cloth]] as [number, number, RGB, RGB][]) { m.tube([x, 1.5, -0.35], [x, 1.5, -0.3], 0.03, 0.03, 5, BRASS); m.tube([x, 1.36, -0.34], [x, 1.35, -0.3], 0.29 * k, 0.28 * k, 14, c); m.tube([x, 1.36, -0.3], [x, 1.38, -0.12], 0.17 * k, 0.12 * k, 12, lit(c, 1.05)); m.tube([x, 1.36, -0.3], [x, 1.365, -0.25], 0.177 * k, 0.17 * k, 12, b) }
      for (const [x, c] of [[-0.62, hex('#7a4a30')], [-0.1, hex('#5a4a40')], [0.4, of.cloth]] as [number, RGB][]) for (const s of [0, 0.17]) { m.box(x + s, 0.43, -0.2, 0.12, 0.26, 0.13, c); m.box(x + s, 0.43, -0.09, 0.12, 0.1, 0.14, lit(c, 1.1)) } for (const x of [-0.3, 0.32]) { m.box(x - 0.012, 0.98, -0.34, 0.024, 0.44, 0.02, SHADE); m.box(x - 0.09, 0.8, -0.36, 0.18, 0.2, 0.14, BRASS); m.box(x - 0.06, 0.83, -0.225, 0.12, 0.13, 0.01, hex('#ffe2a0'), 'glow') } m.box(-0.7, 0.03, -0.24, 0.6, 0.22, 0.3, lit(CRATE, 1.05)); for (let i = 0; i < 5; i++) m.soft(-0.6 + i * 0.1, 0.27, -0.08 + (i % 2) * 0.06, 0.07, 0.05, 0.06, [RED, CREAM, of.cloth, YELLOW, PINK][i], mid); jug(m, 0.4, 0, -0.1, 0.34, CLAY)
    },
  },
}
