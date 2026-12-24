import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Lead } from '../src/lead.ts'

const DT = 1 / 144, HERE = { x: 640, y: 360 }
/** Sweeps the cursor sideways above the player, as a hand does it, and tells how far they have turned at each moment, and how far they would have by the cursor alone. */
function sweep(far: number, by: number, over: number) {
  const lead = new Lead(), out: { t: number; led: number; plain: number }[] = []
  // They take a moment to turn, as in Sim.stepPlayer.
  const body = () => { let x = 0, y = 1; return (way: number) => { const g = 1 - Math.exp(-24 * DT); x += (Math.sin(way) - x) * g; y += (Math.cos(way) - y) * g; return Math.atan2(x, y) } }
  const led = body(), plain = body()
  for (let t = -0.2; t < over + 0.5; t += DT) {
    const u = Math.max(0, Math.min(1, t / over)), c = { x: HERE.x + by * (10 * u ** 3 - 15 * u ** 4 + 6 * u ** 5), y: HERE.y - far }, a = lead.step(c, HERE, DT)
    out.push({ t, led: led(Math.atan2(a.x - HERE.x, HERE.y - a.y)), plain: plain(Math.atan2(c.x - HERE.x, far)) })
  }
  return out
}

test('the player turns sooner than the cursor alone would turn them, and ends up facing it', () => {
  for (const far of [100, 200, 350]) for (const by of [80, -200, 400]) {
    const s = sweep(far, by, 0.2), end = s[s.length - 1], half = (k: 'led' | 'plain') => s.find(o => Math.abs(o[k]) > Math.abs(end.plain) / 2)!.t
    assert.ok(Math.abs(end.led - end.plain) < 1e-3)
    // Close by, the cursor alone turns them quickly enough.
    assert.ok(half('plain') - half('led') > (far < 200 ? 0.005 : 0.012), `${far} ${by}: ${half('led')} and ${half('plain')}`)
    // It may go a little past, but not so that it shows as a swerve.
    assert.ok(Math.max(...s.map(o => Math.abs(o.led))) < Math.abs(end.plain) + 0.06, `${far} ${by}: ${Math.max(...s.map(o => Math.abs(o.led)))} for ${end.plain}`)
  }
})

test('a hand at rest leads straight to the cursor, and so does one that moves to or from the player', () => {
  const lead = new Lead()
  for (let i = 0; i < 60; i++) { const c = { x: HERE.x + 60 + i * 4, y: HERE.y }, a = lead.step(c, HERE, DT); assert.ok(Math.abs(a.y - c.y) < 1e-6 && Math.abs(a.x - c.x) < 1e-6) }
})
