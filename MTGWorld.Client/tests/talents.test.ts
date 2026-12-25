import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Ground, GROWTH, Hurdle, WATER } from '../src/world/area.ts'
import { MEANS_WELL, TALENTS, type Talent, talentOf } from '../src/world/company/talents.ts'
import { type Rival, ROSTER } from '../src/world/mobs.ts'
import { type Actor, Sim } from '../src/world/sim.ts'
import { WADE, WALK } from '../src/world/sim/types.ts'
import { companyOn } from '../src/world/systems/company.ts'
import { FLAT, talentsOn } from '../src/world/systems/talents.ts'
import { DT, field, gap, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }, east = { x: 1, y: 0 }
const WITH: Record<Talent, string> = { climb: 'giantSpider', swim: 'lordOfAtlantis', drift: 'goblinBalloonBrigade', trample: 'juggernaut', scent: 'wildMongrel', coins: 'thievingMagpie', light: 'ballLightning', hush: 'nantukoShade', gallop: 'pearledUnicorn', awe: 'shivanDragon', ping: 'prodigalSorcerer', woods: 'llanowarElves' }
/** A flat field with the player on it and one of them along. */
const beside = (t: Talent | null): Sim => { const sim = field(); if (t) companyOn(sim).choose(sim, WITH[t]); run(sim, 0.2); return sim }
const run = (sim: Sim, seconds: number, steer: { x: number; y: number } = still) => { for (let t = 0; t < seconds; t += DT) sim.step(DT, steer) }
const at = (sim: Sim, x: number, y: number) => y * sim.world.w + x
const kin = (behavior: string, weakest = true) => [...(ROSTER as Rival[])].filter(k => k.behavior === behavior).sort((a, b) => (weakest ? 1 : -1) * (a.strength - b.strength))[0]
/** Puts one of the roster down in the field, taken from a world that has them. */
function add(sim: Sim, behavior: string, x: number, y: number): Actor {
  const full = new Sim(7, 4, worldSeven()), a = full.actors.find(o => o.traits?.behavior === behavior)!
  Object.assign(a, { x, y, hx: x, hy: y, bx: x, by: y, z: 0, vx: 0, vy: 0, route: [], numb: 0, mood: 'idle', timer: 0 })
  sim.actors.push(a)
  return a
}

test('every one of the creatures has a talent or means well, and none has both', () => {
  for (const k of ROSTER as Rival[]) assert.ok(!talentOf(k.look) !== !MEANS_WELL[k.look], k.look)
  const having = new Set((ROSTER as Rival[]).map(k => talentOf(k.look)))
  for (const t of Object.keys(TALENTS) as Talent[]) { assert.ok(having.has(t), t); assert.equal(talentOf(WITH[t]), t) }
})

test('a spider goes up a rise with the player, who has not jumped, and without one it is a wall', () => {
  for (const high of [2, 3]) for (const t of ['climb', null] as const) {
    const sim = beside(t), a = sim.world
    for (let y = 60; y < 100; y++) for (let x = 84; x < 100; x++) a.level[at(sim, x, y)] = high
    let jumped = false
    const took = until(sim, () => { jumped ||= sim.happenings.some(h => h.kind === 'jump'); return sim.player.x > 85 }, 3, () => east)
    if (t) { assert.ok(took < 2.2, `${high}: ${took}`); assert.ok(!jumped); run(sim, 0.4); assert.equal(sim.player.z, 0); assert.equal(sim.player.pose, undefined) } else assert.equal(took, Infinity)
  }
})

test('a merfolk makes water no slower than land, and with the spider one climbs out of it', () => {
  for (const [t, pace] of [['swim', WALK], [null, WALK * WADE]] as const) {
    const sim = beside(t), a = sim.world
    for (let y = 60; y < 100; y++) for (let x = 82; x < 86 + 20; x++) { a.blocked[at(sim, x, y)] = WATER; a.level[at(sim, x, y)] = 0 }
    run(sim, 1.6, east)
    assert.ok(Math.abs(sim.player.vx - pace) < 0.15, `${t}: ${sim.player.vx}`)
    if (t) assert.ok(companyOn(sim).pet!.x > sim.player.x, 'it is in front')
  }
  const sim = beside('climb'), a = sim.world
  for (let y = 60; y < 100; y++) for (let x = 82; x < 85; x++) { a.blocked[at(sim, x, y)] = WATER; a.level[at(sim, x, y)] = 0 }
  assert.ok(until(sim, () => sim.player.x > 86, 5, () => east) < 5, 'out again without a jump')
  assert.ok(!sim.happenings.some(h => h.kind === 'jump'))
})

test('held by the collar one comes down slowly, unless one lets go of the mouse', () => {
  const air = (t: Talent | null, let_go = 9) => { const sim = beside(t); run(sim, 0.4, east); sim.jump(); let s = 0; do { sim.step(DT, s > let_go ? still : east); s += DT } while (sim.player.z > 0 && s < 4); return { s, x: sim.player.x } }
  const plain = air(null), held = air('drift'), dropped = air('drift', 0.6)
  assert.ok(held.s > plain.s * 2 && held.s < plain.s * 2.4, `${plain.s} ${held.s}`)
  assert.ok(dropped.s < held.s - 0.25, `${dropped.s}`)
})

test('a drifting jump lasts as long as the music would have it', () => {
  const sim = beside('drift')
  sim.airs = long => (long > 1 ? 1.5 : long)
  run(sim, 0.4, east); sim.jump()
  let s = 0
  do { sim.step(DT, east); s += DT } while (sim.player.z > 0 && s < 4)
  assert.ok(Math.abs(s - 1.5) < 0.05, `${s}`)
})

test('a juggernaut makes a gap in what is low, which closes again, but not in anything else', () => {
  const sim = beside('trample'), a = sim.world
  for (let y = 60; y < 100; y++) { a.hurdle[at(sim, 84, y)] = Hurdle.Low; a.props.push({ type: 'bush', x: 84.5, y: y + 0.5, v: 0.5, region: 4 } as never); a.hurdle[at(sim, 90, y)] = Hurdle.AlongY }
  companyOn(sim).choose(sim, null); run(sim, 0.1); companyOn(sim).choose(sim, WITH.trample)
  assert.ok(until(sim, () => sim.player.x > 86, 2, () => east) < 1.6)
  assert.ok(talentsOn(sim).flat.size > 0)
  run(sim, 2, east)
  assert.ok(sim.player.x < 90, 'a fence is somebody\u2019s')
  run(sim, FLAT + 1)
  assert.equal(a.hurdle[at(sim, 84, 80)], Hurdle.Low)
  assert.equal(talentsOn(sim).flat.size, 0)
})

test('elves are let through a wood, though not through rock, and nobody is left standing in a tree', () => {
  const sim = beside('woods'), a = sim.world
  for (let y = 60; y < 100; y++) for (let x = 84; x < 90; x++) { a.blocked[at(sim, x, y)] = GROWTH; a.props.push({ type: x < 88 || y !== 80 ? 'oak' : 'rock', x: x + 0.5, y: y + 0.5, v: 0.5, region: 4 } as never) }
  companyOn(sim).choose(sim, null); run(sim, 0.1); companyOn(sim).choose(sim, WITH.woods); run(sim, 0.1)
  assert.ok(until(sim, () => sim.player.x > 86.5, 3, () => east) < 3)
  assert.ok(Math.abs(sim.player.vx - WALK * 0.6) < 0.2, `${sim.player.vx}`)
  companyOn(sim).choose(sim, null)
  run(sim, 3, { x: 0, y: 0 })
  assert.ok(until(sim, () => sim.player.x < 83, 4, () => ({ x: -1, y: 0 })) < 4)
  run(sim, 1)
  run(sim, 2, east)
  assert.ok(sim.player.x < 84, 'and they close behind')
})

test('a hound points at whoever lies hidden, and a poke stops whoever comes running', () => {
  const sim = beside('scent'), a = add(sim, 'ambush', 86.5, 80.5)
  a.mood = 'hidden'
  run(sim, 0.6)
  assert.equal(talentsOn(sim).scent, a)
  assert.ok(companyOn(sim).pet!.x > sim.player.x)
  const two = beside('ping'), foe = add(two, 'roam', 84.5, 80.5)
  foe.mood = 'chase'
  run(two, 0.3)
  assert.ok(foe.stun > 0)
  assert.equal(talentsOn(two).poke?.to, foe)
})

test('gold footprints lead to a courier', () => {
  const sim = beside('coins')
  add(sim, 'flee', 80.5, 100.5)
  run(sim, 1.5)
  const { prints } = talentsOn(sim)
  assert.ok(prints.length > 4)
  for (const p of prints) assert.ok(p.y > 80.5 && Math.abs(p.x - 80.5) < 0.6)
})

test('one is noticed from half as far in a fog, and the weak run from a dragon that lets them see its shadow', () => {
  for (const [t, notices] of [[null, true], ['hush', false]] as const) {
    const sim = beside(t), a = add(sim, 'roam', 80.5, 80.5)
    a.x = a.hx = a.bx = 80.5 + a.traits!.sight * 0.75
    let seen = false
    for (let i = 0; i < 30; i++) { sim.grace = 0; a.x = 80.5 + a.traits!.sight * 0.75; sim.step(DT, still); seen ||= a.mood !== 'idle' }
    assert.equal(seen, notices, `${t}`)
  }
  const sim = beside('awe'), a = add(sim, 'roam', 84.5, 80.5)
  a.traits = { ...a.traits!, strength: 1 }
  run(sim, 1.5)
  assert.ok(gap(sim, a) > 6, `${gap(sim, a)}`)
})

test('on a road a horse goes faster, and off it no faster than anyone', () => {
  for (const [road, much] of [[true, 1.25], [false, 1]] as const) {
    const sim = beside('gallop')
    if (road) sim.world.ground.fill(Ground.Road)
    run(sim, 0.8, east)
    assert.ok(Math.abs(sim.player.vx - WALK * much) < 0.1, `${sim.player.vx}`)
  }
})

test('no talent is of any use in a town, and none is left over there', () => {
  const sim = new Sim(7, 4, worldSeven())
  companyOn(sim).choose(sim, WITH.gallop)
  run(sim, 0.2)
  assert.ok(sim.knack.road > 1)
  sim.enterTown(sim.world.sites.find(s => s.kind === 'town')!)
  run(sim, 0.2)
  assert.equal(sim.knack.road, 1)
  assert.equal(talentsOn(sim).of, null)
})
