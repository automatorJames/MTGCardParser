import assert from 'node:assert/strict'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim } from '../src/world/sim.ts'
import { makeTown } from '../src/world/town.ts'
import { walk } from './walker.ts'
import { reach } from './worlds.ts'

test('every door in a town, and the way out, can be walked to', () => {
  for (const s of makeOverworld(7).sites.filter(o => o.kind === 'town')) {
    const a = makeTown(s), seen = reach(a, a.start.x, a.start.y)
    for (const d of a.sites) assert.ok(seen[tileAt(a, d.ex, d.ey)], `${s.name}: ${d.name}`)
  }
})

test('the player walks from the first town to the next, enters it, and walks out again', () => {
  for (let color = 0; color < 5; color++) {
    const sim = new Sim(7, color), p = sim.player
    const next = sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[1]
    assert.ok(walk(sim, next.ex, next.ey, () => sim.near === next && !sim.encounter), `color ${color}: stuck at ${p.x.toFixed(1)}, ${p.y.toFixed(1)} on the way to ${next.name}`)
    sim.enter()
    assert.equal(sim.area.name, next.name)
    assert.ok(walk(sim, 20, sim.area.h - 0.3, () => sim.area.kind === 'world', 20))
  }
})
