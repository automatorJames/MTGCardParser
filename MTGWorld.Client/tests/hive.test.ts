import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Colorless, Hurdle, tileAt } from '../src/world/area.ts'
import { AWAKE, BEARS, gone, type Hive, OPENS, poke, shellAt } from '../src/world/dungeons/hive.ts'
import { wayInto } from '../src/world/dungeons/index.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { goInside } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { placeOf } from '../src/world/places/index.ts'
import type { Hill } from '../src/world/systems/hive.ts'
import { DT, until, worldSeven } from './field.ts'

const world = (released = OPENS) => new Sim(7, 4, worldSeven(), { released })
const hill = (sim: Sim) => sim.world.sites.find(s => s.kind === 'hive')!
function below(alone = true): Sim { const sim = world(); goInside(sim, hill(sim)); if (alone) sim.actors.length = 0; until(sim, () => false, 0.5); return sim }
const trick = (sim: Sim) => sim.area.deep!.trick as Hive
const at = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0 }); sim.stop() }
/** Goes from wherever they are to the middle of a shell, or to a spot, by a jump. */
function hop(sim: Sim, to: { x: number; y: number }) {
  const p = sim.player, way = () => { const x = to.x - p.x, y = to.y - p.y, d = Math.hypot(x, y); return { x: x / Math.max(d, 0.4), y: y / Math.max(d, 0.4) } }
  sim.step(DT, way()); sim.jump()
  return until(sim, () => sim.grounded(p) && Math.hypot(to.x - p.x, to.y - p.y) < 0.45, 1.4, way)
}
const middle = (s: { x0: number; y0: number; x1: number; y1: number }) => ({ x: (s.x0 + s.x1 + 1) / 2, y: (s.y0 + s.y1 + 1) / 2 })

test('every world has the hive once, in the land of no color, with room before it, and nothing has moved for it', () => {
  for (const seed of [7, 1, 2, 3, 11, 29, 64, 120, 201, 288]) {
    const a = makeOverworld(seed), all = a.sites.filter(s => s.kind === 'hive')
    assert.equal(all.length, 1, `world ${seed}`)
    const [s] = all
    assert.equal(s.id, a.sites.length - 1)
    assert.equal(a.region[tileAt(a, s.x, s.y)], Colorless)
    for (let u = -1; u <= 1; u++) assert.equal(a.blocked[tileAt(a, s.ex + u, s.ey)], 0)
    assert.ok(a.sites.every(o => o === s || Math.hypot(o.x - s.x, o.y - s.y) >= 8), `world ${seed}: crowded`)
  }
})

test('it is shut until Stronghold is out, and then everyone hears of it, once', () => {
  const shut = world(OPENS - 1), s = hill(shut)
  placeOf(s).enter(shut, s)
  assert.equal(shut.area.kind, 'world')
  assert.ok(shut.speech)
  assert.equal(shut.system<Hill>('hive').heard, false)
  shut.release(OPENS); shut.step(DT, { x: 0, y: 0 })
  assert.ok(shut.system<Hill>('hive').heard)
  const again = new Sim(7, 4, worldSeven(), { released: OPENS, from: shut.snapshot() })
  again.step(DT, { x: 0, y: 0 })
  assert.ok(again.system<Hill>('hive').since > 50, 'told twice')
  assert.deepEqual(wayInto(again, hill(again)), { kind: 'hive', land: Colorless, castle: false, depth: 4, key: 'dungeon/hive' })
})

test('whoever stands on a shell takes all of its make down, and is set down on the bank again', () => {
  const sim = below(), d = sim.area.deep!, c = trick(sim).chasms[0], room = d.rooms[c.room], p = sim.player
  const near = c.shells.slice(0, 3).find(s => s.x0 <= room.x && s.x1 + 1 >= room.x)!
  at(sim, room.x, room.y1 + 0.5); sim.step(DT, { x: 0, y: 0 })
  assert.ok(hop(sim, middle(near)) < 1.4)
  assert.equal(shellAt(c, p.x, p.y), near)
  assert.ok(until(sim, () => p.mood === 'fallen', 3) > BEARS * 0.6)
  assert.ok(gone(c, near.make))
  for (const s of c.shells) assert.equal(sim.area.hurdle[s.y0 * sim.area.w + s.x0] === Hurdle.Pit, s.make === near.make)
  until(sim, () => p.mood !== 'fallen', 2); until(sim, () => false, 0.2)
  assert.ok(p.y > room.y1, `${p.y}`)
  assert.ok(until(sim, () => !gone(c, near.make), 3) < 2, 'up again')
})

test('going by a shell of another make there is a way over', () => {
  const sim = below(), d = sim.area.deep!, c = trick(sim).chasms[0], room = d.rooms[c.room], p = sim.player, first = c.shells[1]
  at(sim, room.x, room.y1 + 0.5); sim.step(DT, { x: 0, y: 0 })
  assert.ok(hop(sim, middle(first)) < 1.4)
  const next = c.shells.slice(3).filter(s => s.make !== first.make).sort((a, b) => Math.abs(middle(a).x - p.x) - Math.abs(middle(b).x - p.x))[0]
  assert.ok(hop(sim, middle(next)) < 1.4, `fell, ${p.mood}`)
  assert.ok(hop(sim, { x: middle(next).x, y: room.y0 + 0.5 }) < 1.4)
  assert.ok(p.y < c.y0)
})

test('the shells that sleep come up all together when a bud of their make is poked, for long enough to get across', () => {
  const sim = below(), d = sim.area.deep!, t = trick(sim), c = t.chasms[1], room = d.rooms[c.room], p = sim.player, south = t.buds.filter(b => b.site.y > room.y), [west, east] = south
  assert.ok(c.shells.every(s => gone(c, s.make)))
  at(sim, west.site.ex, west.site.ey); poke(d, sim, west)
  // Along the bank to the other, and over.
  const steer = (x: number) => () => ({ x: Math.sign(x - p.x), y: 0 })
  assert.ok(until(sim, () => Math.abs(p.x - east.site.ex) < 0.2, 4, steer(east.site.ex)) < 4)
  poke(d, sim, east)
  assert.ok(c.shells.every(s => s.make === west.make || s.make === east.make))
  until(sim, () => false, 0.4)
  const rows = [c.shells[2], c.shells[5]]
  for (const s of rows) assert.ok(hop(sim, middle(s)) < 1.4, `fell at ${p.x}, ${p.y}`)
  assert.ok(hop(sim, { x: middle(rows[1]).x, y: room.y0 + 0.5 }) < 1.4)
  until(sim, () => false, AWAKE + 1)
  assert.ok(c.shells.every(s => gone(c, s.make)), 'asleep again')
  assert.equal(t.buds.filter(b => b.site.y < room.y).length, 2, 'and as many to go back by')
})

test('what one of them feels they all feel', () => {
  const sim = below(false), all = sim.actors.filter(a => a.post && a.post !== 'dungeon/hive/boss' && !a.post.includes('/turnkey'))
  assert.ok(all.length >= 4)
  assert.ok(all.every(a => a.name === 'Muscle Sliver'))
  sim.grace = 9; sim.step(DT, { x: 0, y: 0 })
  all[0].stun = 1.5
  sim.step(DT, { x: 0, y: 0 })
  for (const a of all) assert.ok(a.stun > 1, a.post)
  assert.ok(sim.actors.find(a => a.post === 'dungeon/hive/boss')!.stun <= 0, 'she is above such things')
})
