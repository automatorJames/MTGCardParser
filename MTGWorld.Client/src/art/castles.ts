import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD, COLOR_ACCENT } from './palette.ts'
import { hex, lit, type RGB } from './pixels.ts'

// The castles of the patches: smaller than a keep, each in the manner of the color that built it, and flying the banner of whoever has it now.

type V3 = [number, number, number]
const DARK = hex('#2a1f30')

export function castleModel(native: number, owner: number): Model {
  const m = new Model(), c = BUILD[native], r = rng(300 + native)
  const lit1 = (x: number, y: number, z: number, w = 0.16, h = 0.3) => { m.box(x - w / 2 - 0.03, y - 0.03, z - 0.02, w + 0.06, h + 0.06, 0.03, c.trim); m.box(x - w / 2, y, z, w, h, 0.03, c.glow, 'glow') }
  const teeth = (x: number, y: number, z: number, w: number, d: number, col: RGB) => {
    const n = Math.round(w / 0.36), k = Math.round(d / 0.36)
    for (let i = 0; i <= n; i++) for (const Z of [z, z + d - 0.14]) m.box(x + (i / n) * (w - 0.18), y, Z, 0.18, 0.18, 0.14, col)
    for (let i = 1; i < k; i++) for (const X of [x, x + w - 0.14]) m.box(X, y, z + (i / k) * (d - 0.18), 0.14, 0.18, 0.18, col)
  }
  const door = (z: number, w = 0.62, h = 0.78) => { m.box(-w / 2 - 0.09, 0, z - 0.02, w + 0.18, h + 0.1, 0.06, c.trim); m.box(-w / 2, 0, z + 0.03, w, h, 0.04, DARK) }
  let top: V3 = [0, 4, 0]
  switch (native) {
    case 0: {
      // White: neat, symmetrical, and swept every morning.
      m.box(-1.5, 0, -1.4, 3, 1.15, 2.7, c.wall, 'brick'); teeth(-1.5, 1.15, -1.4, 3, 2.7, c.stone)
      m.box(-0.8, 1.15, -1, 1.6, 1.1, 1.5, lit(c.wall, 1.05), 'brick'); m.gable(-0.8, 2.25, -1, 1.6, 1.5, 0.75, c.roof, c.wall)
      for (const x of [-1.5, 1.5]) for (const z of [-1.35, 1.25]) { const h = z < 0 ? 2.5 : 1.75; m.tube([x, 0, z], [x, h, z], 0.36, 0.32, 10, c.stone, 'brick'); m.tube([x, h, z], [x, h + 0.1, z], 0.42, 0.42, 10, c.trim); m.tube([x, h + 0.1, z], [x, h + 0.95, z], 0.42, 0, 10, c.spire, 'roof') }
      for (const x of [-0.4, 0.4]) lit1(x, 1.5, 0.52); for (const x of [-0.95, 0.95]) lit1(x, 0.45, 1.32); door(1.3)
      top = [0, 2.95, -0.25]
      break
    }
    case 1: {
      // Blue: a spiral of a tower on a wet rock, with a dome for looking at stars, and water let out by the front.
      for (let i = 0; i < 9; i++) { const a = i * 0.7; m.soft(Math.cos(a) * 1.25, 0.12, Math.sin(a) * 1.15, 0.5, 0.36, 0.45, hex('#6f8fa0'), r, 0.25) }
      m.tube([0, 0, 0], [0, 1.1, 0], 1.45, 1.3, 12, c.stone, 'brick'); m.tube([0, 1.1, 0], [0, 1.22, 0], 1.42, 1.42, 12, c.trim)
      m.tube([-0.15, 1.22, -0.15], [-0.15, 2.7, -0.15], 0.78, 0.6, 10, c.wall, 'brick'); m.tube([-0.15, 2.7, -0.15], [-0.15, 2.82, -0.15], 0.76, 0.76, 10, c.trim); m.soft(-0.15, 2.86, -0.15, 0.68, 0.62, 0.68, c.spire, r)
      for (let i = 0; i < 16; i++) { const a = 1.2 + i * 0.36, y = 1.22 + i * 0.09; m.box(-0.15 + Math.cos(a) * 0.86 - 0.14, y, -0.15 + Math.sin(a) * 0.86 - 0.14, 0.28, 0.1, 0.28, lit(c.stone, 1.1)) }
      m.tube([0.95, 1.1, 0.4], [0.95, 2, 0.4], 0.33, 0.28, 8, c.wall, 'brick'); m.tube([0.95, 2, 0.4], [0.95, 2.75, 0.4], 0.4, 0, 8, c.roof, 'roof')
      m.tube([0.1, 3.15, 0.1], [0.65, 3.6, 0.65], 0.13, 0.17, 7, hex('#c9954a')); lit1(-0.15, 1.75, 0.5); lit1(0.95, 1.4, 0.68, 0.13, 0.24); door(1.4)
      top = [-0.15, 3.45, -0.15]
      break
    }
    case 2: {
      // Black: tall, thin, and not quite upright, behind railings. Someone is always in.
      const lean = (y: number) => 0.1 * y
      for (let i = 0; i < 5; i++) { const y = i * 0.68, w = 1.75 - i * 0.2; m.box(-w / 2 + lean(y), y, -0.95 + i * 0.09, w, 0.7, w * 0.88, lit(c.stone, 0.86 + i * 0.08), 'brick') }
      m.spire(-0.46 + lean(3.4), 3.4, -0.6, 0.94, 0.8, 1.5, c.spire)
      for (const [x, h, s] of [[-1.25, 1.9, -0.1], [1.35, 2.4, 0.12]]) { m.box(x - 0.34, 0, -0.45, 0.68, h, 0.68, c.wall, 'brick'); m.spire(x - 0.34 + s, h, -0.45, 0.62, 0.68, 1.25, c.roof); lit1(x, h - 0.7, 0.24) }
      lit1(0.1, 1.15, 0.7, 0.2, 0.42); lit1(-0.12, 1.95, 0.5, 0.15, 0.32); lit1(0.52, 1.95, 0.5, 0.15, 0.32); lit1(0.25, 2.75, 0.32, 0.18, 0.38)
      for (let i = 0; i < 11; i++) { const x = -1.5 + i * 0.3; if (Math.abs(x) < 0.4) continue; m.tube([x, 0, 1.35], [x, 0.62 + (i % 2) * 0.12, 1.35], 0.035, 0.02, 4, DARK) }
      for (const s of [-1, 1]) { m.box(s > 0 ? 0.35 : -1.55, 0.42, 1.33, 1.2, 0.05, 0.05, DARK); m.box(s * 0.42 - 0.1, 0, 1.25, 0.2, 0.85, 0.2, c.stone, 'brick'); m.box(s * 0.42 - 0.06, 0.85, 1.29, 0.12, 0.14, 0.12, c.glow, 'glow') }
      door(0.66)
      top = [0.4, 4.75, -0.2]
      break
    }
    case 3: {
      // Red: thrown together out of boulders, planks and optimism, round a chimney that is really a small volcano.
      for (let i = 0; i < 10; i++) { const a = i * 0.63 + 0.3; if (Math.abs(a - Math.PI / 2) < 0.35) continue; m.soft(Math.cos(a) * 1.45, 0.4, Math.sin(a) * 1.3, 0.56, 0.62 + r() * 0.35, 0.5, lit(c.stone, 0.85 + r() * 0.3), r, 0.28, undefined, 24) }
      m.tube([0, 0, -0.2], [0, 1.7, -0.2], 1.15, 0.75, 7, c.wall, 'brick'); m.tube([0, 1.7, -0.2], [0.08, 2.9, -0.2], 0.78, 0.5, 7, lit(c.stone, 0.9), 'brick'); m.tube([0.08, 2.9, -0.2], [0.08, 3.05, -0.2], 0.62, 0.62, 7, c.trim); m.tube([0.08, 3.05, -0.2], [0.08, 3.12, -0.2], 0.45, 0.45, 7, c.glow, 'glow')
      m.box(-1.55, 0.9, 0.1, 0.9, 1, 0.8, lit(c.wall, 1.08)); m.gable(-1.55, 1.9, 0.1, 0.9, 0.8, 0.55, c.roof, c.wall); m.box(0.75, 1.1, -0.1, 0.8, 0.8, 0.75, lit(c.wall, 0.95)); m.gable(0.75, 1.9, -0.1, 0.8, 0.75, 0.5, lit(c.roof, 1.2), c.wall)
      for (const [x, z] of [[-1.45, 0.8], [-0.75, 0.8], [0.82, 0.55], [1.45, 0.55]]) m.box(x - 0.05, 0, z, 0.1, 1.15, 0.1, c.trim)
      for (let i = 0; i < 7; i++) { const a = 0.2 + i * 0.95; m.tube([Math.cos(a) * 1.5, 0.75, Math.sin(a) * 1.35], [Math.cos(a) * 1.95, 1.4, Math.sin(a) * 1.75], 0.09, 0, 5, hex('#e9dcc0')) }
      lit1(-1.1, 1.25, 0.92, 0.22, 0.26); lit1(1.15, 1.35, 0.67, 0.2, 0.24); lit1(0.05, 1.9, 0.52, 0.2, 0.28); door(1.05, 0.6, 0.72)
      top = [-0.45, 2.75, 0]
      break
    }
    default: {
      // Green: a ring of living trunks with the rooms hung among them, and a roof of leaves.
      const bark = hex('#6b4a30'), leaf = hex('#4f9a48')
      for (let i = 0; i < 7; i++) {
        const a = Math.PI / 2 + ((i + 0.5) / 7) * Math.PI * 2, x = Math.cos(a) * 1.3, z = Math.sin(a) * 1.15, h = 1.9 + r() * 0.7
        m.tube([x * 1.12, 0, z * 1.12], [x, 0.4, z], 0.36, 0.25, 7, lit(bark, 0.9)); m.tube([x, 0.4, z], [x * 0.94, h, z * 0.94], 0.25, 0.18, 7, lit(bark, 0.95 + r() * 0.2)); m.blob(x, h + 0.25, z, 0.68, 0.5, 0.62, lit(leaf, 0.82 + r() * 0.25), r, 0.14)
      }
      m.tube([0, 0, -0.1], [0, 1.5, -0.1], 0.95, 0.85, 9, c.wall, 'brick'); m.tube([0, 1.5, -0.1], [0, 1.62, -0.1], 1.12, 1.12, 9, c.trim); m.tube([0, 1.62, -0.1], [0, 2.7, -0.1], 0.72, 0.6, 9, c.wall, 'brick'); m.tube([0, 2.7, -0.1], [0, 3.75, -0.1], 0.98, 0, 9, c.roof, 'roof')
      m.blob(-0.5, 2.75, -0.55, 0.5, 0.4, 0.45, leaf, r, 0.14)
      for (const x of [-0.45, 0.45]) lit1(x, 0.75, 0.72, 0.16, 0.24); lit1(0, 1.9, 0.56, 0.2, 0.34); door(0.86, 0.56, 0.7)
      top = [0, 3.7, -0.1]
    }
  }
  banner(m, top, owner)
  return m
}

/** A long pennant from a pole, and hangings either side of the door, in the color of whoever holds the place. */
function banner(m: Model, [x, y, z]: V3, owner: number) {
  const c = hex(COLOR_ACCENT[owner]), dark = lit(c, 0.7), pole = hex('#5d4527'), n = 5
  m.tube([x, y - 0.3, z], [x, y + 1.35, z], 0.05, 0.035, 5, pole); m.tube([x, y + 1.35, z], [x, y + 1.5, z], 0.08, 0, 5, hex('#e2b33c'))
  const on = (t: number, top: boolean): V3 => [x + 0.04 + t * 1.25, y + (top ? 1.28 : 0.68) + (top ? -1 : 1) * t * 0.1 - t * 0.08 + Math.sin(t * 6) * 0.06, z + Math.sin(t * 5) * 0.13]
  for (let i = 0; i < n; i++) { const a = i / n, b = (i + 1) / n, k = i % 2 ? c : lit(c, 1.12); m.quad(on(a, false), on(b, false), on(b, true), on(a, true), k); m.quad(on(b, false), on(a, false), on(a, true), on(b, true), dark) }
  for (const s of [-1, 1]) { const X = s * 0.78; m.box(X - 0.17, 1.02, 1.5, 0.34, 0.05, 0.05, pole); m.box(X - 0.02, 0, 1.51, 0.04, 1.05, 0.03, pole); m.box(X - 0.14, 0.42, 1.54, 0.28, 0.6, 0.02, c); m.tri([X - 0.14, 0.42, 1.555], [X, 0.25, 1.555], [X + 0.14, 0.42, 1.555], c); m.box(X - 0.06, 0.62, 1.56, 0.12, 0.2, 0.01, lit(c, owner === 2 ? 1.7 : 0.6)) }
}
