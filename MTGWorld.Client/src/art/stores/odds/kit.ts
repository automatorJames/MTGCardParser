import type { Part } from '../../towns/kit.ts'
import type { Model } from '../../models.ts'
import { hex, lit, mix, type RGB } from '../../pixels.ts'
import { CREAM, disc, FRAMES, INK } from '../kit.ts'
import type { Make } from '../slots.ts'

// What the makers of odds and ends share. Things that stand along a wall have it 0.4 behind their middle (world/shops/scenes.ts).

/** Something to look at that any shop may have: what of it keeps still, and what moves. of is what the land makes things of, and r is the same each time in one shop. */
export interface Odd { still(m: Model, of: Make, r: () => number, region: number): void; parts?(of: Make, r: () => number, region: number): Part[] }

export const WHITE = hex('#fbf6ea'), RED = hex('#d0463a'), GREEN = hex('#5f9a48'), BLUE = hex('#3f76c0'), YELLOW = hex('#f0c040'), PINK = hex('#e88aa8'), PEWTER = hex('#9aa2b0'), BONE = hex('#ece2c8'), SKIN = hex('#8fbe4a'), TAU = Math.PI * 2
export const mid = () => 0.5

/** A shelf against the wall, so many tiles wide, with boards at these heights: open to the front, for things to be put on. */
export function shelves(m: Model, tiles: number, of: Make, boards: number[], tall: number, deep = 0.44) {
  const k = tiles / 2 - 0.07
  m.box(-k, 0, -0.4, k * 2, tall, 0.05, lit(of.dark, 1.15))
  for (const s of [-1, 1]) m.box(s * k - (s > 0 ? 0.07 : 0), 0, -0.36, 0.07, tall, deep, of.wood)
  for (const y of boards) { m.box(-k + 0.07, y - 0.05, -0.36, k * 2 - 0.14, 0.05, deep, of.wood); m.box(-k + 0.07, y - 0.055, deep - 0.365, k * 2 - 0.14, 0.06, 0.02, lit(of.wood, 1.2)) }
  m.box(-k - 0.04, tall, -0.42, k * 2 + 0.08, 0.07, deep + 0.08, of.dark)
}
/** A little card with a price on it. */
export const price = (m: Model, x: number, y: number, z: number) => { m.box(x - 0.05, y, z, 0.1, 0.07, 0.012, CREAM); m.box(x - 0.032, y + 0.03, z + 0.013, 0.05, 0.014, 0.003, RED) }
/** A table with four legs, by its middle. */
export function table(m: Model, w: number, d: number, y: number, top: RGB, leg: RGB) {
  for (const s of [-1, 1]) for (const t of [-1, 1]) m.box(s * (w / 2 - 0.1) - 0.045, 0, t * (d / 2 - 0.1) - 0.045, 0.09, y - 0.06, 0.09, leg)
  m.box(-w / 2, y - 0.07, -d / 2, w, 0.07, d, top); m.box(-w / 2 + 0.04, y - 0.12, -d / 2 + 0.04, w - 0.08, 0.05, d - 0.08, lit(leg, 0.9))
}
export const stool = (m: Model, x: number, z: number, c: RGB, k = 0.17) => { m.tube([x, 0, z], [x, 0.28, z], k * 0.75, k * 0.6, 7, lit(c, 0.75)); m.tube([x, 0.28, z], [x, 0.33, z], k, k, 9, c) }
/** A skull that looks south. */
export function skull(m: Model, x: number, y: number, z: number, k: number, c: RGB = BONE) {
  m.soft(x, y + 0.6 * k, z, 0.5 * k, 0.45 * k, 0.48 * k, c, mid); m.box(x - 0.27 * k, y, z - 0.05 * k, 0.54 * k, 0.32 * k, 0.45 * k, lit(c, 0.94))
  for (const s of [-1, 1]) disc(m, x + s * 0.19 * k, y + 0.58 * k, z + 0.49 * k, 0.13 * k, INK, undefined, 8)
  for (const u of [-0.12, 0, 0.12]) m.box(x + u * k - 0.015 * k, y + 0.02 * k, z + 0.401 * k, 0.03 * k, 0.16 * k, 0.005, INK)
}
/** A small dragon that sits and looks east, or west with s = -1. */
export function dragon(m: Model, x: number, y: number, z: number, k: number, c: RGB, s = 1, eye: RGB = INK) {
  m.soft(x, y + 0.2 * k, z, 0.2 * k, 0.19 * k, 0.15 * k, c, mid); m.tube([x + s * 0.1 * k, y + 0.28 * k, z], [x + s * 0.22 * k, y + 0.56 * k, z], 0.09 * k, 0.055 * k, 7, c); m.soft(x + s * 0.27 * k, y + 0.6 * k, z, 0.12 * k, 0.075 * k, 0.075 * k, lit(c, 1.1), mid)
  m.tube([x - s * 0.12 * k, y + 0.12 * k, z], [x - s * 0.42 * k, y + 0.03 * k, z + 0.08 * k], 0.08 * k, 0.012 * k, 6, c); m.box(x + s * 0.27 * k - 0.015 * k, y + 0.61 * k, z + 0.066 * k, 0.03 * k, 0.03 * k, 0.012 * k, eye, eye === INK ? undefined : 'glow')
  for (const t of [-1, 1]) { const a: [number, number, number] = [x, y + 0.32 * k, z + t * 0.05 * k], b: [number, number, number] = [x - s * 0.36 * k, y + 0.7 * k, z + t * 0.16 * k], d: [number, number, number] = [x - s * 0.4 * k, y + 0.3 * k, z + t * 0.2 * k]; m.tri(a, b, d, lit(c, 1.18)); m.tri(b, a, d, lit(c, 0.85)); m.tube([x + s * 0.21 * k, y + 0.63 * k, z + t * 0.04 * k], [x + s * 0.12 * k, y + 0.76 * k, z + t * 0.06 * k], 0.02 * k, 0.004, 4, lit(c, 1.25)); m.soft(x + s * 0.1 * k, y + 0.05 * k, z + t * 0.09 * k, 0.09 * k, 0.05 * k, 0.05 * k, c, mid) }
}
/** A picture of a card's sort on a wall or a stand, that faces south: a sky, a ground and something on it. */
export function picture(m: Model, x: number, y: number, z: number, w: number, h: number, n: number, rim: RGB) {
  const c = FRAMES[n % 5], sky = [hex('#f4d89a'), hex('#9fd0ea'), hex('#6a5a8a'), hex('#f0a060'), hex('#bfe0a0')][n % 5]
  m.box(x - w / 2 - 0.035, y - 0.035, z, w + 0.07, h + 0.07, 0.03, rim); m.box(x - w / 2, y, z + 0.03, w, h, 0.006, sky); m.box(x - w / 2, y, z + 0.034, w, h * 0.3, 0.005, mix(c, INK, 0.25))
  const u = z + 0.045
  if (n % 5 === 0) { m.box(x - 0.05 * w, y + h * 0.25, u, w * 0.1, h * 0.35, 0.004, WHITE); disc(m, x, y + h * 0.68, u, h * 0.075, hex('#f0c8a0'), undefined, 9); for (const s of [-1, 1]) m.tri(s > 0 ? [x, y + h * 0.5, u + 0.003] : [x - w * 0.34, y + h * 0.78, u + 0.003], s > 0 ? [x + w * 0.34, y + h * 0.78, u + 0.003] : [x, y + h * 0.5, u + 0.003], [x + s * w * 0.12, y + h * 0.52, u + 0.003], WHITE) }
  else if (n % 5 === 1) for (let i = 0; i < 3; i++) m.tri([x - w * 0.4 + i * w * 0.22, y + h * 0.3, u], [x - w * 0.08 + i * w * 0.22, y + h * 0.3, u], [x - w * 0.14 + i * w * 0.2, y + h * (0.55 + (i % 2) * 0.15), u], [BLUE, WHITE, lit(BLUE, 0.7)][i])
  else if (n % 5 === 2) { disc(m, x, y + h * 0.55, u, h * 0.17, BONE, undefined, 11); m.box(x - w * 0.1, y + h * 0.3, u, w * 0.2, h * 0.12, 0.004, BONE); for (const s of [-1, 1]) disc(m, x + s * w * 0.09, y + h * 0.56, u + 0.004, h * 0.045, INK, undefined, 7) }
  else if (n % 5 === 3) { m.tri([x - w * 0.42, y + h * 0.26, u], [x + w * 0.42, y + h * 0.26, u], [x, y + h * 0.82, u], hex('#6a3a34')); m.tri([x - w * 0.12, y + h * 0.66, u + 0.004], [x + w * 0.12, y + h * 0.66, u + 0.004], [x, y + h * 0.88, u + 0.004], hex('#ffb040')) }
  else { m.box(x - w * 0.05, y + h * 0.24, u, w * 0.1, h * 0.25, 0.004, hex('#7a5638')); disc(m, x, y + h * 0.6, u + 0.002, h * 0.2, GREEN, undefined, 11); disc(m, x - w * 0.12, y + h * 0.52, u + 0.004, h * 0.12, lit(GREEN, 1.2), undefined, 9) }
}
