import assert from 'node:assert/strict'
import { test } from 'node:test'
import { bearded } from '../src/art/characters.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { whoIs } from '../src/world/crowd.ts'
import { NAMES } from '../src/world/people.ts'
import { Sim } from '../src/world/sim.ts'
import type { Actor } from '../src/world/sim/types.ts'
import { collectorsOf } from '../src/world/systems/collectors.ts'
import { other, soulsIn, soulsOf, type Spot, SPOTS, spotsBehind, tiesOf } from '../src/world/talk/who.ts'
import { DT, until, worldSeven } from './field.ts'


test('those who are met in every town, and in its houses, are the ones it is said live there', () => {
  const world = worldSeven(), sim = new Sim(7, 4, world)
  const same = (met: Actor[], town: number, ...spots: Spot[]) => {
    const said = spots.flatMap(s => soulsIn(world, town, s)).map(s => `${s.name} ${s.look} ${s.variant} ${s.size}`).sort()
    assert.deepEqual(met.map(a => `${a.name} ${a.look} ${a.variant} ${a.size}`).sort(), said, `${world.sites[town].name}, ${spots.join()}`)
  }
  for (const site of world.sites.filter(s => s.kind === 'town')) {
    sim.enterTown(site)
    const collector = collectorsOf(sim).here
    same(sim.actors.filter(a => a.look === 'villager' && !(collector?.who === a && !soulsIn(world, site.id, 'street').some(s => s.name === a.name))), site.id, 'street')
    for (const id of SPOTS.keys()) {
      const spots = spotsBehind(id), here = spots.flatMap(s => soulsIn(world, site.id, s))
      if (!spots.length) continue
      sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && s.id === id)!)
      same(sim.actors.filter(a => a.kid === undefined && here.some(s => s.look === a.look)), site.id, ...spots)
      for (const s of here) assert.equal(sim.actors.filter(a => a.soul === s.id).length, 1, s.id)
      sim.leave()
    }
    sim.leave()
    until(sim, () => false, DT)
  }
})

test('people are something to each other over the towns, the same from both ends', () => {
  for (const seed of [7, 11, 12]) {
    const world = seed === 7 ? worldSeven() : makeOverworld(seed), ties = tiesOf(world), all = soulsOf(world)
    assert.equal(new Set(all.map(s => s.id)).size, all.length)
    for (const t of ties) {
      assert.notEqual(t.a.town, t.b.town)
      assert.notEqual(t.a.first, t.b.first)
      assert.ok(tiesOf(world, t.a.id).includes(t) && tiesOf(world, t.b.id).includes(t))
      assert.equal(other(t, t.a), t.b)
      assert.equal(other(t, t.b), t.a)
      if (t.kind === 'grand') assert.ok(t.a.trade === 'Elder' && t.b.child)
      else assert.ok(!t.a.child && !t.b.child)
    }
    for (const s of all) assert.ok(tiesOf(world, s.id).length <= 2, s.id)
    // Out in the street of every town several have somebody elsewhere, and in more than one town.
    for (const town of world.sites.filter(s => s.kind === 'town')) {
      const folk = soulsIn(world, town.id, 'street'), out = folk.flatMap(s => tiesOf(world, s.id).map(t => other(t, s).town))
      assert.equal(folk.length, 12)
      assert.ok(out.length >= 5 && new Set(out).size >= 2, `seed ${seed}, ${town.name}: ${out.length}`)
    }
  }
  assert.deepEqual(tiesOf(makeOverworld(11)).map(t => [t.kind, t.a.id, t.b.id, t.about]), tiesOf(makeOverworld(11)).map(t => [t.kind, t.a.id, t.b.id, t.about]))
})

test('everybody who grew up looks as their name says, and no woman has a beard', () => {
  const w = makeOverworld(7), wrong: string[] = []
  for (const t of w.sites.filter(s => s.kind === 'town')) for (const s of soulsIn(w, t.id)) if (s.look === 'villager' && !s.child) {
    const first = s.name.split(' ')[0], { sex, age } = whoIs(s.variant), other = sex === 'm' ? 'f' : 'm'
    if (!NAMES.some(n => n[sex].includes(first)) || NAMES.some(n => n[other].includes(first)) || s.sex !== sex || ((sex === 'f' || age === 'teen') && bearded(t.region, s.variant))) wrong.push(s.name)
  }
  assert.deepEqual(wrong, [])
})
