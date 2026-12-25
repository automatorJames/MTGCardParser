import assert from 'node:assert/strict'
import { test } from 'node:test'
import { makeOverworld } from '../src/world/overworld.ts'
import { FRESH, YOUNG } from '../src/world/first/cast.ts'
import { anotherMap, KNOWN } from '../src/world/map/seeds.ts'
import { Sim } from '../src/world/sim.ts'
import { CUB, firstOf } from '../src/world/systems/first.ts'
import { firstTown } from '../src/world/first/ground.ts'
import { DT } from './field.ts'
import { walk } from './walker.ts'
import { checkWorlds } from './worlds.ts'

const fresh = (seed: number, color: number) => new Sim(seed, color, makeOverworld(seed), { from: structuredClone(FRESH) })
const wait = (sim: Sim, seconds: number) => { for (let t = 0; t < seconds; t += DT) sim.step(DT, { x: 0, y: 0 }) }
const gap = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y)

/** Cuts her free. */
function cut(sim: Sim) {
  const f = firstOf(sim), b = f.brambles!
  walk(sim, b.x, b.y, () => gap(sim.player, b) < 1.3, 20)
  wait(sim, 3)
  assert.equal(f.prompt!(sim), 'Cut the brambles')
  sim.act(Math.atan2(b.y - sim.player.y, b.x - sim.player.x))
  wait(sim, 0.5)
  assert.equal(f.brambles, null)
}
/** Goes after Fennel until something is so, as somebody would who does as they are told. */
function follow(sim: Sim, done: () => boolean, seconds = 90): boolean {
  for (let t = 0; t < seconds && !done(); t += 1) {
    const { fennel } = firstOf(sim)
    if (fennel && sim.actors.includes(fennel) && gap(fennel, sim.player) > 1.5) walk(sim, fennel.x, fennel.y, () => done() || gap(fennel, sim.player) < 1.4, 1)
    else wait(sim, 1)
  }
  return done()
}
function duel(sim: Sim, won: boolean) {
  const { pen } = firstOf(sim)
  assert.ok(follow(sim, () => gap(sim.player, pen!.out) < 2.5, 60), 'led to the pen')
  assert.ok(walk(sim, pen!.x + pen!.w / 2, pen!.y + pen!.h / 2, () => !!sim.encounter, 30), 'the little one comes up')
  assert.equal(sim.encounter!.foe.post, CUB)
  const ante = sim.wants.find(w => w.kind === 'ante')!
  assert.equal(ante.kind === 'ante' && ante.deck, YOUNG[sim.color].name)
  sim.wants = []
  sim.duel()
  sim.dismiss(won)
}

test('the first minutes lead from the brambles over the fence to a duel, into the shop, and are over once the deck has changed', () => {
  for (let color = 0; color < 5; color++) for (const won of [true, false]) {
    const sim = fresh(KNOWN, color), f = firstOf(sim), said = `color ${color}, ${won}: `
    assert.equal(f.stage, 'stuck')
    f.deck('as it was')
    cut(sim)
    duel(sim, won)
    assert.equal(f.stage, 'shop')
    const town = sim.world.sites.find(s => s.kind === 'town' && gap({ x: s.ex, y: s.ey }, sim.home) < 1)!
    assert.ok(follow(sim, () => gap(sim.player, { x: town.ex, y: town.ey }) < 2.4, 90), said + 'led to the town')
    assert.ok(walk(sim, town.ex, town.ey, () => sim.near === town, 20))
    sim.enter()
    assert.equal(sim.area.kind, 'town')
    const door = sim.area.sites.find(s => s.kind === 'door' && s.id === 0)!
    assert.ok(follow(sim, () => gap(sim.player, { x: door.ex, y: door.ey }) < 3.2, 60), said + 'led to the shop')
    sim.enterHouse(door)
    const child = f.fennel!
    assert.ok(sim.actors.includes(child))
    assert.ok(walk(sim, child.x, child.y, () => sim.target === child, 20), said + 'she can be walked up to')
    assert.equal(f.prompt!(sim), 'Show Fennel your cards')
    sim.act()
    assert.deepEqual(sim.wants.splice(0), [{ kind: 'open', screen: 'swap' }])
    f.deck('otherwise')
    wait(sim, 5)
    assert.equal(f.stage, 'over')
    // She is there again from then on, also in another sitting.
    const later = new Sim(KNOWN, color, makeOverworld(KNOWN), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
    assert.ok(later.actors.some(a => a.name === 'Fennel'))
    assert.equal(firstOf(later).pen, null)
  }
})

test('there is a pen near every first town, on any map, and nobody else about', () => {
  for (const seed of [1, 2, 3, 4, 5, 11, 23, 31, 34, 99, 150, 217]) for (let color = 0; color < 5; color++) {
    const sim = fresh(seed, color), f = firstOf(sim), said = `seed ${seed}, color ${color}: `
    assert.equal(f.stage, 'stuck', said)
    assert.ok(gap(f.brambles!, sim.player) < 6, said + 'out of call')
    assert.ok(sim.mobs.every(a => !a.traits || a.post || gap(a, sim.player) > 20), said + 'somebody else is about')
    cut(sim)
    duel(sim, true)
  }
})

test('a game that isn\u2019t new has none of it, and whoever sends her away is left alone', () => {
  const old = new Sim(KNOWN, 4)
  assert.equal(firstOf(old).stage, null)
  assert.equal(old.snapshot().systems.first, undefined)
  const sim = fresh(KNOWN, 4), f = firstOf(sim), pen = f.pen!, fenced = pen.y * sim.world.w + pen.x
  assert.ok(sim.world.hurdle[fenced])
  f.wave(sim)
  wait(sim, 6)
  assert.equal(f.stage, 'over')
  assert.ok(!sim.actors.includes(f.fennel!))
  sim.teleport(pen.x > sim.home.x ? sim.home.x - 15 : sim.home.x + 15, sim.home.y)
  wait(sim, 1)
  assert.ok(!sim.actors.some(a => a.post === CUB))
  // Its fence stands until the game is opened again.
  const later = new Sim(KNOWN, 4, makeOverworld(KNOWN), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.equal(firstOf(later).pen, null)
  assert.ok(!later.world.hurdle[fenced])
})

test('whoever beats the little one first still finds Fennel in the brambles, and hears from her once she is free', () => {
  const sim = fresh(KNOWN, 0), f = firstOf(sim), { pen } = f, b = { ...f.brambles! }
  Object.assign(sim.player, pen!.out)
  assert.ok(walk(sim, pen!.x + pen!.w / 2, pen!.y + pen!.h / 2, () => !!sim.encounter, 30), 'the little one comes up')
  sim.wants = []
  sim.duel()
  sim.dismiss(true)
  wait(sim, 6)
  assert.ok(gap(f.fennel!, b) < 0.1, 'she is still in there')
  Object.assign(sim.player, { x: b.x, y: b.y + 1.2 })
  sim.act(-Math.PI / 2)
  wait(sim, 0.5)
  assert.equal(f.brambles, null)
  assert.ok(follow(sim, () => sim.speech?.text.startsWith('You won!') ?? false, 10), 'she says how it went')
})

test('in every first town she walks to the shop ahead of the player, and is never anywhere else all at once', () => {
  for (let seed = 1; seed <= 12; seed++) for (const color of [0, 1, 2, 3, 4]) {
    const from = { ...structuredClone(FRESH), beaten: [CUB], systems: { first: { step: 'shop' } } } as typeof FRESH
    const sim = new Sim(seed, color, makeOverworld(seed), { from }), town = firstTown(sim)
    Object.assign(sim.player, { x: town.ex, y: town.ey })
    wait(sim, 0.2)
    sim.enter()
    assert.equal(sim.area.kind, 'town')
    const step = sim.step.bind(sim), { fennel } = firstOf(sim)
    let last = { x: fennel!.x, y: fennel!.y }, far = 0
    sim.step = (...now) => { step(...now); far = Math.max(far, gap(fennel!, last)); last = { x: fennel!.x, y: fennel!.y } }
    const said = `world ${seed}, color ${color}: `
    assert.ok(follow(sim, () => sim.speech?.text.startsWith('This one!') ?? false, 60), said + 'led to the door')
    assert.ok(far < 1.5, `${said}${far.toFixed(1)} further on all at once`)
  }
})

test('left in the middle, it goes on where it was', () => {
  const sim = fresh(KNOWN, 2)
  cut(sim)
  const again = new Sim(KNOWN, 2, makeOverworld(KNOWN), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.equal(firstOf(again).stage, 'pen')
  assert.equal(firstOf(again).brambles, null)
  duel(again, false)
})

test('another map is always one that is whole', () => {
  const some = [0, 0.13, 0.46, 0.71, 0.999].map(c => anotherMap(c))
  assert.ok(some.every(n => n !== KNOWN && n !== 133))
  assert.notEqual(anotherMap(0.5), anotherMap(0.5, [anotherMap(0.5)]))
  for (const seed of some.slice(1, 4)) checkWorlds(seed, seed)
})
