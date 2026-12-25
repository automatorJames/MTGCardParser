import { rng } from '../../world/rng.ts'
import { ARMS, STONES } from '../../world/nooks/lay.ts'
import { Model } from '../models.ts'
import { hex, lit, type RGB } from '../pixels.ts'
import { solidModel } from '../scenery.ts'
import { bent, disc, shifted } from './dry.ts'

// The two nooks by the water, and those who live there. The ground is at 0, and the water stands a little under it.

type V3 = [number, number, number]
const WOOD = hex('#8d6a48'), GRAY = hex('#a99c88'), IRON = hex('#4b4a55'), GOLD = hex('#e2b33c'), CREAM = hex('#f2e9d4'), SANDY = hex('#e6d39c')

// ——— The Smallest Island ———

export function islandModel(): Model {
  const m = new Model(), r = rng(6)
  shifted(m, solidModel('palm', 1, 2), -1, 0, 0.4)
  for (const [x, z] of [[-0.9, 0.22], [-1.2, 0.1], [-0.8, -0.2]]) m.soft(x, 0.06, z, 0.085, 0.09, 0.085, hex('#6a4a30'), r)
  // A flat stone on each step of the way over, worn hollow by the post.
  for (const [x, z] of STONES) { m.soft(x, 0, z, 0.46, 0.1, 0.42, hex('#9aa3a4'), r, 0.2); m.soft(x + 0.38, -0.12, z + 0.3, 0.2, 0.14, 0.18, hex('#7f8a8c'), r, 0.25) }
  // A chair for whoever waits for a letter, with a towel on it, and the start of a castle.
  for (const s of [-1, 1]) { m.tube([s * 0.22 - 0.02, 0.02, 0.85], [s * 0.22 - 0.02, 0.5, 0.35], 0.02, 0.02, 4, WOOD); m.tube([s * 0.22 - 0.02, 0.02, 0.4], [s * 0.22 - 0.02, 0.26, 0.86], 0.02, 0.02, 4, WOOD) }
  for (let i = 0; i < 6; i++) { const t = i / 6, a: V3 = [-0.22, 0.5 - t * 0.34 - Math.sin(t * 3) * 0.04, 0.36 + t * 0.44], b: V3 = [-0.22, 0.5 - (t + 1 / 6) * 0.34 - Math.sin((t + 1 / 6) * 3) * 0.04, 0.36 + (t + 1 / 6) * 0.44]; m.quad(a, b, [0.18, b[1], b[2]], [0.18, a[1], a[2]], hex(i % 2 ? '#f2e9d4' : '#4f9ed0')); m.quad([0.18, a[1], a[2]], [0.18, b[1], b[2]], b, a, hex(i % 2 ? '#d8cfb8' : '#3f86b8')) }
  m.tube([-0.95, 0, 0.95], [-0.95, 0.16, 0.95], 0.17, 0.13, 8, SANDY); m.tube([-0.95, 0.16, 0.95], [-0.95, 0.28, 0.95], 0.08, 0.06, 7, lit(SANDY, 1.1)); m.tube([-1.15, 0, 1.1], [-1.15, 0.12, 1.1], 0.09, 0.07, 7, lit(SANDY, 0.95)); m.tube([-0.95, 0.28, 0.95], [-0.95, 0.46, 0.95], 0.008, 0.008, 3, WOOD); m.tri([-0.95, 0.46, 0.95], [-0.95, 0.36, 0.95], [-0.8, 0.41, 0.95], hex('#d9574e')); m.tri([-0.95, 0.36, 0.95], [-0.95, 0.46, 0.95], [-0.8, 0.41, 0.95], hex('#d9574e'))
  for (let i = 0; i < 7; i++) m.soft(-1.2 + r() * 2.4, 0.01, -1.1 + r() * 0.8, 0.05, 0.03, 0.045, hex(['#f6d8c8', '#fff4e4', '#e8b8a8'][i % 3]), r)
  return m
}
export function mailboxModel(): Model {
  const m = new Model(), c = hex('#c8463c')
  m.tube([0, -0.05, 0], [0.02, 0.72, 0], 0.05, 0.045, 6, WOOD)
  m.box(-0.17, 0.72, -0.26, 0.34, 0.2, 0.54, c); bent(m, t => [0, 0.92, -0.26 + t * 0.54], 0.17, 0.17, 1, 14, () => lit(c, 1.08)); m.box(-0.15, 0.74, 0.275, 0.3, 0.17, 0.012, lit(c, 0.75)); m.box(-0.05, 0.8, 0.285, 0.1, 0.02, 0.012, CREAM)
  m.box(-0.1, 0.45, 0.04, 0.24, 0.16, 0.03, CREAM); m.box(-0.07, 0.54, 0.072, 0.18, 0.02, 0.006, IRON); m.box(-0.07, 0.49, 0.072, 0.12, 0.02, 0.006, IRON)
  return m
}
export function flagModel(): Model { const m = new Model(); m.box(0, -0.02, -0.02, 0.025, 0.28, 0.04, GOLD); m.box(0, 0.16, -0.02, 0.025, 0.11, 0.17, hex('#ffd95a')); return m }
/** The gull that has the post: it is on the mailbox, and has a view on every letter. */
export function gullModel(): { body: Model; head: Model; wing: Model } {
  const body = new Model(), head = new Model(), wing = new Model(), r = rng(9), white = hex('#fbfaf4'), gray = hex('#9fabb8')
  for (const s of [-1, 1]) body.tube([s * 0.04, 0, 0], [s * 0.04, 0.11, 0], 0.012, 0.012, 4, hex('#e89a3a'))
  body.soft(0, 0.19, -0.02, 0.11, 0.11, 0.19, white, r); body.tube([0, 0.2, -0.16], [0, 0.23, -0.34], 0.06, 0.015, 5, IRON)
  head.soft(0, 0.06, 0, 0.075, 0.08, 0.08, white, r); head.tube([0, 0.05, 0.06], [0, 0.03, 0.19], 0.025, 0.006, 5, hex('#f0b03a')); for (const s of [-1, 1]) head.box(s * 0.062 - 0.008, 0.07, 0.03, 0.016, 0.022, 0.02, IRON)
  wing.soft(0, 0, -0.03, 0.03, 0.075, 0.19, gray, r); wing.tube([0, 0, -0.18], [0, 0.03, -0.32], 0.03, 0.005, 4, IRON)
  return { body, head, wing }
}
export function bottleModel(): Model { const m = new Model(), g = hex('#7fc79a'); m.tube([0, 0, -0.14], [0, 0, 0.12], 0.075, 0.075, 8, g); m.tube([0, 0, 0.12], [0, 0, 0.18], 0.075, 0.03, 8, lit(g, 1.1)); m.tube([0, 0, 0.18], [0, 0, 0.27], 0.03, 0.03, 6, lit(g, 1.15)); m.tube([0, 0, 0.26], [0, 0, 0.31], 0.027, 0.022, 6, hex('#b98a5a')); m.tube([0, 0.04, -0.1], [0, 0.04, 0.1], 0.05, 0.05, 6, CREAM); m.box(-0.054, 0.03, -0.012, 0.108, 0.07, 0.024, hex('#d9574e')); return m }

// ——— Teapot Cove ———

export function wreckModel(): Model {
  const m = new Model(), r = rng(15), at = (t: number, side: number, y: number): V3 => [-2.62 + t * 3.15, y * (0.86 + (1 - t) * 0.25) + (1 - t) * 0.22 - 0.05, side * Math.sin(Math.min(1, 0.32 + t * 1.05) * 2.3) * (0.42 + y * 0.2) + (y - 0.4) * 0.16]
  // The strakes of her sides, with some sprung and two gone.
  for (const s of [-1, 1]) for (let row = 0; row < 5; row++) for (let i = 0; i < 9; i++) {
    if ((s > 0 && row === 2 && (i === 4 || i === 5)) || (s > 0 && row === 3 && i === 5) || (row === 4 && i === 7)) continue
    const a = at(i / 9, s, row * 0.17), b = at((i + 1) / 9, s, row * 0.17), c = at((i + 1) / 9, s, row * 0.17 + 0.155), d = at(i / 9, s, row * 0.17 + 0.155), col = lit(row === 4 ? hex('#5f8f9a') : WOOD, 0.78 + r() * 0.3)
    m.quad(a, b, c, d, col); m.quad(b, a, d, c, lit(col, 0.7))
  }
  for (let i = 0; i < 7; i++) m.quad(at(i / 7, -1, 0.42), at(i / 7, 1, 0.42), at((i + 0.94) / 7, 1, 0.42), at((i + 0.94) / 7, -1, 0.42), lit(GRAY, 0.78 + r() * 0.2))
  // Her stem, and at the head of it somebody who has kept smiling.
  bent(m, t => [-2.6 - Math.sin(t * 1.5) * 0.22, t * 1.2, 0], 0.09, 0.05, 5, 6, () => lit(WOOD, 0.75)); m.soft(-2.87, 1.22, 0.0, 0.1, 0.13, 0.1, hex('#e8c49a'), r); m.soft(-2.83, 1.27, 0.0, 0.12, 0.13, 0.12, hex('#d98a3a'), r); m.tube([-2.8, 1.1, 0], [-2.68, 0.78, 0], 0.07, 0.11, 7, hex('#4f8fc0'))
  // The mast, broken off, leaning; and what is left of the sail.
  m.tube([-1.15, 0.3, -0.05], [-0.72, 2.32, -0.18], 0.085, 0.065, 7, lit(WOOD, 0.9)); for (let i = 0; i < 4; i++) m.tube([-0.72, 2.3, -0.18], [-0.68 + i * 0.03, 2.42 + (i % 2) * 0.12, -0.2 + i * 0.02], 0.03, 0, 4, lit(WOOD, 1.25))
  m.tube([-1.62, 1.72, -0.16], [-0.12, 1.98, -0.14], 0.035, 0.03, 5, lit(WOOD, 0.8))
  // A chest of teacups that never got there.
  m.box(1.5, 0, -0.75, 0.5, 0.3, 0.36, lit(WOOD, 0.9), 'brick'); for (const [x, z] of [[1.4, -0.22], [2.02, -0.3]]) { m.tube([x, 0, z], [x, 0.08, z], 0.045, 0.07, 8, hex('#f6f3ea')); m.tube([x, 0.05, z], [x, 0.06, z], 0.074, 0.074, 8, hex('#5f86c4')) }
  // The arms of the cove.
  for (const [x, z] of ARMS) { m.soft(x, -0.02, z, 0.6, 0.5 + r() * 0.35, 0.56, lit(hex('#7f8f92'), 0.88 + r() * 0.2), r, 0.32, hex('#8fa86a'), 22); m.soft(x + (r() - 0.5) * 0.6, -0.2, z + 0.44, 0.3, 0.22, 0.24, hex('#6a7a80'), r, 0.3) }
  // The post of the chain that goes down into the water.
  m.tube([1.6, -0.1, 0.42], [1.6, 0.42, 0.42], 0.07, 0.06, 7, lit(WOOD, 0.75)); m.tube([1.6, 0.26, 0.42], [1.6, 0.31, 0.42], 0.09, 0.09, 8, IRON)
  return m
}
/** What is left of the sail, hung from its yard. */
export function ragModel(): Model {
  const m = new Model(), c = hex('#e8dcc0'), long = [0.62, 0.86, 0.5, 0.98, 0.7, 0.4]
  for (let i = 0; i < 6; i++) { const x = i * 0.22, y = i * 0.038, d = long[i], e = long[(i + 1) % 6]; const col = lit(c, 0.92 + (i % 2) * 0.1); m.quad([x, y - d, 0.05], [x + 0.22, y + 0.038 - e, 0.05], [x + 0.22, y + 0.038, 0], [x, y, 0], col); m.quad([x + 0.22, y + 0.038 - e, 0.05], [x, y - d, 0.05], [x, y, 0], [x + 0.22, y + 0.038, 0], lit(col, 0.8)) }
  return m
}
export function shipbellModel(): { frame: Model; bell: Model } {
  const frame = new Model(), bell = new Model(), r = rng(1)
  frame.tube([-0.2, 0, 0], [-0.2, 0.86, 0], 0.03, 0.03, 5, lit(WOOD, 0.8)); frame.tube([0.2, 0, 0], [0.2, 0.86, 0], 0.03, 0.03, 5, lit(WOOD, 0.8)); frame.box(-0.27, 0.84, -0.035, 0.54, 0.07, 0.07, WOOD)
  bell.tube([0, 0, 0], [0, -0.06, 0], 0.02, 0.05, 7, GOLD); bell.tube([0, -0.06, 0], [0, -0.2, 0], 0.07, 0.1, 10, GOLD); bell.tube([0, -0.2, 0], [0, -0.26, 0], 0.1, 0.145, 10, lit(GOLD, 1.12)); bell.soft(0, -0.28, 0, 0.03, 0.03, 0.03, IRON, r); bell.tube([0, -0.28, 0], [0, -0.42, 0], 0.008, 0.012, 4, CREAM)
  return { frame, bell }
}
/** The strongbox in the shallows, with weed on it; and a link of its chain. */
export function strongboxModel(): Model { const m = new Model(), r = rng(2), c = hex('#5f6a72'); m.box(-0.24, -0.16, -0.17, 0.48, 0.24, 0.34, c); m.box(-0.26, 0.08, -0.19, 0.52, 0.1, 0.38, lit(c, 1.15)); for (const x of [-0.17, 0.11]) m.box(x, -0.17, -0.2, 0.06, 0.36, 0.4, hex('#8a6a3a')); m.box(-0.04, 0.02, 0.18, 0.08, 0.1, 0.03, GOLD); for (let i = 0; i < 4; i++) m.soft(-0.2 + i * 0.13, 0.18, 0.1 - (i % 2) * 0.16, 0.07, 0.02, 0.06, hex('#5f9a5a'), r); return m }
export function linkModel(): Model { const m = new Model(); bent(m, t => [Math.cos(t * 6.283) * 0.04, Math.sin(t * 6.283) * 0.055, 0], 0.013, 0.013, 7, 4, () => lit(IRON, 1.3)); return m }

/** A crab from the front, without its legs: in a teapot, in a helmet, or in a small castle, which was a birthday present to somebody. */
export function crabModel(which: number): { house: Model; crab: Model; leg: Model; claw: Model } {
  const house = new Model(), crab = new Model(), leg = new Model(), claw = new Model(), r = rng(which + 40), red = hex(['#e8653c', '#d8507a', '#e8963c'][which])
  crab.soft(0, 0.07, 0.05, 0.12, 0.07, 0.09, red, r); for (const s of [-1, 1]) { crab.tube([s * 0.05, 0.11, 0.1], [s * 0.06, 0.23, 0.13], 0.012, 0.012, 4, lit(red, 0.9)); crab.soft(s * 0.06, 0.25, 0.13, 0.032, 0.036, 0.032, hex('#fffdf4'), r); crab.box(s * 0.06 - 0.013, 0.235, 0.158, 0.026, 0.032, 0.012, hex('#1f1a24')) }
  leg.tube([0, 0, 0], [0.12, 0.05, 0], 0.018, 0.014, 4, red); leg.tube([0.12, 0.05, 0], [0.17, -0.06, 0], 0.014, 0.006, 4, lit(red, 0.85))
  claw.tube([0, 0, 0], [0.09, 0.03, 0.07], 0.018, 0.018, 4, red); claw.soft(0.11, 0.05, 0.11, 0.055, 0.045, 0.055, lit(red, 1.08), r); claw.tube([0.09, 0.07, 0.13], [0.08, 0.12, 0.17], 0.022, 0.004, 4, lit(red, 1.15)); claw.tube([0.13, 0.07, 0.13], [0.15, 0.11, 0.17], 0.02, 0.004, 4, lit(red, 1.15))
  if (which === 0) {
    const c = hex('#f4efe2'), blue = hex('#4f7fc0')
    house.soft(0, 0.22, -0.08, 0.22, 0.18, 0.2, c, r); house.tube([0, 0.37, -0.08], [0, 0.4, -0.08], 0.11, 0.09, 10, blue); house.soft(0, 0.44, -0.08, 0.035, 0.035, 0.035, blue, r)
    bent(house, t => [0.19 + t * 0.16, 0.18 + t * t * 0.2, -0.08], 0.045, 0.025, 4, 6, () => c); bent(house, t => [-0.18 - Math.sin(t * 3.14) * 0.13, 0.12 + t * 0.2, -0.08], 0.022, 0.022, 6, 5, () => blue)
    for (let i = 0; i < 6; i++) { const a = 0.5 + i * 0.43; house.soft(Math.cos(a) * 0.2, 0.24, -0.08 + Math.sin(a) * 0.185, 0.03, 0.03, 0.015, blue, r) }
  } else if (which === 1) {
    const c = hex('#a8b4c0'); house.soft(0, 0.2, -0.08, 0.2, 0.2, 0.2, c, r); house.tube([0, 0.13, -0.08], [0, 0.17, -0.08], 0.225, 0.225, 12, lit(c, 0.8)); house.box(-0.02, 0.18, 0.08, 0.04, 0.16, 0.05, lit(c, 0.85)); bent(house, t => [0, 0.38 + Math.sin(t * 2.6) * 0.14, 0.02 - t * 0.34], 0.05, 0.03, 6, 5, t => lit(hex('#d8404a'), 0.95 + t * 0.2)); for (const s of [-1, 1]) house.tube([s * 0.17, 0.26, -0.08], [s * 0.3, 0.42, -0.1], 0.035, 0, 5, CREAM)
  } else {
    const c = hex('#d9cbb0'); house.box(-0.19, 0.07, -0.24, 0.38, 0.24, 0.32, c, 'brick'); for (const [x, z] of [[-0.19, 0.08], [0.19, 0.08], [-0.19, -0.24], [0.19, -0.24]]) { house.tube([x, 0.05, z], [x, 0.4, z], 0.065, 0.06, 8, lit(c, 1.05)); house.tube([x, 0.4, z], [x, 0.56, z], 0.085, 0, 8, hex('#7a5aa0')) } for (let i = 0; i < 4; i++) house.box(-0.13 + i * 0.075, 0.31, 0.05, 0.045, 0.05, 0.035, lit(c, 1.08)); house.tube([0, 0.3, -0.1], [0, 0.66, -0.1], 0.008, 0.008, 3, WOOD); for (const f of [1, -1]) { const q: V3[] = [[0, 0.66, -0.1], [0, 0.54, -0.1], [0.16, 0.6, -0.1]]; house.tri(q[0], q[f > 0 ? 1 : 2], q[f > 0 ? 2 : 1], hex('#e8b83c')) }
  }
  return { house, crab, leg, claw }
}
export const sandColor: RGB = SANDY
export { disc }
