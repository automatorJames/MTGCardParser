import type { PropType } from '../world/area.ts'
import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { MOODS } from './palette.ts'
import { hex, lit, mix, type RGB } from './pixels.ts'
import { propArt } from './props/index.ts'

// The trees, rocks and mountains that mark each land, as solid things: the same colors and about the same sizes as the
// cutouts in plants.ts, which they stand in for. A tile is one unit, and each stands on the ground at the origin.

type V3 = [number, number, number]
const SOLID: ReadonlySet<PropType> = new Set<PropType>(['oak', 'pine', 'palm', 'dead', 'rock', 'peak', 'birch', 'bones', 'cog', 'pillar', 'stone', 'stump', 'bush', 'grave', 'mast', 'crystal', 'husk', 'nut'])
/** Whether a prop is drawn as a solid thing: all of these can be cutouts instead, for whoever would rather have it so, but not every one that came later. */
export function isSolid(type: PropType, wanted: boolean): boolean {
  if (SOLID.has(type)) return wanted
  const more = propArt(type)
  return !!more?.solid && (wanted || !more.flat)
}

export function solidModel(type: PropType, region: number, variant: number): Model {
  const more = propArt(type)?.solid
  if (more) return more(region, variant)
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
      const wood = hex(region === 2 ? '#6a5d6e' : region === 6 ? '#cbbfaa' : '#7a5644')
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
      const stone = region === 3 ? hex('#9a5a45') : region === 1 ? hex('#8c9aa3') : region === 6 ? hex('#c9bda9') : hex('#8f8c86')
      const moss = region === 4 || region === 0 ? mix(stone, mood.leaf, 0.55) : region === 5 ? mix(stone, mood.leaf, 0.35) : undefined
      // Plainly too tall to jump, as those that can be jumped are plainly not.
      m.soft(0, 0.28, 0, 0.7, 0.84 + variant * 0.12, 0.62, stone, r, 0.34, moss, 60); m.soft(0.42, 0.1, 0.26, 0.36, 0.36, 0.33, lit(stone, 0.9), r, 0.34, undefined, 60)
      break
    }
    case 'stone': {
      const stone = region === 3 ? hex('#a5634c') : region === 1 ? hex('#98a6ae') : region === 6 ? hex('#d3c8b5') : hex('#9b9891')
      m.soft(0, 0.06, 0, 0.46, 0.39, 0.4, stone, r, 0.3, region === 4 || region === 0 || region === 5 ? mix(stone, mood.leaf, 0.4) : undefined, 60)
      if (variant) m.soft(variant === 1 ? 0.36 : -0.34, 0.02, 0.2, 0.17, 0.16, 0.16, lit(stone, 0.9), r, 0.3, undefined, 60)
      break
    }
    case 'stump': {
      const wood = lit(bark, 1.2), top = 0.34 + variant * 0.03, turn = r()
      m.tube([0, -0.05, 0], [0, 0.12, 0], 0.4, 0.31, 9, lit(wood, 0.85), 'plain', turn); m.tube([0, 0.12, 0], [0, top, 0], 0.31, 0.29, 9, wood, 'plain', turn)
      // The rings of its years.
      m.tube([0, top, 0], [0, top + 0.012, 0], 0.27, 0.27, 9, hex('#d9b98a'), 'plain', turn); m.tube([0, top + 0.012, 0], [0, top + 0.02, 0], 0.18, 0.18, 9, hex('#b8935f'), 'plain', turn); m.tube([0, top + 0.02, 0], [0, top + 0.028, 0], 0.1, 0.1, 8, hex('#e3c79c'), 'plain', turn)
      for (let i = 0; i < 4; i++) { const a = turn * 6 + i * 1.6 + r() * 0.4; m.tube([Math.cos(a) * 0.24, 0.1, Math.sin(a) * 0.24], [Math.cos(a) * 0.52, -0.04, Math.sin(a) * 0.52], 0.09, 0.03, 5, lit(wood, 0.8)) }
      if (variant === 1) for (const [x, z] of [[0.3, 0.12], [0.24, 0.24]]) { m.tube([x, 0.1, z], [x + 0.03, 0.22, z + 0.02], 0.025, 0.025, 5, hex('#efe6d0')); m.blob(x + 0.03, 0.24, z + 0.02, 0.075, 0.045, 0.075, hex('#d8443a'), r, 0.05) }
      break
    }
    case 'bush': {
      const leaf = lit(mood.leaf, 0.95 + variant * 0.08), turn = r() * 6
      for (let i = 0; i < 5; i++) { const a = turn + (i / 5) * Math.PI * 2, s = 0.22 + r() * 0.05; m.blob(Math.cos(a) * 0.25, 0.15, Math.sin(a) * 0.23, s, s * 0.86, s, lit(leaf, 0.8 + r() * 0.14), r, 0.16) }
      m.blob(0, 0.26, 0, 0.29, 0.23, 0.28, lit(leaf, 1.08), r, 0.16); m.blob(-0.08, 0.36, 0.05, 0.16, 0.12, 0.16, lit(leaf, 1.24), r, 0.16)
      if (variant === 1) for (let i = 0; i < 9; i++) { const a = r() * 6.3, d = 0.18 + r() * 0.24; m.blob(Math.cos(a) * d, 0.44 - d * 0.62, Math.sin(a) * d + 0.02, 0.035, 0.035, 0.035, hex('#e0444c'), r, 0) }
      break
    }
    case 'grave': {
      const stone = hex('#8a8794'), lean = (variant - 1) * 0.07, w = 0.23, t = 0.075, tall = 0.42
      m.box(-0.3, -0.04, -0.13, 0.6, 0.11, 0.26, lit(stone, 0.75))
      // A slab with a round head, leaning a little.
      const rim: V3[] = [[-w, 0.05, 0], [w, 0.05, 0], ...[0, 1, 2, 3, 4, 5, 6].map((i): V3 => [Math.cos((i / 6) * Math.PI) * w, tall - 0.17 + Math.sin((i / 6) * Math.PI) * 0.17, 0])]
      const at = ([x, y]: V3, z: number): V3 => [x + y * lean, y, z - y * 0.1]
      for (let i = 0; i < rim.length; i++) {
        const a = rim[i], b = rim[(i + 1) % rim.length], mid: V3 = [0, 0.2, 0]
        m.tri(at(mid, t), at(a, t), at(b, t), stone); m.tri(at(mid, -t), at(b, -t), at(a, -t), lit(stone, 0.8)); m.quad(at(a, t), at(a, -t), at(b, -t), at(b, t), lit(stone, 1.12))
      }
      m.box(-0.025 + 0.24 * lean, 0.15, 0.045, 0.05, 0.2, 0.025, lit(stone, 0.5)); m.box(-0.08 + 0.28 * lean, 0.255, 0.043, 0.16, 0.045, 0.025, lit(stone, 0.5))
      if (variant !== 1) m.blob(0.2, 0.04, 0.12, 0.13, 0.08, 0.1, lit(mood.leaf, 0.9), r, 0.2)
      break
    }
    case 'peak': {
      const stone = hex('#8a4c3e'), cap = hex('#ffd9b0')
      crag(m, 0, 0, 1.12, 2.7 + variant * 0.35, 9, stone, cap, r)
      crag(m, 0.62, 0.42, 0.62, 1.25 + r() * 0.4, 7, lit(stone, 0.94), null, r); crag(m, -0.66, 0.3, 0.55, 0.95 + r() * 0.4, 7, lit(stone, 1.05), null, r)
      break
    }
    case 'birch': {
      const white = hex('#ece6dc'), leaf = hex(['#c9cf72', '#d8c45e', '#b3c678'][variant]), lean = (variant - 1) * 0.16, n = 6
      const at = (i: number): V3 => [lean * (i / n) ** 2, (i / n) * 1.9 - 0.05, 0]
      for (let i = 0; i < n; i++) {
        m.tube(at(i), at(i + 1), 0.11 - i * 0.008, 0.102 - i * 0.008, 6, lit(white, 0.92 + (i % 2) * 0.08))
        // The dark marks on its bark, to one side or the other.
        const [x, y] = at(i + 0.4), a = r() * 6; m.box(x + Math.cos(a) * 0.075 - 0.045, y, Math.sin(a) * 0.075 - 0.045, 0.09, 0.05, 0.09, hex('#4a4148'))
      }
      m.tube([lean * 0.5, 1.2, 0], [lean + 0.3, 1.7, 0.1], 0.05, 0.03, 5, white); m.tube([lean * 0.4, 1.05, 0], [lean - 0.3, 1.6, -0.08], 0.05, 0.03, 5, white)
      const turn = r() * 6
      for (let i = 0; i < 4; i++) { const a = turn + i * 1.57, d = 0.34; m.blob(lean + Math.cos(a) * d, 1.72 + r() * 0.2, Math.sin(a) * d, 0.31, 0.36, 0.31, lit(leaf, 0.86 + r() * 0.14), r, 0.14) }
      m.blob(lean, 2.2, 0, 0.4, 0.5, 0.4, lit(leaf, 1.08), r, 0.14)
      break
    }
    case 'bones': {
      // The ribs of something enormous, sunk to its back in the salt.
      const bone = hex('#efe6d0'), pairs = 3 + (variant % 2)
      for (let i = 0; i < pairs; i++) {
        const x = (i - (pairs - 1) / 2) * 0.42, big = 1 - Math.abs(i - (pairs - 1) / 2) * 0.16
        for (const s of [-1, 1]) {
          if (variant === 2 && i === 0 && s < 0) { m.tube([x, -0.05, -0.42 * big], [x, 0.4, -0.55 * big], 0.075, 0.05, 5, lit(bone, 0.9)); continue }
          const at = (t: number): V3 => [x + t * 0.1, Math.sin(t * 2.2) * 1.05 * big, s * Math.cos(t * 1.75 - 0.45) * 0.62 * big]
          for (let k = 0; k < 5; k++) m.tube(at(k / 5), at((k + 1) / 5), 0.085 - k * 0.011, 0.074 - k * 0.011, 5, lit(bone, 0.88 + k * 0.05))
        }
      }
      for (let i = 0; i < pairs + 2; i++) m.box((i - (pairs + 1) / 2) * 0.36 - 0.1, -0.02, -0.08, 0.2, 0.13, 0.16, lit(bone, 0.9 + (i % 2) * 0.1))
      break
    }
    case 'cog': {
      // A great wheel, half in the ground.
      const metal = hex(['#b8743a', '#a8894a', '#8f6a4a'][variant]), far = [0.78, 0.62, 0.92][variant], up = far * 0.35, tilt = 0.12, teeth = 10
      const at = (a: number, d: number, z: number): V3 => [Math.cos(a) * d, up + Math.sin(a) * d, z + Math.sin(a) * d * tilt]
      for (let i = 0; i < teeth; i++) {
        const a = (i / teeth) * Math.PI * 2, b = ((i + 1) / teeth) * Math.PI * 2, c = lit(metal, 0.86 + r() * 0.2)
        for (const s of [1, -1]) {
          const z = s * 0.1, f = [at(a, far * 0.42, z), at(a, far * 0.84, z), at(b, far * 0.84, z), at(b, far * 0.42, z)] as const
          if (s > 0) m.quad(f[0], f[1], f[2], f[3], c); else m.quad(f[3], f[2], f[1], f[0], c)
        }
        m.quad(at(a, far * 0.84, 0.1), at(a, far * 0.84, -0.1), at(b, far * 0.84, -0.1), at(b, far * 0.84, 0.1), lit(c, 1.12))
        m.quad(at(b, far * 0.42, 0.1), at(b, far * 0.42, -0.1), at(a, far * 0.42, -0.1), at(a, far * 0.42, 0.1), lit(c, 0.7))
        m.tube(at((a + b) / 2, far * 0.8, 0), at((a + b) / 2, far * 1.04, 0), 0.13, 0.1, 4, lit(c, 1.05), 'plain', 0.785)
      }
      for (const a of [0.4, 2.5, 4.6]) m.tube(at(a, 0.06, 0), at(a, far * 0.5, 0), 0.055, 0.055, 4, lit(metal, 0.8))
      m.tube(at(0, 0, -0.16), at(0, 0, 0.16), 0.13, 0.13, 8, lit(metal, 1.15)); m.tube(at(0, 0, 0.16), at(0, 0, 0.17), 0.13, 0, 8, lit(metal, 0.7))
      m.blob(far * 0.7, 0, 0.14, 0.24, 0.16, 0.22, lit(mood.leaf, 0.9), r, 0.2)
      break
    }
    case 'pillar': {
      const stone = hex('#a9a592'), tall = [0.7, 1.35, 2][variant], n = 4 + variant * 2, turn = r()
      m.box(-0.42, -0.05, -0.42, 0.84, 0.2, 0.84, lit(stone, 0.85)); m.tube([0, 0.15, 0], [0, 0.24, 0], 0.36, 0.32, 8, stone, 'plain', turn)
      for (let i = 0; i < n; i++) m.tube([0, 0.24 + (i / n) * tall, 0], [0, 0.24 + ((i + 1) / n) * tall, 0], 0.27 + (i % 2) * 0.012, 0.265, 8, lit(stone, 0.92 + (i % 2) * 0.09), 'plain', turn)
      const top = 0.24 + tall
      if (variant === 2) { m.box(-0.36, top, -0.36, 0.72, 0.14, 0.72, lit(stone, 1.04)); m.box(-0.42, top + 0.14, -0.42, 0.84, 0.12, 0.84, lit(stone, 0.95)) }
      else { m.tube([0, top - 0.02, 0], [0.07, top + 0.24, 0.03], 0.265, 0.1, 6, lit(stone, 1.05), 'plain', turn); m.tube([0.62, 0.12, 0.35], [0.95, 0.12, 0.05], 0.2, 0.2, 8, lit(stone, 0.9)) }
      // What has grown up it since.
      for (let i = 0; i < 4 + variant; i++) { const a = 0.6 + i * 0.5; m.blob(Math.cos(a) * 0.27, 0.1 + i * 0.24, Math.sin(a) * 0.27, 0.15, 0.14, 0.15, lit(mood.leaf, 0.8 + r() * 0.3), r, 0.2) }
      break
    }
    case 'mast': {
      // What stands here for a tree: a brass pole that carries plates, or wheels, or vanes.
      const brass = hex('#b98a48'), top = [2.3, 2.05, 2.5][variant], turn = r() * 6
      m.tube([0, -0.05, 0], [0, 0.1, 0], 0.32, 0.28, 8, lit(brass, 0.65)); m.tube([0, 0.1, 0], [0, 0.18, 0], 0.2, 0.17, 8, lit(brass, 0.85)); m.tube([0, 0.18, 0], [0, top, 0], 0.085, 0.06, 8, brass)
      const disc = (y: number, far: number, thick: number, sides: number, c: RGB, way: number) => {
        m.tube([0, y, 0], [0, y + thick, 0], far, far, sides, lit(c, 0.76), 'plain', way); m.tube([0, y + thick, 0], [0, y + thick + 0.02, 0], far, far * 0.86, sides, c, 'plain', way)
        m.tube([0, y + 0.004, 0], [0, y, 0], 0.01, far, sides, lit(c, 0.45), 'plain', way); m.tube([0, y + thick, 0], [0, y + thick + 0.07, 0], 0.17, 0.14, 8, lit(brass, 1.1))
      }
      if (variant === 0) {
        const c = mood.leaf
        for (const [i, [y, far]] of [[0.85, 0.74], [1.3, 0.56], [1.72, 0.4], [2.08, 0.25]].entries()) disc(y, far, 0.06, 6, lit(c, 0.92 + i * 0.09), turn + i * 0.52)
        m.blob(0, top + 0.08, 0, 0.11, 0.11, 0.11, lit(brass, 1.35), r, 0)
      } else if (variant === 1) {
        // Two wheels lying flat, that would drive each other if they were nearer.
        for (const [y, far, teeth, c] of [[1.05, 0.42, 9, hex('#9aa5b2')], [1.75, 0.66, 13, hex('#c0874a')]] as [number, number, number, RGB][]) {
          disc(y, far, 0.09, teeth * 2, c, turn)
          for (let i = 0; i < teeth; i++) { const w = turn + (i / teeth) * Math.PI * 2, x = Math.cos(w), z = Math.sin(w); m.tube([x * far * 0.94, y + 0.05, z * far * 0.94], [x * (far + 0.13), y + 0.05, z * (far + 0.13)], 0.085, 0.06, 4, lit(c, 0.92), 'plain', 0.785) }
        }
        m.tube([0, top, 0], [0, top + 0.16, 0], 0.1, 0.03, 6, lit(brass, 1.2))
      } else {
        // Vanes, for a wind that nobody else feels.
        const c = hex('#b4bfca')
        for (let i = 0; i < 4; i++) {
          const w = turn + i * Math.PI / 2, x = Math.cos(w), z = Math.sin(w), at = (d: number, y: number): V3 => [x * d, y, z * d], f = lit(c, 0.84 + (i % 2) * 0.16)
          const q = [at(0.09, 0.95), at(0.62, 1.2), at(0.5, 1.95), at(0.07, 2.3)] as const
          m.quad(q[0], q[1], q[2], q[3], f); m.quad(q[3], q[2], q[1], q[0], lit(f, 0.94)); m.tube(q[1], q[2], 0.028, 0.028, 5, brass); m.tube(q[0], q[1], 0.028, 0.028, 5, brass); m.tube(q[2], q[3], 0.028, 0.028, 5, brass)
        }
        m.blob(0, top + 0.06, 0, 0.12, 0.12, 0.12, hex('#d9a14c'), r, 0)
      }
      break
    }
    case 'crystal': {
      // It gives a light of its own, so that its faces must be shaded here.
      const pale = hex(['#a9dcf6', '#c4c6fa', '#bdf0dc'][variant])
      const shard = (x: number, z: number, lean: number, way: number, tall: number, w: number) => {
        const dx = Math.cos(way) * lean, dz = Math.sin(way) * lean, at = (a: number, t: number, d: number): V3 => [x + dx * t + Math.cos(a) * d, tall * t - 0.05, z + dz * t + Math.sin(a) * d]
        for (let i = 0; i < 5; i++) {
          const a = way + (i / 5) * Math.PI * 2, b = way + ((i + 1) / 5) * Math.PI * 2, f = [0.62, 0.86, 0.98, 0.74, 0.52][i]
          m.quad(at(b, 0, w * 0.8), at(a, 0, w * 0.8), at(a, 0.72, w), at(b, 0.72, w), lit(pale, f), 'glow'); m.tri(at(b, 0.72, w), at(a, 0.72, w), at(0, 1, 0), lit(pale, Math.min(1, f + 0.12)), 'glow')
        }
      }
      const turn = r() * 6
      shard(0, 0, 0.12, turn, 1.35 + variant * 0.15, 0.21)
      for (let i = 0; i < 4; i++) { const a = turn + 0.6 + i * 1.6; shard(Math.cos(a) * 0.24, Math.sin(a) * 0.24, 0.32 + r() * 0.15, a, 0.5 + r() * 0.4, 0.1 + r() * 0.05) }
      break
    }
    case 'husk': {
      // Somebody large, up to the chest in the ground, who has nodded off.
      const metal = hex(['#a9b0ba', '#b88a50', '#98a3a6'][variant]), dark = hex('#2a2f3a'), tilt = [0.1, -0.16, 0.2][variant]
      m.soft(0, 0.08, -0.05, 0.72, 0.4, 0.46, lit(metal, 0.82), r); m.tube([0, 0.36, 0], [tilt * 0.4, 0.56, 0.02], 0.13, 0.13, 8, lit(metal, 0.6))
      const h: V3 = [tilt, 0.84, 0.06]
      m.tube([h[0], h[1] - 0.3, h[2]], [h[0], h[1] + 0.08, h[2]], 0.33, 0.37, 10, metal); m.tube([h[0], h[1] + 0.08, h[2]], [h[0], h[1] + 0.14, h[2]], 0.4, 0.4, 10, lit(metal, 0.72))
      m.tube([h[0], h[1] + 0.14, h[2]], [h[0], h[1] + 0.33, h[2]], 0.36, 0.2, 10, lit(metal, 1.08)); m.tube([h[0], h[1] + 0.33, h[2]], [h[0], h[1] + 0.52, h[2]], 0.035, 0.035, 5, lit(metal, 0.7)); m.blob(h[0], h[1] + 0.55, h[2], 0.07, 0.07, 0.07, hex('#d9a14c'), r, 0)
      // Eyes on every side it may be seen from, shut to a line.
      for (const a of [0, Math.PI / 2, Math.PI, -Math.PI / 2]) for (const s of [-0.32, 0.32]) { const x = h[0] + Math.cos(a + s) * 0.355, z = h[2] + Math.sin(a + s) * 0.355; m.box(x - 0.055, h[1] - 0.1, z - 0.055, 0.11, 0.05, 0.11, dark) }
      // One hand, palm up.
      m.tube([0.62, -0.05, 0.3], [0.74, 0.3, 0.36], 0.1, 0.085, 7, lit(metal, 0.85)); m.box(0.62, 0.29, 0.24, 0.26, 0.08, 0.26, metal); for (let i = 0; i < 3; i++) m.box(0.63 + i * 0.09, 0.36, 0.24, 0.06, 0.13, 0.06, lit(metal, 1.1))
      for (const [x, z] of [[-0.42, 0.22], [-0.2, 0.38]]) m.blob(x, 0.32, z, 0.13, 0.07, 0.1, lit(mood.leaf, 0.9), r, 0.2)
      break
    }
    case 'nut': {
      // A nut off something that is best not thought about; and the bolt that went with it.
      const metal = hex(['#aeb6c1', '#c0914e', '#98a3af'][variant]), turn = r(), tall = 0.3, dark = hex('#3a3440')
      m.tube([0, -0.03, 0], [0, tall, 0], 0.42, 0.42, 6, lit(metal, 0.82), 'plain', turn); m.tube([0, tall, 0], [0, tall + 0.05, 0], 0.42, 0.35, 6, metal, 'plain', turn); m.tube([0, tall + 0.05, 0], [0, tall + 0.056, 0], 0.35, 0.35, 6, lit(metal, 1.12), 'plain', turn)
      m.tube([0, tall + 0.056, 0], [0, tall + 0.062, 0], 0.22, 0.22, 10, lit(metal, 0.6)); m.tube([0, tall + 0.062, 0], [0, tall + 0.068, 0], 0.18, 0.18, 10, dark)
      if (variant === 1) { m.tube([0.36, 0.09, 0.34], [0.62, 0.09, 0.06], 0.075, 0.075, 7, lit(metal, 0.9)); m.tube([0.3, 0.09, 0.4], [0.37, 0.09, 0.33], 0.14, 0.14, 6, lit(metal, 0.75)) }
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
