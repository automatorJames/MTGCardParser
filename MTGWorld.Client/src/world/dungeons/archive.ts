import { type Area, Colorless, type Site, SOLID } from '../area.ts'
import type { Sim } from '../sim.ts'
import { say } from '../sim/places.ts'
import { type Deep, type Kind, type Laid, type Link, middle, put, type Role, type Room, stand } from './deep.ts'
import { hidden } from './layout.ts'

// The archive of no color, where everything has its place, and that includes the rooms. In the middle of it runs a reading room on
// rails: one gets in, pulls the handle, and it goes off north with whoever is in it, and stops between other rooms than before.
// It goes no further than one is filed for. A card out of the right drawer sees to that.

export interface Car {
  /** The middle of it where it stands at each stop, from the way in on, and which stop that is. */
  stops: { x: number; y: number }[]
  at: number
  /** Where it is just now, and where it is off to, while it goes. */
  y: number
  to: number | null
  gone: number
  /** How far one is filed for, and the drawers that see to it, a stop each. */
  filed: number
  drawers: { site: Site; stop: number; pulled: boolean }[]
  handles: { site: Site; way: 1 | -1 }[]
  x: number
}
export const carOf = (d: Deep) => d.trick as Car
/** Half of its width and depth without its middle tile, walls and all; and how fast it goes, in tiles a second. */
export const HALF = 3, SPEED = 4.2
const EVERY = 11, WEST = 6, SIDE = 9

const layout = (depth: number, r: () => number): Laid => {
  const sides = [5, 6, 7, 8, 10][depth - 1], stops = 1 + Math.ceil(sides / 2), w = WEST * 2 + SIDE * 2 + 4 + HALF * 2 + 1, mx = w >> 1
  const top = 1 + 9 + 3, h = top + stops * EVERY + 10, rock = new Uint8Array(w * h).fill(1), rooms: Room[] = [], links: Link[] = []
  const stopAt = (s: number) => top + (stops - 1 - s) * EVERY + HALF + 1
  const dig = (b: { x0: number; y0: number; x1: number; y1: number }, as = 0) => { for (let y = b.y0; y <= b.y1; y++) for (let x = b.x0; x <= b.x1; x++) rock[y * w + x] = as }
  const add = (role: Role, x0: number, y0: number, x1: number, y1: number, step: number) => { const b = { x0, y0, x1, y1 }, o: Room = { id: rooms.length, role, ...b, ...middle(b), step }; rooms.push(o); dig(b); return o }
  // The shaft, and what it runs between.
  dig({ x0: mx - HALF, y0: stopAt(stops - 1) - HALF, x1: mx + HALF, y1: stopAt(0) + HALF }, 2)
  const low = stopAt(0) + HALF + 3, entry = add('entry', mx - 5, low, mx + 5, low + 6, 0)
  // The fountain is halfway, on its own side of the shaft.
  const basin = 2 * ((stops - 2) >> 1), roles = Array.from({ length: sides }, (_, n): Role => (n === basin ? 'fountain' : n % 3 === 2 ? 'hall' : 'side'))
  const at: Room[][] = Array.from({ length: stops }, () => [])
  const wests = at.map(() => r() < 0.5)
  for (let n = 0; n < sides; n++) {
    const stop = 1 + (n >> 1), west = wests[stop] === (n % 2 === 0), y = stopAt(stop), x0 = west ? WEST : w - WEST - SIDE
    at[stop].push(add(roles[n], x0, y - 3, x0 + SIDE - 1, y + 3, stop))
  }
  const boss = add('boss', mx - 6, 1, mx + 6, 9, stops)
  const link = (o: Room, b: { x0: number; y0: number; x1: number; y1: number }, ns: boolean, u: number, v: number) => {
    dig(b)
    links.push({ id: links.length, from: 0, to: o.id, ns, ...b, x: u + 0.5, y: v + 0.5, tiles: [-1, 0, 1].map(s => (ns ? v * w + u + s : (v + s) * w + u)), open: true })
  }
  // Each way leads to the car, and its door is the car's own.
  link(entry, { x0: mx - 1, y0: stopAt(0) + HALF + 1, x1: mx + 1, y1: low - 1 }, true, mx, stopAt(0) + HALF)
  at.forEach((all, s) => { for (const o of all) { const west = o.x < mx; link(o, west ? { x0: o.x1 + 1, x1: mx - HALF - 1, y0: stopAt(s) - 1, y1: stopAt(s) + 1 } : { x0: mx + HALF + 1, x1: o.x0 - 1, y0: stopAt(s) - 1, y1: stopAt(s) + 1 }, false, west ? mx - HALF : mx + HALF, stopAt(s)) } })
  link(boss, { x0: mx - 1, y0: boss.y1 + 1, x1: mx + 1, y1: stopAt(stops - 1) - HALF - 1 }, true, mx, stopAt(stops - 1) - HALF)
  dig({ x0: mx - 1, y0: entry.y1 + 1, x1: mx + 1, y1: h - 1 })
  const hides = at.flat()[Math.floor(r() * sides)]
  return { w, h, rock, rooms, links, secret: hidden(hides, hides.x < mx ? -1 : 1, w, r) }
}

/** The room at a stop that is worth going into, for the drawer in it. */
function drawerRoom(d: Deep, stop: number): Room { const all = d.rooms.filter(o => o.step === stop && o.role !== 'boss' && o.role !== 'entry'); return all.find(o => o.role !== 'fountain') ?? all[0] }

/** Puts the car's floor and walls where it stands, or takes them away. Its doors are open only on what there is to go into. */
function park(d: Deep, area: Area, on: boolean) {
  const c = carOf(d), { x, y } = c.stops[c.at], mx = Math.floor(x), my = Math.floor(y)
  for (let v = -HALF; v <= HALF; v++) for (let u = -HALF; u <= HALF; u++) area.blocked[(my + v) * area.w + mx + u] = !on || Math.max(Math.abs(u), Math.abs(v)) === HALF ? SOLID : 0
  if (!on) return
  for (const l of d.links) if (l.tiles.every(k => Math.abs(Math.floor(k / area.w) - my) <= HALF)) for (const k of l.tiles) area.blocked[k] = 0
  for (const { site, way } of c.handles) { site.y = y - way * 2; site.ey = site.y + way * 0.9; area.blocked[Math.floor(site.y) * area.w + Math.floor(site.x)] = SOLID }
}

function ride(d: Deep, sim: Sim, site: Site, way: 1 | -1) {
  const c = carOf(d), next = c.at + way
  if (c.to !== null) return
  if (!c.stops[next]) { say(sim, site, way > 0 ? 'It is as far as the rails go. The rest is on foot.' : 'It rattles. That way is out, on foot.'); return }
  if (next > c.filed) { say(sim, site, 'A small flag drops down: \u201cNOT FILED THIS FAR. Please see DRAWER.\u201d'); sim.happenAt('thunk', site); return }
  park(d, sim.area, false)
  c.to = next
  c.gone = 0
  sim.area.carried = true
  sim.happenAt('depart', site)
}

export const archive: Kind = {
  name: 'archive', land: Colorless, title: 'an archive that files itself', rumor: 'The rooms here run on rails. Pull a handle, and the room you stand in rides along. Look for the drawer that sticks out.',
  boss: {
    name: 'Miscellaneous', look: 'miscellaneous', life: 38, size: 1.35, girth: [0.8, 0.7, 2.2],
    about: 'Miscellaneous, the cabinet into which everything was put that didn\u2019t belong anywhere. It has opinions now.',
    hail: 'You do not fit under D for Duelist. Nor V for Visitor. I know just the drawer for you.', beaten: 'Out of order. I am out of ORDER. Do you know, it is rather restful.',
  },
  layout: (depth, r) => layout(depth, r),
  // The turnkeys mind drawers here, the last of them the last one.
  keeps(d, many) { const last = Math.max(...d.rooms.filter(o => o.role !== 'boss').map(o => o.step)); return Array.from({ length: many }, (_, n) => drawerRoom(d, Math.max(1, Math.round(((n + 1) * last) / many)))) },
  build(d, area, r) {
    const stops: Car['stops'] = [], mx = Math.floor(area.w / 2) + 0.5
    for (let y = d.links[0].y - HALF; y > d.rooms.at(-1)!.y1 + 2; y -= EVERY) stops.push({ x: mx, y })
    const c: Car = { stops, at: 0, x: mx, y: stops[0].y, to: null, gone: 0, filed: 1, drawers: [], handles: [] }
    d.trick = c
    for (const way of [1, -1] as const) {
      const site = put(area, way > 0 ? 'Forward Handle' : 'Back Handle', mx + 2, c.y - way * 2, { piece: 'handle', reach: 1.5, tall: 1.6 }, false)
      site.prompt = way > 0 ? 'Ride north' : 'Ride south'
      site.act = (sim, s) => ride(d, sim, s, way)
      c.handles.push({ site, way })
    }
    // One drawer to a stop, in the room there that is worth going into.
    for (let s = 1; s < stops.length; s++) {
      const room = drawerRoom(d, s), keeper = d.turnkeys.find(t => t.room === room.id), drawer = { stop: s, pulled: false } as Car['drawers'][number]
      drawer.site = put(area, 'Drawer', room.x + (room.x < mx ? -2 : 2), room.y0 + 0.5, { piece: 'drawer', reach: 1.6, tall: 1.6, lines: ['It is full of cards about you. Some of them are flattering.', 'Your card is in order. You check it again anyway.'] })
      drawer.site.prompt = () => (drawer.pulled ? undefined : 'Pull out the drawer')
      drawer.site.act = (sim, o) => {
        if (drawer.pulled) { say(sim, o, o.lines![Math.floor(sim.random() * 2)]); return }
        if (keeper && sim.actors.some(a => a.post === keeper.post)) { say(sim, o, `This drawer is locked. The ${keeper.name} has the key, and is standing in front of it. Win a duel against them to open it.`); return }
        drawer.pulled = true
        c.filed = Math.max(c.filed, s + 1)
        sim.happenAt('stamped', o)
        say(sim, o, s + 1 < stops.length ? '\u201cVISITOR, ONE. May proceed to the next room.\u201d It is stamped in triplicate.' : '\u201cVISITOR, ONE. May see the management.\u201d Somebody has added: \u201cGood luck.\u201d')
      }
      c.drawers.push(drawer)
    }
    for (const room of d.rooms) for (const [i, j] of [[room.x0, room.y1], [room.x1, room.y1], [room.x0, room.y0 + 1], [room.x1, room.y0 + 1], [room.x0 + 2, room.y1]]) if (r() < 0.7) stand(d, area, room, r() < 0.5 ? 'cabinet' : r() < 0.6 ? 'lampdesk' : 'papers', i, j, r)
    for (const k of d.links.at(-1)!.tiles) area.blocked[k] = SOLID
    for (let k = 0; k < d.rock.length; k++) if (d.rock[k] === 2) area.blocked[k] = SOLID
    park(d, area, true)
    gate(d, area)
  },
  step(d, sim, dt) {
    const c = carOf(d), p = sim.player
    gate(d, sim.area)
    if (c.to === null) return
    const from = c.stops[c.at].y, to = c.stops[c.to].y, far = Math.abs(to - from), was = c.y
    c.gone = Math.min(far, c.gone + SPEED * dt * Math.min(1, 0.25 + c.gone, 0.2 + (far - c.gone) * 0.8))
    c.y = from + Math.sign(to - from) * c.gone
    // Whoever is in it goes along, and has nothing to do but hold on.
    p.y += c.y - was; p.safeY = p.y; p.safeX = p.x; p.vx = p.vy = 0
    for (const { site, way } of c.handles) { site.y = c.y - way * 2; site.ey = site.y + way * 0.9 }
    if (Math.floor(c.gone / 1.4) !== Math.floor((c.gone - Math.abs(c.y - was)) / 1.4)) sim.happenAt('clack', p)
    if (far - c.gone > 0.02) return
    c.at = c.to; c.to = null
    sim.area.carried = false
    c.y = to
    park(d, sim.area, true)
    gate(d, sim.area)
    sim.happenAt('halt', { x: c.x, y: c.y, region: Colorless })
  },
  save: d => ({ at: carOf(d).at, pulled: carOf(d).drawers.map(o => o.pulled) }),
  load(d, area, saved) {
    const c = carOf(d), { at, pulled } = saved as { at: number; pulled: boolean[] }
    c.drawers.forEach((o, i) => { if ((o.pulled = !!pulled[i])) c.filed = Math.max(c.filed, o.stop + 1) })
    park(d, area, false); c.at = c.stops[at] ? at : 0; c.y = c.stops[c.at].y; park(d, area, true); gate(d, area)
  },
}

/** The door to the management, at the last stop, which opens for whoever has been through all the drawers. */
function gate(d: Deep, area: Area) {
  const c = carOf(d), l = d.links.at(-1)!, open = c.filed >= c.stops.length
  l.open = open
  if (c.at === c.stops.length - 1 && c.to === null) for (const k of l.tiles) area.blocked[k] = open ? 0 : SOLID
}
/** Sends the car back to the way in, for the next visitor. */
export function recallCar(d: Deep, area: Area) { const c = carOf(d); if (c.at === 0 && c.to === null) return; c.to = null; park(d, area, false); c.at = 0; c.y = c.stops[0].y; park(d, area, true); gate(d, area) }
