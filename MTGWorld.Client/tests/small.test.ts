import assert from 'node:assert/strict'
import { test } from 'node:test'
import { REMARKS, HAT_WORDS } from '../src/world/hats/words.ts'
import { Sim } from '../src/world/sim.ts'
import { hatsOn } from '../src/world/systems/hats.ts'
import { companyOn } from '../src/world/systems/company.ts'
import { DT, field, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const begun = () => new Sim(7, 4, worldSeven())
const towns = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'town')

test('every town has its small things, each with room before it, and only once', () => {
  const sim = begun()
  for (const t of towns(sim)) {
    sim.enterTown(t)
    for (const piece of ['hatter', 'newsstand']) {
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

test('townsfolk have something to say of a hat, among all else', () => {
  const sim = begun(), hats = hatsOn(sim), of = HAT_WORDS.find(h => h.key === 'propeller')!
  sim.enterTown(towns(sim)[0])
  hats.wear(sim, 'propeller')
  const said = sim.actors.filter(a => a.soul).map(a => hats.opinion(sim, a) ?? '')
  assert.ok(said.filter(l => of.opinions.includes(l) || REMARKS.any.includes(l)).length > said.length / 2, 'most have an opinion')
  hats.wear(sim, null)
  assert.ok(sim.actors.every(a => { const of = hats.opinion(sim, a); return !of || REMARKS.none.includes(of) }))
})

test('someone calls out as the player walks by in a hat, but not all at once', () => {
  const sim = begun()
  sim.enterTown(towns(sim)[0])
  hatsOn(sim).wear(sim, 'straw')
  // One who has something to say of it: not everybody does.
  const a = sim.actors.find(a => hatsOn(sim).opinion(sim, a))!
  let heard = 0, was = sim.speech
  for (let i = 0; i < 60 * 12; i++) {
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

const walk = (sim: Sim, x: number, y: number, seconds: number, each: () => void = () => {}) => { for (let t = 0; t < seconds; t += DT) { sim.step(DT, { x, y }); each() } }

test('a small one comes along behind, keeps up, and jumps where the player did', () => {
  const sim = field(), along = companyOn(sim)
  along.choose(sim, 'serraAngel')
  const pet = along.pet!
  walk(sim, 1, 0, 1)
  const from = sim.player.x
  sim.jump()
  let highest = 0, where = 0
  walk(sim, 1, 0, 1.5, () => { if (pet.z > highest) { highest = pet.z; where = pet.x } })
  const gap = Math.hypot(pet.x - sim.player.x, pet.y - sim.player.y)
  assert.ok(gap > 0.6 && gap < 2.2, `it is ${gap} behind`)
  assert.ok(highest > 0.5, 'it jumps')
  assert.ok(where > from && where < from + 4, 'where the player did')
})

test('it goes into town and out again, and is only in one place', () => {
  const sim = begun(), along = companyOn(sim)
  along.choose(sim, 'crawWurm')
  const count = (list: { look: string }[]) => list.filter(a => a === along.pet).length
  assert.equal(count(sim.mobs), 1)
  sim.enterTown(towns(sim)[0])
  assert.deepEqual([count(sim.actors), count(sim.mobs)], [1, 0])
  const town = sim.actors
  sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && s.id === 6)!)
  assert.deepEqual([count(sim.actors), count(town)], [1, 0])
  sim.leave(); sim.leave()
  assert.deepEqual([count(sim.actors), count(town), sim.actors === sim.mobs], [1, 0, true])
  along.choose(sim, null)
  assert.equal(sim.mobs.some(a => a.look === 'crawWurm' && !a.traits), false)
})

test('it can be petted while the player stands about, and not on the run', () => {
  const sim = field(), along = companyOn(sim)
  along.choose(sim, 'thallid')
  walk(sim, 1, 0, 1)
  assert.equal(along.prompt!(sim), null)
  walk(sim, 0, 0, 1.2)
  assert.equal(along.prompt!(sim), `Pet ${along.called}`)
  sim.happenings.length = 0
  sim.act()
  assert.ok(sim.happenings.some(h => h.kind === 'pet'))
  assert.ok(sim.speech)
})

test('it does something of its own when it is bored, and hides when somebody comes', () => {
  const sim = field(), along = companyOn(sim), seen = new Set<string | null>()
  along.choose(sim, 'serraAngel')
  walk(sim, 0, 0, 60, () => seen.add(along.doing))
  assert.ok(seen.has('sit') || seen.size > 1, [...seen].join())
  sim.shield = 0
  const foe = sim.spawn('roam', sim.player.x + 5, sim.player.y, 1)
  foe.mood = 'chase'
  walk(sim, 0, 0, 0.6)
  assert.equal(along.doing, 'hide')
  assert.ok(along.pet!.x < sim.player.x, 'on the far side')
})

test('it is remembered with its name', () => {
  const sim = begun(), along = companyOn(sim)
  along.choose(sim, 'thallid'); along.call('Terrence')
  const again = companyOn(new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }))
  assert.deepEqual([again.look, again.called, again.pet!.name], ['thallid', 'Terrence', 'Terrence'])
})

test('a scarecrow stands by a road in every land, where one can stand before him', () => {
  const sim = begun(), all = sim.world.sites.filter(s => s.piece === 'scarecrow')
  for (const land of [0, 1, 2, 3, 4]) assert.ok(all.some(s => s.region === land), `none in land ${land}`)
  for (const s of all) assert.equal(sim.reached[Math.floor(s.ey) * sim.world.w + Math.floor(s.ex)], 1)
  sim.teleport(all[0].ex, all[0].ey)
  sim.step(DT, still)
  sim.act()
  assert.equal((sim.wants[0] as { screen: string }).screen, 'scarecrow')
})

test('nobody in any town stands where the cart or the stand was put', () => {
  for (let n = 0; n < 40; n++) {
    const sim = begun(), site = sim.world.sites.filter(s => s.kind === 'town')[n]
    if (!site) break
    sim.enterTown(site)
    for (const a of sim.actors) assert.ok(!sim.area.blocked[Math.floor(a.y) * sim.area.w + Math.floor(a.x)], `${site.name}: ${a.name}`)
  }
})
