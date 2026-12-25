import assert from 'node:assert/strict'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { hourAt } from '../src/world/day.ts'
import { slept, UP } from '../src/world/robbers/inn.ts'
import { HOST_SAYS } from '../src/world/rooms/inn.ts'
import { DWELLINGS } from '../src/world/rooms/dwellings.ts'
import { Sim } from '../src/world/sim.ts'
import { keeperOf, storeOf } from '../src/world/shops/stores.ts'
import { wordOn } from '../src/world/shops/words.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }, LANDS = [0, 1, 2, 3, 4, 5, 6, 7, 8]
const towns = (sim: Sim, land: number) => sim.world.sites.filter(s => s.kind === 'town' && s.region === land)
function inside(land: number, nth: number, door: number): Sim {
  const sim = new Sim(7, 4, worldSeven())
  sim.enterTown(towns(sim, land)[nth])
  sim.enterHouse(sim.area.sites.filter(s => s.kind === 'door')[door])
  until(sim, () => false, 0.3)
  return sim
}
/** Goes up to each thing in the room and uses it, and says which couldn't be. */
function unreached(sim: Sim): string[] {
  return sim.area.sites.filter(s => s.kind === 'thing').filter(t => {
    sim.speech = null; sim.sinceReach = 9; sim.wants.length = 0
    sim.visit(t)
    const done = until(sim, () => sim.speech?.of === t || sim.wants.length > 0, 14) < 14
    sim.step(DT, still)
    return !done
  }).map(t => `${sim.placeName}: ${t.name}`)
}

for (const land of LANDS) test(`everything in the stores of land ${land} can be gone up to and used`, () => {
  for (let nth = 0; nth < Math.min(2, towns(new Sim(7, 4, worldSeven()), land).length); nth++) assert.deepEqual(unreached(inside(land, nth, 0)), [])
})

test('everything in an inn and in each sort of house can be gone up to and used', () => {
  // Not in the first town, which has a gallery for a chapel.
  for (let door = 1; door < 7; door++) assert.deepEqual(unreached(inside(door % 5, 1, door)), [])
})

for (const land of LANDS) test(`everything in the inn, the duelists\u2019 hall, the elder\u2019s house and the smithy of land ${land} can be gone up to and used`, () => { for (const door of [1, 2, 3, 4]) assert.deepEqual(unreached(inside(land, 0, door)), []) })

test('no two cottages of a town are alike, nor of a land but for one with more than there are kinds, and everything in each kind can be gone up to and used', () => {
  const seen = new Set<string>()
  for (const land of LANDS) {
    const count = towns(new Sim(7, 4, worldSeven()), land).length, here: string[] = []
    for (let nth = 0; nth < count; nth++) for (const door of [6, 7]) {
      const sim = inside(land, nth, door); here.push(sim.area.plan!)
      if (!seen.has(sim.area.plan!)) { seen.add(sim.area.plan!); assert.deepEqual(unreached(sim), []); assert.equal(sim.actors.length, 1) }
    }
    assert.equal(new Set(here).size, Math.min(here.length, DWELLINGS.length), here.join())
  }
  assert.equal(seen.size, DWELLINGS.length)
})

test('nobody stands in a wall, but for keepers behind their counters and those sitting down', () => {
  for (const land of LANDS) for (let door = 1; door < 7; door++) {
    const sim = inside(land, 0, door)
    assert.ok(!sim.area.blocked[tileAt(sim.area, sim.player.x, sim.player.y)])
    for (const a of sim.actors) if (a.stays === undefined) assert.ok(!sim.area.blocked[tileAt(sim.area, a.x, a.y)], `${sim.placeName}: ${a.name}`)
  }
})

test('no two stores of a land have one name, layout and color, and every keeper has ten things to say and more', () => {
  for (const land of LANDS) {
    const sim = new Sim(7, 4, worldSeven()), of = towns(sim, land).map(t => storeOf(sim.world, t)), keepers = towns(sim, land).map(t => { sim.enterTown(t); const k = keeperOf(sim); sim.leave(); return k })
    assert.equal(new Set(of.map(o => o.name)).size, of.length, of.map(o => o.name).join())
    if (of.length > 1) assert.notEqual(of[0].way, of[1].way)
    assert.equal(new Set(keepers.map(k => k.name)).size, keepers.length, keepers.map(k => k.name).join())
    for (const k of keepers) assert.ok(new Set(k.lines).size >= 10, k.name)
  }
  assert.ok(HOST_SAYS.length >= 10)
})

test('a word about a card is always the same, and has its name in it if any', () => {
  const wall = { name: 'Wall of Wood', types: ['Creature'], typeLine: 'Creature — Wall', colors: ['G'], manaValue: 1 }
  assert.equal(wordOn(wall), wordOn(wall))
  assert.ok(!wordOn(wall).includes('{n}'))
})

test('one asks for a room at the bar, and sleeps till the next morning, whenever that is done', () => {
  const sim = inside(4, 0, 1), dawns: number[] = []
  sim.systems.push({ dawn: (_, day) => { dawns.push(day) } } as (typeof sim.systems)[number])
  sim.visit(sim.area.sites.find(s => s.piece === 'inn bar')!)
  assert.ok(until(sim, () => sim.wants.length > 0, 10) < 10)
  const w = sim.wants[0]
  assert.ok(w.kind === 'open' && w.screen === 'inn')
  for (const late of [0, 200, 300, 400, 100]) {
    sim.time += late
    const before = sim.time, day = sim.day
    slept(sim); sim.step(DT, still)
    assert.ok(sim.time > before && sim.time - before <= 601)
    assert.ok(Math.abs(hourAt(sim.time) - UP) < 0.1)
    assert.equal(sim.day, day + 1)
  }
  assert.equal(dawns.length, 5)
})
