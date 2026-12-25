import { type Area, Blue, type Site } from '../area.ts'
import type { Sim } from '../sim.ts'
import { type Deep, type Kind, type Link, pit, put, type Room, stand } from './deep.ts'

// The blue library, which went under, and is still open. Wheels let the water in and out. When it is high, bookcases float in the
// ways between the rooms, and one walks over them; when it is low there are stairs where it stood. Some ways need the one, and
// some the other. The books don't mind it: they have learned to fly, and roost about the floor.

export interface Wet { link: Link; /** stairs are dry when the water is low, and a raft floats when it is high. */ how: 'stairs' | 'raft' }
export interface Flock { x: number; y: number; room: number; /** When they were last put up, and which way. */ up: number; way: number; many: number }
export interface Waters { high: boolean; /** Where it stands on its way from 0 to 1. */ level: number; wet: Wet[]; wheels: { site: Site; turned: number }[]; flocks: Flock[]; /** The one who lives in it, as a shadow: how far round it is. */ round: number }
const of = (d: Deep) => d.trick as Waters

/** The tiles of a way that the water has to do with: all but the first at either end. */
export function run(l: Link): [number, number][] {
  const all: [number, number][] = []
  for (let y = l.y0; y <= l.y1; y++) for (let x = l.x0; x <= l.x1; x++) if (l.ns ? y > l.y0 && y < l.y1 : x > l.x0 - 1 && x < l.x1 + 1) all.push([x, y])
  return all
}
const goes = (w: Wet, high: boolean) => (w.how === 'raft') === high

function settle(d: Deep, area: Area) {
  const t = of(d)
  for (const w of t.wet) for (const [x, y] of run(w.link)) pit(area, y * area.w + x, !goes(w, t.high))
  for (const w of t.wet) w.link.open = goes(w, t.high)
}

function turn(d: Deep, sim: Sim, wheel: Waters['wheels'][number]) {
  const t = of(d)
  if (Math.abs(t.level - (t.high ? 1 : 0)) > 0.3) return
  t.high = !t.high
  wheel.turned = sim.time
  sim.happenAt(t.high ? 'flood' : 'drain', wheel.site)
  for (const f of t.flocks) if (Math.hypot(f.x - sim.player.x, f.y - sim.player.y) < 9) f.up = sim.time
  settle(d, sim.area)
}

export const library: Kind = {
  name: 'library', land: Blue, title: 'a drowned library', rumor: 'The great wheels let the water in and out. When it is high, the shelves float. When it is low, you can take the stairs.',
  boss: {
    name: 'Miss Fathom', look: 'missFathom', life: 32, size: 1.3, girth: [1.1, 1, 1.9],
    about: 'Miss Fathom, the head librarian, who has lit her own reading lamp since before there were lamps. You may owe a fine.',
    hail: 'Shh. You are eleven hundred years overdue, and dripping on the carpet.', beaten: 'I will let you off with a warning. Put that back where you found it.',
  },
  build(d, area, r) {
    const t: Waters = { high: true, level: 1, wet: [], wheels: [], flocks: [], round: 0 }
    d.trick = t
    const main = d.links.filter(l => d.rooms[l.to].role !== 'side'), sides = d.links.filter(l => d.rooms[l.to].role === 'side')
    const wheeled = new Set<Room>()
    main.filter(l => d.rooms[l.from].role === 'trick').forEach((link, i) => { t.wet.push({ link, how: i % 2 ? 'raft' : 'stairs' }); wheeled.add(d.rooms[link.from]).add(d.rooms[link.to]) })
    sides.forEach((link, i) => { t.wet.push({ link, how: i % 2 ? 'stairs' : 'raft' }); wheeled.add(d.rooms[link.from]) })
    for (const room of wheeled) {
      // Beside the way on, or where there is none, by a corner.
      const [x, y] = room.role === 'boss' ? [room.x0 + 2.5, room.y1 - 0.5] : [Math.floor(room.x) + 3.5, room.y0 + 1.5]
      const wheel = { site: put(area, 'Great Wheel', x, y, { piece: 'wheel', reach: 1.6, tall: 1.9 }), turned: -9 }
      wheel.site.prompt = () => (t.high ? 'Let the water out' : 'Let the water in')
      wheel.site.act = sim => turn(d, sim, wheel)
      t.wheels.push(wheel)
    }
    for (const room of d.rooms) {
      const n = room.role === 'boss' ? 3 : 2
      for (let i = 0; i < n; i++) t.flocks.push({ x: room.x0 + 1.5 + r() * (room.x1 - room.x0 - 2), y: room.y0 + 2 + r() * (room.y1 - room.y0 - 2), room: room.id, up: -9, way: r() * 6.28, many: 5 + Math.floor(r() * 5) })
      for (const [i, j] of [[room.x0, room.y1 - 1], [room.x1, room.y1 - 1], [room.x0, room.y0 + 1], [room.x1, room.y0 + 1], [room.x0 + 2, room.y1]]) if (r() < 0.75) stand(d, area, room, r() < 0.6 ? 'stack' : r() < 0.5 ? 'globe' : 'urn', i, j, r)
    }
    settle(d, area)
  },
  step(d, sim, dt) {
    const t = of(d), p = sim.player, to = t.high ? 1 : 0
    t.level += Math.max(-dt / 1.3, Math.min(dt / 1.3, to - t.level))
    t.round += dt * 0.11
    for (const f of t.flocks) {
      if (sim.time - f.up < 5.5) continue
      if (Math.hypot(f.x - p.x, f.y - p.y) < 2.1) { f.up = sim.time; f.way = Math.atan2(f.y - p.y, f.x - p.x); sim.happenAt('flutter', { x: f.x, y: f.y, region: Blue }) }
    }
  },
  entered(d, sim) { for (const f of of(d).flocks) f.up = Math.min(f.up, sim.time - 9) },
  save: d => ({ high: of(d).high }),
  load(d, area, saved) { const t = of(d); t.high = !!(saved as { high: boolean }).high; t.level = t.high ? 1 : 0; settle(d, area) },
}
