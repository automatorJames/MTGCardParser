import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'
import { EMPTIED, unopen } from '../src/world/sim/places.ts'

const still = { x: 0, y: 0 }
function inTown(n = 0): Sim {
  const sim = new Sim(7, 4, worldSeven()), site = sim.world.sites.filter(s => s.kind === 'town')[n]
  sim.actors = []
  Object.assign(sim.player, { x: site.ex, y: site.ey })
  sim.step(DT, still); sim.enter()
  until(sim, () => false, 0.5)
  return sim
}
const door = (sim: Sim, n: number) => sim.area.sites.filter(s => s.kind === 'door')[n]
/** Indoors in the first town. Its first door is the card shop's, so the houses begin at the second. */
function inHouse(n = 1): Sim {
  const sim = inTown()
  sim.visit(door(sim, n))
  assert.ok(until(sim, () => sim.area.kind === 'room', 25) < 25, `door ${n}`)
  until(sim, () => false, 0.5)
  return sim
}

test('every door in a town leads into a room of its own, called after it or by a name of its own, and out again to that door and those people', () => {
  for (let n = 0; n < 8; n++) {
    const sim = inTown(n % 4), d = door(sim, n), town = sim.area, folk = sim.actors
    sim.visit(d)
    assert.ok(until(sim, () => sim.area.kind === 'room', 25) < 25, `${town.name}: ${d.name}`)
    // The store and the inn have names of their own. Everybody but those in the cottages is at home.
    if (n > 1) assert.equal(sim.placeName, d.name); else assert.notEqual(sim.placeName, d.name)
    if (d.name !== 'The Gallery') assert.equal(sim.actors.length > 0, n < 6, d.name)
    until(sim, () => false, 0.5)
    // Out by walking over the threshold.
    assert.ok(until(sim, () => sim.area.kind === 'town', 3, () => ({ x: 0, y: 1 })) < 3)
    assert.equal(sim.area, town); assert.equal(sim.actors, folk)
    assert.ok(Math.hypot(sim.player.x - d.ex, sim.player.y - d.ey) < 0.6)
    // Standing there doesn't take one straight back in.
    until(sim, () => false, 1)
    assert.equal(sim.area, town)
  }
})

test('everything in the house can be gone up to and used, and nothing stands where the player walks in', () => {
  const sim = inHouse(6), things = sim.area.sites.filter(s => s.kind === 'thing')
  assert.equal(things.length, 8)
  for (const t of things) {
    sim.speech = null; sim.sinceReach = 9
    sim.visit(t)
    assert.ok(until(sim, () => sim.speech?.of === t, 10) < 10, t.name)
    sim.step(DT, still)
    assert.equal(sim.target, t, `${t.name} is what is in front`)
  }
})

test('the chest opens once, stays open, says that it is empty from then on, and is found again as it was left', () => {
  const sim = inHouse(6), chest = sim.area.sites.find(s => s.piece === 'chest')!, room = sim.area, asked = () => sim.wants.filter(w => w.kind === 'found').length
  room.prize = 1
  sim.visit(chest)
  until(sim, () => !!sim.speech, 10)
  assert.ok(sim.chestOpen && sim.happenings.some(h => h.kind === 'chest'))
  assert.match(sim.speech!.text, /There is a card/)
  assert.equal(asked(), 1)
  for (let i = 0; i < 2; i++) {
    until(sim, () => false, 0.6); sim.speech = null; sim.act()
    assert.ok(sim.chestOpen)
    assert.equal(sim.speech!.text, EMPTIED)
    assert.equal(asked(), 1)
  }
  // What never got to the player is still in it.
  unopen(sim, sim.where)
  assert.ok(!sim.chestOpen)
  until(sim, () => false, 0.6); sim.act()
  assert.ok(sim.chestOpen)
  assert.equal(asked(), 2)
  sim.leave()
  assert.equal(sim.area.kind, 'town')
  assert.ok(!sim.chestOpen)
  until(sim, () => false, 0.5)
  sim.visit(door(sim, 7))
  until(sim, () => sim.area.kind === 'room', 25)
  assert.ok(sim.area !== room && !sim.chestOpen, 'another house has a chest of its own')
  sim.leave()
  until(sim, () => false, 0.5)
  sim.visit(door(sim, 6))
  until(sim, () => sim.area.kind === 'room', 25)
  assert.ok(sim.area === room && sim.chestOpen)
})

test('no blade is drawn indoors, and leaving goes one step at a time', () => {
  const sim = inHouse()
  sim.swing(0); sim.act(0)
  assert.ok(sim.sinceSwing > 1)
  sim.leave(); assert.equal(sim.area.kind, 'town')
  sim.leave(); assert.equal(sim.area.kind, 'world')
  sim.leave(); assert.equal(sim.area.kind, 'world')
})
