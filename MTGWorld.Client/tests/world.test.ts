import assert from 'node:assert/strict'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim } from '../src/world/sim.ts'
import { makeTown } from '../src/world/town.ts'
import { reach } from './worlds.ts'

test('every door in a town, and the way out, can be walked to', () => {
  for (const s of makeOverworld(7).sites.filter(o => o.kind === 'town')) {
    const a = makeTown(s), seen = reach(a, a.start.x, a.start.y)
    for (const d of a.sites) assert.ok(seen[tileAt(a, d.ex, d.ey)], `${s.name}: ${d.name}`)
  }
})

test('sent to the next town, the player walks there and in, and walks out again', () => {
  for (let color = 0; color < 5; color++) {
    const sim = new Sim(7, color), p = sim.player
    const next = sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[1]
    const run = (until: () => boolean) => {
      for (let i = 0; i < 60 * 90 && !until(); i++) {
        sim.step(1 / 60, { x: 0, y: 0 })
        if (sim.encounter) { sim.dismiss(); sim.walkTo(next.x, next.y) }
      }
      assert.ok(until(), `colour ${color}: stuck at ${p.x.toFixed(1)}, ${p.y.toFixed(1)} on the way to ${next.name}`)
    }
    sim.walkTo(next.x, next.y)
    run(() => sim.area.kind === 'town')
    assert.equal(sim.area.name, next.name)
    sim.walkTo(20, sim.area.h - 0.8)
    run(() => sim.area.kind === 'world')
  }
})
