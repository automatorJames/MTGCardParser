import { rng } from '../../world/rng.ts'
import { Model, type Skin } from '../models.ts'
import { COLOR_ACCENT } from '../palette.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import { callingModel, ELDER_ART, SMITH_ART } from './callings.ts'
import { HOBBY_ART, hobbyModel } from './hobbies.ts'
import { loungeModel } from './lounge.ts'
import { ringModel } from './rings.ts'
import { arch, boards, candle, card, CREAM, disc, FLAME, FRAMES, front, game, GOLD, INK, IRON, letters, long, PACKS, plot, row, sides, some, tiles, type V3 } from './kit.ts'

// What is behind the other doors of a town: walls in the manner of each land, and what stands in an inn, a study, a smithy, a chapel and a duelists' hall.

const WOOD = hex('#9a6a42'), DARK = hex('#5d3d28'), PALE = hex('#c99a63'), STEEL = hex('#8e929e'), STRAW = hex('#e0c068')
type Style = { wall: string; low: string; beam: string; cap: string; floor: 'boards' | 'tiles' | 'slabs'; of: [string, string]; pane: string; window: 'arch' | 'round' | 'lancet' | 'square'; skin?: Skin; cloth: [string, string]; stone: string }
/** How each land builds inside, in the order of the lands. */
const STYLES: Style[] = [
  { wall: '#f0e4c8', low: '#d8c49a', beam: '#b08a4a', cap: '#d9b050', floor: 'tiles', of: ['#e8dcc0', '#c8a878'], pane: '#e8c878', window: 'arch', cloth: ['#2f5fa8', '#f0c040'], stone: '#cfc4a8' },
  { wall: '#c4dce2', low: '#5f8ea6', beam: '#e8f0f0', cap: '#4a7088', floor: 'boards', of: ['#9ab0b4', '#9ab0b4'], pane: '#6ac8e8', window: 'round', cloth: ['#2f73c0', '#f0ead8'], stone: '#8fa8b0' },
  { wall: '#5c5468', low: '#453c50', beam: '#2a2234', cap: '#3a3046', floor: 'slabs', of: ['#6a6072', '#4c4456'], pane: '#78c858', window: 'lancet', skin: 'brick', cloth: ['#5a2f6a', '#a8f07a'], stone: '#544c60' },
  { wall: '#b4694a', low: '#7a4438', beam: '#4c3a3c', cap: '#4c4a54', floor: 'slabs', of: ['#8a6458', '#6e4c44'], pane: '#f09a40', window: 'arch', skin: 'brick', cloth: ['#c8391f', '#ffc45a'], stone: '#7a5048' },
  { wall: '#a87c4c', low: '#7a5638', beam: '#5a3f28', cap: '#5f8a3a', floor: 'boards', of: ['#b08650', '#b08650'], pane: '#d0e878', window: 'round', cloth: ['#4a8a3a', '#e8d98a'], stone: '#8a9270' },
  { wall: '#d4c2cc', low: '#8a6f8e', beam: '#54465a', cap: '#6f5a80', floor: 'boards', of: ['#8a6a70', '#8a6a70'], pane: '#f0c890', window: 'square', cloth: ['#a85f9a', '#f0dce8'], stone: '#a79ca8' },
  { wall: '#f0e6d2', low: '#d8c4a4', beam: '#a8937a', cap: '#c8b494', floor: 'tiles', of: ['#d8c8aa', '#c0a888'], pane: '#a8e0d8', window: 'arch', cloth: ['#4f8f8c', '#e8b070'], stone: '#cfc5b2' },
  { wall: '#b49a74', low: '#7a6a58', beam: '#4f4438', cap: '#8f5230', floor: 'boards', of: ['#8a7050', '#8a7050'], pane: '#ffc870', window: 'square', cloth: ['#c9954a', '#5f6a60'], stone: '#8f8a78' },
  { wall: '#aab4be', low: '#6a7684', beam: '#4a5462', cap: '#8e98a4', floor: 'tiles', of: ['#c0c8cc', '#8d99a4'], pane: '#7ae0e8', window: 'square', cloth: ['#3f7f88', '#f0b050'], stone: '#8e98a4' },
]

/** A window in the wall behind, by the middle of its sill. */
function pane(m: Model, s: Style, x: number, y: number, z: number, k = 1) {
  const c = lit(hex(s.pane), 0.92), trim = hex(s.beam), w = 0.72 * k, h = 0.95 * k
  if (s.window === 'round') { disc(m, x, y + 0.45 * k, z + 0.01, 0.5 * k, trim); disc(m, x, y + 0.45 * k, z + 0.02, 0.4 * k, c, 'glow'); m.box(x - 0.025, y + 0.05 * k, z + 0.02, 0.05, 0.8 * k, 0.02, trim); m.box(x - 0.4 * k, y + 0.43 * k, z + 0.02, 0.8 * k, 0.05, 0.02, trim); return }
  if (s.window === 'square') { m.box(x - w / 2 - 0.07, y - 0.07, z, w + 0.14, h + 0.1, 0.03, trim); m.box(x - w / 2, y, z + 0.02, w, h - 0.05, 0.02, c, 'glow'); m.box(x - 0.025, y, z + 0.03, 0.05, h - 0.05, 0.02, trim); m.box(x - w / 2, y + h * 0.48, z + 0.03, w, 0.05, 0.02, trim) }
  else { const n = s.window === 'lancet' ? 0.46 * k : w, H = s.window === 'lancet' ? 1.25 * k : h * 1.1; arch(m, x, y - 0.06, z + 0.01, n + 0.16, H + 0.14, trim); arch(m, x, y, z + 0.02, n, H, c, 'glow'); m.box(x - 0.02, y, z + 0.022, 0.04, H, 0.015, trim); m.box(x - n / 2, y + H * 0.42, z + 0.022, n, 0.04, 0.015, trim) }
  m.box(x - w / 2 - 0.14, y - 0.12, z, w + 0.28, 0.07, 0.18, lit(trim, 1.2))
}

/** The walls and the floor of any house, in the manner of its land. The middle of the wall behind is left free, for a hearth. */
export function homeShell(region: number, w: number, h: number, seed: number): Model {
  const m = new Model(), s = STYLES[region] ?? STYLES[4], r = rng(seed * 5 + region + w), wall = lit(hex(s.wall), 0.94 + (seed % 3) * 0.05), low = hex(s.low), beam = hex(s.beam), cap = hex(s.cap), [c, ink] = s.cloth.map(hex), top = 2.6, mid = Math.floor(w / 2) + 0.5, brick = s.skin
  plot(m, region, w, h, hex(s.stone), seed + 3)
  if (s.floor === 'boards') boards(m, w, h, hex(s.of[0]), seed + 1); else tiles(m, w, h, s.floor === 'slabs' ? 0.82 : 0.5, (i, j, r) => lit(mix(hex(s.of[0]), hex(s.of[1]), s.floor === 'slabs' ? r() : (i + j) % 2), 0.92 + r() * 0.12), s.floor === 'slabs' ? 0.04 : 0.015)
  m.box(0.75, 0, 0.7, w - 1.5, top, 0.3, wall, brick); m.box(1, 0, 1, w - 2, 0.75, 0.05, low, brick); m.box(1, 0.75, 1, w - 2, 0.07, 0.09, beam); m.box(0.7, top, 0.64, w - 1.4, 0.13, 0.46, cap)
  sides(m, w, h, top, wall, cap, { skin: brick, low: 0.48 })
  for (const q of [-1, 1]) m.box(q < 0 ? 1 : w - 1.05, 0, 1, 0.05, 0.75, h * 0.6, low, brick)
  const at = w > 12 ? [2.6, w - 2.6] : [w - 3.4]
  if (region !== 4) for (const x of at) pane(m, s, x, 1.2, 1.0)
  // Light from the side, on both sides.
  for (const q of [-1, 1]) { const x = q < 0 ? 1.0 : w - 1.03; m.box(x, 1.12, 3.9, 0.03, 1.05, 1.1, beam); m.box(x - q * 0.01, 1.2, 3.98, 0.03, 0.89, 0.94, lit(hex(s.pane), 0.92), 'glow'); m.box(x - q * 0.02, 1.2, 4.43, 0.03, 0.89, 0.05, beam); m.box(x - q * 0.02, 1.62, 3.98, 0.03, 0.05, 0.94, beam) }
  const post = (x: number, wide = 0.14) => m.box(x - wide / 2, 0, 1, wide, top, 0.08, beam)
  if (region === 0) { for (const x of [1.15, w - 1.15]) { m.box(x - 0.14, 0, 1, 0.28, top, 0.12, lit(wall, 1.05)); m.box(x - 0.2, top - 0.2, 0.98, 0.4, 0.14, 0.2, GOLD) } for (let x = 1.6; x < w - 1.5; x += 0.55) { m.tri([x, 2.5, 1.02], [x + 0.21, 2.12, 1.02], [x + 0.42, 2.5, 1.02], Math.round(x * 2) % 2 ? c : ink) } }
  if (region === 1) { for (let x = 1.3; x < w - 1; x += 0.6) m.box(x, 0.82, 1, 0.02, top - 0.9, 0.012, lit(wall, 0.86)); for (let x = 1.1; x < w - 1.2; x += 0.8) m.tube([x, 2.42, 1.12], [x + 0.8, 2.42, 1.12], 0.035, 0.035, 5, hex('#d8c08a')); for (let i = 0; i < 7; i++) m.soft(1.5 + r() * (w - 3), 2.36, 1.14, 0.09, 0.09, 0.07, some(r, [hex('#f0a080'), hex('#f0ead8'), hex('#7ad0c8')]), r) }
  if (region === 2) { for (const x of [1.15, mid - 1.9, mid + 1.9, w - 1.15]) { post(x, 0.26); m.box(x - 0.18, 1.7, 1, 0.36, 0.09, 0.2, cap); candle(m, x, 1.79, 1.12, 0.12, CREAM, hex('#a8f07a')) } }
  if (region === 3) { m.box(1, 2.2, 1, w - 2, 0.14, 0.07, beam); for (let x = 1.2; x < w - 1; x += 0.45) m.box(x, 2.245, 1.07, 0.05, 0.05, 0.02, STEEL); for (const x of [1.12, w - 1.12]) post(x, 0.24) }
  if (region === 4) {
    // Logs one on another, moss between them, and leaves that have got in.
    for (let y = 0.98; y < top; y += 0.3) m.tube([1, y, 0.98], [w - 1, y, 0.98], 0.15, 0.15, 7, lit(wall, 0.88 + r() * 0.2)); for (const x of at) pane(m, s, x, 1.2, 1.14)
    for (let i = 0; i < w * 1.6; i++) m.soft(0.9 + r() * (w - 1.8), top + 0.1, 0.8 + r() * 0.3, 0.3, 0.16, 0.22, lit(cap, 0.8 + r() * 0.5), r, 0.12); for (let i = 0; i < 6; i++) { const x = 1.2 + r() * (w - 2.4), n = 0.2 + r() * 0.6; if (Math.abs(x - mid) > 1.5) for (let k = 0; k < 4; k++) m.soft(x, top - (n * k) / 3, 1.16, 0.07, 0.08, 0.05, cap, r) }
  }
  if (region === 5) for (const x of [1.1, mid - 2, mid + 2, w - 1.1]) { post(x); if (x > 2 && x < w - 2) for (const q of [-1, 1]) m.quad([x + q * 0.04 - 0.05, 1.8, 1.05], [x + q * 0.04 + 0.05, 1.8, 1.05], [x + q * 0.7 + 0.05, 2.55, 1.05], [x + q * 0.7 - 0.05, 2.55, 1.05], beam) }
  if (region === 6) { m.box(1, 2.2, 1, w - 2, 0.1, 0.02, c); m.box(1, 2.33, 1, w - 2, 0.05, 0.02, ink); for (let x = 1.4; x < w - 1; x += 0.9) m.tube([x, 2.52, 0.9], [x, 2.52, 1.25], 0.06, 0.06, 6, beam) }
  if (region === 7) { for (let i = 0; i < w; i++) { const x = 1 + r() * (w - 3); m.box(x, 0.9 + r() * 1.2, 1, 0.5 + r() * 0.5, 0.3 + r() * 0.3, 0.02, lit(hex(some(r, ['#8f5230', '#6a7a78', '#c9954a'])), 0.8 + r() * 0.3)) } for (const x of at) pane(m, s, x, 1.2, 1.02); post(1.1); post(w - 1.1) }
  if (region === 8) { for (let x = 1.02; x < w - 1.5; x += 1) { m.box(x, 0.84, 1, 0.96, 1.7, 0.012, lit(wall, 0.92 + r() * 0.1)) } m.box(1, 2.42, 1.01, w - 2, 0.05, 0.02, ink, 'glow'); for (const x of at) pane(m, s, x, 1.2, 1.02) }
  // A rug, and the mat.
  const rx = Math.min(2.1, w * 0.16), rz = h * 0.13, z = h * 0.6
  if (region % 2) { m.box(mid - rx, 0.008, z - rz, rx * 2, 0.012, rz * 2, c); m.box(mid - rx + 0.12, 0.012, z - rz + 0.12, rx * 2 - 0.24, 0.012, rz * 2 - 0.24, ink); m.box(mid - rx + 0.24, 0.016, z - rz + 0.24, rx * 2 - 0.48, 0.012, rz * 2 - 0.48, lit(c, 0.85)) } else for (let i = 0; i < 4; i++) disc(m, mid, 0.01 + i * 0.006, z, rx - i * 0.32, i % 2 ? ink : lit(c, 1 - i * 0.08), undefined, 28, rz * 1.25 - i * 0.22)
  front(m, w, h, wall, beam, lit(hex(s.pane), 1.1), [lit(c, 0.7), c], brick)
  return m
}

const accent = (region: number) => mix(hex(COLOR_ACCENT[region]), hex('#8a5a3a'), 0.12), cloth = (region: number) => (STYLES[region] ?? STYLES[4]).cloth.map(hex) as [RGB, RGB]
const mug = (m: Model, x: number, y: number, z: number) => { m.tube([x, y, z], [x, y + 0.13, z], 0.055, 0.06, 8, PALE); m.tube([x, y + 0.12, z], [x, y + 0.15, z], 0.05, 0.045, 8, CREAM) }
const barrel = (m: Model, x: number, y: number, z: number, k = 1) => { m.tube([x, y, z - 0.3 * k], [x, y, z], 0.2 * k, 0.26 * k, 12, WOOD); m.tube([x, y, z], [x, y, z + 0.3 * k], 0.26 * k, 0.2 * k, 12, WOOD); for (const d of [-0.18, 0.18]) m.tube([x, y, z + (d - 0.025) * k], [x, y, z + (d + 0.025) * k], 0.245 * k, 0.245 * k, 12, IRON); m.box(x - 0.025, y - 0.12 * k, z + 0.29 * k, 0.05, 0.05, 0.1, GOLD) }
const stool = (m: Model, x: number, z: number, c: RGB) => { for (const a of [0.6, 2.7, 4.8]) m.tube([x + Math.cos(a) * 0.17, 0, z + Math.sin(a) * 0.17], [x + Math.cos(a) * 0.1, 0.36, z + Math.sin(a) * 0.1], 0.028, 0.028, 4, DARK); m.tube([x, 0.36, z], [x, 0.42, z], 0.21, 0.21, 11, c) }

export const HOMES: PieceArt[] = [
  ...SMITH_ART.map((c, n) => ({ piece: `work ${n}`, model: () => callingModel(c) })), ...ELDER_ART.map((c, n) => ({ piece: `kept ${n}`, model: () => callingModel(c) })),
  ...HOBBY_ART.map((_, n) => ({ piece: `hobby ${n}`, model: () => hobbyModel(n) })),
  { piece: 'hall ring', model: ringModel }, { piece: 'inn lounge', model: loungeModel },
  { piece: 'inn bar', model: (region, seed) => {
    const m = new Model(), r = rng(seed + 2), [c, ink] = cloth(region), k = 1.95
    m.box(-k, 0, -0.26, k * 2, 0.72, 0.54, WOOD); for (let i = 0; i < 6; i++) m.box(-k + 0.08 + i * 0.64, 0.12, 0.28, 0.56, 0.46, 0.02, lit(DARK, 1.15)); m.box(-k - 0.06, 0.72, -0.34, k * 2 + 0.12, 0.08, 0.7, DARK); m.tube([-k, 0.16, 0.4], [k, 0.16, 0.4], 0.03, 0.03, 6, GOLD)
    for (const x of [-1.5, -0.9, 0.95, 1.4]) mug(m, x, 0.8, 0.06 + r() * 0.12); m.tube([1.72, 0.8, -0.05], [1.72, 0.86, -0.05], 0.16, 0.17, 10, CREAM); m.soft(1.72, 0.9, -0.05, 0.14, 0.09, 0.12, hex('#d8a05a'), r); candle(m, -0.4, 0.8, 0.14, 0.14)
    // Kegs behind, plates over them, and the keys to the rooms.
    const z = -1.72; m.box(-k, 0, z - 0.3, k * 2, 0.24, 0.66, DARK); for (const x of [-1.5, -0.86, -0.22]) barrel(m, x, 0.52, z); barrel(m, -1.18, 0.98, z); barrel(m, -0.54, 0.98, z)
    m.box(0.25, 0.24, z - 0.3, 1.7, 1.5, 0.08, DARK); for (let j = 0; j < 3; j++) { m.box(0.25, 0.55 + j * 0.46, z - 0.26, 1.7, 0.05, 0.3, WOOD); for (let u = 0.34; u < 1.8; u += 0.2) { const t = r(); if (t < 0.6) m.tube([u, 0.6 + j * 0.46, z - 0.1], [u, 0.76 + j * 0.46 + r() * 0.1, z - 0.1], 0.055, 0.035, 7, some(r, [hex('#5a8a6a'), hex('#8a4a3a'), hex('#c8a050'), hex('#4a6a8a')])); else if (t < 0.85) mug(m, u, 0.6 + j * 0.46, z - 0.1) } }
    m.box(-1.75, 1.42, z - 0.3, 1.7, 0.5, 0.05, lit(c, 0.9)); for (let i = 0; i < 6; i++) { const x = -1.55 + i * 0.27; m.box(x, 1.75, z - 0.25, 0.04, 0.04, 0.04, GOLD); if (i !== 2) { m.tube([x + 0.02, 1.75, z - 0.21], [x + 0.02, 1.6, z - 0.21], 0.012, 0.012, 4, STEEL); m.box(x, 1.55, z - 0.22, 0.05, 0.06, 0.02, ink) } }
    return m } },
  { piece: 'inn table', model: (region, seed) => {
    const m = new Model(), r = rng(seed + 9), [c] = cloth(region)
    m.tube([0, 0, 0], [0, 0.06, 0], 0.4, 0.34, 10, DARK); m.tube([0, 0.06, 0], [0, 0.6, 0], 0.1, 0.1, 8, DARK); m.tube([0, 0.6, 0], [0, 0.68, 0], 0.88, 0.88, 20, WOOD); disc(m, 0, 0.684, 0, 0.62, c, undefined, 20, 0.62); disc(m, 0, 0.687, 0, 0.54, lit(c, 1.18), undefined, 20, 0.54)
    for (const [x, z] of [[-0.62, 0.2], [0.6, -0.25], [0.1, 0.66]]) mug(m, x, 0.68, z); candle(m, 0, 0.69, 0, 0.18); for (let i = 0; i < 5; i++) card(m, -0.32 + i * 0.13, 0.692 + i * 0.002, 0.3 + (r() - 0.5) * 0.1, i === 2 ? some(r, FRAMES) : null)
    for (const [x, z] of [[-1.3, 0], [1.3, 0], [0, 1.18]]) stool(m, x, z, lit(c, 0.85))
    return m } },
  { piece: 'inn nook', model: (region, seed) => {
    const m = new Model(), [c, ink] = cloth(region), r = rng(seed + 4)
    // A bed in an alcove of its own, with a curtain, a number and a nightlight.
    for (const s of [-1, 1]) m.box(s * 0.98 - 0.05, 0, -1.05, 0.1, 1.95, 1.9, lit(WOOD, 0.9)); m.box(-1.06, 1.95, -1.08, 2.12, 0.1, 0.5, DARK); m.box(-1.06, 1.95, 0.72, 2.12, 0.14, 0.14, DARK); m.box(-0.93, 0, -1.05, 1.86, 1.95, 0.05, lit(c, 0.55))
    m.box(-0.72, 0.1, -0.95, 1.44, 0.24, 1.62, DARK); m.box(-0.68, 0.34, -0.92, 1.36, 0.14, 1.56, CREAM); m.soft(0, 0.56, -0.68, 0.46, 0.11, 0.19, hex('#fffaf0'), r); for (let j = 0; j < 5; j++) for (let i = 0; i < 5; i++) m.box(-0.72 + i * 0.288, 0.47, -0.38 + j * 0.21, 0.282, 0.05 + r() * 0.012, 0.205, lit([c, ink, CREAM][(i + j * 2) % 3], 0.9 + r() * 0.14)); for (let j = 0; j < 5; j++) for (const s of [-1, 1]) m.box(s * 0.73 - 0.015, 0.24, -0.38 + j * 0.21, 0.03, 0.25, 0.205, lit(j % 2 ? c : ink, 0.85))
    m.tube([-0.95, 1.82, 0.78], [0.95, 1.82, 0.78], 0.02, 0.02, 5, GOLD); for (let i = 0; i < 5; i++) m.box(-0.93 + i * 0.075, 0.12, 0.74 + (i % 2) * 0.03, 0.075, 1.7, 0.05, lit(ink, i % 2 ? 0.85 : 1)); for (let i = 0; i < 3; i++) m.box(0.7 + i * 0.075, 0.12, 0.74 + (i % 2) * 0.03, 0.075, 1.7, 0.05, lit(ink, i % 2 ? 0.85 : 1))
    m.box(-0.14, 2.1, 0.74, 0.28, 0.26, 0.06, GOLD); candle(m, 0.82, 1.05, -0.8, 0.12); m.box(0.7, 1.0, -0.92, 0.24, 0.05, 0.24, DARK)
    return m } },
  { piece: 'study desk', model: (region, seed) => {
    const m = new Model(), r = rng(seed + 6), [c] = cloth(region)
    m.box(-1.3, 0, -0.42, 0.62, 0.64, 0.8, DARK); m.box(0.68, 0, -0.42, 0.62, 0.64, 0.8, DARK); for (const s of [-1.24, 0.74]) for (let i = 0; i < 3; i++) { m.box(s, 0.06 + i * 0.19, 0.38, 0.5, 0.16, 0.02, WOOD); m.box(s + 0.22, 0.12 + i * 0.19, 0.4, 0.06, 0.03, 0.02, GOLD) } m.box(-1.4, 0.64, -0.5, 2.8, 0.08, 0.98, WOOD); m.box(-0.85, 0.722, -0.36, 1.5, 0.006, 0.72, lit(c, 0.8))
    m.box(-0.42, 0.73, -0.2, 0.36, 0.04, 0.46, CREAM); m.box(-0.05, 0.73, -0.2, 0.36, 0.04, 0.46, CREAM); for (let i = 0; i < 6; i++) for (const x of [-0.37, 0]) m.box(x, 0.771, -0.14 + i * 0.06, 0.26 - r() * 0.1, 0.002, 0.014, INK)
    // Piles of rulebooks, a skull that is only a paperweight, a quill.
    for (const [x, n] of [[-1.1, 5], [1.05, 3]]) for (let i = 0; i < n; i++) m.box(x - 0.2 + (r() - 0.5) * 0.08, 0.72 + i * 0.09, -0.26 + (r() - 0.5) * 0.08, 0.4, 0.085, 0.3, lit(some(r, PACKS), 0.8)); m.tube([0.62, 0.72, 0.2], [0.62, 0.82, 0.2], 0.06, 0.05, 8, INK); m.tube([0.62, 0.8, 0.2], [0.78, 1.2, 0.12], 0.012, 0.035, 4, CREAM); m.soft(-0.68, 0.81, 0.22, 0.09, 0.09, 0.1, CREAM, r); candle(m, 0.98, 0.99, -0.12, 0.2); candle(m, -0.62, 0.72, -0.28, 0.24)
    for (let i = 0; i < 4; i++) card(m, 0.4 + (i % 2) * 0.2, 0.73, -0.24 + Math.floor(i / 2) * 0.24, some(r, FRAMES))
    return m } },
  { piece: 'study globe', model: region => {
    const m = new Model(), r = rng(31), sea = mix(accent(region), hex('#4a8ab0'), 0.6)
    for (const a of [0.5, 2.6, 4.7]) m.tube([Math.cos(a) * 0.34, 0, Math.sin(a) * 0.34], [0, 0.42, 0], 0.035, 0.05, 5, DARK); m.tube([0, 0.4, 0], [0, 0.52, 0], 0.07, 0.05, 7, DARK); m.soft(0, 0.98, 0, 0.44, 0.44, 0.44, sea, r); for (let i = 0; i < 8; i++) { const a = r() * 6.28, u = (r() - 0.5) * 1.2, q = Math.sqrt(1 - u * u * 0.8); m.soft(Math.cos(a) * 0.36 * q, 0.98 + u * 0.36, Math.sin(a) * 0.36 * q, 0.16, 0.13, 0.15, lit(some(r, [hex('#a8b858'), hex('#c8a868'), hex('#6a9a4a')]), 1), r, 0.12) }
    for (let i = 0; i < 20; i++) { const a = (i / 20) * 6.283, b = ((i + 1) / 20) * 6.283; m.tube([Math.cos(a) * 0.5, 0.98 + Math.sin(a) * 0.5, 0], [Math.cos(b) * 0.5, 0.98 + Math.sin(b) * 0.5, 0], 0.022, 0.022, 4, GOLD) }
    return m } },
  { piece: 'study telescope', model: region => {
    const m = new Model(), c = accent(region)
    for (const a of [1.2, 3.3, 5.4]) m.tube([Math.cos(a) * 0.42, 0, Math.sin(a) * 0.42], [0, 0.95, 0], 0.03, 0.03, 5, DARK); m.soft(0, 0.98, 0, 0.08, 0.08, 0.08, GOLD, () => 0.5); m.tube([-0.42, 0.72, 0.2], [0.1, 1.08, -0.06], 0.09, 0.11, 10, c); m.tube([0.1, 1.08, -0.06], [0.62, 1.44, -0.32], 0.13, 0.16, 10, lit(c, 1.12)); m.tube([0.6, 1.425, -0.31], [0.66, 1.468, -0.34], 0.18, 0.18, 10, GOLD); m.tube([-0.5, 0.665, 0.24], [-0.42, 0.72, 0.2], 0.06, 0.06, 8, GOLD)
    return m } },
  { piece: 'smithy fire', model: region => {
    const m = new Model(), stone = (STYLES[region] ?? STYLES[4]).stone, c = lit(hex(stone), 0.85), r = rng(7)
    m.box(-1.4, 0, -0.75, 2.8, 0.62, 1.3, c, 'brick'); m.box(-1.46, 0.62, -0.78, 2.92, 0.1, 1.38, lit(c, 1.2)); m.box(-1.0, 0.7, -0.5, 2, 0.03, 0.85, hex('#d8541c'), 'glow'); for (let i = 0; i < 26; i++) m.soft(-0.9 + r() * 1.8, 0.74, -0.42 + r() * 0.7, 0.1, 0.07, 0.09, r() < 0.6 ? hex('#3a2a2c') : hex('#a83a1c'), r, 0.2)
    for (const s of [-1, 1]) m.box(s * 1.28 - 0.1, 0.72, -0.72, 0.2, 0.95, 0.24, c, 'brick'); m.quad([-1.45, 1.6, 0.35], [1.45, 1.6, 0.35], [0.6, 2.45, -0.3], [-0.6, 2.45, -0.3], IRON); for (const s of [-1, 1]) { const a: V3 = [s * 1.45, 1.6, 0.35], b: V3 = [s * 1.45, 1.6, -0.75], d: V3 = [s * 0.6, 2.45, -0.75], e: V3 = [s * 0.6, 2.45, -0.3]; if (s > 0) m.quad(a, b, d, e, lit(IRON, 0.85)); else m.quad(b, a, e, d, lit(IRON, 0.85)) } m.box(-0.6, 2.45, -0.75, 1.2, 1.2, 0.45, c, 'brick'); m.box(-1.48, 1.54, 0.3, 2.96, 0.09, 0.08, GOLD)
    // The bellows.
    m.tube([1.62, 0.5, 0.35], [1.62, 0.62, 0.35], 0.3, 0.3, 10, DARK); m.tube([1.62, 0.62, 0.35], [1.62, 0.86, 0.35], 0.26, 0.3, 10, hex('#8a4a32')); m.tube([1.62, 0.86, 0.35], [1.62, 0.92, 0.35], 0.32, 0.32, 10, DARK); m.box(1.36, 0, 0.1, 0.52, 0.5, 0.5, DARK); m.tube([-0.5, 0.78, 0.1], [-0.2, 0.86, 0.95], 0.02, 0.02, 4, STEEL)
    return m } },
  { piece: 'smithy anvil', model: () => {
    const m = new Model()
    m.tube([0, 0, 0], [0, 0.4, 0], 0.36, 0.32, 11, WOOD); m.tube([0, 0.12, 0], [0, 0.18, 0], 0.365, 0.36, 11, IRON); m.box(-0.24, 0.4, -0.17, 0.48, 0.08, 0.34, IRON); m.box(-0.14, 0.48, -0.1, 0.28, 0.14, 0.2, IRON); m.box(-0.36, 0.62, -0.18, 0.72, 0.15, 0.36, STEEL); m.tube([0.36, 0.7, 0], [0.66, 0.74, 0], 0.1, 0.02, 8, STEEL); m.box(-0.3, 0.78, -0.03, 0.56, 0.03, 0.07, hex('#ff8a3a'), 'glow'); m.box(0.2, 0.775, 0.05, 0.12, 0.1, 0.2, IRON); m.tube([0.26, 0.82, 0.2], [0.34, 0.86, 0.6], 0.02, 0.02, 5, DARK)
    return m } },
  { piece: 'smithy rack', model: region => {
    const m = new Model(), r = rng(region + 3), c = accent(region)
    m.box(-1, 0, -0.3, 2, 0.12, 0.4, DARK); for (const y of [0.7, 1.55]) m.box(-1, y, -0.3, 2, 0.09, 0.08, DARK); for (const x of [-1, 0.92]) m.box(x, 0, -0.3, 0.08, 2.0, 0.1, DARK)
    for (let i = 0; i < 6; i++) { const x = -0.78 + i * 0.31, t = i % 3; if (t === 0) { m.box(x - 0.03, 0.35, -0.2, 0.06, 1.15, 0.02, lit(STEEL, 1.35)); m.tri([x - 0.03, 1.5, -0.18], [x + 0.03, 1.5, -0.18], [x, 1.62, -0.18], lit(STEEL, 1.35)); m.box(x - 0.12, 0.33, -0.22, 0.24, 0.05, 0.06, GOLD); m.box(x - 0.02, 0.14, -0.2, 0.04, 0.2, 0.04, c) } else if (t === 1) { m.tube([x, 0.12, -0.16], [x, 1.75, -0.2], 0.022, 0.022, 5, WOOD); m.quad([x, 1.35, -0.16], [x + 0.2, 1.3, -0.16], [x + 0.22, 1.75, -0.16], [x, 1.7, -0.16], STEEL) } else { disc(m, x, 1.12, -0.18, 0.25, IRON); disc(m, x, 1.12, -0.17, 0.21, i % 2 ? c : CREAM); disc(m, x, 1.12, -0.16, 0.07, GOLD) } }
    void r
    return m } },
  { piece: 'smithy bench', model: region => {
    const m = new Model(), r = rng(region + 13)
    m.box(-0.4, 0.6, -1.35, 0.8, 0.1, 2.7, WOOD); for (const z of [-1.25, 1.1]) for (const x of [-0.34, 0.24]) m.box(x, 0, z, 0.1, 0.6, 0.12, DARK); m.box(-0.36, 0.2, -1.2, 0.7, 0.05, 2.4, DARK); for (let i = 0; i < 6; i++) m.box(-0.3 + r() * 0.2, 0.25 + (i > 3 ? 0.1 : 0), -1.05 + (i % 4) * 0.52, 0.4, 0.1, 0.42, lit(hex('#b87838'), 0.8 + r() * 0.4))
    m.box(-0.05, 0.7, 0.75, 0.3, 0.2, 0.2, IRON); m.box(-0.15, 0.78, 0.9, 0.4, 0.1, 0.07, STEEL); m.tube([0.06, 0.7, -0.9], [0.06, 0.95, -0.9], 0.15, 0.17, 9, STEEL); m.tube([0, 0.73, -0.45], [0.2, 0.74, 0.0], 0.02, 0.02, 4, WOOD); m.box(0.12, 0.71, -0.02, 0.18, 0.08, 0.09, STEEL); for (let i = 0; i < 5; i++) m.box(-0.2 + r() * 0.3, 0.7, 0.15 + r() * 0.4, 0.05, 0.02, 0.05, GOLD)
    return m } },
  { piece: 'chapel altar', model: (region, seed) => {
    const m = new Model(), s = STYLES[region] ?? STYLES[4], [c, ink] = cloth(region), r = rng(seed)
    // A great round window in the land's color, what the land is about in the middle of it, and an altar with a card on it.
    const x = 0, y = 1.95, z = -0.92, glass = lit(mix(hex(COLOR_ACCENT[region]), hex('#5a4a5a'), 0.18), 0.9)
    m.tube([x, y, z - 0.05], [x, y, z + 0.03], 1.16, 1.16, 28, hex(s.beam)); for (let i = 0; i < 16; i++) { const a = (i / 16) * 6.283, b = ((i + 0.9) / 16) * 6.283, p = (a: number, k: number): V3 => [x + Math.cos(a) * k, y + Math.sin(a) * k, z + 0.04]; m.quad(p(a, 0.62), p(a, 1.04), p(b, 1.04), p(b, 0.62), lit(i % 2 ? glass : mix(glass, ink, 0.45), 0.85), 'glow') } disc(m, x, y, z + 0.045, 0.57, mix(glass, CREAM, 0.35), 'glow', 20)
    const sign = lit(glass, 0.35), Z = z + 0.05
    if (region === 0) { disc(m, x, y, Z, 0.2, sign); for (let i = 0; i < 8; i++) { const a = (i / 8) * 6.283; m.tri([x + Math.cos(a - 0.2) * 0.24, y + Math.sin(a - 0.2) * 0.24, Z], [x + Math.cos(a) * 0.48, y + Math.sin(a) * 0.48, Z], [x + Math.cos(a + 0.2) * 0.24, y + Math.sin(a + 0.2) * 0.24, Z], sign) } }
    else if (region === 1) { disc(m, x, y - 0.12, Z, 0.26, sign); m.tri([x - 0.23, y, Z], [x + 0.23, y, Z], [x + 0.03, y + 0.48, Z], sign) }
    else if (region === 2) { disc(m, x, y + 0.08, Z, 0.3, sign); m.box(x - 0.18, y - 0.36, Z - 0.005, 0.36, 0.22, 0.005, sign); for (const q of [-1, 1]) disc(m, x + q * 0.12, y + 0.06, Z + 0.004, 0.08, CREAM, 'glow', 10) }
    else if (region === 3) { m.tri([x - 0.3, y - 0.3, Z], [x + 0.3, y - 0.3, Z], [x - 0.02, y + 0.5, Z], sign); m.tri([x - 0.42, y - 0.28, Z], [x, y - 0.3, Z], [x - 0.3, y + 0.26, Z], sign); m.tri([x, y - 0.3, Z], [x + 0.42, y - 0.28, Z], [x + 0.32, y + 0.2, Z], sign) }
    else if (region === 4) { m.box(x - 0.06, y - 0.44, Z - 0.005, 0.12, 0.4, 0.005, sign); for (const [u, v, k] of [[0, 0.2, 0.24], [-0.2, 0.02, 0.18], [0.2, 0.02, 0.18]]) disc(m, x + u, y + v, Z, k, sign) }
    else { for (let i = 0; i < 4; i++) { const a = (i / 4) * 6.283; m.tri([x + Math.cos(a - 0.5) * 0.14, y + Math.sin(a - 0.5) * 0.14, Z], [x + Math.cos(a) * 0.48, y + Math.sin(a) * 0.48, Z], [x + Math.cos(a + 0.5) * 0.14, y + Math.sin(a + 0.5) * 0.14, Z], sign) } disc(m, x, y, Z, 0.15, sign) }
    const stone = lit(hex(s.stone), 1.08); m.box(-1.5, 0, -0.6, 3, 0.14, 1.35, stone, 'brick'); m.box(-0.95, 0.14, -0.3, 1.9, 0.62, 0.62, stone); m.box(-1.05, 0.76, -0.38, 2.1, 0.08, 0.78, lit(stone, 1.12)); m.box(-0.42, 0.845, -0.39, 0.84, 0.012, 0.8, c); m.quad([-0.42, 0.42, 0.415], [0.42, 0.42, 0.415], [0.42, 0.85, 0.415], [-0.42, 0.85, 0.415], c); m.tri([-0.42, 0.42, 0.415], [0, 0.22, 0.415], [0.42, 0.42, 0.415], c); disc(m, 0, 0.58, 0.42, 0.12, ink)
    m.box(-0.2, 0.86, -0.1, 0.4, 0.04, 0.34, GOLD); card(m, 0, 0.9, 0.07, FRAMES[region < 5 ? region : 5], false, 1.5); for (const q of [-1, 1]) for (let i = 0; i < 3; i++) candle(m, q * (0.62 + i * 0.13), 0.84, 0.0 + (i % 2) * 0.14, 0.12 + r() * 0.18, CREAM, region === 2 ? hex('#a8f07a') : FLAME)
    return m } },
  { piece: 'chapel pew', model: region => {
    const m = new Model(), s = STYLES[region] ?? STYLES[4], w = lit(mix(hex(s.beam), WOOD, 0.4), 1), [c] = cloth(region)
    m.box(-1.3, 0.3, -0.2, 2.6, 0.07, 0.44, w); m.box(-1.3, 0.36, 0.2, 2.6, 0.5, 0.07, lit(w, 0.9)); m.box(-1.32, 0.84, 0.17, 2.64, 0.06, 0.13, lit(w, 1.25)); for (const x of [-1.34, 1.24]) { m.box(x, 0, -0.24, 0.1, 0.62, 0.54, lit(w, 0.8)) } m.box(-1.1, 0.37, -0.16, 2.2, 0.05, 0.34, c); for (const x of [-0.7, 0.45]) m.box(x, 0.42, -0.08, 0.2, 0.05, 0.16, hex('#7a2f34'))
    return m } },
  { piece: 'chapel bell', model: () => {
    const m = new Model(), r = rng(3)
    for (const s of [-1, 1]) { m.tube([s * 0.5, 0, 0.25], [s * 0.1, 2.3, 0], 0.05, 0.05, 5, DARK); m.tube([s * 0.5, 0, -0.25], [s * 0.1, 2.3, 0], 0.05, 0.05, 5, DARK) } m.box(-0.3, 2.26, -0.07, 0.6, 0.12, 0.14, DARK); m.tube([0, 1.62, 0], [0, 2.02, 0], 0.32, 0.16, 14, hex('#d8a040')); m.tube([0, 1.56, 0], [0, 1.63, 0], 0.36, 0.33, 14, GOLD); m.soft(0, 2.04, 0, 0.16, 0.1, 0.16, hex('#d8a040'), r); m.soft(0, 1.52, 0, 0.07, 0.08, 0.07, IRON, r); m.tube([0, 1.46, 0], [0.04, 0.5, 0.05], 0.016, 0.016, 4, CREAM); m.soft(0.04, 0.48, 0.05, 0.05, 0.08, 0.05, hex('#c8483a'), r)
    return m } },
  { piece: 'hall table', model: (region, seed) => {
    const m = new Model(), r = rng(seed + region + 5), [c, ink] = cloth(region)
    for (const x of [-0.95, 0.83]) for (const z of [-0.42, 0.3]) m.box(x, 0, z, 0.12, 0.62, 0.12, DARK); m.box(-1.08, 0.62, -0.54, 2.16, 0.08, 1.08, WOOD); m.box(-0.98, 0.7, -0.46, 0.94, 0.008, 0.92, c); m.box(0.04, 0.7, -0.46, 0.94, 0.008, 0.92, lit(ink, 0.8)); game(m, 0, 0.71, 0, r, true); for (const s of [-1, 1]) stool(m, s * 1.5, 0, lit(c, 0.85))
    return m } },
  { piece: 'hall board', model: (region, seed) => {
    const m = new Model(), r = rng(seed + 8), [c, ink] = cloth(region)
    m.box(-1.7, 0.7, -0.4, 3.4, 1.65, 0.07, DARK); m.box(-1.6, 0.78, -0.34, 3.2, 1.49, 0.02, hex('#2f4038')); const word = 'TODAY'; letters(m, word, -long(word, 0.04) / 2, 1.95, -0.315, 0.04, CREAM); for (let i = 0; i < 4; i++) { const y = 1.72 - i * 0.24; m.box(-1.4, y, -0.318, 0.6 + r() * 0.4, 0.05, 0.004, CREAM); m.box(0.1, y, -0.318, 0.6 + r() * 0.4, 0.05, 0.004, CREAM); for (let k = 0; k < 2; k++) for (let n = 0; n < Math.floor(r() * 4); n++) m.box(-0.22 + k * 1.42 + n * 0.06, y - 0.03, -0.318, 0.018, 0.12, 0.004, ink) }
    for (const s of [-1, 1]) { m.quad([s * 1.95 - 0.2, 0.95, -0.36], [s * 1.95 + 0.2, 0.95, -0.36], [s * 1.95 + 0.2, 2.35, -0.36], [s * 1.95 - 0.2, 2.35, -0.36], c); m.tri([s * 1.95 - 0.2, 0.95, -0.36], [s * 1.95, 0.72, -0.36], [s * 1.95 + 0.2, 0.95, -0.36], c); disc(m, s * 1.95, 1.7, -0.35, 0.12, ink) }
    return m } },
  { piece: 'hall dummy', model: region => {
    const m = new Model(), r = rng(4), [c, ink] = cloth(region)
    m.tube([0, 0, 0], [0, 0.07, 0], 0.4, 0.36, 10, DARK); m.tube([0, 0.05, 0], [0, 1.55, 0], 0.06, 0.05, 6, WOOD); m.tube([-0.55, 1.15, 0], [0.55, 1.15, 0], 0.045, 0.045, 6, WOOD); m.soft(0, 0.95, 0, 0.27, 0.36, 0.22, STRAW, r, 0.1); m.soft(0, 1.5, 0, 0.19, 0.2, 0.18, STRAW, r, 0.1); m.tube([0, 1.62, 0], [0, 1.7, 0], 0.24, 0.2, 10, IRON); m.soft(0, 1.7, 0, 0.19, 0.12, 0.19, IRON, r); for (const [k, col] of [[0.16, c], [0.1, ink], [0.05, c]] as [number, RGB][]) disc(m, 0, 0.98, 0.225 + (0.17 - k) * 0.06, k, col); for (const s of [-1, 1]) m.box(s * 0.07 - 0.018, 1.5, 0.17, 0.036, 0.036, 0.02, INK)
    // Somebody has left their sword in it.
    m.tube([0.1, 1.1, 0.12], [0.42, 1.42, 0.55], 0.022, 0.022, 4, STEEL); m.box(0.36, 1.34, 0.46, 0.16, 0.05, 0.16, GOLD)
    return m } },
  { piece: 'hall rack', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 12)
    m.box(-0.95, 0, -0.35, 1.9, 1.5, 0.05, DARK); for (const x of [-0.95, 0.87]) m.box(x, 0, -0.35, 0.08, 1.5, 0.46, DARK); for (let j = 0; j < 3; j++) { m.box(-0.9, 0.04 + j * 0.48, -0.32, 1.8, 0.05, 0.42, WOOD); row(m, -0.82, 0.09 + j * 0.48, -0.22, 1.64, r, PACKS, 0.28, 0.32) } m.box(-1, 1.5, -0.38, 2, 0.07, 0.52, WOOD); m.tube([0, 1.57, -0.1], [0, 1.62, -0.1], 0.14, 0.1, 9, GOLD); m.tube([0, 1.62, -0.1], [0, 1.72, -0.1], 0.03, 0.03, 6, GOLD); m.tube([0, 1.72, -0.1], [0, 1.95, -0.1], 0.08, 0.18, 10, GOLD)
    return m } },
]
