import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Ground, tileAt } from '../src/world/area.ts'
import { Sim } from '../src/world/sim.ts'
import { fishingOn } from '../src/world/systems/fishing.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const begun = (seed = 7) => (seed === 7 ? new Sim(7, 4, worldSeven()) : new Sim(seed, 4))
const jetties = (sim: Sim) => sim.world.sites.filter(s => s.piece === 'jetty')
/** Someone at the end of the first jetty, with the line out. */
function cast() {
  const sim = begun(), at = jetties(sim)[0]
  sim.teleport(at.x, at.y)
  sim.step(DT, still)
  assert.equal(sim.near, at)
  sim.act()
  return { sim, me: fishingOn(sim) }
}

test('there are jetties in every land, that can be walked to and stood on, and are laid once', () => {
  for (const seed of [7, 3]) {
    const sim = begun(seed), all = jetties(sim)
    for (const region of [0, 1, 2, 3, 4]) assert.ok(all.some(j => j.region === region), `none in land ${region} of world ${seed}`)
    for (const j of all) { const k = tileAt(sim.world, j.x, j.y); assert.equal(sim.world.ground[k], Ground.Bridge); assert.equal(sim.world.blocked[k], 0) }
    assert.equal(jetties(new Sim(seed, 4, sim.world)).length, all.length)
  }
})

test('striking while the bob is down brings something up', () => {
  const { sim, me } = cast()
  assert.equal(me.line!.phase, 'cast')
  assert.ok(until(sim, () => me.line?.phase === 'bite', 12) < 9)
  sim.act()
  until(sim, () => sim.wants.length > 0, 2)
  assert.deepEqual(sim.wants, [{ kind: 'ask', ask: 'fish' }])
  assert.equal(me.line, null)
})

test('too soon or too late, it is gone', () => {
  const early = cast()
  until(early.sim, () => early.me.line!.phase === 'wait', 2)
  early.sim.act()
  assert.equal(early.me.line, null)
  assert.ok(early.sim.notice)
  const late = cast()
  until(late.sim, () => !late.me.line, 15)
  assert.ok(late.sim.notice)
  assert.equal(late.sim.wants.length + early.sim.wants.length, 0)
})

test('walking off leaves it, and nobody bothers whoever fishes', () => {
  const { sim, me } = cast(), p = sim.player
  const foe = sim.spawn('roam', p.x, p.y - 4, 1)
  sim.grace = 0
  for (let i = 0; i < 60; i++) sim.step(DT, still)
  assert.equal(sim.encounter, null)
  assert.notEqual(foe.mood, 'chase')
  const back = Math.atan2(-Math.sin(p.facing), -Math.cos(p.facing))
  for (let i = 0; i < 40; i++) sim.step(DT, { x: Math.cos(back), y: Math.sin(back) })
  assert.equal(me.line, null)
})
