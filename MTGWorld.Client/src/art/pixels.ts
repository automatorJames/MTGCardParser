export type RGB = [number, number, number]

export const hex = (s: string): RGB => [parseInt(s.slice(1, 3), 16), parseInt(s.slice(3, 5), 16), parseInt(s.slice(5, 7), 16)]
export const mix = (a: RGB, b: RGB, t: number): RGB => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]
export const lit = (c: RGB, f: number): RGB => (f < 1 ? [c[0] * f, c[1] * f, c[2] * f] : mix(c, [255, 246, 220], f - 1))

/** A shader for a filled shape: the colour at a pixel, or null to leave it. */
export type Fill = RGB | ((x: number, y: number) => RGB | null)

/** A small canvas painted by whole pixels, with no smoothing anywhere. */
export class Pixels {
  readonly data: Uint8ClampedArray<ArrayBuffer>
  readonly w: number
  readonly h: number
  constructor(w: number, h: number) {
    this.w = w
    this.h = h
    this.data = new Uint8ClampedArray(w * h * 4)
  }

  set(x: number, y: number, c: RGB, alpha = 255) {
    x = Math.floor(x); y = Math.floor(y)
    if (x < 0 || y < 0 || x >= this.w || y >= this.h) return
    const k = (y * this.w + x) * 4
    this.data[k] = c[0]; this.data[k + 1] = c[1]; this.data[k + 2] = c[2]; this.data[k + 3] = alpha
  }

  solid(x: number, y: number): boolean {
    return x >= 0 && y >= 0 && x < this.w && y < this.h && this.data[(y * this.w + x) * 4 + 3] > 0
  }

  private ink(x: number, y: number, f: Fill) {
    const c = typeof f === 'function' ? f(x, y) : f
    if (c) this.set(x, y, c)
  }

  rect(x: number, y: number, w: number, h: number, f: Fill) {
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) this.ink(x + i, y + j, f)
  }

  ellipse(cx: number, cy: number, rx: number, ry: number, f: Fill) {
    for (let y = Math.floor(cy - ry); y <= cy + ry; y++)
      for (let x = Math.floor(cx - rx); x <= cx + rx; x++) {
        const u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry
        if (u * u + v * v <= 1) this.ink(x, y, f)
      }
  }

  poly(pts: [number, number][], f: Fill) {
    let lo = Infinity, hi = -Infinity
    for (const [, y] of pts) { lo = Math.min(lo, y); hi = Math.max(hi, y) }
    for (let y = Math.floor(lo); y <= hi; y++) {
      const cuts: number[] = []
      for (let i = 0; i < pts.length; i++) {
        const [ax, ay] = pts[i], [bx, by] = pts[(i + 1) % pts.length], m = y + 0.5
        if ((ay <= m && by > m) || (by <= m && ay > m)) cuts.push(ax + ((m - ay) / (by - ay)) * (bx - ax))
      }
      cuts.sort((a, b) => a - b)
      for (let i = 0; i + 1 < cuts.length; i += 2)
        for (let x = Math.ceil(cuts[i] - 0.5); x < cuts[i + 1] - 0.5; x++) this.ink(x, y, f)
    }
  }

  line(x0: number, y0: number, x1: number, y1: number, f: Fill, wide = 1) {
    const n = Math.max(1, Math.ceil(Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0))))
    for (let i = 0; i <= n; i++)
      for (let w = 0; w < wide; w++) this.ink(Math.round(x0 + ((x1 - x0) * i) / n) + w, Math.round(y0 + ((y1 - y0) * i) / n), f)
  }

  /** Draws a one-pixel border just outside everything painted so far, in a dark shade of what it borders. */
  outline(dark = 0.32): this {
    const add: [number, number, RGB][] = []
    for (let y = 0; y < this.h; y++)
      for (let x = 0; x < this.w; x++) {
        if (this.solid(x, y)) continue
        for (const [u, v] of [[0, 1], [0, -1], [1, 0], [-1, 0]]) {
          if (!this.solid(x + u, y + v)) continue
          const k = ((y + v) * this.w + x + u) * 4
          add.push([x, y, mix([18, 12, 28], [this.data[k], this.data[k + 1], this.data[k + 2]], dark)])
          break
        }
      }
    for (const [x, y, c] of add) this.set(x, y, c)
    return this
  }

  /** The same shape as a shadow: dark, with hardly any color left in it. */
  shadow(): Pixels {
    const m = new Pixels(this.w, this.h)
    for (let k = 0; k < this.data.length; k += 4) {
      const v = (this.data[k] * 0.3 + this.data[k + 1] * 0.59 + this.data[k + 2] * 0.11) / 255
      m.data.set([22 + v * 38, 20 + v * 38, 30 + v * 44, this.data[k + 3]], k)
    }
    return m
  }

  /** A ring of one color just outside everything painted, on a canvas a pixel larger on every side; or two pixels wide, on one so much larger. */
  ring(c: RGB, wide = 1): Pixels {
    if (wide > 1) { const one = this.ring(c), two = one.ring(c); for (let y = 0; y < one.h; y++) for (let x = 0; x < one.w; x++) if (one.solid(x, y)) two.set(x + 1, y + 1, c); return two }
    const m = new Pixels(this.w + 2, this.h + 2)
    for (let y = 0; y < m.h; y++)
      for (let x = 0; x < m.w; x++)
        if (!this.solid(x - 1, y - 1) && [[0, 1], [0, -1], [1, 0], [-1, 0]].some(([u, v]) => this.solid(x - 1 + u, y - 1 + v))) m.set(x, y, c)
    return m
  }

  mirror(): Pixels {
    const m = new Pixels(this.w, this.h)
    for (let y = 0; y < this.h; y++)
      for (let x = 0; x < this.w; x++) {
        const a = (y * this.w + x) * 4, b = (y * this.w + this.w - 1 - x) * 4
        m.data.set(this.data.subarray(a, a + 4), b)
      }
    return m
  }

  canvas(): HTMLCanvasElement {
    const c = document.createElement('canvas')
    c.width = this.w
    c.height = this.h
    c.getContext('2d')!.putImageData(new ImageData(this.data, this.w, this.h), 0, 0)
    return c
  }
}
