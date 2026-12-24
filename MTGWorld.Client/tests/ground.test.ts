import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Ground, groundAt } from '../src/world/area.ts'
import { Sim, WALK } from '../src/world/sim.ts'
import { DT, field, until, worldSeven } from './field.ts'

const east = () => ({ x: 1, y: 0 })
const speed = (sim: Sim) => Math.hypot(sim.player.vx, sim.player.vy)

/** A field whose ground is a block higher from x = 84 on. */
function ledge(): Sim {
  const sim = field(), a = sim.world
  for (let y = 0; y < a.h; y++) for (let x = 84; x < a.w; x++) a.level[y * a.w + x] = 2
  return sim
}

test('crossing a road, straight or aslant, is no faster; following one soon is, and leaving it ends that', () => {
  for (const aslant of [0, 0.4, 0.75]) {
    const sim = field(), a = sim.world
    for (let y = 60; y < 100; y++) a.ground[y * a.w + 83] = Ground.Road
    let top = 0
    until(sim, () => { top = Math.max(top, speed(sim)); return sim.player.x > 86 }, 4, () => ({ x: Math.cos(aslant), y: Math.sin(aslant) }))
    assert.ok(top < WALK * 1.01, `${top} at ${aslant}`)
  }
  const sim = field(), a = sim.world
  for (let x = 82; x < 95; x++) a.ground[80 * a.w + x] = Ground.Road
  until(sim, () => sim.player.x > 83.2, 3, east)
  assert.ok(speed(sim) < WALK * 1.01, 'quick too soon')
  until(sim, () => sim.player.x > 90, 4, east)
  assert.ok(speed(sim) > WALK * 1.19, `${speed(sim)} along the road`)
  until(sim, () => sim.player.x > 97, 4, east)
  assert.ok(speed(sim) < WALK * 1.02, 'still quick off the road')
})

test('a rise stops a walker however it is met, is jumped by one who jumps, and one sent with a click jumps it', () => {
  for (const y of [0, 0.5, -0.9]) {
    const sim = ledge()
    until(sim, () => false, 2, () => ({ x: 0.7, y }))
    assert.ok(sim.player.x < 84 && sim.player.z === 0, `walked up to ${sim.player.x}`)
    sim.jump()
    until(sim, () => false, 0.6, () => ({ x: 0.7, y }))
    assert.ok(sim.player.x > 84 && sim.player.z === 0, `jumped only to ${sim.player.x}, ${sim.player.z}`)
  }
  const sent = ledge()
  sent.walkTo(88.5, 80.5)
  assert.ok(until(sent, () => sent.player.x > 88.3, 4) < 4)
})

test('one steps down from a rise without stopping, and can walk along below it', () => {
  const sim = ledge(), p = sim.player
  p.x = 86
  assert.ok(until(sim, () => p.x < 81, 2, () => ({ x: -1, y: 0 })) < 1.4)
  assert.equal(p.z, 0)
  // Just off the edge, with a shoulder still over it.
  p.x = 83.9; p.y = 80
  const from = p.y
  until(sim, () => false, 1, () => ({ x: 0, y: 1 }))
  assert.ok(p.y > from + 3 && p.x < 84, `${p.x}, ${p.y}`)
  until(sim, () => false, 1, east)
  assert.ok(p.x < 84, 'it slid up the face')
})

test('feet are never under the ground, and never rise but by jumping', () => {
  const sim = new Sim(7, 3, worldSeven()), p = sim.player
  sim.actors.length = 0
  let was = groundAt(sim.area, p.x, p.y) * 0.5, rises = 0
  for (let i = 0; i < 60 * 60; i++) {
    const w = Math.floor(i / 90) * 2.4
    sim.step(DT, { x: Math.cos(w), y: Math.sin(w) })
    const lift = groundAt(sim.area, p.x, p.y) * 0.5 + p.z
    if (p.mood !== 'fallen') assert.ok(p.z > -0.11, `under by ${p.z}`)
    if (lift > was + 0.101) rises++
    was = lift
  }
  assert.equal(rises, 0)
})

test('a mob giving chase follows up a rise', () => {
  const sim = ledge(), a = sim.spawn('roam', 81, 80.5, 1)
  sim.player.x = 85.5
  a.mood = 'chase'; a.traits!.pace = 0.9; a.traits!.sight = 9
  assert.ok(until(sim, () => !!sim.encounter, 3) < 3, `stopped at ${a.x}`)
})
