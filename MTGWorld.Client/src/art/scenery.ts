import type { PropType } from '../world/area.ts'
import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'

// The trees, rocks and mountains that mark each land, as solid things: the same colors and about the same sizes as the
// cutouts in plants.ts, which they stand in for. A tile is one unit, and each stands on the ground at the origin.

type V3 = [number, number, number]
const SOLID: ReadonlySet<PropType> = new Set<PropType>(['oak', 'pine', 'palm', 'dead', 'rock', 'peak'])
export const isSolid = (type: PropType): boolean => SOLID.has(type)

export function solidModel(type: PropType, region: number, variant: number): Model {
  const m = new Model(), mood = MOODS[region], r = rng(variant * 71 + region * 19 + type.charCodeAt(0) * 5)
  for (let i = 0; i < 3; i++) r()
  const bark = hex(region === 2 ? '#4a3f48' : '#6b4a30')
  switch (type) {
    case 'oak': {
      const leaf = region === 0 ? mix(mood.leaf, hex(['#a8bd4e', '#c9a93f', '#86a848'][variant]), 0.6) : lit(mood.leaf, 0.95 + variant * 0.1)
      m.tube([0, -0.05, 0], [0, 0.3, 0], 0.2, 0.13, 6, lit(bark, 0.85)); m.tube([0, 0.3, 0], [0.03, 1.3, 0], 0.13, 0.1, 6, bark)
      m.tube([0, 0.8, 0], [0.42, 1.3, 0.1], 0.07, 0.04, 5, bark); m.tube([0, 0.9, 0], [-0.4, 1.35, -0.1], 0.07, 0.04, 5, bark)
      // Low, dark masses all round and a bright crown over them.
      const turn = r() * 6
      for (let i = 0; i < 5; i++) {
        const a = turn + (i / 5) * Math.PI * 2, d = 0.5 + r() * 0.1, s = 0.44 + r() * 0.1
        m.blob(Math.cos(a) * d, 1.42 + r() * 0.16, Math.sin(a) * d, s, s * 0.82, s, lit(leaf, 0.82 + r() * 0.12), r, 0.12)
      }
      m.blob(0, 1.92, 0, 0.72, 0.62, 0.72, lit(leaf, 1.06), r, 0.12); m.blob(-0.16, 2.3, 0.1, 0.42, 0.34, 0.42, lit(leaf, 1.2), r, 0.12)
      break
    }
    case 'pine': {
      const leaf = lit(mood.leaf, 0.88 + variant * 0.12)
      m.tube([0, -0.05, 0], [0, 0.7, 0], 0.13, 0.1, 6, bark)
      for (let i = 0; i < 4; i++) {
        const y = 0.5 + i * 0.62, wide = 0.8 - i * 0.16, tall = 1.02 - i * 0.06, n = 9, turn = r() * 6
        const tip: V3 = [0, y + tall, 0]
        // Every other bough hangs lower and further out.
        const at = (k: number): V3 => { const a = turn + (k / n) * Math.PI, far = wide * (k % 2 ? 0.8 : 1.04); return [Math.cos(a) * far, y + (k % 2 ? 0.1 : -0.05), Math.sin(a) * far] }
        for (let k = 0; k < n * 2; k++) {
          m.tri(at(k + 1), at(k), tip, lit(leaf, (k % 2 ? 0.92 : 1.06) + i * 0.05 + r() * 0.06))
          m.tri(at(k), at(k + 1), [0, y + 0.12, 0], lit(leaf, 0.5))
        }
      }
      break
    }
    case 'dead': {
      const wood = region === 2 ? hex('#6a5d6e') : hex('#7a5644')
      const limb = (from: V3, a: number, up: number, len: number, w: number) => {
        const to: V3 = [from[0] + Math.cos(a) * Math.cos(up) * len, from[1] + Math.sin(up) * len, from[2] + Math.sin(a) * Math.cos(up) * len]
        m.tube(from, to, w, w * 0.6, 5, lit(wood, 0.9 + r() * 0.2))
        if (len < 0.35) return
        for (const s of [-1, 1]) limb(to, a + s * (0.5 + r() * 0.5), Math.min(1.4, up + (r() - 0.35) * 0.6), len * (0.55 + r() * 0.14), w * 0.6)
      }
      const lean = (variant - 1) * 0.12
      for (let i = 0; i < 4; i++) { const a = i * 1.57 + r(); m.tube([0, 0.14, 0], [Math.cos(a) * 0.34, -0.06, Math.sin(a) * 0.34], 0.08, 0.03, 5, lit(wood, 0.8)) }
      m.tube([0, -0.05, 0], [lean * 0.4, 0.6, 0], 0.19, 0.13, 6, lit(wood, 0.92)); m.tube([lean * 0.4, 0.6, 0], [lean, 1.2, 0], 0.13, 0.1, 6, wood)
      const turn = r() * 6
      for (let i = 0; i < 3; i++) limb([lean * (0.8 + i * 0.1), 0.95 + i * 0.12, 0], turn + i * 2.1, 0.75 + r() * 0.3, 0.62, 0.075)
      break
    }
    case 'palm': {
      const trunk = hex('#a07a4a'), leaf = hex('#4fb06a'), bend = (variant - 1) * 0.32, n = 7
      const at = (i: number): V3 => [bend * (i / n) ** 2, (i / n) * 1.95 - 0.05, 0]
      for (let i = 0; i < n; i++) m.tube(at(i), at(i + 1), 0.13 - i * 0.006, 0.095 - i * 0.004, 6, lit(trunk, i % 2 ? 0.88 : 1.05))
      const top = at(n), turn = r() * 6
      for (let i = 0; i < 8; i++) {
        const a = turn + (i / 8) * Math.PI * 2 + r() * 0.25, c = Math.cos(a), s = Math.sin(a), long = 0.98 + r() * 0.22, rise = i % 2 ? 0.34 : 0.16
        const rib = (t: number): V3 => [top[0] + c * long * t, top[1] + rise * Math.sin(t * 2.2) - t * t * 0.62, top[2] + s * long * t]
        const side = (t: number, w: number): V3 => { const q = rib(t), wide = 0.2 * Math.sin(Math.min(1, t * 1.15 + 0.12) * Math.PI) * w; return [q[0] - s * wide, q[1] - 0.09 * Math.abs(w) * Math.sin(t * Math.PI), q[2] + c * wide] }
        for (let k = 0; k < 4; k++) for (const w of [-1, 1]) {
          const t = k / 4, u = (k + 1) / 4, f = lit(leaf, (w > 0 ? 1.12 : 0.9) + k * 0.04)
          // Seen from above and from below.
          m.quad(rib(t), rib(u), side(u, w), side(t, w), w > 0 ? lit(f, 0.7) : f); m.quad(side(t, w), side(u, w), rib(u), rib(t), w > 0 ? f : lit(f, 0.7))
        }
      }
      for (const [x, z] of [[0.11, 0.06], [-0.08, 0.1], [0, -0.12]]) m.box(top[0] + x - 0.06, top[1] - 0.14, z - 0.06, 0.12, 0.12, 0.12, hex('#8a5a30'))
      break
    }
    case 'rock': {
      const stone = region === 3 ? hex('#9a5a45') : region === 1 ? hex('#8c9aa3') : hex('#8f8c86')
      const moss = region === 4 || region === 0 ? mix(stone, mood.leaf, 0.55) : undefined
      m.soft(0, 0.2, 0, 0.68, 0.6 + variant * 0.09, 0.6, stone, r, 0.34, moss, 60); m.soft(0.42, 0.08, 0.26, 0.36, 0.32, 0.33, lit(stone, 0.9), r, 0.34, undefined, 60)
      break
    }
    case 'peak': {
      const stone = hex('#8a4c3e'), cap = hex('#ffd9b0')
      crag(m, 0, 0, 1.12, 2.7 + variant * 0.35, 9, stone, cap, r)
      crag(m, 0.62, 0.42, 0.62, 1.25 + r() * 0.4, 7, lit(stone, 0.94), null, r); crag(m, -0.66, 0.3, 0.55, 0.95 + r() * 0.4, 7, lit(stone, 1.05), null, r)
      break
    }
    default: throw new Error(`${type} is not solid`)
  }
  return m
}

/** A broken cone of rock in bands, snowy at the top if there is a color for snow. */
function crag(m: Model, x: number, z: number, wide: number, tall: number, sides: number, stone: RGB, snow: RGB | null, r: () => number) {
  const bands = 5, turn = r() * 6, ridge = Array.from({ length: sides }, () => 0.82 + r() * 0.36)
  const rings = Array.from({ length: bands }, (_, j) => Array.from({ length: sides }, (_, i): V3 => {
    const t = j / bands, a = turn + (i / sides) * Math.PI * 2, far = wide * (1 - t) ** 0.85 * ridge[i] * (0.94 + r() * 0.12)
    return [x + Math.cos(a) * far, t * tall - 0.08 + (j ? (r() - 0.5) * tall * 0.07 : 0), z + Math.sin(a) * far]
  }))
  const tip: V3 = [x + (r() - 0.5) * 0.1, tall, z + (r() - 0.5) * 0.1]
  const tone = (j: number) => (snow && j >= bands - 1 ? lit(snow, 0.94 + r() * 0.1) : snow && j === bands - 2 && r() < 0.4 ? lit(snow, 0.9) : lit(stone, 0.86 + (j % 2) * 0.12 + r() * 0.14))
  for (let j = 0; j < bands; j++) for (let i = 0; i < sides; i++) {
    const k = (i + 1) % sides, a = rings[j][i], b = rings[j][k]
    if (j === bands - 1) { m.tri(b, a, tip, tone(j)); continue }
    const c = rings[j + 1][i], d = rings[j + 1][k]
    m.tri(b, a, c, tone(j)); m.tri(b, c, d, tone(j))
  }
}
