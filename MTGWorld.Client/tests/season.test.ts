import assert from 'node:assert/strict'
import { test } from 'node:test'
import { SET_NAMES } from '../src/world/mobs.ts'
import { FULL, shares } from '../src/world/season.ts'
import { DAY } from '../src/world/day.ts'
import { Sim } from '../src/world/sim.ts'
import { spawn } from '../src/world/sim/people.ts'
import { voicesOf } from '../src/world/systems/voices.ts'
import { DT, worldSeven } from './field.ts'

test('a set brings a few creatures at first and then half of all, and the one before it fades, but none goes for good', () => {
  assert.deepEqual(shares(0, 0), [1])
  for (let out = 1; out < SET_NAMES.length; out++) {
    let last = shares(out, 0)
    assert.ok(last[out] < 0.25 && last[out - 1] > last[out], `${out}: as it comes out there are more of the set before`)
    for (let day = 1; day <= FULL; day++) {
      const now = shares(out, day)
      assert.ok(Math.abs(now.reduce((a, b) => a + b) - 1) < 1e-9)
      assert.ok(now[out] > last[out] && now[out - 1] < last[out - 1], `${out}, day ${day}`)
      last = now
    }
    assert.ok(last[out] > 0.45 && last.every(s => s > Math.min(0.008, 0.35 / out)), `${out}: ${last.map(s => s.toFixed(3))}`)
    assert.ok(last.slice(0, -1).every(s => s <= last[out] + 1e-9), 'the latest is what there is most of')
  }
})

test('of a set that is all collected there is less to be seen, and more of the others', () => {
  const usual = shares(3, FULL), done = shares(3, FULL, [1, 0, 0, 0]), part = shares(3, FULL, [0.5])
  assert.ok(done[0] < usual[0] * 0.35 && done[0] > 0 && done[3] > usual[3])
  assert.ok(part[0] < usual[0] && part[0] > done[0])
})

test('the roads fill up with the latest set from night to night, out of sight, and it is remembered since when it is out', () => {
  const sim = new Sim(7, 4, worldSeven()), roam = () => sim.mobs.filter(a => a.traits?.behavior === 'roam' && !a.post), of = (set: string) => roam().filter(a => a.traits!.set === set).length / roam().length
  const many = roam().length
  assert.equal(of('Alpha'), 1)
  sim.release(1)
  const first = of('Arabian Nights')
  assert.ok(first > 0.02 && first < 0.2, `${first} on the first day`)
  // Whoever the player can see is still there in the morning.
  const near = roam().filter(a => Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < 40)
  for (let day = 0; day < 8; day++) for (const s of sim.systems) if (s.name === 'seasons') { sim.day++; s.dawn!(sim, sim.day) }
  assert.ok(near.every(a => sim.mobs.includes(a)))
  assert.ok(of('Arabian Nights') > first + 0.12, `${of('Arabian Nights')} after eight days`)
  assert.ok(of('Alpha') > 0.3 && roam().length === many)
  sim.time += 8 * DAY
  sim.step(DT, { x: 0, y: 0 })
  const again = new Sim(7, 4, worldSeven(), { released: 1, from: sim.snapshot() })
  assert.equal(again.season.since, 0)
  const back = again.mobs.filter(a => a.traits?.set === 'Arabian Nights').length
  assert.ok(back > many * 0.15, `${back} of them after coming back`)
})

test('in debug mode any set can be the latest at once, forward and back, and nobody on the roads is of one that is not out', () => {
  const sim = new Sim(7, 4, worldSeven()), roam = () => sim.mobs.filter(a => a.traits?.behavior === 'roam' && !a.post), many = roam().length, others = sim.mobs.filter(a => a.traits?.behavior !== 'roam')
  const step = () => { for (let i = 0; i < 40; i++) sim.step(DT, { x: 0, y: 0 }) }, late = () => sim.mobs.filter(a => a.traits?.set && SET_NAMES.indexOf(a.traits.set as never) > sim.released)
  step()
  for (const to of [12, 3, 0, SET_NAMES.length - 1, 1]) {
    // Somebody who is there for something, and a shiny one.
    const busy = Object.assign(spawn(sim, 'roam', sim.home.x + 30, sim.home.y, 3), { mind: () => {} }), shiny = Object.assign(spawn(sim, 'roam', sim.home.x + 34, sim.home.y, 3), { post: 'shiny/1' })
    sim.putAt(to)
    step()
    assert.equal(sim.released, to)
    assert.deepEqual(late(), [], `${SET_NAMES[to]}: ${late().map(a => a.name)}`)
    assert.ok(sim.mobs.includes(busy) && Math.abs(roam().length - many) <= 1, `${roam().length} of ${many}`)
    const share = roam().filter(a => a.traits!.set === SET_NAMES[to]).length / many
    assert.ok(to === 0 ? share > 0.99 : share > 0.3, `${SET_NAMES[to]}: ${share}`)
    sim.mobs = sim.mobs.filter(a => a !== busy && a !== shiny)
  }
  assert.ok(others.every(a => sim.mobs.includes(a)))
  // Put back, no set has come out that anybody could speak of.
  assert.equal(voicesOf(sim).deeds.filter(d => d.kind === 'set').length, 0)
  // As much for those who were sent away.
  sim.peace(true)
  sim.putAt(5)
  sim.putAt(0)
  sim.peace(false)
  assert.deepEqual([late().length, roam().length], [0, many])
  // And it is remembered.
  assert.equal(new Sim(7, 4, worldSeven(), { released: 0, from: sim.snapshot() }).season.since, sim.day - FULL)
})
