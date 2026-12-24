import type { Area } from './area.ts'

interface Costs {
  /** The cost of stepping onto a tile, or Infinity. */
  enter(k: number, from: number): number
  diagonal: boolean
  /** The least any step may cost, which keeps the estimate honest. */
  least: number
  limit?: number
}

const DIRS = [1, 0, -1, 0, 0, 1, 0, -1, 1, 1, 1, -1, -1, 1, -1, -1]

/** A* over the tiles. Where the goal can't be reached, the way to the nearest tile that can. */
export function findTiles(a: Area, start: number, goal: number, c: Costs): number[] {
  const { w, h } = a
  const gx = goal % w, gy = (goal / w) | 0
  const g = new Float32Array(w * h).fill(Infinity)
  const from = new Int32Array(w * h).fill(-1)
  const done = new Uint8Array(w * h)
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
