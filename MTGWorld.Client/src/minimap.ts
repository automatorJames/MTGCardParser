import { type Area, Ground } from './world/area.ts'
import { COLOR_ACCENT, MOODS, SAND } from './art/palette.ts'
import { lit, type RGB } from './art/pixels.ts'
import type { Sim } from './world/sim.ts'

const bases = new WeakMap<Area, HTMLCanvasElement>()

function base(a: Area): HTMLCanvasElement {
  let c = bases.get(a)
  if (c) return c
  c = document.createElement('canvas')
  c.width = a.w
  c.height = a.h
  const g = c.getContext('2d')!, img = g.createImageData(a.w, a.h)
  for (let k = 0; k < a.w * a.h; k++) {
    const m = MOODS[a.region[k]]
    let p: RGB = a.level[k] === 0 ? m.water : a.ground[k] === Ground.Sand ? SAND[1] : lit(m.ground[1], 0.85 + a.level[k] * 0.1)
    if (a.ground[k] === Ground.Road || a.ground[k] === Ground.Bridge) p = lit(m.road, 1.05)
    img.data.set([p[0], p[1], p[2], 255], k * 4)
  }
  g.putImageData(img, 0, 0)
  bases.set(a, c)
  return c
}

/** How many tiles across the small map shows to begin with, and at the least. */
export const SPAN = { usual: 96, least: 24 }

/** What a map shows: from which corner of the land, and how many of its pixels to a tile. */
export function framed(a: Area, x: number, y: number, size: number, span: number) {
  const whole = Math.max(a.w, a.h), wide = Math.min(whole, span), s = size / wide
  const from = (n: number, at: number) => (wide >= n ? (n - wide) / 2 : Math.max(0, Math.min(n - wide, at - wide / 2)))
  return { ox: from(a.w, x), oy: from(a.h, y), s }
}

/** span is how many tiles across it shows, where that isn't the whole of the land. */
export function drawMinimap(canvas: HTMLCanvasElement, sim: Sim, large: boolean, span: number) {
  const g = canvas.getContext('2d')!, a = sim.area, size = canvas.width
  const { ox, oy, s } = framed(a, sim.player.x, sim.player.y, size, large ? Infinity : span)
  // Shrunk, it has to be smoothed, or roads come and go.
  g.imageSmoothingEnabled = s < 1
  g.fillStyle = '#1b2430'
  g.fillRect(0, 0, size, size)
  g.drawImage(base(a), -ox * s, -oy * s, a.w * s, a.h * s)
  // What is marked on it is drawn smaller the more there is of it to see.
  const shrink = large ? 1 : Math.max(0.5, Math.min(1, Math.sqrt((s * SPAN.usual) / size)))
  const dot = (x: number, y: number, full: number, fill: string, square = false) => {
    const r = full * shrink, u = (x - ox) * s, v = (y - oy) * s
    g.beginPath()
    if (square) g.rect(u - r, v - r, r * 2, r * 2)
    else g.arc(u, v, r, 0, 7)
    g.fillStyle = fill; g.fill()
    g.strokeStyle = '#1d1426'; g.lineWidth = 1.5 * shrink; g.stroke()
  }
  const named: [number, number, number][] = []
  for (const t of [...a.sites].sort((p, q) => Number(q.kind === 'keep') - Number(p.kind === 'keep'))) {
    if (t.kind === 'keep') dot(t.x, t.y, large ? 8 : 7, COLOR_ACCENT[t.region], true)
    else if (t.kind === 'town') dot(t.x, t.y, large ? 5 : 4, '#fff3cf', true)
    else if (t.kind === 'dungeon') dot(t.x, t.y, large ? 4 : 3.5, '#3a2b48', true)
    else if (t.kind === 'shrine') dot(t.x, t.y, large ? 4 : 3.5, '#c8c2d8')
    if (large && (t.kind === 'keep' || t.kind === 'town') && a.kind === 'world') {
      const u = (t.x - ox) * s, v = (t.y - oy) * s
      g.font = `600 ${t.kind === 'keep' ? 19 : 16}px Georgia, serif`
      const half = g.measureText(t.name).width / 2 + 3
      if (named.some(([x, y, o]) => Math.abs(x - u) < half + o && Math.abs(y - v) < 20)) continue
      named.push([u, v, half])
      g.textAlign = 'center'; g.lineWidth = 4; g.strokeStyle = '#1d1426'; g.strokeText(t.name, u, v - 12); g.fillStyle = '#fff6dc'; g.fillText(t.name, u, v - 12)
    }
  }
  // Those lying in wait aren't given away here.
  for (const f of sim.actors) if (f.traits && f.mood !== 'hidden' && !large && Math.hypot(f.x - sim.player.x, f.y - sim.player.y) < 20) dot(f.x, f.y, 2.5, f.mood === 'chase' ? '#ff5a3c' : f.traits.behavior === 'flee' ? '#ffe066' : '#e8a08a')
  dot(sim.player.x, sim.player.y, large ? 6 : 4.5, '#ffffff')
}
