import assert from 'node:assert/strict'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { footpath } from '../src/world/dungeons/catacomb.ts'
import { freeLink, roomAt, within } from '../src/world/dungeons/deep.ts'
import { hunting, HUNT, rollMob, runningPace } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import { goInside } from '../src/world/sim/places.ts'
import { type Actor } from '../src/world/sim/types.ts'
import { Sim } from '../src/world/sim.ts'
import { until, worldSeven } from './field.ts'

/** Whether it comes to be so within that time. */
const soon = (...x: Parameters<typeof until>): boolean => until(...x) < Infinity

/** The player inside the nth dungeon or castle, with everybody at home. */
function inside(kind: 'dungeon' | 'castle' | 'keep', n = 0): Sim {
  const sim = new Sim(7, 4, worldSeven())
  goInside(sim, sim.world.sites.filter(s => s.kind === kind)[n])
  assert.ok(sim.area.deep)
  until(sim, () => false, 0.2)
  return sim
}
/** One in a room without tricks, to which there is a way from the door once the gates are open. */
const near = (sim: Sim) => (sim.area.deep!.links.forEach(l => { if (!l.open) freeLink(sim.area, l) }), hunters(sim)).find(a => { const d = sim.area.deep!, e = d.rooms[0]; return roomAt(d, a.x, a.y)!.role !== 'trick' && footpath(sim.area, tileAt(sim.area, a.x, a.y), tileAt(sim.area, e.x + 0.5, e.y + 0.5)).length > 0 })
const hunters = (sim: Sim) => sim.actors.filter(a => a.traits?.behavior === 'hunt')
const put = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, vx: 0, vy: 0 }); sim.grace = sim.shield = 0; sim.away = false }
/** Free floor of a room, as far from somebody as there is. */
function corner(sim: Sim, a: Actor): [number, number] {
  const d = sim.area.deep!, r = roomAt(d, a.x, a.y)!, all: [number, number][] = []
  for (let y = r.y0; y <= r.y1; y++) for (let x = r.x0; x <= r.x1; x++) { const k = tileAt(sim.area, x, y); if (!sim.area.blocked[k] && !sim.area.hurdle[k]) all.push([x + 0.5, y + 0.5]) }
  return all.sort((p, q) => Math.hypot(q[0] - a.x, q[1] - a.y) - Math.hypot(p[0] - a.x, p[1] - a.y))[0]
}

test('all in there hunt but those who have a key and those at the end, who stay where they are', () => {
  for (const kind of ['dungeon', 'castle', 'keep'] as const) {
    const sim = inside(kind), d = sim.area.deep!, posted = new Set([...d.turnkeys.map(t => t.post), d.end, d.keep?.lodger.post])
    assert.ok(hunters(sim).length >= 4, kind)
    for (const a of sim.actors) assert.equal(a.traits!.behavior, posted.has(a.post!) ? 'guard' : 'hunt', `${kind}: ${a.name}`)
  }
})

test('one that hunts is always faster than the player walks, and faster than its like outside', () => {
  const r = rng(5)
  for (let i = 0; i < 600; i++) {
    const t = rollMob('roam', i % 5, 1 + (i % 5), r, 0, i % 30), h = hunting(t), at = (gait: number, running: number) => runningPace(h, { footing: 1, gait, onHomeGround: true, running, strayed: null })
    assert.ok(h.pace >= HUNT.least && (h.pace > t.pace || h.pace === HUNT.most), `${t.name}: ${t.pace} to ${h.pace}`)
    assert.ok(at(1, 0) > 1.1 && at(1, 900) === at(1, 0), t.name)
  }
})

test('whoever comes into the room is set upon from its other end, and followed out of it', () => {
  let met = 0
  for (const [kind, n] of [['castle', 0], ['castle', 1], ['castle', 3], ['dungeon', 0], ['dungeon', 1], ['dungeon', 3]] as const) {
    const sim = inside(kind, n), a = near(sim)
    if (!a) continue
    met++
    sim.actors = [a]
    put(sim, ...corner(sim, a))
    assert.ok(soon(sim, () => a.mood === 'chase', 1.5), `${kind} ${n}: ${a.mood}`)
    // Off to the first room, by magic; it comes all the way after them.
    const e = sim.area.deep!.rooms[0]
    put(sim, e.x + 0.5, e.y + 0.5)
    assert.ok(soon(sim, () => sim.encounter?.foe === a, 40), `${kind} ${n}: ${a.name} ${a.mood}, ${Math.hypot(a.x - e.x, a.y - e.y).toFixed(1)} off`)
  }
  assert.ok(met > 3, `${met}`)
})

test('however often it is hit it comes on again', () => {
  const sim = inside('castle'), a = near(sim) ?? hunters(sim)[0]
  sim.actors = [a]
  a.traits!.poise = 0
  put(sim, ...corner(sim, a))
  let hits = 0, off = 0
  until(sim, () => {
    for (const h of sim.happenings.splice(0)) if (h.kind === 'hit') hits++
    if (a.stun <= 0 && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < 1.7) sim.swing(Math.atan2(a.y - sim.player.y, a.x - sim.player.x))
    if (a.stun <= 0 && !['chase', 'notice', 'idle', 'fallen'].includes(a.mood)) off++
    return hits >= 8 || !!sim.encounter
  }, 60)
  assert.ok(hits >= 4, `${hits} hits`)
  assert.equal(off, 0)
  assert.ok(a.numb <= 0 && !a.fedUp)
  sim.encounter = null
  put(sim, a.x, a.y)
  assert.ok(soon(sim, () => sim.encounter?.foe === a, 4), a.mood)
})

test('where there is no way to the player it stays, and is not lost in a wall', () => {
  const sim = inside('castle'), d = sim.area.deep!, a = hunters(sim)[0]
  sim.actors = [a]
  put(sim, ...corner(sim, a))
  assert.ok(soon(sim, () => a.mood === 'chase', 1.5))
  const shut = d.rooms.find(r => r.role === 'boss')!
  put(sim, shut.x + 0.5, shut.y1 - 0.5)
  until(sim, () => a.mood === 'idle' || !!sim.encounter, 60)
  if (!sim.encounter) { assert.equal(a.mood, 'idle'); assert.ok(!sim.area.blocked[tileAt(sim.area, a.x, a.y)]); assert.ok(d.rooms.some(r => within(r, a.x, a.y, 4))) }
})
