import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Hurdle, isNeutral, tileAt } from '../src/world/area.ts'
import { TIPTOE } from '../src/world/dungeon.ts'
import { Sim, WALK } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'
import { walk } from './walker.ts'

const still = { x: 0, y: 0 }
/** The dragon lives under no-man's land; what lies under the others is in deep.test.ts. */
const dens = (sim: Sim) => sim.world.sites.filter(s => s.kind === 'dungeon' && isNeutral(s.region))
/** The player just inside a dungeon, whose guard has been seen to. */
function below(n = 0, alone = true): Sim {
  const sim = new Sim(7, 4, worldSeven()), site = dens(sim)[n]
  sim.actors.length = 0
  Object.assign(sim.player, { x: site.ex, y: site.ey })
  sim.step(DT, still); sim.enter()
  assert.equal(sim.area.kind, 'dungeon')
  if (alone) sim.actors.length = 0
  until(sim, () => false, 0.4)
  return sim
}
const denOf = (sim: Sim) => sim.area.den!
/** Puts the player in her chamber, as she draws breath. */
function chamber(sim = below()): Sim {
  Object.assign(sim.player, { x: 10.5, y: 21.5, z: 0, vx: 0, vy: 0 })
  Object.assign(denOf(sim).dragon, { phase: 'snore', left: 0.9, breaths: 2, tickle: 0, voiced: 0 })
  return sim
}

test('the fires can all be reached and lit, which opens the gate, and not before', () => {
  const sim = below(), den = denOf(sim)
  assert.equal(den.fires.length, 3)
  den.fires.forEach((f, i) => {
    assert.ok(!den.open)
    assert.ok(den.gate.every(k => sim.area.blocked[k]))
    sim.visit(f.site)
    assert.ok(until(sim, () => f.lit, 30) < 30, `fire ${i}`)
  })
  assert.ok(den.open)
  // Then on through the gate, to the threshold of the chamber.
  assert.ok(walk(sim, 10.5, 25.5, () => sim.player.y < 26, 40))
})

test('standing still in her chamber is safe for as long as one likes', () => {
  const sim = chamber()
  let hushes = 0
  until(sim, () => { hushes += sim.happenings.filter(h => h.kind === 'hush').length; assert.ok(!sim.happenings.some(h => h.kind === 'sneeze' || h.kind === 'ah')); sim.happenings = []; return false }, 90)
  assert.ok(hushes > 10)
  assert.equal(sim.soot, 0)
})

test('walking on while she listens ends in a sneeze, which blows the player back to the door, black but unharmed', () => {
  const sim = chamber(), d = denOf(sim).dragon
  let ahs = 0
  const north = () => ({ x: Math.sin(sim.time * 3), y: -0.3 })
  assert.ok(until(sim, () => { ahs += sim.happenings.filter(h => h.kind === 'ah').length; const s = sim.happenings.some(h => h.kind === 'sneeze'); sim.happenings = []; return s }, 20, north) < 20)
  assert.ok(ahs >= 3, 'with fair warning')
  assert.equal(d.phase, 'snore')
  assert.ok(until(sim, () => !sim.tumbling, 2, north) < 1.2)
  assert.ok(Math.hypot(sim.player.x - 10.5, sim.player.y - 23) < 0.6)
  assert.ok(sim.soot > 5 && !sim.encounter)
  assert.ok(until(sim, () => sim.soot === 0, 12) < 12)
})

test('tiptoeing is never heard, and one who walks while she snores and stops when she stops gets to the chest', () => {
  for (const careful of [true, false]) for (let n = 0; n < 4; n++) {
    const sim = chamber(below(n)), { dragon } = denOf(sim), chest = sim.area.sites.find(s => s.piece === 'chest')!, p = sim.player
    for (let i = 0; i < n * 7; i++) (sim as unknown as { random(): number }).random()
    const steer = () => {
      const listening = dragon.phase === 'hush', x = p.y > 9.6 && [18.5, 15.5, 16.5, 13.5, 10.5].some(y => Math.abs(p.y - y) < 1.2) ? 9.1 - p.x : chest.x - p.x, y = chest.y + 1 - p.y, d = Math.hypot(x, y) || 1
      // A person takes a moment to see that she has stopped.
      const pace = careful ? (TIPTOE / WALK) * 0.9 : listening && dragon.since > 0.25 ? 0 : 1
      return { x: (x / d) * pace, y: (y / d) * pace }
    }
    assert.ok(until(sim, () => { assert.equal(sim.soot, 0, `${careful ? 'tiptoe' : 'stop and go'} ${n}: heard`); return sim.near === chest }, 60, steer) < 60, `at ${p.x}, ${p.y}`)
    sim.act()
    assert.ok(sim.chestOpen && dragon.tame)
    // She says something, and minds nothing after that.
    assert.ok(until(sim, () => sim.speech?.of === dragon.site, 6) < 6)
    until(sim, () => { assert.equal(sim.soot, 0); return false }, 12, () => ({ x: Math.sin(sim.time * 2), y: 0 }))
  }
})

test('no run of snores is long enough to cross her chamber on', () => {
  const sim = chamber()
  let longest = 0, run = 0
  until(sim, () => { run = denOf(sim).dragon.phase === 'snore' ? run + DT : 0; longest = Math.max(longest, run); return false }, 120)
  assert.ok(longest > 2 && longest * WALK < denOf(sim).threshold - 10, `${longest} s`)
})

test('a pot breaks, and leaves its place free', () => {
  const sim = below(), pot = denOf(sim).pots.at(-1)!, p = sim.player
  Object.assign(p, { x: pot.x - 1, y: pot.y }); sim.sinceSwing = 9
  sim.step(DT, still)
  sim.swing(0)
  until(sim, () => !pot.whole, 0.4)
  assert.ok(!pot.whole && !sim.area.blocked[tileAt(sim.area, pot.x, pot.y)])
})

test('a hole sets one back and nothing worse, and every hole has ground to land on beyond it', () => {
  const { area: a } = below()
  for (let k = 0; k < a.hurdle.length; k++) {
    if (a.hurdle[k] !== Hurdle.Pit) continue
    const open = (n: number) => !a.blocked[n] && !a.hurdle[n]
    const across = (d: number) => a.hurdle[k - d] !== Hurdle.Pit && a.hurdle[k + d] !== Hurdle.Pit
    assert.ok([1, a.w].some(d => across(d) && (open(k - d) || open(k + d))) || [1, a.w].some(d => a.hurdle[k + d] === Hurdle.Pit || a.hurdle[k - d] === Hurdle.Pit))
  }
})

test('a dungeon is left as it was found: by its door or at a word, and what was done in it stays done', () => {
  const sim = below(1, false), site = dens(sim)[1], mobs = sim.actors
  assert.equal(mobs.length, 2)
  denOf(sim).fires[0].lit = true
  assert.ok(until(sim, () => sim.area.kind === 'world', 4, () => ({ x: 0, y: 1 })) < 4, 'out by the way in')
  assert.equal(sim.actors, sim.mobs)
  assert.ok(Math.hypot(sim.player.x - site.ex, sim.player.y - site.ey) < 1.5)
  until(sim, () => false, 0.5)
  Object.assign(sim.player, { x: site.ex, y: site.ey }); sim.actors = []
  sim.step(DT, still); sim.enter()
  assert.ok(denOf(sim).fires[0].lit && sim.actors === mobs)
  sim.leave()
  assert.equal(sim.area.kind, 'world')
})
