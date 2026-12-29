import { type Area, Black } from '../area.ts'
import type { Rng } from '../rng.ts'
import { say } from '../sim/places.ts'
import { type Deep, type Kind, onward, passed, pit, type Room, stand, waysOf } from './deep.ts'

// The black catacomb, where there is no light but one, and that goes ahead: a small flame off somebody's candle, which knows the
// way and would like to be followed. Where it leads there is a floor, and beside that there may not be. The candles on the skulls
// in the walls take light from it as it passes. The skulls look round at whoever is behind it. All of them.

export interface Flame {
  x: number; y: number
  /** The way before it, as tiles, and seconds until it is looked for afresh. */
  way: [number, number][]
  look: number
  /** How long it lingers yet by the wall that isn't one, and whether it has been there. */
  lingers: number
  lingered: boolean
  spoke: boolean
}
export interface Dark { flame: Flame; /** Tiles whose candles have caught, by when. */ caught: Map<number, number>; chatter: number }
const of = (d: Deep) => d.trick as Dark

/** How far ahead of the player it keeps, in steps along the way, and how fast it flies. */
const AHEAD = 4, PACE = 7

/** Leaves of a floor only a path from one door to the others, that winds. */
function hollow(d: Deep, area: Area, room: Room, r: Rng) {
  const w = area.w, keep = new Set<number>(), mx = Math.floor(room.x), my = Math.floor(room.y)
  const doors = waysOf(d, room).map(l => (l.ns ? [mx, l.y < room.y ? room.y0 : room.y1] : [l.x < room.x ? room.x0 : room.x1, my]) as [number, number])
  // There is a way to the wall that isn't one as well, which leads to a wall, as far as anyone can see.
  const { secret: s } = d, i = Math.floor(s.x) - s.way, j = Math.floor(s.y)
  if (i >= room.x0 && i <= room.x1 && j >= room.y0 && j <= room.y1) doors.push([i, j])
  const from = doors.find(([, y]) => y === room.y1) ?? doors[0]
  // The first tiles inside every door are sound, and a little more than the way is wide.
  for (const [x, y] of doors) for (let v = -1; v <= 1; v++) for (let u = -1; u <= 1; u++) { const i = x + u, j = y + v; if (i >= room.x0 && i <= room.x1 && j >= room.y0 && j <= room.y1) keep.add(j * w + i) }
  for (const to of doors) {
    if (to === from) continue
    let [x, y] = from
    // Across to one side first and then back, a row at a time.
    let aim = r() < 0.5 ? room.x0 + 1 : room.x1 - 1
    const north = Math.sign(to[1] - y)
    while (y !== to[1]) {
      const stop = Math.abs(to[1] - y) <= 2 ? to[0] : aim
      while (x !== stop) { x += Math.sign(stop - x); keep.add(y * w + x) }
      for (let n = 0; n < 2 && y !== to[1]; n++) { y += north; keep.add(y * w + x) }
      aim = aim < room.x ? Math.min(room.x1 - 1, mx + 1 + Math.floor(r() * 4)) : Math.max(room.x0 + 1, mx - 1 - Math.floor(r() * 4))
    }
    while (x !== to[0]) { x += Math.sign(to[0] - x); keep.add(y * w + x) }
  }
  for (let j = room.y0; j <= room.y1; j++) for (let i = room.x0; i <= room.x1; i++) if (!keep.has(j * w + i)) pit(area, j * w + i)
}

/** The way from one tile to another by sound floor alone. */
export function footpath(area: Area, from: number, to: number): [number, number][] {
  const { w, blocked, hurdle } = area, back = new Int32Array(blocked.length).fill(-1), todo = [from]
  back[from] = from
  for (let n = 0; n < todo.length; n++) {
    const k = todo[n]
    if (k === to) break
    for (const o of [k - w, k - 1, k + 1, k + w]) if (o >= 0 && o < back.length && back[o] < 0 && (o === to || (!blocked[o] && !hurdle[o]))) { back[o] = k; todo.push(o) }
  }
  if (back[to] < 0) return []
  const way: [number, number][] = []
  for (let k = to; k !== from; k = back[k]) way.push([(k % w) + 0.5, Math.floor(k / w) + 0.5])
  return way.reverse()
}

export const catacomb: Kind = {
  name: 'catacomb', land: Black, title: 'a catacomb with one candle', rumor: 'A small flame knows the way through. Follow it, don\u2019t hurry it, and don\u2019t lose sight of it.',
  boss: {
    name: 'Old Tallow', look: 'oldTallow', life: 36, size: 1.3, girth: [0.75, 0.7, 2.2],
    about: 'Old Tallow, king of the candles, who has been burning at both ends and is getting shorter about it.',
    hail: 'Come in, come in. Mind the wax. Mind the other wax. That is my foot.', beaten: 'Snuffed! Me! Well. It was getting rather warm.',
  },
  build(d, area, r) {
    d.trick = { flame: { x: d.rooms[0].x, y: d.rooms[0].y, way: [], look: 0, lingers: 0, lingered: false, spoke: false }, caught: new Map(), chatter: 0 } satisfies Dark
    for (const room of d.rooms) {
      if (room.role === 'trick' && onward(d, room)) { hollow(d, area, room, r); continue }
      for (const [i, j] of [[room.x0, room.y0], [room.x1, room.y0], [room.x0, room.y1], [room.x1, room.y1], [room.x0 + 2, room.y0], [room.x1 - 2, room.y0]]) if (r() < 0.8) stand(d, area, room, r() < 0.6 ? 'candles' : r() < 0.5 ? 'coffin' : 'bones', i, j, r)
    }
  },
  entered(d, sim) { const f = of(d).flame, p = sim.player; Object.assign(f, { x: p.x, y: p.y - 1.2, way: [], look: 0, spoke: false }) },
  step(d, sim, dt) {
    const t = of(d), f = t.flame, p = sim.player, { w } = sim.area, tile = (x: number, y: number) => Math.floor(y) * w + Math.floor(x)
    // It is for whoever has the key to a gate that is shut, then for the boss's door, and once there is no boss there, for what stood behind them, and then for the way out.
    const prize = d.boxes.find(b => b.n === 3)!, key = d.turnkeys.find(k => !k.link!.open && !passed(sim, d, k)), goal: [number, number] = key ? [key.x, key.y + 1] : sim.actors.some(a => a.post === `${d.key}/boss`) ? [d.boss[0], d.boss[1] + 2] : !prize.open ? [prize.site.ex, prize.site.ey] : [d.rooms[0].x, d.rooms[0].y1 + 1.5]
    if ((f.look -= dt) < 0) { f.look = 0.25; if (p.mood !== 'fallen' && !sim.area.hurdle[tile(p.x, p.y)]) f.way = footpath(sim.area, tile(p.x, p.y), tile(...goal)) }
    let to = f.way[Math.min(AHEAD, f.way.length) - 1] ?? [p.x + Math.cos(sim.time) * 0.9, p.y + Math.sin(sim.time) * 0.7]
    const { secret } = d
    if (!secret.found && Math.hypot(secret.x - p.x, secret.y - p.y) < 4.5 && f.lingers > -0.01) {
      if (!f.lingered) { f.lingered = true; f.lingers = 3.2 }
      if ((f.lingers -= dt) > 0) to = [secret.x - secret.way * 0.8, secret.y + Math.sin(sim.time * 6) * 0.2]
    } else if (Math.hypot(secret.x - p.x, secret.y - p.y) > 7) { f.lingered = false; f.lingers = 0 }
    const dx = to[0] - f.x, dy = to[1] - f.y, far = Math.hypot(dx, dy), go = Math.min(far, PACE * dt * Math.min(1, 0.25 + far / 2.5))
    if (far > 0.01) { f.x += (dx / far) * go; f.y += (dy / far) * go }
    const i = Math.floor(f.x), j = Math.floor(f.y)
    for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) { const k = (j + v) * w + i + u; if (d.rock[k] === 1 && !t.caught.has(k)) { t.caught.set(k, sim.time + 0.15 * Math.hypot(u, v)); if (sim.random() < 0.3) sim.happenAt('catch', { x: i + u + 0.5, y: j + v + 0.5, region: Black }) } }
    // Nothing amuses a skull like somebody going down a hole.
    if (p.mood === 'fallen' && sim.time - t.chatter > 1.5) { t.chatter = sim.time; sim.happenAt('chatter', { x: p.x, y: p.y, region: Black }) }
    if (!f.spoke && p.y < d.rooms[0].y1) { f.spoke = true; say(sim, { ...FLAME, x: f.x, y: f.y, ex: f.x, ey: f.y }, '(It bobs, twice, and sets off north. It seems to know the way.)') }
  },
  save: d => [...of(d).caught.keys()],
  load(d, _, saved) { for (const k of saved as number[]) of(d).caught.set(k, 0) },
}
const FLAME = { id: 90, kind: 'thing', name: 'A Small Flame', region: Black, v: 0, tall: 0.8, x: 0, y: 0, ex: 0, ey: 0, reach: 6 }
