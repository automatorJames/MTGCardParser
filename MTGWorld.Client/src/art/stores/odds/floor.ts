import { hoop, part, puffs } from '../../towns/kit.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { cat, catHead, chair } from '../homely.ts'
import { candle, CREAM, disc, FRAMES, GOLD, INK, PACKS, some } from '../kit.ts'
import { BLUE, BONE, dragon, GREEN, mid, type Odd, PEWTER, picture, PINK, RED, SKIN, skull, stool, table, TAU, WHITE, YELLOW } from './kit.ts'

// Animals, somewhere to sit, old things, and what else stands about in the card shops.

const glass = (w: number, h: number, d: number, at: [number, number, number]) => part(at, m => m.box(-w / 2, 0, -d / 2, w, h, d, WHITE), () => {}, 0.2)
const felt = (m: Parameters<Odd['still']>[0], x: number, y: number, z: number, w: number, d: number, c: RGB) => { m.box(x - w / 2, y, z - d / 2, w, 0.015, d, c); m.box(x - w / 2 + 0.05, y + 0.004, z - d / 2 + 0.05, w - 0.1, 0.015, d - 0.1, lit(c, 1.15)) }

export const PETS: Record<string, Odd> = {
  fish: {
    still(m, of, r) {
      m.box(-0.8, 0, -0.36, 1.6, 0.62, 0.5, of.wood); for (const x of [-0.72, 0.04]) m.box(x, 0.08, 0.14, 0.68, 0.46, 0.012, lit(of.wood, 1.15)); m.box(-0.84, 0.62, -0.39, 1.68, 0.06, 0.58, of.dark)
      m.box(-0.74, 0.68, -0.34, 1.48, 0.1, 0.46, hex('#e0c890')); m.box(-0.76, 0.68, -0.36, 1.52, 0.72, 0.02, hex('#3f86a8')); for (let i = 0; i < 26; i++) m.soft(-0.68 + r() * 1.36, 0.79, -0.28 + r() * 0.36, 0.03, 0.022, 0.03, some(r, [WHITE, PINK, BLUE, YELLOW]), mid)
      // Its castle, and weeds.
      m.box(0.24, 0.78, -0.26, 0.3, 0.22, 0.2, PEWTER, 'brick'); for (const x of [0.2, 0.48]) { m.tube([x + 0.03, 0.78, -0.16], [x + 0.03, 1.08, -0.16], 0.06, 0.06, 8, PEWTER); m.tube([x + 0.03, 1.08, -0.16], [x + 0.03, 1.2, -0.16], 0.08, 0.001, 8, RED) } m.box(0.34, 0.78, -0.055, 0.1, 0.12, 0.006, INK)
      for (let i = 0; i < 6; i++) { const x = -0.62 + i * 0.09; m.tube([x, 0.78, -0.2 + (i % 2) * 0.1], [x + 0.03, 0.98 + r() * 0.2, -0.2 + (i % 2) * 0.1], 0.02, 0.005, 4, lit(GREEN, 0.9 + r() * 0.4)) } m.box(-0.8, 1.42, -0.38, 1.6, 0.06, 0.54, of.dark)
    },
    parts: () => [
      ...([[hex('#f08a3a'), 0.55, 0, 1.1], [hex('#f0d04a'), 0.42, 2.1, 0.96], [hex('#8ab8f0'), 0.33, 4, 1.24]] as [RGB, number, number, number][]).map(([c, pace, off, y]) => part([0, y, -0.02], m => { m.soft(0, 0, 0, 0.1, 0.065, 0.035, c, mid); m.tri([-0.08, 0, 0], [-0.17, 0.07, 0], [-0.17, -0.07, 0], lit(c, 0.85)); m.tri([-0.17, 0.07, 0], [-0.08, 0, 0], [-0.17, -0.07, 0], lit(c, 0.85)); for (const s of [-1, 1]) m.box(0.05, 0.01, s * 0.03 - 0.006, 0.022, 0.022, 0.012, INK) }, (o, t) => { const a = t * pace + off; o.position.x += Math.sin(a) * 0.55; o.position.y += Math.sin(t * 1.3 + off) * 0.05; o.position.z += Math.cos(a) * 0.08; o.rotation.y = Math.cos(a) > 0 ? 0 : Math.PI })),
      glass(1.5, 0.7, 0.46, [0, 0.7, -0.1]),
    ],
  },
  cat: {
    still(m, of) { m.box(-0.36, 0, -0.32, 0.72, 0.4, 0.6, of.wood); m.box(-0.4, 0.4, -0.35, 0.8, 0.05, 0.68, of.dark); m.soft(0, 0.47, 0, 0.38, 0.07, 0.3, of.cloth, mid); for (let i = 0; i < 4; i++) m.box(-0.3 + i * 0.15, 0.06, 0.28, 0.12, 0.26, 0.02, PACKS[(i * 2) % 7]) },
    parts: (_, r) => { const coat = Math.floor(r() * 5); return [part([0, 0.5, 0], m => cat(m, 0, 0, 0, 0.72, coat, 'lies', true, true), (o, t) => { const u = Math.sin(t * 1.7) * 0.5 + 0.5; o.scale.set(1, 1 + u * 0.09, 1) }), part([-0.19, 0.76, 0.07], m => catHead(m, 0, 0, 0, 0.78, coat, true), (o, t) => { o.position.y += Math.sin(t * 1.7 - 0.6) * 0.008; o.rotation.z = Math.sin(t * 0.21) > 0.96 ? Math.sin(t * 14) * 0.08 : 0.06 })] },
  },
  parrot: {
    still(m, of) { m.tube([0, 0, 0], [0, 0.06, 0], 0.28, 0.24, 12, of.dark); m.tube([0, 0.06, 0], [0, 1.2, 0], 0.035, 0.03, 6, of.wood); m.tube([-0.32, 1.2, 0], [0.32, 1.2, 0], 0.03, 0.03, 6, of.wood); hoop(m, 0, 1.5, -0.02, 0.36, 0.014, of.metal, false, 20); for (const s of [-1, 1]) m.tube([s * 0.28, 1.22, 0], [s * 0.28, 1.32, 0], 0.05, 0.065, 8, of.metal); for (const [x, z, c] of [[0.12, 0.2, GREEN], [-0.16, 0.14, YELLOW], [0.05, -0.2, RED]] as [number, number, RGB][]) m.box(x, 0.062, z, 0.1, 0.008, 0.035, c) },
    parts: () => { const c = GREEN; return [
      part([0, 1.23, 0], m => { m.soft(0, 0.18, 0, 0.12, 0.18, 0.12, c, mid); m.soft(0, 0.16, 0.07, 0.08, 0.13, 0.06, YELLOW, mid); m.tube([0, 0.08, -0.06], [0, -0.28, -0.14], 0.06, 0.02, 5, BLUE); for (const s of [-1, 1]) { m.soft(s * 0.115, 0.17, -0.02, 0.035, 0.15, 0.09, lit(c, 0.8), mid); m.soft(s * 0.05, 0.015, 0.03, 0.025, 0.03, 0.04, hex('#b0884a'), mid) } }, (o, t) => { o.rotation.z = Math.sin(t * 1.9) * 0.07 }),
      part([0, 1.6, 0.02], m => { m.soft(0, 0, 0, 0.105, 0.105, 0.11, RED, mid); m.tube([0, 0.01, 0.09], [0, -0.06, 0.18], 0.045, 0.008, 6, INK); for (const s of [-1, 1]) { disc(m, s * 0.052, 0.03, 0.105, 0.034, WHITE, undefined, 9); disc(m, s * 0.052, 0.03, 0.11, 0.016, INK, undefined, 7) } for (let i = 0; i < 3; i++) m.tube([0, 0.09, -0.02], [(i - 1) * 0.05, 0.2, -0.07], 0.018, 0.004, 4, YELLOW) }, (o, t) => { const talks = t % 9 < 1.4; o.rotation.y = Math.floor(t / 2.7) % 3 === 1 ? 0.7 : Math.floor(t / 2.7) % 3 === 2 ? -0.6 : 0; o.position.y += talks ? Math.abs(Math.sin(t * 9)) * 0.05 : 0; o.rotation.x = talks ? Math.sin(t * 9) * 0.2 : 0 }),
    ] },
  },
}

export const FLOORS: Record<string, Odd> = {
  sofa: {
    still(m, of, r) {
      const c = some(r, [of.cloth, hex('#8a4a3a'), hex('#5a6a4a'), hex('#a8783a')]), dark = lit(c, 0.75)
      for (const x of [-1.2, 1.14]) for (const z of [-0.5, 0.22]) m.box(x, 0, z, 0.08, 0.12, 0.08, of.dark); m.box(-1.28, 0.1, -0.62, 2.56, 0.26, 0.94, dark); m.box(-1.28, 0.36, -0.64, 2.56, 0.56, 0.22, c); m.soft(0, 0.92, -0.53, 1.24, 0.07, 0.12, lit(c, 1.12), mid)
      for (const s of [-1, 1]) { m.box(s * 1.18 - 0.12, 0.36, -0.6, 0.24, 0.26, 0.9, c); m.tube([s * 1.18, 0.64, -0.6], [s * 1.18, 0.64, 0.32], 0.13, 0.13, 10, lit(c, 1.1)) }
      for (let i = 0; i < 3; i++) m.soft(-0.7 + i * 0.7, 0.42, -0.04, 0.35, 0.1, 0.35, lit(c, i === 1 ? 1.02 : 1.16), mid); m.soft(-0.78, 0.66, -0.3, 0.2, 0.18, 0.09, YELLOW, mid); m.soft(0.76, 0.64, -0.3, 0.18, 0.18, 0.09, of.metal, mid); m.quad([0.42, 0.535, 0.1], [0.74, 0.535, 0.1], [0.74, 0.545, -0.2], [0.42, 0.545, -0.2], BLUE)
      for (let i = 0; i < 4; i++) m.box(-0.3 + i * 0.14, 0.5, 0.2 - (i % 2) * 0.03, 0.1, 0.05, 0.13, FRAMES[i + 1])
      m.box(-0.45, 0, 0.52, 0.9, 0.05, 0.36, of.dark); m.box(-0.5, 0.26, 0.48, 1.0, 0.05, 0.44, of.wood); for (const x of [-0.42, 0.34]) m.box(x, 0.05, 0.6, 0.08, 0.22, 0.2, of.wood); m.tube([0.3, 0.31, 0.7], [0.3, 0.42, 0.7], 0.06, 0.07, 9, WHITE); m.box(-0.3, 0.31, 0.58, 0.3, 0.05, 0.2, RED)
    },
  },
  reading: {
    still(m, of, r) {
      felt(m, 0, 0, 0.1, 1.8, 1.7, of.cloth); chair(m, some(r, [of.cloth, hex('#7a3f3a'), hex('#4a6a5a')]), CREAM)
      m.tube([-0.72, 0, -0.3], [-0.72, 0.04, -0.3], 0.17, 0.15, 10, of.dark); m.tube([-0.72, 0.04, -0.3], [-0.72, 1.35, -0.3], 0.022, 0.022, 5, of.metal); m.tube([-0.72, 1.3, -0.3], [-0.72, 1.6, -0.3], 0.24, 0.13, 12, hex('#ffe2a0'), 'glow')
      m.tube([0.72, 0, 0.1], [0.72, 0.44, 0.1], 0.05, 0.05, 6, of.dark); m.tube([0.72, 0.44, 0.1], [0.72, 0.49, 0.1], 0.23, 0.23, 14, of.wood); for (let i = 0; i < 4; i++) m.box(0.6, 0.49 + i * 0.05, 0.0 + (i % 2) * 0.02, 0.24, 0.045, 0.18, PACKS[(i * 3) % 7]); m.box(-0.14, 0.53, 0.12, 0.13, 0.02, 0.2, WHITE); m.box(0.01, 0.53, 0.12, 0.13, 0.02, 0.2, CREAM)
    },
  },
  stove: {
    still(m, of) {
      const I = hex('#3c3842'); m.box(-0.75, 0, -0.65, 1.5, 0.05, 1.2, hex('#8a7a70'), 'brick'); for (const s of [-1, 1]) for (const z of [-0.4, 0.14]) m.box(s * 0.3 - 0.03, 0.05, z, 0.06, 0.12, 0.06, I)
      m.tube([0, 0.16, -0.14], [0, 0.82, -0.14], 0.42, 0.38, 12, I); m.tube([0, 0.82, -0.14], [0, 0.88, -0.14], 0.44, 0.44, 12, lit(I, 1.3)); m.tube([0, 0.88, -0.14], [0, 2.4, -0.3], 0.1, 0.1, 8, lit(I, 1.15)); m.tube([0, 1.5, -0.2], [0, 1.56, -0.21], 0.13, 0.13, 8, of.metal)
      m.box(-0.2, 0.3, 0.2, 0.4, 0.34, 0.08, lit(I, 1.35)); m.box(-0.15, 0.35, 0.275, 0.3, 0.24, 0.01, hex('#ff9a3a'), 'glow'); for (let i = 0; i < 4; i++) m.box(-0.13 + i * 0.085, 0.35, 0.285, 0.02, 0.24, 0.01, I); m.box(0.2, 0.44, 0.26, 0.05, 0.05, 0.05, of.metal)
      // A line of socks, and one wet deck.
      for (const s of [-1, 1]) m.tube([s * 0.8, 0, -0.5], [s * 0.8, 1.32, -0.5], 0.025, 0.02, 5, of.wood); m.tube([-0.8, 1.3, -0.5], [0.8, 1.3, -0.5], 0.01, 0.01, 4, CREAM); for (let i = 0; i < 5; i++) if (i !== 2) { const x = -0.6 + i * 0.3, c = [RED, WHITE, WHITE, BLUE, YELLOW][i]; m.box(x - 0.05, 1.02, -0.5, 0.1, 0.27, 0.03, c); m.box(x - 0.05, 0.96, -0.5, 0.17, 0.08, 0.03, lit(c, 0.9)) }
      for (let i = 0; i < 3; i++) { m.tube([0.52, 0.06 + i * 0.1, 0.18 - (i % 2) * 0.1], [0.52, 0.06 + i * 0.1, 0.52 - (i % 2) * 0.1], 0.06, 0.06, 7, hex('#8a5a38')) }
    },
    parts: () => [part([0, 0.36, 0.27], m => m.tri([-0.07, 0, 0], [0.07, 0, 0], [0, 0.2, 0], hex('#fff0a0'), 'glow'), (o, t) => { o.scale.set(1 + Math.sin(t * 9) * 0.2, 1 + Math.sin(t * 13) * 0.25, 1); o.position.x += Math.sin(t * 7) * 0.03 }), ...puffs(3, [0, 0.9, -0.05], 0.6, 0.05, hex('#d8d0cc'), 3.6, 0.12)],
  },
  paint: {
    still(m, of, r) {
      table(m, 2.5, 0.95, 0.58, of.wood, of.dark); m.box(-0.8, 0.58, -0.2, 1.1, 0.012, 0.6, CREAM); for (let i = 0; i < 9; i++) disc(m, -0.7 + r() * 0.9, 0.593 + i * 0.0004, -0.1 + r() * 0.4, 0.03 + r() * 0.05, some(r, PACKS), undefined, 7, 0.03 + r() * 0.03)
      for (let i = 0; i < 10; i++) m.tube([0.42 + (i % 5) * 0.15, 0.58, -0.34 + Math.floor(i / 5) * 0.14], [0.42 + (i % 5) * 0.15, 0.68, -0.34 + Math.floor(i / 5) * 0.14], 0.05, 0.05, 7, [...PACKS, WHITE, INK, GOLD][i])
      m.tube([1.0, 0.58, 0.18], [1.0, 0.74, 0.18], 0.09, 0.1, 9, WHITE); m.tube([1.0, 0.72, 0.18], [1.0, 0.725, 0.18], 0.08, 0.08, 9, hex('#7a6a8a')); for (let i = 0; i < 3; i++) m.tube([1.0, 0.64, 0.18], [0.94 + i * 0.07, 1.0, 0.12], 0.01, 0.014, 4, hex('#c89058'))
      // The gray ones in their ranks, and the two that are done.
      for (let i = 0; i < 18; i++) { const x = -1.12 + (i % 9) * 0.12, z = -0.38 + Math.floor(i / 9) * 0.11; m.box(x - 0.035, 0.58, z - 0.035, 0.07, 0.02, 0.07, INK); m.box(x - 0.022, 0.6, z - 0.018, 0.044, 0.09, 0.036, PEWTER); m.soft(x, 0.71, z, 0.024, 0.026, 0.024, PEWTER, mid) }
      for (const [x, c] of [[-0.5, RED], [-0.18, BLUE]] as [number, RGB][]) { m.box(x - 0.07, 0.6, 0.06, 0.14, 0.03, 0.14, INK); m.box(x - 0.045, 0.63, 0.09, 0.09, 0.16, 0.07, c); m.soft(x, 0.83, 0.125, 0.045, 0.05, 0.045, PEWTER, mid); m.tube([x + 0.07, 0.63, 0.14], [x + 0.07, 0.95, 0.14], 0.01, 0.006, 4, GOLD) }
      m.tube([-1.1, 0.58, 0.28], [-1.1, 0.61, 0.28], 0.12, 0.1, 9, of.dark); m.tube([-1.1, 0.61, 0.28], [-1.0, 1.12, 0.05], 0.018, 0.018, 4, of.metal); m.tube([-1.0, 1.12, 0.05], [-0.78, 1.05, 0.12], 0.018, 0.018, 4, of.metal); m.tube([-0.78, 1.08, 0.12], [-0.74, 0.98, 0.13], 0.03, 0.11, 9, of.cloth); m.box(-0.79, 0.965, 0.09, 0.09, 0.012, 0.09, hex('#fff0c0'), 'glow'); stool(m, -0.4, 0.78, of.cloth); stool(m, 0.6, 0.8, of.metal)
    },
  },
  castle: {
    still(m, of) {
      const S = hex('#b4b0a8'); table(m, 1.8, 1.6, 0.5, of.wood, of.dark); m.box(-0.8, 0.5, -0.7, 1.6, 0.05, 1.4, GREEN); m.box(-0.66, 0.552, -0.58, 1.32, 0.006, 1.16, hex('#4aa0c8')); m.box(-0.48, 0.55, -0.42, 0.96, 0.07, 0.84, lit(GREEN, 1.15))
      for (const [x, z, w, d] of [[-0.4, -0.34, 0.8, 0.08], [-0.4, 0.26, 0.28, 0.08], [0.12, 0.26, 0.28, 0.08], [-0.4, -0.34, 0.08, 0.66], [0.32, -0.34, 0.08, 0.66]]) { m.box(x, 0.62, z, w, 0.26, d, S, 'brick'); }
      for (const x of [-0.36, 0.36]) for (const z of [-0.3, 0.3]) { m.tube([x, 0.6, z], [x, 1.02, z], 0.09, 0.09, 9, S); m.tube([x, 1.02, z], [x, 1.22, z], 0.115, 0.001, 9, of.cloth) } m.box(-0.14, 0.62, -0.2, 0.28, 0.6, 0.26, lit(S, 1.05), 'brick'); m.spire(-0.17, 1.22, -0.23, 0.34, 0.32, 0.24, of.cloth); m.tube([0, 1.44, -0.07], [0, 1.68, -0.07], 0.008, 0.008, 4, INK)
      for (const [x, z] of [[-0.72, 0.6], [0.7, -0.62], [0.72, 0.5], [-0.7, -0.4]]) { m.tube([x, 0.55, z], [x, 0.63, z], 0.015, 0.015, 4, hex('#7a5638')); m.soft(x, 0.7, z, 0.07, 0.09, 0.07, lit(GREEN, 0.75), mid) }
      m.box(-0.13, 0.62, 0.335, 0.26, 0.2, 0.01, INK)
    },
    parts: of => [
      part([0, 0.6, 0.36], m => m.box(-0.12, 0, 0, 0.24, 0.02, 0.24, of.wood), (o, t) => { const u = (t % 8) / 8; o.rotation.x = -Math.PI / 2 * (u < 0.4 ? 0 : u < 0.5 ? (u - 0.4) * 10 : u < 0.9 ? 1 : (1 - u) * 10) }),
      part([0, 1.62, -0.07], m => { m.tri([0, 0.05, 0], [0.18, 0, 0], [0, -0.05, 0], RED); m.tri([0.18, 0, 0], [0, 0.05, 0], [0, -0.05, 0], RED) }, (o, t) => { o.rotation.y = Math.sin(t * 1.8) * 0.4 }),
      part([0, 0.575, 0], m => { m.soft(0, 0, 0, 0.05, 0.03, 0.035, INK, mid); m.soft(0.05, 0, 0, 0.022, 0.02, 0.022, RED, mid) }, (o, t) => { const a = t * 0.35, c = Math.cos(a), s = Math.sin(a), k = 1 / Math.max(Math.abs(c), Math.abs(s)); o.position.x += c * k * 0.57; o.position.z += s * k * 0.5; o.rotation.y = -a - Math.PI / 2 }),
    ],
  },
  feature: {
    still(m, of, r) {
      m.box(-1.32, 0, -0.82, 2.64, 0.08, 1.64, of.dark); m.box(-1.26, 0.08, -0.76, 2.52, 0.02, 1.52, of.cloth); const o = 0.1
      m.box(-0.7, o, -0.3, 0.12, 0.5, 0.6, of.wood); m.box(0.58, o, -0.3, 0.12, 0.5, 0.6, of.wood); m.box(-0.82, 0.6, -0.42, 1.64, 0.08, 0.84, of.wood); felt(m, 0, 0.68, 0, 1.44, 0.68, lit(of.cloth, 0.8))
      for (const s of [-1, 1]) { stool(m, s * 1.06, 0, of.metal, 0.16); for (let i = 0; i < 4; i++) m.box(s * 0.45 - 0.05, 0.7, -0.26 + i * 0.13, 0.13, 0.008, 0.1, some(r, FRAMES)); m.box(s * 0.62 - 0.05, 0.7, 0.12, 0.1, 0.08, 0.14, s < 0 ? RED : BLUE) } m.box(-0.06, 0.69, -0.06, 0.12, 0.05, 0.12, YELLOW)
      const posts: [number, number][] = [[-1.22, -0.72], [1.22, -0.72], [1.22, 0.72], [0.45, 0.72], [-0.45, 0.72], [-1.22, 0.72]]; for (const [x, z] of posts) { m.tube([x, o, z], [x, 0.72, z], 0.03, 0.025, 6, GOLD); m.soft(x, 0.75, z, 0.045, 0.045, 0.045, GOLD, mid) }
      for (let i = 0; i < 6; i++) { if (i === 3) continue; const [a, b] = [posts[i], posts[(i + 1) % 6]]; for (let j = 0; j < 5; j++) { const at = (u: number): [number, number, number] => [a[0] + (b[0] - a[0]) * u, 0.64 - Math.sin(u * Math.PI) * 0.14, a[1] + (b[1] - a[1]) * u]; m.tube(at(j / 5), at((j + 1) / 5), 0.022, 0.022, 5, RED) } }
    },
  },
  mimic: {
    still(m, of) {
      const W = hex('#8a5432'); m.box(-0.62, 0, -0.34, 1.24, 0.42, 0.68, W); for (const x of [-0.62, -0.05, 0.52]) m.box(x, 0, -0.36, 0.1, 0.43, 0.72, of.metal); m.box(-0.56, 0.38, -0.28, 1.12, 0.05, 0.56, hex('#7a2430')); for (let i = 0; i < 8; i++) m.tri([-0.55 + i * 0.14, 0.42, 0.3], [-0.43 + i * 0.14, 0.42, 0.3], [-0.49 + i * 0.14, 0.57, 0.3], WHITE)
      m.quad([-0.14, 0.4, 0.3], [0.14, 0.4, 0.3], [0.14, 0.44, 0], [-0.14, 0.44, 0], PINK); m.quad([-0.12, 0.12, 0.4], [0.12, 0.12, 0.4], [0.14, 0.4, 0.36], [-0.14, 0.4, 0.36], PINK); for (const s of [-1, 1]) m.soft(s * 0.44, 0.03, 0.38, 0.13, 0.05, 0.1, SKIN, mid)
    },
    parts: of => [part([0, 0.44, -0.3], m => { const W = hex('#8a5432'); m.box(-0.62, 0.02, 0, 1.24, 0.12, 0.64, W); m.box(-0.58, 0.14, 0.06, 1.16, 0.09, 0.52, lit(W, 1.1)); for (const x of [-0.62, -0.05, 0.52]) m.box(x, 0.02, -0.01, 0.1, 0.22, 0.67, of.metal); for (let i = 0; i < 7; i++) m.tri([-0.36 + i * 0.14, 0.02, 0.62], [-0.48 + i * 0.14, 0.02, 0.62], [-0.42 + i * 0.14, -0.13, 0.62], WHITE); for (const s of [-1, 1]) { m.soft(s * 0.28, 0.25, 0.56, 0.12, 0.12, 0.09, WHITE, mid); m.soft(s * 0.28 + 0.02, 0.25, 0.63, 0.05, 0.06, 0.03, INK, mid) } }, (o, t) => { const u = t % 7; o.rotation.x = -(0.16 + (u < 1.2 ? Math.sin((u / 1.2) * Math.PI) * 0.55 : Math.sin(t * 1.4) * 0.03)) })],
  },
}

const VELVET = hex('#6a2f4a')
export const MUSEUM: Record<string, Odd> = {
  case: {
    still(m, of, r) {
      for (const x of [-1.25, 1.17]) for (const z of [-0.34, 0.28]) m.box(x, 0, z, 0.08, 0.6, 0.08, of.dark); m.box(-1.36, 0.56, -0.42, 2.72, 0.14, 0.84, of.wood); m.quad([-1.28, 0.71, 0.36], [1.28, 0.71, 0.36], [1.28, 0.86, -0.36], [-1.28, 0.86, -0.36], VELVET); m.box(-1.36, 0.7, -0.44, 2.72, 0.24, 0.06, of.wood)
      for (let i = 0; i < 6; i++) { const x = -1.05 + i * 0.42, c = lit(some(r, FRAMES), 0.85); m.quad([x - 0.13, 0.752, 0.18], [x + 0.13, 0.752, 0.18], [x + 0.13, 0.832, -0.2], [x - 0.13, 0.832, -0.2], INK); m.quad([x - 0.115, 0.76, 0.16], [x + 0.115, 0.76, 0.16], [x + 0.115, 0.836, -0.18], [x - 0.115, 0.836, -0.18], c); m.quad([x - 0.09, 0.8, 0.0], [x + 0.09, 0.8, 0.0], [x + 0.09, 0.838, -0.15], [x - 0.09, 0.838, -0.15], mix(c, CREAM, 0.6)); m.box(x - 0.08, 0.72, 0.3, 0.16, 0.012, 0.06, GOLD) }
      disc(m, -0.2, 0.84, 0.05, 0.001, INK); for (let i = 0; i < 2; i++) m.quad([-1.0 + i * 1.3, 0.79, 0.33], [-0.9 + i * 1.3, 0.79, 0.33], [-0.5 + i * 1.3, 0.93, -0.33], [-0.6 + i * 1.3, 0.93, -0.33], hex('#dfeef4'))
      for (const s of [-1, 1]) { m.tube([s * 1.32, 0.94, -0.4], [s * 1.32, 1.35, -0.4], 0.02, 0.02, 5, of.metal); m.soft(s * 1.32, 1.4, -0.36, 0.09, 0.07, 0.09, hex('#ffe9b0'), mid) }
    },
  },
  first: {
    still(m, of) { m.box(-0.3, 0, -0.3, 0.6, 0.1, 0.6, of.dark); m.box(-0.23, 0.1, -0.23, 0.46, 0.7, 0.46, hex('#d8d2c4')); m.box(-0.29, 0.8, -0.29, 0.58, 0.07, 0.58, of.metal); m.soft(0, 0.9, 0, 0.2, 0.06, 0.2, VELVET, mid); m.box(-0.14, 0.4, 0.231, 0.28, 0.16, 0.01, GOLD); for (let i = 0; i < 2; i++) m.box(-0.1, 0.44 + i * 0.05, 0.242, 0.2 - i * 0.06, 0.018, 0.004, INK) },
    parts: () => [part([0, 1.1, 0], m => { m.box(-0.12, -0.12, -0.12, 0.24, 0.24, 0.24, hex('#a8a094')); for (const s of [-1, 1]) for (const [x, y] of [[-0.05, 0.05], [0.05, -0.05]]) { m.box(x - 0.022, y - 0.022, s * 0.121 - 0.004, 0.044, 0.044, 0.008, INK); m.box(s * 0.121 - 0.004, y - 0.022, x - 0.022, 0.008, 0.044, 0.044, INK) } }, (o, t) => { o.rotation.y = t * 0.5; o.position.y += Math.sin(t * 1.1) * 0.025 }), part([0, 0.88, 0], m => m.box(-0.25, 0, -0.25, 0.5, 0.5, 0.5, WHITE), () => {}, 0.18)],
  },
  gallery: { still(m, of, r) { const n = Math.floor(r() * 5); for (let i = 0; i < 3; i++) picture(m, -0.93 + i * 0.93, 0.95 + (i % 2) * 0.12, -0.4, 0.68, 0.95, n + i * 2, i % 2 ? GOLD : of.metal); m.box(-1.3, 0, -0.3, 2.6, 0.3, 0.4, of.dark); m.box(-1.36, 0.3, -0.34, 2.72, 0.07, 0.48, of.cloth); for (const x of [-1.38, 1.3]) { m.tube([x + 0.04, 0, 0.2], [x + 0.04, 0.66, 0.2], 0.025, 0.02, 6, GOLD) } m.tube([-1.34, 0.62, 0.2], [0, 0.5, 0.2], 0.018, 0.018, 5, RED); m.tube([0, 0.5, 0.2], [1.34, 0.62, 0.2], 0.018, 0.018, 5, RED) } },
  armor: {
    still(m, of, r) {
      const S = hex('#a8b0bc'), z = -0.12; m.box(-0.5, 0, -0.38, 1, 0.12, 0.56, of.dark); m.box(-0.44, 0.12, -0.34, 0.88, 0.04, 0.48, of.cloth)
      for (const s of [-1, 1]) { m.soft(s * 0.14, 0.2, z + 0.06, 0.1, 0.06, 0.16, S, mid); m.tube([s * 0.14, 0.2, z], [s * 0.15, 0.62, z], 0.075, 0.09, 8, S); m.soft(s * 0.15, 0.62, z + 0.03, 0.1, 0.08, 0.1, lit(S, 1.15), mid); m.tube([s * 0.15, 0.62, z], [s * 0.12, 0.98, z], 0.1, 0.12, 8, S); m.soft(s * 0.33, 1.44, z, 0.15, 0.12, 0.14, lit(S, 1.12), mid); m.tube([s * 0.36, 1.4, z], [s * 0.4, 1.12, z + 0.06], 0.075, 0.065, 7, S); m.tube([s * 0.4, 1.12, z + 0.06], [s * 0.16, 1.14, z + 0.32], 0.07, 0.06, 7, S); m.soft(s * 0.14, 1.15, z + 0.34, 0.07, 0.07, 0.07, lit(S, 0.85), mid) }
      m.tube([0, 0.94, z], [0, 1.16, z], 0.22, 0.19, 10, lit(S, 0.85)); m.tube([0, 1.16, z], [0, 1.5, z], 0.2, 0.27, 10, S); m.box(-0.2, 0.96, z + 0.17, 0.4, 0.07, 0.05, GOLD); m.soft(0, 1.72, z, 0.16, 0.19, 0.17, lit(S, 1.05), mid); m.box(-0.12, 1.73, z + 0.14, 0.24, 0.035, 0.04, INK); for (let i = 0; i < 3; i++) m.box(-0.06 + i * 0.05, 1.62, z + 0.158, 0.02, 0.05, 0.01, INK); for (let i = 0; i < 5; i++) m.soft(0, 1.92 + i * 0.05, z - i * 0.05, 0.045, 0.06, 0.07, RED, mid)
      for (let i = 0; i < 7; i++) { const a = (i - 3) * 0.16; m.quad([Math.sin(a) * 0.05 - 0.045, 1.18, z + 0.42 + i * 0.004], [Math.sin(a) * 0.05 + 0.045, 1.18, z + 0.42 + i * 0.004], [Math.sin(a) * 0.3 + 0.05, 1.18 + Math.cos(a) * 0.22, z + 0.4 + i * 0.004], [Math.sin(a) * 0.3 - 0.05, 1.18 + Math.cos(a) * 0.22, z + 0.4 + i * 0.004], lit(some(r, FRAMES), 0.95)) }
    },
  },
  bones: {
    still(m, of) {
      m.box(-1.38, 0, -0.36, 2.76, 0.16, 0.72, of.dark); m.box(-1.32, 0.16, -0.3, 2.64, 0.03, 0.6, hex('#c8b48a')); const spine: [number, number, number][] = [[-1.2, 0.3, 0], [-0.85, 0.5, 0], [-0.4, 0.78, 0], [0.05, 0.88, 0], [0.42, 0.95, 0], [0.7, 1.25, 0], [0.9, 1.48, 0]]
      for (let i = 1; i < spine.length; i++) { m.tube(spine[i - 1], spine[i], 0.035, 0.035, 6, BONE); m.soft(...spine[i], 0.06, 0.06, 0.06, BONE, mid) } for (let i = 0; i < 6; i++) { const x = -0.42 + i * 0.16, y = 0.82 + i * 0.02; for (const s of [-1, 1]) { m.tube([x, y, 0], [x, y - 0.1, s * 0.2], 0.022, 0.02, 5, BONE); m.tube([x, y - 0.1, s * 0.2], [x + 0.03, y - (i === 4 && s > 0 ? -0.1 : 0.36), s * 0.12], 0.02, 0.012, 5, BONE) } }
      for (const x of [-0.42, 0.36]) for (const s of [-1, 1]) { m.tube([x, 0.76, s * 0.05], [x + 0.08, 0.48, s * 0.17], 0.03, 0.025, 5, BONE); m.tube([x + 0.08, 0.48, s * 0.17], [x, 0.2, s * 0.17], 0.025, 0.02, 5, BONE) }
      m.soft(1.02, 1.52, 0, 0.17, 0.1, 0.1, BONE, mid); m.tube([1.1, 1.5, 0], [1.3, 1.45, 0], 0.075, 0.04, 6, BONE); m.tube([1.04, 1.42, 0], [1.26, 1.36, 0], 0.03, 0.02, 5, BONE); for (const s of [-1, 1]) { m.soft(1.04, 1.55, s * 0.085, 0.035, 0.035, 0.02, INK, mid); m.tube([0.92, 1.58, s * 0.05], [0.76, 1.74, s * 0.08], 0.022, 0.005, 5, BONE); m.tube([0.1, 0.9, s * 0.04], [-0.25, 1.5, s * 0.22], 0.025, 0.015, 5, BONE); for (let i = 0; i < 3; i++) m.tube([-0.25, 1.5, s * 0.22], [-0.7 + i * 0.12, 1.25 - i * 0.22, s * 0.28], 0.014, 0.006, 4, BONE) }
      m.tube([0.05, 0.16, 0], [0.05, 0.86, 0], 0.014, 0.014, 4, of.metal); m.box(-0.3, 0.04, 0.361, 0.6, 0.1, 0.01, GOLD)
    },
  },
}

const GRIB = [hex('#f0c040'), hex('#e8703a'), hex('#5ab0e0'), hex('#8fd05a'), hex('#c87ad8')]
/** What the children play at. They stand to the west and east of it. */
export const GAMES: Record<string, Odd> = {
  gribblies: {
    still(m, of, r) {
      table(m, 1.7, 0.9, 0.44, of.wood, of.dark); felt(m, 0, 0.44, 0, 1.4, 0.7, hex('#4a9ac0')); disc(m, 0, 0.47, 0, 0.14, WHITE, undefined, 16, 0.14); disc(m, 0, 0.472, 0, 0.06, RED, undefined, 12, 0.06)
      for (const s of [-1, 1]) for (let i = 0; i < 4; i++) { const x = s * (0.3 + (i % 2) * 0.2), z = -0.2 + Math.floor(i / 2) * 0.32 + (i % 2) * 0.05; m.box(x - 0.07, 0.46, z - 0.09, 0.14, 0.008, 0.18, YELLOW); m.box(x - 0.05, 0.468, z - 0.06, 0.1, 0.005, 0.07, some(r, GRIB)) } m.box(-0.84, 0, -0.34, 0.12, 0.05, 0.2, RED); m.box(0.6, 0.44, -0.4, 0.2, 0.14, 0.14, GRIB[2])
    },
    // Burpo himself, as a toy that is wound up.
    parts: () => [part([0.02, 0.5, -0.24], m => { m.soft(0, 0.11, 0, 0.12, 0.11, 0.11, GRIB[3], mid); m.soft(0, 0.09, 0.07, 0.08, 0.07, 0.05, CREAM, mid); for (const s of [-1, 1]) { m.soft(s * 0.05, 0.17, 0.09, 0.028, 0.034, 0.015, INK, mid); m.tube([s * 0.05, 0.2, 0], [s * 0.09, 0.3, 0], 0.03, 0.008, 5, GRIB[1]); m.soft(s * 0.07, 0.0, 0.03, 0.05, 0.025, 0.06, GRIB[1], mid) } }, (o, t) => { o.position.y += Math.abs(Math.sin(t * 5)) * 0.06; o.rotation.y = Math.sin(t * 0.8) * 0.8 })],
  },
  skulls: {
    still(m, of, r) {
      table(m, 2.8, 1.0, 0.46, of.wood, of.dark); m.box(-1.3, 0.46, -0.42, 2.6, 0.02, 0.84, hex('#6a6a58')); for (let i = 0; i < 12; i++) disc(m, -1.2 + r() * 2.4, 0.482 + i * 0.0004, -0.35 + r() * 0.7, 0.05 + r() * 0.1, hex('#5a5a48'), undefined, 8, 0.05)
      // Ruins, the Skull Heap, the Skull Tank, and two armies.
      for (const [x, z, h] of [[-0.3, -0.24, 0.26], [-0.12, -0.24, 0.14], [0.5, 0.2, 0.2]]) m.box(x, 0.48, z, 0.16, h, 0.06, hex('#8a8478'), 'brick'); for (let i = 0; i < 7; i++) skull(m, -0.02 + (i % 3) * 0.12 - (i > 5 ? -0.12 : 0), 0.48 + (i > 5 ? 0.14 : i > 2 ? 0.07 : 0), 0.14 - (i > 2 ? 0.08 : 0), 0.12)
      for (const [s, c] of [[-1, RED], [1, BLUE]] as [number, RGB][]) for (let i = 0; i < 9; i++) { const x = s * (0.78 + (i % 3) * 0.17), z = -0.28 + Math.floor(i / 3) * 0.26; m.box(x - 0.04, 0.48, z - 0.04, 0.08, 0.015, 0.08, INK); m.box(x - 0.03, 0.495, z - 0.02, 0.06, 0.09, 0.04, c); skull(m, x, 0.58, z, 0.075) }
      m.box(0.24, 0.5, -0.3, 0.3, 0.1, 0.2, hex('#4a4a50')); skull(m, 0.39, 0.6, -0.22, 0.2); m.tube([0.24, 0.66, -0.2], [0.08, 0.68, -0.18], 0.02, 0.02, 5, INK); m.box(-0.62, 0.482, 0.33, 0.95, 0.008, 0.05, YELLOW); for (let i = 0; i < 12; i++) m.box(-0.6 + i * 0.08, 0.491, 0.33, 0.01, 0.003, 0.03, INK)
    },
  },
  dungeon: {
    still(m, of, r) {
      m.tube([0, 0, 0], [0, 0.38, 0], 0.3, 0.2, 9, of.dark); m.tube([0, 0.38, 0], [0, 0.46, 0], 0.95, 0.95, 20, of.wood); const P = hex('#e8dcb8'); m.box(-0.5, 0.462, -0.25, 1.0, 0.008, 0.72, P); for (let i = 0; i < 6; i++) { m.box(-0.5 + i * 0.18, 0.47, -0.25, 0.008, 0.002, 0.72, hex('#b8a888')); if (i < 5) m.box(-0.5, 0.47, -0.2 + i * 0.15, 1, 0.002, 0.008, hex('#b8a888')) } for (const [x, z, w, d] of [[-0.4, -0.15, 0.36, 0.3], [0.1, 0.05, 0.32, 0.36], [-0.08, 0.02, 0.2, 0.08]]) m.box(x, 0.472, z, w, 0.004, d, hex('#7a9ab0'))
      // The folded screen, on the north side.
      for (const [a, b] of [[[-0.42, -0.45], [-0.16, -0.56]], [[-0.16, -0.56], [0.16, -0.56]], [[0.16, -0.56], [0.42, -0.45]]]) { m.quad([a[0], 0.46, a[1]], [b[0], 0.46, b[1]], [b[0], 0.76, b[1]], [a[0], 0.76, a[1]], VELVET); m.quad([b[0], 0.46, b[1]], [a[0], 0.46, a[1]], [a[0], 0.76, a[1]], [b[0], 0.76, b[1]], CREAM) } dragon(m, 0, 0.5, -0.54, 0.24, GOLD)
      for (const [x, z, c] of [[-0.25, 0, RED], [0.2, 0.2, GREEN], [0.3, 0.08, PEWTER]] as [number, number, RGB][]) { m.box(x - 0.03, 0.474, z - 0.03, 0.06, 0.012, 0.06, INK); m.tube([x, 0.48, z], [x, 0.6, z], 0.03, 0.015, 6, c); m.soft(x, 0.62, z, 0.026, 0.028, 0.026, hex('#f0c8a0'), mid) }
      for (let i = 0; i < 6; i++) m.soft(-0.7 + r() * 0.2 + (i % 2) * 1.2, 0.485, -0.1 + r() * 0.4, 0.032, 0.032, 0.032, some(r, PACKS), mid, 0.25); m.tube([0.7, 0.46, -0.2], [0.7, 0.56, -0.2], 0.05, 0.06, 8, of.cloth); m.box(-0.8, 0.46, 0.18, 0.2, 0.01, 0.26, WHITE); m.box(0.55, 0.46, 0.35, 0.2, 0.01, 0.24, WHITE); candle(m, 0.02, 0.46, 0.62, 0.12); stool(m, 0.55, 1.05, of.metal); stool(m, -0.55, 1.05, of.cloth)
    },
  },
  tops: {
    still(m, of) { m.tube([0, 0, 0], [0, 0.34, 0], 0.62, 0.74, 18, of.wood); for (const y of [0.06, 0.24]) m.tube([0, y, 0], [0, y + 0.05, 0], 0.68 + y * 0.15, 0.7 + y * 0.15, 18, of.metal); m.tube([0, 0.3, 0], [0, 0.31, 0], 0.68, 0.68, 18, hex('#8ab8c0')); for (const [k, c] of [[0.6, WHITE], [0.52, hex('#8ab8c0')], [0.2, RED]] as [number, RGB][]) disc(m, 0, 0.312 + (0.7 - k) * 0.004, 0, k, c, undefined, 20, k); m.tube([0.3, 0.32, -0.3], [0.32, 0.4, -0.3], 0.02, 0.08, 8, PEWTER); m.box(-0.95, 0, 0.32, 0.2, 0.12, 0.16, YELLOW) },
    parts: () => ([[RED, 0, 1], [BLUE, Math.PI, 1], [YELLOW, 1.6, -0.6]] as [RGB, number, number][]).map(([c, off, way]) => part([0, 0.32, 0], m => { m.tube([0, 0, 0], [0, 0.09, 0], 0.005, 0.1, 9, c); m.tube([0, 0.09, 0], [0, 0.12, 0], 0.105, 0.07, 9, lit(c, 1.3)); m.tube([0, 0.12, 0], [0, 0.18, 0], 0.015, 0.012, 5, INK); m.box(-0.1, 0.085, -0.012, 0.2, 0.02, 0.024, WHITE) }, (o, t) => { const a = t * 1.5 * way + off, k = 0.18 + Math.abs(Math.sin(t * 1.1 + off * 0.5)) * 0.26; o.position.x += Math.cos(a) * k; o.position.z += Math.sin(a) * k; o.rotation.y = t * 21 * way; o.rotation.z = Math.sin(t * 6 + off) * 0.12 })),
  },
  glimmies: {
    still(m, of, r) {
      felt(m, 0, 0, 0, 1.9, 1.2, of.cloth); m.box(-0.5, 0.02, -0.3, 0.48, 0.05, 0.6, WHITE); m.box(0.02, 0.02, -0.3, 0.48, 0.05, 0.6, CREAM); for (let i = 0; i < 24; i++) { const x = -0.43 + (i % 3) * 0.14 + (i >= 12 ? 0.52 : 0), z = -0.24 + Math.floor((i % 12) / 3) * 0.14; m.box(x, 0.07, z, 0.1, 0.004, 0.11, r() < 0.55 ? some(r, GRIB) : hex('#d8d0c0')) }
      for (let i = 0; i < 26; i++) { const x = (r() < 0.5 ? -1 : 1) * (0.58 + r() * 0.3), z = -0.5 + r() * 1.0; m.box(x, 0.03 + i * 0.002, z, 0.09, 0.005, 0.1, some(r, GRIB)); if (r() < 0.5) m.box(x + 0.02, 0.036 + i * 0.002, z + 0.02, 0.05, 0.003, 0.05, WHITE) } for (const [x, n] of [[-0.75, 5], [0.72, 7]]) for (let i = 0; i < n; i++) m.box(x, 0.04 + i * 0.03, -0.42, 0.14, 0.026, 0.16, hex('#c88ad0'))
      m.box(-0.12, 0.02, 0.36, 0.22, 0.16, 0.12, YELLOW)
    },
    // One of them shines.
    parts: () => [part([0.32, 0.09, 0.22], m => { for (let i = 0; i < 4; i++) { const a = (i / 4) * TAU; m.tri([Math.cos(a) * 0.1, 0.03, Math.sin(a) * 0.1], [Math.cos(a + 2.7) * 0.025, 0.03, Math.sin(a + 2.7) * 0.025], [Math.cos(a - 2.7) * 0.025, 0.03, Math.sin(a - 2.7) * 0.025], hex('#fff6c0'), 'glow') } }, (o, t) => { o.scale.setScalar(Math.max(0.01, Math.sin(t * 2.2)) * 1.2); o.rotation.y = t })],
  },
  bricks: {
    still(m, of, r) {
      table(m, 1.8, 1.0, 0.44, of.wood, of.dark); m.box(-0.82, 0.44, -0.46, 1.64, 0.02, 0.92, hex('#4a90b8')); const LAND = [hex('#8fbe4a'), hex('#d8b04a'), hex('#5a8a4a'), hex('#b8b0a8'), hex('#c8703a')]
      for (let j = -1; j < 2; j++) for (let i = -2; i < 3; i++) { if (j && i === 2) continue; const x = i * 0.2 + (j ? 0.1 : 0), z = j * 0.2; m.tube([x, 0.46, z], [x, 0.49, z], 0.115, 0.115, 6, some(r, LAND), undefined, Math.PI / 6) }
      for (let i = 0; i < 9; i++) m.box(-0.45 + r() * 0.9, 0.49, -0.24 + r() * 0.48, 0.12, 0.03, 0.025, r() < 0.5 ? RED : BLUE); for (const [x, z, c] of [[-0.3, 0.1, RED], [0.1, -0.1, BLUE], [0.32, 0.12, RED]] as [number, number, RGB][]) { m.box(x, 0.49, z, 0.07, 0.06, 0.07, c); m.spire(x - 0.01, 0.55, z - 0.01, 0.09, 0.09, 0.05, c) }
      for (let i = 0; i < 12; i++) { const x = (i % 2 ? 1 : -1) * (0.62 + r() * 0.12), z = -0.35 + (Math.floor(i / 2) / 5) * 0.7; m.soft(x, 0.5, z, 0.045, 0.032, 0.03, WHITE, mid); m.soft(x + 0.045, 0.51, z, 0.018, 0.018, 0.016, INK, mid) } m.box(0.5, 0.46, 0.34, 0.1, 0.05, 0.05, hex('#c8583a'))
    },
  },
}
