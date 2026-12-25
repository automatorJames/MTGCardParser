import { COLOR_ACCENT } from './palette.ts'
import { Model } from './models.ts'
import { hex, lit } from './pixels.ts'

const WOOD = hex('#8a5a34'), PAPER = hex('#f3e6c4'), INK = hex('#3a2a35')
/** What packs look like from across the street. */
export const FOILS = ['#5f74d8', '#d8713a', '#4fae6a', '#a65fc8', '#d8b23a', '#4fb3c8', '#c84f6a'].map(hex)

/** A board on two legs, with three packs painted on it, facing south. */
export function posterModel(region: number): Model {
  const m = new Model(), accent = hex(COLOR_ACCENT[region]), lean = (y: number) => 0.2 - y * 0.16
  const slab = (x: number, y: number, w: number, h: number, out: number, c: [number, number, number]) => {
    const z0 = lean(y) + out, z1 = lean(y + h) + out
    m.quad([x, y, z0], [x + w, y, z0], [x + w, y + h, z1], [x, y + h, z1], c)
  }
  for (const x of [-0.46, 0.4]) { m.box(x, 0, 0.16, 0.06, 0.16, 0.06, WOOD); m.tube([x + 0.03, 0, -0.32], [x + 0.03, 1.28, 0], 0.035, 0.03, 5, lit(WOOD, 0.8)) }
  // The board itself has a thickness, and so has its frame.
  const back = (x: number) => { m.quad([x, 0.14, lean(0.14)], [x, 0.14, lean(0.14) - 0.06], [x, 1.32, lean(1.32) - 0.06], [x, 1.32, lean(1.32)], lit(WOOD, 0.8)); m.quad([x, 1.32, lean(1.32)], [x, 1.32, lean(1.32) - 0.06], [x, 0.14, lean(0.14) - 0.06], [x, 0.14, lean(0.14)], lit(WOOD, 0.8)) }
  back(-0.5); back(0.5)
  m.quad([-0.5, 1.32, lean(1.32)], [0.5, 1.32, lean(1.32)], [0.5, 1.32, lean(1.32) - 0.06], [-0.5, 1.32, lean(1.32) - 0.06], lit(WOOD, 1.25))
  slab(-0.5, 0.14, 1, 1.18, 0, WOOD); slab(-0.44, 0.2, 0.88, 1.06, 0.006, PAPER)
  slab(-0.44, 1.04, 0.88, 0.22, 0.012, accent)
  // Letters no one could read from here, and three packs in a fan.
  for (const [x, w] of [[-0.34, 0.1], [-0.2, 0.05], [-0.12, 0.13], [0.05, 0.08], [0.17, 0.16]]) slab(x, 1.1, w, 0.09, 0.018, hex('#fff6dc'))
  ;[[-0.32, 3], [-0.1, 0], [0.12, 1]].forEach(([x, f], i) => { const y = i === 1 ? 0.56 : 0.5; slab(x, y, 0.2, 0.4, 0.016 + i * 0.003, FOILS[f]); slab(x, y + 0.35, 0.2, 0.05, 0.022 + i * 0.003, lit(FOILS[f], 1.4)); slab(x + 0.04, y + 0.12, 0.12, 0.15, 0.022 + i * 0.003, lit(FOILS[f], 0.6)) })
  for (const [y, w] of [[0.4, 0.66], [0.32, 0.5]]) slab(-w / 2, y, w, 0.035, 0.014, INK)
  // A little flag on the corner.
  m.tube([0.46, 1.3, 0], [0.46, 1.72, 0], 0.018, 0.014, 5, lit(WOOD, 1.1)); for (const turn of [false, true]) { const pts: [number, number, number][] = [[0.47, 1.7, 0.01], [0.47, 1.5, 0.01], [0.78, 1.6, 0.05]]; if (turn) pts.reverse(); m.tri(pts[0], pts[1], pts[2], accent) }
  return m
}
