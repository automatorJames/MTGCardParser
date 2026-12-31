import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Ground, tileAt } from '../src/world/area.ts'
import { hourAt } from '../src/world/day.ts'
import { COUSIN, FRESH, SAYS } from '../src/world/first/cast.ts'
import { evening, familyOf } from '../src/world/first/family.ts'
import { firstTown, wayTo } from '../src/world/first/ground.ts'
import { doing, GEAR } from '../src/world/gear/goods.ts'
import { anotherMap, KNOWN } from '../src/world/map/seeds.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim } from '../src/world/sim.ts'
import { firstOf, RIVAL } from '../src/world/systems/first.ts'
import type { Night } from '../src/world/systems/night.ts'
import { DT } from './field.ts'
import { walk } from './walker.ts'
import { checkWorlds } from './worlds.ts'

const fresh = (seed: number, color: number) => new Sim(seed, color, makeOverworld(seed), { from: structuredClone(FRESH) })
const wait = (sim: Sim, seconds: number, done = () => false) => { for (let t = 0; t < seconds && !done(); t += DT) sim.step(DT, { x: 0, y: 0 }); return done() }
const gap = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y)
/** The same game, opened again. */
const again = (sim: Sim) => new Sim(sim.world.seed, sim.color, makeOverworld(sim.world.seed), { from: JSON.parse(JSON.stringify(sim.snapshot())) })

/** From the evening until the player stands before the house in the morning. */
function out(sim: Sim) {
  assert.ok(wait(sim, 6, () => sim.wants.some(w => w.kind === 'open' && w.screen === 'family')), 'the parents have their say')
  sim.wants = []
  firstOf(sim).heard(sim)
  sim.leave()
  sim.freeze = 0
  assert.equal(sim.area, sim.world)
}
/** Cuts Fennel free. */
function cut(sim: Sim) {
  const f = firstOf(sim), b = f.brambles!
  assert.ok(walk(sim, b.x, b.y, () => gap(sim.player, b) < 1.3, 20), 'one can walk to the brambles')
  wait(sim, 0.5)
  assert.equal(f.prompt!(sim), 'Cut the brambles')
  // Also with something to read just there.
  sim.near = sim.world.sites.find(s => s.kind === 'sign')!
  sim.act(Math.atan2(b.y - sim.player.y, b.x - sim.player.x))
  wait(sim, 0.5)
  assert.equal(f.brambles, null)
}
/** Goes after Fennel until something is so, as somebody would who does as they are told. */
function follow(sim: Sim, done: () => boolean, seconds = 60): boolean {
  for (let t = 0; t < seconds && !done(); t += 1) {
    const { fennel } = firstOf(sim)
    if (fennel && sim.actors.includes(fennel) && gap(fennel, sim.player) > 1.5) walk(sim, fennel.x, fennel.y, () => done() || gap(fennel, sim.player) < 1.4, 1)
    else wait(sim, 1, done)
  }
  return done()
}
/** The cousin has come up to the player: the duel, and what the server says of it. */
function duel(sim: Sim, won: boolean | null) {
  assert.ok(wait(sim, 30, () => !!sim.encounter), 'the cousin challenges')
  assert.equal(sim.scene, null)
  const ante = sim.wants.find(w => w.kind === 'ante')!
  assert.ok(ante.kind === 'ante' && ante.by === '/cousin/duel' && ante.foe === COUSIN.name && ante.place === RIVAL)
  sim.wants = []
  sim.duel()
  firstOf(sim).went({ won })
  sim.dismiss(won === true)
}

test('a new game begins of an evening with the player\u2019s parents, and goes by way of the brambles to a duel nobody can get out of', () => {
  for (let color = 0; color < 5; color++) for (const won of [true, false, null]) {
    const sim = fresh(KNOWN, color), f = firstOf(sim), said = `color ${color}, ${won}: `
    assert.equal(f.stage, 'home')
    assert.equal(sim.placeName, 'Home')
    assert.ok(hourAt(sim.time) > 18, said + 'evening')
    assert.deepEqual(sim.actors.map(a => a.look), ['mother'])
    wait(sim, 2)
    assert.deepEqual(sim.actors.map(a => a.look), ['mother', 'father'], said + 'he comes in')
    out(sim)
    assert.equal(f.stage, 'stuck')
    assert.ok(hourAt(sim.time) >= 8 && hourAt(sim.time) < 10 && sim.day === 0, said + 'morning of the first day')
    assert.equal(sim.system<Night>('night').letter, 'due', said + 'nobody warned of a night one is in bed for')
    assert.ok(gap(f.brambles!, sim.player) < 10, said + 'within call')
    cut(sim)
    const heard = new Set<string>(), step = sim.step.bind(sim)
    sim.step = (...now) => { step(...now); if (sim.speech) heard.add(sim.speech.text) }
    assert.ok(follow(sim, () => f.stage === 'duel'), said + 'led to the cousin')
    for (const line of SAYS.free) assert.ok(heard.has(line), said + line)
    // The player stands, and listens.
    const { x, y } = sim.player
    for (let t = 0; t < 1; t += DT) sim.step(DT, { x: 1, y: 0 })
    assert.ok(gap(sim.player, { x, y }) < 0.3, said + 'no walking off')
    duel(sim, won)
    assert.ok(wait(sim, 60, () => f.stage === 'over'), said + 'it comes to an end')
    for (const line of [...SAYS[won === null ? 'drawn' : won ? 'won' : 'lost'], SAYS.shop(firstTown(sim).name), SAYS.what, SAYS.bye]) assert.ok(heard.has(line), said + line)
    wait(sim, 11)
    assert.ok(!sim.actors.includes(f.fennel!) && !sim.actors.includes(f.cousin!), said + 'they are gone')
    // Fennel is in the card shop from then on, also in another sitting.
    for (const at of [sim, again(sim)]) {
      const town = firstTown(at)
      Object.assign(at.player, { x: town.ex, y: town.ey })
      at.freeze = 0
      wait(at, 0.1)
      at.enter()
      assert.equal(at.area.kind, 'town')
      at.enterHouse(at.area.sites.find(s => s.kind === 'door' && s.id === 0)!)
      const child = firstOf(at).fennel!
      assert.ok(at.actors.includes(child))
      assert.ok(walk(at, child.x, child.y, () => at.target === child, 20), said + 'one can walk up to Fennel')
      assert.equal(firstOf(at).prompt!(at), 'Show Fennel your cards')
      at.wants = []
      at.act()
      assert.deepEqual(at.wants.splice(0), [{ kind: 'open', screen: 'swap' }])
    }
  }
})

test('on every map the house stands out of the way in the player\u2019s own land, and Fennel and the cousin between it and the first town', () => {
  for (const seed of [1, 2, 3, 4, 5, 11, 23, 31, 34, 99, 150, 217]) for (let color = 0; color < 5; color++) {
    const sim = fresh(seed, color), f = firstOf(sim), said = `seed ${seed}, color ${color}: `, house = sim.house!, town = firstTown(sim), { world } = sim
    assert.ok(house, said + 'no house')
    assert.equal(world.region[tileAt(world, house.x, house.y)], color, said)
    assert.ok(gap(house, town) < 45, `${said}${gap(house, town).toFixed(0)} from the town`)
    for (let v = -3; v <= 3; v++) for (let u = -3; u <= 3; u++) assert.notEqual(world.ground[tileAt(world, house.x + u, house.y + v)], Ground.Road, said + 'by the road')
    assert.ok(world.sites.every(s => s === house || gap(s, house) >= 7.5), said + 'by something else')
    const door = { x: house.ex, y: house.ey + 0.8 }, way = wayTo(world, door, { x: town.ex, y: town.ey + 0.9 })
    assert.ok(way.length > 10, said + 'no way to the town')
    assert.ok(sim.mobs.every(a => !a.traits || a.post || gap(a, door) > 20), said + 'somebody else is about')
    assert.ok(gap(f.brambles!, door) < 10 && wayTo(world, door, { x: f.brambles!.x, y: f.brambles!.y + 1 }).length, said + 'the brambles')
    const far = gap(f.cousin!, f.brambles!)
    assert.ok(far > 9 && far < 19 && wayTo(world, door, f.cousin!).length, `${said}the cousin is ${far.toFixed(0)} away`)
    out(sim)
    cut(sim)
    assert.ok(follow(sim, () => f.stage === 'duel', 80), said + 'led to the cousin')
  }
})

test('the house is there in every game, old ones too, always at the same place, and nothing else has moved for it', () => {
  const plain = makeOverworld(KNOWN), was = plain.sites.map(s => `${s.kind} ${s.x} ${s.y}`), old = new Sim(KNOWN, 4, plain)
  assert.deepEqual(old.world.sites.slice(0, was.length).map(s => `${s.kind} ${s.x} ${s.y}`), was)
  assert.deepEqual({ ...old.house }, { ...new Sim(KNOWN, 4, makeOverworld(KNOWN)).house })
  assert.equal(firstOf(old).stage, null)
  assert.equal(old.snapshot().systems.first, undefined)
  // One who was in the middle of the first minutes as they used to be is through with them.
  const then = new Sim(KNOWN, 4, makeOverworld(KNOWN), { from: { ...structuredClone(FRESH), systems: { first: { step: 'pen' } } } })
  assert.equal(firstOf(then).stage, 'over')
  Object.assign(old.player, { x: old.house!.ex, y: old.house!.ey })
  old.freeze = 0
  wait(old, 0.1)
  assert.equal(old.near, old.house)
  old.enter()
  assert.equal(old.placeName, 'Home')
  // There is a bed in it, and it costs nothing.
  const bed = old.area.sites.find(s => s.piece === 'poor cot')!
  assert.ok(walk(old, bed.ex, bed.ey, () => old.near === bed, 10))
  bed.act!(old, bed)
  assert.deepEqual(old.wants.splice(0), [{ kind: 'open', screen: 'ownbed' }])
  // Left there, one is there again.
  assert.equal(again(old).placeName, 'Home')
})

test('she is always at home, and he only when he isn\u2019t at work', () => {
  const sim = new Sim(KNOWN, 1, makeOverworld(KNOWN))
  assert.deepEqual(familyOf(sim).map(a => a.look), ['mother'])
  while (hourAt(sim.time) < 21) sim.time += 5
  assert.deepEqual(familyOf(sim).map(a => a.look), ['mother', 'father'])
  assert.ok(familyOf(sim).every(a => a.lines.length))
})

test('they say what the heirloom does in the words it is told in everywhere, and hand over the deck and the loose cards once each', () => {
  for (let color = 0; color < 5; color++) {
    const g = GEAR[color], does = doing(g.does).map(d => d.text).join(' '), words = evening(color, { name: g.name, does })
    assert.deepEqual(words.flatMap(w => w.gives ?? []), ['deck', 'extras', 'heirloom'])
    assert.ok(words.find(w => w.gives === 'heirloom')!.says.includes(`\u201c${does}\u201d`))
    assert.ok(words.some(w => w.says.includes(`a ${['white', 'blue', 'black', 'red', 'green'][color]} mage`)))
    assert.ok(!words.some(w => /gold/i.test(w.says)))
  }
})

test('whoever runs away from the cousin is caught up with, and coming out of a town is no way round it either', () => {
  for (const color of [0, 3]) {
    const sim = fresh(KNOWN, color), f = firstOf(sim)
    out(sim)
    cut(sim)
    const house = sim.house!, away = Math.atan2(house.y - f.cousin!.y, house.x - f.cousin!.x)
    for (let t = 0; t < 60 && f.stage !== 'duel'; t += DT) sim.step(DT, { x: Math.cos(away), y: Math.sin(away) })
    assert.equal(f.stage, 'duel', `color ${color}: got away`)
    const other = fresh(KNOWN, color), g = firstOf(other), town = firstTown(other)
    out(other)
    cut(other)
    Object.assign(other.player, { x: town.ex, y: town.ey })
    other.freeze = 0
    wait(other, 0.1)
    other.enter()
    assert.equal(other.area.kind, 'town')
    wait(other, 5)
    other.leave()
    assert.ok(wait(other, 40, () => g.stage === 'duel'), `color ${color}: the cousin isn\u2019t at the gate`)
  }
})

test('nobody has to help Fennel, who stays in the brambles for as long as it takes', () => {
  const sim = fresh(KNOWN, 4), f = firstOf(sim)
  out(sim)
  const few = sim.mobs.length, spot = { ...f.brambles! }, far = sim.world.sites.filter(s => s.kind === 'town').find(s => gap(s, sim.house!) > 65)!
  assert.ok(sim.teleport(far.ex, far.ey + 1))
  wait(sim, 1)
  assert.equal(f.stage, 'stuck')
  assert.ok(sim.mobs.length > few, 'the land about fills up again')
  const later = again(sim)
  assert.deepEqual({ ...firstOf(later).brambles! }, spot)
})

test('left in the middle, it goes on where it was', () => {
  const home = fresh(KNOWN, 2)
  wait(home, 2)
  assert.equal(again(home).placeName, 'Home')
  out(again(home))
  const sim = fresh(KNOWN, 2), f = firstOf(sim)
  out(sim)
  cut(sim)
  for (const step of ['free', 'way', 'duel'] as const) {
    assert.ok(follow(sim, () => f.stage === step), step)
    const later = again(sim), g = firstOf(later)
    assert.equal(g.stage, step)
    assert.equal(g.brambles, null)
    assert.ok(wait(later, 60, () => g.stage === 'duel' && !!later.scene), `${step}: the cousin comes`)
    duel(later, false)
    assert.ok(wait(later, 60, () => g.stage === 'over'))
  }
  // A duel that was over while nobody was looking is told of; and one that came to nothing is played again.
  duel(sim, null)
  const after = again(sim)
  assert.equal(firstOf(after).stage, 'duel')
  firstOf(after).went({ won: true })
  assert.ok(wait(after, 60, () => firstOf(after).stage === 'over'))
  const nothing = fresh(KNOWN, 2)
  out(nothing)
  cut(nothing)
  assert.ok(follow(nothing, () => firstOf(nothing).stage === 'duel'))
  assert.ok(wait(nothing, 30, () => !!nothing.encounter))
  nothing.duel()
  nothing.dismiss(false)
  nothing.wants = []
  assert.ok(wait(nothing, 40, () => nothing.wants.some(w => w.kind === 'ante')), 'once more')
})

test('another map is always one that is whole', () => {
  const some = [0, 0.13, 0.46, 0.71, 0.999].map(c => anotherMap(c))
  assert.ok(some.every(n => n !== KNOWN && n !== 133))
  assert.notEqual(anotherMap(0.5), anotherMap(0.5, [anotherMap(0.5)]))
  for (const seed of some.slice(1, 4)) checkWorlds(seed, seed)
})
