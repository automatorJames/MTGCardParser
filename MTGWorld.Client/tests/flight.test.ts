import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Hurdle } from '../src/world/area.ts'
import { type Sim } from '../src/world/sim.ts'
import { GRAVITY, LEAP } from '../src/world/sim/types.ts'
import { inRow } from '../src/world/sim/walk.ts'
import { DT, field, until } from './field.ts'

const east = () => ({ x: 1, y: 0 }), ONE = (2 * LEAP) / GRAVITY

/** The player running east at something that begins at x = 84, and jumping so far before it. */
function at(lay: (sim: Sim, k: number, x: number) => void, before: number, airs?: number) {
  const sim = field(), a = sim.world, p = sim.player
  for (let y = 70; y < 92; y++) for (let x = 84; x < 110; x++) lay(sim, y * a.w + x, x)
  if (airs) sim.airs = (_, _clearing, _atOnce, twice) => (twice ? 2 * airs : airs)
  until(sim, () => p.x > 84 - before, 3, east)
  sim.happenings = []
  sim.jump()
  let top = 0
  const t = until(sim, () => { top = Math.max(top, p.z + (sim.area.level[Math.floor(p.y) * a.w + Math.floor(p.x)] - 1) * 0.5); return sim.grounded(p) }, 4, east)
  return { sim, p, t, top }
}
const wall = (sim: Sim, k: number, x: number) => { if (x === 84) sim.world.hurdle[k] = Hurdle.AlongY }
const up = (sim: Sim, k: number) => { sim.world.level[k] = 2 }
const down = (sim: Sim, k: number) => { sim.world.level[k] = 0; sim.world.ground[k] = 0 }

test('over a hurdle, up a step and down one, a jump lasts for exactly two, wherever it began and whatever the tune', () => {
  for (const [name, lay] of [['wall', wall], ['step up', up]] as const) for (const before of [0.5, 1, 1.5, 2]) for (const airs of [undefined, 0.36, 0.48, 0.7]) {
    const { t, p, top, sim } = at(lay, before, airs), what = `${name}, ${before} before it, ${airs}`
    assert.ok(Math.abs(t - 2 * (airs ?? ONE)) < 0.035, `${what}: ${t} s`)
    assert.ok(p.x > (lay === wall ? 85 : 84), `${what}: got to ${p.x}`)
    assert.ok(top < 0.95, `${what}: ${top} high`)
    assert.ok(sim.happenings.some(h => h.kind === 'land'), `${what}: not heard to land`)
  }
  // Down from a hill, begun on it.
  for (const airs of [undefined, 0.36, 0.48, 0.7]) {
    const { t } = at((sim, k, x) => { if (x === 84) for (let i = 70 - (x - 84); i < 84; i++) sim.world.level[k - 84 + i] = 2 }, 1, airs)
    assert.ok(Math.abs(t - 2 * (airs ?? ONE)) < 0.035, `down: ${t} s, ${airs}`)
  }
})

test('up a step from close by it isn\u2019t caught on the edge, whatever the angle', () => {
  for (let before = 0.3; before < 1.2; before += 0.07) for (const y of [0, 0.6, -0.9]) {
    const sim = field(), a = sim.world, p = sim.player
    for (let v = 60; v < 100; v++) for (let x = 84; x < 110; x++) up(sim, v * a.w + x)
    const way = () => ({ x: Math.cos(y), y: Math.sin(y) })
    until(sim, () => p.x > 84 - before, 4, way)
    sim.jump()
    const t = until(sim, () => sim.grounded(p), 4, way)
    assert.ok(p.x > 84 && Math.abs(t - 2 * ONE) < 0.05, `${before.toFixed(2)} before it at ${y}: ${t} s, to ${p.x}`)
  }
})

test('one that is turned away on the way still ends in time', () => {
  const sim = field(), a = sim.world, p = sim.player
  for (let y = 70; y < 92; y++) for (let x = 84; x < 110; x++) up(sim, y * a.w + x)
  until(sim, () => p.x > 82.5, 2, east)
  sim.jump()
  let t = 0
  for (; !sim.grounded(p) && t < 3; t += DT) sim.step(DT, t < 0.3 ? east() : { x: -1, y: 0 })
  assert.ok(Math.abs(t - 2 * ONE) < 0.05, `${t} s`)
})

test('on the level, on the spot, and against a cliff it is an ordinary jump', () => {
  assert.ok(Math.abs(at(() => {}, 1).t - ONE) < 0.035)
  assert.ok(Math.abs(at((sim, k) => { sim.world.level[k] = 3 }, 1).t - ONE) < 0.035)
  const { sim, p } = at((sim, k) => { sim.world.level[k] = 3 }, 1)
  for (let i = 0; i < 8; i++) { sim.jump(); until(sim, () => sim.grounded(p), 3, east) }
  assert.ok(p.x < 84, 'got up a cliff')
  const still = field()
  still.world.hurdle[80 * still.world.w + 81] = Hurdle.Low
  still.player.facing = 0
  still.jump()
  assert.ok(Math.abs(until(still, () => still.grounded(still.player), 3) - ONE) < 0.035)
})

test('a row of jumps goes on over hurdles, up and down, for whoever only keeps time, and pressing in the middle of a long one neither helps nor harms', () => {
  for (const middle of [true, false]) for (const early of [0.1, 0.05]) {
    const sim = field(), a = sim.world, p = sim.player, beat = 0.48
    for (let y = 70; y < 92; y++) for (const x of [90, 103, 118]) a.hurdle[y * a.w + x] = Hurdle.AlongY
    for (let y = 70; y < 92; y++) for (let x = 96; x < 110; x++) a.level[y * a.w + x] = 2
    sim.airs = (_, _clearing, _atOnce, twice) => (twice ? 2 * beat : beat)
    sim.happenings = []
    let long = 0, jumps = 0, was = 0, pressed = false
    sim.jump()
    for (let t = 0; p.x < 125 && t < 15; t += DT) {
      const half = sim.span ? sim.span / 2 : 0
      if (sim.span && !was) { long++; pressed = false }
      was = sim.span
      if (half && middle && !pressed && sim.aloft > half - early) { sim.jump(); pressed = true; assert.equal(sim.tried, false) }
      if (!sim.tried && !sim.again && sim.aloft > (sim.span || beat) - early && !sim.grounded(p)) sim.jump()
      const n = sim.chain
      sim.step(DT, east())
      if (sim.chain !== n) { jumps++; assert.equal(sim.chain, n + 1, `the row broke at ${p.x}`) }
    }
    assert.ok(p.x >= 125, `stuck at ${p.x}`)
    assert.ok(long >= 5, `only ${long} long ones`)
    assert.ok(jumps > 12 && inRow(sim))
  }
})

test('one sent with a click who comes to be wedged between two stones jumps out', () => {
  const sim = field(), a = sim.world, p = sim.player
  a.hurdle[80 * a.w + 80] = a.hurdle[79 * a.w + 81] = Hurdle.Low
  sim.walkTo(76.5, 75.5)
  Object.assign(p, { x: 81.24, y: 80.25 })
  sim.path = [{ x: 80.5, y: 79.5 }, { x: 76.5, y: 75.5 }]
  assert.ok(until(sim, () => Math.hypot(p.x - 76.5, p.y - 75.5) < 0.5, 5) < 5, `at ${p.x}, ${p.y}`)
})

test('whoever is taken elsewhere in the middle of a long jump weighs as much as ever there', () => {
  const { sim, p } = (() => { const sim = field(), a = sim.world; for (let y = 70; y < 92; y++) { a.hurdle[y * a.w + 84] = Hurdle.AlongY; for (let x = 60; x < 70; x++) a.level[y * a.w + x] = 2 } return { sim, p: sim.player } })()
  until(sim, () => p.x > 82.8, 2, east)
  sim.jump()
  until(sim, () => sim.aloft > 0.8, 2, east)
  Object.assign(p, { x: 69, y: 80.5, z: 0, vx: 0, vy: 0 })
  until(sim, () => !sim.grounded(p), 2, east)
  assert.ok(until(sim, () => sim.grounded(p), 3, east) < 0.3)
})

test('hammering at the key doesn\u2019t time a long jump either', () => {
  const sim = field(), a = sim.world, p = sim.player
  for (let y = 70; y < 92; y++) a.hurdle[y * a.w + 84] = Hurdle.AlongY
  until(sim, () => p.x > 82.8, 2, east)
  sim.jump()
  for (let i = 0; !sim.grounded(p) && i < 200; i++) { if (i % 5 === 0) sim.jump(); sim.step(DT, east()) }
  assert.equal(sim.chain, 0)
})

test('stepping off an edge without jumping can be jumped out of at any moment, and the row goes on', () => {
  for (const wait of [1, 5, 10]) {
    const sim = field(), a = sim.world, p = sim.player
    for (let y = 70; y < 92; y++) for (let x = 70; x < 84; x++) a.level[y * a.w + x] = 2
    sim.airs = () => 0.4
    until(sim, () => p.x > 81.9, 2, east)
    sim.chain = 6; sim.down = 0
    let off = 0, n = 6
    for (let i = 0; i < 90 && n < 7; i++) {
      sim.down = Math.min(sim.down, 0.05)
      if (!sim.grounded(p) && ++off === wait) sim.jump()
      sim.step(DT, east()); n = Math.max(n, sim.chain)
    }
    assert.equal(n, 7, `asked ${wait} frames after the edge`)
  }
})
