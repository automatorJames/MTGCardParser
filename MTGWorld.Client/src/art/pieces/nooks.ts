import { hash2, rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { bent, disc } from '../nooks/dry.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { PieceArt } from './index.ts'

// The insides of the three nooks one can go into (world/rooms/nooks.ts): where the moon sleeps, the grotto behind the
// waterfall, and the house in the oak.

type V3 = [number, number, number]
const GOLD = hex('#e2b33c'), CREAM = hex('#f2e9d4'), WOOD = hex('#8a6440'), DARK = hex('#2a2230'), SILVER = hex('#d4def0'), IRON = hex('#4b4a55')

/** A cave: a floor of worn stone, and rock all round it, low toward whoever looks in, with the way out in the middle of the south. */
export function caveShell(w: number, h: number, floor: RGB, rock: RGB, seed: number, hang = true): Model {
  const m = new Model(), r = rng(seed)
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const c = lit(floor, 0.88 + hash2(x, y, seed) * 0.22); m.box(x + 0.01, -0.12, y + 0.01, 0.98, 0.12 + hash2(y, x, seed) * 0.025, 0.98, c) }
  m.box(-0.5, -0.2, -0.5, w + 1, 0.12, h + 1, lit(rock, 0.5))
  const lump = (x: number, y: number, z: number, s: number, tall: number, f = 1) => m.soft(x, y, z, s, tall, s * 0.85, lit(rock, f * (0.86 + r() * 0.26)), r, 0.32, undefined, 22)
  for (let x = 0.2; x < w; x += 0.95) { lump(x, 1.0, 0.25, 0.85, 1.5 + r() * 0.9, 0.86); lump(x + 0.4, 0.2, 0.62, 0.55, 0.6 + r() * 0.5) }
  for (let z = 0.9; z < h - 0.4; z += 0.9) for (const s of [0, 1]) { const low = 1 - (z / h) * 0.62; lump(s ? w - 0.2 : 0.2, 0.3, z, 0.72, (1.3 + r() * 0.7) * low, 0.92) }
  for (let x = 0.5; x < w; x += 0.9) if (Math.abs(x - w / 2) > 1.15) lump(x, 0, h - 0.15, 0.55, 0.32 + r() * 0.16, 0.95)
  // What hangs from above, as far as one can see that.
  if (hang) for (let i = 0; i < w * 1.5; i++) { const x = 0.8 + r() * (w - 1.6), l = 0.4 + r() * 0.75; m.tube([x, 2.75, 0.75 + r() * 0.35], [x, 2.75 - l, 0.8 + r() * 0.3], 0.13 + r() * 0.07, 0, 6, lit(rock, 0.95 + r() * 0.3)) }
  for (let i = 0; i < 9; i++) { const s = i % 2, z = 1.5 + r() * (h - 3), x = s ? w - 1.15 - r() * 0.3 : 1.15 + r() * 0.3; m.tube([x, 0, z], [x, 0.25 + r() * 0.35, z], 0.13, 0.01, 6, lit(rock, 1.05 + r() * 0.2)) }
  return m
}
/** The inside of a hollow tree: round walls of rings and grain, a floor of roots' ends sawn flat, and a landing that goes round. */
export function hollowShell(w: number, h: number): Model {
  const m = new Model(), r = rng(14), wood = hex('#a87c50'), deep = hex('#7a5535'), cx = w / 2
  for (let i = 9; i > 0; i--) { const k = i / 9; m.tube([cx, -0.1, h / 2 + 0.1], [cx, 0.001 + (9 - i) * 0.0015, h / 2 + 0.1], (w / 2 + 0.1) * k, (w / 2 + 0.1) * k, 28, lit(i % 2 ? hex('#c39a68') : hex('#b0865a'), 0.92 + r() * 0.08)) }
  m.box(-0.2, -0.16, -0.2, w + 0.4, 0.1, h + 0.4, lit(deep, 0.6))
  // The walls lean in as they go up, as a trunk does, and are lowest where one looks in.
  const n = 34, at = (i: number, y: number): V3 => { const a = Math.PI * (0.86 + (i / n) * 1.28), k = 1 - y * 0.035; return [cx + Math.cos(a) * (w / 2 - 0.55) * k * 1.03, y, h / 2 + 0.25 + Math.sin(a) * (h / 2 - 0.35) * k] }
  for (let i = 0; i < n; i++) {
    const side = Math.abs(i + 0.5 - n / 2) / (n / 2), top = 2.75 - Math.max(0, side - 0.55) * 4.4, c = lit(wood, 0.8 + ((i * 7) % 5) * 0.055)
    for (let y = 0; y < top; y += 0.5) { const Y = Math.min(top, y + 0.5); m.quad(at(i + 1, y), at(i, y), at(i, Y), at(i + 1, Y), lit(c, 1 - (y / 3) * 0.12)); m.quad(at(i, y), at(i + 1, y), at(i + 1, Y), at(i, Y), lit(deep, 0.7)) }
    const p = at(i, 0), q = at(i, top); m.tube(p, q, 0.055, 0.04, 5, lit(deep, 0.9 + r() * 0.25)); m.tube(at(i, top), at(i + 1, top), 0.08, 0.08, 5, lit(wood, 1.18))
  }
  // Knots; a round window with the green of leaves in it; a rug that was somebody's scarf; and a mat.
  for (const [i, y] of [[9, 2.0], [25, 1.9]] as const) { const p = at(i + 0.5, y); m.soft(p[0], p[1], p[2] + 0.02, 0.2, 0.2, 0.06, deep, r); m.soft(p[0], p[1], p[2] + 0.07, 0.11, 0.11, 0.05, lit(deep, 0.7), r) }
  for (let i = 0; i < 16; i++) { const x = cx - 2.0 + i * 0.25; m.box(x, 0.015, h * 0.6, 0.26, 0.02, 0.62, hex(['#c9553c', '#e6c25a', '#4f86a8', '#e8dcc4'][i % 4])) }
  for (let i = 0; i < 8; i++) for (const x of [cx - 2.12, cx + 2.0]) m.box(x, 0.015, h * 0.6 + 0.03 + i * 0.075, 0.12, 0.015, 0.03, CREAM)
  m.box(cx - 0.55, 0.012, h - 1.05, 1.1, 0.025, 0.5, hex('#8a6a3c'))
  // Shoes by the door: all left ones.
  for (let i = 0; i < 6; i++) { const x = i < 3 ? cx - 1.9 + i * 0.32 : cx + 0.95 + (i - 3) * 0.34, z = h - 1.25 + (i % 2) * 0.1, c = hex(['#7a4a2c', '#3f6f9a', '#b8404a', '#5f8a4a', '#4a4452', '#d9a23c'][i]); m.soft(x, 0.06, z + 0.08, 0.075, 0.065, 0.14, c, r); m.tube([x, 0.05, z - 0.02], [x, 0.17 + (i % 3) * 0.06, z - 0.03], 0.065, 0.075, 8, lit(c, 0.92)) }
  return m
}

/** The moon, as big as a cartwheel, with the marks on it that it has: it is not in the pool's own model, as it goes out. */
export function moonModel(): Model {
  const m = new Model(), r = rng(28), pale = hex('#f4f6ff')
  m.tube([0, -0.1, 0], [0, 0.0, 0], 0.98, 1.02, 40, pale, 'glow')
  for (const [x, z, s] of [[-0.34, -0.3, 0.27], [0.2, -0.42, 0.18], [0.42, 0.1, 0.23], [-0.12, 0.28, 0.2], [-0.56, 0.22, 0.12], [0.18, 0.62, 0.1], [0.05, -0.05, 0.09]]) m.tube([x, 0.0, z], [x, 0.004, z], s, s, 14, mix(hex('#cdd6f2'), pale, r() * 0.35), 'glow')
  return m
}

const jar = (m: Model, x: number, y: number, z: number, c: RGB) => { m.tube([x, y, z], [x, y + 0.2, z], 0.075, 0.075, 8, c); m.tube([x, y + 0.2, z], [x, y + 0.24, z], 0.05, 0.05, 8, WOOD) }
const label = (m: Model, x: number, y: number, z: number) => m.box(x, y, z, 0.13, 0.075, 0.008, CREAM)

export const NOOKPIECES: PieceArt[] = [
  { piece: 'moonpool', model: () => {
    const m = new Model(), r = rng(9), stone = hex('#8f93b0')
    m.tube([0, 0.005, 0], [0, 0.04, 0], 1.72, 1.72, 32, hex('#141c3e')); for (let i = 0; i < 24; i++) { const a = (i / 24) * 6.283, s = 0.19 + r() * 0.08; m.soft(Math.cos(a) * 1.78, 0.04, Math.sin(a) * 1.3 * 1.08, s * 1.25, s * 0.75, s, lit(stone, 0.84 + r() * 0.3), r, 0.2) }
    // Night flowers round it, which are open by day here.
    for (let i = 0; i < 9; i++) { const a = 0.4 + i * 0.72, x = Math.cos(a) * 2.15, z = Math.sin(a) * 1.72; m.tube([x, 0, z], [x + 0.03, 0.22, z], 0.014, 0.012, 4, hex('#5f8f8a')); for (let k = 0; k < 5; k++) m.soft(x + 0.03 + Math.cos(k * 1.257) * 0.05, 0.25, z + Math.sin(k * 1.257) * 0.05, 0.04, 0.02, 0.04, hex('#dfe6ff'), r); m.soft(x + 0.03, 0.265, z, 0.022, 0.02, 0.022, GOLD, r) }
    return m
  } },
  { piece: 'moonchair', model: () => {
    const m = new Model(), r = rng(4), blue = hex('#5f6da8')
    m.tube([0, 0, 0], [0, 0.5, 0], 0.05, 0.05, 6, SILVER); disc(m, 0, 0.5, 0, 0.42, 0.05, lit(blue, 1.1), 16); disc(m, 0, 0.55, 0, 0.3, 0.01, CREAM, 14); disc(m, 0, 0, 0, 0.22, 0.05, SILVER)
    // The clock, the full glass, and a nightcap made for something round.
    m.tube([-0.16, 0.7, -0.03], [-0.16, 0.7, 0.05], 0.12, 0.12, 14, SILVER); m.tube([-0.16, 0.7, 0.05], [-0.16, 0.7, 0.056], 0.095, 0.095, 14, CREAM); m.box(-0.166, 0.7, 0.056, 0.012, 0.07, 0.006, DARK); m.box(-0.2, 0.694, 0.056, 0.045, 0.012, 0.006, DARK); for (const s of [-1, 1]) m.soft(-0.16 + s * 0.08, 0.82, 0.01, 0.045, 0.04, 0.045, GOLD, r)
    m.tube([0.17, 0.56, 0.12], [0.17, 0.74, 0.12], 0.045, 0.06, 9, hex('#bfe0f0')); m.tube([0.17, 0.72, 0.12], [0.17, 0.745, 0.12], 0.058, 0.06, 9, hex('#eaf8ff'))
    for (const [x, c, s] of [[-0.24, '#c9d4f0', 1], [0.08, '#c9d4f0', 1.35]] as const) { m.soft(x, 0.05, 0.6, 0.1 * s, 0.05, 0.16 * s, hex(c), r); m.soft(x, 0.08, 0.54, 0.055 * s, 0.03, 0.07 * s, hex('#8f9ccc'), r) }
    // A stand, for what it wears to work: a cloud, a halo for frosty nights, and a scarf.
    m.tube([-0.85, 0, -0.15], [-0.85, 1.65, -0.15], 0.035, 0.03, 6, SILVER); disc(m, -0.85, 0, -0.15, 0.2, 0.05, SILVER); for (const s of [-1, 1]) m.tube([-0.85, 1.45, -0.15], [-0.85 + s * 0.26, 1.58, -0.1], 0.025, 0.02, 5, SILVER)
    bent(m, t => [-1.11 + Math.cos(t * 6.283) * 0.17, 1.38 + Math.sin(t * 6.283) * 0.17, -0.06], 0.02, 0.02, 14, 5, () => hex('#fff2c0')); for (const [x, y, s] of [[-0.6, 1.4, 0.15], [-0.48, 1.36, 0.12], [-0.7, 1.35, 0.11]]) m.soft(x, y, -0.06, s, s * 0.8, s * 0.7, hex('#eef2ff'), r)
    m.box(-0.9, 0.85, -0.12, 0.1, 0.62, 0.03, hex('#b05a7a')); m.box(-0.9, 0.95, -0.115, 0.1, 0.06, 0.032, CREAM); m.box(-0.9, 1.15, -0.115, 0.1, 0.06, 0.032, CREAM)
    return m
  } },
  { piece: 'loosestone', model: () => { const m = new Model(), r = rng(3); m.soft(0, 0.12, 0, 0.34, 0.2, 0.28, hex('#a9aecc'), r, 0.22, undefined, 20); m.soft(0.4, 0.05, 0.16, 0.14, 0.1, 0.12, hex('#7f84a2'), r, 0.2); m.soft(-0.36, 0.04, 0.12, 0.1, 0.07, 0.1, hex('#7f84a2'), r, 0.2); return m } },
  { piece: 'grottopool', model: () => { const m = new Model(), r = rng(19); m.tube([0, 0.004, 0], [0, 0.035, 0], 1.25, 1.25, 26, hex('#123c48')); for (let i = 0; i < 18; i++) { const a = (i / 18) * 6.283, s = 0.17 + r() * 0.1; m.soft(Math.cos(a) * 1.32, 0.02, Math.sin(a) * 1.02, s * 1.2, s * 0.7, s, lit(hex('#6f6470'), 0.82 + r() * 0.35), r, 0.25) } return m } },
  { piece: 'glowwall', model: () => {
    const m = new Model(), r = rng(33), rock = hex('#7a6468')
    for (let j = 0; j < 4; j++) for (let i = 0; i < 5; i++) { const x = -1.2 + i * 0.6 + (j % 2) * 0.22, y = 0.22 + j * 0.42; m.soft(x, y, -0.05, 0.34, 0.24, 0.26, lit(rock, 0.84 + r() * 0.32), r, 0.24, undefined, 20) }
    return m
  } },
  { piece: 'mudbath', model: () => { const m = new Model(), r = rng(3); m.tube([0, 0, 0], [0, 0.05, 0], 0.98, 0.9, 20, hex('#7a4a34')); m.tube([0, 0.05, 0], [0, 0.07, 0], 0.8, 0.8, 20, hex('#a0603c')); for (let i = 0; i < 6; i++) m.soft(Math.cos(i * 1.1 + 0.4) * 0.85, 0.06, Math.sin(i * 1.1 + 0.4) * 0.6, 0.12, 0.06, 0.1, hex('#6a4030'), r); return m } },
  { piece: 'lostshelf', at: [0, 0], model: (_, seed) => {
    const m = new Model(), r = rng(seed + 5), z = -0.05
    m.box(-0.98, 0, z - 0.2, 1.96, 2.2, 0.05, lit(WOOD, 0.62)); for (const x of [-1, 0.93]) m.box(x, 0, z - 0.2, 0.07, 2.26, 0.42, lit(WOOD, 0.9)); m.box(-1.04, 2.24, z - 0.24, 2.08, 0.07, 0.5, lit(WOOD, 1.1))
    for (let j = 0; j < 4; j++) {
      const y = 0.06 + j * 0.54; m.box(-0.95, y - 0.05, z - 0.18, 1.9, 0.05, 0.4, WOOD)
      for (let i = 0; i < 5; i++) {
        const x = -0.76 + i * 0.38 + (r() - 0.5) * 0.06, k = (i * 3 + j * 5 + seed) % 11, c = hex(['#c23b4e', '#3f7fc0', '#e0b13c', '#6fae5a', '#b06fc0', '#d98a4a', '#5fa8a0'][(i + j * 2) % 7])
        // Umbrellas, hats, balls, keys, teeth, a bird cage: one of everything, as nobody loses two.
        if (k === 0) { m.tube([x, y, z], [x, y + 0.36, z], 0.02, 0.07, 6, c); m.tube([x, y + 0.36, z], [x, y + 0.42, z], 0.012, 0.012, 4, WOOD) }
        else if (k === 1) { disc(m, x, y, z, 0.17, 0.02, c); m.tube([x, y + 0.02, z], [x, y + 0.17, z], 0.11, 0.09, 10, c); m.tube([x, y + 0.03, z], [x, y + 0.06, z], 0.114, 0.112, 10, CREAM) }
        else if (k === 2) { m.soft(x, y + 0.13, z, 0.13, 0.13, 0.13, c, r); m.tube([x - 0.13, y + 0.13, z], [x + 0.13, y + 0.13, z], 0.03, 0.03, 5, CREAM) }
        else if (k === 3) { for (let q = 0; q < 7; q++) { const a = q * 0.9; m.tube([x + Math.cos(a) * 0.12, y, z + Math.sin(a) * 0.12], [x + Math.cos(a) * 0.12, y + 0.26, z + Math.sin(a) * 0.12], 0.008, 0.008, 3, GOLD); m.tube([x + Math.cos(a) * 0.12, y + 0.26, z + Math.sin(a) * 0.12], [x, y + 0.36, z], 0.008, 0.008, 3, GOLD) } disc(m, x, y, z, 0.13, 0.02, GOLD) }
        else if (k === 4) { for (let q = 0; q < 4; q++) m.box(x - 0.12 + q * 0.015, y + q * 0.055, z - 0.1, 0.24, 0.05, 0.18, lit(c, 0.8 + q * 0.14)) }
        else if (k === 5) { m.box(x - 0.13, y, z - 0.08, 0.26, 0.19, 0.18, hex('#9a6a42')); m.box(x - 0.03, y + 0.09, z + 0.1, 0.06, 0.05, 0.01, GOLD); bent(m, t => [x - 0.05 + t * 0.1, y + 0.19 + Math.sin(t * 3.14) * 0.05, z], 0.01, 0.01, 4, 4, () => DARK) }
        else if (k === 6) { m.soft(x, y + 0.11, z, 0.1, 0.11, 0.09, hex('#a87a50'), r); m.soft(x, y + 0.27, z, 0.08, 0.08, 0.08, hex('#a87a50'), r); for (const s of [-1, 1]) { m.soft(x + s * 0.06, y + 0.34, z, 0.03, 0.03, 0.02, hex('#8a6040'), r); m.box(x + s * 0.03 - 0.008, y + 0.275, z + 0.076, 0.016, 0.018, 0.008, DARK) } }
        else if (k === 7) { m.tube([x - 0.05, y + 0.16, z], [x - 0.05, y + 0.16, z + 0.03], 0.08, 0.08, 10, GOLD); m.box(x + 0.02, y + 0.145, z, 0.2, 0.03, 0.03, GOLD); m.box(x + 0.16, y + 0.09, z, 0.03, 0.06, 0.03, GOLD) }
        else if (k === 8) jar(m, x, y, z, c)
        else if (k === 9) { m.tube([x, y, z], [x, y + 0.06, z], 0.07, 0.03, 8, DARK); m.soft(x, y + 0.2, z, 0.12, 0.12, 0.12, hex('#4f86c0'), r); m.soft(x + 0.04, y + 0.22, z + 0.05, 0.08, 0.07, 0.08, hex('#6fae5a'), r) }
        else { m.box(x - 0.08, y, z, 0.05, 0.3, 0.05, c); m.box(x - 0.08, y, z, 0.2, 0.06, 0.05, c); m.box(x - 0.085, y + 0.2, z - 0.005, 0.06, 0.04, 0.06, CREAM) }
        label(m, x - 0.065, y - 0.075, z + 0.222)
      }
    }
    return m
  } },
  { piece: 'cubby', model: () => {
    const m = new Model()
    m.box(-0.46, 0, -0.34, 0.92, 1.95, 0.4, lit(WOOD, 0.85)); m.box(-0.5, 1.95, -0.38, 1, 0.07, 0.48, lit(WOOD, 1.15))
    for (let j = 0; j < 4; j++) for (let i = 0; i < 3; i++) { const x = -0.4 + i * 0.275, y = 0.72 + j * 0.3; m.box(x, y, 0.055, 0.24, 0.24, 0.012, DARK); m.box(x + 0.07, y - 0.045, 0.06, 0.1, 0.035, 0.012, GOLD); if ((i * 5 + j * 3) % 4 === 0 && !(i === 1 && j === 2)) { m.box(x + 0.03, y + 0.01, 0.06, 0.17, 0.11, 0.02, hex(['#f2e9d4', '#d9c49a', '#c9d8e6'][(i + j) % 3])) } }
    m.box(-0.4, 0.08, 0.055, 0.8, 0.5, 0.015, lit(WOOD, 1.08)); m.box(-0.06, 0.3, 0.07, 0.12, 0.04, 0.03, GOLD)
    return m
  } },
  { piece: 'backclock', model: () => {
    const m = new Model(), r = rng(1), c = hex('#7a4a30')
    m.box(-0.24, 0, -0.18, 0.48, 0.3, 0.36, lit(c, 0.9)); m.box(-0.19, 0.3, -0.14, 0.38, 1.0, 0.28, c); m.box(-0.13, 0.4, 0.142, 0.26, 0.8, 0.01, hex('#2c1c1c')); m.box(-0.26, 1.3, -0.2, 0.52, 0.56, 0.38, lit(c, 1.1)); m.gable(-0.3, 1.86, -0.22, 0.6, 0.42, 0.26, lit(c, 0.75), c)
    m.tube([0, 1.57, 0.18], [0, 1.57, 0.195], 0.2, 0.2, 18, CREAM); for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.283; m.box(Math.cos(a) * 0.165 - 0.01, 1.57 + Math.sin(a) * 0.165 - 0.01, 0.194, 0.02, 0.02, 0.006, DARK) } m.soft(0, 1.57, 0.2, 0.02, 0.02, 0.01, GOLD, r)
    return m
  } },
  { piece: 'tinytable', model: () => {
    const m = new Model(), r = rng(7)
    m.tube([0, 0, 0], [0, 0.36, 0], 0.07, 0.05, 7, WOOD); disc(m, 0, 0.36, 0, 0.56, 0.05, lit(WOOD, 1.15), 18); for (const [x, z] of [[-0.72, 0.1]]) { disc(m, x, 0.2, z, 0.17, 0.04, lit(WOOD, 1.05)); for (const a of [0.5, 2.6, 4.7]) m.tube([x + Math.cos(a) * 0.14, 0, z + Math.sin(a) * 0.14], [x + Math.cos(a) * 0.08, 0.2, z + Math.sin(a) * 0.08], 0.018, 0.018, 4, WOOD) }
    // A plate and a cup, the kettle, a lamp, and the great book, which is as big as whoever writes in it.
    disc(m, -0.3, 0.41, 0.12, 0.1, 0.012, CREAM); m.soft(-0.3, 0.435, 0.12, 0.055, 0.025, 0.045, hex('#d09a54'), r); m.tube([-0.12, 0.41, 0.3], [-0.12, 0.47, 0.3], 0.03, 0.04, 7, hex('#7fb0c8'))
    m.soft(-0.05, 0.5, -0.25, 0.12, 0.1, 0.12, hex('#b8604a'), r); m.tube([0.04, 0.5, -0.24], [0.17, 0.6, -0.2], 0.025, 0.015, 5, hex('#b8604a')); m.soft(-0.05, 0.61, -0.25, 0.025, 0.025, 0.025, DARK, r)
    for (const s of [-1, 1]) m.quad([0.27, 0.43, -0.05], [0.27 + s * 0.23, 0.46, -0.05], [0.27 + s * 0.23, 0.46, 0.27], [0.27, 0.43, 0.27], hex(s < 0 ? '#f7f0dc' : '#efe5cc')), m.quad([0.27, 0.43, 0.27], [0.27 + s * 0.23, 0.46, 0.27], [0.27 + s * 0.23, 0.46, -0.05], [0.27, 0.43, -0.05], hex('#f7f0dc')); for (let i = 0; i < 5; i++) for (const s of [-1, 1]) m.box(0.27 + (s < 0 ? -0.19 : 0.05), 0.463, 0 + i * 0.05, 0.14, 0.003, 0.012, IRON); m.tube([0.42, 0.47, 0.2], [0.55, 0.68, 0.1], 0.006, 0.012, 3, hex('#dfe8f4'))
    m.tube([0.05, 0.41, -0.42], [0.05, 0.55, -0.42], 0.05, 0.03, 7, GOLD); m.tube([0.05, 0.55, -0.42], [0.05, 0.68, -0.42], 0.05, 0.035, 7, hex('#ffe2a0'), 'glow')
    return m
  } },
]

/** What sleeps in the warm mud, curled up nose to tail; its head, its tail's end and its breath are for whoever moves them. */
export function dozerModel(): { body: Model; head: Model; wing: Model } {
  const body = new Model(), head = new Model(), wing = new Model(), r = rng(6), c = hex('#e07a4a'), belly = hex('#f6cf94')
  bent(body, t => { const a = 0.5 + t * 4.7, d = 0.46 - t * 0.06; return [Math.cos(a) * d, 0.17 + Math.sin(t * 3) * 0.05, Math.sin(a) * d * 0.78] }, 0.2, 0.05, 16, 9, t => lit(c, 0.92 + ((t * 16) % 2) * 0.07)); body.soft(0.38, 0.2, 0.16, 0.23, 0.2, 0.22, c, r)
  for (let i = 0; i < 9; i++) { const t = 0.06 + i * 0.1, a = 0.5 + t * 4.7, d = 0.46 - t * 0.06; body.tube([Math.cos(a) * d, 0.32 - t * 0.12, Math.sin(a) * d * 0.78], [Math.cos(a) * d * 1.05, 0.46 - t * 0.17, Math.sin(a) * d * 0.8], 0.045 - t * 0.02, 0, 4, hex('#7a3a4a')) }
  head.soft(0, 0.1, 0, 0.17, 0.13, 0.15, c, r); head.soft(-0.17, 0.07, 0.03, 0.12, 0.085, 0.1, lit(c, 1.07), r); for (const s of [-1, 1]) { head.tube([0.07, 0.19, s * 0.08], [0.18, 0.31, s * 0.11], 0.03, 0, 5, belly); head.box(-0.09, 0.13, s * 0.125 - 0.01, 0.075, 0.014, 0.02, DARK); head.soft(-0.27, 0.1, s * 0.04, 0.02, 0.018, 0.018, lit(c, 0.6), r) }
  bent(head, t => [-0.24 + t * 0.2, 0.035 + Math.sin(t * 3.1) * -0.02 + t * 0.035, 0.115 + Math.sin(t * 3) * 0.02], 0.009, 0.009, 5, 3, () => hex('#7a3a2a'))
  for (const f of [1, -1]) for (let i = 0; i < 3; i++) { const p: V3 = [0, 0, 0], q: V3 = [0.3 - i * 0.1, 0.06 + i * 0.09, 0.05 + i * 0.03], o: V3 = [0.2 - i * 0.12, 0.14 + i * 0.075, 0.08]; wing.tri(p, f > 0 ? q : o, f > 0 ? o : q, lit(hex('#c25a5a'), 0.9 + i * 0.1)) }
  return { body, head, wing }
}
