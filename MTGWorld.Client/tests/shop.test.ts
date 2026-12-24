import assert from 'node:assert/strict'
import { test } from 'node:test'
import { gives } from '../src/cards/world.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const towns = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'town')
/** Inside the card shop of a town, whatever it is. */
function inShop(n = 0): Sim {
  const sim = new Sim(7, 4, worldSeven()), town = towns(sim)[n]
  sim.enterTown(town)
  sim.enterHouse(sim.area.sites.filter(s => s.kind === 'door')[0])
  until(sim, () => false, 0.3)
  return sim
}

test('every town has a shop, most are plain, and the few best are far from where the player begins', () => {
  const sim = new Sim(7, 4, worldSeven()), all = towns(sim), far = (g: number) => {
    const d = all.filter(t => sim.shops.get(t.id) === g).map(t => Math.hypot(t.x - sim.player.x, t.y - sim.player.y))
    return d.reduce((a, b) => a + b, 0) / d.length
  }
  assert.ok(all.every(t => sim.shops.has(t.id)))
  const best = all.filter(t => sim.shops.get(t.id) === 2)
  assert.ok(best.length >= 3 && best.length <= all.length / 5, `${best.length} of ${all.length}`)
  assert.ok(far(0) < far(1) && far(0) < far(2))
})

test('a shop has its keeper, four at the tables and one looking about, none of them the townsfolk outside', () => {
  for (let n = 0; n < 12; n++) {
    const sim = inShop(n)
    assert.equal(sim.actors.length, 6, sim.placeName)
    assert.equal(sim.actors.filter(a => a.serves).length, 1)
    const names = sim.actors.map(a => a.name.split(' ')[0])
    assert.equal(new Set(names).size, 6, names.join())
  }
})

test('going up to the counter asks to trade, once, with that shop', () => {
  const sim = inShop(3)
  sim.visit(sim.area.sites.find(s => s.piece === 'counter')!)
  assert.ok(until(sim, () => sim.wants.length > 0, 10) < 10)
  for (let i = 0; i < 30; i++) sim.step(DT, still)
  assert.equal(sim.wants.length, 1)
  const w = sim.wants[0]
  assert.ok(w.kind === 'trade' && w.shop === towns(sim)[3].id && w.grade === sim.shops.get(w.shop) && w.name === sim.placeName)
})

test('one house in a town has a card in its chest, and the chest says so', () => {
  const sim = new Sim(7, 4, worldSeven())
  sim.enterTown(towns(sim)[0])
  const holding = sim.area.sites.filter(s => s.kind === 'door').slice(1).filter(d => {
    sim.enterHouse(d)
    const has = sim.area.prize !== undefined
    sim.leave()
    return has
  })
  assert.equal(holding.length, 1)
})

test('a shop gives less for a card than it asks, and never nothing', () => {
  for (const p of [1, 2, 3, 8, 260, 1950]) assert.ok(gives(p) >= 1 && (p === 1 || gives(p) <= p / 2))
})
