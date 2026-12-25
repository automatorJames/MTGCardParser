import assert from 'node:assert/strict'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim } from '../src/world/sim.ts'
import { makeTown } from '../src/world/town.ts'
import { walk } from './walker.ts'
import { reach } from './worlds.ts'
import { worldSeven } from './field.ts'

test('every door in a town, and the way out, can be walked to', () => {
  for (const s of makeOverworld(7).sites.filter(o => o.kind === 'town')) {
    const a = makeTown(s), seen = reach(a, a.start.x, a.start.y)
    for (const d of a.sites) assert.ok(seen[tileAt(a, d.ex, d.ey)], `${s.name}: ${d.name}`)
  }
})

test('the player walks from the first town to the next, enters it, and walks out again', () => {
  for (let color = 0; color < 5; color++) {
    const sim = new Sim(7, color, worldSeven()), p = sim.player
    const next = sim.world.sites.filter(s => s.kind === 'town' && sim.world.cell![tileAt(sim.world, s.x, s.y)] === color).sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[1]
    assert.ok(walk(sim, next.ex, next.ey, () => sim.near === next && !sim.encounter), `color ${color}: stuck at ${p.x.toFixed(1)}, ${p.y.toFixed(1)} on the way to ${next.name}`)
    sim.enter()
    assert.equal(sim.area.name, next.name)
    const out = sim.area.sites.find(s => s.kind === 'exit')!
    assert.ok(walk(sim, out.x, out.y + 0.3, () => sim.area.kind === 'world', 20))
  }
})

test('one click on a town walks the player there and in, and one on the way out walks them out', () => {
  for (let color = 0; color < 5; color++) {
    const sim = new Sim(7, color, worldSeven()), p = sim.player
    sim.actors = sim.actors.filter(a => a.traits?.behavior === 'guard')
    const next = sim.world.sites.filter(s => s.kind === 'town' && sim.world.cell![tileAt(sim.world, s.x, s.y)] === color).sort((a, b) => Math.hypot(a.x - p.x, a.y - p.y) - Math.hypot(b.x - p.x, b.y - p.y))[1]
    const run = (kind: string) => { for (let i = 0; i < 60 * 60 && sim.area.kind !== kind; i++) sim.step(1 / 60, { x: 0, y: 0 }); assert.equal(sim.area.kind, kind, `color ${color}: at ${p.x}, ${p.y}`) }
    sim.walkTo(next.x, next.y)
    run('town')
    assert.equal(sim.area.name, next.name)
    sim.walkTo(20, sim.area.h - 0.5)
    run('world')
  }
})
