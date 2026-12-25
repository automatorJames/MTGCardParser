import assert from 'node:assert/strict'
import { test } from 'node:test'
import { SHIELD } from '../src/world/sim.ts'
import { DT, field, until } from './field.ts'

const still = () => ({ x: 0, y: 0 })
/** A player sitting down to a duel with a mob that has just caught them. */
function seated(behavior: 'roam' | 'ambush' = 'roam') {
  const sim = field(), p = sim.player, foe = sim.spawn(behavior, p.x + 0.3, p.y, 2)
  foe.mood = 'chase'
  assert.ok(until(sim, () => !!sim.encounter, 1) < 1)
  sim.duel()
  return { sim, p, foe }
}

test('the world waits for a duel, however long it takes', () => {
  const { sim, p, foe } = seated(), at = [p.x, p.y, foe.x, foe.y]
  for (let t = 0; t < 30; t += DT) sim.step(DT, { x: 1, y: 0 })
  assert.equal(sim.encounter?.foe, foe)
  assert.deepEqual([p.x, p.y, foe.x, foe.y], at)
})

test('a mob that is beaten is no more, and the player is let be for a while', () => {
  const { sim, foe } = seated()
  sim.dismiss(true)
  assert.ok(!sim.encounter && !sim.actors.includes(foe))
  assert.equal(sim.shield, SHIELD)
})

test('a mob that wins makes off with it, and does not come back for more', () => {
  for (const behavior of ['roam', 'ambush'] as const) for (const go of [still, () => ({ x: 1, y: 0 })]) {
    const { sim, p, foe } = seated(behavior)
    sim.dismiss(false)
    assert.ok(sim.actors.includes(foe) && !sim.encounter)
    let far = 0
    const took = until(sim, () => { far = Math.max(far, Math.hypot(foe.x - p.x, foe.y - p.y)); assert.equal(sim.encounter, null); return !sim.actors.includes(foe) }, 10, go)
    assert.ok(took < 7 && far > 5, `${behavior}: ${took} s, ${far} off`)
    // Nobody is told that it got away, as they are of a courier: they know.
    assert.equal(sim.notice, null)
  }
})

test('a duel that is skipped never was: whoever roams is gone, a guard is not, and nobody hears how it went', () => {
  const { sim, foe } = seated()
  let heard = 0
  sim.systems.push({ name: 'ear', parted: () => { heard++ } })
  sim.skip()
  assert.ok(!sim.encounter && !sim.actors.includes(foe) && sim.shield === SHIELD)
  const other = field(), g = other.spawn('guard', other.player.x + 1, other.player.y, 4)
  other.systems.push({ name: 'ear', parted: () => { heard++ } })
  other.step(DT, still())
  other.enter()
  other.duel()
  other.skip()
  assert.ok(!other.encounter && other.actors.includes(g) && !other.beaten.size)
  other.step(DT, still())
  other.enter()
  assert.equal(other.encounter?.foe, g)
  assert.equal(heard, 0)
})

test('a guard who wins stays at the door, and can be challenged again', () => {
  const sim = field(), g = sim.spawn('guard', sim.player.x + 1, sim.player.y, 4)
  sim.step(DT, still())
  sim.enter()
  assert.equal(sim.encounter?.how, 'challenge')
  sim.duel()
  sim.dismiss(false)
  for (let t = 0; t < 4; t += DT) sim.step(DT, still())
  assert.ok(sim.actors.includes(g) && !sim.encounter)
  sim.enter()
  assert.equal(sim.encounter?.foe, g)
  sim.duel()
  sim.dismiss(true)
  assert.ok(!sim.actors.includes(g))
})
