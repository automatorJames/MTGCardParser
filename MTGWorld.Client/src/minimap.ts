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

export function drawMinimap(canvas: HTMLCanvasElement, sim: Sim, large: boolean) {
  const g = canvas.getContext('2d')!, a = sim.area, size = canvas.width
  g.imageSmoothingEnabled = false
  // The small one shows the neighbourhood; the large one, everything.
  const span = large || a.kind === 'town' ? Math.max(a.w, a.h) : 96
  const s = size / span
  const ox = large || a.kind === 'town' ? (a.w - span) / 2 : Math.max(0, Math.min(a.w - span, sim.player.x - span / 2))
  const oy = large || a.kind === 'town' ? (a.h - span) / 2 : Math.max(0, Math.min(a.h - span, sim.player.y - span / 2))
  g.fillStyle = '#1b2430'
  g.fillRect(0, 0, size, size)
  g.drawImage(base(a), -ox * s, -oy * s, a.w * s, a.h * s)
  const dot = (x: number, y: number, r: number, fill: string, square = false) => {
    const u = (x - ox) * s, v = (y - oy) * s
    g.beginPath()
    if (square) g.rect(u - r, v - r, r * 2, r * 2)
    else g.arc(u, v, r, 0, 7)
    g.fillStyle = fill; g.fill()
    g.strokeStyle = '#1d1426'; g.lineWidth = 1.5; g.stroke()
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
