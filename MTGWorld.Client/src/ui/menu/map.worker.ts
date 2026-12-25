import { hex, lit, mix, type RGB } from '../../art/pixels.ts'
import { COLOR_ACCENT, MOODS, SAND } from '../../art/palette.ts'
import { type Area, Ground } from '../../world/area.ts'
import { makeOverworld } from '../../world/overworld.ts'

// Draws a small picture of a map that nobody has been on, away from the page, as to make a world takes a second or two.

export interface Drawn { seed: number; w: number; h: number; pixels: Uint8ClampedArray<ArrayBuffer>; /** Where a game in each color begins, as shares of the whole. */ homes: [number, number][] }

const BAR = hex('#2f2436')
function draw(a: Area, step: number): Pick<Drawn, 'w' | 'h' | 'pixels'> {
  const w = Math.floor(a.w / step), h = Math.floor(a.h / step), pixels = new Uint8ClampedArray(w * h * 4)
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const sum: RGB = [0, 0, 0]
    for (let v = 0; v < step; v++) for (let u = 0; u < step; u++) {
      const k = (y * step + v) * a.w + x * step + u, m = MOODS[a.region[k]]
      const c = a.barrier?.[k] ? BAR : a.level[k] === 0 ? m.water : a.ground[k] === Ground.Sand ? SAND[1] : a.ground[k] === Ground.Road ? mix(m.ground[1], m.road, 0.5) : lit(m.ground[1], 0.85 + a.level[k] * 0.1)
      for (let i = 0; i < 3; i++) sum[i] += c[i] / (step * step)
    }
    pixels.set([...sum, 255], (y * w + x) * 4)
  }
  return { w, h, pixels }
}

self.onmessage = (e: MessageEvent<number>) => {
  const a = makeOverworld(e.data), keeps = a.sites.filter(s => s.kind === 'keep')
  const homes = COLOR_ACCENT.slice(0, 5).map((_, c): [number, number] => {
    const keep = keeps.find(s => s.region === c)!, home = a.sites.filter(s => s.kind === 'town' && s.region === c).sort((p, q) => Math.hypot(p.x - keep.x, p.y - keep.y) - Math.hypot(q.x - keep.x, q.y - keep.y))[0] ?? keep
    return [home.x / a.w, home.y / a.h]
  })
  const all: Drawn = { seed: e.data, ...draw(a, 2), homes }
  postMessage(all, { transfer: [all.pixels.buffer] })
}
