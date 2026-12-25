import assert from 'node:assert/strict'
import { test } from 'node:test'
import { openPass, type Territory, tileAt } from '../src/world/area.ts'
import { DAY } from '../src/world/day.ts'
import { held, holder, limitOf } from '../src/world/factions/board.ts'
import { roamers, sideOf } from '../src/world/factions/folk.ts'
import * as WORDS from '../src/world/factions/words.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { type Actor, Sim, type Snapshot } from '../src/world/sim.ts'
import { castleFell, realm, VEIL } from '../src/world/systems/territories.ts'
import { HOLDS, landsOpen, linksOf, linkTown } from '../src/world/systems/links.ts'
import { tidingsOf } from '../src/world/systems/tidings.ts'
import { voicesOf } from '../src/world/systems/voices.ts'
import { LINES } from '../src/world/talk/lines.ts'
import { soulsIn } from '../src/world/talk/who.ts'

const still = { x: 0, y: 0 }
const game = (from?: Snapshot, seed = 7) => new Sim(seed, 4, makeOverworld(seed), { from })
const again = (sim: Sim) => game(JSON.parse(JSON.stringify(sim.snapshot())) as Snapshot)
/** Goes on to a little past the next dawn, meeting nobody. */
function sleep(sim: Sim) {
  const day = sim.day
  for (let i = 0; i < 400 && sim.day === day; i++) { sim.shield = 9; sim.time += DAY / 200; if (sim.encounter) sim.dismiss(false); sim.step(0.05, still) }
  for (let i = 0; i < 80; i++) { sim.shield = 9; if (sim.encounter) sim.dismiss(false); sim.step(0.05, still) }
}
const beat = (sim: Sim, foe: Actor) => { sim.encounter = { foe, how: 'challenge', left: 1, dueling: true }; sim.dismiss(true) }
const lands = (sim: Sim, t: Territory) => { const n = new Map<number, number>(); sim.world.territory!.forEach((id, k) => { if (id === t.id) n.set(sim.world.region[k], (n.get(sim.world.region[k]) ?? 0) + 1) }); return n }

test('when a patch changes hands the ground, the castle and those who roam there do too, and the gates stay open', () => {
  const sim = game(), pass = sim.world.sites.find(s => s.pass)!
  openPass(sim.world, pass.id)
  let taken = 0
  for (let i = 0; i < 24; i++) {
    const before = { ...realm(sim).board.owners }
    sleep(sim)
    const { board } = realm(sim)
    for (const t of sim.world.territories!) {
      assert.equal(t.owner, holder(board, t))
      if (t.heart || before[t.id] === board.owners[t.id]) continue
      taken++
      assert.deepEqual([...lands(sim, t).keys()], [t.owner], 'all of its ground is of one color')
      const folk = roamers(sim, t.id)
      assert.ok(folk.length >= 3 && folk.filter(a => sideOf(a) === t.owner).length >= folk.length - 1, `${folk.map(sideOf)} on ${t.owner}`)
      assert.ok(sim.world.props.filter(p => sim.world.territory![tileAt(sim.world, p.x, p.y)] === t.id).every(p => p.region === t.owner))
      assert.ok(sim.world.changes!.some(c => c.id === t.id))
    }
  }
  assert.ok(taken >= 3, `${taken} in 24 days`)
  assert.ok(!pass.pass!.closed && pass.pass!.bars.every(k => !sim.world.blocked[k]))
  // And all of it is so when the game is gone on with.
  const next = again(sim)
  assert.deepEqual(next.world.territories!.map(t => t.owner), sim.world.territories!.map(t => t.owner))
  assert.deepEqual(next.world.region, sim.world.region)
  assert.deepEqual(realm(next).board, realm(sim).board)
  assert.deepEqual(tidingsOf(next).all, tidingsOf(sim).all)
})

test('there is news every dawn, and none of it with a blank left in it', () => {
  const sim = game()
  for (let i = 0; i < 20; i++) {
    const day = sim.day
    let seen = null as ReturnType<typeof tidingsOf>['telling']
    while (sim.day === day) { sim.shield = 9; sim.time += DAY / 200; if (sim.encounter) sim.dismiss(false); sim.step(0.05, still) }
    seen = tidingsOf(sim).telling
    assert.equal(seen?.dawn, sim.day)
    for (const p of seen!.pieces) assert.ok(p.text.length > 8 && !/[{}]|undefined|the The/.test(p.text), p.text)
  }
})

test('all that can be said has only blanks that are filled, in American spelling', () => {
  const known = new Set(['place', 'by', 'from', 'town', 'foe', 'days', 'n']), all: string[] = []
  const walk = (o: unknown) => { if (typeof o === 'string') all.push(o); else if (o && typeof o === 'object') Object.values(o).forEach(walk) }
  walk(Object.fromEntries(Object.entries(WORDS).filter(([, v]) => typeof v !== 'function')))
  assert.ok(all.length > 75)
  assert.equal(new Set(all.filter(s => s.length > 20)).size, all.filter(s => s.length > 20).length, 'nothing is said twice')
  for (const s of all) { for (const [, k] of s.matchAll(/\{(\w+)\}/g)) assert.ok(known.has(k), s); assert.ok(!/colour|neighbour|grey\b/.test(s), s) }
})

test('hunting out a patch empties it, and a stronger neighbor has it two days later', () => {
  const sim = game(), t = sim.world.territories![7], { board } = realm(sim), was = holder(board, t), k = limitOf(t)
  for (let i = 0; i < k; i++) {
    let foe = roamers(sim, t.id)[0]
    if (!foe) { sim.spawn('roam', t.x + 0.5, t.y + 0.5, 1); foe = sim.mobs[sim.mobs.length - 1] }
    beat(sim, foe)
  }
  assert.ok(board.quiet[t.id])
  for (let i = 0; i < 60; i++) { sim.shield = 9; sim.step(0.05, still) }
  assert.equal(roamers(sim, t.id).length, 0, 'there is nobody left')
  sleep(sim)
  assert.equal(roamers(sim, t.id).length, 0, 'nor is there the next morning')
  sleep(sim)
  const folk = roamers(sim, t.id), side = board.guests[t.id].of
  assert.notEqual(side, was)
  assert.ok(folk.length >= 3 && folk.every(a => sideOf(a) === side), `${folk.map(sideOf)}`)
  assert.ok(roamers(again(sim), t.id).every(a => sideOf(a) === side), 'they are there after a pause too')
})

test('the land changes behind a veil when the player is there to see it, and at once when not', () => {
  const sim = game(), castle = sim.world.sites.find(s => s.kind === 'castle')!, t = sim.world.territories![castle.territory! - 1]
  sim.teleport(castle.ex, castle.ey + 2)
  castleFell(sim, castle)
  const day = sim.day, was = t.owner
  while (sim.day === day) { sim.shield = 9; sim.time += DAY / 200; if (sim.encounter) sim.dismiss(false); sim.step(0.05, still) }
  assert.ok(realm(sim).veil && t.owner === was && holder(realm(sim).board, t) !== was)
  for (let s = 0; s < VEIL.open + 0.2; s += 0.05) { sim.step(0.05, still); assert.ok(!sim.encounter) }
  assert.ok(!realm(sim).veil && t.owner !== was)
})

test('a town in trouble that is helped is a friend, and one that is left to it is not', () => {
  const sim = game(), l = linksOf(sim)
  sleep(sim)
  const first = l.threat!, town = sim.world.sites.find(s => s.id === first.town)!
  assert.ok(first && first.due === sim.day + HOLDS && first.strength <= 2, 'and the first of them is no dragon')
  assert.ok(landsOpen(sim).has(sim.world.cell![tileAt(sim.world, town.x, town.y)]), 'one can get there')
  const foe = again(sim).mobs.find(a => a.post === first.key)!
  assert.ok(foe && Math.hypot(foe.x - town.ex, foe.y - town.ey) < 5 && foe.traits!.behavior === 'guard')
  assert.ok(!sim.world.blocked[tileAt(sim.world, foe.x, foe.y)])
  // One can still walk in past it.
  sim.teleport(town.ex, town.ey + 0.2)
  sim.step(0.05, still)
  assert.equal(sim.guard, null)
  beat(sim, sim.mobs.find(a => a.post === first.key)!)
  sim.step(0.05, still)
  assert.ok(l.towns.has(town.id) && !l.threat)
  // The folk of the town know of it, and speak of that before all else.
  const voices = voicesOf(sim), folk = soulsIn(sim.world, town.id, 'street')
  assert.ok(folk.every(s => voices.sayable(sim, s)[0].lines === LINES.savedHere))
  // Trouble comes again, and to those with a link too; nobody goes.
  for (const s of sim.world.sites) if (s.kind === 'town') linkTown(sim, s.id)
  const many = l.towns.size
  for (let i = 0; i < 40 && l.towns.size === many; i++) { sleep(sim); if (l.threat) assert.ok(l.threat.due > sim.day) }
  assert.equal(l.towns.size, many - 1)
  assert.equal(l.lost.size, 1)
  assert.ok(!sim.mobs.some(a => a.post?.startsWith('attacker/')))
  const [lost] = l.lost
  // The server hasn't heard yet, and then it has.
  l.agree(sim, { towns: [...l.towns.keys(), lost].map(town => ({ town, how: 'helped' })), threat: null })
  assert.ok(!l.towns.has(lost))
  l.agree(sim, { towns: [{ town: lost === town.id ? [...l.towns.keys()][0] : town.id, how: 'bounty' }], threat: null })
  assert.equal(l.towns.size, 1)
  assert.equal(l.lost.size, 0)
})

test('a threat beaten while the page was closed is beaten when it is opened', () => {
  const sim = game(), l = linksOf(sim)
  sleep(sim)
  const { key, town } = l.threat!
  l.agree(sim, { towns: [], threat: { key, done: false } })
  assert.ok(l.threat)
  l.agree(sim, { towns: [{ town, how: 'defended' }], threat: { key, done: true } })
  sim.step(0.05, still)
  assert.ok(!l.threat && l.towns.has(town) && !sim.mobs.some(a => a.post === key))
})

test('fifty days of a game in which nobody does anything go by without trouble', () => {
  for (const seed of [3, 12]) {
    const sim = game(undefined, seed), many = sim.mobs.length
    for (let i = 0; i < 50; i++) { sleep(sim); for (const c of [0, 1, 2, 3, 4]) assert.ok(held(realm(sim).board, c) >= 1) }
    assert.ok(sim.mobs.length > many * 0.8 && sim.mobs.length < many * 1.25, `${many} and then ${sim.mobs.length}`)
    assert.ok(JSON.stringify(sim.snapshot()).length < 30000)
  }
})
