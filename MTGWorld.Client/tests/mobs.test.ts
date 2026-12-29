import { GUARD_LIFE } from '../src/world/waylayers.ts'
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { GUARD_SIZE, type Behavior, rollMob, runningPace, sizeOf, TETHER } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import { SOLID } from '../src/world/area.ts'
import { type Actor, type Sim, WALK } from '../src/world/sim.ts'
import { go } from '../src/world/sim/places.ts'
import { DT, field, gap, until, worldSeven } from './field.ts'

test('roaming mobs run at many paces: many a little faster than the player, some far slower', () => {
  const r = rng(1), paces: number[] = []
  for (let i = 0; i < 3000; i++) paces.push(rollMob('roam', i % 5, 1 + (i % 5), r, 0, i % 30).pace)
  const share = (f: (p: number) => boolean) => paces.filter(f).length / paces.length
  assert.ok(share(p => p > 1) > 0.4 && share(p => p > 1) < 0.7, `faster: ${share(p => p > 1)}`)
  assert.ok(share(p => p < 0.8) > 0.12, `much slower: ${share(p => p < 0.8)}`)
  assert.ok(Math.max(...paces) <= 1.2)
})

test('more life is a bigger mob, within a range', () => {
  for (let life = 1; life < 60; life++) assert.ok(sizeOf(life + 1) >= sizeOf(life))
  assert.equal(sizeOf(0), 0.75)
  assert.equal(sizeOf(99), 1.9)
  const r = rng(2)
  for (const b of ['roam', 'guard', 'ambush', 'flee'] as Behavior[])
    for (let i = 0; i < 200; i++) { const m = rollMob(b, i % 5, 3, r); assert.equal(m.size, b === 'guard' ? sizeOf(Math.max(m.life, GUARD_LIFE[0])) * GUARD_SIZE : sizeOf(m.life)) }
})

test('a faster mob gains on the player and a slower one falls behind', () => {
  for (const [pace, gains] of [[1.12, true], [0.6, false]] as const) {
    const sim = field(), a = sim.spawn('roam', sim.player.x - 3, sim.player.y, 1)
    a.traits!.pace = pace; a.traits!.wind = 99
    until(sim, () => a.mood === 'chase', 2)
    const before = gap(sim, a)
    // Long enough for its surges and its breathers to even out.
    until(sim, () => !!sim.encounter, 4, () => ({ x: 1, y: 0 }))
    assert.equal(gap(sim, a) < before, gains, `pace ${pace}: ${before} to ${gap(sim, a)}`)
  }
})

test('a guard never leaves its post, can be challenged, and is gone once beaten', () => {
  const sim = field(), a = sim.spawn('guard', 83.5, 80.5, 5)
  until(sim, () => false, 3)
  assert.deepEqual([a.x, a.y, sim.encounter], [83.5, 80.5, null])
  until(sim, () => false, 1.5, () => ({ x: 1, y: 0 }))
  assert.deepEqual([a.x, a.y], [83.5, 80.5])
  assert.ok(gap(sim, a) > 0.6, 'the player walked through it')
  assert.equal(sim.guard, a)
  sim.enter()
  assert.equal(sim.encounter?.how, 'challenge')
  until(sim, () => !sim.encounter, 1)
  assert.ok(!sim.actors.includes(a) && !sim.guard)
})

test('whoever the player has met is dead when the meeting is over, and no one else is', () => {
  for (const b of ['roam', 'ambush', 'flee'] as Behavior[]) {
    const sim = field(), a = sim.spawn(b, sim.player.x + 0.5, sim.player.y, 1), other = sim.spawn('guard', 95, 95, 5)
    if (b !== 'ambush') a.mood = b === 'flee' ? 'trip' : 'chase'
    assert.ok(until(sim, () => !!sim.encounter, 2) < 2, b)
    assert.ok(sim.actors.includes(a))
    until(sim, () => !sim.encounter, 1)
    assert.deepEqual(sim.actors, [other])
    assert.equal(sim.happenings.filter(h => h.kind === 'die').length, 1)
  }
})

test('a courier outruns a walk, the more so the better its loot, but its nerves let it be caught', () => {
  const r = rng(3), pace = [1, 2, 3, 4].map(loot => rollMob('flee', 0, 1, r, loot).pace)
  assert.ok(pace[0] > 1 && pace[3] < 1.2 && pace.every((p, i) => i === 0 || p > pace[i - 1]), pace.join())
  let caught = 0, peeks = 0, trips = 0
  for (let i = 0; i < 30; i++) {
    const sim = field()
    // Chances of its own from before the courier is picked, or all of them would be the same one.
    ;(sim as unknown as { random(): number }).random = rng(1000 + i * 7919)
    const a = sim.spawn('flee', sim.player.x + 5, sim.player.y + i / 9, 1), from = gap(sim, a)
    let was = ''
    const chase = () => {
      if (a.mood !== was && a.mood === 'peek') peeks++
      if (a.mood !== was && a.mood === 'trip') trips++
      was = a.mood
      const d = gap(sim, a)
      return { x: (a.x - sim.player.x) / d, y: (a.y - sim.player.y) / d }
    }
    until(sim, () => false, 1.2)
    assert.ok(gap(sim, a) > from + 0.7, 'it did not run')
    if (until(sim, () => !!sim.encounter, 25, chase) < 25) { caught++; assert.equal(sim.encounter?.how, 'loot') }
  }
  assert.ok(caught >= 22, `caught ${caught} of 30`)
  assert.ok(peeks >= 35 && trips >= 25, `${peeks} peeks and ${trips} trips`)
})

test('a meeting is over by itself in half a second', () => {
  const sim = field(), a = sim.spawn('guard', sim.player.x + 1, sim.player.y, 5)
  sim.step(DT, { x: 0, y: 0 })
  sim.act()
  assert.equal(sim.encounter?.foe, a)
  const took = until(sim, () => !sim.encounter, 2)
  assert.ok(Math.abs(took - 0.5) < 0.04, `${took}`)
})

test('the one button strikes a mob in reach before it enters or challenges anything', () => {
  const sim = field(), g = sim.spawn('guard', sim.player.x + 1, sim.player.y, 5)
  const a = sim.spawn('roam', sim.player.x - 1, sim.player.y, 1)
  a.traits!.poise = 0
  sim.step(DT, { x: 0, y: 0 })
  sim.act(Math.PI)
  until(sim, () => a.stun > 0, 0.4)
  assert.ok(!sim.encounter && a.stun > 0)
  until(sim, () => false, 0.45)
  sim.act()
  assert.equal(sim.encounter?.foe, g)
})

test('sent to a guard, the player walks up and challenges it, and goes round one on the way elsewhere', () => {
  const sim = field(), g = sim.spawn('guard', 86.5, 80.5, 5)
  sim.visit(g)
  assert.ok(until(sim, () => sim.encounter?.foe === g, 4) < 4)
  until(sim, () => !sim.encounter, 1)
  sim.player.x = 81.5
  sim.spawn('guard', 86.5, 80.5, 5)
  sim.walkTo(92.5, 80.5)
  assert.ok(until(sim, () => sim.player.x > 92.3, 5) < 5, `stuck at ${sim.player.x}, ${sim.player.y}`)
  assert.equal(sim.encounter, null)
})

test('steering by hand calls off a walk, and so does stopping', () => {
  for (const off of ['steer', 'stop']) {
    const sim = field()
    sim.walkTo(95, 80.5)
    until(sim, () => false, 0.3)
    if (off === 'stop') sim.stop(); else sim.step(DT, { x: 0, y: 1 })
    until(sim, () => false, 0.5)
    const x = sim.player.x
    until(sim, () => false, 0.5)
    assert.ok(!sim.path.length && Math.abs(sim.player.x - x) < 0.01)
  }
})

test('someone following the cursor goes round a tree rather than stopping at it', () => {
  const sim = field(), k = 80 * sim.world.w + 83
  sim.world.blocked[k] = 1
  assert.ok(until(sim, () => sim.player.x > 86, 3, () => ({ x: 1, y: 0 })) < 3, `stuck at ${sim.player.x}`)
})

test('a courier chased too long bolts out of reach and is gone, some sooner than others; one left alone stays', () => {
  const took: number[] = []
  for (let i = 0; i < 12; i++) {
    const sim = field()
    for (let n = 0; n < i * 5; n++) sim['random']()
    const a = sim.spawn('flee', sim.player.x + 5, sim.player.y, 1), alone = sim.spawn('flee', 20.5, 20.5, 1)
    // After it at its heels, but never quite there.
    const after = () => { const d = gap(sim, a), go = d > 2 ? 1 : 0; return { x: ((a.x - sim.player.x) / d) * go, y: ((a.y - sim.player.y) / d) * go } }
    let bolted = 0, t = 0
    for (; t < 60 && sim.actors.includes(a); t += DT) { if (a.mood === 'bolt') { bolted ||= t; assert.ok(!sim.encounter) } sim.step(DT, after()) }
    if (sim.encounter || sim.happenings.some(h => h.kind === 'die')) continue
    assert.ok(bolted && t - bolted < 6.1, `bolted at ${bolted}, gone at ${t}`)
    assert.ok(gap(sim, a) > 11, `gone in plain sight, ${gap(sim, a)} away`)
    assert.ok(sim.happenings.some(h => h.kind === 'escape') && sim.notice?.includes('got away'))
    assert.deepEqual(sim.actors, [alone])
    took.push(bolted)
  }
  assert.ok(took.length >= 6 && Math.max(...took) - Math.min(...took) > 3, took.map(t => t.toFixed(1)).join())
})

test('a courier that has seen the player never goes back to its business: it is caught or it is gone, whatever the player does', () => {
  const lazy = new Set(['idle', 'home', 'chase', 'fume', 'hidden'])
  const met = (i: number, far = 5) => {
    const sim = field(); (sim as unknown as { random(): number }).random = rng(40 + i * 7919)
    const a = sim.spawn('flee', sim.player.x + far, sim.player.y, 1)
    assert.ok(until(sim, () => a.mood === 'flee', 2) < 2)
    return { sim, a, there: () => sim.mobs.includes(a) }
  }
  // Let go, run from, followed for a while and then let go, or chased into a corner of rock with no way out.
  const ways: ((sim: Sim, a: Actor, t: number) => { x: number; y: number })[] = [
    () => ({ x: 0, y: 0 }), () => ({ x: -1, y: 0 }),
    (sim, a, t) => { const d = gap(sim, a), go = t < 5 && d > 2 ? 1 : 0; return { x: ((a.x - sim.player.x) / d) * go, y: ((a.y - sim.player.y) / d) * go } },
    (sim, a) => { const d = gap(sim, a), go = d > 3 ? 1 : 0; return { x: ((a.x - sim.player.x) / d) * go, y: ((a.y - sim.player.y) / d) * go } },
  ]
  for (let i = 0; i < 24; i++) {
    const { sim, a, there } = met(i), way = ways[i % 4], w = sim.world.w
    if (i % 4 === 3) for (let n = 0; n <= 12; n++) for (const [x, y] of [[88, 74 + n], [80 + (n % 9), 74], [80 + (n % 9), 86]]) sim.world.blocked[y * w + x] = SOLID
    let t = 0
    for (; t < 60 && there(); t += DT) { assert.ok(!lazy.has(a.mood), `${a.mood} after ${t}`); sim.step(DT, way(sim, a, t)) }
    assert.ok(t < 48, `still about after a minute, ${a.mood}, way ${i % 4}`)
    if (i % 4 < 2) assert.ok(t < 20 && sim.happenings.some(h => h.kind === 'escape') && sim.notice?.includes('got away'), `${t}`)
  }
  // Down a hole it comes up running.
  const hole = met(1); hole.a.mood = 'fallen'; hole.a.timer = 0.1
  until(hole.sim, () => hole.a.mood !== 'fallen', 1)
  assert.equal(hole.a.mood, 'flee')
  // Called away by somebody else, or gone in somewhere, the player finds it gone; one that never saw them is still there.
  for (const by of ['meeting', 'town']) {
    const { sim, a, there } = met(2), calm = sim.spawn('flee', 20.5, 20.5, 1), foe = sim.spawn('guard', sim.player.x + 1, sim.player.y, 5)
    if (by === 'town') go(sim, { ...worldSeven().sites.find(s => s.kind === 'town')! }, worldSeven())
    else { sim.step(DT, { x: 0, y: 0 }); sim.act(); assert.equal(sim.encounter?.foe, foe); until(sim, () => !sim.encounter, 1) }
    assert.ok(!there() && sim.mobs.includes(calm), by)
    assert.ok(sim.notice?.includes(a.name))
  }
})

test('a pursuit is never even: it surges and flags, and a player with open ground before them gets away, though a third of the time only just', () => {
  let caught = 0, chases = 0, surges = 0, long = 0, close = 0
  // Enough of them, each with chances of its own, that luck hardly comes into it.
  for (let i = 0; i < 240; i++) {
    const sim = field(), p = sim.player, color = i % 5
    ;(sim as unknown as { random(): number }).random = rng(1000 + i * 7919)
    sim.world.region.fill(color)
    const a = sim.spawn('roam', 0, p.y, 1 + ((i % 80) >> 4), color)
    a.x = a.hx = p.x - a.traits!.sight + 0.05
    const paces: number[] = []
    let near = Infinity
    until(sim, () => { near = Math.min(near, gap(sim, a)); if (a.mood === 'chase') paces.push(Math.hypot(a.vx, a.vy) / WALK / a.traits!.pace); return !!sim.encounter || a.mood === 'home' }, 20, () => ({ x: 1, y: 0 }))
    chases++
    if (sim.encounter) caught++
    if (near < 2.5) close++
    // One that is over in a moment has no time to vary.
    if (paces.length < 210) continue
    long++
    if (Math.max(...paces) > 1.25 && Math.min(...paces.slice(40)) < 0.95) surges++
  }
  // On the real maps, where there are things in the way, it is about one in five (chases.test.ts).
  assert.ok(caught / chases < 0.25, `caught ${caught} of ${chases}`)
  assert.ok(close / chases > 0.28, `${close} of ${chases} came close, ${surges} of ${long} varied`)
  assert.ok(long > 75 && surges / long > 0.65, `${surges} of ${long} varied`)
})

test('no mob is drawn far from its own ground: it runs ever slower, and turns back however close it is', () => {
  const sim = field(), a = sim.spawn('roam', 80, 80, 1), at = (strayed: number) => runningPace(a.traits!, { footing: 1, gait: 1, onHomeGround: true, running: 0, strayed })
  assert.ok(at(0) > a.traits!.pace && at(0.5) < at(0) && at(1) < a.traits!.pace * 0.7)
  for (let i = 0; i < 12; i++) {
    const sim = field(), p = sim.player, a = sim.spawn('roam', p.x - 2, p.y, 1)
    for (let n = 0; n < i * 5; n++) sim['random']()
    a.traits!.wind = 99; a.traits!.pace = 1.1
    let far = 0
    // Always just out of its hands.
    const gone = until(sim, () => { far = Math.max(far, Math.hypot(a.x - a.hx, a.y - a.hy)); if (a.mood === 'chase') p.x = Math.max(p.x, a.x + 1.2); return a.mood === 'home' }, 30, () => ({ x: 1, y: 0 }))
    assert.ok(gone < 30 && far < TETHER.far + 0.5 && far > TETHER.near, `${far} tiles, ${gone} s`)
    assert.ok(until(sim, () => a.mood === 'idle', 40, () => ({ x: 0, y: 0 })) < 40, 'it never got home')
  }
})

test('a mob goes only a little way over the border of its own land', () => {
  for (let i = 0; i < 12; i++) {
    const sim = field(), p = sim.player, w = sim.world
    // Green land as far as the player, and heath from three tiles beyond.
    for (let y = 0; y < w.h; y++) for (let x = 83; x < w.w; x++) w.region[y * w.w + x] = 5
    const a = sim.spawn('roam', p.x - 2, p.y, 1)
    for (let n = 0; n < i * 5; n++) sim['random']()
    a.traits!.pace = 1.1
    let far = 0
    const gone = until(sim, () => { far = Math.max(far, a.x - 83); if (a.mood === 'chase') p.x = Math.max(p.x, a.x + 1.2); return a.mood === 'home' }, 30, () => ({ x: 1, y: 0 }))
    assert.ok(gone < 30 && far > 2 && far < TETHER.abroad + 0.5, `${far} tiles over, ${gone} s`)
    assert.ok(until(sim, () => a.x < 83, 30) < 30, 'it never went back')
  }
})

test('a mob in pursuit goes round what lies between, rather than stopping at it', () => {
  const sim = field(), p = sim.player, a = sim.spawn('roam', p.x - 5, p.y, 1), w = sim.world.w
  // A wall like a cup, open away from the player.
  for (let j = 77; j <= 83; j++) sim.world.blocked[j * w + 78] = 1
  for (let i = 76; i <= 78; i++) sim.world.blocked[77 * w + i] = sim.world.blocked[83 * w + i] = 1
  a.traits!.sight = 9; a.traits!.pace = 1; a.mood = 'chase'; a.traits!.jumps = false
  assert.ok(until(sim, () => !!sim.encounter, 8) < 8, `${gap(sim, a)} off`)
})
