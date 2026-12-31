import { rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import type { PieceArt } from '../pieces/index.ts'
import { hex, lit, mix, type RGB } from '../pixels.ts'
import type { Manner } from './house.ts'
import { arch, card, CREAM, disc, FRAMES, game, GOLD, join, lantern, letters, long, some, upright, type V3 } from './kit.ts'

// The store of the green lands: a platform high in a tree, with leaves for walls. Down there somewhere is the ground.

const BARK = hex('#7a5638'), DEEP = hex('#4f3826'), PLANK = hex('#b08650'), MOSS = hex('#6f9a3a'), ROPE = hex('#d8c08a'), HEART = hex('#e2b878')
/** The leaves by the time of year each tree thinks it is, and the lanterns. */
const LEAF: [RGB, RGB, RGB][] = [['#4f8f3a', '#7ab84a', '#ffe28a'], ['#8f9a2e', '#d8b43a', '#ffd06a'], ['#3a7f5a', '#68b88a', '#c8ffb0'], ['#b8602a', '#e89a3a', '#fff0a0'], ['#c8708a', '#f0a8b8', '#ffe8c0'], ['#3f7a34', '#90c850', '#ffb870']].map(([a, b, c]) => [hex(a), hex(b), hex(c)])
export const leaves = (seed: number) => LEAF[seed % LEAF.length]
/** Whether the trunk comes up through the middle, with a wing of floor on either side. */
export const winged = (w: number): boolean => w === 17

const SKY = hex('#a8dcf0'), NIGHT = hex('#2a3f6a'), RED = hex('#d0463a')
/** One leaf, from its stalk to its tip, folded along its rib so that each half has a light of its own. half is half its width, and out where it faces. */
export function leafOf(m: Model, b: V3, d: V3, half: number, out: V3, c: RGB) {
  const s: V3 = [d[1] * out[2] - d[2] * out[1], d[2] * out[0] - d[0] * out[2], d[0] * out[1] - d[1] * out[0]], k = half / (Math.hypot(...s) || 1), tip: V3 = [b[0] + d[0], b[1] + d[1], b[2] + d[2]]
  const side = (t: number): V3 => [0, 1, 2].map(i => b[i] + d[i] * 0.42 + s[i] * k * t - out[i] * half * 0.35) as V3
  m.tri(b, side(1), tip, lit(c, 1.1)); m.tri(b, tip, side(-1), lit(c, 0.9))
}
/** Where leaves stand out from a wall of them and where they lie deep, from -1 to 1. */
const clump = (u: number, v: number, s: number) => (Math.sin(u * 2.1 + s) * Math.sin(v * 2.9 + s * 1.7 + u * 0.6) + 0.5 * Math.sin(u * 4.7 + v * 3.1 + s)) / 1.5
/** A bank of leaves that hang over each other like shingles, from u0 to u1 and as high as top says there. at tells where so far along, so high and so far out is. */
function bank(m: Model, r: () => number, [leaf, bright]: readonly RGB[], u0: number, u1: number, top: (u: number) => number, at: (u: number, v: number, o: number) => V3, out: V3, s = 1, shade = 1) {
  for (let u = u0; u < u1; u += 0.205) for (let v = top(u); v > 0.12; v -= 0.19) {
    const x = u + (r() - 0.5) * 0.16, y = v + (r() - 0.5) * 0.1, n = clump(x, y, s), o = 0.09 + n * 0.07, long = 0.25 + r() * 0.12, p = at(x, y, o), q = at(x + (r() - 0.5) * 0.34, y - long * (0.7 + r() * 0.4), o + 0.06 + r() * 0.09), odd = r()
    leafOf(m, p, [q[0] - p[0], q[1] - p[1], q[2] - p[2]], 0.1 + r() * 0.04, out, lit(odd < 0.05 ? hex('#e8c050') : odd < 0.12 ? hex('#7a9a3a') : mix(leaf, bright, Math.max(0, Math.min(1, 0.32 + n * 0.55 + (r() - 0.5) * 0.4))), (0.86 + n * 0.17 + r() * 0.12) * shade))
  }
}
/** A bush, or the top of a tree: something dark and round with leaves all over it, but for behind and below. */
export function bush(m: Model, r: () => number, [leaf, bright]: readonly RGB[], x: number, y: number, z: number, k: number, n = 26, size = 0.3, flat = 0.75, fine = 1) {
  m.soft(x, y, z, k * 0.94, k * 0.94 * flat, k * 0.94, lit(leaf, 0.74), r, 0, undefined, 14, fine)
  for (let i = 0; i < n; i++) {
    const up = -0.25 + ((i + r()) / n) * 1.22, a = i * 2.4 + r() * 0.6, w = Math.sqrt(Math.max(0, 1 - up * up)), o: V3 = [Math.cos(a) * w, up, Math.sin(a) * w]
    if (o[2] < -0.55) o[2] *= -1
    const long = size * (0.8 + r() * 0.5)
    leafOf(m, [x + o[0] * k * 0.84, y + o[1] * k * 0.84 * flat + long * 0.2, z + o[2] * k * 0.84], [o[0] * long * 0.62 + (r() - 0.5) * 0.14, -long * (0.62 - up * 0.8), o[2] * long * 0.62 + (r() - 0.5) * 0.08], size * 0.36, o, lit(mix(leaf, bright, Math.max(0, up * 0.55 + (r() - 0.3) * 0.5)), 0.82 + up * 0.2 + r() * 0.16))
  }
}
/** A toadstool with its dots, from its foot. */
export function toadstool(m: Model, x: number, y: number, z: number, k: number, c: RGB = RED, tall = 1, fine = 1) {
  m.tube([x, y, z], [x, y + 0.3 * k * tall, z], 0.09 * k, 0.065 * k, 7, CREAM); m.soft(x, y + (0.3 * tall + 0.02) * k, z, 0.23 * k, 0.15 * k, 0.23 * k, c, () => 0.5, 0, undefined, 14, fine)
  for (let i = 0; i < 6; i++) { const a = i * 2.4 + x, q = i ? 0.13 + (i % 2) * 0.04 : 0, up = Math.sqrt(1 - (q / 0.23) ** 2); m.soft(x + Math.cos(a) * q * k, y + (0.3 * tall + 0.02 + 0.15 * up) * k, z + Math.sin(a) * q * k, 0.034 * k, 0.018 * k, 0.034 * k, CREAM, () => 0.5, 0, undefined, 14, 0) }
}
const post = (m: Model, x: number, z: number) => { m.tube([x, -0.2, z], [x, 0.62, z], 0.06, 0.05, 6, BARK); m.soft(x, 0.65, z, 0.07, 0.05, 0.07, MOSS, () => 0.5, 0, undefined, 14, 1) }
/** An opening that looks out: sky, a cloud, and the tops of other trees; by night with a moon. Its frame is a round of wood. */
function hole(m: Model, x: number, y: number, z: number, k: number, r: () => number, leaf: RGB, night = false) {
  disc(m, x, y, z, k, night ? NIGHT : lit(SKY, 1.08), night ? 'glow' : undefined, 20); const u = z + 0.006
  if (night) { disc(m, x + k * 0.3, y + k * 0.35, u, k * 0.24, hex('#fff0b8'), 'glow', 12); for (let i = 0; i < 7; i++) { const a = r() * 6.28, q = r() * k * 0.8; m.box(x + Math.cos(a) * q, y + Math.abs(Math.sin(a) * q), u, 0.022, 0.022, 0.004, CREAM, 'glow') } }
  else for (let i = 0; i < 3; i++) disc(m, x - k * 0.35 + i * k * 0.24, y + k * (0.32 + (i % 2) * 0.09), u + i * 0.001, k * 0.17, hex('#f4fbff'), undefined, 9)
  for (let i = 0; i < 6; i++) { const a = Math.PI + 0.35 + (i / 5) * (Math.PI - 0.7), q = k * 0.66; disc(m, x + Math.cos(a) * q, y + Math.sin(a) * q * 0.94 - k * 0.02, u + 0.004 + (i % 2) * 0.002, k * 0.26, mix(leaf, night ? hex('#101c34') : hex('#1f4a34'), 0.35 + (i % 2) * 0.25), undefined, 9) }
  for (let i = 0; i < 14; i++) { const p = (j: number): V3 => { const a = (j / 14) * Math.PI * 2, q = k * (1.05 + 0.03 * Math.sin(j * 3.1)); return [x + Math.cos(a) * q, y + Math.sin(a) * q, z + 0.03] }; m.tube(p(i), p(i + 1), 0.075, 0.075, 5, lit(BARK, 0.95 + (i % 3) * 0.08)) }
}
/** A string with small lights along the top of a wall. */
const fairy = (m: Model, x0: number, x1: number, y: number, z: number, light: RGB) => { const n = Math.max(3, Math.round((x1 - x0) / 0.42)), p = (i: number): V3 => [x0 + ((x1 - x0) * i) / n, y - Math.abs(Math.sin((i / n) * Math.PI * Math.max(1, Math.round((x1 - x0) / 3)))) * 0.22, z]; for (let i = 0; i < n; i++) { m.tube(p(i), p(i + 1), 0.01, 0.01, 3, DEEP); const [x, v, w] = p(i); m.box(x - 0.035, v - 0.085, w - 0.035, 0.07, 0.08, 0.07, light, 'glow') } }
const FLAGS = ['#d0503a', '#f0c040', '#3f86c8', '#f3e8cd', '#4a9a52'].map(hex)

/**
 * The rooms a tree has: '' among the leaves, on boards; 'hollow' within the trunk, all rings and knotholes; 'glade' among toadstools as high as the
 * roof; 'fort' of crooked planks that somebody nailed up without asking; 'glass' a glasshouse for what is grown; 'roost' woven of twigs, where it's always evening.
 */
export const treeManner = (seed: number): Manner => {
  const own = leaves(seed), [leaf, bright, light] = own
  return {
    wall: lit(BARK, 1.1), cap: DEEP, stone: DEEP, lamp: light, mat: [leaf, bright], step: PLANK, runner: MOSS, top: 2.6, low: 0.5,
    floor(m, { w, h, counter, look }) {
      const r = rng(seed + 61 + w), end = h - 0.72, deep = end - 1, cx = w / 2, cz = 1 + deep / 2 + 0.15
      if (look === 'glade') {
        // Moss, clover, and slices of a log to step on.
        m.box(0.5, -0.08, 1, w - 1, 0.08, deep, lit(MOSS, 0.8))
        for (let i = 0; i < w * 5; i++) { const x = 0.9 + r() * (w - 1.8), z = 1.3 + r() * (deep - 0.6); disc(m, x, 0.004 + i * 0.0002, z, 0.2 + r() * 0.35, lit(mix(MOSS, leaf, r() * 0.7), 0.78 + r() * 0.34), undefined, 8, 0.14 + r() * 0.2) }
        for (let i = 0; i < w * 3; i++) { const x = 0.9 + r() * (w - 1.8), z = 1.4 + r() * (deep - 0.9), c = r() < 0.3 ? hex('#f8f0d8') : bright; for (let j = 0; j < 3; j++) disc(m, x + Math.cos(j * 2.1) * 0.035, 0.03, z + Math.sin(j * 2.1) * 0.035, 0.034, c, undefined, 5, 0.034) }
        for (let i = 0; i < 9; i++) { const x = 1.6 + i * ((w - 3.2) / 8), z = h - 3 + Math.sin(i * 1.7) * 0.42; disc(m, x, 0.036, z, 0.36, lit(BARK, 0.9), undefined, 11, 0.28); disc(m, x, 0.04, z, 0.31, HEART, undefined, 11, 0.24); disc(m, x, 0.043, z, 0.17, lit(HEART, 0.86), undefined, 9, 0.13); disc(m, x, 0.046, z, 0.08, HEART, undefined, 7, 0.06) }
        return
      }
      if (look === 'glass') {
        for (let z = 1, j = 0; z < end - 0.05; z += 0.62, j++) for (let x = 0.5 - (j % 2) * 0.45; x < w - 0.5; x += 0.9) { const a = Math.max(0.5, x), b = Math.min(w - 0.5, x + 0.9); if (b - a > 0.08) m.box(a, -0.08, z, b - a - 0.05, 0.08, Math.min(0.62, end - z) - 0.05, lit(mix(hex('#c8c0a0'), MOSS, r() * 0.3), 0.86 + r() * 0.2)) }
        m.box(0.5, -0.1, 1, w - 1, 0.06, deep, lit(MOSS, 0.8)); for (let i = 0; i < w * 2; i++) disc(m, 0.9 + r() * (w - 1.8), 0.004, 1.4 + r() * (deep - 0.8), 0.06 + r() * 0.09, lit(some(r, [leaf, bright, MOSS]), 0.9 + r() * 0.2), undefined, 6, 0.05)
        // A leaf laid in small stones, where the paths meet.
        disc(m, cx, 0.006, cz + 0.3, 2, lit(BARK, 1.1), undefined, 28, 1.35); disc(m, cx, 0.009, cz + 0.3, 1.88, hex('#e8dcb8'), undefined, 28, 1.25); for (let i = 0; i < 12; i++) { const u = (i % 6) / 5, s = i < 6 ? -1 : 1, x = cx - 1.2 + u * 2.1, q = 0.24 + Math.sin(u * 2.8 + 0.25) * 0.62; m.tri([x, 0.014, cz + 0.3], [x + 0.62, 0.014, cz + 0.3 + s * q], [x + 0.46, 0.014, cz + 0.3], i % 2 ? MOSS : lit(leaf, 0.95)); m.tri([x, 0.014, cz + 0.3], [x + 0.46, 0.014, cz + 0.3], [x + 0.62, 0.014, cz + 0.3 + s * q], i % 2 ? MOSS : lit(leaf, 0.95)) } m.box(cx - 1.6, 0.004, cz + 0.28, 3, 0.012, 0.04, BARK)
        return
      }
      const dark = look === 'roost' || look === 'hollow' ? 0.8 : 1, wide = look === 'fort' ? 0.36 : 0.3
      for (let z = 1, i = 0; z < end; z += wide, i++) for (let x = 0.5 - ((i * 7) % 5) * 0.45; x < w - 0.5;) { const l = 2 + r() * 1.2, a = Math.max(0.5, x), b = Math.min(w - 0.5, x + l); if (b > a) m.box(a, -0.08, z, b - a - 0.02, 0.08, Math.min(wide - 0.015, end - z), lit(mix(PLANK, BARK, r() * 0.35), (0.86 + r() * 0.24) * dark)); x += l }
      if (look === 'hollow') {
        // As many rings as fit: the floor is the tree itself.
        const k = Math.min(cx - 1.05, deep / 2 - 0.25), n = 11; for (let i = 0; i <= n; i++) { const q = 1 - i / (n + 1); disc(m, cx, 0.006 + i * 0.002, cz, k * q, i ? lit(HEART, (i % 2 ? 0.8 : 0.96) + r() * 0.05) : lit(BARK, 0.85), undefined, 30, (deep / 2 - 0.2) * q) }
        for (let i = 0; i < 3; i++) { const a = 0.6 + i * 2.2; m.tri([cx + Math.cos(a) * k * 0.98, 0.034, cz + Math.sin(a) * k * 0.98], [cx + Math.cos(a) * k * 0.25, 0.034, cz + Math.sin(a) * k * 0.25], [cx + Math.cos(a + 0.05) * k * 0.98, 0.034, cz + Math.sin(a + 0.05) * k * 0.98], DEEP); m.tri([cx + Math.cos(a + 0.05) * k * 0.98, 0.034, cz + Math.sin(a + 0.05) * k * 0.98], [cx + Math.cos(a) * k * 0.25, 0.034, cz + Math.sin(a) * k * 0.25], [cx + Math.cos(a) * k * 0.98, 0.034, cz + Math.sin(a) * k * 0.98], DEEP) }
        return
      }
      // Moss between the boards.
      for (let i = 0; i < w * 2; i++) { const x = 1 + r() * (w - 2), z = 1.6 + r() * (h - 3); disc(m, x, 0.005 + i * 0.0003, z, 0.1 + r() * 0.2, lit(MOSS, 0.85 + r() * 0.3), undefined, 8, 0.07 + r() * 0.1); if (r() < 0.3) disc(m, x + 0.2, 0.012 + i * 0.0003, z, 0.07, bright, undefined, 5, 0.045) }
      if (counter) return
      // A rag rug, round and of whatever was there; or the rings of an old bough that was sawn off to make room.
      const rug = look === 'fort' ? FLAGS : look === 'roost' ? [hex('#2f4a4a'), hex('#c8b070'), hex('#3a5a52'), hex('#22343c')] : null, n = rug ? 7 : 5, k = rug ? Math.min(2.1, deep / 2 - 0.5) : 1.5
      for (let i = 0; i < n; i++) disc(m, cx, 0.012 + i * 0.002, cz + 0.25, k * (1 - i / n), rug ? lit(rug[i % rug.length], 0.86) : lit(HEART, i % 2 ? 0.86 : 1.02), undefined, 26, k * 0.72 * (1 - i / n))
    },
    back(m, { w, top, shut, counter, look, open }) {
      const r = rng(seed + 61 + w)
      if (look === 'hollow') {
        // The inside of the trunk: staves that stand in and out, a broken rim, knotholes with the day behind them, and shelves of fungus.
        const n = Math.round((w - 0.8) * 2.6), x = (i: number) => 0.4 + ((w - 0.8) * i) / n, z = (i: number, y: number) => 0.98 - 0.3 * Math.sin((i / n) * Math.PI) - 0.05 * (i % 2) - 0.03 * Math.sin(i * 1.7 + y * 2), ys = [0, 0.5, 1.1, 1.8, 2.4]
        for (let i = 0; i < n; i++) {
          const rim = (j: number) => (open ? top + 0.12 + 0.2 * Math.sin(j * 1.9) * Math.sin(j * 0.7) : top)
          for (let k = 0; k < ys.length; k++) { const a = ys[k], b = ys[k + 1], y0 = a, y1 = b ?? rim(i), y2 = b ?? rim(i + 1); m.quad([x(i), y0, z(i, y0)], [x(i + 1), y0, z(i + 1, y0)], [x(i + 1), y2, z(i + 1, y2)], [x(i), y1, z(i, y1)], lit(mix(HEART, BARK, 0.55 + 0.2 * Math.sin(i * 2.3)), 0.84 + ((i * 7) % 5) * 0.045 - (k ? 0 : 0.1))) }
          m.quad([x(i), rim(i), z(i, 2.6)], [x(i + 1), rim(i + 1), z(i + 1, 2.6)], [x(i + 1), rim(i + 1), 0.35], [x(i), rim(i), 0.35], lit(HEART, 0.98)); m.quad([x(i + 1), 0, 0.35], [x(i), 0, 0.35], [x(i), rim(i), 0.35], [x(i + 1), rim(i + 1), 0.35], BARK)
        }
        const many = Math.max(2, Math.round(w / 4)); for (let i = 0; i < many; i++) hole(m, ((i + 0.5) * w) / many + (r() - 0.5) * 0.5, 1.62 + (i % 2) * 0.3, 0.93, 0.27 + (i % 3) * 0.08, r, leaf)
        for (let i = 0; i < w; i++) { const u = 0.8 + r() * (w - 1.6), y = 0.4 + r() * 1.9; m.soft(u, y, 1, 0.17, 0.045, 0.13, some(r, [hex('#e8a05a'), hex('#d8c8a0'), hex('#c86a4a')]), r, 0, undefined, 14, 1) }
        for (let i = 0; i < w * 1.3; i++) bush(m, r, [MOSS, bright], 0.7 + r() * (w - 1.4), 0.04, 0.95, 0.16, 7, 0.14, 0.75, 0)
        fairy(m, 0.9, w - 0.9, top - 0.05, 1.06, light)
        return
      }
      if (look === 'fort') {
        // Planks of every kind, nailed up by eye. Some had been a door, or a boat.
        m.box(0.4, 0, 0.55, w - 0.8, top - 0.3, 0.3, DEEP)
        for (let u = 0.4; u < w - 0.42;) { const l = Math.min(0.24 + r() * 0.2, w - 0.4 - u), y = (open ? top - 0.2 + r() * 0.42 : top - 0.06), c = r() < 0.2 ? mix(some(r, FLAGS), BARK, 0.35) : lit(mix(PLANK, BARK, r() * 0.8), 0.85 + r() * 0.25), z = 0.9 + r() * 0.05; m.box(u, 0, 0.8, l - 0.02, y, z - 0.8, c); for (const v of [0.35, 2.05]) m.box(u + l / 2 - 0.015, v + 0.03, z, 0.03, 0.03, 0.012, DEEP); u += l }
        for (const y of [0.34, 2.04]) m.box(0.5, y - 0.02, 0.94, w - 1, 0.1, 0.03, lit(BARK, 0.85))
        const many = Math.max(1, Math.round(w / 5)); for (let i = 0; i < many; i++) { const x = ((i + 0.5) * w) / many, y = 1.12, q = 0.72; m.box(x - q / 2 - 0.08, y - 0.08, 0.95, q + 0.16, q + 0.16, 0.03, CREAM); m.box(x - q / 2, y, 0.985, q, q, 0.004, lit(SKY, 1.08)); for (let j = 0; j < 4; j++) disc(m, x - q * 0.36 + j * q * 0.24, y + 0.12 + (j % 2) * 0.06, 0.992 + j * 0.001, 0.12, mix(leaf, hex('#1f4a34'), 0.3), undefined, 8); m.box(x - 0.02, y, 0.996, 0.04, q, 0.01, CREAM); m.box(x - q / 2, y + q / 2 - 0.02, 0.996, q, 0.04, 0.01, CREAM) }
        const n = Math.round(w * 1.7); for (let i = 0; i < n; i++) { const u = 0.8 + ((w - 1.6) * i) / n, y = top - 0.12 - Math.abs(Math.sin((i / n) * Math.PI * 3)) * 0.24, l = (w - 1.6) / n; m.tri([u, y, 1.04], [u + l * 0.45, y - 0.26, 1.05], [u + l * 0.9, y, 1.04], FLAGS[i % 5]) }
        return
      }
      if (look === 'glass') {
        // Panes between bent boughs, with the sky and other trees behind, over a bed of earth in planks; and what won't stay in its bed.
        m.box(0.4, 0, 0.6, w - 0.8, 0.62, 0.36, lit(BARK, 0.95)); m.box(0.4, 0.62, 0.58, w - 0.8, 0.06, 0.4, PLANK); const n = Math.round((w - 1) / 1.35), l = (w - 0.9) / n
        for (let i = 0; i < n; i++) {
          const a = 0.45 + i * l, x = a + l / 2; m.quad([a, 0.66, 0.8], [a + l, 0.66, 0.8], [a + l, 1.5, 0.8], [a, 1.5, 0.8], mix(SKY, CREAM, 0.35)); m.quad([a, 1.5, 0.8], [a + l, 1.5, 0.8], [a + l, top, 0.8], [a, top, 0.8], SKY)
          for (let j = 0; j < 3; j++) disc(m, a + l * (0.2 + j * 0.3), 0.8 + r() * 0.3, 0.81 + j * 0.002, 0.26 + r() * 0.12, mix(leaf, SKY, 0.35 + r() * 0.25), undefined, 9); if (i % 2) for (let j = 0; j < 3; j++) disc(m, x - 0.2 + j * 0.18, 1.95 + (j % 2) * 0.07, 0.812 + j * 0.001, 0.13, hex('#f4fbff'), undefined, 8)
          m.box(a, 1.48, 0.82, l, 0.045, 0.05, lit(BARK, 1.15)); m.tube([x, 0.66, 0.84], [x, top, 0.84], 0.022, 0.022, 4, lit(BARK, 1.15))
        }
        for (let i = 0; i <= n; i++) { const x = 0.45 + i * l; m.tube([x, 0, 0.88], [x, top, 0.88], 0.07, 0.055, 6, BARK); if (i < n) { m.tube([x, top - 0.45, 0.88], [x + l / 2, top - 0.02, 0.88], 0.045, 0.045, 5, BARK); m.tube([x + l, top - 0.45, 0.88], [x + l / 2, top - 0.02, 0.88], 0.045, 0.045, 5, BARK) } for (let j = 0; j < 9; j++) { const y = 0.7 + r() * (top - 0.8), s = r() < 0.5 ? -1 : 1; leafOf(m, [x, y, 0.95], [s * 0.2, -0.05, 0.06], 0.06, [0, 0.4, 0.9], lit(r() < 0.4 ? bright : leaf, 0.85 + r() * 0.3)) } }
        m.box(0.4, top - 0.03, 0.74, w - 0.8, 0.1, 0.26, BARK); for (let x = 0.5; x < w - 0.5; x += 0.16) { leafOf(m, [x, top + 0.12, 0.9], [(r() - 0.5) * 0.24, -0.26 - r() * 0.18, 0.14], 0.075, [0, 0.3, 0.95], lit(r() < 0.4 ? bright : leaf, 0.85 + r() * 0.3)) }
        return
      }
      if (look === 'roost') {
        // Withies in and out of posts, and round holes to fly in by.
        m.box(0.4, 0, 0.6, w - 0.8, top - 0.12, 0.2, lit(DEEP, 0.7)); const n = Math.round(w - 1), l = (w - 0.9) / n
        for (let j = 0, y = 0.02; y < top - 0.14; y += 0.165, j++) for (let i = 0; i < n; i++) m.box(0.45 + i * l, y, (i + j) % 2 ? 0.86 : 0.78, l, 0.14, 0.09, lit(mix(BARK, HEART, r() * 0.45), 0.72 + r() * 0.22))
        for (let i = 0; i <= n; i++) m.tube([0.45 + i * l, 0, 0.9], [0.45 + i * l, top + (open ? 0.1 + r() * 0.25 : -0.05), 0.9], 0.05, 0.04, 5, lit(BARK, 0.9))
        const many = Math.max(2, Math.round(w / 4)); for (let i = 0; i < many; i++) hole(m, ((i + 0.5) * w) / many, 2.14, 0.97, 0.34, r, leaf, true)
        for (let x = 0.5; x < w - 0.5; x += 0.13) leafOf(m, [x, top + 0.08, 0.92], [(r() - 0.5) * 0.2, -0.24 - r() * 0.3, 0.12], 0.07, [0, 0.3, 0.95], lit(r() < 0.3 ? bright : leaf, 0.7 + r() * 0.25))
        fairy(m, 0.9, w - 0.9, top - 0.2, 1.1, light)
        return
      }
      // A bank of leaves is all the wall there is, with flowers and fruit in it, and boughs along its top.
      const glade = look === 'glade', shade = glade ? 0.72 : 1
      m.box(0.35, 0, 0.6, w - 0.7, top - 0.1, 0.16, lit(leaf, 0.5))
      bank(m, r, own, 0.35, w - 0.35, u => top + (open ? 0.12 + clump(u, 0, seed) * 0.16 : 0.02), (u, v, o) => [u, v, 0.78 + o], [0, 0.25, 0.97], seed + w, shade)
      for (let x = 0.45; x < w - 0.4; x += 0.2) leafOf(m, [x, top - 0.12, 0.74], [(r() - 0.5) * 0.26, 0.3 + r() * 0.14, 0.02], 0.1, [0, 0.35, 0.94], lit(r() < 0.5 ? bright : leaf, (0.95 + r() * 0.2) * shade))
      for (let i = 0; i < w * 2; i++) { const x = 0.8 + r() * (w - 1.6), y = 0.6 + r() * (top - 1), k = 0.045 + r() * 0.025; m.soft(x, y, 1.03, k, k, k, some(r, [hex('#f8f0d8'), hex('#f0a0b0'), hex('#e8503a'), GOLD]), r, 0, undefined, 14, 0) }
      if (glade) {
        for (let i = 0, n = Math.max(2, Math.round(w / 2.6)); i < n; i++) { const x = ((i + 0.5) * w) / n + (r() - 0.5) * 0.3, y = top - 0.28 + (i % 2) * 0.22, k = 0.78 + r() * 0.25, c = [RED, hex('#e08a3a'), hex('#c8587a')][(i + seed) % 3]; m.tube([x, 0, 0.82], [x, y, 0.86], 0.2, 0.15, 9, lit(CREAM, 0.92)); m.tube([x, y - 0.42, 0.86], [x, y - 0.34, 0.86], 0.27, 0.15, 10, CREAM); m.tube([x, y - 0.02, 0.92], [x, y + 0.05, 0.92], k * 0.5, k * 0.98, 16, lit(CREAM, 0.8)); m.soft(x, y + 0.05, 0.92, k, 0.42, k * 0.68, c, r, 0, undefined, 14, 2); for (let j = 0; j < 8; j++) { const a = j * 2.4 + i, q = 0.25 + (j % 3) * 0.24, v = Math.sqrt(1 - q * q); m.soft(x + Math.cos(a) * q * k, y + 0.05 + 0.42 * v, 0.92 + Math.sin(a) * q * k * 0.68, 0.1, 0.04, 0.08, CREAM, r, 0, undefined, 14, 0) } }
        for (let i = 0; i < w * 1.5; i++) toadstool(m, 0.8 + r() * (w - 1.6), 0, 1.02, 0.3 + r() * 0.35, some(r, [RED, hex('#e8b04a'), light]), 1.1, 0)
        fairy(m, 0.9, w - 0.9, top - 0.45, 1.12, light)
      } else {
        for (const s of [-1, 1]) { const x = w / 2 + s * (w / 2 - 0.75); m.tube([x, 0, 0.9], [x - s * 0.12, top - 0.45, 0.88], 0.13, 0.1, 7, BARK); m.tube([x - s * 0.12, top - 0.45, 0.88], [x - s * 1.5, top + 0.02, 1.0], 0.1, 0.05, 6, BARK) }
        fairy(m, 1.5, w - 1.5, top - 0.1, 1.12, light)
      }
      // Where one can't stand, it has grown in.
      for (const [a, b, c, d] of shut) if (!(counter && d - b > 3)) for (let x = a + 0.35; x < c + 0.9; x += 0.5) for (let z = b + 0.35; z < d + 0.8; z += 0.55) if (z < 2.2 || r() < 0.7) bush(m, r, own, x, 0.1 + r() * 0.16 + Math.max(0, 1.6 - z) * 0.5, z, 0.36 + r() * 0.1, 20, 0.23, 0.75, 0)
    },
    sides(m, w, h, top) {
      const r = rng(seed + 66), tall = (z: number) => Math.max(0.3, top * (1 - (z / h) * 1.3) + clump(z, 1, seed) * 0.12)
      for (const s of [-1, 1]) {
        const x = s < 0 ? 0.62 : w - 0.62
        for (let z = 0.6; z < h - 0.7; z += 0.36) { const y = tall(z + 0.18); m.box(x - 0.1, 0, z, 0.2, y - 0.1, 0.36, lit(leaf, 0.5)); for (let i = 0; i < 4; i++) leafOf(m, [x + (r() - 0.5) * 0.16, y - 0.14, z + r() * 0.36], [(r() - 0.5) * 0.2, 0.2 + r() * 0.1, (r() - 0.3) * 0.2], 0.09, [-s * 0.5, 0.6, 0.6], lit(r() < 0.5 ? bright : leaf, 0.9 + r() * 0.22)) }
        // The leaves of the inner side, and of the outer.
        for (const t of [-s, s]) bank(m, r, own, 0.65, h - 0.7, tall, (u, v, o) => [x + t * (o + 0.06), v, u], [t * 0.93, 0.3, 0.2], seed + s * 3 + t, t === s ? 0.86 : 0.96)
        for (let i = 0; i < 6; i++) bush(m, r, own, x, 0.22, h - 0.75 - i * 0.24, 0.26, 14, 0.2, 0.75, 0)
      }
    },
    outside(m, w, h, mid) {
      // Beams and boughs that carry it, the tops of other trees below, a rail of rope round the front, and the ladder.
      const r = rng(seed + 70), far: [RGB, RGB] = [mix(lit(leaf, 0.76), hex('#1f3a24'), 0.18), mix(lit(mix(leaf, bright, 0.45), 0.76), hex('#1f3a24'), 0.18)]
      m.box(0.5, -0.3, 0.6, w - 1, 0.24, h - 1.3, DEEP)
      for (let x = 1.2; x < w - 1; x += 2.6) m.tube([x, -0.25, h - 0.9], [w / 2 + (x - w / 2) * 0.6, -2.4, h - 3.4], 0.1, 0.18, 6, BARK)
      for (let i = 0; i < w * 4.4; i++) { const x = -1.5 + r() * (w + 3), z = -1 + r() * (h + 3); if ((x < 0.2 || x > w - 0.2 || z > h - 0.4) && !(Math.abs(x - mid) < 1.1 && z > h - 2)) bush(m, r, far, x, -1.6 + r() * 0.5 - (z > h - 1 ? 0.35 : 0), z, 0.8 + r() * 0.5, 40, 0.54, 0.75, 0) }
      const z = h - 0.85
      for (const [a, b] of [[1, mid - 0.62], [mid + 0.62, w - 1]]) { const n = Math.max(1, Math.round((b - a) / 1.3)); for (let i = 0; i <= n; i++) { const x = a + ((b - a) * i) / n; post(m, x, z); if (i < n) for (const y of [0.52, 0.28]) m.tube([x, y, z], [x + (b - a) / n, y, z], 0.02, 0.02, 4, ROPE); if (i < n && i % 2 === seed % 2) toadstool(m, x + 0.5, -0.02, z + 0.1, 0.42, i % 4 < 2 ? RED : hex('#e8b04a'), 1, 0) } }
      for (const s of [-1, 1]) { lantern(m, mid + s * 0.62, 0.86, z, 1.0, DEEP, light); m.tube([mid + s * 0.36, 0.32, h - 0.72], [mid + s * 0.4, -2.2, h + 0.5], 0.045, 0.045, 5, BARK) }
      for (let i = 0; i < 7; i++) m.tube([mid - 0.4, -0.1 - i * 0.32, h - 0.5 + i * 0.155], [mid + 0.4, -0.1 - i * 0.32, h - 0.5 + i * 0.155], 0.03, 0.03, 5, PLANK)
      for (let i = 0; i < 9; i++) { const a = (i / 9) * Math.PI * 2; disc(m, mid + Math.cos(a) * 0.26, 0.008 + i * 0.001, h - 1.6 + Math.sin(a) * 0.14, 0.24, lit(i % 2 ? leaf : bright, 0.95), undefined, 7, 0.16) }
    },
  }
}

/** How far the front of a great trunk stands out where its little door is. */
export const DOOR = { x: -0.29, z: 1.85 * 0.99 }
/** The little door by itself, by its hinge; and two eyes of whoever lives behind it. */
export function doorModel(seed: number): Model { const m = new Model(), [, , light] = leaves(seed); arch(m, 0.29, 0, 0, 0.56, 1.1, PLANK); for (let i = -1; i < 2; i++) m.box(0.28 + i * 0.17, 0.03, 0.002, 0.016, 0.85, 0.005, DEEP); for (const y of [0.2, 0.7]) m.box(0.02, y, 0.004, 0.34, 0.05, 0.01, DEEP); m.soft(0.48, 0.48, 0.03, 0.035, 0.035, 0.035, GOLD, () => 0.5, 0, undefined, 14, 1); disc(m, 0.29, 0.84, 0.012, 0.09, light, 'glow', 10); return m }
export function eyesModel(): Model { const m = new Model(); for (const s of [-1, 1]) { disc(m, s * 0.075, 0, 0, 0.05, hex('#fff0a8'), 'glow', 9); m.box(s * 0.075 - 0.012, -0.03, 0.004, 0.024, 0.06, 0.004, DEEP) } return m }
/** A great trunk with furrows and roots, shelves of fungus and moss; and with a door in it, windows as well, and a gallery that somebody walks round. */
function trunk(m: Model, k: number, tall: number, seed: number, door: boolean) {
  const r = rng(seed + 3), own = leaves(seed), light = own[2], n = 18, ys = [-1.6, 0, 0.22, 0.6, 1.2, 1.9, 2.5, tall]
  const at = (i: number, y: number): V3 => { const j = i % n, a = (j / n) * Math.PI * 2, front = door && Math.abs(a - Math.PI / 2) < 0.3, b = k * (1 + (front ? 0 : 0.045 * (j % 2 ? 1 : -1)) + 0.05 * Math.sin(j * 1.9 + y * 0.8)) * (1 + 0.4 * Math.max(0, 1 - Math.max(0, y) / 0.7) ** 2 * (y < 0 ? 0.3 : 1) * (front ? 0.4 : 1) - y * 0.035 + Math.max(0, y - tall + 0.7) * 0.18); return [Math.cos(a) * b, y, Math.sin(a) * b * 0.86] }
  for (let j = 0; j < ys.length - 1; j++) for (let i = 0; i < n; i++) m.quad(at(i + 1, ys[j]), at(i, ys[j]), at(i, ys[j + 1]), at(i + 1, ys[j + 1]), lit(mix(BARK, MOSS, j < 3 && i % 5 === 2 ? 0.45 : 0), 0.8 + (i % 2) * 0.14 + ((i * 5 + j) % 4) * 0.045))
  for (let i = 0; i < n; i += 3) { const p = at(i, 0.2); if (!door || Math.abs(p[0]) > 0.7 || p[2] < 0) m.tube(p, [p[0] * 1.42, 0.02, p[2] * 1.42], 0.17, 0.05, 6, lit(BARK, 0.9)) }
  if (door) {
    const z = DOOR.z; arch(m, 0, 0.02, z + 0.02, 0.78, 1.26, lit(HEART, 0.9)); arch(m, 0, 0.02, z + 0.03, 0.6, 1.14, hex('#2a1c14'))
    // Two round windows with somebody's lamp behind them, and the gallery with its rail of rope.
    for (const [a, y] of [[1.02, 1.62], [2.12, 1.5]]) { const b = k * 0.98, x = Math.cos(a) * b, w = Math.sin(a) * b * 0.86 + 0.06; disc(m, x, y, w, 0.21, light, 'glow', 12); m.box(x - 0.015, y - 0.2, w + 0.005, 0.03, 0.4, 0.012, DEEP); m.box(x - 0.2, y - 0.015, w + 0.005, 0.4, 0.03, 0.012, DEEP); for (let i = 0; i < 10; i++) { const p = (j: number): V3 => [x + Math.cos((j / 10) * 6.283) * 0.23, y + Math.sin((j / 10) * 6.283) * 0.23, w]; m.tube(p(i), p(i + 1), 0.035, 0.035, 5, HEART) } }
    toadstool(m, -0.62, 0, z - 0.02, 0.8); toadstool(m, -0.82, 0, z - 0.2, 0.5, hex('#e8b04a')); m.box(0.42, 0, z - 0.05, 0.2, 0.08, 0.12, hex('#8a3a42')); m.box(0.66, 0, z - 0.1, 0.2, 0.08, 0.12, hex('#8a3a42'))
  }
  for (let i = 0; i < 9; i++) { const a = Math.PI * (0.1 + r() * 0.8), y = 0.5 + r() * 1.8; if (door && Math.abs(Math.cos(a)) < 0.3 && y < 1.5) continue; m.soft(Math.cos(a) * k * 1.0, y, Math.sin(a) * k * 0.88, 0.22, 0.05, 0.15, some(r, [hex('#e8a05a'), hex('#d8c8a0'), hex('#c86a4a')]), r, 0, undefined, 14, 1) }
  const y = door ? 2.08 : tall * 0.62, z = k * (door ? 0.9 : 0.93); m.box(-0.32, y, z - 0.1, 0.64, 0.32, 0.12, DEEP); m.box(-0.29, y + 0.03, z + 0.02, 0.58, 0.26, 0.01, lit(DEEP, 0.75)); const word = 'SWAP'; letters(m, word, -long(word, 0.034) / 2, y + 0.075, z + 0.035, 0.034, light, 'glow')
  for (const s of [-1, 1]) { m.tube([s * k * 0.6, tall - 0.5, 0.1], [s * k * 1.9, tall + 0.4, 0.3], 0.2, 0.07, 7, BARK); for (let i = 0; i < 5; i++) bush(m, r, own, s * k * (0.7 + i * 0.28 + r() * 0.1), tall + 0.12 + r() * 0.35, r() * 0.5, 0.42, 26, 0.28, 0.75, 0) }
  for (let i = 0; i < 4; i++) bush(m, r, own, (i - 1.5) * k * 0.42, tall + 0.2 + r() * 0.2, 0.2 + r() * 0.3, 0.46, 26, 0.28, 0.75, 0)
}
/** A slice of a trunk to play on, with its rings; and what grows about it. */
function slice(m: Model, k: number, y: number, r: () => number) {
  m.tube([0, 0, 0], [0, 0.14, 0], k * 1.06, k * 0.9, 13, lit(BARK, 0.85)); m.tube([0, 0.14, 0], [0, y - 0.06, 0], k * 0.9, k, 13, BARK); m.tube([0, y - 0.06, 0], [0, y, 0], k * 1.03, k * 1.03, 16, DEEP); for (let i = 0; i < 6; i++) disc(m, 0, y + 0.004 + i * 0.002, 0, k * (0.98 - i * 0.15), lit(HEART, i % 2 ? 0.88 : 1.02), undefined, 18, k * (0.98 - i * 0.15))
  for (let i = 0; i < 3; i++) m.soft(Math.cos(i * 1.1 + 0.6) * k * 0.98, 0.18 + i * 0.1, Math.sin(i * 1.1 + 0.6) * k * 0.98, 0.14, 0.035, 0.12, some(r, [hex('#e8a05a'), hex('#d8c8a0')]), r, 0, undefined, 14, 1)
}

export const TREE: PieceArt[] = [
  { piece: 'tree counter', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 2), wide = seed % 2 === 0, k = wide ? 2.35 : 1.85, [, , light] = leaves(seed)
    if (wide) { const back = new Model(); trunk(back, 1.05, 3.0, seed, false); join(m, back, 0, 0, -1.95) }
    // Half a log with its flat side up, on crooked legs; the grain shows at the ends.
    for (const x of [-k * 0.7, k * 0.7]) for (const s of [-1, 1]) m.tube([x + s * 0.12, 0, s * 0.3], [x, 0.5, s * 0.12], 0.07, 0.09, 6, DEEP)
    const n = 8; for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI, b = ((i + 1) / n) * Math.PI, p = (a: number, x: number): V3 => [x, 0.72 - Math.sin(a) * 0.4, Math.cos(a) * 0.46]; m.quad(p(b, k), p(b, -k), p(a, -k), p(a, k), lit(BARK, 0.85 + (i % 2) * 0.16)); m.tri([k, 0.72, 0], p(b, k), p(a, k), HEART); m.tri([-k, 0.72, 0], p(a, -k), p(b, -k), HEART) }
    m.box(-k, 0.71, -0.45, k * 2, 0.03, 0.9, HEART); for (let i = 0; i < 4; i++) m.box(-k + 0.05, 0.742, -0.35 + i * 0.22, k * 2 - 0.1, 0.003, 0.012, lit(HEART, 0.8))
    for (let i = 0; i < Math.floor(k * 3.6); i++) for (let j = 0; j < 2; j++) { const x = -k + 0.3 + i * 0.29; if (Math.abs(x) > 0.55 && r() < 0.82) card(m, x, 0.745, -0.16 + j * 0.32, r() < 0.45 ? FRAMES[4] : some(r, FRAMES), r() < 0.12) }
    // The scales that everything here is settled by: two leaves on a forked twig.
    const sc = new Model(); sc.tube([0, 0.74, 0], [0, 1.42, 0], 0.045, 0.03, 6, BARK); sc.tube([0, 0.74, 0], [0, 0.79, 0], 0.18, 0.12, 9, DEEP); sc.tube([-0.42, 1.32, 0], [0.42, 1.46, 0], 0.025, 0.02, 5, BARK); sc.soft(0, 1.46, 0, 0.055, 0.055, 0.055, GOLD, r)
    for (const [s, y] of [[-1, 1.32], [1, 1.46]]) { for (const t of [-0.12, 0.12]) sc.tube([s * 0.42, y, 0], [s * 0.42 + t, y - 0.34, 0], 0.006, 0.006, 3, ROPE); sc.tube([s * 0.42, y - 0.38, 0], [s * 0.42, y - 0.34, 0], 0.1, 0.17, 9, MOSS); card(sc, s * 0.42, y - 0.335, 0, s < 0 ? FRAMES[4] : FRAMES[1]) }
    join(m, sc, -k * 0.46, 0, -0.2)
    m.soft(k - 0.4, 0.8, 0.12, 0.09, 0.08, 0.09, hex('#c88a4a'), r); m.soft(k - 0.4, 0.87, 0.12, 0.095, 0.04, 0.095, DEEP, r); m.soft(k - 0.22, 0.79, 0.2, 0.07, 0.065, 0.07, hex('#c88a4a'), r)
    for (const s of [-1, 1]) lantern(m, s * k * 0.62, 1.85, 0, 3.1, DEEP, light)
    return m } },
  { piece: 'tree trunk', model: (_, seed) => { const m = new Model(); trunk(m, 1.85, 3.5, seed, true); return m } },
  { piece: 'tree stump', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 19)
    slice(m, 0.8, 0.66, r); game(m, 0, 0.68, 0, r, true)
    toadstool(m, 0.9, 0, 0.55, 0.95); toadstool(m, 1.06, 0, 0.36, 0.6); toadstool(m, -0.84, 0, 0.6, 0.7, hex('#e8b04a'))
    for (const s of [-1, 1]) { m.tube([s * 1.25, 0, 0], [s * 1.25, 0.32, 0], 0.22, 0.2, 9, BARK); disc(m, s * 1.25, 0.325, 0, 0.2, HEART, undefined, 10, 0.2); disc(m, s * 1.25, 0.327, 0, 0.1, lit(HEART, 0.86), undefined, 8, 0.1) }
    return m } },
  // Where the four play: a long slice off the side of a log, with bark on, and stumps to sit on.
  { piece: 'tree table', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 41), n = 9, edge = (i: number): V3 => { const a = (i / 18) * Math.PI * 2; return [Math.sign(Math.cos(a)) * Math.abs(Math.cos(a)) ** 0.6 * 1.02, 0.6, Math.sign(Math.sin(a)) * Math.abs(Math.sin(a)) ** 0.75 * 0.47 * (1 + 0.05 * Math.sin(i * 2.3))] }
    for (let i = 0; i < n * 2; i++) { const a = edge(i), b = edge(i + 1), low = (p: V3): V3 => [p[0] * 0.95, 0.5, p[2] * 0.9]; m.tri([0, 0.605, 0], b, a, lit(HEART, i % 2 ? 1 : 0.97)); m.quad(low(b), low(a), a, b, lit(BARK, 0.9 + (i % 3) * 0.08)) }
    for (const k of [0.72, 0.42]) for (let i = 0; i < 18; i++) { const a = edge(i), b = edge(i + 1), q = (p: V3, u: number): V3 => [p[0] * u, 0.608, p[2] * u]; m.quad(q(b, k), q(a, k), q(a, k + 0.03), q(b, k + 0.03), lit(HEART, 0.8)) }
    for (const s of [-1, 1]) for (const t of [-1, 1]) m.tube([s * 0.78, 0, t * 0.3], [s * 0.62, 0.52, t * 0.18], 0.055, 0.07, 6, BARK)
    game(m, 0, 0.612, 0, r, true); m.tube([0.05, 0.61, -0.34], [0.05, 0.72, -0.34], 0.045, 0.055, 8, hex('#8a5a38')); disc(m, 0.05, 0.722, -0.34, 0.045, CREAM, undefined, 8, 0.045)
    for (const s of [-1, 1]) { m.tube([s * 1.5, 0, 0], [s * 1.5, 0.3, 0], 0.22, 0.2, 9, BARK); disc(m, s * 1.5, 0.305, 0, 0.2, HEART, undefined, 10, 0.2); disc(m, s * 1.5, 0.307, 0, 0.1, lit(HEART, 0.86), undefined, 8, 0.1) }
    return m } },
  // The same for others: a toadstool that has come up flat, with small ones about it.
  { piece: 'tree cap table', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 43), c = [hex('#c8503a'), hex('#d8883a'), hex('#b8587a')][seed % 3], ring = (k: number, y: number) => (i: number): V3 => { const a = (i / 20) * Math.PI * 2; return [Math.cos(a) * 0.98 * k, y, Math.sin(a) * 0.52 * k] }
    m.tube([0, 0, 0], [0, 0.44, 0], 0.24, 0.17, 10, CREAM); m.tube([0, 0.3, 0], [0, 0.34, 0], 0.27, 0.18, 10, lit(CREAM, 0.9))
    const under = ring(0.35, 0.42), rim = ring(1, 0.5), lip = ring(1.0, 0.56), top = ring(0.88, 0.62); for (let i = 0; i < 20; i++) { m.quad(under(i), under(i + 1), rim(i + 1), rim(i), lit(CREAM, i % 2 ? 0.8 : 0.9)); m.quad(rim(i + 1), rim(i), lip(i), lip(i + 1), lit(c, 0.92)); m.quad(lip(i + 1), lip(i), top(i), top(i + 1), lit(c, 1.05)); m.tri([0, 0.63, 0], top(i + 1), top(i), lit(c, 1.12)) }
    for (let i = 0; i < 9; i++) { const a = i * 0.7, x = Math.cos(a) * 0.9, z = Math.sin(a) * 0.47; m.soft(x, 0.6, z, 0.08, 0.03, 0.06, CREAM, r, 0, undefined, 14, 0) }
    m.box(-0.66, 0.62, -0.34, 1.32, 0.014, 0.68, hex('#3f6a3a')); game(m, 0, 0.636, 0, r, true)
    for (const s of [-1, 1]) { m.tube([s * 1.5, 0, 0], [s * 1.5, 0.22, 0], 0.12, 0.09, 8, CREAM); m.soft(s * 1.5, 0.25, 0, 0.25, 0.1, 0.24, lit(c, 0.95), r, 0, undefined, 14, 1); for (let i = 0; i < 4; i++) m.soft(s * 1.5 + Math.cos(i * 1.6 + 0.5) * 0.15, 0.325, Math.sin(i * 1.6 + 0.5) * 0.15, 0.035, 0.015, 0.035, CREAM, r, 0, undefined, 14, 0) }
    return m } },
  { piece: 'tree nest', model: (_, seed) => {
    const m = new Model(), r = rng(seed + 23)
    m.tube([0, 0, 0], [0.04, 0.5, 0], 0.13, 0.1, 7, BARK); for (let i = 0; i < 5; i++) { const a = i * 1.257; m.tube([0.03, 0.42, 0], [Math.cos(a) * 0.42, 0.72, Math.sin(a) * 0.42], 0.055, 0.03, 5, BARK) }
    for (let i = 0; i < 70; i++) { const a = r() * 6.28, b = a + 0.5 + r() * 0.4, k = 0.4 + r() * 0.14, y = 0.66 + r() * 0.24; m.tube([Math.cos(a) * k, y, Math.sin(a) * k], [Math.cos(b) * k, y + (r() - 0.5) * 0.1, Math.sin(b) * k], 0.018, 0.012, 3, lit(some(r, [ROPE, BARK, HEART]), 0.8 + r() * 0.3)) }
    disc(m, 0, 0.72, 0, 0.42, DEEP, undefined, 12, 0.42); for (const [x, z] of [[-0.12, 0.05], [0.1, 0.12], [0.02, -0.12]]) m.soft(x, 0.8, z, 0.1, 0.13, 0.1, hex('#a8d8c8'), r); upright(m, 0.26, 0.74, 0.02, FRAMES[4], 1.2)
    return m } },
]
