import { hex, lit, type RGB } from '../pixels.ts'
import type { Builder, V3 } from './kit.ts'

// What the grandest of a land's card shops have on their roofs, in the order of the lands. Each stands on a spot, given by its foot, and reaches about two tiles up.

type Wonder = (b: Builder, x: number, y: number, z: number, side: number, smoke: V3[]) => void
const GOLD = hex('#e6b94c'), PALE = hex('#fff2b8'), INK = hex('#2d2835'), CREAM = hex('#f6efdf')
const post = (b: Builder, x: number, y: number, z: number, high: number, c: RGB) => { b.tube([x, y - 0.6, z], [x, y + high, z], 0.13, 0.09, 7, c) }

/** A golden sun with rays. */
const sun: Wonder = (b, x, y, z) => {
  post(b, x, y, z, 0.5, GOLD); const h = y + 1.35
  for (let i = 0; i < 12; i++) { const a = (i * Math.PI) / 6, u = Math.cos(a), v = Math.sin(a), long = i % 2 ? 1.02 : 1.25, p: [V3, V3, V3] = [[x + u * 0.62 - v * 0.15, h + v * 0.62 + u * 0.15, z], [x + u * 0.62 + v * 0.15, h + v * 0.62 - u * 0.15, z], [x + u * long, h + v * long, z]]; b.tri(...p, GOLD); b.tri(p[2], p[1], p[0], GOLD) }
  b.disc(x, h, z - 0.08, 0.68, 0.16, GOLD, 'plain', 18); b.disc(x, h, z + 0.07, 0.56, 0.05, PALE, 'glow', 18); for (const s of [-1, 1]) b.box(x + s * 0.2 - 0.05, h + 0.08, z + 0.12, 0.1, 0.12, 0.02, INK); for (let i = 0; i < 5; i++) b.box(x - 0.23 + i * 0.1, h - 0.2 - Math.sin((i / 4) * Math.PI) * 0.09, z + 0.12, 0.09, 0.06, 0.02, INK)
}
/** A shell that stands open, with a pearl in it that shines. */
const pearl: Wonder = (b, x, y, z) => {
  const pink = hex('#f0a8c0'), h = y + 0.25
  post(b, x, y, z, 0.2, hex('#4a6a7a'))
  for (let i = 0; i < 9; i++) { const f = (j: number): V3 => { const a = Math.PI * (0.06 + (j / 9) * 0.88); return [x - Math.cos(a) * 1.05, h + 0.12 + Math.sin(a) * 1.35, z - 0.32 - Math.sin(a) * 0.25] }, k = i % 2 ? pink : lit(pink, 1.12); b.tri([x, h, z - 0.1], f(i + 1), f(i), lit(k, 0.8)); b.tri([x, h, z - 0.05], f(i), f(i + 1), k); const g = (j: number): V3 => { const a = Math.PI * (0.04 + (j / 9) * 0.92); return [x - Math.cos(a) * 1.02, h + 0.1 - Math.sin(a) * 0.12, z + Math.sin(a) * 0.85] }; b.tri([x, h, z - 0.1], g(i), g(i + 1), k); b.tri([x, h - 0.12, z - 0.1], g(i + 1), g(i), lit(k, 0.7)) }
  b.tube([x, h + 0.05, z + 0.22], [x, h + 0.2, z + 0.22], 0.2, 0.4, 12, hex('#ffffff'), 'glow'); b.tube([x, h + 0.2, z + 0.22], [x, h + 0.55, z + 0.22], 0.4, 0.4, 12, hex('#ffffff'), 'glow'); b.tube([x, h + 0.55, z + 0.22], [x, h + 0.75, z + 0.22], 0.4, 0.16, 12, hex('#ffffff'), 'glow')
}
/** The moon, caught on a spike, with bats about it. */
const moon: Wonder = (b, x, y, z, side) => {
  post(b, x, y, z, 0.35, hex('#2f2735')); const h = y + 1.3, pale = hex('#eaf6c0')
  b.disc(x, h, z - 0.12, 1.02, 0.16, hex('#4a4054'), 'plain', 20); b.disc(x, h, z + 0.03, 0.94, 0.05, pale, 'glow', 20); for (const [u, v, r] of [[-0.35, 0.3, 0.2], [0.3, -0.15, 0.27], [-0.2, -0.45, 0.14], [0.42, 0.45, 0.12]]) b.disc(x + u * side, h + v, z + 0.07, r, 0.02, hex('#c2d490'), 'glow', 9)
  for (const [u, v, k] of [[-1.15, 0.6, 1], [1.05, 0.95, 0.8], [0.6, -0.55, 0.7]]) for (const s of [-1, 1]) { const o: V3 = [x + u * side, h + v, z + 0.25], p: [V3, V3, V3] = [o, [o[0] + s * 0.42 * k, o[1] + 0.2 * k, o[2]], [o[0] + s * 0.24 * k, o[1] - 0.12 * k, o[2]]]; b.tri(...p, INK); b.tri(p[2], p[1], p[0], INK) }
}
/** A dragon who sleeps where it is warm. */
const dragon: Wonder = (b, x, y, z, side, smoke) => {
  const red = hex('#c8402f'), belly = hex('#f0b070'), at = (u: number, v: number, w: number): V3 => [x + u * side, y + v, z + w], h = 0.35
  const back: [number, number, number, number][] = [[-1.5, 0.12, 0.5, 0.05], [-1.35, 0.15, 0.1, 0.13], [-0.95, 0.25, -0.12, 0.24], [-0.4, 0.45, -0.15, 0.42], [0.15, 0.5, -0.05, 0.46], [0.6, 0.55, 0.15, 0.32], [0.85, 0.75, 0.4, 0.22], [1.05, 0.68, 0.68, 0.24]]
  for (let i = 1; i < back.length; i++) { const [a, e] = [back[i - 1], back[i]]; b.tube(at(a[0], a[1] + h * 0.3, a[2]), at(e[0], e[1] + h * 0.3, e[2]), a[3], e[3], 9, i % 2 ? red : lit(red, 1.1)); if (i > 1) { const p = at(a[0], a[1] + a[3] + 0.1, a[2]); b.tube(p, [p[0] - side * 0.08, p[1] + 0.26, p[2]], 0.1, 0, 4, GOLD) } }
  // Head on its paws, one eye shut, and smoke.
  const [hx, hy, hz] = at(1.1, 0.72, 0.85); b.ball(hx, hy, hz, 0.32, red, 0.85); b.ball(hx + side * 0.12, hy - 0.08, hz + 0.3, 0.22, lit(red, 1.12), 0.75); b.ball(hx + side * 0.12, hy - 0.2, hz + 0.26, 0.2, belly, 0.5); for (const s of [-1, 1]) { b.tube([hx + s * 0.14, hy + 0.2, hz - 0.1], [hx + s * 0.24, hy + 0.58, hz - 0.35], 0.08, 0, 5, CREAM); b.box(hx + s * 0.15 - 0.07, hy + 0.08, hz + 0.27, 0.14, 0.03, 0.05, INK) } smoke.push([hx + side * 0.15, hy + 0.1, hz + 0.45])
  for (const s of [-1, 1]) { const root = at(-0.05, 0.85, s * 0.3 - 0.1), tip = at(-0.9, 1.75, s * 0.75 - 0.2), low = at(-1.2, 0.75, s * 0.8 - 0.15), mid = at(-0.55, 0.6, s * 0.6 - 0.1); for (const q of [[root, tip, low], [root, low, mid]] as [V3, V3, V3][]) { b.tri(...q, lit(red, 0.78)); b.tri(q[2], q[1], q[0], lit(red, 0.78)) } b.beam(root, tip, 0.05, GOLD); b.beam(tip, low, 0.03, GOLD) }
}
/** A young oak full of lanterns that has come up through the roof. */
const oak: Wonder = (b, x, y, z) => {
  const bark = hex('#7a5636'), leaf = hex('#e0a030')
  b.tube([x, y - 0.8, z], [x, y + 0.9, z], 0.24, 0.16, 8, bark); for (const s of [-1, 1]) b.beam([x, y + 0.6, z], [x + s * 0.7, y + 1.1, z + 0.1], 0.07, bark)
  for (const [u, v, w, s] of [[-0.7, 1.3, 0, 0.62], [0.7, 1.35, 0, 0.62], [0, 1.75, -0.1, 0.8], [0, 1.25, 0.35, 0.5]]) b.blob(x + u, y + v, z + w, s, s * 0.75, s * 0.85, lit(leaf, 0.9 + b.r() * 0.2), b.r, 0.14)
  for (const [u, v, w] of [[-1, 0.75, 0.4], [-0.45, 0.85, 0.75], [0.4, 0.75, 0.8], [0.95, 0.85, 0.45], [0, 1.15, 0.9]]) { b.beam([x + u, y + v + 0.15, z + w], [x + u, y + v + 0.45, z + w - 0.15], 0.012, INK); b.box(x + u - 0.09, y + v - 0.08, z + w - 0.09, 0.18, 0.22, 0.18, hex('#fff0a0'), 'glow'); b.box(x + u - 0.11, y + v + 0.14, z + w - 0.11, 0.22, 0.04, 0.22, INK) }
}
/** A balloon of patches, moored to the ridge. */
const balloon: Wonder = (b, x, y, z, side) => {
  const X = x + side * 0.1, h = y + 1.75, cloths = ['#b05a7a', '#f0dce8', '#566a86', '#e0c070'].map(c => hex(c)), n = 12, rows = [[0.12, -0.95], [0.5, -0.62], [0.82, -0.18], [0.86, 0.22], [0.62, 0.62], [0.22, 0.82], [0, 0.86]]
  for (let j = 1; j < rows.length; j++) for (let i = 0; i < n; i++) { const p = (k: number, [s, v]: number[]): V3 => { const a = (k / n) * Math.PI * 2; return [X + Math.cos(a) * s, h + v, z + Math.sin(a) * s] }; b.quad(p(i + 1, rows[j - 1]), p(i, rows[j - 1]), p(i, rows[j]), p(i + 1, rows[j]), cloths[(Math.floor(i / 2) + (j > 3 ? 1 : 0)) % 4]) }
  b.box(X - 0.24, y + 0.28, z - 0.2, 0.48, 0.3, 0.4, hex('#9a6a3a')); b.box(X - 0.27, y + 0.55, z - 0.23, 0.54, 0.06, 0.46, hex('#6a4524')); for (const u of [-1, 1]) for (const w of [-1, 1]) b.beam([X + u * 0.22, y + 0.6, z + w * 0.18], [X + u * 0.4, h - 0.7, z + w * 0.3], 0.012, INK)
  b.box(X - 0.07, y + 0.68, z - 0.07, 0.14, 0.18, 0.14, hex('#ffd070'), 'glow'); b.beam([X, y + 0.3, z], [x, y - 0.5, z], 0.02, INK); for (const [i, u] of [-0.12, 0.08].entries()) b.box(X + u, y + 0.58, z + 0.14, 0.1, 0.16, 0.02, cloths[i + 2])
}
/** Crystals as tall as a person, that give back at night what light they had by day. */
const crystals: Wonder = (b, x, y, z, side) => {
  for (const [u, w, h, t, r, c] of [[0, 0, 2.2, 0.1, 0.34, '#c8fff0'], [-0.55, 0.15, 1.5, -0.35, 0.25, '#8ae0d8'], [0.55, 0.1, 1.65, 0.4, 0.26, '#e8d8ff'], [-0.25, 0.45, 0.95, -0.2, 0.2, '#e8d8ff'], [0.35, 0.5, 1, 0.3, 0.2, '#c8fff0']] as const) { const k = hex(c), a: V3 = [x + u * side, y - 0.3, z + w], m: V3 = [a[0] + t * h * 0.35 * side, a[1] + h * 0.75, a[2]], e: V3 = [a[0] + t * h * 0.5 * side, a[1] + h * 1.08, a[2]]; for (const [p, q, r0, r1] of [[a, m, r * 0.75, r], [m, e, r, 0]] as [V3, V3, number, number][]) for (let i = 0; i < 6; i++) { const f = (j: number, o: V3, d: number): V3 => { const g = (j * Math.PI) / 3; return [o[0] + Math.cos(g) * d, o[1], o[2] + Math.sin(g) * d] }; b.quad(f(i + 1, p, r0), f(i, p, r0), f(i, q, r1), f(i + 1, q, r1), lit(k, [0.55, 0.8, 0.65, 0.72, 0.5, 0.6][i]), 'glow') } }
}
/** A clock with all its works showing. */
const clock: Wonder = (b, x, y, z, side) => {
  const h = y + 1.25, brass = hex('#c9954a'), teeth = (X: number, Y: number, Z: number, r: number, n: number, c: RGB) => { b.disc(X, Y, Z, r, 0.1, c, 'plain', 16); for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2, u = Math.cos(a), v = Math.sin(a), q = (d: number, s: number): V3 => [X + u * d - v * s, Y + v * d + u * s, Z + 0.1]; b.quad(q(r - 0.02, -0.1), q(r + 0.17, -0.07), q(r + 0.17, 0.07), q(r - 0.02, 0.1), lit(c, 1.08)); b.quad(q(r - 0.02, 0.1), q(r + 0.17, 0.07), q(r + 0.17, -0.07), q(r - 0.02, -0.1), lit(c, 0.7)) } }
  post(b, x, y, z, 0.5, hex('#4f4438')); teeth(x, h, z - 0.05, 0.98, 14, brass); b.disc(x, h, z + 0.05, 0.82, 0.05, hex('#fff0c8'), 'glow', 20); for (let i = 0; i < 12; i++) { const a = (i * Math.PI) / 6; b.beam([x + Math.cos(a) * 0.66, h + Math.sin(a) * 0.66, z + 0.12], [x + Math.cos(a) * 0.76, h + Math.sin(a) * 0.76, z + 0.12], 0.025, INK) }
  b.beam([x, h, z + 0.14], [x + 0.38 * side, h + 0.16, z + 0.14], 0.04, INK); b.beam([x, h, z + 0.15], [x + 0.05, h + 0.6, z + 0.15], 0.03, INK); b.disc(x, h, z + 0.12, 0.09, 0.06, brass); teeth(x + side * 1.15, h - 0.85, z + 0.05, 0.42, 9, hex('#5f8f7c')); teeth(x - side * 1.05, h + 0.85, z - 0.15, 0.33, 8, hex('#b56a35'))
}
/** A ball of light, with rings round it that touch nothing. */
const orb: Wonder = (b, x, y, z) => {
  const h = y + 1.35, light = hex('#c8f4ff'), ring = (r: number, tilt: number, turn: number, c: RGB) => { const n = 22, p = (i: number): V3 => { const a = (i / n) * Math.PI * 2, u = Math.cos(a) * r, v = Math.sin(a) * r, Y = v * Math.sin(tilt), Z = v * Math.cos(tilt); return [x + u * Math.cos(turn) + Y * Math.sin(turn), h + Y * Math.cos(turn) - u * Math.sin(turn), z + Z] }; for (let i = 0; i < n; i++) b.tube(p(i), p(i + 1), 0.045, 0.045, 5, c) }
  b.tube([x, y - 0.4, z], [x, y + 0.25, z], 0.32, 0.12, 9, hex('#a4a9b3')); b.tube([x, y + 0.25, z], [x, y + 0.32, z], 0.24, 0.24, 9, GOLD)
  const rows = [[0, -0.52], [0.32, -0.4], [0.5, -0.12], [0.5, 0.12], [0.32, 0.4], [0, 0.52]]; for (let j = 1; j < rows.length; j++) for (let i = 0; i < 12; i++) { const p = (k: number, [s, v]: number[]): V3 => { const a = (k / 12) * Math.PI * 2; return [x + Math.cos(a) * s, h + v, z + Math.sin(a) * s] }; b.quad(p(i + 1, rows[j - 1]), p(i, rows[j - 1]), p(i, rows[j]), p(i + 1, rows[j]), lit(light, 0.8 + j * 0.05), 'glow') }
  ring(0.85, 0.5, 0.35, GOLD); ring(1.08, 0.95, -0.5, hex('#c49a4c'))
}
export const WONDERS: readonly Wonder[] = [sun, pearl, moon, dragon, oak, balloon, crystals, clock, orb]
