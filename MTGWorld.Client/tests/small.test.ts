import assert from 'node:assert/strict'
import { test } from 'node:test'
import { REMARKS, HAT_WORDS } from '../src/world/hats/words.ts'
import { Sim } from '../src/world/sim.ts'
import { hatsOn } from '../src/world/systems/hats.ts'
import { DT, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const begun = () => new Sim(7, 4, worldSeven())
const towns = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'town')

test('every town has its small things, each with room before it, and only once', () => {
  const sim = begun()
  for (const t of towns(sim)) {
    sim.enterTown(t)
    for (const piece of ['hatter']) {
      const all = sim.area.sites.filter(s => s.piece === piece)
      assert.equal(all.length, 1, `${piece} in ${t.name}`)
      assert.equal(sim.area.blocked[Math.floor(all[0].ey) * sim.area.w + Math.floor(all[0].ex)], 0, `before the ${piece} in ${t.name}`)
    }
    sim.leave()
  }
})

test('one can walk up to the hatter, who wants a screen opened', () => {
  const sim = begun()
  sim.enterTown(towns(sim)[0])
  sim.visit(sim.area.sites.find(s => s.piece === 'hatter')!)
  for (let i = 0; i < 60 * 30 && !sim.wants.length; i++) sim.step(DT, still)
  assert.deepEqual(sim.wants[0], { kind: 'open', screen: 'hatter', with: { town: towns(sim)[0].id, name: towns(sim)[0].name } })
})

test('townsfolk have something to say of a hat, and what they said before is still theirs', () => {
  const sim = begun(), hats = hatsOn(sim), of = HAT_WORDS.find(h => h.key === 'propeller')!
  sim.enterTown(towns(sim)[0])
  const before = sim.actors.map(a => a.lines.filter(l => !REMARKS.none.includes(l)))
  hats.wear(sim, 'propeller')
  const said = sim.actors.map(a => a.lines[0])
  assert.ok(said.filter(l => of.opinions.includes(l) || REMARKS.any.includes(l)).length > sim.actors.length / 2, 'most have an opinion')
  hats.wear(sim, null)
  assert.deepEqual(sim.actors.map(a => a.lines.filter(l => !REMARKS.none.includes(l))), before)
})

test('someone calls out as the player walks by in a hat, but not all at once', () => {
  const sim = begun()
  sim.enterTown(towns(sim)[0])
  hatsOn(sim).wear(sim, 'straw')
  let heard = 0, was = sim.speech
  for (let i = 0; i < 60 * 12; i++) {
    const a = sim.actors[0]
    sim.player.x = a.x + 1; sim.player.y = a.y
    sim.step(DT, still)
    if (sim.speech && sim.speech !== was) heard++
    was = sim.speech
  }
  assert.equal(heard, 1)
})

test('a hat is still on when the game is gone on with', () => {
  const sim = begun()
  hatsOn(sim).wear(sim, 'crown')
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.equal(hatsOn(again).worn, 'crown')
})
