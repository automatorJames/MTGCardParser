import { COLOR_ACCENT } from '../../art/palette.ts'
import { hex, lit } from '../../art/pixels.ts'
import { type Area, type Site, type Territory, territoryAt } from '../../world/area.ts'
import { holder, reach } from '../../world/factions/board.ts'
import { SIDES } from '../../world/factions/words.ts'
import { placeOf } from '../../world/places/index.ts'
import type { Sim } from '../../world/sim.ts'
import { chartOf } from '../../world/systems/chart.ts'
import { linksOf } from '../../world/systems/links.ts'
import { realm } from '../../world/systems/territories.ts'
import { icon, iconOf } from './icons.ts'
import { DOTS, paintChart } from './paint.ts'

// The big map as it is on the screen: the painted land, and over it, at one size however near one looks, names, places, and
// what is going on.

/** What part of it is looked at: the tile in the middle, and how many pixels a tile is. */
export interface Look { x: number; y: number; zoom: number }
export type Pointed = { site: Site } | { territory: Territory } | null

const css = (color: string, f: number, alpha = 1) => { const [r, g, b] = lit(hex(color), f).map(Math.round); return `rgba(${r},${g},${b},${alpha})` }
let last: { area: Area; key: string; canvas: HTMLCanvasElement } | null = null
/** The painted land, which is kept until more of it has been seen or some of it has changed. */
function painting(sim: Sim): HTMLCanvasElement {
  const area = sim.world, { seen } = chartOf(sim), key = `${area.changes?.length ?? 0}/${seen.reduce((n, v) => n + v, 0)}`
  if (last?.area !== area || last.key !== key) last = { area, key, canvas: paintChart(area, seen) }
  return last.canvas
}

/** Where the player is out in the world, also while they are inside something. */
export const whereabouts = (sim: Sim): { x: number; y: number } => (sim.trail.length ? sim.trail[0].by : sim.player)
export const onScreen = (l: Look, w: number, h: number, x: number, y: number) => ({ u: w / 2 + (x - l.x) * l.zoom, v: h / 2 + (y - l.y) * l.zoom })

const seenSites = (sim: Sim) => sim.world.sites.filter(s => s.kind !== 'sign' && placeOf(s).mark && (s.kind === 'keep' || s.kind === 'home' || chartOf(sim).has(s.x, s.y)))
/** How large the little pictures are drawn. */
const sizeOf = (zoom: number) => (zoom < 2.7 ? 1.5 : zoom < 5 ? 2 : 3)

export function pointedAt(sim: Sim, l: Look, w: number, h: number, u: number, v: number): Pointed {
  let best: Site | null = null, least = 6 + 5 * sizeOf(l.zoom)
  for (const s of seenSites(sim)) { const p = onScreen(l, w, h, s.x, s.y), d = Math.hypot(p.u - u, p.v - v); if (d < least) { least = d; best = s } }
  if (best) return { site: best }
  const x = l.x + (u - w / 2) / l.zoom, y = l.y + (v - h / 2) / l.zoom
  const t = x >= 0 && y >= 0 && x < sim.world.w && y < sim.world.h ? territoryAt(sim.world, x, y) : undefined
  return t ? { territory: t } : null
}

export function drawChart(g: CanvasRenderingContext2D, sim: Sim, l: Look, w: number, h: number, clock: number, pointed: Pointed) {
  const { world } = sim, list = world.territories!, { board } = realm(sim), { towns, threat } = linksOf(sim)
  const at = (x: number, y: number) => onScreen(l, w, h, x, y), beat = 0.5 + 0.5 * Math.sin(clock * 3.4)
  g.setTransform(1, 0, 0, 1, 0, 0)
  g.fillStyle = '#2b2026'
  g.fillRect(0, 0, w, h)
  const o = at(0, 0), side = world.w * l.zoom
  g.shadowColor = '#000c'; g.shadowBlur = 26; g.fillStyle = '#cdbd9b'; g.fillRect(o.u - 9, o.v - 9, side + 18, side + 18); g.shadowBlur = 0
  g.imageSmoothingEnabled = l.zoom < DOTS
  g.imageSmoothingQuality = 'high'
  g.drawImage(painting(sim), o.u, o.v, side, side)
  // Ruled twice round the edge, as such maps are.
  g.strokeStyle = '#4a3527'; g.lineWidth = 3; g.strokeRect(o.u - 1.5, o.v - 1.5, side + 3, side + 3); g.lineWidth = 1; g.strokeRect(o.u - 6.5, o.v - 6.5, side + 13, side + 13)

  const boxes: [number, number, number, number][] = []
  /** Writes a word if there is room for it, or in any case. */
  const write = (text: string, u: number, v: number, font: string, ink: string, halo: string, must = false, wide = 0) => {
    g.font = font
    g.letterSpacing = `${wide}px`
    const half = g.measureText(text).width / 2 + 3, high = parseInt(/(\d+)px/.exec(font)![1]) * 0.6
    const free = must || !boxes.some(([a, b, p, q]) => Math.abs(a - u) < p + half && Math.abs(b - v) < q + high)
    if (free) {
      boxes.push([u, v, half, high])
      g.textAlign = 'center'; g.textBaseline = 'middle'; g.lineJoin = 'round'
      g.lineWidth = 4; g.strokeStyle = halo; g.strokeText(text, u, v); g.fillStyle = ink; g.fillText(text, u, v)
    }
    g.letterSpacing = '0px'
    return free
  }
  const stamp = (of: HTMLCanvasElement, u: number, v: number, size: number) => {
    g.imageSmoothingEnabled = false
    g.drawImage(of, Math.round(u - (of.width * size) / 2), Math.round(v - of.height * size * 0.7), of.width * size, of.height * size)
  }

  // Friends are joined by a thread of gold, each to the nearest of those before it.
  const home = sim.home, friends = [...towns.keys()].flatMap(id => world.sites.filter(s => s.id === id)), joined: { x: number; y: number }[] = [home]
  g.lineCap = 'round'
  for (const s of friends) {
    const to = joined.reduce((p, q) => (Math.hypot(q.x - s.x, q.y - s.y) < Math.hypot(p.x - s.x, p.y - s.y) ? q : p)), a = at(s.x, s.y), b = at(to.x, to.y), sag = Math.min(40, Math.hypot(a.u - b.u, a.v - b.v) * 0.14)
    joined.push(s)
    for (const [ink, thick] of [['#3a2618', 6], ['#ffd257', 3.5]] as const) { g.beginPath(); g.moveTo(a.u, a.v); g.quadraticCurveTo((a.u + b.u) / 2, (a.v + b.v) / 2 + sag, b.u, b.v); g.strokeStyle = ink; g.lineWidth = thick; g.setLineDash([0.5, 8]); g.lineDashOffset = -clock * 6; g.stroke() }
  }
  g.setLineDash([])

  // A side on the march: an arrow from the nearest ground it holds.
  const c = board.campaign
  if (c) {
    const to = list[c.at - 1], from = reach(list, c.at).map(id => list[id - 1]).filter(t => holder(board, t) === c.by).sort((p, q) => Math.hypot(p.x - to.x, p.y - to.y) - Math.hypot(q.x - to.x, q.y - to.y))[0]
    if (from) arrow(at(from.x, from.y), at(to.x, to.y), COLOR_ACCENT[c.by])
  }
  function arrow(a: { u: number; v: number }, b: { u: number; v: number }, color: string) {
    const long = Math.hypot(b.u - a.u, b.v - a.v), nx = -(b.v - a.v) / long, ny = (b.u - a.u) / long, bow = Math.min(60, long * 0.22)
    const on = (t: number) => ({ u: a.u + (b.u - a.u) * t + nx * bow * 4 * t * (1 - t), v: a.v + (b.v - a.v) * t + ny * bow * 4 * t * (1 - t) })
    const left: { u: number; v: number }[] = [], right: typeof left = [], end = 0.94
    for (let i = 0; i <= 18; i++) {
      const t = 0.1 + (i / 18) * (end - 0.2), p = on(t), q = on(t + 0.01), d = Math.hypot(q.u - p.u, q.v - p.v) || 1, r = 3 + (i / 18) * 7
      left.push({ u: p.u - ((q.v - p.v) / d) * r, v: p.v + ((q.u - p.u) / d) * r }); right.unshift({ u: p.u + ((q.v - p.v) / d) * r, v: p.v - ((q.u - p.u) / d) * r })
    }
    const tip = on(end), neck = on(end - 0.1), d = Math.hypot(tip.u - neck.u, tip.v - neck.v) || 1, x = (tip.u - neck.u) / d, y = (tip.v - neck.v) / d, head = 21
    g.beginPath()
    for (const p of [...left, { u: neck.u - y * head, v: neck.v + x * head }, { u: neck.u + x * 30, v: neck.v + y * 30 }, { u: neck.u + y * head, v: neck.v - x * head }, ...right]) g.lineTo(p.u, p.v)
    g.closePath()
    g.fillStyle = css(color, 1, 0.62 + beat * 0.25); g.fill(); g.lineWidth = 2; g.strokeStyle = '#2b1c24'; g.stroke()
  }

  if (pointed && 'territory' in pointed) { const p = at(pointed.territory.x, pointed.territory.y); g.beginPath(); g.arc(p.u, p.v, 5, 0, 7); g.fillStyle = '#fff6'; g.fill() }

  const size = sizeOf(l.zoom), marks = seenSites(sim).sort((a, b) => a.y - b.y)
  for (const s of marks) {
    const p = at(s.x, s.y), of = iconOf(s, list), { mark } = placeOf(s)
    if (p.u < -40 || p.v < -40 || p.u > w + 40 || p.v > h + 40) continue
    if (of) stamp(of, p.u, p.v, s.kind === 'keep' ? size * 1.25 : s.kind === 'landmark' || s.kind === 'shrine' || s.kind === 'dungeon' ? size * 0.85 : size)
    else { g.beginPath(); g.arc(p.u, p.v, mark!.large, 0, 7); g.fillStyle = mark!.fill ?? COLOR_ACCENT[s.region]; g.fill(); g.lineWidth = 1.5; g.strokeStyle = '#1d1426'; g.stroke() }
    if (s.kind === 'castle' || s.kind === 'keep') boxes.push([p.u, p.v - 4 * size, 7 * size, 6 * size])
  }
  for (const s of friends) { const p = at(s.x, s.y); stamp(icon('heart', '#ff7d92'), p.u, p.v - 9 * size, size) }
  const ring = (x: number, y: number, r: number, color: string) => { const p = at(x, y); g.beginPath(); g.arc(p.u, p.v, r, 0, 7); g.lineWidth = 3; g.strokeStyle = color; g.stroke(); return p }
  if (threat) {
    const s = world.sites.find(o => o.id === threat.town)!, days = threat.due - sim.day, p = ring(s.x, s.y, 17 + beat * 6, '#e8402c')
    boxes.push([p.u, p.v, 24, 24])
    write(`${days} ${days === 1 ? 'day' : 'days'} left`, p.u, p.v + 31, '700 14px Georgia, serif', '#ffe3d8', '#8a1f14', true)
    if (!chartOf(sim).has(s.x, s.y)) stamp(iconOf(s, list)!, p.u, p.v, size)
    write(s.name, p.u, p.v - 31 - (towns.has(s.id) ? 6 : 0), '600 15px Georgia, serif', '#fff6dc', '#3a2430', true)
  }
  for (const o of sim.systems) if (o.name !== 'links') for (const m of o.marks?.(sim) ?? []) {
    const p = ring(m.x, m.y, m.ring ? Math.max(9, m.ring * l.zoom) : 6, m.color)
    if (m.label) write(m.label, p.u, p.v + Math.max(9, (m.ring ?? 0) * l.zoom) + 11, 'italic 600 13px Georgia, serif', '#fff6dc', '#3a2430', true)
  }
  if (c) {
    const t = list[c.at - 1], p = at(t.x, t.y)
    for (const [u, v] of [[-14, 25], [3, 31], [18, 24]]) stamp(icon('tent', COLOR_ACCENT[c.by]), p.u + u, p.v + v, size * 0.9)
  }

  // The names of lands, spaced out over them, but not over the player's pin.
  const me = whereabouts(sim), pin = at(me.x, me.y)
  boxes.push([pin.u, pin.v - 16, 10, 18])
  for (const t of [...list].sort((a, b) => Number(b.heart) - Number(a.heart))) {
    const p = at(t.x, t.y), known = holder(board, t)
    const letters = t.heart ? Math.round(Math.min(26, 13 + l.zoom * 2.6)) : Math.round(Math.min(19, 10 + l.zoom * 1.7))
    // In its middle, or where there is room nearest to that.
    const text = t.heart ? t.name.toUpperCase() : t.name, font = `${t.heart ? '700' : 'italic 700'} ${letters}px Georgia, serif`, tries = [0, 1, -1, 1.5, -1.5, 2, -2, 3, -3, 4, -4, 5, -5, 6].map(n => p.v + n * letters)
    const put = (v: number, must = false) => write(text, p.u, v, font, '#3a2618', css(COLOR_ACCENT[known], 1.55, 0.85), must, t.heart ? 1.5 : 0), clear = tries.find(v => put(v)) ?? (put(p.v, true), p.v)
    const says = board.quiet[t.id] ? 'hunted out' : board.guests[t.id] ? `${SIDES[board.guests[t.id].of]}’s big ones about` : board.shaken[t.id] ? 'no lord' : null
    if (says) write(says, p.u, clear + letters, 'italic 600 13px Georgia, serif', '#7a1f1a', '#f3e4c4d0', true)
  }
  for (const s of marks) if (s.kind !== 'castle' && s.kind !== 'keep') { const p = at(s.x, s.y); boxes.push([p.u, p.v - 3, 6 * size, 5 * size]) }
  for (const s of marks) {
    const name = placeOf(s).mark?.name, p = at(s.x, s.y)
    if (s.kind === 'landmark') continue
    if ((s.kind === 'keep' && l.zoom >= 3) || (name && s.kind !== 'keep' && l.zoom >= 2.4) || l.zoom >= 5) write(s.name, p.u, p.v + 7 * size, `600 ${s.kind === 'town' || s.kind === 'keep' ? 14 : 12}px Georgia, serif`, '#fff6dc', '#3a2430')
  }

  // The player, where they stand.
  const p = pin, up = Math.abs(Math.sin(clock * 2.6)) * 5
  g.beginPath(); g.ellipse(p.u, p.v, 6, 3, 0, 0, 7); g.fillStyle = '#1d142699'; g.fill()
  g.beginPath(); g.moveTo(p.u, p.v - 1 - up); g.bezierCurveTo(p.u - 3, p.v - 9 - up, p.u - 9, p.v - 13 - up, p.u - 9, p.v - 19 - up); g.arc(p.u, p.v - 19 - up, 9, Math.PI, 0); g.bezierCurveTo(p.u + 9, p.v - 13 - up, p.u + 3, p.v - 9 - up, p.u, p.v - 1 - up)
  g.fillStyle = '#fffaf0'; g.fill(); g.lineWidth = 2; g.strokeStyle = '#2b1c24'; g.stroke()
  g.beginPath(); g.arc(p.u, p.v - 19 - up, 3.6, 0, 7); g.fillStyle = COLOR_ACCENT[sim.color] === '#f2e6b8' ? '#c9973a' : COLOR_ACCENT[sim.color]; g.fill()

  if (pointed && 'site' in pointed) { const q = at(pointed.site.x, pointed.site.y); write(pointed.site.name, q.u, q.v + 7 * size, '700 15px Georgia, serif', '#ffe08a', '#2b1c24', true) }
  rose(g, o.u + side - 24 * l.zoom, o.v + side - 24 * l.zoom, Math.max(20, 14 * l.zoom))
}

/** North, east, south and west, for show. */
function rose(g: CanvasRenderingContext2D, u: number, v: number, r: number) {
  g.save()
  g.translate(u, v)
  g.strokeStyle = '#4a3527'; g.lineWidth = 1.2
  for (const f of [0.62, 0.68]) { g.beginPath(); g.arc(0, 0, r * f, 0, 7); g.stroke() }
  for (let i = 0; i < 8; i++) {
    const a = (i * Math.PI) / 4, long = i % 2 ? r * 0.56 : r, thin = r * (i % 2 ? 0.1 : 0.15)
    for (const s of [-1, 1]) { g.beginPath(); g.moveTo(0, 0); g.lineTo(Math.sin(a + (s * Math.PI) / 8) * thin * 1.4, -Math.cos(a + (s * Math.PI) / 8) * thin * 1.4); g.lineTo(Math.sin(a) * long, -Math.cos(a) * long); g.closePath(); g.fillStyle = s < 0 ? '#4a3527' : i === 0 ? '#c8452e' : '#eadab4'; g.fill(); g.stroke() }
  }
  g.font = `700 ${Math.round(r * 0.36)}px Georgia, serif`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillStyle = '#4a3527'; g.fillText('N', 0, -r * 1.24)
  g.restore()
}
