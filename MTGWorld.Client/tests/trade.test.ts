import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { tileAt } from '../src/world/area.ts'
import { Sim } from '../src/world/sim.ts'
import { when } from '../src/world/shops/uses.ts'
import { collectorsOf } from '../src/world/systems/collectors.ts'
import { collectorOf, COLLECTORS, FRIEND, levelOf } from '../src/world/trade/collectors.ts'
import { missingWords, news, type Sign, signTitle, signWords, thanksWords } from '../src/world/trade/words.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }, LANDS = [0, 1, 2, 3, 4, 8]
const towns = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'town')

test('each collector lives in one town, the first of them near where the player begins, and the server knows them all', () => {
  const sim = new Sim(7, 4, worldSeven()), found = towns(sim).flatMap(t => { const c = collectorOf(sim.world, sim.home, t); return c ? [{ c, far: Math.hypot(t.x - sim.home.x, t.y - sim.home.y) }] : [] })
  assert.equal(found.length, COLLECTORS.length)
  assert.equal(new Set(found.map(f => f.c.key)).size, COLLECTORS.length)
  assert.ok(found.find(f => f.c === COLLECTORS[0])!.far < 110)
  const server = readFileSync(new URL('../../MTGWorld.Server/Shops/Collectors.cs', import.meta.url), 'utf8')
  for (const c of COLLECTORS) assert.ok(server.includes(`new("${c.key}", "${c.name}"`), c.key)
})

test('a collector stands in the square, and to speak to them is to look into their folder', () => {
  const sim = new Sim(7, 4, worldSeven())
  let met = 0
  for (const t of towns(sim)) {
    if (!collectorOf(sim.world, sim.home, t)) continue
    sim.enterTown(t)
    const { here } = collectorsOf(sim)
    assert.ok(here && !sim.area.blocked[tileAt(sim.area, here.who.x, here.who.y)])
    sim.wants.length = 0
    sim.visit(here.who)
    assert.ok(until(sim, () => sim.wants.length > 0, 20) < 20, t.name)
    const w = sim.wants[0]
    assert.ok(w.kind === 'open' && w.screen === 'collector' && (w.with as { who: string; town: number }).who === here.is.key && (w.with as { town: number }).town === t.id)
    // They are still there, and only once, when one comes out of a house.
    sim.enterHouse(sim.area.sites.find(s => s.kind === 'door')!); sim.leave()
    assert.equal(collectorsOf(sim).here?.who, here.who)
    assert.equal(sim.actors.filter(a => a.name === here.is.name).length, 1)
    // What they call out by themselves opens nothing.
    sim.wants.length = 0; sim.sinceReach = 5; here.who.said = 1
    sim.step(DT, still)
    assert.equal(sim.wants.length, 0)
    sim.leave()
    met++
  }
  assert.equal(met, COLLECTORS.length)
})

test('every collector has enough to say, and more of it to a friend', () => {
  for (const c of COLLECTORS) {
    assert.ok(c.hello.every(h => h.length >= 2) && c.thanks.length >= 3 && c.tales.length === FRIEND && c.gift.length > 20, c.name)
    assert.equal(new Set([...c.hello.flat(), ...c.thanks, ...c.tales, c.gift]).size, c.hello.flat().length + c.thanks.length + c.tales.length + 1)
  }
  assert.deepEqual([0, 1, 2, 4, 5, 9].map(levelOf), [0, 0, 1, 1, 2, 2])
})

test('a keeper has something to say of every price that stands out, and leaves no blanks', () => {
  const signs: Sign[] = [{ way: -1, why: 'plenty' }, { way: 1, why: 'scarce' }, { way: 1, why: 'sought' }, { way: -1, why: 'stale' }, { way: 1, why: 'season' }]
  const wares: Sign[] = [...signs, { way: 1, why: 'house' }, { way: -1, why: 'house' }], copies: Sign[] = [...signs, { way: 1, why: 'taste' }, { way: -1, why: 'ours' }]
  for (const land of LANDS) {
    for (let n = 0; n < 3; n++) {
      for (const s of wares) assert.ok(signWords(land, s, 'ware', n).length > 12 && signTitle(s, 'ware').length > 12, s.why)
      for (const s of copies) assert.ok(signWords(land, s, 'copy', n).length > 12, s.why)
      for (let season = 0; season < 4; season++) {
        const told = news(land, { taste: 'Walls', talk: { season, sought: 'Legends', stale: 'The Dark', rumor: { town: 5, name: 'Serra Angel' } }, missing: { name: 'Fog', pays: 20, copy: n ? 4 : null }, towns: [{ id: 5, name: 'Mill End' }], shelf: n === 2 ? ['Serra Angel'] : [], n })
        assert.equal(told.length, 7)
        for (const t of told) assert.ok(!/[{}]|undefined/.test(t) && t.length > 20, t)
        assert.match(told[0], /fog.*20|20.*fog/i)
        assert.match(told[2], /serra angel/i)
        assert.match(told[2], /mill end/i)
      }
    }
    assert.ok(!/\ba Icy/i.test(missingWords(land, { name: 'Icy Manipulator', pays: 20, copy: null }))); assert.ok(missingWords(land, { name: 'Fog', pays: 20, copy: null }).length > 20 && thanksWords(land).length > 20)
  }
})

test('a keeper hears only from towns with a store that one can get to', () => {
  const sim = new Sim(7, 4, worldSeven())
  sim.enterTown(towns(sim).filter(t => t.region === 4).sort((a, b) => Math.hypot(a.x - sim.home.x, a.y - sim.home.y) - Math.hypot(b.x - sim.home.x, b.y - sim.home.y))[0])
  const { near, day } = when(sim), { cell, w } = sim.world, cellOf = (id: number) => { const t = towns(sim).find(s => s.id === id)!; return cell![Math.floor(t.ey) * w + Math.floor(t.ex)] }
  assert.equal(day, sim.day)
  assert.ok(near.length > 0 && near.length <= 4 && near.every(n => n.id !== sim.town!.id))
  assert.ok(near.every(n => cellOf(n.id) === cellOf(sim.town!.id)), 'the gates are shut')
})
