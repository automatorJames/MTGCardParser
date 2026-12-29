import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, type Site, tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim } from '../src/world/sim.ts'
import { wedged } from '../src/world/sim/walk.ts'
import { until } from './field.ts'

// Whoever comes out of a door can walk on: a lamp once stood before the Duelists\u2019 Hall of every town, and there was no getting past it.

const SEEDS = [7, 1, 2, 3, 4, 5, 11, 19, 23, 42, 77, 1234]
/** Before what the town has in the middle of its square. */
const squareOf = (a: Area) => { const { ex, ey } = a.sites.find(s => s.piece === 'boast')!; return { x: ex, y: ey } }
const doorsOf = (a: Area) => a.sites.filter(s => s.kind === 'door' || s.kind === 'shopfront')

function inTown(seed: number, site: (sim: Sim) => Site): Sim {
  const sim = new Sim(seed, 4, makeOverworld(seed))
  sim.actors = []
  sim.enterTown(site(sim))
  sim.freeze = 0
  return sim
}
/** As they are when a door is left (sim/places.ts). */
const putDown = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, vx: 0, vy: 0, z: 0, facing: Math.PI / 2 }); sim.stop(); sim.freeze = 0 }

test('nothing solid stands before any door of any town, and from each there is a way to the square and out of the town', () => {
  for (const seed of SEEDS) {
    const world = makeOverworld(seed), towns = world.sites.filter(s => s.kind === 'town')
    assert.ok(towns.length > 5)
    const sim = new Sim(seed, 4, world)
    for (const site of towns) {
      sim.actors = []; sim.enterTown(site)
      const a = sim.area, seen = new Uint8Array(a.blocked.length), SQUARE = squareOf(a), todo = [tileAt(a, SQUARE.x, SQUARE.y)]
      while (todo.length) { const k = todo.pop()!; if (seen[k] || a.blocked[k]) continue; seen[k] = 1; for (const n of [k - 1, k + 1, k - a.w, k + a.w]) if (n >= 0 && n < seen.length) todo.push(n) }
      assert.equal(doorsOf(a).length, 9)
      for (const d of doorsOf(a)) {
        // As wide as the player, and as far as the street.
        for (let y = Math.ceil(d.y - 0.3); y < d.ey + 1.2; y++) for (const u of [-0.3, 0.3]) assert.ok(seen[tileAt(a, d.ex + u, y + 0.1)], `world ${seed}, ${a.name}: ${d.name} is blocked at ${d.ex + u}, ${y}`)
      }
      const out = a.sites.find(s => s.kind === 'exit')!
      assert.ok(seen[tileAt(a, out.ex, out.ey)], a.name)
      sim.leave()
      assert.ok(!wedged(sim), `world ${seed}: out of ${a.name}`)
    }
  }
})

test('one walks from every door of every town in world 7 to the square, however one was put down there: led by the cursor, sent by a click, or straight down', () => {
  const sim = new Sim(7, 4, makeOverworld(7))
  for (const [n, site] of sim.world.sites.filter(s => s.kind === 'town').entries()) {
    sim.actors = []; sim.enterTown(site)
    sim.actors = []
    const a = sim.area, p = sim.player, SQUARE = squareOf(a)
    for (const d of doorsOf(a)) for (const [dx, dy] of [[0, 0.35], [0, 0], [-0.25, 0.2], [0.25, 0.6]].slice(0, n < 3 ? 4 : 1)) {
      const what = `${a.name}: ${d.name}, ${dx}, ${dy}`, start = () => putDown(sim, d.ex + dx, d.ey + dy), from = d.ey + dy
      start()
      sim.walkTo(SQUARE.x, SQUARE.y)
      assert.ok(until(sim, () => Math.hypot(p.x - SQUARE.x, p.y - SQUARE.y) < 0.5, 45) < 45, `sent, ${what}`)
      if (dx || dy !== 0.35) continue
      start()
      assert.ok(until(sim, () => p.y > from + 0.8 || Math.hypot(p.x - d.ex, p.y - from) > 1.2, 2, () => ({ x: 0, y: 1 })) < 2, `down, ${what}`)
      start()
      const lead = () => { const u = SQUARE.x - p.x, v = SQUARE.y - p.y, far = Math.hypot(u, v) || 1; return { x: u / far, y: v / far, to: SQUARE } }
      assert.ok(until(sim, () => Math.hypot(p.x - SQUARE.x, p.y - SQUARE.y) < 1.5 || Math.hypot(p.x - d.ex, p.y - d.ey) > 1.5, 20, lead) < 20, `led, ${what}`)
    }
    sim.leave()
  }
})

test('one goes in at every door of a town in each of twelve worlds and comes out free, also in a game taken up again in there', () => {
  for (const seed of SEEDS) {
    const sim = inTown(seed, s => s.world.sites.filter(o => o.kind === 'town')[seed % 6]), town = sim.area
    for (const d of doorsOf(town).filter(o => o.kind === 'door')) {
      sim.enterHouse(d)
      assert.equal(sim.area.kind, 'room')
      const again = d.id === 2 && seed === 7 ? new Sim(seed, 4, makeOverworld(seed), { from: sim.snapshot() }) : null
      for (const s of again ? [sim, again] : [sim]) {
        s.leave(); s.freeze = 0
        assert.ok(!wedged(s), `${town.name}: ${d.name}`)
        const from = s.player.y
        assert.ok(until(s, () => s.player.y > from + 0.6, 2, () => ({ x: 0, y: 1 })) < 2, `world ${seed}, ${town.name}: ${d.name}`)
      }
    }
  }
})

test('whoever is found in something solid is set free on the nearest ground from which there is a way', () => {
  const sim = inTown(7, s => s.world.sites.find(o => o.kind === 'town' && o.region === 0)!), a = sim.area, p = sim.player, SQUARE = squareOf(a), d = a.sites.find(s => s.kind === 'door' && s.id === 2)!
  // A lamp straight before a door, and a game saved there.
  a.blocked[tileAt(a, d.ex, d.ey + 1)] = 1
  putDown(sim, d.ex, d.ey + 0.35)
  assert.ok(wedged(sim))
  until(sim, () => false, 1)
  assert.ok(!wedged(sim) && Math.hypot(p.x - d.ex, p.y - d.ey - 0.35) < 0.15)
  // In the middle of a house, in the well, in the wood about the town.
  for (const [x, y] of [[a.houses[1].x + 2, a.houses[1].y + 1.5], [17.5, 13.5], [1.2, 1.2], [a.w - 1.3, 20]]) {
    putDown(sim, x, y)
    until(sim, () => false, 1)
    assert.ok(!wedged(sim), `${x}, ${y}`)
    sim.walkTo(SQUARE.x, SQUARE.y)
    assert.ok(until(sim, () => Math.hypot(p.x - SQUARE.x, p.y - SQUARE.y) < 0.5, 25) < 25, `from ${x}, ${y}`)
  }
})
