import assert from 'node:assert/strict'
import { test } from 'node:test'
import { SOLID } from '../src/world/area.ts'
import { PAINTINGS } from '../src/world/paintings/canvas.ts'
import { ISLE, moatOf } from '../src/world/paintings/moat.ts'
import { GONE, orbOf, TABLE, W } from '../src/world/paintings/orb.ts'
import { HAND, stasisOf } from '../src/world/paintings/stasis.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
function inGallery(released = 3): Sim {
  const sim = new Sim(7, 4, worldSeven(), { released })
  sim.actors = []
  sim.peace(true)
  const town = sim.world.sites.find(s => s.kind === 'town' && s.region === 4)!
  Object.assign(sim.player, { x: town.ex, y: town.ey })
  sim.step(DT, still); sim.enter()
  until(sim, () => false, 0.5)
  sim.visit(sim.area.sites.find(s => s.name === 'The Gallery')!)
  assert.ok(until(sim, () => sim.area.plan === 'gallery', 25) < 25)
  until(sim, () => false, 0.6)
  return sim
}
/** Runs up to a painting and jumps. */
function into(n: number, released = 3): Sim {
  const sim = inGallery(released), s = sim.area.sites.find(o => o.which === n)!
  Object.assign(sim.player, { x: s.ex, y: s.ey + 0.6, facing: -Math.PI / 2 })
  sim.jump()
  until(sim, () => sim.area.plan === PAINTINGS[n].plan, 3)
  until(sim, () => false, 0.5)
  return sim
}

test('a jump at a painting goes in, and one comes out before it', () => {
  for (let n = 0; n < 3; n++) {
    const sim = into(n)
    assert.equal(sim.area.plan, PAINTINGS[n].plan)
    const out = sim.area.sites.find(s => s.kind === 'exit')!
    Object.assign(sim.player, { x: out.ex, y: out.ey })
    sim.step(DT, still); sim.enter()
    assert.equal(sim.area.plan, 'gallery')
    assert.ok(Math.abs(sim.player.x - sim.area.sites.find(s => s.which === n)!.x) < 0.5)
  }
})

test('what is not out yet hangs under a cloth, unnamed, and lets no one in', () => {
  const sim = into(0, 0)
  assert.equal(sim.area.plan, 'gallery')
  assert.ok(!sim.area.sites.some(s => s.name === 'Moat'))
  assert.equal(into(1, 0).area.plan, 'painted stasis')
})

test('only what flies crosses the moat, and it flies back again', () => {
  const sim = into(0), m = moatOf(sim.area), home = () => sim.player.x > ISLE[0] && sim.player.x < ISLE[2] + 1 && sim.player.y < ISLE[3] + 1
  sim.walkTo(14.5, 6.5)
  until(sim, home, 12)
  assert.ok(!home())
  for (const over of [true, false]) {
    Object.assign(sim.player, { x: m.balloon.x, y: m.balloon.y + 0.6 })
    sim.step(DT, still); sim.enter()
    assert.equal(m.t, 0)
    until(sim, () => m.t === null, 12, () => ({ x: 1, y: 1 }))
    assert.equal(home(), over)
    assert.notEqual(sim.area.blocked[Math.floor(sim.player.y) * sim.area.w + Math.floor(sim.player.x)], SOLID)
  }
})

test('the chest in Stasis opens when the hand is full, and every card can be had', () => {
  const sim = into(1), s = stasisOf(sim.area), chest = sim.area.sites.find(o => o.piece === 'chest')!
  const open = () => { Object.assign(sim.player, { x: chest.ex, y: chest.ey }); sim.step(DT, still); sim.enter(); return sim.chestOpen }
  assert.equal(open(), false)
  for (let i = 0; i < HAND; i++) {
    const got = until(sim, () => s.caught > i, 60, () => { const c = s.cards.find(o => !o.caught)!, dx = c.x - sim.player.x, dy = c.y - sim.player.y; if (Math.hypot(dx, dy) < 1) sim.jump(); return { x: dx * 2, y: dy * 2 } })
    assert.ok(got < 60, `card ${i}`)
  }
  assert.ok(s.since !== null)
  assert.equal(open(), true)
  assert.ok(sim.wants.some(w => w.kind === 'found'))
})

test('the orb throws back whoever stands where it falls, never into nothing, and the way across can be walked', () => {
  const sim = into(2), o = orbOf(sim.area)
  Object.assign(sim.player, { x: 8.5, y: 10.5 })
  until(sim, () => o.thrown > 0, 30)
  assert.ok(o.thrown > 0)
  until(sim, () => !sim.blown, 3)
  assert.ok(sim.player.y > 10.5 && !(o.hit[Math.floor(sim.player.y) * W + Math.floor(sim.player.x)] > 0.6))
  // Whoever makes straight for it gets there in the end.
  const took = until(sim, () => sim.player.y < TABLE[1] - 0.2, 90, () => ({ x: (8.5 - sim.player.x) * 0.5, y: -1 }))
  assert.ok(took < 90 && took > 2, `${took}`)
  until(sim, () => false, GONE + 3)
})
