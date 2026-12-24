import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Behavior, rollMob, sizeOf } from '../src/world/mobs.ts'
import { rng } from '../src/world/rng.ts'
import { type Actor, Sim } from '../src/world/sim.ts'

const DT = 1 / 60

/** The player alone on a flat open field of green land. */
function field(): Sim {
  const sim = new Sim(7, 4), a = sim.world
  a.blocked.fill(0); a.hurdle.fill(0); a.ground.fill(0); a.level.fill(1); a.region.fill(4)
  a.sites.length = 0
  sim.actors.length = 0
  sim.player.x = sim.player.y = sim.player.safeX = sim.player.safeY = 80.5
  for (let i = 0; i < 150; i++) sim.step(DT, { x: 0, y: 0 })
  return sim
}
const gap = (sim: Sim, a: Actor) => Math.hypot(a.x - sim.player.x, a.y - sim.player.y)
/** Steps until something is so, and says how long that took, or Infinity. */
function until(sim: Sim, so: () => boolean, seconds: number, steer: () => { x: number; y: number } = () => ({ x: 0, y: 0 })): number {
  for (let t = 0; t < seconds; t += DT) { if (so()) return t; sim.step(DT, steer()) }
  return so() ? seconds : Infinity
}

test('roaming mobs run at many paces: some a little faster than the player, some far slower', () => {
  const r = rng(1), paces: number[] = []
  for (let i = 0; i < 1000; i++) paces.push(rollMob('roam', i % 5, 1 + (i % 5), r).pace)
  const share = (f: (p: number) => boolean) => paces.filter(f).length / paces.length
  assert.ok(share(p => p > 1) > 0.1 && share(p => p > 1) < 0.4, `faster: ${share(p => p > 1)}`)
  assert.ok(share(p => p < 0.65) > 0.15, `much slower: ${share(p => p < 0.65)}`)
  assert.ok(Math.max(...paces) < 1.2)
})

test('more life is a bigger mob, within a range', () => {
  for (let life = 1; life < 60; life++) assert.ok(sizeOf(life + 1) >= sizeOf(life))
  assert.equal(sizeOf(0), 0.75)
  assert.equal(sizeOf(99), 1.9)
  const r = rng(2)
  for (const b of ['roam', 'guard', 'ambush', 'flee'] as Behavior[])
    for (let i = 0; i < 200; i++) { const m = rollMob(b, i % 5, 3, r); assert.equal(m.size, sizeOf(m.life)) }
})

test('a faster mob gains on the player and a slower one falls behind', () => {
  for (const [pace, gains] of [[1.12, true], [0.6, false]] as const) {
    const sim = field(), a = sim.spawn('roam', sim.player.x - 3, sim.player.y, 1)
    a.traits!.pace = pace; a.traits!.wind = 99
    until(sim, () => a.mood === 'chase', 2)
    const before = gap(sim, a)
    until(sim, () => !!sim.encounter, 1.5, () => ({ x: 1, y: 0 }))
    assert.equal(gap(sim, a) < before, gains, `pace ${pace}: ${before} to ${gap(sim, a)}`)
  }
})

test('a guard never leaves its post, can be challenged, and is still there afterwards', () => {
  const sim = field(), a = sim.spawn('guard', 83.5, 80.5, 5)
  until(sim, () => false, 3)
  assert.deepEqual([a.x, a.y, sim.encounter], [83.5, 80.5, null])
  until(sim, () => sim.guard === a, 3, () => ({ x: 1, y: 0 }))
  sim.enter()
  assert.equal(sim.encounter?.how, 'challenge')
  sim.dismiss()
  until(sim, () => false, 1, () => ({ x: 1, y: 0 }))
  assert.deepEqual([a.x, a.y], [83.5, 80.5])
  assert.ok(gap(sim, a) > 0.6, 'the player walked through it')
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

test('a courier outruns a walk, the more so the better its loot, but its nerves let it be caught', () => {
  const r = rng(3), pace = [1, 2, 3, 4].map(loot => rollMob('flee', 0, 1, r, loot).pace)
  assert.ok(pace[0] > 1 && pace[3] < 1.2 && pace.every((p, i) => i === 0 || p > pace[i - 1]), pace.join())
  let caught = 0, peeks = 0, trips = 0
  for (let i = 0; i < 30; i++) {
    const sim = field(), a = sim.spawn('flee', sim.player.x + 5, sim.player.y + i / 9, 1), from = gap(sim, a)
    for (let n = 0; n < i * 7; n++) sim['random']()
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
  assert.ok(caught >= 12, `caught ${caught} of 30`)
  assert.ok(peeks >= 15 && trips >= 10, `${peeks} peeks and ${trips} trips`)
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
  assert.ok(!sim.encounter && a.stun > 0)
  sim.act()
  assert.equal(sim.encounter?.foe, g)
})

test('sent to a guard, the player walks up and challenges it, and goes round one on the way elsewhere', () => {
  const sim = field(), g = sim.spawn('guard', 86.5, 80.5, 5)
  sim.visit(g)
  assert.ok(until(sim, () => sim.encounter?.foe === g, 4) < 4)
  sim.dismiss()
  sim.player.x = 81.5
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

test('a blow throws back and stuns, buys a little time, and destroys nothing', () => {
  const sim = field(), a = sim.spawn('roam', sim.player.x + 1.1, sim.player.y, 1)
  a.traits!.poise = 0; a.traits!.pace = 0.9; a.mood = 'chase'
  sim.swing(0)
  const at = a.x
  until(sim, () => false, 0.5)
  assert.ok(a.x > at + 0.8 && a.stun > 0, `thrown ${a.x - at}`)
  assert.equal(sim.encounter, null)
  sim.swing(0)
  until(sim, () => a.stun <= 0, 3)
  assert.ok(sim.actors.includes(a))
  assert.ok(until(sim, () => !!sim.encounter, 6) < 6, 'it never came back')
})

test('those who stand firm are not moved, and one behind the player is not struck', () => {
  const sim = field(), firm = sim.spawn('guard', sim.player.x + 1.2, sim.player.y, 5), behind = sim.spawn('roam', sim.player.x - 1.1, sim.player.y, 1)
  sim.swing(0)
  assert.deepEqual([firm.kx, firm.stun, behind.stun], [0, 0, 0])
})
