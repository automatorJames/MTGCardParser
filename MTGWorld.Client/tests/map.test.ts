import assert from 'node:assert/strict'
import { test } from 'node:test'
import { framed, SPAN } from '../src/minimap.ts'
import { WATER } from '../src/world/area.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, worldSeven } from './field.ts'

test('the map keeps the player in the middle, but never shows what is beyond the edge', () => {
  const a = worldSeven()
  for (const span of [SPAN.least, SPAN.usual, 300, Infinity]) for (const [x, y] of [[5, 5], [320, 290], [630, 130]]) {
    const { ox, oy, s } = framed(a, x, y, 200, span), wide = 200 / s
    assert.ok(ox >= 0 && oy >= 0 && ox + wide <= a.w + 1e-6 && oy + wide <= a.h + 1e-6)
    assert.ok(x >= ox && x <= ox + wide && y >= oy && y <= oy + wide)
  }
  const { ox, s } = framed(a, 320, 290, 200, 50)
  assert.ok(Math.abs((320 - ox) * s - 100) < 1e-6)
})

test('whoever is put down somewhere stands there, or as near as can be, and can walk on', () => {
  const sim = new Sim(7, 2, worldSeven()), p = sim.player, { w, h, blocked } = sim.world
  sim.actors.length = 0
  for (let i = 0; i < 60; i++) {
    const x = 6 + ((i * 97) % (w - 12)), y = 6 + ((i * 61) % (h - 12))
    assert.ok(sim.teleport(x, y))
    const k = Math.floor(p.y) * w + Math.floor(p.x)
    assert.ok(!blocked[k] || blocked[k] === WATER, `${x}, ${y}`)
    assert.ok(Math.hypot(p.x - x, p.y - y) < 13, `${x}, ${y}: ${p.x}, ${p.y}`)
    for (let t = 0; t < 0.3; t += DT) sim.step(DT, { x: 0, y: 0 })
    assert.ok(Number.isFinite(p.z) && !sim.encounter)
  }
})
