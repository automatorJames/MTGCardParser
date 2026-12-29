import { Red } from '../area.ts'
import type { Sim } from '../sim.ts'
import { grounded } from '../sim/body.ts'
import { stop } from '../sim/walk.ts'
import { type Deep, every, type Kind, put, type Room, stand, within } from './deep.ts'

// The red foundry, which has never been told to stop. Its floors are plates that heat and cool in a beat: a plate is dark, then
// it glows, and then it is hot, and whoever stands on it then is seen off, a little singed. Everything else in the place keeps the
// same time, so that one can hear and see it coming. What it has been making all these years is nobody's business but the belt's,
// and lately it has begun to make small tin copies of whoever is walking through.

export interface Plates { room: number; how: Pattern; x0: number; y0: number; x1: number; y1: number }
/** wave: a hot row that goes north, to be walked behind. lanes: every other column, taking turns. checks: like a chessboard. ring: from the middle out. */
export type Pattern = 'wave' | 'lanes' | 'checks' | 'ring'
export interface Forge { floors: Plates[]; /** The last sound place the player stood on. */ safe: { x: number; y: number }; singed: number; told: boolean }
const of = (d: Deep) => d.trick as Forge

/** Seconds to a beat, of which there are four to the round, less the deeper it is. */
export const beat = (d: Deep): number => 0.74 - d.depth * 0.035
export type Heat = 0 | 1 | 2
/** How hot a plate is at a time: cold, glowing, which is the warning, or hot. */
export function heat(d: Deep, f: Plates, x: number, y: number, time: number): Heat {
  const n = Math.floor(time / beat(d)), i = Math.floor(x) - f.x0, j = f.y1 - Math.floor(y), mid = (f.x1 - f.x0) >> 1
  const at = f.how === 'wave' ? n - j : f.how === 'lanes' ? n - (i % 2) * 2 : f.how === 'checks' ? n - ((i + j) % 2) * 2 : n - Math.max(Math.abs(i - mid), Math.abs(j - ((f.y1 - f.y0) >> 1)))
  const four = ((at % 4) + 4) % 4
  return four === 3 ? 2 : four === 2 ? 1 : 0
}
export const platesAt = (d: Deep, x: number, y: number): Plates | undefined => of(d).floors.find(f => within(f, x, y))

const PATTERNS: Pattern[] = ['wave', 'checks', 'lanes', 'ring']

export const foundry: Kind = {
  name: 'foundry', land: Red, title: 'a foundry that never stopped', rumor: 'The floor plates heat up in turn. When a plate glows, get off it.',
  boss: {
    name: 'Mother Crucible', look: 'motherCrucible', life: 38, size: 1.35, girth: [0.95, 0.85, 2],
    about: 'Mother Crucible, who runs the place, feeds everyone in it, and has never let anything go to waste. Such as visitors.',
    hail: 'You are thin as a nail, and I would know. Sit. Eat. It is iron. It is always iron.', beaten: 'My fire is out. I had forgotten how quiet it is. Do you hear that? Nor do I. Lovely.',
  },
  build(d, area, r) {
    const t: Forge = { floors: [], safe: { ...area.start }, singed: -9, told: false }
    d.trick = t
    const first = Math.floor(r() * 2)
    d.rooms.filter(o => o.role === 'trick' || (o.role === 'hall' && d.depth > 3 && !d.turnkeys.some(k => k.room === o.id))).forEach((o, n) => t.floors.push({ room: o.id, how: PATTERNS[(first + n) % 4], x0: o.x0, y0: o.y0 + 1, x1: o.x1, y1: o.y1 - 1 }))
    const plate = (o: Room) => t.floors.some(f => f.room === o.id)
    for (const room of d.rooms) {
      if (plate(room)) continue
      for (const [i, j] of [[room.x0, room.y0], [room.x1, room.y0], [room.x0, room.y1], [room.x1, room.y1], [room.x0 + 2, room.y0], [room.x1, room.y0 + 2]]) if (r() < 0.75) stand(d, area, room, r() < 0.4 ? 'anvil' : r() < 0.5 ? 'crate' : 'press', i, j, r)
    }
    const hall = d.rooms[0]
    put(area, 'Notice', hall.x0 + 1.5, hall.y0 + 0.5, { piece: 'notice', reach: 1.5, tall: 1.5, verb: 'Read', lines: ['\u201cDAYS SINCE LAST ACCIDENT:\u201d The number has been burned off.', '\u201cMIND THE FLOOR. The floor does not mind you.\u201d', '\u201cLost property: one shoe, hot.\u201d'] })
  },
  step(d, sim, dt) {
    const t = of(d), p = sim.player, on = platesAt(d, p.x, p.y), b = beat(d)
    // The works are heard from everywhere, and louder from close by.
    if (every(sim, dt, b)) sim.happenAt(Math.floor(sim.time / b) % 4 === 3 ? 'stampdown' : 'tick', on ? p : { x: p.x + 5, y: p.y - 5, region: Red })
    if (!grounded(sim, p) || sim.blown || p.mood === 'fallen') return
    if (!on) { t.safe = { x: p.x, y: p.y }; return }
    // It takes a moment to come through the sole of a boot.
    if (heat(d, on, p.x, p.y, sim.time) !== 2 || heat(d, on, p.x, p.y, sim.time - 0.12) !== 2) return
    t.singed = sim.time
    stop(sim)
    sim.blown = { x: p.x, y: p.y, t: 0, to: t.safe }
    sim.soot = 3
    sim.happenAt('singe', { x: p.x, y: p.y, region: Red })
  },
  entered(d, sim: Sim) { of(d).safe = { x: sim.player.x, y: sim.player.y } },
}
