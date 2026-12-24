import type { RGB } from './pixels.ts'

// The colors of a run of slashes. The first is always the plain one. Each after it that follows in time moves on round
// the rainbow, at first by a little and nearly evenly, and the longer the run, the wilder.

/** The edge, what is behind it, and the inside of the curve. */
export type Blaze = readonly [RGB, RGB, RGB]
export const PLAIN: Blaze = [[255, 255, 255], [255, 226, 120], [255, 168, 64]]

/** hue in turns, and the others from 0 to 1. */
export function hsl(hue: number, s: number, l: number): RGB {
  const f = (n: number) => { const k = (n + hue * 12) % 12; return 255 * (l - s * Math.min(l, 1 - l) * Math.max(-1, Math.min(k - 3, 9 - k, 1))) }
  hue -= Math.floor(hue)
  return [f(0), f(8), f(4)]
}

export class Hues {
  private readonly random: () => number
  private hue = 0
  private way = 1
  constructor(random: () => number = Math.random) { this.random = random }

  /** The colors of the next slash, which is so many after the first of its run. */
  next(run: number): Blaze {
    if (run <= 0) { this.hue = 0.11; this.way = this.random() < 0.5 ? -1 : 1; return PLAIN }
    // From nothing to all of it, over some sixteen slashes.
    const wild = Math.min(1, run / 16), off = (by: number) => (this.random() * 2 - 1) * by
    this.hue += this.way * (0.07 + this.random() * 0.05) + off(0.5 * wild ** 1.4)
    const h = this.hue, s = 0.95 - this.random() * 0.5 * wild, l = 0.68 + off(0.24 * wild), apart = 0.05 + off(0.45 * wild ** 1.6)
    // The edge stays pale, so that the shape is plain to see on any ground.
    return [hsl(h, s, 0.95 - this.random() * 0.24 * wild), hsl(h, s, l), hsl(h - apart, s, Math.max(0.36, l - 0.13 + off(0.1 * wild)))]
  }
}
