import assert from 'node:assert/strict'
import { test } from 'node:test'
import { SOLID } from '../src/world/area.ts'
import type { Sim } from '../src/world/sim.ts'
import { DT, field } from './field.ts'

/** Holds the button that way for so long, with the cursor six tiles off, and tells where the player was at each moment. */
function hold(sim: Sim, way: number, seconds: number): { x: number; y: number }[] {
  const p = sim.player, out: { x: number; y: number }[] = []
  for (let t = 0; t < seconds; t += DT) { const x = Math.cos(way), y = Math.sin(way); sim.step(DT, { x, y, to: { x: p.x + x * 6, y: p.y + y * 6 } }); out.push({ x: p.x, y: p.y }) }
  return out
}
/** Something from north to south across the way east, two tiles off, so far to either side. */
const across = (sim: Sim, half: number, put: (k: number) => void) => { for (let j = 80 - half; j <= 80 + half; j++) put(j * sim.area.w + 83) }

test('led square against a rock, the player is taken round it, and goes on as before', () => {
  const sim = field()
  across(sim, 3, k => { sim.area.blocked[k] = SOLID })
  const at = hold(sim, 0, 5)
  assert.ok(at.at(-1)!.x > 90, `${at.at(-1)!.x}`)
  // Straight on until they have pushed against it, and straight on again after.
  assert.ok(at.filter(o => o.x < 82.5).every(o => Math.abs(o.y - 80.5) < 4.5) && at.slice(0, 24).every(o => Math.abs(o.y - 80.5) < 1e-6))
  assert.ok(Math.abs(at.at(-1)!.y - at.at(-60)!.y) < 1e-3)
})

test('no hand leads anyone up a rise, nor a long way round one; a jump still goes straight for the cursor', () => {
  const sim = field(), { area, player: p } = sim
  for (let j = 0; j < area.h; j++) for (let i = 83; i < area.w; i++) area.level[j * area.w + i] = 2
  const at = hold(sim, 0, 3)
  assert.ok(at.at(-1)!.x < 83 && Math.abs(at.at(-1)!.y - 80.5) < 0.1)
  sim.jump()
  hold(sim, 0, 1)
  assert.ok(p.x > 83.5 && Math.abs(p.y - 80.5) < 0.1, `${p.x} ${p.y}`)
})

test('a hand that turns away is followed at once', () => {
  const sim = field()
  across(sim, 3, k => { sim.area.blocked[k] = SOLID })
  hold(sim, 0, 1)
  assert.ok(sim.stall.round)
  const { x } = sim.player, at = hold(sim, Math.PI, 0.5)
  assert.ok(!sim.stall.round && at.at(-1)!.x < x - 1.5)
})
