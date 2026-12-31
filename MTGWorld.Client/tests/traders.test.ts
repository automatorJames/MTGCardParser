import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { Sim } from '../src/world/sim.ts'
import { reachOut } from '../src/world/sim/places.ts'
import { type Trading, tradersOf } from '../src/world/systems/traders.ts'
import { soulAt, type HallGame } from '../src/world/rooms/regulars.ts'
import { soulsIn, spotsBehind } from '../src/world/talk/who.ts'
import { filled, SHUT, TALK, tradersIn } from '../src/world/trade/traders.ts'
import { DT, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const towns = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'town')
const enter = (sim: Sim, spot: 'store' | 'hall') => sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && spotsBehind(s.id).includes(spot))!)

test('on some days nobody wants to trade, on others one or two, never whoever works there, and the same ones all day', () => {
  const world = worldSeven(), sim = new Sim(7, 4, world)
  for (const spot of ['store', 'hall'] as const) {
    const count = [0, 0, 0], who = new Set<string>()
    for (const t of towns(sim)) for (let day = 0; day < 20; day++) {
      const l = tradersIn(world, t.id, spot, day)
      assert.ok(l.every(s => s.nth > 0 && s.look === 'villager' && s.spot === spot) && new Set(l).size === l.length)
      assert.deepEqual(tradersIn(world, t.id, spot, day), l)
      count[l.length]++
      for (const s of l) who.add(s.id)
    }
    const all = count[0] + count[1] + count[2]
    assert.ok(count[0] / all > 0.28 && count[0] / all < 0.42 && count[2] / all > 0.12 && count[2] / all < 0.28, `${spot}: ${count}`)
    // Everybody has their turn.
    const could = towns(sim).flatMap(t => soulsIn(world, t.id, spot)).filter(s => s.nth > 0 && s.look === 'villager').length
    assert.ok(who.size > could * 0.85, `${who.size} of ${could}`)
  }
  assert.deepEqual(tradersIn(world, towns(sim)[0].id, 'inn', 3), [])
})

test('one goes up to somebody in a card shop to trade, until they have for the day', () => {
  let met = 0
  for (const t of towns(new Sim(7, 4, worldSeven())).slice(0, 14)) {
    const sim = new Sim(7, 4, worldSeven()), want = tradersIn(sim.world, t.id, 'store', sim.day), all = [...want, ...tradersIn(sim.world, t.id, 'hall', sim.day)]
    sim.enterTown(t); enter(sim, 'store')
    const me = tradersOf(sim)
    assert.deepEqual(me.here.map(a => a.soul).sort(), all.map(s => s.id).sort(), t.name)
    for (const { id } of want) {
      const a = me.wants(id)!
      sim.wants.length = 0; sim.sinceReach = 5; sim.target = a
      assert.equal(me.prompt!(sim), `Trade cards with ${a.name}`)
      sim.freeze = 0; reachOut(sim, undefined, a); sim.step(DT, still)
      const w = sim.wants.find(w => w.kind === 'open')
      if (!w) continue // Something of the player's own comes first, as a word of thanks.
      assert.ok(w.kind === 'open' && w.screen === 'trader' && (w.with as Trading).who === a.soul && (w.with as Trading).day === sim.day)
      met++
      // What they call out by themselves opens nothing.
      sim.wants.length = 0; sim.sinceReach = 5; a.said = 1; sim.step(DT, still)
      assert.equal(sim.wants.length, 0)
      me.finish(sim, a.soul!)
      assert.ok(!me.here.includes(a) && !me.wants(a.soul!) && a.lines.length === 0)
      // They have done so when one comes in again, and in a saved game.
      sim.leave(); enter(sim, 'store')
      assert.ok(!me.here.some(o => o.soul === a.soul))
      assert.ok((me.save!(sim) as { done: [string, number][] }).done.some(([id]) => id === a.soul))
    }
  }
  assert.ok(met >= 6, `${met}`)
})

test('whoever wants to trade of those at the tables can still be asked for a duel', () => {
  let met = 0
  for (const t of towns(new Sim(7, 4, worldSeven())).slice(0, 14)) {
    const sim = new Sim(7, 4, worldSeven()), want = tradersIn(sim.world, t.id, 'hall', sim.day), all = [...want, ...tradersIn(sim.world, t.id, 'store', sim.day)]
    sim.enterTown(t); enter(sim, 'hall')
    const me = tradersOf(sim)
    assert.deepEqual(me.here.map(a => a.soul).sort(), all.map(s => s.id).sort(), t.name)
    for (const a of me.here.filter(o => want.some(s => s.id === o.soul))) {
      sim.wants.length = 0; sim.target = a.serves!
      assert.equal(me.prompt!(sim), `Ask ${a.name} for a duel or a trade`)
      a.serves!.act!(sim, a.serves!)
      const w = sim.wants[0]
      assert.ok(w.kind === 'ask' && soulAt(w.with as HallGame) === a.soul && me.wants(soulAt(w.with as HallGame)) === a)
      met++
    }
  }
  assert.ok(met >= 6, `${met}`)
})

test('how they talk tells the shrewd from the easygoing, and it is never too long', () => {
  const server = readFileSync(new URL('../../MTGWorld.Server/Shops/Traders.cs', import.meta.url), 'utf8'), long = { theirs: 'Ambush Party', yours: 'Benalish Hero and Mons\u2019s Goblin Raiders', card: 'Mons\u2019s Goblin Raiders' }, seen = new Set<string>([SHUT])
  for (const [nature, talk] of Object.entries(TALK)) {
    assert.ok(server.includes(`new("${nature}", `), nature)
    for (const [key, lines] of Object.entries(talk)) for (const l of lines) {
      assert.ok(!seen.has(l), l); seen.add(l)
      const said = filled(l, long)
      assert.ok(said.length <= 178 && !/[{}]/.test(said) && !/gold/i.test(said), said)
      if (key === 'pitch') assert.ok(l.includes('{theirs}') && l.includes('{yours}'))
      if (key === 'add' || key === 'much') assert.ok(l.includes('{card}'))
    }
  }
})
