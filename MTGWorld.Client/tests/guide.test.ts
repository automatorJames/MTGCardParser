import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { FETCHES } from '../src/world/bounties/written.ts'
import { DAY } from '../src/world/day.ts'
import { letterOf } from '../src/world/factions/letter.ts'
import { postOf } from '../src/world/guardians/index.ts'
import { nextGoal } from '../src/world/guardians/next.ts'
import { deckOf, REGULARS } from '../src/world/rooms/regulars.ts'
import { Sim, type Snapshot } from '../src/world/sim.ts'
import { type Bounties, CIRCLE, type Held } from '../src/world/systems/bounties.ts'
import { voicesOf } from '../src/world/systems/voices.ts'
import { soulsIn } from '../src/world/talk/who.ts'
import type { Fans } from '../src/world/systems/fans.ts'
import { guideOf } from '../src/world/systems/guide.ts'
import { linksOf } from '../src/world/systems/links.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const fresh = () => new Sim(7, 4, worldSeven())
const indoors = (sim: Sim, town: number, door: number) => {
  const site = sim.world.sites.find(s => s.id === town)!
  sim.enterTown(site)
  sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && s.id === door)!)
}

test('in every card shop four sit down for a game, no two alike, by the names the server has their decks under', () => {
  const server = readFileSync(new URL('../../MTGWorld.Server/HallPlayers.cs', import.meta.url), 'utf8')
  for (const r of REGULARS) assert.ok(server.includes(`"${deckOf(r)}"`), r.name)
  const sim = fresh()
  for (const town of sim.world.sites.filter(s => s.kind === 'town').slice(0, 6)) {
    indoors(sim, town.id, 0)
    const seats = sim.area.sites.filter(s => typeof s.prompt === 'string' && s.prompt.startsWith('Ask '))
    assert.equal(seats.length, 4, town.name)
    sim.wants.length = 0
    for (const s of seats) s.act!(sim, s)
    const asked = sim.wants.map(w => (w as unknown as { with: { place: string; regular: number } }).with)
    assert.equal(new Set(asked.map(a => a.regular)).size, 4)
    assert.deepEqual(asked.map(a => a.place), [1, 2, 3, 4].map(chair => `hall/${town.id}/${chair}/${sim.day}`))
    assert.ok(sim.speech!.text.length)
    // The marshal says what it is all for.
    assert.equal(voicesOf(sim).sayable(sim, soulsIn(sim.world, town.id, 'hall')[0])[0].b.guardian, nextGoal(sim)!.guardian.name)
    sim.leave(); sim.leave()
  }
})

test('the next goal is the nearest guardian one can get to that stands, and once all have fallen there is none', () => {
  const sim = fresh(), seen = new Set<string>()
  for (let g = nextGoal(sim); g; g = nextGoal(sim)) {
    const post = postOf(g.guardian)
    assert.ok(!seen.has(post) && g.guardian.name && g.site.name)
    seen.add(post)
    sim.beaten.add(post)
  }
  assert.ok(seen.size >= 1)
})

test('a town in trouble writes who, where, for how long and what it is worth, for as long as it lasts', () => {
  const sim = fresh()
  assert.equal(letterOf(sim), null)
  for (let day = sim.day, i = 0; i < 400 && sim.day === day; i++) { sim.shield = 9; sim.time += DAY / 200; if (sim.encounter) sim.dismiss(false); sim.step(0.05, still) }
  const l = letterOf(sim)!, { threat } = linksOf(sim), all = l.lines.join(' ')
  assert.ok(all.includes(threat!.name) && /(north|south|east|west) of you/.test(all) && /day/.test(all) && /life/.test(all), all)
  assert.ok(!/[{}'"]/.test(all + l.closing), all)
  sim.beaten.add(l.key)
  assert.equal(letterOf(sim), null)
})

test('what has been said once stays said when the game is gone on with', () => {
  const sim = fresh()
  assert.ok(guideOf(sim).first('draft') && !guideOf(sim).first('draft'))
  const next = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) as Snapshot })
  assert.ok(guideOf(next).has('draft') && !guideOf(next).has('letter'))
})

test('a lost thing in the open is told of by the way to it until one is in its circle, and has somebody small sitting with it that sees it off', () => {
  const sim = fresh(), bounty = FETCHES.find(f => f.id === 'fire-trombone')!, all = sim.system<Bounties>('bounties'), fans = sim.system<Fans>('fans')
  sim.mobs.length = 0
  all.hold(sim, [{ id: 3, key: bounty.id, town: sim.world.sites.find(s => s.kind === 'town')!.id, townName: 'Elmstead', land: 0, ready: false, bounty, prize: { coins: 5, foil: false }, fits: null } satisfies Held])
  const s = all.spotOf(3)!
  assert.equal(s.inside, '')
  sim.shield = 99
  sim.teleport(s.x, s.y + CIRCLE + 3)
  sim.step(DT, still)
  assert.ok(!all.leadTo(sim, 3)!.here)
  assert.equal(fans.here.length, 1)
  const [{ who }] = fans.here
  sim.teleport(s.x, s.y + 2)
  sim.speech = null
  let furthest = 0
  until(sim, () => { furthest = Math.max(furthest, Math.hypot(who.x - s.x, who.y - s.y)); return false }, 8)
  assert.ok(all.leadTo(sim, 3)!.here)
  assert.ok(furthest < 2 && sim.actors.includes(who) && !sim.encounter, `${furthest}`)
  assert.ok(fans.here[0].said)
  // It is taken: whoever sat with it comes along for a while, and then goes its way.
  all.hold(sim, [])
  until(sim, () => false, 16)
  assert.ok(Math.hypot(who.x - sim.player.x, who.y - sim.player.y) < 3)
  sim.teleport(s.x, s.y + 8)
  until(sim, () => !fans.here.length, 10)
  assert.ok(!fans.here.length && !sim.actors.includes(who) && !sim.mobs.includes(who))
})
