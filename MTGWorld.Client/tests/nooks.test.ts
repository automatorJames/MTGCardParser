import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Ground, SOLID, tileAt } from '../src/world/area.ts'
import { whereLies } from '../src/world/bounties/where.ts'
import { FIRST, hidesOf, INSIDE, MORE, near, tideAt } from '../src/world/nooks/hides.ts'
import { NOOKS, nookOf, siteOf, steps, withoutNooks } from '../src/world/nooks/lay.ts'
import { storyOf } from '../src/world/nooks/stories.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { SET_NAMES } from '../src/world/mobs.ts'
import { planOf } from '../src/world/rooms/index.ts'
import { goInside, leave } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { nooksOn } from '../src/world/systems/nooks.ts'
import { hidden } from '../src/world/nooks/heard.ts'
import { soulsIn } from '../src/world/talk/who.ts'
import { DT, until, worldSeven } from './field.ts'

const put = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0, mood: 'idle' }); sim.stop() }
const quiet = (hour = 13) => { const sim = new Sim(7, 0, worldSeven()); sim.mobs.length = 0; sim.held = hour; return sim }
const asks = (sim: Sim) => sim.wants.filter(w => w.kind === 'ask' && w.ask === 'cache')
/** What of a world can be got to on foot from a tile, with jumps from stone to stone left out. */
function walk(a: Area, from: number): Uint8Array {
  const got = new Uint8Array(a.w * a.h), todo = [from]; got[from] = 1
  while (todo.length) { const k = todo.pop()!; for (const n of [k - 1, k + 1, k - a.w, k + a.w]) if (n >= 0 && n < got.length && !got[n] && !a.blocked[n] && !a.hurdle[n] && !a.barrier?.[n] && a.level[n] && Math.abs(a.level[n] - a.level[k]) < 1) { got[n] = 1; todo.push(n) } }
  return got
}

test('every world has the ten nooks and what is hidden, off the roads and the barriers, and nothing else is another than it was', () => {
  for (const seed of [7, 1, 2, 3, 11, 29, 64, 120]) {
    const was = makeOverworld(seed), a = makeOverworld(seed), sim = new Sim(seed, 0, a)
    const all = a.sites.filter(s => s.kind === 'nook'), road = steps(a, k => a.ground[k] === Ground.Road || a.ground[k] === Ground.Bridge, 24)
    assert.equal(all.length, NOOKS.length, `world ${seed}`)
    for (const s of was.sites) assert.ok(a.sites.some(o => o.id === s.id && o.kind === s.kind && o.x === s.x && o.y === s.y), `${s.name} has moved in ${seed}`)
    const mine = (k: number) => all.some(s => { const [wide, north, south] = nookOf(s).ground, x = (k % a.w) + 0.5 - s.x, y = Math.floor(k / a.w) + 0.5 - s.y; return Math.abs(x) <= wide && y >= -north && y <= south })
    // As it was with the jetties and whatever else is laid before them.
    const old = withoutNooks(a)
    for (let k = 0; k < a.level.length; k++) if (a.level[k] !== old.level[k] || a.ground[k] !== old.ground[k]) assert.ok(mine(k), `the land has changed at ${k} in ${seed}`)
    assert.deepEqual(a.barrier, was.barrier)
    for (const s of all) {
      const k = tileAt(a, s.x, s.y)
      assert.ok(road[k] >= 6, `${s.name} is by a road in ${seed}`)
      assert.ok(!a.sites.some(o => o !== s && Math.hypot(o.x - s.x, o.y - s.y) < 5), `${s.name} is on top of something in ${seed}`)
      assert.ok(s.kind === 'nook' && !a.blocked[tileAt(a, s.ex, s.ey)] || nookOf(s).key === 'crabs' || nookOf(s).key === 'letters', `one can't stand at ${s.name} in ${seed}`)
    }
    // Whoever could walk somewhere still can, but onto what is solid of them.
    const p = sim.player, from = tileAt(was, p.x, p.y), before = walk(old, from), after = walk(a, from)
    let lost = 0
    for (let k = 0; k < before.length; k++) if (before[k] && !after[k] && a.blocked[k] !== SOLID) lost++
    assert.equal(lost, 0, `${lost} tiles are cut off in ${seed}`)
    const { hides } = nooksOn(sim)
    assert.equal(hides.filter(h => h.sign !== 'nook' && !h.since).length, FIRST)
    assert.equal(hides.length, NOOKS.length + FIRST + MORE * (SET_NAMES.length - 1))
    assert.equal(new Set(hides.map(h => h.id)).size, hides.length)
    for (const h of hides) { const t = storyOf(a, h, hides); assert.ok(t && t.from.length <= 100 && t.note.length < 260, `${h.id} in ${seed}`) }
    assert.deepEqual(hidesOf(a, sim.reached, SET_NAMES.length).map(h => h.id), hides.map(h => h.id))
  }
})

test('what is lost and who is hunted is where it was before there were any nooks', () => {
  const sim = new Sim(7, 0, worldSeven()), a = sim.world
  for (const t of a.sites.filter(s => s.kind === 'town').slice(0, 8)) for (const key of ['left-boot', 'half-map', 'thimble']) {
    const at = whereLies(sim, { key, town: t.id, kind: 'hunt' })
    assert.ok(!a.sites.some(s => s.kind === 'nook' && Math.hypot(s.x - at.x, s.y - at.y) < 3), `${key} of ${t.name} lies in a nook`)
  }
})

test('one is on the map once it has been come upon, and stays there', () => {
  const sim = quiet(), n = nooksOn(sim), s = siteOf(sim.world, 'picnic')!
  assert.deepEqual(n.marks!(sim), [])
  put(sim, s.x - 2, s.y + 1.4); until(sim, () => n.found.has('picnic'), 1)
  assert.deepEqual(n.marks!(sim).map(m => m.label), ['Four Plates'])
  const next = quiet(); nooksOn(next).load!(next, JSON.parse(JSON.stringify(n.save!(sim))))
  assert.ok(nooksOn(next).found.has('picnic'))
})

test('whatever is hidden in the open is had with one press, and once', () => {
  const sim = quiet(), n = nooksOn(sim), a = sim.world
  for (const h of n.hides.filter(h => !h.since && h.sign !== 'nook')) {
    const at = [[0, 0.95], [0.95, 0], [-0.95, 0], [0, -0.95], [0.3, 0.6]].map(([u, v]) => ({ x: h.x + u, y: h.y + v })).find(q => !a.blocked[tileAt(a, q.x, q.y)] && near(a, h, q))
    assert.ok(at, `one can't get to ${h.id}, ${h.sign}`)
    put(sim, at.x, at.y); sim.wants.length = 0
    assert.ok(n.prompt!(sim), h.sign)
    assert.ok(n.act!(sim)); assert.equal(asks(sim).length, 1)
    assert.ok(!n.act!(sim) || asks(sim).length === 1)
    assert.ok(n.taken.has(h.id))
  }
})

test('the gardeners come up behind whoever turns their back, and stand still when they are looked at', () => {
  const sim = quiet(), n = nooksOn(sim), s = siteOf(sim.world, 'statues')!, p = sim.player
  put(sim, s.x, s.y + 0.6); p.facing = -Math.PI / 2
  const far = () => n.statues.map(o => Math.hypot(o.x - p.x, o.y - p.y)), began = far()
  until(sim, () => false, 4)
  assert.ok(far()[2] < began[2] - 0.5 && far()[3] < began[3] - 0.5, 'those behind have come nearer')
  // Round and round, until all four are there and are caught at it.
  for (let i = 0; i < 40 && !n.caught; i++) { p.facing = (i % 4) * (Math.PI / 2); until(sim, () => n.caught, 1.2) }
  assert.ok(n.caught)
  const h = n.hides.find(h => h.nook === 'statues')!
  assert.ok(Math.hypot(h.x - p.x, h.y - p.y) < 1.7)
})

test('the ribs played from end to end call the whale, and in any other order they do not', () => {
  const sim = quiet(23), n = nooksOn(sim), s = siteOf(sim.world, 'whale')!
  const pass = (order: number[]) => { for (const i of order) { put(sim, s.x, s.y - 3 + i); until(sim, () => false, 0.3) } }
  pass([0, 1, 2, 4, 3, 5, 6]); assert.equal(n.song, 0)
  put(sim, s.x + 8, s.y); until(sim, () => false, 0.6)
  pass([6, 5, 4, 3, 2, 1, 0]); assert.ok(n.song > 0)
})

test('the box in the cove comes up at low tide only, and the worms point only for whoever keeps still', () => {
  assert.ok(tideAt(10) < 0.01 && tideAt(22) < 0.01 && tideAt(16) > 0.99)
  const sim = quiet(16), n = nooksOn(sim), h = n.hides.find(h => h.nook === 'crabs')!
  put(sim, h.x, h.y - 0.6); assert.equal(n.prompt!(sim), null)
  sim.held = 10; assert.ok(n.prompt!(sim))
  goInside(sim, siteOf(sim.world, 'grotto')!)
  const wall = sim.area.sites.find(s => s.piece === 'glowwall')!
  put(sim, wall.ex, wall.ey); sim.step(DT, { x: 0, y: 0 })
  const press = () => (planOf('nook grotto') as { furniture: { piece: string; use?: { act?(sim: Sim, s: typeof wall): void } }[] }).furniture.find(f => f.piece === 'glowwall')!.use!.act!(sim, wall)
  press(); assert.ok(!n.taken.has('nook/grotto'))
  until(sim, () => false, 4); press(); assert.ok(n.taken.has('nook/grotto'))
})

test('the three with an inside can be gone into and left, and all in them can be stood at', () => {
  for (const key of INSIDE) {
    const sim = quiet(), s = siteOf(sim.world, key)!
    goInside(sim, s)
    assert.equal(sim.area.plan, `nook ${key}`)
    for (const f of sim.area.sites) assert.ok(sim.area.blocked[tileAt(sim.area, f.ex, f.ey)] !== SOLID, `${f.name} in ${key}`)
    leave(sim)
    assert.equal(sim.area, sim.world)
    assert.ok(Math.hypot(sim.player.x - s.ex, sim.player.y - s.ey) < 2.5)
  }
})

test('people have heard of what is near their town, and say where without saying just where', () => {
  const sim = quiet(), told = sim.world.sites.filter(s => s.kind === 'town').flatMap(t => soulsIn(sim.world, t.id).slice(0, 4).flatMap(o => hidden(sim, o)))
  assert.ok(told.some(t => t.key.startsWith('nook/')) && told.some(t => t.key.startsWith('cache/')))
  for (const t of told) { assert.ok(t.says.length >= 2 && t.at); for (const w of t.says) assert.ok(w.length < 150 && !/undefined|\{who\}/.test(w), w) }
})
