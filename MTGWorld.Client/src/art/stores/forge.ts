import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { arch, card, CREAM, disc, FRAMES, game, GOLD, INK, letters, long, PACKS, row, some, tiles, type V3 } from './kit.ts'

// The store of the red lands: a smithy that also sells cards, or the other way about. Everything in it is iron, brick or on fire.

const BRICK = hex('#94604c'), SOOT = hex('#4a3438'), STEEL = hex('#7c7c88'), IRON = hex('#4c4a54'), TIMBER = hex('#6a4432'), LAVA = hex('#ff8a2a'), CORE = hex('#ffd860')
/** The hangings, and what is painted on them. */
const FLAG: [RGB, RGB][] = [['#c8391f', '#ffc45a'], ['#2f3a4a', '#ff7a3a'], ['#d8842a', '#3a2024'], ['#7a2438', '#f0d8a0'], ['#4a5a3a', '#ff9a4a']].map(([a, b]) => [hex(a), hex(b)])
const flag = (seed: number) => FLAG[seed % FLAG.length]
/** Whether the lava runs through the middle of it. */
export const channeled = (seed: number): boolean => seed % 2 === 1

export const forgeManner = (seed: number): Manner => {
  const [c, ink] = flag(seed), wall = mix(BRICK, c, 0.1), run = channeled(seed)
  return {
    wall, cap: IRON, stone: lit(SOOT, 1.35), lamp: hex('#ffb050'), mat: [IRON, STEEL], step: lit(STEEL, 0.8), runner: c, skin: 'brick', top: 2.9, low: 0.5, thick: 0.32, ground: { seed: 6, plants: false },
    floor(m, { w, h, counter }) {
      const r = rng(seed + 51 + w)
      tiles(m, w, h, 0.92, (i, j, r) => (r() < 0.12 ? lit(STEEL, 0.8) : lit(mix(hex('#6a5c5c'), hex('#7e6a64'), r()), (i + j) % 2 ? 0.92 : 1.04)), 0.045)
      if (!counter || !run) return
      // The channel: hewn edges, and rock in it for the lava to go round. The lava itself moves, and is laid in by the room.
      m.box(1, -0.03, 5.98, w - 2, 0.034, 1.04, INK)
      for (const z of [5.84, 7.0]) for (let x = 1; x < w - 1; x += 0.52) m.box(x, 0, z, 0.49, 0.1 + r() * 0.07, 0.17, lit(SOOT, 1.1 + r() * 0.4), 'brick')
      for (const x of [4, 10]) { m.box(x - 0.03, 0.06, 5.78, 1.06, 0.07, 1.46, IRON); for (let i = 0; i < 7; i++) m.box(x, 0.13, 5.82 + i * 0.2, 1, 0.015, 0.1, STEEL); for (const s of [0, 1]) { for (const z of [5.8, 7.16]) m.box(x + s * 1.02 - 0.05, 0.06, z, 0.06, 0.62, 0.06, IRON); m.tube([x + s * 1.02 - 0.02, 0.62, 5.83], [x + s * 1.02 - 0.02, 0.62, 7.19], 0.022, 0.022, 4, STEEL) } }
    },
    back(m, { w, top, counter, open }) {
      const mid = Math.floor(w / 2) + 0.5, peak = open ? 3.9 : top
      m.box(0, 0, 0.68, w, top, 0.32, wall, 'brick'); m.box(1, 0, 1, w - 2, 0.42, 0.08, lit(SOOT, 1.1), 'brick')
      // Buttresses of black iron, riveted, with a girder along the top.
      for (const x of [1, w * 0.27, w * 0.73, w - 1]) { m.box(x - 0.16, 0, 0.98, 0.32, top, 0.16, IRON); for (let i = 0; i < 7; i++) for (const s of [-1, 1]) m.box(x + s * 0.1 - 0.025, 0.2 + i * 0.4, 1.14, 0.05, 0.05, 0.02, STEEL) }
      m.box(0.7, top, 0.62, w - 1.4, 0.2, 0.5, IRON); for (let x = 0.9; x < w - 0.9; x += 0.4) m.box(x, top + 0.07, 1.12, 0.06, 0.06, 0.02, STEEL)
      if (!counter) { // Flags on it, and nothing hot.
        for (const x of w > 11 ? [w * 0.4, w * 0.6] : [w / 2]) { m.box(x - 0.5, top - 0.2, 1.02, 1, 0.06, 0.08, STEEL); m.quad([x - 0.42, 1.2, 1.08], [x + 0.42, 1.2, 1.08], [x + 0.42, top - 0.2, 1.08], [x - 0.42, top - 0.2, 1.08], c); m.tri([x - 0.26, 1.45, 1.09], [x + 0.26, 1.45, 1.09], [x, 2.3, 1.09], ink) }
        return
      }
      // The mouth of the great furnace behind, with a chimney over it, or, where the lava runs, where it comes from.
      const f = run ? 2.6 : mid
      if (!run) {
      m.box(f - 1.75, 0, 0.98, 3.5, 1.95, 0.42, lit(SOOT, 1.3), 'brick'); m.box(f - 1.95, 1.95, 0.94, peak, 0.16, 0.56, IRON)
      m.quad([f - 1.6, 2.11, 1.4], [f + 1.6, 2.11, 1.4], [f + 0.8, peak, 1.1], [f - 0.8, peak, 1.1], lit(SOOT, 1.2), 'brick'); m.quad([f + 1.6, 2.11, 1.4], [f + 1.6, 2.11, 0.7], [f + 0.8, peak, 0.7], [f + 0.8, peak, 1.1], lit(SOOT, 1), 'brick'); m.quad([f - 1.6, 2.11, 0.7], [f - 1.6, 2.11, 1.4], [f - 0.8, peak, 1.1], [f - 0.8, peak, 0.7], lit(SOOT, 1), 'brick'); m.box(f - 0.9, peak, 0.66, 1.8, 0.14, 0.5, IRON)
      arch(m, f, 0.02, 1.41, 2.5, 1.78, IRON, undefined, 12); arch(m, f, 0.1, 1.415, 2.2, 1.56, hex('#b03a14'), 'glow', 12); arch(m, f, 0.1, 1.42, 1.7, 1.2, hex('#f07020'), 'glow', 12); arch(m, f, 0.1, 1.425, 1.05, 0.75, CORE, 'glow', 12)
      for (let i = 0; i < 9; i++) { const a = (i / 8) * Math.PI; m.box(f + Math.cos(a) * 1.36 - 0.13, 0.55 + Math.sin(a) * 1.3 - 0.1, 1.4, 0.26, 0.24, 0.06, lit(BRICK, 0.9 + (i % 2) * 0.25)) }
      // Eyes over it, so that it is a face.
      for (const s of [-1, 1]) m.quad([f + s * 0.55 - 0.2, 2.5, 1.36], [f + s * 0.55 + 0.2, 2.5, 1.36], [f + s * 0.55 + (s < 0 ? 0.22 : 0.16), 2.62 + (s < 0 ? 0 : 0.16), 1.345], [f + s * 0.55 - (s < 0 ? 0.16 : 0.22), 2.62 + (s < 0 ? 0.16 : 0), 1.345], hex('#ffa03a'), 'glow')
      } else {
      for (const s of [0, 1]) { const x = s ? w - 1.02 : 1.02; m.box(x - (s ? 0.1 : 0), 0, 5.7, 0.12, 1.2, 1.6, lit(SOOT, 1.3), 'brick'); m.box(x - (s ? 0.13 : 0), 0.05, 5.98, 0.15, 0.9, 1.04, hex('#f07020'), 'glow') }
      // Flags where the furnace would be.
      for (const x of [w * 0.4, w * 0.6]) { m.box(x - 0.5, 2.7, 1.02, 1, 0.06, 0.08, STEEL); m.quad([x - 0.42, 1.0, 1.08], [x + 0.42, 1.0, 1.08], [x + 0.42, 2.7, 1.08], [x - 0.42, 2.7, 1.08], c); for (let i = 0; i < 4; i++) m.tri([x - 0.42 + i * 0.21, 1.0, 1.08], [x - 0.315 + i * 0.21, 0.82, 1.08], [x - 0.21 + i * 0.21, 1.0, 1.08], c); m.tri([x - 0.26, 1.35, 1.09], [x + 0.26, 1.35, 1.09], [x, 2.3, 1.09], ink); m.tri([x - 0.13, 1.35, 1.095], [x + 0.13, 1.35, 1.095], [x, 1.85, 1.095], c) }
      }
    },
    about(m, w, _h, _seed, upper) {
      if (upper) return
      // Tools on both walls: hammers, tongs and what they have made.
      for (const s of [-1, 1]) for (let i = 0; i < 6; i++) {
      const x = s < 0 ? 1.06 : w - 1.06, z = 2 + i * 0.62, y = 1.35 + (i % 2) * 0.12
      m.box(x - 0.03, 2.05, z - 0.04, 0.06, 0.05, 0.08, IRON)
      if (i % 3 === 0) { m.tube([x, y, z], [x, 2.05, z], 0.022, 0.022, 5, TIMBER); m.box(x - 0.06, y - 0.1, z - 0.15, 0.12, 0.16, 0.3, STEEL) } else if (i % 3 === 1) { m.box(x - 0.015, 1.1, z - 0.05, 0.03, 0.8, 0.1, lit(STEEL, 1.35)); m.tri([x - s * 0.02, 1.1, z + 0.05], [x - s * 0.02, 1.1, z - 0.05], [x - s * 0.02, 0.95, z], lit(STEEL, 1.35)); m.box(x - 0.03, 1.9, z - 0.15, 0.06, 0.05, 0.3, GOLD) } else for (const t of [-1, 1]) m.tube([x, 2.05, z + t * 0.02], [x, 1.2, z + t * 0.1], 0.016, 0.016, 4, IRON)
      }
    },
  }
}

const chain = (m: Model, a: V3, b: V3) => { const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]) / 0.11); for (let i = 0; i < n; i++) { const p = (t: number): V3 => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; m.tube(p(i / n), p((i + 0.8) / n), i % 2 ? 0.03 : 0.018, i % 2 ? 0.03 : 0.018, 4, STEEL) } }

export const FORGE: PieceArt[] = [
  { piece: 'forge counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 4), [c, ink] = flag(seed), k = seed % 2 ? 1.95 : 2.42
    m.box(-k, 0, -0.34, k * 2, 0.66, 0.72, SOOT, 'brick'); for (let x = -k; x < k; x += 0.6) { m.box(x + 0.03, 0.08, 0.38, 0.52, 0.5, 0.03, lit(IRON, 1.05)); for (const [u, v] of [[0.08, 0.13], [0.5, 0.13], [0.08, 0.52], [0.5, 0.52]]) m.box(x + u - 0.02, v - 0.02, 0.41, 0.045, 0.045, 0.015, STEEL) }
    m.box(-k - 0.08, 0.66, -0.42, k * 2 + 0.16, 0.1, 0.9, IRON); m.box(-k + 0.04, 0.76, -0.32, k * 2 - 0.7, 0.012, 0.7, hex('#3a2428'))
    for (let i = 0; i < Math.floor(k * 5.2); i++) for (let j = 0; j < 2; j++) if (r() < 0.84) card(m, -k + 0.22 + i * 0.3, 0.775, -0.14 + j * 0.3, r() < 0.45 ? FRAMES[3] : some(r, FRAMES), r() < 0.1)
    // A till like an anvil, a mug, and a sword stuck in the counter.
    m.box(k - 0.52, 0.76, -0.24, 0.4, 0.12, 0.42, STEEL); m.box(k - 0.44, 0.88, -0.18, 0.24, 0.12, 0.3, IRON); m.box(k - 0.56, 1, -0.22, 0.48, 0.14, 0.38, STEEL); m.tube([-k + 0.02, 0.76, 0.24], [-k + 0.02, 0.96, 0.24], 0.07, 0.07, 8, TIMBER)
    const x = k * 0.36; m.box(x - 0.03, 0.8, -0.26, 0.06, 0.62, 0.015, lit(STEEL, 1.4)); m.box(x - 0.14, 1.42, -0.28, 0.28, 0.05, 0.05, GOLD); m.box(x - 0.025, 1.47, -0.275, 0.05, 0.2, 0.04, c)
    const up = 2.5; m.box(-0.95, up, 0.2, 1.9, 0.4, 0.06, IRON); const word = seed % 2 ? 'HOT DEALS' : 'BURN IT ALL'; letters(m, word, -long(word, 0.036) / 2, up + 0.11, 0.265, 0.036, ink, 'glow'); for (const s of [-1, 1]) chain(m, [s * 0.8, up + 0.4, 0.23], [s * 0.8, up + 1, 0.23])
    return m } },
  { piece: 'forge pit', model: () => {
    const m = new Model(), r = rng(17), n = 12
    // A ring of stone with coals in it, and a crane that swings a pot over them.
    for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2, b = ((i + 0.94) / n) * Math.PI * 2, at = (a: number, k: number, y: number): V3 => [Math.cos(a) * k, y, Math.sin(a) * k * 0.82], c = lit(SOOT, 1.2 + r() * 0.35), h = 0.4 + r() * 0.05; m.quad(at(b, 1.3, 0), at(a, 1.3, 0), at(a, 1.24, h), at(b, 1.24, h), c, 'brick'); m.quad(at(b, 1.24, h), at(a, 1.24, h), at(a, 0.98, h), at(b, 0.98, h), lit(c, 1.15)); m.quad(at(a, 0.98, 0.1), at(b, 0.98, 0.1), at(b, 0.98, h), at(a, 0.98, h), lit(c, 0.6)) }
    disc(m, 0, 0.16, 0, 1, hex('#c84416'), 'glow', 20, 0.82); disc(m, 0, 0.17, 0, 0.62, hex('#f07a24'), 'glow', 16, 0.5)
    for (let i = 0; i < 30; i++) { const a = r() * 6.28, d = Math.sqrt(r()) * 0.85; m.soft(Math.cos(a) * d, 0.2, Math.sin(a) * d * 0.8, 0.1 + r() * 0.05, 0.08, 0.09, r() < 0.6 ? hex('#3a262a') : hex('#8a3420'), r, 0.2) }
    for (const s of [-1, 1]) { m.box(s * 1.34 - 0.06, 0, -0.06, 0.12, 1.75, 0.12, IRON) } m.box(-1.44, 1.72, -0.06, 2.88, 0.1, 0.12, IRON); chain(m, [0.1, 1.72, 0], [0.1, 1.24, 0])
    m.soft(0.1, 0.98, 0, 0.3, 0.24, 0.3, IRON, r); m.tube([0.1, 1.12, 0], [0.1, 1.2, 0], 0.26, 0.28, 12, STEEL); m.tube([0.1, 1.17, 0], [0.1, 1.205, 0], 0.22, 0.22, 12, hex('#c8763a'))
    // Bread on a sword.
    m.tube([-1.5, 0.52, 0.8], [-0.35, 0.42, 0.25], 0.02, 0.014, 4, lit(STEEL, 1.3)); m.box(-0.62, 0.42, 0.24, 0.24, 0.05, 0.2, hex('#d8a05a'))
    return m } },
  { piece: 'forge anvil', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 6), [c, ink] = flag(seed)
    // An anvil on a stump, with two great dice on it, in a ring where people stand and shout; and packs to be won behind.
    disc(m, 0, 0.012, 0.15, 1.3, lit(c, 0.9), undefined, 24, 1.1); disc(m, 0, 0.016, 0.15, 1.18, hex('#4a3434'), undefined, 24, 0.98)
    m.tube([0, 0, 0], [0, 0.42, 0], 0.46, 0.4, 11, TIMBER); m.tube([0, 0.1, 0], [0, 0.16, 0], 0.465, 0.46, 11, IRON); m.box(-0.34, 0.42, -0.24, 0.68, 0.1, 0.48, IRON); m.box(-0.2, 0.52, -0.15, 0.4, 0.16, 0.3, IRON); m.box(-0.5, 0.68, -0.25, 1, 0.18, 0.5, STEEL); m.tube([0.5, 0.78, 0], [0.88, 0.82, 0], 0.13, 0.02, 8, STEEL); m.box(-0.46, 0.86, -0.21, 0.92, 0.012, 0.42, lit(STEEL, 1.25))
    const die = (x: number, z: number, k: number, col: RGB, pips: [number, number][]) => { m.box(x - k / 2, 0.875, z - k / 2, k, k, k, col); for (const [u, v] of pips) { m.box(x + u * k * 0.3 - 0.022, 0.875 + k * 1.0, z + v * k * 0.3 - 0.022, 0.044, 0.006, 0.044, CREAM); m.box(x + u * k * 0.3 - 0.022, 0.875 + k * (0.5 - v * 0.3) - 0.022, z + k / 2, 0.044, 0.044, 0.006, CREAM) } }
    die(-0.2, 0.02, 0.24, hex('#c8391f'), [[-1, -1], [1, 1], [0, 0], [-1, 1], [1, -1]]); die(0.17, -0.03, 0.24, INK, [[-1, -1], [1, 1], [-1, 1], [1, -1], [-1, 0], [1, 0]])
    m.box(-1.3, 0, -1.25, 2.6, 0.5, 0.42, SOOT, 'brick'); m.box(-1.36, 0.5, -1.28, 2.72, 0.07, 0.5, IRON); row(m, -1.24, 0.57, -1.2, 2.48, r, PACKS, 0.3, 0.42); m.box(-0.72, 1.3, -1.3, 1.44, 0.44, 0.06, IRON); letters(m, 'ROLL!', -long('ROLL!', 0.05) / 2, 1.39, -1.235, 0.05, ink, 'glow')
    return m } },
  { piece: 'forge table', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 15), n = 8, at = (i: number, k: number, y: number): V3 => { const a = ((i + 0.5) / n) * Math.PI * 2; return [Math.cos(a) * k, y, Math.sin(a) * k] }
    // Eight-sided, bound in iron, scorched, on a barrel; stools of upturned kegs.
    m.tube([0, 0, 0], [0, 0.3, 0], 0.32, 0.4, 10, TIMBER); m.tube([0, 0.3, 0], [0, 0.6, 0], 0.4, 0.32, 10, TIMBER); m.tube([0, 0.12, 0], [0, 0.18, 0], 0.37, 0.385, 10, IRON); m.tube([0, 0.42, 0], [0, 0.48, 0], 0.385, 0.37, 10, IRON)
    for (let i = 0; i < n; i++) { m.quad(at(i + 1, 0.92, 0.58), at(i, 0.92, 0.58), at(i, 0.92, 0.7), at(i + 1, 0.92, 0.7), IRON); m.tri([0, 0.7, 0], at(i + 1, 0.92, 0.7), at(i, 0.92, 0.7), lit(TIMBER, 1.2 + (i % 2) * 0.12)) }
    disc(m, -0.4, 0.704, 0.42, 0.2, hex('#3a2422'), undefined, 9, 0.16); game(m, 0, 0.71, 0.02, r, true); m.tube([0.05, 0.7, -0.62], [0.05, 0.92, -0.62], 0.08, 0.08, 8, STEEL); m.tube([0.05, 0.9, -0.62], [0.05, 0.94, -0.62], 0.07, 0.05, 8, CREAM)
    for (const s of [-1, 1]) { m.tube([s * 1.42, 0, 0], [s * 1.42, 0.36, 0], 0.22, 0.25, 9, TIMBER); m.tube([s * 1.42, 0.2, 0], [s * 1.42, 0.25, 0], 0.245, 0.25, 9, IRON) }
    return m } },
  { piece: 'forge crane', model: () => {
    const m = new Model(), r = rng(2)
    // A crucible that is always about to pour.
    m.box(-0.85, 0, -0.5, 0.16, 2.5, 0.16, IRON); m.box(0.7, 0, -0.5, 0.16, 2.5, 0.16, IRON); m.box(-0.95, 2.5, -0.54, 1.9, 0.16, 0.24, IRON); chain(m, [-0.36, 2.5, -0.42], [-0.36, 1.72, -0.2]); chain(m, [0.36, 2.5, -0.42], [0.36, 1.72, -0.2])
    m.tube([0, 1.05, -0.2], [0, 1.72, -0.12], 0.32, 0.46, 12, STEEL); m.tube([0, 1.68, -0.125], [0, 1.735, -0.12], 0.39, 0.39, 12, LAVA, 'glow'); m.box(-0.12, 1.62, 0.28, 0.24, 0.08, 0.18, STEEL); m.tube([0, 1.66, 0.44], [0.02, 0.24, 0.5], 0.05, 0.035, 6, LAVA, 'glow')
    m.box(-0.42, 0, 0.18, 0.84, 0.24, 0.58, SOOT, 'brick'); m.box(-0.34, 0.2, 0.25, 0.68, 0.06, 0.44, hex('#f07020'), 'glow'); letters(m, 'SOUP', -0.16, 1.3, 0.215, 0.022, CREAM)
    for (let i = 0; i < 5; i++) m.box(-0.75 + r() * 1.3, 0, -0.35 + r() * 0.2, 0.3, 0.1, 0.16, lit(hex('#c87838'), 0.8 + r() * 0.4))
    return m } },
]
