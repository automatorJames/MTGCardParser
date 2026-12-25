import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ROBBERS_CAST } from '../src/world/robbers/cast.ts'
import { trophyOf } from '../src/world/ownshop/look.ts'
import type { Caller, OwnShop } from '../src/world/ownshop/types.ts'
import { rateAt } from '../src/world/ownshop/types.ts'
import { answerTo, greeting, newsLine, newsLines, worthTelling } from '../src/world/ownshop/words.ts'
import { GUARDIANS } from '../src/world/guardians/index.ts'
import { findPath } from '../src/world/path.ts'
import { Sim } from '../src/world/sim.ts'
import { ownShopOf, SHOPFRONT } from '../src/world/systems/ownshop.ts'
import { DT, until, worldSeven } from './field.ts'

const caller = (more: Partial<Caller> = {}): Caller => ({ seed: 41, creature: null, wants: 'buy', copy: 5, name: 'Fog', set: 'lea', foil: false, wear: 0, label: 0, worth: 10, yours: 12, theirs: 8, taste: false, restless: false, ...more })
const shopIn = (town: number, more: Partial<OwnShop> = {}): OwnShop => ({
  town, townName: 'Here', land: 4, name: 'The Bent Corner', emblem: 0, paint: 0, paper: 0, mat: null, trophies: [], cases: 1, spots: 12, guards: [], till: 0, standing: 50, charm: 0,
  shelf: [{ copy: 5, name: 'Fog', color: 4, price: 12, label: 0, days: 0, known: false }], rush: null, news: [], caller: null, sales: 0, earned: 0, ...more,
})
/** Before the shop at the end of a town's street. */
function atFront(n = 0) {
  const sim = new Sim(7, 4, worldSeven()), town = sim.world.sites.filter(s => s.kind === 'town')[n]
  sim.enterTown(town)
  return { sim, town, front: sim.area.sites.find(s => s.id === SHOPFRONT)! }
}
/** Behind the counter of one's own. */
function inside() {
  const { sim, town, front } = atFront(), own = ownShopOf(sim)
  own.agree(sim, shopIn(town.id))
  sim.enterHouse(front)
  sim.wants = []
  return { sim, town, own }
}

test('every town has a shop for sale that one can walk to, and only its owner gets in', () => {
  const towns = worldSeven().sites.filter(s => s.kind === 'town').length
  for (let n = 0; n < towns; n++) {
    const { sim, town, front } = atFront(n), own = ownShopOf(sim), { start } = sim.area
    assert.equal(front.kind, 'shopfront')
    const way = findPath(sim.area, start.x, start.y, front.ex, front.ey), end = way[way.length - 1]
    assert.ok(end && Math.hypot(end.x - front.ex, end.y - front.ey) < 0.8, town.name)
    own.agree(sim, null)
    assert.equal(front.name, 'Shop for Sale')
    Object.assign(sim.player, { x: front.ex, y: front.ey })
    sim.visit(front)
    until(sim, () => sim.wants.length > 0, 2)
    assert.deepEqual(sim.wants[0], { kind: 'open', screen: 'owndeed', with: { town: town.id, name: town.name, land: town.region } })
    own.agree(sim, shopIn(town.id))
    assert.equal(front.name, 'The Bent Corner')
    sim.enterHouse(front)
    assert.equal(sim.area.plan, 'own shop'); assert.equal(sim.placeName, 'The Bent Corner')
  }
})

test('one can get at everything in the shop, and behind the counter', () => {
  const { sim } = inside(), { start } = sim.area
  for (const s of sim.area.sites) {
    const way = findPath(sim.area, start.x, start.y, s.ex, s.ey), end = way[way.length - 1]
    assert.ok(end && Math.hypot(end.x - s.ex, end.y - s.ey) < 0.35, s.name)
  }
})

test('nobody is asked for until one stands behind the counter; then they come in, look, walk up, wait, and are seen out', () => {
  const { sim, town, own } = inside()
  until(sim, () => false, 8)
  assert.equal(sim.wants.length, 0)
  Object.assign(sim.player, { x: 9.1, y: 3.4 })
  until(sim, () => sim.wants.length > 0, 6)
  assert.deepEqual(sim.wants[0], { kind: 'ask', ask: 'ownshop-next' })
  own.agree(sim, shopIn(town.id, { caller: caller() }))
  assert.equal(sim.actors.length, 1); assert.equal(own.waiting(sim), null)
  assert.ok(until(sim, () => !!own.waiting(sim), 20) < 20)
  assert.match(sim.speech!.text, /Fog/)
  // Told of the same one again, there is still only the one.
  own.agree(sim, shopIn(town.id, { caller: caller({ theirs: 10 }) }))
  assert.equal(sim.actors.length, 1); assert.equal(own.waiting(sim)!.theirs, 10)
  sim.wants = []
  sim.visit(sim.area.sites.find(s => s.piece === 'own counter')!)
  until(sim, () => sim.wants.length > 0, 3)
  assert.deepEqual(sim.wants[0], { kind: 'open', screen: 'owncaller' })
  // The right button, pointed at whoever waits there, serves them too.
  sim.wants = []
  until(sim, () => false, 0.6)
  const who = sim.actors[0], aim = Math.atan2(who.y - sim.player.y, who.x - sim.player.x)
  sim.step(DT, { x: 0, y: 0, aim })
  sim.act(aim, who.serves)
  until(sim, () => sim.wants.length > 0, 3)
  assert.deepEqual(sim.wants[0], { kind: 'open', screen: 'owncaller' })
  own.agree(sim, shopIn(town.id))
  assert.equal(own.waiting(sim), null)
  assert.ok(until(sim, () => !sim.actors.length, 20) < 20)
})

test('whoever isn\u2019t served leaves by themselves, and creatures come as well as people', () => {
  const { sim, town, own } = inside()
  own.agree(sim, shopIn(town.id, { caller: caller({ creature: 'Grizzly Bears', wants: 'sell' }) }))
  assert.equal(sim.actors[0].name, 'Grizzly Bears')
  until(sim, () => !!own.waiting(sim), 20)
  assert.ok(until(sim, () => !sim.actors.length, 120) < 120)
  sim.leave()
  assert.equal(sim.area.kind, 'town')
  sim.step(DT, { x: 0, y: 0 })
})

test('while a new set is out they come to the counter at least half as often again', () => {
  const served = (rush: OwnShop['rush']) => {
    const { sim, town, own } = inside(), shop = (more: Partial<OwnShop> = {}) => shopIn(town.id, { rush, ...more })
    own.agree(sim, shop())
    Object.assign(sim.player, { x: 9.1, y: 3.4 })
    let n = 0, called = -99
    until(sim, () => {
      // The server's part: nobody new until so long after the last (OwnShop/Custom.cs).
      if (sim.wants.some(w => w.kind === 'ask' && w.ask === 'ownshop-next') && sim.time - called >= (rush ? 8 : 20)) { called = sim.time; own.agree(sim, shop({ caller: caller({ seed: 40 + n, wants: 'talk' }) })) }
      sim.wants = []
      if (own.waiting(sim)) { n++; called = sim.time; own.agree(sim, shop()) }
      return false
    }, 240)
    return n
  }
  const usual = served(null), rush = served({ set: 'arn', minutes: 40 })
  assert.ok(rush >= usual * 1.5, `${usual} on other days and ${rush} in a rush`)
})

test('everything there is to tell is told in a line, with nothing left open in it', () => {
  const kinds = ['sold', 'above', 'rush', 'poor', 'dear', 'bare', 'fake', 'worn', 'back fake', 'back worn', 'burgled', 'burgled card', 'foiled lock', 'foiled dog', 'foiled dragon', 'others']
  for (const kind of kinds) for (let seed = 1; seed < 60; seed++) for (const creature of [null, 'Grizzly Bears', 'Tor Wauki']) {
    const line = newsLine({ kind, seed, creature, card: 'Fog', coins: seed, with: ROBBERS_CAST[0].key, count: 7 })
    assert.doesNotMatch(line, /[{}]|undefined|null/); assert.match(line, /^[A-Z\u201c0-9]/); assert.ok(line.length < 190, line)
  }
  const eight = newsLines(Array.from({ length: 8 }, () => ({ kind: 'sold', seed: 3, creature: null, card: 'Fog', coins: 4, with: null, count: 1 })))
  assert.equal(new Set(eight).size, 8)
  // Nobody hears of the same turnip twice: those who bought nothing are told of in each way once, and the rest are counted.
  const news = (kind: string, n: number, count = 1) => Array.from({ length: n }, (_, i) => ({ kind, seed: i, creature: null, card: 'Fog', coins: 4, with: null, count }))
  const busy = worthTelling([...news('poor', 9), ...news('sold', 2), ...news('others', 1, 9)])
  assert.equal(newsLines(busy).filter(l => l.includes('turnip')).length, 1)
  assert.deepEqual(busy.map(n => n.kind), ['poor', 'poor', 'poor', 'poor', 'poor', 'sold', 'sold', 'others'])
  assert.equal(busy[7].count, 13); assert.equal(busy[7].coins, 4)
  assert.match(newsLine({ kind: 'sold', seed: 0, creature: null, card: 'Fog', coins: 4, with: null, count: 1 }), /^A baker, floury, bought Fog/)
  for (const wants of ['buy', 'sell', 'talk'] as const) for (let seed = 0; seed < 40; seed++) assert.doesNotMatch(greeting(caller({ wants, seed, taste: seed % 2 === 0 })), /[{}]/)
  for (const said of ['deal', 'half', 'yielded', 'pack', 'closer', 'more', 'last', 'left', 'gone', 'fake', 'worn']) for (const sells of [false, true]) assert.doesNotMatch(answerTo(said, 5, 9, sells), /[{}]|undefined/)
})

test('a flattering label is a higher rate, and every guardian and every dungeon can be hung on the wall', () => {
  assert.equal(rateAt(29, 4, 0), 100); assert.equal(rateAt(40, 2, 2), 40)
  for (const g of GUARDIANS) assert.equal(trophyOf(`guardian/${g.key}`)!.name, g.name)
  for (const k of ['crypt', 'library', 'catacomb', 'foundry', 'cellar', 'archive']) assert.ok(trophyOf(`dungeon/${k}`), k)
  assert.equal(trophyOf('dungeon/kitchen'), null)
})
