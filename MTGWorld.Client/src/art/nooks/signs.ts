import { hash2, rng } from '../../world/rng.ts'
import { Model } from '../models.ts'
import { MOODS } from '../palette.ts'
import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { bent } from './dry.ts'

// What there is to notice where a card is hidden (world/nooks/hides.ts), before and after.

type V3 = [number, number, number]
const DRIFT = hex('#b5a58c'), DARK = hex('#241a22'), GOLD = hex('#e2b33c')
/** The stones of each land. */
const ROCK = ['#b7ae98', '#9fb0b4', '#6f6a78', '#a4604a', '#8b9080', '#9a8f9e', '#cdc2ae', '#8d8778', '#aeb3bc'].map(hex)

export function stonesModel(region: number, seed: number): Model {
  const m = new Model(), r = rng(seed)
  for (let i = 0; i < 6; i++) { const a = i * 1.05 + r() * 0.5, d = 0.42 + r() * 0.2, s = 0.1 + r() * 0.1; m.soft(Math.cos(a) * d, s * 0.4, Math.sin(a) * d * 0.8, s * 1.2, s * 0.8, s, lit(ROCK[region], 0.85 + r() * 0.3), r, 0.25) }
  return m
}
/** One that isn't from here. Somebody has painted it, and didn't get to the bottom. */
export function blueStoneModel(): Model { const m = new Model(), r = rng(3); m.soft(0, 0.13, 0, 0.23, 0.18, 0.2, hex('#4a86d8'), r, 0.16); m.soft(-0.06, 0.29, 0.03, 0.05, 0.012, 0.04, hex('#a9d0ff'), r); m.soft(0, 0.04, 0, 0.235, 0.06, 0.205, hex('#8f9096'), r, 0.1); return m }

export function driftModel(open: boolean): Model {
  const m = new Model(), r = rng(8)
  const stick = (x0: number, z0: number, x1: number, z1: number, y: number, w: number) => { bent(m, t => [x0 + (x1 - x0) * t, y + Math.sin(t * 3.1) * 0.05, z0 + (z1 - z0) * t + Math.sin(t * 5) * 0.03], w, w * 0.6, 6, 6, t => lit(DRIFT, 0.88 + ((t * 6) % 2) * 0.09)); m.tube([x0 + (x1 - x0) * 0.6, y + 0.04, z0 + (z1 - z0) * 0.6], [x0 + (x1 - x0) * 0.66 + 0.06, y + 0.17, z0 + (z1 - z0) * 0.6], w * 0.5, w * 0.2, 5, lit(DRIFT, 1.05)) }
  if (open) { stick(-0.8, -0.45, -0.1, -0.62, 0.06, 0.07); stick(0.55, 0.42, 0.85, -0.3, 0.06, 0.065) } else { stick(-0.52, -0.4, 0.5, 0.42, 0.05, 0.075); stick(0.5, -0.42, -0.48, 0.4, 0.13, 0.065) }
  for (let i = 0; i < 4; i++) m.soft(-0.6 + r() * 1.2, 0.02, 0.45 + r() * 0.15, 0.05, 0.025, 0.045, hex(['#f3d6c6', '#fff3e0'][i % 2]), r)
  return m
}
/** The heart, on a plate of bare wood where the bark was taken off; and what is behind it. */
export function heartPicture(open: boolean, seed: number): Pixels {
  const p = new Pixels(15, 17), wood = hex('#e8c48c'), cut = hex('#8a2f2a'), a = 'ABDEFHIKLMNRT'
  p.ellipse(7, 8, 6.8, 8, (x, y) => (hash2(x, y, seed) > 0.8 ? lit(wood, 0.92) : y % 4 === 0 ? lit(wood, 0.96) : wood))
  if (open) { p.ellipse(7, 8.5, 4.6, 5.6, (x, y) => lit(DARK, 1 + (y > 11 ? 0.12 : 0) + (x % 3) * 0.01)); return p }
  const heart = ['.##...##.', '####.####', '#########', '#########', '.#######.', '..#####..', '...###...', '....#....']
  heart.forEach((row, y) => [...row].forEach((c, x) => { if (c !== '#') return; const edge = [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([i, j]) => heart[y + j]?.[x + i] !== '#'); p.set(3 + x, 4 + y, edge ? cut : hex('#d9574e')) }))
  void a
  return p
}
/** A burrow in a small bank, with the corner of a tin in its mouth until that has been taken. */
export function burrowModel(region: number, open: boolean): Model {
  const m = new Model(), r = rng(6), turf = MOODS[region].ground[1], earth = MOODS[region].earth
  m.soft(0, 0, -0.32, 0.66, 0.44, 0.44, lit(turf, 0.98), r, 0.1, MOODS[region].ground[2]); m.soft(-0.5, 0, -0.18, 0.32, 0.24, 0.3, lit(turf, 0.94), r); m.soft(0, 0.13, 0.0, 0.25, 0.2, 0.13, lit(earth, 0.9), r); m.soft(0, 0.12, 0.05, 0.19, 0.155, 0.11, DARK, r)
  for (let i = 0; i < 7; i++) m.soft(-0.3 + r() * 0.6, 0.01, 0.2 + r() * 0.25, 0.07 + r() * 0.06, 0.035, 0.06, lit(earth, 0.9 + r() * 0.3), r)
  if (!open) { m.box(0.0, 0.03, 0.08, 0.16, 0.1, 0.12, hex('#c9503c')); m.box(0.02, 0.06, 0.2, 0.1, 0.035, 0.008, hex('#ffe6a8')) }
  for (let i = 0; i < 6; i++) { const x = -0.45 + i * 0.18; m.tube([x, 0.24, -0.36], [x + 0.03, 0.52 + (i % 2) * 0.07, -0.34], 0.012, 0.004, 3, lit(turf, 1.15)) }
  return m
}
/** The rabbit whose hall it is, from the front, up to the waist: the rest is in the burrow. */
export function rabbitModel(): Model {
  const m = new Model(), r = rng(2), c = hex('#b08a68'), pale = hex('#ecd9c4')
  m.soft(0, 0.02, -0.03, 0.12, 0.12, 0.12, c, r); m.soft(0, 0.16, 0, 0.095, 0.09, 0.09, lit(c, 1.05), r); m.soft(0, 0.13, 0.075, 0.05, 0.04, 0.035, pale, r); m.soft(0, 0.15, 0.108, 0.014, 0.011, 0.01, hex('#d97a7a'), r)
  for (const s of [-1, 1]) { bent(m, t => [s * (0.045 + t * 0.04), 0.22 + t * 0.22, -0.02 - t * 0.02], 0.032, 0.02, 4, 6, () => c); m.box(s * 0.062 - 0.012, 0.26, 0.003, 0.02, 0.13, 0.012, hex('#e8a898')); m.box(s * 0.05 - 0.013, 0.17, 0.077, 0.026, 0.03, 0.016, hex('#1f1a24')); m.soft(s * 0.07, 0.01, 0.1, 0.035, 0.03, 0.05, pale, r) }
  return m
}
export function cairnModel(region: number, seed: number): { pile: Model; top: Model } {
  const pile = new Model(), top = new Model(), r = rng(seed), c = ROCK[region]
  let y = 0
  for (const s of [0.36, 0.29, 0.23]) { pile.soft((r() - 0.5) * 0.08, y + s * 0.3, (r() - 0.5) * 0.06, s, s * 0.42, s * 0.85, lit(c, 0.84 + y * 0.35 + r() * 0.1), r, 0.2, undefined, 20); y += s * 0.68 }
  top.soft(0, 0.09, 0, 0.17, 0.12, 0.15, lit(c, 1.2), r, 0.2, undefined, 20)
  return { pile, top }
}
/** Turned earth where somebody dug and stamped it flat again; and the hole. */
export function moundModel(region: number, open: boolean): Model {
  const m = new Model(), r = rng(5), earth = lit(MOODS[region].earth, 0.95)
  if (!open) m.soft(0, -0.02, 0, 0.36, 0.13, 0.27, earth, r, 0.1)
  else { m.soft(0.34, 0, 0.1, 0.26, 0.16, 0.2, lit(earth, 1.1), r, 0.15); m.tube([0, 0.0, 0], [0, 0.022, 0], 0.28, 0.25, 11, DARK) }
  for (let i = 0; i < 9; i++) { const a = r() * 6.3, d = 0.3 + r() * 0.17; m.soft(Math.cos(a) * d, 0.01, Math.sin(a) * d * 0.8, 0.05, 0.035, 0.05, lit(earth, 0.8 + r() * 0.45), r) }
  return m
}
/** Something small and bright, dropped where the grass is thin: what the birds see. */
export function shinyModel(): Model { const m = new Model(), r = rng(2); m.soft(-0.1, 0.02, 0.05, 0.18, 0.05, 0.15, hex('#7a5b40'), r); m.box(-0.13, 0.02, -0.06, 0.26, 0.07, 0.17, hex('#c7ccd6')); m.box(-0.08, 0.09, -0.03, 0.16, 0.012, 0.1, GOLD, 'glow'); return m }
/** A bird on the wing, from above and a little behind; its wings are cards that beat. */
export function birdModel(region: number): { body: Model; wing: Model } {
  const body = new Model(), wing = new Model(), r = rng(1), c = region === 1 || region === 6 || region === 0 ? hex('#f6f4ee') : region === 4 || region === 5 ? hex('#5a4a66') : hex('#2f2a38')
  body.soft(0, 0, 0, 0.05, 0.05, 0.14, c, r); body.soft(0, 0.02, 0.13, 0.042, 0.042, 0.05, c, r); body.tube([0, 0.015, 0.17], [0, 0.0, 0.24], 0.015, 0.002, 4, hex('#e8a03c')); body.tri([-0.05, 0, -0.25], [0.05, 0, -0.25], [0, 0.01, -0.1], lit(c, 0.9)); body.tri([0.05, 0, -0.25], [-0.05, 0, -0.25], [0, 0.01, -0.1], lit(c, 0.8))
  const q: V3[] = [[0, 0, 0.07], [0, 0, -0.07], [0.2, 0.03, -0.09], [0.36, 0, -0.13], [0.2, 0.03, 0.04]]
  for (const [i, j, k] of [[0, 1, 2], [0, 2, 4], [4, 2, 3]]) { wing.tri(q[i], q[j], q[k], lit(c, k === 3 ? 0.72 : 1)); wing.tri(q[k], q[j], q[i], lit(c, 0.7)) }
  return { body, wing }
}
/** The tin that everybody here hides cards in: it held biscuits once. */
export function tinBoxModel(): { box: Model; lid: Model } {
  const box = new Model(), lid = new Model(), c = hex('#c9503c'), pale = hex('#ffe6a8')
  box.box(-0.19, 0, -0.13, 0.38, 0.16, 0.26, c); box.box(-0.12, 0.05, 0.128, 0.24, 0.07, 0.008, pale); box.box(-0.165, 0.158, -0.108, 0.33, 0.005, 0.216, mix(DARK, c, 0.2))
  lid.box(-0.2, 0, 0, 0.4, 0.05, 0.28, lit(c, 1.12)); lid.box(-0.1, 0.05, 0.09, 0.2, 0.006, 0.1, pale)
  return { box, lid }
}

/** One footprint, on ground of any color; the left one is turned over for the right. */
export function footprint(): Pixels { const p = new Pixels(6, 11), c: RGB = [38, 26, 34]; p.ellipse(2.6, 3.2, 2.5, 3.2, c); p.ellipse(2.6, 8.6, 1.9, 1.9, c); return p }
/** A gleam: a cross of light that comes and goes. */
export function gleam(): Pixels { const p = new Pixels(15, 15); p.rect(0, 0, 15, 15, (x, y) => { const u = Math.abs(x - 7), v = Math.abs(y - 7), d = Math.min(u, v) * 3.2 + Math.max(u, v); return d < 7.5 ? (d < 3 ? [255, 255, 255] : d < 5 ? [255, 244, 200] : [255, 214, 130]) : null }); return p }
