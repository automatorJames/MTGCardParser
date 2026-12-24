import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { Actor, Sim } from '../src/world/sim.ts'
import { DT, field, until } from './field.ts'

/** An ambusher that has just sprung at a player standing still, and the time since. */
function sprung(way: number): { sim: Sim; a: Actor } {
  const sim = field(), a = sim.spawn('ambush', sim.player.x + Math.cos(way) * 2.3, sim.player.y + Math.sin(way) * 2.3, 3)
  assert.ok(until(sim, () => a.mood === 'chase', 1) < 1)
  return { sim, a }
}

test('an ambush takes about half a second to land, whether the player stands, closes or runs', () => {
  for (let i = 0; i < 8; i++) for (const go of [-1, 0, 1]) {
    const way = (i / 8) * 6.28, { sim } = sprung(way)
    const took = until(sim, () => !!sim.encounter, 3, () => ({ x: Math.cos(way) * go, y: Math.sin(way) * go }))
    assert.ok(took > 0.42 && took < 0.75, `${took} going ${go}`)
  }
})

test('attacking while an ambusher springs parries it, whichever way the player aims, and it dies', () => {
  for (let i = 0; i < 8; i++) for (const wait of [0.03, 0.25, 0.42]) {
    const way = (i / 8) * 6.28, { sim, a } = sprung(way)
    until(sim, () => false, wait)
    sim.act(way + Math.PI)
    assert.ok(!sim.actors.includes(a) && !sim.encounter, `after ${wait}`)
    assert.ok(sim.happenings.some(h => h.kind === 'parry'))
    until(sim, () => false, 1)
    assert.equal(sim.encounter, null)
  }
})

test('an attack before the ambusher shows itself, or after it lands, parries nothing', () => {
  const early = field(), a = early.spawn('ambush', early.player.x + 2.7, early.player.y, 3)
  early.swing(0)
  assert.ok(early.actors.includes(a))
  until(early, () => a.mood === 'chase', 1, () => ({ x: 1, y: 0 }))
  early.swing(0)
  assert.ok(early.actors.includes(a), 'a blow so soon after the last should not come')
  const late = sprung(0)
  until(late.sim, () => !!late.sim.encounter, 2)
  late.sim.act(0)
  assert.equal(late.sim.encounter?.how, 'ambush')
})

test('an ambusher lies hidden, then catches a player who runs at once', () => {
  for (let i = 0; i < 8; i++) {
    const sim = field(), w = (i / 8) * 6.28
    const a = sim.spawn('ambush', sim.player.x + Math.cos(w) * 6, sim.player.y + Math.sin(w) * 6, 3)
    until(sim, () => false, 1)
    assert.equal(a.mood, 'hidden')
    until(sim, () => a.mood === 'chase', 3, () => ({ x: Math.cos(w), y: Math.sin(w) }))
    const caught = until(sim, () => !!sim.encounter, 4, () => ({ x: -Math.cos(w), y: -Math.sin(w) }))
    assert.ok(caught < 2.5, `took ${caught}s`)
    assert.equal(sim.encounter?.how, 'ambush')
  }
})

test('a blow throws back and stuns, buys a little time, and destroys nothing', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 1.1, sim.player.y, 1)
  a.traits!.poise = 0; a.traits!.pace = 0.9; a.mood = 'chase'
  sim.swing(0)
  const at = a.x
  until(sim, () => false, 0.6)
  assert.ok(a.x > at + 0.8 && a.stun > 0, `thrown ${a.x - at}`)
  assert.equal(sim.encounter, null)
  sim.swing(0)
  until(sim, () => a.stun <= 0, 3)
  assert.ok(sim.actors.includes(a))
  assert.ok(until(sim, () => !!sim.encounter, 6) < 6, 'it never came back')
})

const ring = field()
/** Whether a blow at an angle strikes a player-sized mob standing at a place from the player. */
function strikes(dx: number, dy: number, toward: number, size = 1, z = 0): boolean {
  const sim = ring
  sim.actors.length = 0
  until(sim, () => false, 0.5)
  const a = sim.spawn('roam', sim.player.x + dx, sim.player.y + dy, 1)
  a.size = size; a.traits!.poise = 0
  sim.swing(toward)
  // Held where it is for the length of the sweep.
  for (let t = 0; t < 0.3 && a.stun <= 0; t += DT) { a.x = sim.player.x + dx; a.y = sim.player.y + dy; a.z = z; a.vz = 0; a.mood = 'idle'; sim.step(DT, { x: 0, y: 0 }) }
  return a.stun > 0
}

test('a blow strikes what the slash is seen to touch, all along it, and nothing beyond', () => {
  const E = 0, S = Math.PI / 2, W = Math.PI, N = -Math.PI / 2
  // To its full drawn reach, and as far again as the edge of the body.
  for (const [w, x, y] of [[E, 1, 0], [W, -1, 0], [S, 0, 1], [N, 0, -1]]) {
    for (const d of [0.5, 0.9, 1.4]) assert.ok(strikes(x * d, y * d, w), `missed at ${d} towards ${x},${y}`)
    assert.ok(!strikes(x * 3.2, y * 3.2, w), `struck far off towards ${x},${y}`)
    assert.ok(!strikes(-x * 1.1, -y * 1.1, w), `struck behind, facing ${x},${y}`)
  }
  assert.ok(strikes(1.7, 0, E) && !strikes(1.95, 0, E), 'the edge of the body is where the slash should first touch')
  // The ends of the sweep, up and down the screen.
  assert.ok(strikes(0.5, -1.2, E) && strikes(0.5, 1.2, E))
  // A big body is touched from further off than a small one.
  assert.ok(strikes(2, 0, E, 1.9) && !strikes(2, 0, E, 0.75))
  // However tall, one whose feet are far from the slash isn't struck for its head being seen over it.
  assert.ok(!strikes(0, 3, S, 1.9))
  // Over the slash is out of its way.
  assert.ok(!strikes(1.2, 0, E, 1, 1.4))
})

test('one who runs into the slash while it sweeps is struck, and only once', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 2.4, sim.player.y, 1)
  a.size = 1; a.traits!.poise = 0; a.mood = 'chase'; a.timer = 9
  sim.swing(0)
  for (let t = 0; t < 0.3; t += DT) { if (a.stun <= 0) a.vx = -9; sim.step(DT, { x: 0, y: 0 }) }
  assert.equal(sim.happenings.filter(h => h.kind === 'hit').length, 1)
})

test('those who stand firm are not moved', () => {
  const sim = field(), firm = sim.spawn('guard', sim.player.x + 1.2, sim.player.y, 5)
  sim.swing(0)
  until(sim, () => false, 0.3)
  assert.deepEqual([firm.kx, firm.stun, sim.happenings.filter(h => h.kind === 'block').length], [0, 0, 1])
})

test('a blow flicked back strikes one close behind, and the player runs on, slowed far less than by turning round', () => {
  const run = (after: (sim: Sim, t: number) => { x: number; y: number }, flick: number | null) => {
    const sim = field(), p = sim.player, west = () => ({ x: -1, y: 0 })
    until(sim, () => false, 0.6, west)
    const a = sim.spawn('roam', p.x + 1.2, p.y, 1), from = p.x
    a.size = 1; a.traits!.poise = 0; a.traits!.pace = 1; a.mood = 'chase'; a.vx = -4.4; a.timer = 9
    sim.swing(Math.PI)
    const faced: number[] = []
    for (let t = 0; t < 1.1; t += DT) {
      if (flick !== null && t >= flick) { sim.flick(); flick = null }
      sim.step(DT, after(sim, t))
      faced.push(Math.cos(p.facing))
    }
    return { sim, a, went: from - p.x, faced, hit: sim.happenings.some(h => h.kind === 'hit' && h.actor === a) }
  }
  const back = (_: Sim, t: number) => ({ x: t > 0.1 && t < 0.6 ? 1 : -1, y: 0 })
  const plain = run(() => ({ x: -1, y: 0 }), null), flicked = run(back, 0.15), turned = run(back, null)
  assert.ok(!plain.hit && flicked.hit)
  assert.ok(flicked.went < plain.went - 0.2 && flicked.went > turned.went + 1.5, `on ${plain.went}, flicked ${flicked.went}, turned ${turned.went}`)
  // Round to the rear, and facing the way it runs again well before the end.
  assert.ok(Math.max(...flicked.faced) > 0.99 && flicked.faced.at(-1)! < -0.99 && flicked.faced[30] < -0.9)
})

test('a blow can be flicked only at once, and only by one who is running', () => {
  const late = field()
  until(late, () => false, 0.6, () => ({ x: -1, y: 0 }))
  late.swing(Math.PI)
  assert.ok(late.flickable !== null)
  until(late, () => false, 0.35, () => ({ x: -1, y: 0 }))
  assert.equal(late.flickable, null)
  late.flick()
  assert.ok(Math.cos(late.swungAt) < -0.99)
  const still = field()
  still.swing(0)
  assert.equal(still.flickable, null)
})

test('after a flick, a cursor left behind the player turns them round in the end', () => {
  const sim = field()
  until(sim, () => false, 0.6, () => ({ x: -1, y: 0 }))
  sim.swing(Math.PI)
  sim.flick()
  until(sim, () => false, 1.2, () => ({ x: 1, y: 0 }))
  assert.ok(sim.player.vx > 4)
})
