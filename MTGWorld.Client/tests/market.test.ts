import assert from 'node:assert/strict'
import { test } from 'node:test'
import { SOLID, tileAt } from '../src/world/area.ts'
import { DAY } from '../src/world/day.ts'
import { GUESTS, RUMORS, SELLERS } from '../src/world/market/cast.ts'
import { FAR, footing, LIGHT, NEAR, STALLS, windOf } from '../src/world/market/ground.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { appear } from '../src/world/robbers/fight.ts'
import { Sim } from '../src/world/sim.ts'
import { isMarketNight, marketOf } from '../src/world/systems/market.ts'
import type { Night } from '../src/world/systems/night.ts'
import { DT, until, worldSeven } from './field.ts'
import { walk } from './walker.ts'

const still = { x: 0, y: 0 }
/** On to when it is that hour next. */
const to = (sim: Sim, hour: number) => { sim.time += (((hour - sim.hour + 24) % 24) / 24) * DAY; sim.step(DT, still); sim.step(DT, still) }
/** World 7 on the day of its first market. */
function eve(): Sim {
  const sim = new Sim(7, 4, worldSeven())
  sim.step(DT, still)
  for (let i = 0; i < 4 && !marketOf(sim).next; i++) to(sim, 6.2)
  return sim
}

test('there is a market on the first or the second night, and then on one of every three', () => {
  for (let seed = 1; seed < 60; seed++) {
    const nights = Array.from({ length: 30 }, (_, i) => i + 1).filter(d => isMarketNight(seed, d))
    assert.ok(nights[0] <= 2, `seed ${seed}: ${nights}`)
    for (let d = 3; d < 30; d += 3) assert.equal(nights.filter(n => n >= d && n < d + 3).length, 1)
  }
})

test('every world has room for one near where it starts, off the road, and in reach', () => {
  for (let seed = 1; seed <= 12; seed++) {
    const sim = new Sim(seed, seed % 5, makeOverworld(seed)), m = marketOf(sim)
    for (let day = 1; day < 14; day++) {
      m.next = null
      m.dawn!(sim, day)
      if (!isMarketNight(seed, day)) { assert.equal(m.next, null); continue }
      const next = m.next as { x: number; y: number; town: string } | null
      assert.ok(next, `seed ${seed}, day ${day}: no room`)
      const a = sim.world, town = a.sites.find(s => s.name === next.town)!, far = Math.hypot(town.x - next.x, town.y - next.y)
      assert.ok(far >= NEAR - 1 && far <= FAR + 1, `${far}`)
      for (const k of footing(a, next)) assert.equal(a.blocked[k], 0)
      if (a.cell) assert.equal(a.cell[tileAt(a, next.x, next.y)], a.cell[tileAt(a, sim.player.x, sim.player.y)], 'behind a gate')
    }
  }
})

test('one is heard of wherever in the first land one is, woods and hills or not', () => {
  for (const [seed, color] of [[7, 4], [7, 2], [3, 1], [4, 3]]) {
    const world = seed === 7 ? worldSeven() : makeOverworld(seed), sim = new Sim(seed, color, world), m = marketOf(sim), day = [1, 2].find(d => isMarketNight(seed, d))!
    const mine = world.sites.filter(s => s.kind === 'town' && s.region === world.region[tileAt(world, sim.player.x, sim.player.y)])
    for (const town of mine) {
      if (world.cell && world.cell[tileAt(world, town.ex, town.ey + 0.5)] !== world.cell[tileAt(world, sim.home.x, sim.home.y + 2)]) continue
      sim.teleport(town.ex, town.ey + 1)
      m.next = null
      m.dawn!(sim, day)
      assert.ok(m.next, `seed ${seed}: nothing from ${town.name}`)
      assert.ok(Math.hypot(m.next.x - town.x, m.next.y - town.y) < 260, `seed ${seed}: ${Math.hypot(m.next.x - town.x, m.next.y - town.y)} from ${town.name}`)
    }
  }
})

test('it is told of at dawn, lit at dusk, and gone in the morning without a trace', () => {
  const sim = eve(), m = marketOf(sim), a = sim.world, next = m.next!, before = a.blocked.slice(), sites = a.sites.length
  assert.equal(m.since, null)
  assert.equal(m.marks!(sim).length, 1)
  to(sim, 21)
  assert.ok(m.since !== null)
  assert.equal(a.sites.length, sites + STALLS.length + 4)
  for (const k of footing(a, next)) assert.equal(a.blocked[k], SOLID)
  assert.ok(sim.mobs.some(x => x.look === 'threepence'))
  sim.time += DAY / 4; sim.step(DT, still)
  assert.ok(m.since !== null, 'still there at three in the morning')
  to(sim, 5.4)
  assert.equal(m.since, null)
  assert.deepEqual(a.blocked, before)
  assert.equal(a.sites.length, sites)
  assert.ok(![...sim.mobs, ...(sim.banished ?? [])].some(x => x.look === 'threepence'))
})

test('each stall can be walked up to, and does what it says', () => {
  const sim = eve(), m = marketOf(sim), next = m.next!
  sim.actors.splice(0)
  to(sim, 21)
  sim.player.x = next.x; sim.player.y = next.y + 5.5
  for (const s of STALLS) {
    const site = sim.world.sites.find(x => x.piece === `market ${s.key}`)!
    // Once round by the open side, as between two stalls there is no way through.
    walk(sim, next.x, next.y + 3.4, () => Math.hypot(sim.player.x - next.x, sim.player.y - next.y - 3.4) < 0.5, 12)
    assert.ok(walk(sim, site.ex, site.ey, () => sim.near === site, 15), `${s.key} can't be reached`)
    sim.wants.length = 0
    site.act!(sim, site)
    const want = sim.wants[0] as { kind: string; screen?: string; ask?: string; with: unknown }
    if (s.key === 'soup') { assert.equal(want.ask, 'soup'); assert.ok(sim.speech) }
    else assert.deepEqual([want.screen, want.with], ['nightmarket', { stall: s.key, night: next.night }])
  }
})

test('whoever has sent the creatures away still finds it kept', () => {
  const sim = eve(), here = () => sim.mobs.filter(x => x.look === 'threepence').length
  sim.peace(true)
  to(sim, 21)
  assert.equal(here(), 1)
  sim.peace(false); sim.step(DT, still); sim.peace(true); sim.step(DT, still)
  assert.equal(here(), 1)
  to(sim, 5.4)
  sim.peace(false)
  assert.equal(here(), 0)
})

test('soup mends the hearts', () => {
  const sim = eve(), night = sim.system<Night>('night')
  to(sim, 21)
  night.hearts = 1
  const pot = sim.world.sites.find(x => x.piece === 'market soup')!
  pot.act!(sim, pot)
  assert.equal(night.hearts, night.most)
})

test('nobody robs anybody in its light', () => {
  const sim = eve(), night = sim.system<Night>('night'), next = marketOf(sim).next!
  assert.ok(!night.safe(sim, next.x, next.y))
  to(sim, 21)
  sim.player.x = next.x; sim.player.y = next.y + 3.4
  assert.ok(night.safe(sim, next.x, next.y) && night.safe(sim, next.x + LIGHT - 0.2, next.y) && !night.safe(sim, next.x + LIGHT + 0.2, next.y))
  const hearts = night.hearts, r = appear(sim, night, 'crumpet', next.x + 3, next.y + 3.5)
  until(sim, () => r.doing === 'strike' || night.hearts < hearts, 20)
  assert.equal(night.hearts, hearts)
  assert.equal(night.robbers.filter(x => Math.hypot(x.a.x - next.x, x.a.y - next.y) < LIGHT - 1.5 && x.doing !== 'leave').length, 0)
})

test('it is kept with the game, and stands again when one comes back to it by night', () => {
  const sim = eve(), kept = JSON.parse(JSON.stringify(marketOf(sim).save!(sim))), next = marketOf(sim).next!
  const again = new Sim(7, 4, worldSeven())
  again.time = sim.time
  again.step(DT, still)
  marketOf(again).load!(again, kept)
  to(again, 23)
  assert.deepEqual(marketOf(again).next, next)
  assert.ok(marketOf(again).since !== null)
  // Left at a counter, it is there at once, and not only once one has stepped away from where the counter goes.
  const abel = again.world.sites.find(s => s.name === 'Honest Abel')!
  Object.assign(again.player, { x: abel.ex, y: abel.ey + 0.25 })
  const later = new Sim(7, 4, worldSeven())
  later.time = again.time
  later.step(DT, still)
  marketOf(later).load!(later, JSON.parse(JSON.stringify(marketOf(again).save!(again))))
  Object.assign(later.player, { x: again.player.x, y: again.player.y })
  later.step(DT, still); later.step(DT, still)
  assert.ok(marketOf(later).since !== null, 'gone from under the nose of whoever stood there')
})

test('its words are said once each, and point the right way', () => {
  const said = [...Object.values(SELLERS).flatMap(s => [...s.hello, ...s.sold, ...s.bare]), ...GUESTS.flatMap(g => g.lines), ...RUMORS]
  assert.equal(new Set(said).size, said.length)
  for (const s of said) { assert.ok(s.length < 130, s); assert.ok(!/['"]/.test(s), s) }
  assert.deepEqual([windOf({ x: 0, y: 0 }, { x: 0, y: -5 }), windOf({ x: 0, y: 0 }, { x: 5, y: 5 }), windOf({ x: 0, y: 0 }, { x: -5, y: 0 })], ['north', 'southeast', 'west'])
})
