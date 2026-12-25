import { beastOf } from '../bestiary.ts'
import type { Beast } from '../beasts/tools.ts'
import { hex, mix, type Pixels, type RGB } from '../pixels.ts'
import type { LookArt } from './index.ts'

// A shiny creature is any other in the wrong colors: all its hues are turned about the wheel by the same angle, and whatever was
// gray or brown has a color too. It is the same angle for every one of a sort.

const STAR: RGB = hex('#ffffff')
const sum = (s: string) => [...s].reduce((n, c) => (Math.imul(n, 31) + c.charCodeAt(0)) >>> 0, 7)

/** The other colors for one color: by for how far about the wheel, and hue for what had none. */
export function dye([r, g, b]: RGB, by: number, hue: number): RGB {
  const hi = Math.max(r, g, b), lo = Math.min(r, g, b), d = hi - lo, v = hi / 255
  // The dark of eyes and outlines stays, and so does a glint of white.
  if (hi < 46 || lo > 236) return [r, g, b]
  const s = d / hi, h = d === 0 ? 0 : hi === r ? ((g - b) / d + 6) % 6 : hi === g ? (b - r) / d + 2 : (r - g) / d + 4
  const [H, S] = s < 0.22 ? [hue, 0.34 + s] : [(h + by) % 6, Math.min(1, s * 1.08 + 0.05)]
  const f = (n: number) => { const k = (n + H) % 6; return 255 * v * (1 - S * Math.max(0, Math.min(k, 4 - k, 1))) }
  return [f(5), f(3), f(1)]
}

export function shiny(look: string): LookArt | undefined {
  const b = beastOf(look)
  if (!b) return
  const n = sum(look), by = 1.6 + (n % 9) * 0.35, hue = ((n >>> 5) % 24) / 4
  const beast: Beast = {
    ...b, glow: Math.max(0.5, b.glow ?? 0),
    paint(p, view, step) {
      b.paint(p, view, step)
      for (let k = 0; k < p.data.length; k += 4) if (p.data[k + 3]) { const c = dye([p.data[k], p.data[k + 1], p.data[k + 2]], by, hue); p.data[k] = c[0]; p.data[k + 1] = c[1]; p.data[k + 2] = c[2] }
    },
    // A glint runs over it as it walks.
    spark(p, view, step) { b.spark?.(p, view, step); glint(p, step) },
  }
  return { look: `shiny/${look}`, beast }
}

function glint(p: Pixels, step: number) {
  const at = p.w * 0.2 + step * p.w * 0.2
  for (let y = 0; y < p.h; y++) { const x = Math.floor(at + (p.h - y) * 0.35); if (!p.solid(x, y)) continue; const k = (y * p.w + x) * 4; p.set(x, y, mix([p.data[k], p.data[k + 1], p.data[k + 2]], STAR, 0.55)) }
}
