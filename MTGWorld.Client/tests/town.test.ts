import assert from 'node:assert/strict'
import { test } from 'node:test'
import { paintCharacter } from '../src/art/characters.ts'
import { type Actor, isActor, Sim } from '../src/world/sim.ts'
import { collectorsOf } from '../src/world/systems/collectors.ts'
import { DT, field, gap, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
/** A player who has just come into the nth town. */
function inTown(n = 0): Sim {
  const sim = new Sim(7, 4, worldSeven()), site = sim.world.sites.filter(s => s.kind === 'town')[n]
  sim.actors = []
  sim.player.x = site.ex; sim.player.y = site.ey
  sim.step(DT, still)
  sim.enter()
  assert.equal(sim.area.kind, 'town')
  // The world stands still for a moment as one comes in.
  until(sim, () => false, 0.5)
  return sim
}

test('no blow is struck in town, however it is asked for; a hand is held out instead', () => {
  const sim = inTown()
  for (const ask of [() => sim.act(0), () => sim.swing(0), () => sim.enter()]) {
    sim.sinceReach = 9
    ask()
    assert.ok(sim.sinceSwing > 1)
    assert.equal(sim.sinceReach, 0)
  }
  const out = field()
  out.act(0)
  assert.equal(out.sinceSwing, 0)
  assert.ok(out.sinceReach > 1)
})

test('one click on anyone in any town goes to them, and they stop, turn and speak', () => {
  for (let n = 0; n < 5; n++) {
    const sim = inTown(n)
    // Twelve, and one who collects in some towns: to speak to them opens their folder instead (trade.test).
    const collector = collectorsOf(sim).here?.who
    assert.equal(sim.actors.filter(a => a.look === 'villager' && a !== collector).length, 12)
    for (const who of sim.actors.filter(a => a.lines.length && a !== collector)) {
      sim.visit(who)
      assert.ok(until(sim, () => sim.speech?.of === who, 25) < 25, `${sim.area.name}: ${who.name}`)
      assert.ok(gap(sim, who) < 1.4)
      const x = who.x, y = who.y
      until(sim, () => false, 1)
      assert.ok(Math.hypot(who.x - x, who.y - y) < 0.3, 'they stay while they speak')
      assert.ok(Math.cos(who.facing - Math.atan2(sim.player.y - who.y, sim.player.x - who.x)) > 0.9)
    }
  }
})

test('talking again gives the next thing they have to say, and walking off ends it', () => {
  const sim = inTown(), who = sim.actors[0], heard = new Set<string>()
  sim.visit(who)
  until(sim, () => !!sim.speech, 25)
  for (let i = 0; i < who.lines.length; i++) {
    heard.add(sim.speech!.text)
    until(sim, () => false, 0.5)
    assert.equal(sim.target, who)
    sim.act()
  }
  assert.deepEqual(heard, new Set(who.lines))
  sim.speech!.left = 99
  assert.ok(until(sim, () => !sim.speech, 5, () => ({ x: 0, y: 1 })) < 5)
})

test('someone the player has turned away from goes about their day again', () => {
  const sim = inTown(), [a, b] = sim.actors
  sim.visit(a); sim.visit(b)
  assert.ok(a.waits <= 0 && b.waits > 0)
  sim.stop()
  assert.ok(b.waits <= 0)
})

test('everything there is to look at in a town can be gone to and has something to show', () => {
  const sim = inTown(), things = sim.area.sites.filter(s => s.kind === 'thing' && !s.act)
  assert.ok(things.length >= 3)
  for (const t of things) { sim.visit(t); assert.ok(until(sim, () => sim.speech?.of === t, 25) < 25, t.name) }
})

test('what is behind the player is not acted on', () => {
  const sim = inTown(), who = sim.actors[0], p = sim.player
  sim.actors = [who]
  sim.area.sites = []
  who.x = p.x + 1; who.y = p.y; who.waits = 9
  sim.step(DT, { ...still, aim: Math.PI }); p.facing = Math.PI
  sim.step(DT, { ...still, aim: Math.PI })
  assert.equal(sim.target, null)
  sim.step(DT, { ...still, aim: 0 })
  assert.equal(sim.target, who)
})

test('a town can be left from anywhere in it', () => {
  const sim = inTown()
  sim.visit(sim.actors[3])
  until(sim, () => false, 1)
  sim.leave()
  assert.equal(sim.area.kind, 'world')
  assert.ok(!sim.path.length && !sim.speech && !sim.target)
  sim.leave()
  assert.equal(sim.area.kind, 'world')
})

test('the people of a town are the same each time, and no two share a name or a look, in any town', () => {
  const look = (a: Actor) => Buffer.from(paintCharacter('villager', a.region, 'front', 0, false, false, a.variant).data).toString('base64')
  const towns = new Sim(7, 4, worldSeven()).world.sites.filter(s => s.kind === 'town').length
  for (let n = 0; n < towns; n++) {
    const sim = inTown(n), collector = collectorsOf(sim).here?.who, people = (of = inTown(n)) => of.actors.filter(a => a.look === 'villager'), all = people(sim), count = collector ? 13 : 12
    assert.equal(all.length, count)
    assert.equal(new Set(all.map(a => a.name)).size, count)
    assert.equal(new Set(all.map(look)).size, count, `${sim.area.name}: ${collector?.name}`)
    assert.ok(all.every(a => isActor(a) && a.lines.length >= (a === collector ? 2 : 3) && a.lines.every(l => !/[{}]/.test(l))))
    assert.deepEqual(people().map(a => a.name), all.map(a => a.name))
  }
})

test('a jump calls off a walk to a clicked spot: the player comes down where it takes them, and stays', () => {
  for (const wait of [0.6, 0.05]) {
    const sim = field(), p = sim.player
    sim.walkTo(p.x + 12, p.y)
    until(sim, () => false, wait)
    const from = p.x
    sim.jump()
    assert.equal(sim.path.length, 0)
    assert.ok(p.vz > 0)
    sim.step(DT, still)
    assert.ok(until(sim, () => sim.grounded(p), 2) < 2)
    const landed = p.x
    until(sim, () => false, 1.5)
    assert.ok(p.x - landed < 0.1, `slid ${p.x - landed}`)
    if (wait > 0.5) assert.ok(landed - from > 1, `only went ${landed - from}`)
  }
})

test('a jump while leading by the cursor changes nothing about the walk', () => {
  const sim = field(), p = sim.player, on = () => ({ x: 1, y: 0 })
  until(sim, () => false, 0.5, on)
  sim.jump()
  until(sim, () => false, 1.2, on)
  assert.ok(p.vx > 3)
})

test('the right button walks up to somebody a few steps off, and they talk; and it talks to whoever is within reach as before', () => {
  const sim = inTown(), p = sim.player, who = sim.actors.filter(a => a.look === 'villager' && a.lines.length && !a.serves).sort((a, b) => gap(sim, a) - gap(sim, b)).find(a => gap(sim, a) > 2.5)!
  sim.act(Math.atan2(who.y - p.y, who.x - p.x), who)
  assert.equal(sim.errand, who)
  until(sim, () => sim.speech?.of === who, 20)
  assert.equal(sim.speech?.of, who)
  sim.speech = null
  sim.sinceReach = 9
  sim.act(Math.atan2(who.y - p.y, who.x - p.x), who)
  // Or at once after half a step, if they stopped just out of it.
  until(sim, () => !!sim.speech, 0.3)
  assert.equal(sim.speech!.of as Actor, who)
})
