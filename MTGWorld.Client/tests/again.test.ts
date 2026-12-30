import assert from 'node:assert/strict'
import { test } from 'node:test'
import { AGAIN, type Sim } from '../src/world/sim.ts'
import { ROW } from '../src/world/sim/types.ts'
import { inRow } from '../src/world/sim/walk.ts'
import { DT, field } from './field.ts'

/** Jumps once, asks again at these moments, in seconds from when the first would be over, and tells the place in its row of every jump there was. */
function jumps(asks: number[], airs: number): number[] {
  const sim: Sim = field(), seen: number[] = []
  sim.airs = () => airs
  sim.happenings = []
  let i = 0
  for (let t = 0; t < airs * 3 + 0.5; t += DT) {
    if (t === 0) sim.jump()
    while (i < asks.length && t - airs >= asks[i]) { sim.jump(); i++ }
    sim.step(DT, { x: 1, y: 0 })
    for (const h of sim.happenings) if (h.kind === 'jump') seen.push(h.force)
    sim.happenings = []
  }
  return seen
}

test('a jump asked for just before coming down follows at once, and so does one just after', () => {
  for (const airs of [0.36, 0.48, 0.7]) {
    assert.deepEqual(jumps([], airs), [0])
    for (const at of [-AGAIN.early + 0.03, -0.05, 0.04, AGAIN.late - 0.05]) assert.deepEqual(jumps([at], airs), [0, 1], `${at} of ${airs}`)
  }
})

test('too soon is too soon, and hammering at the key does not make up for it', () => {
  assert.deepEqual(jumps([-0.3], 0.56), [0])
  assert.deepEqual(jumps([-0.4, -0.3, -0.2, -0.1, -0.05], 0.56), [0])
  assert.deepEqual(jumps([-0.4, -0.2, 0.05], 0.56), [0, 0])
  // A finger that bounces on the key hasn't tried anything yet.
  assert.deepEqual(jumps([-0.5, -0.1], 0.56), [0, 1])
  // Much later it is a jump like any other.
  assert.deepEqual(jumps([AGAIN.late + 0.15], 0.56), [0, 0])
})

test('a row goes on for as long as each is timed', () => assert.deepEqual(jumps([-0.08, 0.42, 0.92], 0.5), [0, 1, 2, 3]))

test('five jumps in time after the first rouse the tune, and it is over as soon as the player stays down or comes in too late', () => {
  const sim: Sim = field(), long = 0.5
  sim.airs = () => long
  sim.happenings = []
  const roused: boolean[] = [], lands: boolean[] = []
  sim.jump()
  for (let t = 0; t < long * 11; t += DT) {
    // Asked for a little before coming down each time, up to the eighth jump.
    if (!sim.tried && sim.aloft > long - 0.1 && t < long * 7.9) sim.jump()
    sim.step(DT, { x: 1, y: 0 })
    roused.push(inRow(sim))
    if (sim.happenings.some(h => h.kind === 'land')) lands.push(inRow(sim))
    sim.happenings = []
  }
  assert.ok(lands.length >= 8)
  assert.deepEqual(lands, lands.map((_, i) => i >= 4))
  assert.equal(ROW, 5)
  assert.equal(roused.at(-1), false, 'it goes on for ever')
})
