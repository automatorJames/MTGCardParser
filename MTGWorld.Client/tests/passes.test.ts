import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Barrier, openPass, SOLID, tileAt } from '../src/world/area.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { rng } from '../src/world/rng.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, worldSeven } from './field.ts'
import { companyOn } from '../src/world/systems/company.ts'

const cellAt = (sim: Sim) => sim.world.cell![tileAt(sim.world, sim.player.x, sim.player.y)]

for (const along of [null, 'giantSpider', 'stormCrow', 'juggernaut', 'llanowarElves', 'lordOfAtlantis', 'pearledUnicorn']) test(`nobody walks, jumps, wades or slips across a barrier, of whatever kind and from whichever side${along ? `, with ${along} along` : ''}`, () => {
  const sim = new Sim(7, 0, worldSeven()), a = sim.world, p = sim.player, r = rng(5), tried = new Map<number, number>()
  sim.actors.length = 0
  if (along) companyOn(sim).choose(sim, along)
  for (let n = 0; n < 90000 && [...tried.values()].reduce((x, y) => x + y, 0) < 150; n++) {
    const k = Math.floor(r() * a.w * a.h), x = k % a.w, y = Math.floor(k / a.w), side = [1, -1, a.w, -a.w].find(d => a.barrier![k + d] && !a.barrier![k])
    if (!side || a.blocked[k] === SOLID || x < 3 || y < 3 || x > a.w - 4 || y > a.h - 4) continue
    const kind = a.barrier![k + side]
    if ((tried.get(kind) ?? 0) >= 30) continue
    tried.set(kind, (tried.get(kind) ?? 0) + 1)
    Object.assign(p, { x: x + 0.5, y: y + 0.5, z: 0, vx: 0, vy: 0, vz: 0, mood: 'idle' })
    const home = cellAt(sim), at = Math.atan2(Math.abs(side) === 1 ? 0 : Math.sign(side), Math.abs(side) === 1 ? side : 0)
    for (let t = 0; t < 4; t += DT) {
      // Straight at it, and then feeling along it, jumping all the while.
      const way = at + Math.sin(t * 2.3) * 1.2
      if (sim.grounded(p)) sim.jump()
      sim.step(DT, { x: Math.cos(way), y: Math.sin(way) })
      assert.equal(cellAt(sim), home, `over a barrier of kind ${kind} at ${x}, ${y}`)
      assert.ok(a.blocked[tileAt(a, p.x, p.y)] !== SOLID)
    }
  }
  for (const kind of [Barrier.Cliff, Barrier.Gorge, Barrier.Thorn, Barrier.Wreck, Barrier.Reef]) assert.ok(tried.get(kind)! >= 10, `kind ${kind}: ${tried.get(kind)}`)
})

test('a shut gate stops whoever comes to it, and an open one lets them through, both ways', () => {
  const sim = new Sim(7, 0, worldSeven()), a = sim.world, p = sim.player
  sim.actors.length = 0
  for (const s of a.sites) {
    if (!s.pass) continue
    for (const [i, post] of s.pass.posts.entries()) {
      const other = s.pass.posts[1 - i]
      const go = () => {
        Object.assign(p, { x: post.x, y: post.y, z: 0, vx: 0, vy: 0, vz: 0, mood: 'idle' })
        for (let t = 0; t < 3; t += DT) { if (Math.floor(t * 4) % 2) sim.jump(); sim.step(DT, { x: Math.sin(t * 5) * 0.4, y: i ? 1 : -1 }) }
        return Math.sign(p.y - s.y) === Math.sign(other.y - s.y)
      }
      if (!i) assert.ok(!go(), `through ${s.name} though shut`)
      else assert.ok(go(), `not back through ${s.name}`)
      if (!i) {
        assert.equal(sim.near, s, `${s.name} isn't noticed`)
        openPass(a, s.id)
        assert.ok(go(), `not through ${s.name} though open`)
        assert.notEqual(sim.near, s)
      }
    }
  }
})

test('one can be sent through an open gate by a click beyond it, but not a shut one', () => {
  const sim = new Sim(7, 0, worldSeven()), a = sim.world, p = sim.player, s = a.sites.find(o => o.pass)!, [from, to] = s.pass!.posts
  sim.actors.length = 0
  for (const open of [false, true]) {
    if (open) openPass(a, s.id)
    Object.assign(p, { x: from.x, y: from.y + 1, z: 0, vx: 0, vy: 0 })
    sim.walkTo(to.x, to.y - 1)
    for (let t = 0; t < 4; t += DT) sim.step(DT, { x: 0, y: 0 })
    assert.equal(p.y < s.y, open)
  }
})

test('opening a gate changes that world alone, and only its bars', () => {
  const a = makeOverworld(7), s = a.sites.find(o => o.pass)!, before = a.blocked.slice()
  openPass(a, s.id)
  assert.deepEqual([...before.keys()].filter(k => before[k] !== a.blocked[k]), [...s.pass!.bars])
  assert.ok(makeOverworld(7).sites[s.id].pass!.closed && makeOverworld(7).blocked[s.pass!.bars[0]])
})

test('every signpost names places along the roads from it, no two the same', () => {
  const a = makeOverworld(7), signs = a.sites.filter(s => s.kind === 'sign')
  assert.ok(signs.length >= 15, `${signs.length}`)
  for (const s of signs) {
    assert.ok(s.ways!.length >= 2 && new Set(s.ways!.map(o => o.way)).size === s.ways!.length && new Set(s.ways!.map(o => o.to)).size === s.ways!.length)
    for (const o of s.ways!) assert.ok(a.sites.some(t => t.name === o.to))
  }
})

test('to change the owners of a world is quick', () => {
  makeOverworld(7)
  const t = performance.now()
  makeOverworld(7, { 7: 3, 9: 2, 12: 4 })
  assert.ok(performance.now() - t < 250)
})
