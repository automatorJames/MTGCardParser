import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { CREAM, disc, FRAMES, GOLD, INK, letters, long, PACKS, some, upright } from './kit.ts'

// The seven things every store has a place for (world/shops/slots.ts), made of what each land makes things of.

export interface Make { wood: RGB; dark: RGB; metal: RGB; cloth: RGB }
const MAKE: Record<number, Make> = {
  0: { wood: hex('#b98a54'), dark: hex('#6b4a2e'), metal: hex('#d9a83a'), cloth: hex('#2f5fa8') },
  1: { wood: hex('#8fb0b4'), dark: hex('#3f5f6c'), metal: hex('#d8c07a'), cloth: hex('#e0604a') },
  2: { wood: hex('#5a4452'), dark: hex('#2a2030'), metal: hex('#9a8a5a'), cloth: hex('#5a2f6a') },
  3: { wood: hex('#6a4638'), dark: hex('#352a2e'), metal: hex('#8a8a92'), cloth: hex('#c8452a') },
  4: { wood: hex('#9a7442'), dark: hex('#5a4028'), metal: hex('#8a9a4a'), cloth: hex('#4f8a3a') },
  5: { wood: hex('#8a6448'), dark: hex('#4a3640'), metal: hex('#c9a765'), cloth: hex('#b0609c') },
  6: { wood: hex('#c09a68'), dark: hex('#6a5040'), metal: hex('#f1e6cc'), cloth: hex('#3f8f8c') },
  7: { wood: hex('#7a5638'), dark: hex('#3f3a34'), metal: hex('#d8a34a'), cloth: hex('#4f7a6a') },
  8: { wood: hex('#b4bcc6'), dark: hex('#5a6270'), metal: hex('#e0b040'), cloth: hex('#4ab0a8') },
}
const made = (region: number): Make => MAKE[region]
export const makeOf = made

export const SLOTS: PieceArt[] = [
  // An open book on a slanting stand, nine pockets to a page.
  { piece: 'store album', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region), r = rng(6)
    m.tube([0, 0, 0], [0, 0.07, 0], 0.3, 0.24, 8, dark); m.tube([0, 0.07, 0], [0, 0.72, 0], 0.07, 0.05, 8, wood); m.tube([0, 0.4, 0], [0, 0.46, 0], 0.09, 0.09, 8, metal)
    const at = (u: number, v: number, o = 0): [number, number, number] => [u, 0.74 + v * 0.42 + o, 0.2 - v * 0.42 + o * 0.6]
    m.quad(at(-0.46, -0.08), at(0.46, -0.08), at(0.46, 1.06), at(-0.46, 1.06), dark); m.quad(at(0.46, -0.08, -0.05), at(-0.46, -0.08, -0.05), at(-0.46, -0.08), at(0.46, -0.08), dark); m.quad(at(-0.42, -0.02, 0.02), at(0.42, -0.02, 0.02), at(0.42, 1, 0.02), at(-0.42, 1, 0.02), cloth)
    for (const s of [-1, 1]) {
      const u0 = s < 0 ? -0.39 : 0.015; m.quad(at(u0, 0.02, 0.045), at(u0 + 0.375, 0.02, 0.045), at(u0 + 0.375, 0.97, 0.045), at(u0, 0.97, 0.045), CREAM)
      for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) if (r() < 0.8) { const u = u0 + 0.03 + i * 0.115, v = 0.07 + j * 0.3; m.quad(at(u, v, 0.05), at(u + 0.09, v, 0.05), at(u + 0.09, v + 0.25, 0.05), at(u, v + 0.25, 0.05), some(r, ['#d9c98a', '#3f86c8', '#4a4056', '#d0503a', '#4a9a52'].map(hex))) }
    }
    return m
  } },
  // Packs on hooks, in rows.
  { piece: 'store packs', model: region => {
    const m = new Model(), { wood, dark, metal } = made(region), r = rng(region * 5 + 2)
    m.box(-0.48, 0, -0.24, 0.96, 0.14, 0.56, dark); m.box(-0.46, 0.14, -0.22, 0.92, 1.4, 0.08, wood); m.box(-0.5, 1.5, -0.26, 1, 0.24, 0.16, dark); letters(m, 'PACKS', -long('PACKS', 0.034) / 2, 1.535, -0.098, 0.034, metal)
    for (let j = 0; j < 3; j++) for (let i = 0; i < 4; i++) {
      const x = -0.35 + i * 0.235, y = 0.22 + j * 0.44, c = PACKS[(i + j * 3 + region) % PACKS.length]
      m.tube([x, y + 0.35, -0.16], [x, y + 0.37, 0.12], 0.01, 0.01, 4, metal)
      for (let k = 0; k < 2; k++) { const z = 0.0 + k * 0.08; m.box(x - 0.09, y, z, 0.18, 0.34, 0.045, lit(c, 0.88 + r() * 0.2)); m.box(x - 0.095, y + 0.31, z - 0.003, 0.19, 0.04, 0.052, lit(c, 1.25)); m.box(x - 0.095, y - 0.012, z - 0.003, 0.19, 0.03, 0.052, lit(c, 1.25)) }
      m.box(x - 0.06, y + 0.08, 0.126, 0.12, 0.16, 0.004, mix(c, hex('#ffffff'), 0.65)); disc(m, x, y + 0.17, 0.132, 0.035, c, undefined, 8)
    }
    return m
  } },
  // A poster on an easel.
  { piece: 'store draft', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region)
    for (const s of [-1, 1]) m.tube([s * 0.34, 0, 0.2], [s * 0.1, 1.72, -0.08], 0.03, 0.025, 5, wood); m.tube([0, 0, -0.4], [0, 1.6, -0.06], 0.03, 0.025, 5, dark); m.box(-0.42, 0.52, 0.06, 0.84, 0.05, 0.12, wood)
    const at = (u: number, v: number, o = 0): [number, number, number] => [u, 0.57 + v * 1.02, 0.13 - v * 0.17 + o], face = (u0: number, v0: number, u1: number, v1: number, o: number, c: RGB, skin?: 'glow') => m.quad(at(u0, v0, o), at(u1, v0, o), at(u1, v1, o), at(u0, v1, o), c, skin)
    face(-0.4, 0, 0.4, 1, 0, dark); face(-0.36, 0.03, 0.36, 0.97, 0.006, CREAM); face(-0.36, 0.72, 0.36, 0.97, 0.01, cloth); letters(m, 'DRAFT', -long('DRAFT', 0.032) / 2, 1.365, 0.02, 0.032, CREAM)
    // Eight seats round a table.
    disc(m, 0, 0.99, 0.075, 0.13, wood, undefined, 14); for (let i = 0; i < 8; i++) { const a = (i / 8) * Math.PI * 2; disc(m, Math.cos(a) * 0.22, 0.99 + Math.sin(a) * 0.22, 0.09, 0.045, i ? PACKS[i % PACKS.length] : GOLD, undefined, 8) }
    for (let i = 0; i < 2; i++) face(-0.28, 0.07 + i * 0.06, 0.28 - i * 0.14, 0.095 + i * 0.06, 0.012, INK)
    m.soft(0, 1.62, -0.03, 0.05, 0.05, 0.05, metal, () => 0.5)
    return m
  } },
  // One card on a cushion, behind glass and under a lamp of its own.
  { piece: 'store cabinet', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region), r = rng(region + 40)
    m.box(-0.4, 0, -0.32, 0.8, 0.1, 0.64, dark); m.box(-0.35, 0.1, -0.28, 0.7, 0.56, 0.56, wood); m.box(-0.41, 0.66, -0.33, 0.82, 0.06, 0.66, metal)
    m.box(-0.16, 0.26, 0.281, 0.32, 0.18, 0.012, metal); m.box(-0.13, 0.29, 0.29, 0.26, 0.12, 0.012, CREAM); for (let i = 0; i < 2; i++) m.box(-0.1, 0.32 + i * 0.045, 0.3, 0.2 - i * 0.06, 0.018, 0.006, INK)
    m.box(-0.34, 0.72, -0.28, 0.68, 0.82, 0.03, mix(cloth, INK, 0.55)); for (const x of [-0.36, 0.32]) for (const z of [-0.28, 0.24]) m.box(x, 0.72, z, 0.035, 0.82, 0.035, metal)
    m.box(-0.41, 1.54, -0.33, 0.82, 0.08, 0.66, dark); m.box(-0.36, 1.62, -0.28, 0.72, 0.05, 0.56, metal); m.soft(0, 1.72, 0, 0.07, 0.07, 0.07, metal, () => 0.5)
    m.soft(0, 0.76, 0.02, 0.25, 0.08, 0.2, cloth, r, 0.02)
    upright(m, 0, 0.82, 0.02, GOLD, 1.75, true); m.box(-0.14, 1.5, -0.1, 0.28, 0.035, 0.2, hex('#fff3cf'), 'glow')
    // A gleam across the glass.
    for (let i = 0; i < 2; i++) m.quad([-0.3 + i * 0.12, 0.78, 0.27], [-0.26 + i * 0.12, 0.78, 0.27], [-0.02 + i * 0.12, 1.46, 0.27], [-0.06 + i * 0.12, 1.46, 0.27], hex('#dff0f8'))
    return m
  } },
  // Playmats in rolls, a playmat hung up, dice, and boxes.
  { piece: 'store swag', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region), r = rng(region * 3 + 11)
    m.box(-0.45, 0, -0.26, 0.9, 0.56, 0.54, wood); m.box(-0.49, 0.56, -0.3, 0.98, 0.06, 0.62, dark); m.box(-0.38, 0.1, 0.28, 0.34, 0.36, 0.012, lit(wood, 1.15)); m.box(0.04, 0.1, 0.28, 0.34, 0.36, 0.012, lit(wood, 1.15))
    for (const s of [-1, 1]) m.box(s * 0.44 - 0.03, 0.62, -0.28, 0.06, 0.96, 0.06, dark); m.box(-0.5, 1.56, -0.29, 1, 0.06, 0.08, metal)
    m.box(-0.38, 0.92, -0.25, 0.76, 0.6, 0.02, cloth); m.box(-0.33, 0.97, -0.232, 0.66, 0.5, 0.01, mix(cloth, CREAM, 0.35)); disc(m, 0, 1.22, -0.216, 0.15, cloth, undefined, 14); disc(m, 0, 1.22, -0.21, 0.09, metal, undefined, 12)
    for (let i = 0; i < 3; i++) { const c = PACKS[(i * 2 + region) % PACKS.length]; m.tube([-0.38, 0.68 + (i === 2 ? 0.1 : 0), 0.02 + (i % 3) * 0.12 - (i === 2 ? 0.18 : 0)], [-0.02, 0.68 + (i === 2 ? 0.1 : 0), 0.02 + (i % 3) * 0.12 - (i === 2 ? 0.18 : 0)], 0.06, 0.06, 8, c) }
    for (let i = 0; i < 3; i++) { m.box(0.08 + i * 0.12, 0.62, -0.12, 0.1, 0.16, 0.13, PACKS[(i + region + 3) % PACKS.length]); m.box(0.08 + i * 0.12, 0.73, -0.12, 0.1, 0.012, 0.132, CREAM) }
    for (let i = 0; i < 7; i++) m.box(0.08 + r() * 0.28, 0.62, 0.08 + r() * 0.14, 0.055, 0.055, 0.055, some(r, PACKS))
    return m
  } },
  // The sign for the tournament: a tall board on an easel with a pediment, a bracket with its winner still to be found, and two flags.
  { piece: 'store tourney', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region)
    for (const s of [-1, 1]) { m.tube([s * 0.62, 0, 0.24], [s * 0.5, 2.0, -0.06], 0.045, 0.035, 6, dark); m.box(s * 0.62 - 0.09, 0, 0.12, 0.18, 0.06, 0.26, dark) } m.tube([0, 0, -0.42], [0, 1.9, -0.1], 0.04, 0.03, 5, dark); m.box(-0.66, 0.5, 0.06, 1.32, 0.07, 0.16, wood)
    const at = (u: number, v: number, o = 0): [number, number, number] => [u, 0.57 + v * 1.5, 0.15 - v * 0.2 + o], face = (u0: number, v0: number, u1: number, v1: number, o: number, c: RGB, skin?: 'glow') => m.quad(at(u0, v0, o), at(u1, v0, o), at(u1, v1, o), at(u0, v1, o), c, skin)
    face(-0.68, 0, 0.68, 1, 0, metal); face(-0.63, 0.03, 0.63, 0.97, 0.006, dark); face(-0.6, 0.05, 0.6, 0.72, 0.01, CREAM); face(-0.6, 0.74, 0.6, 0.95, 0.01, cloth)
    letters(m, 'TOURNEY', -long('TOURNEY', 0.038) / 2, 1.74, 0.03, 0.038, CREAM)
    // Eight names, four, two, and an empty place for one.
    const ink = mix(INK, cloth, 0.3), bar = (u: number, v: number, w: number, h: number, c: RGB) => face(u, v, u + w, v + h, 0.018, c)
    for (const s of [-1, 1]) { for (let i = 0; i < 4; i++) { const v = 0.12 + i * 0.145, x = s < 0 ? -0.55 : 0.37; bar(x, v, 0.18, 0.055, PACKS[(i * 2 + (s > 0 ? 1 : 0)) % PACKS.length]); bar(s < 0 ? -0.37 : 0.32, v + 0.022, 0.05, 0.01, ink) } for (let i = 0; i < 2; i++) { const v = 0.142 + i * 0.29; bar(s * 0.32 - 0.006, v, 0.012, 0.155, ink); bar(s < 0 ? -0.32 : 0.2, v + 0.072, 0.12, 0.01, ink) } bar(s * 0.2 - 0.006, 0.214, 0.012, 0.3, ink); bar(s < 0 ? -0.2 : 0.11, 0.36, 0.09, 0.01, ink) }
    disc(m, 0, 1.13, 0.105, 0.105, metal, undefined, 18); disc(m, 0, 1.13, 0.112, 0.085, CREAM, undefined, 18); letters(m, '?', -0.028, 1.085, 0.12, 0.02, ink)
    m.tri([-0.76, 2.08, 0.0], [0.76, 2.08, 0.0], [0, 2.42, -0.04], cloth); m.box(-0.78, 2.04, -0.1, 1.56, 0.07, 0.14, metal); disc(m, 0, 2.19, 0.02, 0.09, GOLD, undefined, 14); disc(m, 0, 2.19, 0.026, 0.055, hex('#fff0a8'), 'glow', 12)
    for (const s of [-1, 1]) { m.tube([s * 0.72, 2.0, -0.06], [s * 0.8, 2.5, -0.06], 0.018, 0.014, 5, metal); for (const f of [0, 1]) m.tri(f ? [s * 0.79, 2.46, -0.05] : [s * 0.76, 2.24, -0.05], f ? [s * 0.76, 2.24, -0.05] : [s * 0.79, 2.46, -0.05], [s * 1.02, 2.36, -0.02], PACKS[s < 0 ? 0 : 1]) }
    return m
  } },
  // A shelf of ready-made decks, each box with the picture of what is in it, and one open on top.
  { piece: 'store precons', model: region => {
    const m = new Model(), { wood, dark, metal, cloth } = made(region), r = rng(region * 11 + 4)
    m.box(-0.47, 0, -0.28, 0.94, 0.1, 0.56, dark); m.box(-0.45, 0.1, -0.27, 0.9, 1.0, 0.06, lit(wood, 0.8)); for (const s of [-1, 1]) m.box(s * 0.44 - 0.03, 0.1, -0.27, 0.06, 1.0, 0.5, wood); for (const y of [0.1, 0.58, 1.06]) { m.box(-0.47, y, -0.28, 0.94, 0.05, 0.54, wood); m.box(-0.47, y, 0.26, 0.94, 0.06, 0.02, metal) }
    const box = (x: number, y: number, z: number, k: number, n: number) => { const c = [...FRAMES.slice(0, 5), ...PACKS][n % 12]; m.box(x - 0.11 * k, y, z, 0.22 * k, 0.33 * k, 0.12 * k, lit(c, 0.92)); m.box(x - 0.115 * k, y + 0.27 * k, z - 0.004, 0.23 * k, 0.07 * k, 0.12 * k + 0.008, lit(c, 1.25)); m.box(x - 0.085 * k, y + 0.07 * k, z + 0.12 * k + 0.003, 0.17 * k, 0.17 * k, 0.004, mix(c, CREAM, 0.65)); disc(m, x, y + 0.155 * k, z + 0.12 * k + 0.01, 0.045 * k, mix(c, INK, 0.45), undefined, 8); m.box(x - 0.07 * k, y + 0.03 * k, z + 0.12 * k + 0.003, 0.14 * k, 0.02 * k, 0.004, CREAM) }
    for (let j = 0; j < 2; j++) for (let i = 0; i < 3; i++) for (const k of [0, 1]) box(-0.28 + i * 0.28, 0.15 + j * 0.48, -0.16 + k * 0.16, 1 + (r() - 0.5) * 0.06, i + j * 3 + region)
    // On top, one that is open: its deck beside it, with a card out to be looked at.
    box(-0.26, 1.11, -0.14, 1.1, region + 5); m.box(0.02, 1.11, -0.08, 0.2, 0.09, 0.27, hex('#5a3424')); m.box(0.03, 1.2, -0.07, 0.18, 0.005, 0.25, CREAM); upright(m, 0.33, 1.11, 0.04, GOLD, 1.1)
    m.box(-0.5, 1.5, -0.25, 1.0, 0.24, 0.05, dark); m.box(-0.47, 1.1, -0.25, 0.04, 0.42, 0.04, dark); m.box(0.43, 1.1, -0.25, 0.04, 0.42, 0.04, dark); m.box(-0.46, 1.53, -0.2, 0.92, 0.18, 0.012, cloth); letters(m, 'DECKS', -long('DECKS', 0.028) / 2, 1.55, -0.184, 0.028, CREAM)
    return m
  } },
]
