import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Colorless, tileAt } from '../src/world/area.ts'
import { NEWS } from '../src/world/guardians/crier.ts'
import { GUARDIANS, guardianOf, heldBy, holders, lordOf, postOf } from '../src/world/guardians/index.ts'
import { SET_NAMES } from '../src/world/mobs.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { Sim, type Want } from '../src/world/sim.ts'
import { FALL, guardiansOf } from '../src/world/systems/guardians.ts'
import { DT, until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const named = (sim: Sim, key: string) => [...sim.mobs, ...sim.actors].find(a => a.post === `guardian/${key}`)!
const gateOf = (sim: Sim, key: string) => [...guardiansOf(sim).holds].find(([, g]) => g.key === key)![0]
/** Puts the player before a guardian of a gate and has them agree to a duel. */
function before(sim: Sim, key: string) {
  const gate = gateOf(sim, key), i = gate.pass!.joins.indexOf(sim.color), post = gate.pass!.posts[i]
  sim.teleport(post.x, post.y + (i ? -1.2 : 1.2))
  for (let t = 0; t < 1; t += DT) sim.step(DT, still)
  return gate
}
const asked = (sim: Sim, kind: Want['kind']) => sim.wants.filter(w => w.kind === kind)

test('each pass is held by someone of the colors of the lands it joins, in every world', () => {
  let ill = 0, all = 0
  for (let seed = 1; seed <= 25; seed++) {
    const world = makeOverworld(seed), held = [...holders(world)]
    assert.equal(new Set(held.map(([, g]) => g)).size, 8)
    for (const [s, g] of held) {
      const colored = s.pass!.joins.filter(j => j !== Colorless)
      if (colored.length === 2) assert.deepEqual([...g.colors].sort(), [...colored].sort(), `${s.name} of world ${seed}`)
      else { assert.equal(g.colors.length, 1); all++; const d = Math.abs(g.colors[0] - colored[0]); if (d !== 0 && d !== 1 && d !== 4) ill++ }
    }
  }
  // Three guardians of three colors can't always be at home, but they are neighbors at the least.
  assert.ok(ill <= all * 0.1, `${ill} of ${all}`)
  assert.deepEqual([0, 1, 2, 3, 4, Colorless].map(r => lordOf(r).key), ['reveille', 'quorum', 'ossric', 'simmer', 'quercus', 'rexTacet'])
  assert.equal(GUARDIANS.length, 14)
})

test('walking up to a guardian and pressing the button opens a talk, and no duel until it is agreed to', () => {
  const sim = new Sim(7, 0, worldSeven()), gate = before(sim, 'quibble')
  assert.equal(sim.guard, named(sim, 'quibble'))
  sim.act()
  assert.deepEqual(asked(sim, 'open'), [{ kind: 'open', screen: 'guardian', with: { key: 'quibble' } }])
  assert.equal(sim.encounter, null)
  sim.wants = []
  guardiansOf(sim).challenge(sim, 'quibble')
  const [ante] = asked(sim, 'ante') as Extract<Want, { kind: 'ante' }>[]
  assert.deepEqual([ante.by, ante.life, sim.encounter!.foe], ['/guardians/quibble/duel', 20, named(sim, 'quibble')])
  // Lost, all is as it was, and one may try again.
  sim.duel()
  sim.dismiss(false)
  assert.ok(gate.pass!.closed && named(sim, 'quibble') && !sim.scene && !guardiansOf(sim).beaten(sim, 'quibble'))
  assert.equal(sim.speech?.of, named(sim, 'quibble'))
  sim.wants = []
  sim.act()
  assert.equal(asked(sim, 'open').length, 1)
})

test('beaten, a guardian speaks, the gate opens before the player, the set comes out, and the guardian makes way and stays', () => {
  const sim = new Sim(7, 0, worldSeven()), gate = before(sim, 'quibble'), g = guardianOf('quibble')!, who = named(sim, 'quibble'), at = [sim.player.x, sim.player.y]
  guardiansOf(sim).challenge(sim, 'quibble')
  sim.wants = []
  sim.duel()
  sim.dismiss(true)
  assert.ok(sim.scene && gate.pass!.closed)
  const kinds: string[] = []
  let opened = 0, out = 0
  for (let t = 0; t < FALL.over + 0.2; t += DT) {
    // Nothing the player does makes any odds while they watch.
    sim.step(DT, sim.scene ? { x: 1, y: 0 } : still); sim.jump(); sim.act()
    kinds.push(...sim.happenings.splice(0).map(h => h.kind))
    if (!gate.pass!.closed) opened ||= t
    if (sim.wants.some(w => w.kind === 'ask' && w.ask === 'proclaim')) out ||= t
    assert.equal(sim.encounter, null)
    if (sim.scene) assert.deepEqual([sim.player.x, sim.player.y], at)
  }
  assert.ok(Math.abs(opened - FALL.open) < 0.1 && Math.abs(out - FALL.out) < 0.1, `${opened} ${out}`)
  assert.deepEqual(kinds.filter(k => ['felled', 'rumble', 'gate', 'unveil'].includes(k)), ['felled', 'rumble', 'gate', 'unveil'])
  assert.equal(sim.scene, null)
  assert.ok(sim.wants.some(w => w.kind === 'ask' && w.ask === 'guardian-spoils'))
  // Out of the way, near by, and full of small talk.
  assert.ok(until(sim, () => Math.hypot(who.x - who.tx, who.y - who.ty) < 0.2, 6) < 6)
  assert.ok(Math.abs(who.x - gate.x) > gate.pass!.half + 1 && Math.hypot(who.x - gate.x, who.y - gate.y) < 10 && sim.mobs.includes(who))
  sim.teleport(who.x, who.y + 1.2)
  for (let t = 0; t < 1; t += DT) sim.step(DT, still)
  sim.wants = []
  sim.speech = null
  sim.act()
  assert.ok(g.lines.after.includes(sim.speech!.text))
  assert.equal(sim.wants.length, 0)
})

test('open passes and beaten guardians are remembered, and one beaten in another sitting falls as well', () => {
  const sim = new Sim(7, 0, worldSeven())
  before(sim, 'oswin')
  guardiansOf(sim).challenge(sim, 'oswin')
  sim.duel()
  // The page is closed over the duel.
  const kept = JSON.parse(JSON.stringify(sim.snapshot())), next = new Sim(7, 0, worldSeven(), { from: kept })
  assert.ok(gateOf(next, 'oswin').pass!.closed)
  next.dismiss(true)
  assert.ok(next.scene)
  for (let t = 0; t < FALL.over + 6; t += DT) next.step(DT, still)
  const last = new Sim(7, 0, worldSeven(), { from: JSON.parse(JSON.stringify(next.snapshot())) }), who = named(last, 'oswin')
  assert.ok(!gateOf(last, 'oswin').pass!.closed && gateOf(last, 'quibble').pass!.closed)
  assert.ok(Math.abs(who.x - gateOf(last, 'oswin').x) > 2 && who.lines.length && !last.scene && guardiansOf(last).beaten(last, 'oswin'))
})

test('who has beaten one by the reckoning of the cards has the gate open, without a word', () => {
  const sim = new Sim(7, 0, worldSeven())
  guardiansOf(sim).heed(sim, ['brimble', 'ossric'])
  assert.ok(!gateOf(sim, 'brimble').pass!.closed && !sim.scene && guardiansOf(sim).beaten(sim, 'ossric'))
})

test('in a game from before there were gates, only those are open that lie between the player and home', () => {
  const start = new Sim(7, 0, worldSeven()), keep = start.world.sites.find(s => s.kind === 'keep' && s.region === 2)!
  const kept = { ...start.snapshot(), systems: {}, at: [keep.ex, keep.ey + 1] as [number, number] }
  const sim = new Sim(7, 0, worldSeven(), { from: kept }), open = sim.world.sites.filter(s => s.pass && !s.pass.closed)
  assert.equal(sim.world.cell![tileAt(sim.world, sim.player.x, sim.player.y)], 2)
  assert.ok(open.length >= 1 && open.length <= 3, `${open.length}`)
  for (const s of open) { const g = guardiansOf(sim).holds.get(s)!; assert.ok(!guardiansOf(sim).beaten(sim, g.key)); assert.ok(Math.abs(named(sim, g.key).x - s.x) > s.pass!.half) }
  // And they stay so once the player has gone home.
  const back = new Sim(7, 0, worldSeven(), { from: { ...JSON.parse(JSON.stringify(sim.snapshot())), at: [start.home.x, start.home.y] } })
  assert.deepEqual(back.world.sites.filter(s => s.pass && !s.pass.closed).map(s => s.id), open.map(s => s.id))
  assert.ok(new Sim(7, 0, worldSeven()).world.sites.every(s => !s.pass || s.pass.closed))
})

test('the lord of each keep holds court in its hall, is met at the dais, and stays there when beaten', () => {
  const sim = new Sim(7, 0, worldSeven())
  for (const keep of sim.world.sites.filter(s => s.kind === 'keep')) {
    const g = lordOf(keep.region)
    sim.teleport(keep.ex, keep.ey + 0.5)
    sim.enterHouse(keep)
    assert.equal(sim.area.kind, 'room')
    const who = sim.actors.find(a => heldBy(a.post) === g)!, dais = sim.area.sites.find(s => s.piece === 'dais')!
    sim.wants = []
    // From a step or two off already, and by the button.
    sim.teleport(7.5, 5.8)
    for (let t = 0; t < 1; t += DT) sim.step(DT, still)
    sim.act()
    assert.equal(sim.wants.length, 1, g.name)
    sim.wants = []
    sim.teleport(7.5, 10)
    sim.visit(dais)
    until(sim, () => sim.wants.length > 0, 8)
    assert.deepEqual(sim.wants, [{ kind: 'open', screen: 'guardian', with: { key: g.key } }], g.name)
    guardiansOf(sim).challenge(sim, g.key)
    sim.duel()
    sim.dismiss(true)
    for (let t = 0; t < FALL.over + 0.5; t += DT) sim.step(DT, still)
    assert.ok(!sim.scene && sim.actors.includes(who))
    sim.wants = []
    sim.leave()
    sim.enterHouse(keep)
    assert.ok(sim.actors.find(a => a.post === postOf(g))!.lines.length)
    sim.leave()
  }
  for (const s of sim.world.sites) if (s.pass) assert.ok(s.pass.closed)
})

test('there is news of every set, and a crier in every town who tells the latest', () => {
  assert.equal(NEWS.length, SET_NAMES.length)
  const sim = new Sim(7, 0, worldSeven(), { released: 2 }), town = sim.world.sites.find(s => s.kind === 'town')!
  sim.enterTown(town)
  const crier = () => sim.actors.filter(a => a.look === 'crier'), poster = sim.area.sites.find(s => s.name === 'Poster')!
  assert.equal(crier().length, 1)
  assert.match(crier()[0].lines[0], /Antiquities/)
  assert.match(poster.lines![0], /ANTIQUITIES/)
  sim.release(3)
  assert.match(poster.lines![0], /LEGENDS/)
  sim.enterHouse(sim.area.sites.find(s => s.kind === 'door' && s.id === 0)!)
  sim.leave()
  assert.equal(crier().length, 1)
  assert.match(crier()[0].lines[0], /Legends/)
})

test('a guardian beaten by a player who shut the page on the table falls when they come back', () => {
  const back = (last: Parameters<Sim['settle']>[0]) => {
    const sim = new Sim(7, 0, worldSeven()), gate = before(sim, 'quibble')
    guardiansOf(sim).challenge(sim, 'quibble')
    sim.duel()
    const again = new Sim(7, 0, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
    assert.equal(again.against, 'guardian/quibble')
    again.settle(last)
    return { again, gate, falls: !!guardiansOf(again).fall }
  }
  assert.ok(back({ post: 'guardian/quibble', won: true }).falls)
  // Lost, or won from somebody else since, or never begun: they stand where they stood, and winning elsewhere doesn't fell them.
  for (const last of [{ post: 'guardian/quibble', won: false }, { post: 'keep/3', won: true }, null]) {
    const { again, falls } = back(last)
    assert.ok(!falls && again.against === null && !guardiansOf(again).beaten(again, 'quibble'))
  }
})
