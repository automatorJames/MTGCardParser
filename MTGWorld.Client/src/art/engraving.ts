import { hex, mix, Pixels } from './pixels.ts'

const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5], INK = hex('#2b2620')

/** A picture as a newspaper would print it: so many times as large, in one ink, with hatching for its shades, on a sky of thin lines. */
export function engraved(p: Pixels, k = 3, side = 14): Pixels {
  let x0 = p.w, x1 = 0, y0 = p.h
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (p.solid(x, y)) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); y0 = Math.min(y0, y) }
  if (x1 < x0) return new Pixels(8, 8)
  const w = (x1 - x0 + 1) * k + side * 2, h = (p.h - y0) * k + side, out = new Pixels(w, h)
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const u = Math.floor((x - side) / k) + x0, v = Math.floor((y - side) / k) + y0
    let dark: number
    if (p.solid(u, v)) { const i = (v * p.w + u) * 4, light = (p.data[i] * 0.3 + p.data[i + 1] * 0.59 + p.data[i + 2] * 0.11) / 255; dark = 0.98 - Math.pow(light, 0.6) * 1.15 } else dark = y > h - side * 0.7 ? 0.45 : y % 4 === 0 && (x * 7 + y * 13) % 31 > 4 ? 0.9 - (y / h) * 0.6 : 0
    if (dark > (BAYER[(y % 4) * 4 + (x % 4)] + 0.5) / 16) out.set(x, y, mix(INK, [90, 80, 66], 0.15))
  }
  return out
}
