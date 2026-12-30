import assert from 'node:assert/strict'
import { test } from 'node:test'
import { EFFECTS } from '../src/sound/effects.ts'
import type { Synth } from '../src/sound/synth.ts'
import { PERSON } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import type { Actor, Sim } from '../src/world/sim.ts'
import { DT, field, until } from './field.ts'

/** An ambusher that has just sprung at a player standing still, and the time since. */
function sprung(way: number): { sim: Sim; a: Actor } {
  const sim = field(), a = sim.spawn('ambush', sim.player.x + Math.cos(way) * 2.3, sim.player.y + Math.sin(way) * 2.3, 3)
  assert.ok(until(sim, () => a.mood === 'chase', 1) < 1)
  return { sim, a }
}

test('an ambush takes nearly a second to land, whether the player stands, closes or runs', () => {
  for (let i = 0; i < 8; i++) for (const go of [-1, 0, 1]) {
    const way = (i / 8) * 6.28, { sim } = sprung(way)
    const took = until(sim, () => !!sim.encounter, 3, () => ({ x: Math.cos(way) * go, y: Math.sin(way) * go }))
    assert.ok(took > 0.8 && took < 1.3, `${took} going ${go}`)
  }
})

test('attacking while an ambusher springs parries it, whichever way the player aims, and it dies', () => {
  for (let i = 0; i < 8; i++) for (const wait of [0.03, 0.25, 0.5, 0.85]) {
    const way = (i / 8) * 6.28, { sim, a } = sprung(way)
    until(sim, () => false, wait)
    sim.act(way + Math.PI)
    assert.ok(!sim.actors.includes(a) && !sim.encounter, `after ${wait}`)
    assert.ok(sim.happenings.some(h => h.kind === 'parry'))
    until(sim, () => false, 1)
    assert.equal(sim.encounter, null)
  }
})

test('an alert player, who needs half a second or a little more, parries four ambushes in five; and it is seen to gather itself, go up and come down', () => {
  const r = rng(5), hand = () => 0.5 + (r() + r() + r()) * 0.17
  let parried = 0
  for (let i = 0; i < 100; i++) {
    const { sim } = sprung(i), after = hand(), go = r() < 0.5 ? 1 : 0, way = r() * 6.28
    until(sim, () => !!sim.encounter, after, () => ({ x: Math.cos(way) * go, y: Math.sin(way) * go }))
    sim.act()
    if (!sim.encounter) parried++
  }
  assert.ok(parried >= 80, `${parried} of 100`)
  const { sim, a } = sprung(1)
  let high = 0
  until(sim, () => a.z > 0, 1)
  const up = until(sim, () => { high = Math.max(high, a.z); return !!sim.encounter }, 2)
  assert.ok(high > 1 && high < 1.3 && up > 0.5, `${high} high, ${up} s`)
})

test('every ambush is told of alike, once, as it springs and no sooner, and nothing else is', () => {
  for (let region = 0; region < 9; region++) for (const strength of [1, 3, 5]) {
    const sim = field(), a = sim.spawn('ambush', sim.player.x + 4, sim.player.y, strength, region), told: string[] = []
    const look = () => { for (const h of sim.happenings.splice(0)) if (h.actor === a) told.push(h.kind); return a.mood !== 'hidden' }
    until(sim, look, 3)
    assert.ok(!told.includes('ambush') && a.mood === 'hidden')
    until(sim, look, 2, () => ({ x: 1, y: 0 }))
    look()
    assert.deepEqual(told.filter(k => k !== 'rustle'), ['ambush'], a.name)
    until(sim, () => { look(); return !!sim.encounter }, 2)
    assert.equal(told.filter(k => k === 'ambush').length, 1)
  }
  // One sound, with nothing left to chance in it, and no land, strength or kind asked about.
  const play = () => { const all: unknown[] = []; EFFECTS.ambush({ tone: (t: unknown) => all.push(t), hiss: (h: unknown) => all.push(h) } as unknown as Synth); return all }
  assert.deepEqual(play(), play())
  for (const [name, make] of Object.entries(EFFECTS)) if (name !== 'ambush') assert.notEqual(String(make), String(EFFECTS.ambush))
})

test('an attack before the ambusher shows itself, or after it lands, parries nothing', () => {
  const early = field(), a = early.spawn('ambush', early.player.x + 2.7, early.player.y, 3)
  early.swing(0)
  assert.ok(early.actors.includes(a))
  until(early, () => a.mood === 'chase', 1, () => ({ x: 1, y: 0 }))
  early.swing(0)
  assert.ok(early.actors.includes(a), 'a blow so soon after the last should not come')
  // But there is time for another, which there wasn't once.
  until(early, () => false, 0.45)
  early.act(0)
  assert.ok(!early.encounter && !early.actors.includes(a))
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
  a.traits!.poise = 0; a.traits!.pace = 0.9; a.mood = 'chase'; a.grit = 9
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
function strikes(dx: number, dy: number, toward: number, size = 1, z = 0, girth = PERSON): boolean {
  const sim = ring
  sim.actors.length = 0
  until(sim, () => false, 0.6)
  const a = sim.spawn('roam', sim.player.x + dx, sim.player.y + dy, 1)
  a.size = size; a.traits!.poise = 0; a.traits!.girth = girth
  sim.swing(toward)
  // Held where it is for the length of the sweep.
  for (let t = 0; t < 0.45 && a.stun <= 0; t += DT) { a.x = sim.player.x + dx; a.y = sim.player.y + dy; a.z = z; a.vz = 0; a.mood = 'idle'; sim.step(DT, { x: 0, y: 0 }) }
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
  // An end that reaches one standing a little behind strikes it, on either side and whichever way the blow goes.
  for (const s of [1, -1]) assert.ok(strikes(1.18 * s, 0.29, N) && strikes(1.18 * s, -0.29, S) && strikes(0.05, 1.1 * s, E) && strikes(-0.05, 1.1 * s, W) && !strikes(-0.25, 1.1 * s, E))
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

test('a second blow lands as well as the first, however soon it comes', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 1.1, sim.player.y, 1)
  a.size = 1; a.traits!.poise = 0; a.mood = 'chase'; a.grit = 9
  for (let n = 1; n <= 4; n++) {
    a.x = sim.player.x + 1.1; a.kx = 0
    sim.swing(0)
    until(sim, () => false, 0.6)
    assert.equal(sim.happenings.filter(h => h.kind === 'hit').length, n)
  }
  assert.ok(!sim.happenings.some(h => h.kind === 'block'))
})

test('after one, two or three blows a mob has had enough, goes home and leaves the player be for a while', () => {
  const took: number[] = []
  for (let i = 0; i < 24; i++) {
    const sim = field(), p = sim.player, a = sim.spawn('roam', p.x + 1.1, p.y, 1)
    for (let n = 0; n < i * 3; n++) sim['random']()
    a.size = 1; a.traits!.poise = 0; a.mood = 'chase'
    let n = 0
    for (; n < 5 && !sim.happenings.some(h => h.kind === 'quit'); n++) {
      a.x = p.x + 1.1; a.y = p.y; a.kx = 0
      sim.swing(0)
      until(sim, () => a.stun > 0, 0.4)
      until(sim, () => a.stun <= 0, 3)
      sim.step(DT, { x: 0, y: 0 })
    }
    took.push(n)
    // Right beside it, and nothing comes of it.
    a.x = p.x + 1.5; a.y = p.y
    until(sim, () => !!sim.encounter || ['chase', 'notice'].includes(a.mood), 15)
    assert.ok(!sim.encounter && !['chase', 'notice'].includes(a.mood), `${a.mood} after ${n}`)
    assert.ok(until(sim, () => a.mood === 'chase', 30) < 30, 'it never forgets')
  }
  for (const n of [1, 2, 3]) assert.ok(took.filter(t => t === n).length >= 3, took.join())
  assert.ok(Math.max(...took) === 3)
})

test('a blow can be cut short by another, which goes back the other way, and after a rest they begin as before', () => {
  const sim = field(), ways: number[] = []
  for (let i = 0; i < 5; i++) { sim.swing(0); ways.push(sim.sweepWay); until(sim, () => false, 0.15); assert.ok(sim.sinceSwing < 0.2) }
  assert.deepEqual(ways, [1, -1, 1, -1, 1])
  assert.equal(sim.happenings.filter(h => h.kind === 'swing').length, 5)
  until(sim, () => false, sim.measure + 0.1)
  sim.swing(0)
  assert.equal(sim.sweepWay, 1)
})

test('a blow that goes back sweeps from the other side', () => {
  // South of a blow to the east is where a clockwise one ends, and one going back begins.
  const when = (back: boolean, y: number) => {
    const sim = field(), a = sim.spawn('roam', sim.player.x + 0.35, sim.player.y + y, 1)
    a.size = 0.8; a.traits!.poise = 0
    const hold = () => { a.x = sim.player.x + 0.35; a.y = sim.player.y + y; a.vx = a.vy = 0; a.mood = 'idle' }
    if (back) { a.x += 9; sim.swing(0); until(sim, () => false, 0.45) }
    sim.swing(0)
    let t = 0
    for (; t < 0.4 && a.stun <= 0; t += DT) { hold(); sim.step(DT, { x: 0, y: 0 }) }
    return t
  }
  assert.ok(when(false, 1.25) > when(false, -1.25) + 0.05 && when(true, -1.25) > when(true, 1.25) + 0.05)
})

test('hammering away strikes no one more often than a few good blows, parries nothing, and leaves the player free to turn', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 1.1, sim.player.y, 1)
  a.size = 1; a.traits!.poise = 0; a.grit = 99
  for (let t = 0, n = 0; t < 3; t += DT) { if (t >= n * 0.1) { sim.swing(0); n++ } a.x = sim.player.x + 1.1; a.y = sim.player.y; sim.step(DT, { x: 0, y: 0 }) }
  const hits = sim.happenings.filter(h => h.kind === 'hit').length
  assert.ok(hits >= 4 && hits <= 10, `${hits} hits in three seconds`)
  const { sim: other, a: foe } = sprung(0)
  other.sinceSwing = 0.2
  other.act(0)
  assert.ok(other.actors.includes(foe) && !other.happenings.some(h => h.kind === 'parry'))
  const walk = field(), p = walk.player
  for (let t = 0, n = 0; t < 1.5; t += DT) { if (t >= n * 0.15) { walk.swing(Math.PI / 2); n++ } walk.step(DT, t < 0.2 ? { x: 1, y: 0, aim: 0 } : { x: 0, y: 1, aim: Math.PI / 2 }) }
  assert.ok(p.vy > 4 && Math.abs(p.vx) < 0.3, `${p.vx}, ${p.vy}`)
})

test('those who stand firm are not moved', () => {
  const sim = field(), firm = sim.spawn('guard', sim.player.x + 1.2, sim.player.y, 5)
  sim.swing(0)
  until(sim, () => false, 0.3)
  assert.deepEqual([firm.kx, firm.stun, sim.happenings.filter(h => h.kind === 'block').length], [0, 0, 1])
})

test('while a blow lasts the cursor turns the slash and not the walk, and then the walk follows the cursor', () => {
  const west = { x: -1, y: 0 }
  const run = (point: ((t: number) => number) | null) => {
    const sim = field(), p = sim.player
    until(sim, () => false, 0.6, () => west)
    const a = sim.spawn('roam', p.x + 1.2, p.y, 1), from = [p.x, p.y]
    a.size = 1; a.traits!.girth = PERSON; a.traits!.poise = 0; a.traits!.pace = 1; a.mood = 'chase'; a.vx = -4.4; a.timer = 9
    if (point) sim.swing(Math.PI)
    let rear = false
    for (let t = 0; t < 0.39; t += DT) {
      const aim = point ? point(t) : Math.PI
      // The steering goes where the cursor does, as it does in the game.
      sim.step(DT, { x: Math.cos(aim), y: Math.sin(aim), aim })
      rear ||= Math.cos(p.facing) > 0.99
    }
    return { sim, went: from[0] - p.x, aside: Math.abs(p.y - from[1]), rear, hit: a.stun > 0 }
  }
  const plain = run(null), ahead = run(() => Math.PI), behind = run(t => (t > 0.08 ? 0 : Math.PI))
  assert.ok(!ahead.hit && behind.hit && behind.rear)
  // A blow that lands holds the world still for a moment, which is all that sets them apart.
  assert.ok(Math.abs(behind.went - plain.went) < 0.3 && behind.aside < 0.01, `${behind.went} of ${plain.went}, ${behind.aside} aside`)
  const p = behind.sim.player
  until(behind.sim, () => false, 0.5, () => ({ x: 1, y: 0 }))
  assert.ok(p.vx > 4 && Math.cos(p.facing) > 0.99, 'afterwards they go where the cursor is')
})

test('letting go during a blow stops the player, and one standing still stays so while they aim', () => {
  const sim = field()
  until(sim, () => false, 0.6, () => ({ x: -1, y: 0 }))
  sim.swing(Math.PI)
  for (let t = 0; t < 0.35; t += DT) sim.step(DT, { x: 0, y: 0, released: true, aim: 0 })
  assert.ok(Math.abs(sim.player.vx) < 0.3)
  const still = field(), at = still.player.x
  still.swing(0)
  for (let t = 0; t < 0.35; t += DT) still.step(DT, { x: 0, y: 0, released: true, aim: 2 })
  assert.ok(still.player.x === at && Math.abs(still.swungAt - 2) < 0.01)
})

test('a slash carried right round strikes everyone it passes, once each', () => {
  const sim = field(), p = sim.player
  const ring4 = [0, 1, 2, 3].map(i => { const a = sim.spawn('roam', p.x + Math.cos(i * 1.57) * 1.3, p.y + Math.sin(i * 1.57) * 1.3, 1); a.size = 1; a.traits!.poise = 0; a.timer = 9; a.tx = a.x; a.ty = a.y; return a })
  sim.swing(0)
  for (let t = 0; t < 0.6; t += DT) sim.step(DT, { x: 0, y: 0, aim: Math.min(6.28, t * 18) })
  assert.ok(ring4.every(a => a.stun > 0))
  assert.equal(sim.happenings.filter(h => h.kind === 'hit').length, 4)
})

test('a blow does nothing to a courier but send it further off, running, whatever it was doing', () => {
  for (const mood of ['idle', 'flee', 'peek', 'trip'] as const) {
    const sim = field(), p = sim.player, a = sim.spawn('flee', p.x + 1.4, p.y, 1)
    a.mood = mood; a.timer = 5; a.nerve = 9
    sim.swing(0)
    sim.happenings = []
    const seen: string[] = []
    for (let t = 0; t < 0.6; t += DT) { sim.step(DT, { x: 0, y: 0 }); seen.push(...sim.happenings.filter(h => h.actor === a).map(h => h.kind)); sim.happenings = []; assert.ok(a.stun <= 0, 'stunned') }
    assert.equal(seen.filter(k => k === 'bounce').length, 1, mood)
    assert.ok(!seen.includes('hit'))
    assert.ok(Math.hypot(a.x - p.x, a.y - p.y) > 3.4 && a.x > p.x, `${mood}: ${Math.hypot(a.x - p.x, a.y - p.y)}`)
    assert.ok(a.fled && sim.actors.includes(a) && !sim.encounter)
  }
})
