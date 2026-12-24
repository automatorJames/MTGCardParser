import assert from 'node:assert/strict'
import { test } from 'node:test'
import { rollMob } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import { SHIELD, SLASH, type Sim } from '../src/world/sim.ts'
import { DT, field, gap, until } from './field.ts'

const east = () => ({ x: 1, y: 0 })
/** A player whose meeting has just ended, with others hard by. */
function met(others = 3) {
  const sim = field(), p = sim.player, foe = sim.spawn('roam', p.x + 0.3, p.y, 1)
  foe.mood = 'chase'
  assert.ok(until(sim, () => !!sim.encounter, 1) < 1)
  const mobs = Array.from({ length: others }, (_, i) => {
    const a = sim.spawn('roam', p.x + Math.cos(i * 2.1) * 1.1, p.y + Math.sin(i * 2.1) * 1.1, 1)
    a.mood = 'chase'; a.traits!.sight = 6
    return a
  })
  until(sim, () => !sim.encounter, 1)
  return { sim, p, mobs }
}
const hunting = (sim: Sim) => sim.mobs.some(a => ['chase', 'notice', 'fume'].includes(a.mood))

test('after a meeting nothing can touch the player or goes after them, until it wears off', () => {
  const { sim, p, mobs } = met()
  assert.equal(sim.shield, SHIELD)
  sim.step(DT, east())
  until(sim, () => { assert.equal(sim.encounter, null); assert.ok(!hunting(sim)); for (const a of mobs) { a.x = p.x + 0.2; a.y = p.y } return sim.shield <= 0.05 }, 5, east)
  assert.ok(until(sim, () => !!sim.encounter, 4, () => ({ x: 0.3, y: 0 })) < 4, 'then they are after the player again')
})

test('a player who never stirs is left alone for as long as that lasts, with no one in striking distance', () => {
  const { sim, p, mobs } = met(5)
  const lurker = sim.spawn('ambush', p.x + 2, p.y, 1)
  until(sim, () => { assert.equal(sim.encounter, null); return false }, SHIELD)
  until(sim, () => {
    assert.equal(sim.encounter, null)
    assert.ok(!hunting(sim))
    for (const a of mobs) assert.ok(gap(sim, a) > SLASH.reach + 1, `${gap(sim, a)} off`)
    return false
  }, 90)
  assert.equal(lurker.mood, 'hidden')
})

test('any sign of life ends that, after a moment to get going', () => {
  for (const sign of [(s: Sim) => s.jump(), (s: Sim) => s.swing(0), (s: Sim) => s.walkTo(s.player.x, s.player.y + 0.8)]) {
    const { sim, p, mobs } = met(1)
    until(sim, () => false, SHIELD + 2)
    Object.assign(mobs[0], { x: p.x + 3.3, y: p.y, mood: 'idle' }); mobs[0].traits!.pace = 0.9
    sign(sim)
    until(sim, () => { assert.ok(!hunting(sim)); return false }, 0.7)
    assert.ok(until(sim, () => !!sim.encounter, 12) < 12)
  }
})

test('a courier still runs from a shielded player, who can catch it if they move', () => {
  const { sim, p } = met(0), c = sim.spawn('flee', p.x + 3, p.y, 1)
  assert.ok(until(sim, () => c.mood === 'flee', 1) < 1)
  sim.step(DT, east())
  c.x = p.x + 0.2; c.y = p.y
  sim.step(DT, east())
  assert.equal(sim.encounter?.foe, c)
})

test('a guard is bigger than the player, but not by half as much again and more', () => {
  const r = rng(3)
  for (let i = 0; i < 200; i++) { const g = rollMob('guard', i % 5, 5, r); assert.ok(g.size > 1.1 && g.size < 1.5, `${g.size}`) }
})
