import assert from 'node:assert/strict'
import { test } from 'node:test'
import { settled, Sim, type Snapshot } from '../src/world/sim.ts'
import { chartOf } from '../src/world/systems/chart.ts'
import { DAY } from '../src/world/day.ts'
import { AFTER } from '../src/world/systems/comeback.ts'
import { rivalsOut } from '../src/world/mobs.ts'
import { worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
/** Leaves the game and comes back to it, through text, as the server keeps it. */
const again = (sim: Sim) => new Sim(7, 1, worldSeven(), { released: sim.released, from: JSON.parse(JSON.stringify(sim.snapshot())) as Snapshot })
const run = (sim: Sim, seconds: number) => { for (let i = 0; i < seconds * 60; i++) sim.step(1 / 60, still) }

test('a game is gone on with in the same spot of the world, at the same hour, with the same ground seen', () => {
  const sim = new Sim(7, 1, worldSeven()), far = sim.world.sites.find(s => s.kind === 'shrine')!
  sim.peace(true)
  run(sim, 40)
  sim.teleport(far.ex, far.ey + 1)
  run(sim, 1)
  const next = again(sim), { x, y } = sim.player
  assert.ok(Math.hypot(next.player.x - x, next.player.y - y) < 0.6)
  assert.ok(Math.abs(next.time - sim.time) < 0.02)
  assert.deepEqual(chartOf(next).seen, chartOf(sim).seen)
  assert.ok(chartOf(next).has(x, y) && chartOf(next).has(sim.home.x, sim.home.y))
  assert.ok(chartOf(sim).seen.some(v => !v), 'not all of it has been seen')
  assert.ok(next.mobs.every(a => a.post || Math.hypot(a.x - next.player.x, a.y - next.player.y) > 9), 'no one stands over them')
})

test('a guard beaten in a duel whose page was closed on the victory is gone when the game is gone on with', () => {
  const sim = new Sim(7, 1, worldSeven()), guard = sim.mobs.find(a => a.traits?.behavior === 'guard' && /^\w+\/\d+$/.test(a.post ?? ''))!, post = guard.post!
  const from = { ...sim.snapshot(), against: post }, open = (s: Snapshot | undefined) => new Sim(7, 1, worldSeven(), { from: s })
  assert.ok(open(settled(from, [], true)).mobs.some(a => a.post === post), 'while the duel goes on it stands there')
  assert.equal(settled(from, [], true)!.against, post)
  const next = open(settled(from, [post], false))
  assert.ok(!next.mobs.some(a => a.post === post))
  assert.ok(next.beaten.has(post))
  assert.equal(next.against, null)
  assert.equal(settled({ ...from, against: 'dungeon/3/1' }, [], false)!.against, 'dungeon/3/1', 'a dungeon sees to it itself')
})

test('one is found again in the town and the house one was in, with the chest as it was left, and can walk out of both', () => {
  const sim = new Sim(7, 1, worldSeven()), town = sim.world.sites.find(s => s.kind === 'town')!
  sim.enterTown(town)
  const door = sim.area.sites.find(s => s.kind === 'door' && s.id !== 0)!
  sim.enterHouse(door)
  const chest = sim.area.sites.find(s => s.piece === 'chest')!
  sim.visit(chest)
  for (let i = 0; i < 900 && !sim.chestOpen; i++) sim.step(1 / 60, still)
  assert.ok(sim.chestOpen)
  const next = again(sim)
  assert.equal(next.where, sim.where)
  assert.equal(next.area.name, sim.area.name)
  assert.ok(next.chestOpen)
  next.leave()
  assert.equal(next.where, `town/${town.id}`)
  next.leave()
  assert.equal(next.where, '')
  assert.ok(Math.hypot(next.player.x - town.ex, next.player.y - town.ey) < 3)
})

test('a dungeon is as far along as it was, and what was in its chest is gone', () => {
  const sim = new Sim(7, 1, worldSeven()), hole = sim.world.sites.find(s => s.kind === 'dungeon' && s.region > 4 && s.region < 8)!
  sim.enterHouse(hole)
  assert.equal(sim.area.kind, 'dungeon')
  const den = sim.area.den!, chest = sim.area.sites.find(s => s.piece === 'chest')!
  for (const a of sim.actors.splice(0)) sim.beaten.add(a.post!)
  den.fires[0].lit = true
  den.pots[0].whole = false
  sim.teleport(chest.ex, chest.ey)
  sim.visit(chest)
  for (let i = 0; i < 900 && !sim.chestOpen; i++) sim.step(1 / 60, still)
  assert.ok(sim.wants.some(w => w.kind === 'found'))
  const next = again(sim)
  assert.equal(next.where, sim.where)
  assert.deepEqual(next.area.den!.fires.map(f => f.lit), den.fires.map(f => f.lit))
  assert.ok(!next.area.den!.pots[0].whole && next.area.den!.dragon.tame)
  assert.equal(next.actors.length, 0, 'those beaten in it are not back')
  assert.ok(next.chestOpen)
  assert.equal(next.wants.length, 0)
  assert.equal(next.emptied.size, 1)
})
test('a guard once beaten stays beaten, also if the page was closed on the duel that beat it', () => {
  const sim = new Sim(7, 1, worldSeven()), guards = sim.mobs.filter(a => a.post), [one, two] = guards
  assert.ok(guards.length > 5)
  const beat = (s: Sim, post: string) => {
    const a = s.mobs.find(m => m.post === post)!
    s.teleport(a.x, a.y + 1)
    s.encounter = { foe: a, how: 'challenge', left: 1, dueling: true } as Sim['encounter']
  }
  beat(sim, one.post!)
  sim.dismiss(true)
  assert.ok(sim.beaten.has(one.post!))
  beat(sim, two.post!)
  const next = again(sim)
  assert.ok(!next.mobs.some(a => a.post === one.post))
  assert.ok(next.mobs.some(a => a.post === two.post))
  next.dismiss(true)
  assert.ok(!next.mobs.some(a => a.post === two.post) && next.beaten.has(two.post!))
  assert.ok(!again(next).mobs.some(a => a.post === two.post))
})

test('a game kept by an older version, which knew less, or something else, opens and goes on all the same', t => {
  t.mock.method(console, 'error', () => {})
  const sim = new Sim(7, 1, worldSeven()), town = sim.world.sites.find(s => s.kind === 'town')!
  sim.peace(true)
  run(sim, 5)
  sim.enterTown(town)
  sim.leave()
  const whole = JSON.stringify(sim.snapshot())
  const opens = (what: string, change: (s: Record<string, unknown>) => void) => {
    const from = JSON.parse(whole)
    change(from)
    assert.doesNotThrow(() => { const next = new Sim(7, 1, worldSeven(), { released: 3, from: settled(from, [], false) }); run(next, 2.1); next.time += DAY; run(next, 0.2); next.snapshot() }, what)
  }
  const { systems } = JSON.parse(whole) as { systems: Record<string, object> }
  for (const key of ['beaten', 'opened', 'emptied', 'insides', 'systems']) opens(key, s => { delete s[key] })
  for (const [name, kept] of Object.entries(systems)) {
    opens(name, s => { (s.systems as Record<string, unknown>)[name] = Array.isArray(kept) ? [] : {} })
    if (typeof kept === 'object' && !Array.isArray(kept)) for (const part of Object.keys(kept).slice(0, 12)) opens(`${name}.${part}`, s => { delete (s.systems as Record<string, Record<string, unknown>>)[name][part] })
  }
})

test('for each that roamed and is beaten another turns up after a while, in the same land and out of sight', () => {
  const sim = new Sim(7, 1, worldSeven()), before = new Set(sim.mobs), foe = sim.mobs.find(a => a.traits!.behavior === 'roam')!, many = sim.mobs.length
  sim.encounter = { foe, how: 'caught', left: 1, dueling: true } as Sim['encounter']
  sim.dismiss(true)
  assert.equal(sim.mobs.length, many - 1)
  sim.teleport(sim.home.x, sim.home.y)
  const wait = (seconds: number) => { for (let i = 0; i < seconds * 10; i++) { if (sim.encounter) sim.dismiss(false); sim.step(0.1, still) } }
  wait(AFTER - 5)
  assert.equal(sim.mobs.filter(a => !before.has(a) && a.traits!.behavior === 'roam').length, 0)
  wait(10)
  const [fresh] = sim.mobs.filter(a => !before.has(a) && a.traits!.behavior === 'roam')
  assert.ok(fresh)
  assert.equal(fresh.region, foe.region)
  assert.ok(Math.hypot(fresh.x - sim.player.x, fresh.y - sim.player.y) > 20)
})

test('only creatures of sets that are out are met, and more come as another set does', () => {
  for (const released of [0, 3, 6]) {
    const sim = new Sim(7, 1, worldSeven(), { released }), out = new Set(rivalsOut(released).flat().map(r => r.name))
    for (const a of sim.mobs) if (a.traits?.behavior === 'roam') assert.ok(out.has(a.name), `${a.name} at ${released}`)
  }
  assert.ok(rivalsOut(0).flat().length < rivalsOut(6).flat().length)
  const sim = new Sim(7, 1, worldSeven()), late = () => { const early = new Set(rivalsOut(0).flat().map(r => r.name)); return sim.mobs.filter(a => a.traits?.behavior === 'roam' && !early.has(a.name)).length }
  assert.equal(late(), 0)
  sim.release(1)
  assert.equal(sim.released, 1)
  assert.ok(late() > 0, 'some of the new set are about at once')
})

test('the sun comes up once a day, and the systems hear of it', () => {
  const sim = new Sim(7, 1, worldSeven()), days: number[] = []
  sim.systems.push({ name: 'rooster', dawn: (_, day) => { days.push(day) } })
  sim.peace(true)
  for (let i = 0; i < (DAY * 2 + 5) * 4; i++) sim.step(0.25, still)
  assert.deepEqual(days, [1, 2])
})
