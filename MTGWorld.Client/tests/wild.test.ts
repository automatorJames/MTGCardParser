import assert from 'node:assert/strict'
import { test } from 'node:test'
import { BEASTS, paintBeast } from '../src/art/bestiary.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { type Actor, Sim } from '../src/world/sim.ts'
import { act } from '../src/world/sim/blow.ts'
import type { Maps } from '../src/world/systems/maps.ts'
import { pitch } from '../src/sound/noises/wild.ts'
import { SINGING, type Stones, tuneOf } from '../src/world/systems/stones.ts'
import { promptOf } from '../src/world/places/index.ts'
import { type Cats, catsOf } from '../src/world/systems/cats.ts'
import { COATS, townCats } from '../src/world/wild/cats.ts'
import { dismiss, meet } from '../src/world/sim/meeting.ts'
import type { Gone } from '../src/world/systems/away.ts'
import type { Shiny } from '../src/world/systems/shiny.ts'
import { type Away, namesOf, NOTHING, tell, type Wild, wayTo } from '../src/world/wild/told.ts'
import { DT, field, gap, until, worldSeven } from './field.ts'

// Surprises on the road: where they are and how they go about (src/world/wild). What is won is the server's (WildTests.cs).

const wild = (x: Partial<Wild>): Wild => ({ ...NOTHING, ...x })
const having = (id: number, creature = 'Craw Wurm', more: Partial<Away> = {}): Away => ({ id, creature, foe: `the ${creature}`, strength: 3, shiny: false, cards: [{ id: 5, name: 'Shivan Dragon', set: 'lea', foil: false, flaw: null, wear: 3, grade: 'Near mint', worth: 90 }], ...more })
const by = <T>(sim: Sim, name: string) => sim.systems.find(s => s.name === name) as T
const wait = (sim: Sim, seconds: number) => { for (let t = 0; t < seconds; t += DT) sim.step(DT, { x: 0, y: 0 }) }

test('every creature has a shiny look in other colors, of the same shape', () => {
  for (const k of ROSTER) assert.ok(k.look in BEASTS, k.look)
  for (const look of [...new Set(ROSTER.map(k => k.look))].filter(l => l in BEASTS).slice(0, 60)) {
    const a = paintBeast(look, 'front', 0), b = paintBeast(`shiny/${look}`, 'front', 0)
    let inked = 0, other = 0
    for (let k = 0; k < a.data.length; k += 4) {
      assert.equal(a.data[k + 3] > 0, b.data[k + 3] > 0, look)
      if (!a.data[k + 3] || Math.max(a.data[k], a.data[k + 1], a.data[k + 2]) < 70) continue
      inked++
      if (Math.abs(a.data[k] - b.data[k]) + Math.abs(a.data[k + 1] - b.data[k + 1]) + Math.abs(a.data[k + 2] - b.data[k + 2]) > 30) other++
    }
    assert.ok(other > inked * 0.5, `${look}: ${other} of ${inked}`)
  }
})

test('a shiny creature is out of sight at first, keeps within reach, and is gone when the server says so', () => {
  const sim = field(), s = by<Shiny>(sim, 'shiny')
  wait(sim, 3)
  assert.equal(s.who, null)
  tell(sim, wild({ shiny: 3 }))
  wait(sim, 0.1)
  const a = s.who!
  assert.ok(sim.mobs.includes(a) && gap(sim, a) >= 25 && gap(sim, a) < 90)
  assert.equal(a.post, 'shiny/3')
  assert.match(a.name, /^Shiny /)
  assert.match(sim.notice ?? 'glitters', /glitters/)
  sim.player.x = sim.player.safeX = 200.5
  sim.player.y = sim.player.safeY = 200.5
  wait(sim, 18)
  assert.ok(s.who !== a && gap(sim, s.who!) < 90 && !sim.mobs.includes(a))
  meet(sim, s.who!, 'caught')
  const want = sim.wants.at(-1)!
  assert.ok(want.kind === 'ante' && want.place === 'shiny/3')
  dismiss(sim, true)
  wait(sim, 2)
  assert.ok(!sim.mobs.some(m => m.post?.startsWith('shiny/')))
})

test('whoever won a card is marked on the map, stays where it was in another sitting, and is no more once beaten', () => {
  const sim = new Sim(7, 4, worldSeven()), g = by<Gone>(sim, 'away')
  tell(sim, wild({ away: [having(8), having(9, 'Llanowar Elves')] }))
  wait(sim, 1.2)
  const marks = g.marks!(sim)
  assert.deepEqual(marks.map(m => m.label), ['Has your Shivan Dragon', 'Has your Shivan Dragon'])
  const a = g.who.get(8)!
  assert.equal(a.traits!.deck, 'Craw Wurm')
  assert.ok(gap(sim, a) > 20)
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }), h = by<Gone>(again, 'away')
  tell(again, wild({ away: [having(8)] }))
  wait(again, 1)
  assert.deepEqual([h.marks!(again)[0].x, h.marks!(again)[0].y], [marks[0].x, marks[0].y])
  meet(sim, a, 'caught')
  dismiss(sim, true)
  wait(sim, 1.2)
  assert.deepEqual(g.marks!(sim).length, 1)
  assert.ok(!sim.mobs.some(m => m.post === 'away/8'))
})

test('one that wins again makes off and turns up elsewhere, and one with a face of its own keeps it', () => {
  const sim = field(), g = by<Gone>(sim, 'away')
  const foe = { ...sim.player, id: 999, name: 'Somebody', look: 'goblin', traits: { behavior: 'ambush', deck: 'Craw Wurm', strength: 2, life: 18, size: 1 }, mood: 'chase' } as unknown as Actor
  sim.mobs.push(foe)
  meet(sim, foe, 'caught')
  dismiss(sim, false)
  tell(sim, wild({ away: [having(4)] }))
  wait(sim, 1)
  const a = g.who.get(4)!
  assert.deepEqual([a.name, a.look], ['Somebody', 'goblin'])
  a.x = sim.player.x + 1; a.y = sim.player.y
  meet(sim, a, 'caught')
  dismiss(sim, false)
  assert.ok(until(sim, () => !sim.mobs.includes(a), 12) < 12)
  wait(sim, 1)
  const b = g.who.get(4)!
  assert.ok(b !== a && b.name === 'Somebody' && gap(sim, b) > 20)
})

test('a way is told by its name', () => {
  const o = { x: 0, y: 0 }
  assert.deepEqual([[5, 0], [0, 5], [-5, 0], [0, -5], [4, -4], [-3, 3]].map(([x, y]) => wayTo(o, { x, y })), ['east', 'south', 'west', 'north', 'northeast', 'southwest'])
})

test('a torn map leads to a spot that is told from a place, and three digs there bring it up', () => {
  const sim = new Sim(7, 4, worldSeven()), m = by<Maps>(sim, 'maps')
  tell(sim, wild({ scraps: [{ id: 2, card: 'Fear' }] }))
  wait(sim, 1)
  const at = m.at.get(2)!, from = sim.world.sites.find(s => s.name === at.from)!
  assert.ok(Math.abs(Math.hypot(from.x - at.x, from.y - at.y) - at.paces) < 1 && wayTo(from, at) === at.way)
  assert.ok(Math.hypot(at.x - sim.player.x, at.y - sim.player.y) > 35)
  assert.equal(m.prompt!(sim), null)
  sim.mobs.length = 0
  sim.player.x = at.x + 0.8; sim.player.y = at.y
  assert.equal(m.prompt!(sim), 'Dig')
  for (let i = 0; i < 6; i++) { act(sim); wait(sim, 0.5) }
  assert.deepEqual(sim.wants.filter(w => w.kind === 'ask'), [{ kind: 'ask', ask: 'dig', with: 2 }])
  tell(sim, wild({}))
  wait(sim, 0.6)
  assert.equal(m.at.size, 0)
  assert.equal(m.prompt!(sim), null)
})

const RINGS = () => { const sim = new Sim(7, 4, worldSeven()), s = by<Stones>(sim, 'stones'), ring = sim.world.sites.find(x => x.kind === 'shrine')!; sim.mobs.length = 0; sim.actors.length = 0; sim.player.x = ring.x; sim.player.y = ring.y + 1.2; return { sim, s, ring } }
const strike = (sim: Sim, ring: { x: number; y: number }, i: number) => { act(sim, Math.atan2(ring.y + SINGING[i].y - sim.player.y, ring.x + SINGING[i].x - sim.player.x)); wait(sim, 0.35) }

test('a ring of stones sings once its guard is beaten, takes a wrong note kindly, and gives what it has when its tune comes back', () => {
  const { sim, s, ring } = RINGS()
  s.enter(sim, ring)
  assert.equal(s.ring, null)
  sim.beaten.add(`shrine/${ring.id}`)
  s.enter(sim, ring)
  assert.ok(s.hush!(sim))
  const heard = () => { const from = sim.happenings.length; assert.ok(until(sim, () => s.doing === 'wait', 8) < 8); return sim.happenings.slice(from).filter(h => h.kind === 'resound').map(h => h.force) }
  assert.deepEqual(heard(), s.tune.slice(0, 3))
  strike(sim, ring, (s.tune[0] + 1) % 5)
  assert.deepEqual([s.missed, s.got, s.doing], [1, 0, 'sing'])
  for (let r = 0; r < 3; r++) { sim.happenings.length = 0; assert.deepEqual(heard(), s.tune.slice(0, 3 + r)); for (const n of s.tune.slice(0, 3 + r)) strike(sim, ring, n) }
  assert.deepEqual(sim.wants.filter(w => w.kind === 'ask'), [{ kind: 'ask', ask: 'stones', with: ring.id }])
  assert.ok(!sim.happenings.some(h => h.kind === 'swing'))
  // From then on it is only for playing on.
  for (let i = 0; i < 5; i++) strike(sim, ring, i)
  assert.equal(sim.wants.filter(w => w.kind === 'ask').length, 1)
  assert.match(s.ask(sim, ring), /^Play /)
  sim.player.x += 8
  wait(sim, 0.1)
  assert.equal(s.ring, null)
})

test('a ring sings again to whoever has forgotten it, and every tune can be told from the next', () => {
  const { sim, s, ring } = RINGS()
  sim.beaten.add(`shrine/${ring.id}`)
  s.enter(sim, ring)
  until(sim, () => s.doing === 'wait', 8)
  assert.ok(until(sim, () => s.doing === 'sing', 9) < 9)
  const tunes = new Set<string>()
  for (let id = 0; id < 30; id++) { const t = tuneOf(id); assert.ok(t.length === 5 && t.every((n, i) => n >= 0 && n < 5 && n !== t[i - 1])); tunes.add(t.join()) }
  assert.ok(tunes.size > 18, `${tunes.size}`)
  for (let land = 0; land < 9; land++) for (let i = 1; i < 5; i++) assert.ok(pitch(land, i) > pitch(land, i - 1))
})

test('there are cats by the roads and in every town, each with a name of its own, and any of them can be petted', () => {
  const sim = new Sim(7, 4, worldSeven()), c = catsOf(sim)
  assert.ok(c.here.length >= 10, `${c.here.length}`)
  const all = [...c.here.map(x => x.is), ...sim.world.sites.filter(s => s.kind === 'town').flatMap(townCats)]
  assert.equal(new Set(all.map(x => x.key)).size, all.length)
  assert.equal(new Set(all.map(x => x.name)).size, all.length)
  const again = new Sim(7, 4, worldSeven())
  assert.deepEqual(catsOf(again).here.map(x => [x.is.name, x.site.x]), new Sim(7, 4, worldSeven()).system<Cats>('cats').here.map(x => [x.is.name, x.site.x]))
  const one = c.here[0]
  sim.mobs.splice(0, sim.mobs.length, one.who)
  sim.player.x = one.who.x + 0.9; sim.player.y = one.who.y
  wait(sim, 0.1)
  assert.equal(sim.near, one.site)
  assert.equal(promptOf(sim, sim.near!), `Pet ${one.is.name}`)
  one.doing = 'sit'
  for (let i = 0; i < 3; i++) { act(sim); wait(sim, 0.6) }
  assert.equal(one.petted, 3)
  assert.deepEqual(sim.wants.filter(w => w.kind === 'ask').map(w => w.kind === 'ask' && w.ask), ['pet', 'pet', 'pet'])
  // By then it likes the player well enough to come along.
  wait(sim, 2)
  assert.equal(one.doing, 'follow')
  sim.player.x += 3
  wait(sim, 2.5)
  assert.ok(gap(sim, one.who) < 2)
  sim.swing()
  wait(sim, 0.2)
  assert.equal(one.doing, 'dash')
})

test('a town has its cats, and the cat in a house counts as well', () => {
  const sim = new Sim(7, 4, worldSeven()), town = sim.world.sites.find(s => s.kind === 'town')!, c = catsOf(sim)
  sim.enterTown(town)
  assert.deepEqual(c.here.map(x => x.is.key), townCats(town).map(x => x.key))
  assert.ok(c.here.every(x => sim.actors.includes(x.who) && sim.area.sites.includes(x.site)))
  wait(sim, 20)
  assert.ok(c.here.every(x => Math.hypot(x.who.x - x.who.hx, x.who.y - x.who.hy) < 6))
  sim.area.kind = 'room'
  sim.happenAt('purr', town)
  const want = sim.wants.at(-1)!
  assert.ok(want.kind === 'ask' && want.ask === 'pet' && (want.with as { place: string }).place === `a house in ${town.name}`)
})

test('every cat is painted in every coat and pose', () => {
  for (const coat of COATS) for (const pose of ['sit', 'glad', 'walk', 'sleep']) for (const view of ['front', 'side', 'back'] as const) {
    const p = paintBeast(`cat/${coat}/${pose}`, view, 1)
    let n = 0
    for (let k = 3; k < p.data.length; k += 4) n += Number(p.data[k] > 0)
    assert.ok(n > 90 && n < p.w * p.h * 0.75, `${coat} ${pose} ${view}: ${n}`)
  }
})

test('cards that come back are named once each, with how many there are of them', () => {
  const of = (...names: string[]) => namesOf(names.map(name => ({ name })))
  assert.equal(of('Lightning Bolt', 'White Knight', 'Lightning Bolt', 'Disintegrate'), '2 Lightning Bolt, White Knight and Disintegrate')
  assert.equal(of('White Knight', 'White Knight'), '2 White Knight')
  assert.equal(of('White Knight'), 'White Knight')
})
