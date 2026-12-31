import { part, puffs, turned } from '../../towns/kit.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { hen } from '../homely.ts'
import { candle, card, CREAM, disc, FRAMES, GOLD, INK, letters, long, PACKS, row, some } from '../kit.ts'
import { BLUE, BONE, dragon, GREEN, mid, type Odd, PEWTER, picture, PINK, price, RED, shelves, SKIN, skull, TAU, WHITE, YELLOW } from './kit.ts'

// What stands or hangs along the walls of the card shops: things that are for sale to somebody, food, and boards.

const JAR = [hex('#e8503a'), hex('#f0c040'), hex('#8fd05a'), hex('#c87ad8'), hex('#5ab0e0')]
const PAPER = hex('#e8d8b0')

export const WARES: Record<string, Odd> = {
  dragons: {
    still(m, of, r) {
      shelves(m, 3, of, [0.5, 1.05, 1.6], 2.1)
      for (const [y, n, k] of [[0.5, 6, 0.55], [1.05, 5, 0.62], [1.6, 0, 1]] as const) for (let i = 0; i < n; i++) dragon(m, -1.1 + (i * 2.2) / (n - 1), y, -0.16, k * (0.85 + r() * 0.3), lit(PEWTER, 0.85 + r() * 0.3), r() < 0.5 ? 1 : -1)
      dragon(m, -0.5, 1.6, -0.14, 0.72, lit(PEWTER, 0.9), -1); price(m, -0.2, 1.6, 0.03); hen(m, 0.95, 1.6, -0.12, 0.5, PEWTER)
      dragon(m, 0.1, 2.17, -0.1, 1.15, lit(PEWTER, 1.1), 1, YELLOW); for (let i = 0; i < 5; i++) price(m, -1.1 + i * 0.55, 0.5, 0.06)
      row(m, -1.35, 0.02, -0.3, 2.7, r, PACKS, 0.3, 0.36)
    },
  },
  crystals: {
    still(m, of) {
      shelves(m, 2, of, [0.62], 0.62, 0.56); m.box(-0.8, 0.69, -0.36, 1.6, 0.02, 0.5, of.cloth); m.box(-0.8, 0.45, 0.13, 1.6, 0.26, 0.012, of.cloth)
      for (const [x, k] of [[-0.55, 0.17], [0.62, 0.12]]) { m.tube([x, 0.71, -0.1], [x, 0.79, -0.1], k * 0.75, k * 0.5, 10, of.metal); m.soft(x, 0.79 + k * 0.85, -0.1, k, k, k, hex('#a8d8f0'), mid); m.soft(x - k * 0.35, 0.79 + k * 1.3, -0.1 + k * 0.6, k * 0.2, k * 0.16, k * 0.12, WHITE, mid) }
      m.tube([0.05, 0.71, -0.1], [0.05, 0.84, -0.1], 0.24, 0.14, 12, of.metal); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5; m.tube([0.05 + Math.cos(a) * 0.13, 0.82, -0.1 + Math.sin(a) * 0.13], [0.05 + Math.cos(a) * 0.23, 1.0, -0.1 + Math.sin(a) * 0.23], 0.035, 0.02, 5, of.metal) }
      for (const x of [-0.24, 0.34]) price(m, x, 0.71, 0.08)
    },
    parts: () => [
      part([0.05, 1.08, -0.1], m => m.soft(0, 0, 0, 0.12, 0.12, 0.12, hex('#c8a0ff'), mid), (o, t) => { o.scale.setScalar(1 + Math.sin(t * 1.4) * 0.35); o.position.x += Math.sin(t * 0.9) * 0.05; o.position.y += Math.cos(t * 0.7) * 0.04 }),
      part([0.05, 1.08, -0.1], m => m.soft(0, 0, 0, 0.27, 0.27, 0.27, WHITE, mid), () => {}, 0.34),
    ],
  },
  towers: {
    still(m, of, r) {
      shelves(m, 2, of, [0.55], 0.55, 0.56)
      for (const [x, h, c] of [[-0.6, 0.75, hex('#a8a8b4')], [0.02, 1.05, of.cloth], [0.62, 0.62, hex('#c8a878')]] as [number, number, RGB][]) {
        m.box(x - 0.17, 0.62, -0.34, 0.34, h, 0.3, c, 'brick'); for (const u of [-0.17, -0.03, 0.11]) m.box(x + u, 0.62 + h, -0.34, 0.07, 0.08, 0.3, lit(c, 1.1)); m.box(x - 0.08, 0.64, -0.039, 0.16, 0.2, 0.006, INK); m.quad([x - 0.08, 0.63, 0.13], [x + 0.08, 0.63, 0.13], [x + 0.08, 0.72, -0.04], [x - 0.08, 0.72, -0.04], lit(c, 1.15))
        m.box(x - 0.03, 0.62 + h * 0.62, -0.039, 0.06, 0.12, 0.006, INK)
      }
      for (let i = 0; i < 9; i++) m.box(-0.8 + r() * 1.6, 0.62, 0.03 + r() * 0.08, 0.06, 0.06, 0.06, lit(some(r, PACKS), 1.1)); row(m, -0.85, 0.02, -0.3, 1.7, r, PACKS, 0.36, 0.42)
    },
    // A die goes in at the top of the tallest and comes out below, over and over.
    parts: () => [part([0.02, 0, 0], m => { m.box(-0.045, -0.045, -0.045, 0.09, 0.09, 0.09, WHITE); m.box(-0.012, -0.012, 0.046, 0.024, 0.024, 0.003, RED) }, (o, t) => { const u = (t % 3.2) / 3.2; o.visible = u < 0.12 || u > 0.4; if (u < 0.12) { o.position.y = 1.95 - (u / 0.12) ** 2 * 0.3; o.position.z = -0.19 } else { const v = Math.min(1, (u - 0.4) / 0.14); o.position.y = 0.76 - v * 0.09; o.position.z = -0.03 + v * 0.16 } o.rotation.x = u < 0.54 ? t * 9 : 0; o.rotation.z = u < 0.54 ? t * 7 : 0 })],
  },
  swords: {
    still(m, of, r) {
      const W = hex('#d8a868')
      for (const [x, c] of [[-0.5, RED], [0.05, BLUE]] as [number, RGB][]) { disc(m, x, 1.45, -0.36, 0.3, lit(c, 0.7), undefined, 18); disc(m, x, 1.45, -0.35, 0.26, c, undefined, 18); m.soft(x, 1.45, -0.33, 0.08, 0.08, 0.05, YELLOW, mid) } m.box(-0.95, 1.86, -0.4, 1.9, 0.08, 0.05, of.wood)
      m.quad([0.42, 1.2, -0.36], [0.92, 1.2, -0.36], [0.92, 1.72, -0.36], [0.42, 1.72, -0.36], GREEN); m.tri([0.42, 1.2, -0.36], [0.67, 0.98, -0.36], [0.92, 1.2, -0.36], GREEN); m.box(0.63, 1.06, -0.35, 0.08, 0.6, 0.01, WHITE); m.box(0.46, 1.4, -0.35, 0.42, 0.08, 0.01, WHITE)
      for (const x of [-0.45, 0.45]) {
        m.tube([x, 0, -0.08], [x, 0.24, -0.08], 0.24, 0.29, 10, of.wood); m.tube([x, 0.24, -0.08], [x, 0.5, -0.08], 0.29, 0.26, 10, of.wood); for (const y of [0.1, 0.38]) m.tube([x, y, -0.08], [x, y + 0.05, -0.08], 0.295, 0.295, 10, of.metal)
        for (let i = 0; i < 5; i++) { const a = r() * TAU, u = x + Math.cos(a) * 0.14, v = -0.08 + Math.sin(a) * 0.12, tu = u + Math.cos(a) * 0.14, h = 0.92 + r() * 0.24; m.tube([u, 0.3, v], [tu, h, v], 0.03, 0.03, 4, W); m.tube([tu - 0.1, h, v], [tu + 0.1, h, v], 0.025, 0.025, 4, lit(W, 0.7)); m.tube([tu, h, v], [tu + Math.cos(a) * 0.03, h + 0.15, v], 0.028, 0.028, 5, some(r, [RED, BLUE, GREEN])) }
      }
    },
  },
  plush: {
    still(m, of, r) {
      shelves(m, 3, of, [0.55, 1.2], 1.9, 0.5)
      // The wurm, by the yard; a goblin; an owl with a lion behind; the horror; and a heap of balls.
      for (let i = 0; i < 9; i++) m.soft(-1.2 + i * 0.13, 1.32 + Math.sin(i * 0.9) * 0.05, -0.1, 0.12, 0.12, 0.13, i % 2 ? hex('#d890c0') : hex('#b868a8'), mid); m.soft(0.02, 1.42, -0.06, 0.17, 0.16, 0.16, hex('#e0a0cc'), mid); for (const s of [-1, 1]) m.box(0.02 + s * 0.06 - 0.02, 1.44, 0.09, 0.04, 0.05, 0.01, INK)
      const g = 0.72; const rust = hex('#d8743a'); m.soft(g, 1.33, -0.1, 0.14, 0.15, 0.12, hex('#4a5a8a'), mid); m.soft(g, 1.55, -0.08, 0.15, 0.13, 0.13, rust, mid); for (const s of [-1, 1]) { m.tube([g + s * 0.09, 1.62, -0.08], [g + s * 0.17, 1.86, -0.1], 0.05, 0.01, 5, rust); m.box(g + s * 0.05 - 0.018, 1.56, 0.045, 0.036, 0.04, 0.012, INK) } m.box(g - 0.06, 1.48, 0.045, 0.12, 0.015, 0.01, INK)
      const h = -0.75, c = hex('#7a68b8'); m.soft(h, 0.8, -0.1, 0.24, 0.22, 0.2, c, mid); for (let i = 0; i < 9; i++) { const a = -0.3 + (i / 8) * (Math.PI + 0.6); m.tube([h + Math.cos(a) * 0.2, 0.72, 0], [h + Math.cos(a) * 0.36, 0.6, 0.06 + (i % 3) * 0.03], 0.05, 0.03, 6, lit(c, 1.12)) } m.soft(h, 0.83, 0.09, 0.09, 0.09, 0.05, WHITE, mid); m.soft(h + 0.015, 0.83, 0.135, 0.045, 0.05, 0.02, INK, mid)
      const o = 0.15; m.soft(o, 0.72, -0.1, 0.24, 0.16, 0.15, hex('#d8a860'), mid); m.soft(o + 0.18, 0.92, -0.08, 0.13, 0.13, 0.12, WHITE, mid); m.tube([o + 0.28, 0.9, -0.06], [o + 0.4, 0.86, -0.04], 0.04, 0.005, 5, YELLOW); m.box(o + 0.2, 0.93, 0.03, 0.03, 0.035, 0.01, INK); for (const s of [0, 1]) m.tri([o - 0.05, 0.8, 0.05 - s * 0.2], [o - 0.3, 1.08, 0.05 - s * 0.2], [o - 0.28, 0.78, 0.05 - s * 0.2], hex('#c08a48'))
      for (let i = 0; i < 7; i++) m.soft(0.72 + (i % 4) * 0.17, 0.62 + Math.floor(i / 4) * 0.12, -0.05 - Math.floor(i / 4) * 0.05, 0.085, 0.085, 0.085, some(r, JAR), mid)
      row(m, -1.36, 0.02, -0.3, 2.7, r, [PINK, YELLOW, BLUE, GREEN], 0.34, 0.4); for (const x of [-0.3, 0.45]) price(m, x, 1.2, 0.1)
      hen(m, -0.75, 1.97, -0.16, 0.7, YELLOW)
    },
  },
  candles: {
    still(m, of, r) {
      shelves(m, 2, of, [0.5, 1.02], 1.02, 0.46)
      for (const [y, n] of [[0.5, 6], [1.09, 7]]) for (let i = 0; i < n; i++) candle(m, -0.75 + (i * 1.5) / (n - 1), y, -0.18 + (i % 2) * 0.12, 0.1 + r() * 0.24, some(r, [hex('#e8c0d0'), CREAM, hex('#b8d0a8'), hex('#8a6a9a'), hex('#d87a4a')]))
      for (let i = 0; i < 8; i++) m.box(-0.8 + i * 0.2, 0.02, -0.28, 0.15, 0.26 + (i % 3) * 0.05, 0.28, lit(some(r, JAR), 0.7)); m.tube([0.72, 1.09, 0.0], [0.72, 1.13, 0.0], 0.09, 0.11, 9, of.metal); m.tube([0.72, 1.12, 0.0], [0.76, 1.42, -0.02], 0.008, 0.006, 4, hex('#6a4a34'))
    },
    parts: () => puffs(5, [0.76, 1.42, -0.02], 0.7, 0.055, hex('#c8c0d0'), 4.5, 0.12),
  },
  maps: {
    still(m, of, r) {
      const k = 0.9; m.box(-k, 0, -0.4, k * 2, 1.0, 0.5, of.wood); m.box(-k - 0.03, 1.0, -0.42, k * 2 + 0.06, 0.05, 0.56, of.dark)
      for (let j = 0; j < 3; j++) for (let i = 0; i < 6; i++) { const x = -0.74 + i * 0.295, y = 0.2 + j * 0.3; disc(m, x, y, 0.102, 0.125, lit(of.dark, 0.7), undefined, 10); if (r() < 0.85) { m.tube([x, y, 0], [x, y, 0.16 + r() * 0.12], 0.065, 0.065, 8, lit(PAPER, 0.85 + r() * 0.2)); disc(m, x, y, 0.17, 0.02, INK, undefined, 6) } }
      // The one on the wall: a coast, a road that goes nowhere, and a sea serpent.
      m.box(-0.72, 1.24, -0.39, 1.44, 0.9, 0.012, PAPER); for (const y of [1.2, 2.12]) m.tube([-0.8, y, -0.36], [0.8, y, -0.36], 0.035, 0.035, 7, of.metal)
      m.box(-0.64, 1.3, -0.376, 0.7, 0.7, 0.003, hex('#9fc4c4')); disc(m, 0.1, 1.68, -0.372, 0.4, hex('#c8d08a'), undefined, 14); disc(m, 0.36, 1.5, -0.371, 0.2, hex('#d8c080'), undefined, 10); for (let i = 0; i < 7; i++) m.box(-0.1 + i * 0.08, 1.52 + Math.sin(i) * 0.08, -0.366, 0.045, 0.018, 0.003, RED)
      for (let i = 0; i < 3; i++) disc(m, -0.5 + i * 0.09, 1.5 + (i % 2) * 0.02, -0.368, 0.04, GREEN, undefined, 8); for (const x of [0.06, 0.18]) m.tri([x, 1.74, -0.366], [x + 0.12, 1.74, -0.366], [x + 0.06, 1.88, -0.366], hex('#8a6a4a')); m.box(-0.3, 1.05, -0.2, 0.5, 0.012, 0.28, PAPER); m.tube([0.4, 1.09, -0.1], [0.75, 1.09, -0.04], 0.045, 0.045, 7, PAPER)
    },
  },
  goblets: {
    still(m, of, r) {
      shelves(m, 2, of, [0.5, 1.1], 1.75, 0.42)
      const cup = (x: number, y: number, k: number, c: RGB) => turned(m, [[0.09, 0], [0.02, 0.05], [0.025, 0.14], [0.1, 0.2], [0.11, 0.32]].map(([a, b]): [number, number] => [a * k, y + b * k]), c, 9, x, -0.14)
      for (const [y, n] of [[0.5, 5], [1.1, 4]]) for (let i = 0; i < n; i++) cup(-0.72 + (i * 1.44) / (n - 1), y, 0.95 + r() * 0.35, some(r, [GOLD, PEWTER, hex('#c87848'), of.metal]))
      skull(m, -0.22, 1.1, -0.1, 0.24); for (let i = 0; i < 6; i++) m.box(-0.76 + i * 0.27, 0.02, -0.26, 0.2, 0.3 - (i % 2) * 0.08, 0.26, lit(of.wood, 0.8 + r() * 0.3))
      cup(0, 1.82, 1.7, GOLD); for (const x of [-0.5, 0.4]) price(m, x, 1.1, 0.03)
    },
  },
  potions: {
    still(m, of, r) {
      shelves(m, 2, of, [0.5, 1.05], 1.65, 0.42)
      for (const [y, n] of [[0.5, 7], [1.05, 5]]) for (let i = 0; i < n; i++) { const x = -0.76 + (i * 1.52) / (n - 1), k = 0.75 + r() * 0.4, c = some(r, JAR); if (y > 1 && i === 3) { price(m, x, y, 0); continue } turned(m, [[0.1, 0], [0.11, 0.1], [0.04, 0.2], [0.035, 0.28]].map(([a, b]): [number, number] => [a * k, y + b * k]), c, 9, x, -0.14); m.box(x - 0.03, y + 0.28 * k, -0.17, 0.06, 0.05, 0.06, hex('#a87848')); m.box(x - 0.05, y + 0.05 * k, -0.14 + 0.108 * k, 0.1, 0.06, 0.006, CREAM) }
      row(m, -0.84, 0.02, -0.3, 1.68, r, [of.cloth, of.metal, of.wood], 0.3, 0.36); m.tube([0.4, 1.72, -0.14], [0.4, 1.9, -0.14], 0.2, 0.17, 11, hex('#4a4652')); m.tube([0.4, 1.89, -0.14], [0.4, 1.9, -0.14], 0.15, 0.15, 11, hex('#7ae05a'), 'glow')
    },
    parts: () => puffs(4, [0.4, 1.92, -0.14], 0.45, 0.06, hex('#8ae86a'), 2.6, 0.1),
  },
  cloaks: {
    still(m, of, r) {
      for (const x of [-0.92, 0.42]) m.tube([x, 0, -0.16], [x, 1.8, -0.16], 0.035, 0.035, 6, of.dark); m.tube([-0.98, 1.74, -0.16], [0.48, 1.74, -0.16], 0.03, 0.03, 6, of.metal); m.box(-0.98, 0, -0.3, 1.5, 0.05, 0.3, of.dark)
      for (let i = 0; i < 6; i++) { const x = -0.78 + i * 0.215, c = some(r, [hex('#3a3450'), hex('#2f4a3a'), hex('#5a2f3a'), hex('#4a4038'), of.cloth]); m.tube([x, 1.62, -0.16], [x, 0.3 + r() * 0.12, -0.13], 0.07, 0.15, 7, c); m.soft(x, 1.6, -0.16, 0.09, 0.09, 0.1, lit(c, 1.15), mid); m.box(x - 0.015, 1.48, -0.06, 0.03, 0.03, 0.02, GOLD) }
      // And a mirror to see oneself in.
      m.box(0.56, 0.1, -0.32, 0.4, 1.7, 0.05, of.wood); m.box(0.6, 0.18, -0.27, 0.32, 1.54, 0.006, hex('#b8d8e0')); for (let i = 0; i < 2; i++) m.quad([0.63 + i * 0.07, 0.5, -0.262], [0.67 + i * 0.07, 0.5, -0.262], [0.82 + i * 0.07, 1.4, -0.262], [0.78 + i * 0.07, 1.4, -0.262], WHITE)
    },
  },
  novels: {
    still(m, of, r) {
      const C = ['#7a2f3a', '#2f4a7a', '#3a6a4a', '#8a6a2a', '#5a3a6a', '#a8502a'].map(hex)
      shelves(m, 2, of, [0.5, 0.98, 1.46], 1.95, 0.4); for (const y of [0.02, 0.98, 1.46]) row(m, -0.84, y, -0.3, 1.66, r, C, 0.28, 0.38)
      for (let i = 0; i < 4; i++) { const x = -0.6 + i * 0.4; m.box(x - 0.13, 0.5, -0.1, 0.26, 0.36, 0.05, C[i]); m.box(x - 0.1, 0.62, -0.049, 0.2, 0.17, 0.004, [YELLOW, hex('#e88a4a'), hex('#8ab8d8'), PINK][i]); m.box(x - 0.09, 0.55, -0.049, 0.18, 0.03, 0.004, CREAM) }
      for (let i = 0; i < 5; i++) m.box(-0.6 + (i % 2) * 0.03, 2.02 + i * 0.06, -0.32, 0.4, 0.055, 0.28, C[(i * 2) % 6])
    },
  },
  sleeves: {
    still(m, of, r) {
      m.box(-0.9, 0, -0.36, 1.8, 0.5, 0.5, of.wood); m.box(-0.84, 0.5, -0.3, 1.68, 0.01, 0.38, of.dark)
      for (let i = 0; i < 9; i++) { const x = -0.72 + i * 0.18, z = -0.12 - (i % 2) * 0.14, h = 0.86 + r() * 0.2; m.tube([x, 0.2, z], [x + (r() - 0.5) * 0.08, h, z - 0.05], 0.07, 0.07, 8, some(r, PACKS)); disc(m, x, 0, 0, 0.001, INK) }
      // One of them hung up: somebody points at something on fire.
      m.box(-0.8, 1.2, -0.39, 1.6, 0.95, 0.012, of.cloth); m.box(-0.74, 1.26, -0.375, 1.48, 0.83, 0.004, hex('#f0b878')); m.box(-0.74, 1.26, -0.371, 1.48, 0.24, 0.004, hex('#6a4a4a')); m.tri([0.1, 1.5, -0.366], [0.66, 1.5, -0.366], [0.38, 1.86, -0.366], hex('#5a4450')); for (const [u, k] of [[0.3, 0.22], [0.46, 0.17]]) m.tri([u - 0.07, 1.8, -0.362], [u + 0.07, 1.8, -0.362], [u, 1.8 + k, -0.362], RED)
      m.box(-0.5, 1.42, -0.364, 0.14, 0.34, 0.004, BLUE); disc(m, -0.43, 1.84, -0.362, 0.07, hex('#f0c8a0'), undefined, 9); m.box(-0.4, 1.68, -0.36, 0.34, 0.05, 0.004, BLUE); m.box(-0.9, 2.14, -0.41, 1.8, 0.05, 0.06, of.metal)
    },
  },
}

/** A counter with something to eat on it. */
const bar = (m: Parameters<Odd['still']>[0], tiles: number, of: Parameters<Odd['still']>[1]) => { const k = tiles / 2 - 0.08; m.box(-k, 0, -0.38, k * 2, 0.6, 0.52, of.wood); for (let x = -k + 0.08; x < k - 0.3; x += 0.42) m.box(x, 0.08, 0.14, 0.34, 0.42, 0.012, lit(of.wood, 1.14)); m.box(-k - 0.04, 0.6, -0.4, k * 2 + 0.08, 0.06, 0.6, of.dark) }
const BUN = hex('#d8954a')

export const FOOD: Record<string, Odd> = {
  snacks: {
    still(m, of, r) {
      bar(m, 3, of)
      // Jars of sweets, eggs, a plate of cinnamon knots under glass, and cordials on the shelf above.
      for (let i = 0; i < 3; i++) { const x = -1.2 + i * 0.3; m.tube([x, 0.66, -0.12], [x, 0.94, -0.12], 0.12, 0.12, 10, i === 1 ? hex('#d8e0c0') : mix(JAR[i * 2], WHITE, 0.3)); m.tube([x, 0.94, -0.12], [x, 1, -0.12], 0.1, 0.1, 10, of.metal); if (i === 1) for (let j = 0; j < 4; j++) m.soft(x - 0.05 + (j % 2) * 0.1, 0.74 + j * 0.05, -0.02, 0.05, 0.06, 0.04, WHITE, mid) }
      m.tube([0.05, 0.66, -0.08], [0.05, 0.68, -0.08], 0.34, 0.36, 16, WHITE); for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU, k = i < 5 ? 0.2 : 0.09; m.soft(0.05 + Math.cos(a * 1.6) * k, 0.72 + (i < 5 ? 0 : 0.09), -0.08 + Math.sin(a * 1.6) * k * 0.9, 0.09, 0.05, 0.08, lit(BUN, 0.9 + r() * 0.25), mid) }
      for (let i = 0; i < 4; i++) { const x = 0.68 + i * 0.19; m.tube([x, 0.66, -0.14], [x, 0.9, -0.14], 0.06, 0.06, 8, JAR[i]); m.tube([x, 0.9, -0.14], [x, 1.02, -0.14], 0.055, 0.022, 8, JAR[i]); m.box(x - 0.02, 1.02, -0.16, 0.04, 0.04, 0.04, hex('#a87848')) }
      m.box(-1.35, 1.3, -0.4, 2.7, 0.05, 0.24, of.wood); for (let i = 0; i < 13; i++) if (i % 5 !== 4) { const x = -1.2 + i * 0.2; m.tube([x, 1.35, -0.28], [x, 1.35 + 0.12 + r() * 0.16, -0.28], 0.06, 0.05, 7, i % 3 ? some(r, JAR) : WHITE) }
      letters(m, 'SNACKS', -long('SNACKS', 0.045) / 2, 1.72, -0.385, 0.045, of.dark)
    },
    parts: () => [...puffs(3, [0.05, 0.86, -0.08], 0.5, 0.05, hex('#f4ece0'), 3.4, 0.1), part([0.05, 0.68, -0.08], m => m.soft(0, 0, 0, 0.33, 0.33, 0.33, WHITE, mid), () => {}, 0.22)],
  },
  soup: {
    still(m, of) {
      bar(m, 2, of); m.tube([-0.3, 0.66, -0.1], [-0.3, 0.72, -0.1], 0.2, 0.26, 12, INK); m.tube([-0.3, 0.72, -0.1], [-0.3, 1.0, -0.1], 0.28, 0.26, 14, hex('#5a5662')); m.tube([-0.3, 1.0, -0.1], [-0.3, 1.02, -0.1], 0.29, 0.29, 14, hex('#75707e')); m.tube([-0.3, 1.015, -0.1], [-0.3, 1.025, -0.1], 0.24, 0.24, 14, hex('#c8903a')); for (const s of [-1, 1]) m.tube([-0.3 + s * 0.27, 0.9, -0.1], [-0.3 + s * 0.38, 0.92, -0.1], 0.03, 0.03, 5, INK)
      for (let i = 0; i < 4; i++) m.tube([0.35, 0.66 + i * 0.05, -0.14], [0.35, 0.72 + i * 0.05, -0.14], 0.08, 0.14, 11, [WHITE, of.cloth][i % 2]); m.tube([0.7, 0.66, -0.12], [0.7, 0.86, -0.12], 0.07, 0.08, 8, of.metal); for (let i = 0; i < 4; i++) m.tube([0.7, 0.7, -0.12], [0.64 + i * 0.04, 1.04, -0.14], 0.012, 0.018, 4, PEWTER)
      m.box(-0.5, 1.4, -0.4, 1, 0.5, 0.04, of.wood); m.box(-0.45, 1.45, -0.365, 0.9, 0.4, 0.01, hex('#2c3a34')); letters(m, 'SOUP', -long('SOUP', 0.04) / 2, 1.54, -0.35, 0.04, CREAM)
    },
    parts: () => [...puffs(4, [-0.3, 1.05, -0.1], 0.7, 0.09, hex('#efe6d8'), 3.2, 0.14), part([-0.3, 1.02, -0.1], m => { m.tube([0, 0, 0], [0.12, 0.42, 0.04], 0.018, 0.018, 5, PEWTER); m.soft(0.13, 0.44, 0.04, 0.03, 0.02, 0.03, PEWTER, mid) }, (o, t) => { o.rotation.y = t * 0.7 })],
  },
  knots: {
    still(m, of, r) {
      bar(m, 2, of)
      for (const [x, z, y] of [[-0.45, -0.1, 0.66], [0.42, -0.16, 0.72]]) { m.box(x - 0.36, y, z - 0.18, 0.72, 0.03, 0.42, PEWTER); for (let i = 0; i < 6; i++) { const u = x - 0.24 + (i % 3) * 0.24, v = z - 0.06 + Math.floor(i / 3) * 0.17, c = lit(BUN, 0.88 + r() * 0.25); m.soft(u, y + 0.07, v, 0.09, 0.05, 0.065, c, mid); if (r() < 0.6) { m.tube([u + 0.06, y + 0.09, v], [u + 0.12, y + 0.15, v], 0.03, 0.02, 5, c); m.soft(u + 0.13, y + 0.16, v, 0.035, 0.025, 0.025, c, mid) } } } m.box(0.1, 0.66, -0.3, 0.64, 0.06, 0.4, of.dark)
      turned(m, [[0.1, 1.12], [0.12, 1.12], [0.12, 1.36], [0.07, 1.42]], WHITE, 10, -0.6, -0.26); m.box(-0.92, 1.06, -0.4, 1.84, 0.05, 0.28, of.wood); for (let i = 0; i < 5; i++) m.soft(-0.2 + i * 0.22, 1.17, -0.26, 0.1, 0.07, 0.09, lit(BUN, 0.75 + r() * 0.3), mid); letters(m, 'FRESH', -long('FRESH', 0.04) / 2, 1.6, -0.385, 0.04, of.dark)
    },
  },
}

const TOBIN = [0.9, 0.62, 0.74]
export const BOARDS: Record<string, Odd> = {
  posters: {
    still(m, of, r) {
      const n = Math.floor(r() * 5); picture(m, -0.47, 1.0, -0.4, 0.72, 1.05, n, of.dark); picture(m, 0.47, 1.0, -0.4, 0.72, 1.05, n + 1 + Math.floor(r() * 3), of.metal)
      m.box(-0.85, 0, -0.38, 1.7, 0.42, 0.5, of.wood); m.box(-0.89, 0.42, -0.4, 1.78, 0.05, 0.56, of.dark); for (let i = 0; i < 6; i++) m.tube([-0.7 + i * 0.28, 0.3, -0.1], [-0.68 + i * 0.28, 0.72 + r() * 0.2, -0.16], 0.05, 0.05, 7, some(r, [CREAM, PAPER, WHITE]))
    },
  },
  chalk: {
    still(m, of) {
      m.box(-0.88, 0.8, -0.4, 1.76, 1.3, 0.05, of.wood); m.box(-0.8, 0.88, -0.36, 1.6, 1.14, 0.012, hex('#2c3a34')); letters(m, 'RULES', -long('RULES', 0.05) / 2, 1.74, -0.342, 0.05, CREAM)
      TOBIN.forEach((w, i) => { const y = 1.52 - i * 0.2; m.box(-0.7, y, -0.343, 0.05, 0.06, 0.003, YELLOW); for (let u = -0.58; u < -0.58 + w * 1.25; u += 0.17) m.box(u, y, -0.343, 0.12, 0.045, 0.003, i === 2 ? PINK : CREAM) })
      m.box(-0.8, 0.8, -0.35, 1.6, 0.04, 0.14, of.wood); for (let i = 0; i < 3; i++) m.box(-0.5 + i * 0.2, 0.84, -0.27, 0.1, 0.03, 0.03, [WHITE, YELLOW, PINK][i]); m.box(0.4, 0.84, -0.3, 0.2, 0.06, 0.08, of.cloth); m.box(-0.7, 0, -0.36, 1.4, 0.36, 0.4, of.dark); m.box(-0.74, 0.36, -0.38, 1.48, 0.05, 0.46, of.wood)
    },
  },
  cups: {
    still(m, of, r) {
      shelves(m, 2, of, [0.55, 1.1], 1.1, 0.42)
      for (const [y, n, k] of [[0.55, 5, 0.8], [1.17, 4, 1.15]]) for (let i = 0; i < n; i++) { const x = -0.7 + (i * 1.4) / (n - 1), q = k * (0.8 + r() * 0.4), c = some(r, [GOLD, GOLD, PEWTER, hex('#c87848')]); m.box(x - 0.08 * q, y, -0.22, 0.16 * q, 0.07 * q, 0.16 * q, INK); turned(m, [[0.05, 0.07], [0.02, 0.12], [0.03, 0.18], [0.11, 0.26], [0.13, 0.42]].map(([a, b]): [number, number] => [a * q, y + b * q]), c, 9, x, -0.14); for (const s of [-1, 1]) m.tube([x + s * 0.12 * q, y + 0.38 * q, -0.14], [x + s * 0.18 * q, y + 0.28 * q, -0.14], 0.014, 0.014, 4, c) }
      row(m, -0.84, 0.02, -0.3, 1.68, r, [of.dark, of.cloth], 0.28, 0.4); m.tube([0.24, 1.6, -0.12], [0.24, 1.625, -0.12], 0.09, 0.09, 9, BUN)
    },
  },
  lost: {
    still(m, of, r) {
      m.box(-0.85, 0, -0.36, 1.7, 0.5, 0.05, of.wood); m.box(-0.85, 0, 0.09, 1.7, 0.42, 0.05, of.wood); for (const x of [-0.85, 0.8]) m.box(x, 0, -0.32, 0.05, 0.5, 0.42, lit(of.wood, 0.85)); m.box(-0.8, 0.02, -0.32, 1.6, 0.24, 0.42, of.dark)
      for (let i = 0; i < 11; i++) m.box(-0.72 + r() * 1.4, 0.27 + r() * 0.05, -0.28 + r() * 0.28, 0.07, 0.07, 0.07, some(r, PACKS)); m.soft(-0.45, 0.42, -0.1, 0.16, 0.12, 0.13, RED, mid); for (let i = 0; i < 4; i++) m.tube([-0.53 + i * 0.05, 0.48, -0.08], [-0.56 + i * 0.07, 0.62, -0.06], 0.026, 0.022, 5, RED)
      m.tube([0.1, 0.34, -0.14], [0.1, 0.52, -0.14], 0.12, 0.06, 9, GOLD); m.box(0.4, 0.28, -0.22, 0.22, 0.28, 0.16, BLUE); m.tube([0.7, 0.2, -0.2], [0.76, 0.95, -0.26], 0.03, 0.03, 5, hex('#8a5a38')); m.tube([0.76, 0.95, -0.26], [0.62, 0.99, -0.24], 0.03, 0.03, 5, hex('#8a5a38'))
      m.box(-0.5, 0.9, -0.4, 1, 0.36, 0.04, of.dark); letters(m, 'LOST', -long('LOST', 0.04) / 2, 0.95, -0.352, 0.04, CREAM); m.box(-0.18, 0.1, 0.142, 0.36, 0.2, 0.006, PAPER)
    },
  },
  wanted: {
    still(m, of, r) {
      m.box(-0.88, 0.75, -0.4, 1.76, 1.25, 0.05, of.dark); m.box(-0.81, 0.82, -0.36, 1.62, 1.11, 0.01, hex('#b88a58'))
      for (let i = 0; i < 11; i++) { const x = -0.7 + (i % 4) * 0.39 + r() * 0.06, y = 0.88 + Math.floor(i / 4) * 0.35 + r() * 0.05, w = 0.2 + r() * 0.08, h = 0.22 + r() * 0.08, c = some(r, [WHITE, CREAM, PAPER, hex('#cfe0ea'), hex('#f0d0d0')]); m.quad([x, y, -0.346 + i * 0.0006], [x + w, y + 0.02, -0.346 + i * 0.0006], [x + w - 0.015, y + h, -0.346 + i * 0.0006], [x - 0.015, y + h - 0.02, -0.346 + i * 0.0006], c); for (let j = 0; j < 3; j++) m.box(x + 0.03, y + h * 0.7 - j * 0.055, -0.338, w * (0.8 - j * 0.15), 0.016, 0.002, INK); m.soft(x + w / 2, y + h - 0.02, -0.335, 0.018, 0.018, 0.018, some(r, [RED, BLUE, YELLOW]), mid) }
      m.box(-0.84, 0, -0.38, 1.68, 0.4, 0.46, of.wood); m.box(-0.88, 0.4, -0.4, 1.76, 0.05, 0.52, of.dark); for (let i = 0; i < 5; i++) card(m, -0.6 + i * 0.2, 0.45, -0.1 + (i % 2) * 0.05, FRAMES[i], i % 2 > 0)
    },
  },
  library: {
    still(m, of, r) { shelves(m, 2, of, [0.46, 0.86, 1.26, 1.66], 2.02, 0.4); for (const y of [0.05, 0.46, 0.86, 1.26, 1.66]) row(m, -0.84, y, -0.3, 1.66 - r() * 0.4, r, PACKS, 0.24, 0.26); m.box(-0.34, 2.09, -0.3, 0.68, 0.2, 0.04, of.metal); for (let i = 0; i < 2; i++) m.box(-0.26, 2.14 + i * 0.07, -0.258, 0.52 - i * 0.14, 0.03, 0.003, INK); m.tube([0.7, 2.09, -0.2], [0.7, 2.2, -0.2], 0.08, 0.08, 8, BONE) },
  },
}
