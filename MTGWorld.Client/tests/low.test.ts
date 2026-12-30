import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Hurdle, isNeutral, REGIONS } from '../src/world/area.ts'
import { field, until, worldSeven } from './field.ts'

/** The player running at a stone that stands so far east of them, a little off the line they take. */
function stone(off = 0) {
  const sim = field(), p = sim.player, a = sim.world
  a.hurdle[80 * a.w + 83] = Hurdle.Low
  p.y = 80.5 + off
  return { sim, p }
}
const east = () => ({ x: 1, y: 0 })

test('a low stone is walked round, and never through', () => {
  for (const off of [-0.4, 0, 0.4]) {
    const { sim, p } = stone(off)
    let over = false
    assert.ok(until(sim, () => { over ||= Math.floor(p.x) === 83 && Math.floor(p.y) === 80; return p.x > 85 }, 2.5, east) < 2.5, `stuck at ${p.x}, ${p.y}`)
    assert.ok(!over)
  }
})

test('jumped from anywhere near, it is cleared, and the jump is one of the special ones', () => {
  const tricks = new Set<number>()
  for (const off of [-0.3, 0, 0.3]) for (let from = 81.1; from < 82.5; from += 0.2) {
    const { sim, p } = stone(off)
    for (let n = 0; n < from * 50 + (off + 0.3) * 111; n++) sim['random']()
    until(sim, () => p.x > from, 1, east)
    sim.jump()
    tricks.add(sim.trick)
    assert.ok(sim.trick > 0, `an ordinary jump from ${from}`)
    assert.ok(until(sim, () => p.x > 84.3, 1.4, east) < 1.4, `from ${from} got to ${p.x}, ${p.y}`)
    until(sim, () => sim.grounded(p), 1, east)
    assert.equal(sim.trick, 0)
  }
  assert.deepEqual([...tricks].sort(), [1, 2])
})

test('clearing one is told of once; a jump over nothing is only a jump', () => {
  const { sim, p } = stone()
  until(sim, () => p.x > 81.6, 1, east)
  sim.jump()
  until(sim, () => p.x > 87.5, 2, east)
  assert.equal(sim.happenings.filter(h => h.kind === 'clear').length, 1)
  sim.jump()
  assert.equal(sim.trick, 0)
  until(sim, () => false, 1, east)
  assert.equal(sim.happenings.filter(h => h.kind === 'clear').length, 1)
})

test('there are low things to jump in every land, each with a picture, and few enough to run between', () => {
  const a = worldSeven(), lows = REGIONS.map(() => 0), land = REGIONS.map(() => 0)
  a.hurdle.forEach((u, k) => { if (a.level[k] && !a.barrier![k]) land[a.region[k]]++; if (u === Hurdle.Low) { lows[a.region[k]]++; assert.equal(a.blocked[k], 0) } })
  const drawn = a.props.filter(p => a.hurdle[Math.floor(p.y) * a.w + Math.floor(p.x)] === Hurdle.Low).length
  assert.equal(drawn, lows.reduce((n, v) => n + v))
  lows.forEach((n, r) => assert.ok(n / land[r] > (isNeutral(r) ? 0.008 : 0.01) && n / land[r] < 0.09, `${REGIONS[r]}: ${n} of ${land[r]}`))
})
