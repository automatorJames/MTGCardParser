import assert from 'node:assert/strict'
import { test } from 'node:test'
import { drafter, drafters } from '../src/draft/cast.ts'
import { AGES, coded, type Identity, KEPT_BY, RACES, SEXES, SHARES, whoIs } from '../src/world/crowd.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { NAMES, townsfolk } from '../src/world/people.ts'
import { rng } from '../src/world/rng.ts'
import { watchOf } from '../src/world/robbers/gates.ts'
import { Sim } from '../src/world/sim.ts'
import { personOf } from '../src/world/talk/who.ts'
import { COLLECTORS } from '../src/world/trade/collectors.ts'

const shareOf = (all: readonly Identity[]) => ({ race: RACES.map(x => all.filter(w => w.race === x).length / all.length), sex: SEXES.map(x => all.filter(w => w.sex === x).length / all.length), age: AGES.map(x => all.filter(w => w.age === x).length / all.length) })
function near(all: readonly Identity[], by: number) {
  const is = shareOf(all), said = `${all.length} people: ${JSON.stringify(is, (_, v) => (typeof v === 'number' ? Math.round(v * 1000) / 1000 : v))}`
  for (const k of ['race', 'sex', 'age'] as const) SHARES[k].forEach((want, i) => assert.ok(Math.abs(is[k][i] - want) <= by, `${k} ${i} should be ${want}. ${said}`))
  return said
}

test('those who are met in the towns are the crowd they should be', t => {
  const all: Identity[] = []
  for (const seed of [7, 11, 23]) {
    const sim = new Sim(seed, 4, makeOverworld(seed)), add = (look: string, variant: number) => { const who = personOf(look, variant); if (who) all.push(who) }
    for (const town of sim.world.sites.filter(s => s.kind === 'town')) {
      sim.enterTown(town)
      for (const a of sim.actors) add(a.look, a.variant)
      add(watchOf(town).look, 0)
      for (const door of sim.area.sites.filter(s => s.kind === 'door')) { sim.enterHouse(door); for (const a of sim.actors) add(a.look, a.variant); sim.leave() }
      sim.leave()
    }
  }
  assert.ok(all.length > 3000, `only ${all.length} people`)
  t.diagnostic(near(all, 0.02))
})

test('and so are those who are the same in every game, taken together', t => {
  t.diagnostic(near([...drafters.map(n => whoIs(drafter(n).variant)), ...COLLECTORS.map(c => whoIs(c.variant)), ...Object.values(KEPT_BY)], 0.035))
})

test('a number says who somebody is, with any trade, and race, sex and age have nothing to do with each other', () => {
  for (const race of RACES) for (const sex of SEXES) for (const age of AGES) assert.deepEqual(whoIs(coded({ race, sex, age }) + 12_345), { race, sex, age })
  const all = Array.from({ length: 4000 }, (_, i) => townsfolk(rng(i), i % 9, 12)).flat().map(p => whoIs(p.variant))
  for (const race of RACES) { const some = all.filter(w => w.race === race), is = shareOf(some), whole = shareOf(all); is.age.forEach((n, i) => assert.ok(Math.abs(n - whole.age[i]) < 0.02)); assert.ok(Math.abs(is.sex[1] - whole.sex[1]) < 0.015) }
})

test('no name is a man\u2019s in one land and a woman\u2019s in another, and nobody too young has a trade', () => {
  const men = new Set(NAMES.flatMap(n => n.m))
  assert.deepEqual(NAMES.flatMap(n => n.f).filter(n => men.has(n)), [])
  for (let i = 0; i < 300; i++) for (const p of townsfolk(rng(i), i % 9, 12)) {
    const { age, sex } = whoIs(p.variant)
    assert.ok(NAMES[i % 9][sex].includes(p.name.split(' ')[0]), p.name)
    assert.equal(p.name.includes(' the '), age !== 'teen', p.name)
    if (p.name.endsWith('the Elder')) assert.equal(age, 'old')
  }
})
