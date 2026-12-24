import { type Area, groundAt, Hurdle, WATER } from './area.ts'

interface Costs {
  /** The cost of stepping onto a tile, or Infinity. */
  enter(k: number, from: number): number
  diagonal: boolean
  /** The least any step may cost, which keeps the estimate honest. */
  least: number
  limit?: number
}

const DIRS = [1, 0, -1, 0, 0, 1, 0, -1, 1, 1, 1, -1, -1, 1, -1, -1]

/** Kept from one search to the next, as a map's worth of it is a lot to throw away. No search begins within another. */
let scratch = { g: new Float32Array(0), from: new Int32Array(0), done: new Uint8Array(0) }

/** A* over the tiles. Where the goal can't be reached, the way to the nearest tile that can. */
export function findTiles(a: Area, start: number, goal: number, c: Costs): number[] {
  const { w, h } = a
  const gx = goal % w, gy = (goal / w) | 0
  if (scratch.g.length !== w * h) scratch = { g: new Float32Array(w * h), from: new Int32Array(w * h), done: new Uint8Array(w * h) }
  const { g, from, done } = scratch
  g.fill(Infinity); from.fill(-1); done.fill(0)
  const heap: number[] = [], key: number[] = []
  const push = (k: number, f: number) => {
    let i = heap.length
    heap.push(k); key.push(f)
    while (i > 0) {
      const p = (i - 1) >> 1
      if (key[p] <= f) break
      heap[i] = heap[p]; key[i] = key[p]; i = p
    }
    heap[i] = k; key[i] = f
  }
  const pop = () => {
    const top = heap[0], k = heap.pop()!, f = key.pop()!
    const n = heap.length
    if (n) {
      let i = 0
      for (;;) {
        let m = i * 2 + 1
        if (m >= n) break
        if (m + 1 < n && key[m + 1] < key[m]) m++
        if (key[m] >= f) break
        heap[i] = heap[m]; key[i] = key[m]; i = m
      }
      heap[i] = k; key[i] = f
    }
    return top
  }
  const guess = (k: number) => {
    const dx = Math.abs((k % w) - gx), dy = Math.abs(((k / w) | 0) - gy)
    return c.least * (c.diagonal ? Math.max(dx, dy) + 0.414 * Math.min(dx, dy) : dx + dy)
  }
  g[start] = 0
  push(start, guess(start))
  let best = start, bestGuess = guess(start), steps = 0
  while (heap.length && steps++ < (c.limit ?? 1e9)) {
    const k = pop()
    if (done[k]) continue
    done[k] = 1
    const e = guess(k)
    if (e < bestGuess) { best = k; bestGuess = e }
    if (k === goal) break
    const x = k % w, y = (k / w) | 0
    for (let d = 0; d < (c.diagonal ? 16 : 8); d += 2) {
      const nx = x + DIRS[d], ny = y + DIRS[d + 1]
      if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue
      const n = ny * w + nx
      if (done[n]) continue
      let cost = c.enter(n, k)
      if (cost === Infinity) continue
      if (d >= 8) {
        // No squeezing between two blocked corners.
        if (c.enter(y * w + nx, k) === Infinity || c.enter(ny * w + x, k) === Infinity) continue
        cost *= 1.414
      }
      const t = g[k] + cost
      if (t < g[n]) { g[n] = t; from[n] = k; push(n, t + guess(n)) }
    }
  }
  const path: number[] = []
  for (let k = best; k !== -1; k = from[k]) path.push(k)
  return path.reverse()
}

export type Point = { x: number; y: number }

const clear = (a: Area, x0: number, y0: number, x1: number, y1: number, pad: number, wade: boolean, hop: boolean) => {
  const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0) * 5) + 1
  const l = Math.hypot(x1 - x0, y1 - y0) || 1
  const px = (-(y1 - y0) / l) * pad, py = ((x1 - x0) / l) * pad
  for (let s = 0; s <= n; s++) {
    const x = x0 + ((x1 - x0) * s) / n, y = y0 + ((y1 - y0) * s) / n
    for (const m of [-1, 1]) {
      const i = Math.floor(x + px * m), j = Math.floor(y + py * m)
      if (i < 0 || j < 0 || i >= a.w || j >= a.h || (a.blocked[j * a.w + i] && !(wade && a.blocked[j * a.w + i] === WATER)) || (!hop && a.hurdle[j * a.w + i] === Hurdle.Low)) return false
    }
  }
  return true
}

/** A way for the player, who can wade, from one point to another as few straight legs, or to as near as one can get. */
export function findPath(a: Area, sx: number, sy: number, tx: number, ty: number): Point[] {
  const at = (x: number, y: number) =>
    Math.max(0, Math.min(a.h - 1, Math.floor(y))) * a.w + Math.max(0, Math.min(a.w - 1, Math.floor(x)))
  const goal = at(tx, ty)
  const tiles = findTiles(a, at(sx, sy), goal, {
    // A jump costs a little more than a few steps round, and wading takes twice as long as walking.
    enter: (k, from) => ((a.blocked[k] && a.blocked[k] !== WATER) || (k === goal && a.hurdle[k]) ? Infinity : a.hurdle[k] ? 4 : groundAt(a, k % a.w, (k / a.w) | 0) > groundAt(a, from % a.w, (from / a.w) | 0) ? 2.5 : a.blocked[k] === WATER ? 2.2 : 1),
    diagonal: true,
    least: 1,
    limit: 30000,
  })
  const pts: Point[] = tiles.map(k => ({ x: (k % a.w) + 0.5, y: ((k / a.w) | 0) + 0.5 }))
  pts[0] = { x: sx, y: sy }
  if (tiles[tiles.length - 1] === goal && tiles.length > 1) pts[pts.length - 1] = { x: tx, y: ty }
  const path: Point[] = []
  let i = 0
  while (i < pts.length - 1) {
    let j = Math.min(pts.length - 1, i + 40)
    // A short cut goes through water only where the way does anyway.
    const wade = () => { for (let n = i; n <= j; n++) if (a.blocked[tiles[n]] === WATER) return true; return false }
    // Nor does it lead over a stone the way goes round.
    const hop = () => { for (let n = i; n <= j; n++) if (a.hurdle[tiles[n]] === Hurdle.Low) return true; return false }
    while (j > i + 1 && !clear(a, pts[i].x, pts[i].y, pts[j].x, pts[j].y, 0.27, wade(), hop())) j--
    path.push(pts[j])
    i = j
  }
  return path
}
