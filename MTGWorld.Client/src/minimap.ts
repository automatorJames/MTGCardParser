import { type Area, Barrier, Ground, tileAt } from './world/area.ts'
import { COLOR_ACCENT, MOODS, SAND } from './art/palette.ts'
import { hex, lit, mix, type RGB } from './art/pixels.ts'
import type { Sim } from './world/sim.ts'

/** What bars the way is dark on the map, each kind in a color of its own. */
const BARS: Record<number, RGB> = { [Barrier.Cliff]: hex('#5d5348'), [Barrier.Gorge]: hex('#1a1630'), [Barrier.Thorn]: hex('#3b2136'), [Barrier.Wreck]: hex('#4d3526'), [Barrier.Reef]: hex('#39425a'), [Barrier.Gate]: hex('#2a1f30') }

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
    const bar = a.barrier?.[k], own = a.territory?.[k]
    if (bar) p = lit(BARS[bar], (k + ((k / a.w) | 0)) % 3 ? 1 : 1.25)
    // The borders of what is somebody's, faintly.
    else if (own !== undefined && a.level[k] && k % a.w < a.w - 1 && k < a.w * (a.h - 1) && (a.territory![k + 1] !== own || a.territory![k + a.w] !== own)) p = mix(p, [40, 28, 48], 0.38)
    img.data.set([p[0], p[1], p[2], 255], k * 4)
  }
  g.putImageData(img, 0, 0)
  bases.set(a, c)
  return c
}

/** The land as whoever hasn't been there guesses it to be: in squares, dim and blurred. */
const guesses = new WeakMap<Area, HTMLCanvasElement>()
const COARSE = 14
function guess(a: Area): HTMLCanvasElement {
  let c = guesses.get(a)
  if (c) return c
  c = document.createElement('canvas')
  c.width = Math.ceil(a.w / COARSE)
  c.height = Math.ceil(a.h / COARSE)
  const g = c.getContext('2d')!
  for (let y = 0; y < c.height; y++) for (let x = 0; x < c.width; x++) {
    const k = tileAt(a, (x + 0.5) * COARSE, (y + 0.5) * COARSE), m = MOODS[a.region[k]], p = mix(a.level[k] ? m.ground[1] : m.water, [30, 34, 46], 0.72)
    g.fillStyle = `rgb(${p.map(Math.round)})`
    g.fillRect(x, y, 1, 1)
  }
  guesses.set(a, c)
  return c
}

/** The land as far as it has been seen, which is looked over again twice a second and painted where there is more of it. */
const views = new WeakMap<Area, { of: Uint8Array; shown: Uint8Array; canvas: HTMLCanvasElement; at: number }>()
function known(a: Area, seen: Uint8Array): HTMLCanvasElement {
  let v = views.get(a)
  if (!v || v.of !== seen) {
    const canvas = document.createElement('canvas')
    canvas.width = a.w
    canvas.height = a.h
    views.set(a, (v = { of: seen, shown: new Uint8Array(a.w * a.h), canvas, at: -1e9 }))
  }
  const now = performance.now()
  if (now - v.at < 500) return v.canvas
  v.at = now
  const g = v.canvas.getContext('2d')!, from = base(a)
  for (let y = 0; y < a.h; y++)
    for (let x = 0; x < a.w; x++) {
      let n = x
      while (n < a.w && seen[y * a.w + n] && !v.shown[y * a.w + n]) v.shown[y * a.w + n++] = 1
      if (n > x) { g.drawImage(from, x, y, n - x, 1, x, y, n - x, 1); x = n }
    }
  return v.canvas
}

/** How many tiles across the small map shows to begin with, and at the least. */
export const SPAN = { usual: 96, least: 24 }

/** What a map shows: from which corner of the land, and how many of its pixels to a tile. */
export function framed(a: Area, x: number, y: number, size: number, span: number) {
  const whole = Math.max(a.w, a.h), wide = Math.min(whole, span), s = size / wide
  const from = (n: number, at: number) => (wide >= n ? (n - wide) / 2 : Math.max(0, Math.min(n - wide, at - wide / 2)))
  return { ox: from(a.w, x), oy: from(a.h, y), s }
}

/**
 * span is how many tiles across it shows, where that isn't the whole of the land. seen has a byte for each tile of the
 * overworld, other than 0 where the player has been near enough to see it; with it, the rest is only guessed at.
 */
export function drawMinimap(canvas: HTMLCanvasElement, sim: Sim, large: boolean, span: number, seen?: Uint8Array) {
  const g = canvas.getContext('2d')!, a = sim.area, size = canvas.width
  const { ox, oy, s } = framed(a, sim.player.x, sim.player.y, size, large ? Infinity : span)
  // Shrunk, it has to be smoothed, or roads come and go.
  g.imageSmoothingEnabled = s < 1
  g.fillStyle = '#1b2430'
  g.fillRect(0, 0, size, size)
  const fog = a.kind === 'world' && seen?.length === a.w * a.h ? seen : null
  if (fog) {
    g.imageSmoothingEnabled = true
    g.drawImage(guess(a), -ox * s, -oy * s, a.w * s, a.h * s)
    g.imageSmoothingEnabled = s < 1
  }
  g.drawImage(fog ? known(a, fog) : base(a), -ox * s, -oy * s, a.w * s, a.h * s)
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
  const shape = (x: number, y: number, r: number, fill: string, points: readonly (readonly [number, number])[]) => {
    g.beginPath()
    for (const [u, v] of points) g.lineTo((x - ox) * s + u * r * shrink, (y - oy) * s + v * r * shrink)
    g.closePath()
    g.fillStyle = fill; g.fill()
    g.strokeStyle = '#1d1426'; g.lineWidth = 1.5 * shrink; g.stroke()
  }
  /** A castle, with its teeth. */
  const tower = (x: number, y: number, r: number, fill: string) => shape(x, y, r, fill, [[-0.8, 0.8], [-0.8, -0.9], [-0.35, -0.9], [-0.35, -0.4], [0.35, -0.4], [0.35, -0.9], [0.8, -0.9], [0.8, 0.8]])
  /** A gate: an arch, red and barred, or green and clear. */
  const gate = (x: number, y: number, r: number, closed: boolean) => {
    shape(x, y, r, closed ? '#d8432f' : '#6fd06a', [[-1, 0.8], [-1, -0.3], [-0.6, -0.9], [0.6, -0.9], [1, -0.3], [1, 0.8]])
    const w = r * shrink
    g.fillStyle = '#1d1426'
    if (!closed) g.fillRect((x - ox) * s - w * 0.45, (y - oy) * s - w * 0.4, w * 0.9, w * 1.25)
    else for (const u of [-0.55, 0, 0.55]) g.fillRect((x - ox) * s + u * w - w * 0.1, (y - oy) * s - w * 0.55, w * 0.2, w * 1.3)
  }
  const named: [number, number, number][] = []
  for (const t of [...a.sites].sort((p, q) => Number(q.kind === 'keep') - Number(p.kind === 'keep'))) {
    if (fog && !fog[tileAt(a, t.x, t.y)]) continue
    if (t.kind === 'keep') dot(t.x, t.y, large ? 8 : 7, COLOR_ACCENT[t.region], true)
    else if (t.kind === 'town') dot(t.x, t.y, large ? 5 : 4, '#fff3cf', true)
    else if (t.kind === 'dungeon') dot(t.x, t.y, large ? 4 : 3.5, '#3a2b48', true)
    else if (t.kind === 'shrine') dot(t.x, t.y, large ? 4 : 3.5, '#c8c2d8')
    else if (t.kind === 'castle') tower(t.x, t.y, large ? 6 : 5, COLOR_ACCENT[a.territories![t.territory! - 1].owner])
    else if (t.kind === 'landmark') dot(t.x, t.y, large ? 3 : 2.5, '#7fe0d0')
    else if (t.pass) gate(t.x, t.y, large ? 7 : 6, t.pass.closed)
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
