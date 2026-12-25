import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Sim } from '../src/world/sim.ts'
import { sightsOn } from '../src/world/systems/sights.ts'
import { SIGHTS } from '../src/world/toys/sights.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
/** Without cats, one of which may sit before a sight and be petted instead. */
function begun(): Sim { const sim = new Sim(7, 4, worldSeven()); sim.actors = [];  for (const c of sim.world.sites.filter(s => s.kind === 'cat')) sim.world.sites.splice(sim.world.sites.indexOf(c), 1); sim.peace(true); return sim }
const sight = (sim: Sim, n: number) => sim.world.sites.find(s => s.kind === 'landmark' && s.which === n)!
function before(sim: Sim, n: number) { const s = sight(sim, n); assert.ok(sim.teleport(s.ex, s.ey)); sim.actors = []; sim.step(DT, still); return s }

test('there are eighteen sights, each with a name of its own', () => {
  const sim = begun()
  assert.equal(SIGHTS.length, 18)
  assert.equal(new Set(SIGHTS.map(s => s.name)).size, 18)
  SIGHTS.forEach((s, n) => assert.equal(sight(sim, n).name, s.name))
})

test('each can be tried many times, and leaves the player on open ground', () => {
  for (let n = 0; n < 18; n++) {
    const sim = begun()
    for (let i = 0; i < 7; i++) {
      const s = before(sim, n)
      sim.act()
      assert.ok(sim.speech || [12, 13].includes(n), `${s.name} says nothing`)
      until(sim, () => false, 9)
      const p = sim.player, k = Math.floor(p.y) * sim.area.w + Math.floor(p.x)
      assert.equal(sim.area, sim.world)
      assert.ok(!sim.area.blocked[k] && p.z < 0.6, `${s.name}, try ${i}: at ${p.x},${p.y},${p.z}`)
    }
    assert.equal(sim.wants.filter(w => w.kind === 'ask' && w.ask === 'sight').length, 1, 'only the first time counts')
  }
})

test('the swing carries a good way, and the feather makes a jump last', () => {
  const sim = begun(), s = before(sim, 12)
  sim.act()
  until(sim, () => false, 6)
  assert.ok(Math.hypot(sim.player.x - s.x, sim.player.y - s.y) > 4)
  const long = () => { sim.jump(); const at = sim.time; until(sim, () => sim.grounded(sim.player), 5); return sim.time - at }
  const plain = long()
  before(sim, 1)
  sim.act()
  assert.ok(long() > plain * 1.6)
})

test('the sundial puts up with three pushes, and throws off whoever pushes a fourth time', () => {
  const sim = begun(), beards = () => sim.wants.filter(w => w.kind === 'ask' && w.ask === 'beard').length
  for (let i = 0; i < 4; i++) {
    const s = before(sim, 2), at = sim.time
    sim.act()
    assert.equal(sim.time - at > 60, i < 3)
    until(sim, () => false, 4)
    assert.equal(beards(), i < 3 ? 0 : 1)
    if (i === 3) assert.ok(Math.hypot(sim.player.x - s.ex, sim.player.y - s.ey) > 2)
  }
  // It has made its point, and starts afresh; and pushed now and then it never minds.
  for (let i = 0; i < 6; i++) { before(sim, 2); sim.act(); until(sim, () => false, 46) }
  assert.equal(beards(), 1)
})

test('the sundial moves the day on, and what was tried is remembered', () => {
  const sim = begun()
  before(sim, 2)
  const at = sim.hour
  sim.act()
  assert.ok(Math.abs(((sim.hour - at + 24) % 24) - 3) < 0.1)
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.equal(sightsOn(again).tries[2], 1)
  assert.equal(sightsOn(again).seen[2], true)
})
