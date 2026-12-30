import assert from 'node:assert/strict'
import { test } from 'node:test'
import { gearArt, isDrawn } from '../src/art/gear.ts'
import type { Player } from '../src/cards/world.ts'
import { cameBy, doing, type Does, GEAR, gearOf, sells, sumOf, wornBy } from '../src/world/gear/goods.ts'
import { Sim } from '../src/world/sim.ts'
import { gearOn, kitOf } from '../src/world/systems/gear.ts'
import { footing } from '../src/world/sim/body.ts'
import { Ground } from '../src/world/area.ts'
import { DT, field, worldSeven } from './field.ts'

const begun = () => new Sim(7, 4, worldSeven())

test('every piece is drawn, no two alike, and says what it does', () => {
  const pictures = new Set<string>(), said = new Set<string>()
  for (const g of GEAR) {
    assert.ok(isDrawn(g.key), `${g.name} has no picture`)
    pictures.add([...gearArt(g.key).data].join())
    const lines = doing(g.does)
    assert.ok(lines.length > 0, `${g.name} says nothing of what it does`)
    // As many lines as there are things it does, or one would be left out.
    assert.equal(lines.length, Object.entries(g.does).reduce((n, [k, v]) => n + (k === 'play' ? (v as string[]).length : 1), 0), g.name)
    for (const { text } of lines) { assert.doesNotMatch(text, /undefined|NaN|\bgold\b/, text); assert.match(text, /^[A-Z].*\.$/, text); said.add(text) }
  }
  assert.equal(pictures.size, GEAR.length)
  assert.ok(said.size > 50, `${said.size} different effects`)
})

test('each color has a piece to begin with, of the lowest tier', () => {
  assert.deepEqual(GEAR.filter(g => g.start !== undefined).map(g => g.start).sort(), [0, 1, 2, 3, 4])
  assert.ok(GEAR.every(g => g.start === undefined || g.tier === 1))
})

test('what is worn is known by its slot, and taken together', () => {
  const p = { parts: { gear: { owned: [{ key: 'wooden-sphere', how: 'starter', from: null, at: '', slot: 1 }, { key: 'iron-star', how: 'won', from: 'Shivan Dragon', at: '', slot: null }] } } } as unknown as Player
  assert.deepEqual(wornBy(p), [null, 'wooden-sphere'])
  assert.deepEqual(wornBy(null), [null, null])
  assert.equal(sumOf(['iron-star', null], 'coins'), gearOf('iron-star')!.does.coins)
  assert.equal(cameBy({ key: 'iron-star', how: 'won', from: 'Shivan Dragon', at: '', slot: null }), 'You won it from Shivan Dragon.')
})

test('a shop gives more to whoever wears the right thing, as the server reckons it, but only so much', () => {
  assert.equal(sells(50, 100, 0), 50)
  assert.equal(sells(50, 100, 10), 55)
  assert.equal(sells(50, 100, 80), 65)
  assert.equal(sells(1, 1, 50), 1)
})

/** The first piece that does so, whatever it is called. */
const by = (of: keyof Does) => GEAR.find(g => g.does[of])!.key

test('equipment makes one faster out in the world, but not in a town or under the ground', () => {
  const run = (worn: string[]) => {
    const sim = field(); gearOn(sim).wear(sim, worn)
    const { x } = sim.player
    for (let i = 0; i < 40; i++) sim.step(DT, { x: 1, y: 0 })
    return sim.player.x - x
  }
  const speed = sumOf([by('speed')], 'speed')
  assert.ok(Math.abs(run([by('speed')]) / run([]) - (1 + speed / 100)) < 0.05)
  const sim = begun()
  sim.enterTown(sim.world.sites.find(s => s.kind === 'town')!)
  const far = (worn: string[]) => { gearOn(sim).wear(sim, worn); const { x, y } = sim.player; for (let i = 0; i < 10; i++) sim.step(DT, { x: 0, y: 0.3 }); const d = Math.hypot(sim.player.x - x, sim.player.y - y); sim.player.x = x; sim.player.y = y; sim.player.vx = sim.player.vy = 0; return d }
  assert.ok(Math.abs(far([by('speed')]) - far([])) < 0.02)
})

test('some of it helps on a road and in water', () => {
  const sim = field(), { x, y } = sim.player, k = Math.floor(y) * sim.area.w + Math.floor(x)
  const on = (g: number, worn: string[]) => { sim.area.ground[k] = g; gearOn(sim).wear(sim, worn); return footing(sim, sim.player) }
  assert.ok(on(Ground.Road, [by('road')]) > on(Ground.Road, []))
  assert.ok(kitOf([by('wade')]).wade > sim.knack.wade)
})

test('it is still worn when the game is gone on with, and is told of once', () => {
  const sim = begun(), me = gearOn(sim), worn = [by('speed'), by('seen')]
  me.wear(sim, worn); me.shownFirst = true
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.deepEqual(gearOn(again).worn, worn)
  assert.equal(gearOn(again).shownFirst, true)
  assert.deepEqual(again.kit, sim.kit)
  assert.ok(again.kit.seen < 1)
})
