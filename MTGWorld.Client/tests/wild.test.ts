import assert from 'node:assert/strict'
import { test } from 'node:test'
import { BEASTS, paintBeast } from '../src/art/bestiary.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { type Actor, Sim } from '../src/world/sim.ts'
import { dismiss, meet } from '../src/world/sim/meeting.ts'
import type { Gone } from '../src/world/systems/away.ts'
import type { Shiny } from '../src/world/systems/shiny.ts'
import { type Away, NOTHING, tell, type Wild, wayTo } from '../src/world/wild/told.ts'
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
  assert.deepEqual(marks.map(m => m.name), ['Has your Shivan Dragon', 'Has your Shivan Dragon'])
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
