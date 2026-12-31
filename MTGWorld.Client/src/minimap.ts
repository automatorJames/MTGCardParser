import { RACK, TABLE } from './world/towns/yard.ts'
import { type Area, Barrier, Ground, type Site, tileAt } from './world/area.ts'
import { COLOR_ACCENT, MOODS, SAND } from './art/palette.ts'
import { hex, lit, mix, type RGB } from './art/pixels.ts'
import { placeOf } from './world/places/index.ts'
import type { Sim } from './world/sim.ts'
import { chartOf, SQUARE } from './world/systems/chart.ts'

/** What bars the way is dark on the map, each kind in a color of its own. */
const BARS: Record<number, RGB> = { [Barrier.Cliff]: hex('#5d5348'), [Barrier.Gorge]: hex('#1a1630'), [Barrier.Thorn]: hex('#3b2136'), [Barrier.Wreck]: hex('#4d3526'), [Barrier.Reef]: hex('#39425a'), [Barrier.Gate]: hex('#2a1f30') }

/** Pictures of the land are kept for as long as it looks the same. */
type Kept = WeakMap<Area, { canvas: HTMLCanvasElement; changes: number }>
const changesOf = (a: Area) => a.changes?.length ?? 0
const kept = (all: Kept, a: Area) => { const k = all.get(a); return k?.changes === changesOf(a) ? k.canvas : undefined }

const bases: Kept = new WeakMap()
function base(a: Area): HTMLCanvasElement {
  let c = kept(bases, a)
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
  bases.set(a, { canvas: c, changes: changesOf(a) })
  return c
}

/** The land as whoever hasn't been there guesses it to be: in squares, dim and blurred. */
const guesses: Kept = new WeakMap()
const COARSE = 14
function guess(a: Area): HTMLCanvasElement {
  let c = kept(guesses, a)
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
  guesses.set(a, { canvas: c, changes: changesOf(a) })
  return c
}

/** The land as far as it has been seen, fading out at the edges. It is made again when there is more of it. */
const views = new WeakMap<Area, { canvas: HTMLCanvasElement; mask: HTMLCanvasElement; shown: number }>()
function known(a: Area, seen: Uint8Array): HTMLCanvasElement {
  let v = views.get(a)
  if (!v) {
    const canvas = document.createElement('canvas'), mask = document.createElement('canvas')
    canvas.width = a.w
    canvas.height = a.h
    mask.width = Math.ceil(a.w / SQUARE)
    mask.height = Math.ceil(a.h / SQUARE)
    views.set(a, (v = { canvas, mask, shown: -1 }))
  }
  const shown = seen.reduce((n, k) => n + k, 0) + changesOf(a) * seen.length
  if (shown === v.shown) return v.canvas
  v.shown = shown
  const m = v.mask.getContext('2d')!, img = m.createImageData(v.mask.width, v.mask.height)
  seen.forEach((k, i) => { img.data[i * 4 + 3] = k ? 255 : 0 })
  m.putImageData(img, 0, 0)
  const g = v.canvas.getContext('2d')!
  g.globalCompositeOperation = 'copy'
  g.drawImage(base(a), 0, 0)
  g.globalCompositeOperation = 'destination-in'
  g.drawImage(v.mask, 0, 0, v.mask.width * SQUARE, v.mask.height * SQUARE)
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

/** Which things in a town are marked on its map, and in what color: the doors one looks for most stand out. */
const DOOR = '#d9cbb4', DOORS: Record<string, string> = { 'Card Shop': '#fff3cf', 'The Inn': '#ff8f6b' }
const inTown = (t: Site): string | null => t.kind === 'door' || t.kind === 'shopfront' ? DOORS[t.name] ?? DOOR : t.name === 'Notice Board' ? '#ffffff' : t.kind === 'toy' && t.piece !== TABLE && t.piece !== RACK ? '#e2a6ff' : null

/** What there is at a spot of the small map, in a word: whatever is marked there, or else a place the player has seen. */
export function wordAt(sim: Sim, size: number, span: number, u: number, v: number): string {
  const a = sim.area, { ox, oy, s } = framed(a, sim.player.x, sim.player.y, size, span)
  const off = (m: { x: number; y: number }) => Math.hypot((m.x - ox) * s - u, (m.y - oy) * s - v)
  if (a.kind === 'town') return a.sites.filter(t => inTown(t) && off(t) < 11).sort((p, q) => off(p) - off(q))[0]?.name ?? ''
  if (a !== sim.world) return ''
  const mark = sim.systems.flatMap(o => o.marks?.(sim) ?? []).filter(m => m.label && off(m) < Math.max(9, (m.ring ?? 0) * s + 3)).sort((p, q) => off(p) - off(q))[0]
  return mark?.label ?? a.sites.filter(t => placeOf(t).mark && chartOf(sim).has(t.x, t.y) && off(t) < 9).sort((p, q) => off(p) - off(q))[0]?.name ?? ''
}

/** span is how many tiles across it shows, where that isn't the whole of the land. Of the overworld, what the player hasn't seen is only guessed at. */
export function drawMinimap(canvas: HTMLCanvasElement, sim: Sim, span: number) {
  const g = canvas.getContext('2d')!, a = sim.area, size = canvas.width
  const { ox, oy, s } = framed(a, sim.player.x, sim.player.y, size, span)
  // Shrunk, it has to be smoothed, or roads come and go.
  g.imageSmoothingEnabled = s < 1
  g.fillStyle = '#1b2430'
  g.fillRect(0, 0, size, size)
  const fog = a === sim.world ? chartOf(sim).seen : null
  if (fog) {
    g.imageSmoothingEnabled = true
    g.drawImage(guess(a), -ox * s, -oy * s, a.w * s, a.h * s)
    g.imageSmoothingEnabled = s < 1
  }
  g.drawImage(fog ? known(a, fog) : base(a), -ox * s, -oy * s, a.w * s, a.h * s)
  // The card shop is the one in gold.
  if (a.kind === 'town') for (const h of a.houses) {
    g.fillStyle = '#1d1426'; g.fillRect((h.x - ox) * s - 1.5, (h.y - oy) * s - 1.5, h.w * s + 3, h.d * s + 3)
    g.fillStyle = h.splendor === undefined ? '#a8763c' : '#f2c14e'; g.fillRect((h.x - ox) * s, (h.y - oy) * s, h.w * s, h.d * s)
  }
  // What is marked on it is drawn smaller the more there is of it to see.
  const shrink = Math.max(0.5, Math.min(1, Math.sqrt((s * SPAN.usual) / size)))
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
  if (a.kind === 'town') for (const t of a.sites) { const color = inTown(t); if (color) dot(t.x, t.y, color === DOOR ? 2.5 : 3.6, color, t.kind !== 'toy') }
  const marks = a.sites.flatMap(site => { const { mark } = placeOf(site); return mark ? [{ t: site, mark }] : [] })
  for (const { t, mark } of marks.sort((p, q) => Number(!!q.mark.under) - Number(!!p.mark.under))) {
    if (fog && !chartOf(sim).has(t.x, t.y)) continue
    const r = mark.small
    if (mark.shape === 'gate') gate(t.x, t.y, r, t.pass!.closed)
    else if (mark.shape === 'tower') tower(t.x, t.y, r, COLOR_ACCENT[a.territories?.[t.territory! - 1]?.owner ?? t.region])
    else dot(t.x, t.y, r, mark.fill ?? COLOR_ACCENT[t.region], mark.square)
  }
  // What goes on there, where it is to be told: a ring about it, or a spot.
  if (a === sim.world) for (const o of sim.systems) for (const m of o.marks?.(sim) ?? []) {
    if (!m.ring) { dot(m.x, m.y, 5, m.color); continue }
    for (const [wide, color] of [[5, '#1d1426'], [2.5, m.color]] as const) { g.beginPath(); g.arc((m.x - ox) * s, (m.y - oy) * s, Math.max(7, m.ring * s), 0, 7); g.lineWidth = wide; g.strokeStyle = color; g.stroke() }
  }
  // Those lying in wait aren't given away here.
  for (const f of sim.actors) if (f.traits && f.mood !== 'hidden' && Math.hypot(f.x - sim.player.x, f.y - sim.player.y) < 20) dot(f.x, f.y, 2.5, f.mood === 'chase' ? '#ff5a3c' : f.traits.behavior === 'flee' ? '#ffe066' : '#e8a08a')
  dot(sim.player.x, sim.player.y, 4.5, '#ffffff')
}
