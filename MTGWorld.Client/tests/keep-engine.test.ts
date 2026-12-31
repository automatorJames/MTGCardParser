import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Colorless, tileAt } from '../src/world/area.ts'
import { type Deep, freeLink, type Link, unlock } from '../src/world/dungeons/deep.ts'
import { kindOf, makeDeep } from '../src/world/dungeons/index.ts'
import { armsOf, carAt, driven, engineOf, runs, settle, squeaks } from '../src/world/dungeons/keeps/engine.ts'
import { named, wayOf } from '../src/world/dungeons/keeps/drawing.ts'
import { goInside } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { until, worldSeven } from './field.ts'

const N = 0, E = 1, S = 2, W = 3
/** In the keep, with nobody there but those with a key, the lodger and the lord. */
const alone = (sim: Sim) => { sim.actors = sim.actors.filter(a => !/\/w?\d+$/.test(a.post ?? '')); return sim }
const enter = (): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, sim.world.sites.find(s => s.kind === 'keep' && s.region === Colorless)!); return alone(sim) }
const again = (sim: Sim): Sim => alone(new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }))
const machine = (sim: Sim) => engineOf(sim.area.deep!)
const spotIn = (sim: Sim, room: string, u = 0, v = 0): [number, number] => { const o = named(sim.area.deep!, room); return [Math.floor(o.x) + 0.5 + u, Math.floor(o.y) + 0.5 + v] }
const wait = (sim: Sim, seconds: number) => void until(sim, () => false, seconds)
/** Goes there on foot, as after a click. */
function go(sim: Sim, room: string, u = 0, v = 0, seconds = 15) {
  const [x, y] = spotIn(sim, room, u, v), p = sim.player
  sim.walkTo(x, y); sim.errand = null
  until(sim, () => Math.hypot(p.x - x, p.y - y) < 0.35 || !sim.path.length, seconds)
  assert.ok(Math.hypot(p.x - x, p.y - y) < 0.8, `no way to ${room} ${u}, ${v}: ${(p.x - x).toFixed(1)}, ${(p.y - y).toFixed(1)} off`)
  sim.stop(); wait(sim, 0.1)
}
/** Uses what is in reach, which has to be this. */
function use(sim: Sim, name: string) { assert.equal(sim.near?.name, name); sim.act(); wait(sim, 0.05) }
const inRoom = (sim: Sim, room: string) => { const o = named(sim.area.deep!, room), p = sim.player; return p.x >= o.x0 && p.x <= o.x1 + 1 && p.y >= o.y0 && p.y <= o.y1 + 1 }
function beat(sim: Sim, n: number) {
  const post = sim.area.deep!.turnkeys[n].post, a = sim.actors.find(o => o.post === post)!, p = sim.player
  assert.ok(Math.hypot(a.x - p.x, a.y - p.y) < 6, `turnkey ${n} is near`)
  sim.encounter = { foe: a, how: 'challenge', left: 1, dueling: true }; sim.dismiss(true); wait(sim, 0.2)
  assert.ok(sim.area.deep!.turnkeys[n].link!.open)
}
/** Turns a table by the handle in reach until its walkway leads all these ways. */
function turnTo(sim: Sim, n: number, ...ways: number[]) {
  const o = machine(sim).discs[n], right = () => ways.every(w => armsOf(o).includes(w))
  for (let i = 0; i < 4 && !right(); i++) { use(sim, 'Handle'); assert.notEqual(o.going, null, 'it turns'); until(sim, () => o.going === null, 3); wait(sim, 0.1) }
  assert.ok(right())
}
function clutch(sim: Sim, to: number) { go(sim, 'works', 0, 3); for (let i = 0; i < 3 && machine(sim).main !== to; i++) { use(sim, 'Great Clutch'); wait(sim, 0.5) } assert.equal(machine(sim).main, to) }
/** Steps onto what comes by on the belt, and off again on the other side. */
function belt(sim: Sim, from: -1 | 1) {
  go(sim, 'ferry', from * 4, 0)
  const [ox, oy] = spotIn(sim, 'ferry'), p = sim.player, t = machine(sim).tracks[0], by = (side: number, near: number) => t.cars.some((_, n) => { const [x, y] = carAt(t, n); return Math.abs(x - ox - side * 2) < 0.1 && Math.abs(y - oy) < 1.6 && Math.abs(y - p.y) < near })
  assert.ok(until(sim, () => by(from, 0.6), 9) < 9, 'one comes by')
  until(sim, () => (p.x - ox) * from < 2, 2, () => ({ x: -from, y: 0 }))
  assert.ok(until(sim, () => by(-from, 1.4) && (p.x - ox) * -from > 1, 9) < 9, 'it goes across')
  until(sim, () => (p.x - ox) * -from > 4, 3, () => ({ x: -from, y: 0 }))
  assert.ok((p.x - ox) * -from > 3.9 && p.mood !== 'fallen', 'across')
}
/** Waits for the great wheel, rides round on it, and goes off. */
function wheel(sim: Sim, from: number, to: number, u: number, v: number) {
  const o = machine(sim).discs[2]
  const ready = (w: number) => until(sim, () => o.going === null && o.rest < 0.3 && armsOf(o).includes(w), 20) < 20
  assert.ok(ready(from)); go(sim, 'choir', 0, 0, 1.9); assert.ok(ready(to)); go(sim, 'choir', u, v, 1.9)
}
const doorTo = (sim: Sim, a: string, b: string) => wayOf(sim.area.deep!, a, b)

test('from the door to the lord on foot, by every trick on the way', () => {
  const sim = enter(), d = sim.area.deep!, t = machine(sim), p = sim.player
  // The first door listens: a run over bare floor shuts it, and it opens for whoever stands still.
  const first = doorTo(sim, 'vestibule', 'works')
  go(sim, 'vestibule', 4, 1); go(sim, 'vestibule', 4, -2); assert.ok(!first.open)
  wait(sim, 1.3); assert.ok(first.open)
  go(sim, 'vestibule', 0, -3); wait(sim, 1.3)
  go(sim, 'works', 0, 4); assert.ok(first.open, 'nobody hears a step on the felt')
  // West: the table is turned from its edge, and the first turnkey is to the north.
  go(sim, 'table', 5, -1); turnTo(sim, 0, N, E); go(sim, 'spindles', 0, 2); beat(sim, 0)
  // And round on it to the south, from where a bolt is a short way back.
  go(sim, 'table', 0, 0); turnTo(sim, 0, S); go(sim, 'slippers', 7, 0); use(sim, 'Bolted Door'); go(sim, 'vestibule', -3, 0)
  // East: as long as the belt runs, the door to the stores hears it.
  go(sim, 'vestibule', 0, -3); wait(sim, 1.3); clutch(sim, 2)
  const stores = doorTo(sim, 'ferry', 'stores')
  go(sim, 'ferry', -4, 4); wait(sim, 3); assert.ok(!stores.open); clutch(sim, 0); go(sim, 'ferry', -4, 4); wait(sim, 1.3); assert.ok(stores.open)
  go(sim, 'stores', 0, -1); go(sim, 'stores', -4, -4); wait(sim, 1.3); clutch(sim, 2); belt(sim, -1)
  // Beyond it the small clutch opens the shutter, and stops the belt.
  go(sim, 'pinions', -3, -1); assert.ok(!t.shutter.open); use(sim, 'Small Clutch'); wait(sim, 0.8); assert.ok(t.shutter.open && !runs(t, 'belt') && t.tracks[0].up < 1)
  go(sim, 'drums', 0, 2); beat(sim, 1); go(sim, 'drums', -8, 0); use(sim, 'Bolted Door'); go(sim, 'stores', -7, 0); use(sim, 'Bolted Door'); go(sim, 'vestibule', 0, -3); wait(sim, 1.3)
  // North: a table that carries people one way and the power the other.
  clutch(sim, 1); go(sim, 'crossing', 2, 5); turnTo(sim, 1, N, S); go(sim, 'crossing', 0, 0); turnTo(sim, 1, E); go(sim, 'crossing', 5, -1); assert.ok(!runs(t, 'car')); turnTo(sim, 1, N); assert.ok(runs(t, 'car'))
  const car = () => { use(sim, 'Lever'); assert.notEqual(t.tracks[1].to, null); until(sim, () => t.tracks[1].to === null, 6); wait(sim, 0.1) }
  go(sim, 'rails', -2, 0); car(); go(sim, 'oilery', 0, 1); use(sim, 'Oil Can')
  go(sim, 'rails', -1, -5); use(sim, 'Gears'); assert.ok(!squeaks(t, 'car')); go(sim, 'rails', 0, -2); car(); go(sim, 'rails', 4, 0); wait(sim, 1.3)
  go(sim, 'vault', 0, 6); use(sim, 'Bolted Door'); go(sim, 'vault', -5, 0); wait(sim, 1.3); go(sim, 'rails', 4, 0); wait(sim, 1.3); go(sim, 'rails', 2, 0); car(); go(sim, 'crossing', 5, -1)
  // The same again to the north, where the great wheel goes round by itself, and squeaks.
  turnTo(sim, 1, E); go(sim, 'crossing', 0, 0); turnTo(sim, 1, N); go(sim, 'choir', 0, 6); assert.ok(!runs(t, 'wheel')); go(sim, 'crossing', 2, -4); turnTo(sim, 1, E); assert.ok(runs(t, 'wheel'))
  const still = doorTo(sim, 'choir', 'stillroom')
  go(sim, 'choir', 0, 6); wheel(sim, S, W, -6, 0); wait(sim, 2.4); assert.ok(!still.open, 'the wheel is heard'); wheel(sim, W, S, 0, 6); go(sim, 'choir', -1, 6); use(sim, 'Gears')
  wheel(sim, S, W, -6, 0); wait(sim, 1.5); assert.ok(still.open); go(sim, 'stillroom', 0, 2); beat(sim, 2); go(sim, 'stillroom', 0, 6); use(sim, 'Bolted Door')
  go(sim, 'choir', -6, 0); wheel(sim, W, N, 0, -6); go(sim, 'basin', 0, 3); go(sim, 'throne', 0, 3)
  assert.ok(inRoom(sim, 'throne') && p.mood !== 'fallen')
  assert.ok(d.turnkeys.every(k => k.link!.open))
})

test('the lodger is found by keeping quiet between two calls of a clock, and then by making a noise', () => {
  const sim = enter(), t = machine(sim), listens = doorTo(sim, 'regulator', 'clocks')
  go(sim, 'vestibule', 0, -3); wait(sim, 1.3); go(sim, 'table', 5, -1); turnTo(sim, 0, N, E); go(sim, 'table', 0, 0); turnTo(sim, 0, W); go(sim, 'regulator', 0, -3)
  until(sim, () => listens.open, 8); assert.ok(listens.open)
  until(sim, () => !listens.open, 8); assert.ok(!listens.open, 'it is one o\u2019clock')
  until(sim, () => listens.open, 8); go(sim, 'clocks', 0, 1)
  wait(sim, 6); assert.ok(!t.deaf.link.open)
  for (let i = 0; i < 6 && !t.deaf.link.open; i++) { sim.swing(-Math.PI / 2); wait(sim, 0.7) }
  assert.ok(t.deaf.link.open); go(sim, 'nest', 0, 1); assert.ok(inRoom(sim, 'nest'))
})

test('whoever falls off the belt is back where they stepped on it, and never on the belt', () => {
  const sim = enter(), t = machine(sim), p = sim.player
  t.main = 2
  sim.teleport(...spotIn(sim, 'ferry', -4, 0)); wait(sim, 1)
  for (let i = 0; i < 12; i++) {
    const was = [p.x, p.y]
    sim.course = { x: 1, y: 0 }; until(sim, () => (p.mood as string) === 'fallen' || p.x > spotIn(sim, 'ferry', 3)[0], 3, () => { sim.jump(); return { x: 1, y: Math.sin(i) * 0.4 } })
    until(sim, () => p.mood !== 'fallen', 2); wait(sim, 0.4 + i * 0.13)
    if (sim.area.deep!.rock[tileAt(sim.area, p.x, p.y)] === 2) { until(sim, () => p.mood === 'fallen', 0.1); continue }
    assert.ok(Math.hypot(p.x - was[0], p.y - was[1]) < 14 && inRoom(sim, 'ferry') || inRoom(sim, 'pinions'))
    sim.teleport(...spotIn(sim, 'ferry', -4, (i % 5) - 2)); wait(sim, 0.1)
  }
  // The power goes elsewhere while they are on it: it folds, and they are put back on the edge.
  sim.teleport(...spotIn(sim, 'ferry', -4, 0)); wait(sim, 0.5); belt(sim, -1); belt(sim, 1); go(sim, 'ferry', -4, 0)
  until(sim, () => sim.area.deep!.rock[tileAt(sim.area, p.x, p.y)] === 2, 9, () => ({ x: t.tracks[0].cars.some((_, n) => { const [x, y] = carAt(t.tracks[0], n); return x < p.x + 2.6 && x > p.x && Math.abs(y - p.y) < 1 }) ? 1 : 0, y: 0 }))
  t.main = 0; until(sim, () => p.mood === 'fallen', 2); assert.equal(p.mood, 'fallen'); until(sim, () => p.mood !== 'fallen', 2)
  wait(sim, 1); assert.notEqual(p.mood, 'fallen'); assert.equal(sim.area.deep!.rock[tileAt(sim.area, p.x, p.y)], 0)
})

/** Everything that decides where one can go. */
const state = (sim: Sim) => { const d = sim.area.deep!; return JSON.stringify([kindOf('engine').save!(d), d.links.filter(l => !engineOf(d).ears.some(e => e.link === l)).map(l => l.open)]) }

test('a game saved in the middle is gone on with as it was, also on what moves', () => {
  const sim = enter(), t = machine(sim)
  go(sim, 'vestibule', 0, -3); wait(sim, 1.3); go(sim, 'table', 5, -1); turnTo(sim, 0, N, E); go(sim, 'table', 0, 0)
  const same = (s: Sim) => { assert.equal(state(s), state(sim)); assert.deepEqual([...s.area.blocked], [...sim.area.blocked]); assert.deepEqual([...s.area.hurdle], [...sim.area.hurdle]); assert.ok(Math.hypot(s.player.x - sim.player.x, s.player.y - sim.player.y) < 0.75) }
  same(again(sim))
  // In the middle of a turn, it has come round.
  use(sim, 'Handle'); wait(sim, 0.6); assert.notEqual(t.discs[0].going, null)
  const mid = again(sim); until(sim, () => t.discs[0].going === null, 3); same(mid); wait(mid, 0.2); go(mid, 'slippers', 0, 0)
  // On the belt, and on the car.
  const two = enter(), q = machine(two)
  q.main = 2; two.teleport(...spotIn(two, 'ferry', -4, 0)); wait(two, 1); go(two, 'ferry', -4, 0)
  until(two, () => two.area.deep!.rock[tileAt(two.area, two.player.x, two.player.y)] === 2, 12, () => ({ x: q.tracks[0].cars.some((_, n) => { const [x, y] = carAt(q.tracks[0], n); return x < two.player.x + 2.6 && x > two.player.x && Math.abs(y - two.player.y) < 0.6 }) ? 1 : 0, y: 0 })); wait(two, 1.2)
  const on = again(two)
  assert.ok(Math.hypot(on.player.x - two.player.x, on.player.y - two.player.y) < 0.75); assert.equal(state(on), state(two)); wait(on, 2); assert.notEqual(on.player.mood, 'fallen')
  const three = enter(), c = machine(three)
  c.main = 1; c.discs[1].turn = 0; settle(three.area.deep!, three.area); three.teleport(...spotIn(three, 'rails', -2, 0)); wait(three, 0.5); use(three, 'Lever'); wait(three, 0.4); assert.notEqual(c.tracks[1].to, null)
  const off = again(three); assert.equal(state(off), state(three)); go(off, 'oilery', 0, 2)
})

/**
 * Tries out everything one can do, and not only what is wise: from wherever that leads one can get back to where one was, so that nothing is ever spoiled.
 * What is done for good (a gate, a bolt, a drop of oil) is done in one order after another. Doors that listen are taken to be open wherever nothing squeaks.
 */
test('no turn of a table and no throw of a clutch ever leaves one without a way on, or a way out', () => {
  const area = makeDeep({ kind: 'engine', land: Colorless, depth: 4, castle: false, keep: true, key: 'hold/8' }, 'x', 1), d = area.deep!, t = engineOf(d), { w } = area, size = area.blocked.length
  const wheelAt = new Set(t.wells[3].tiles), pit = t.wells[4].tiles, tile = (o: { x: number; y: number }) => tileAt(area, o.x, o.y)
  type Spot = { main: number; second: number; turns: number[]; car: number; k: number }
  const [table, crossing, wheel] = t.discs, [, car] = t.tracks, exit = tileAt(area, area.start.x, area.start.y)
  const done = { gates: new Set<number>(), bolts: new Set<number>(), can: false }
  const labels = new Map<string, Int32Array>()
  const set = (s: Spot) => { t.main = s.main as 0; t.second = s.second as 0; t.discs.forEach((o, i) => { o.turn = s.turns[i] }); car.at = s.car }
  /** The floor as it is with things so, each piece that hangs together with a number of its own. */
  const pieces = (s: Spot): Int32Array => {
    const key = [s.main, s.second, ...s.turns, s.car].join()
    let of = labels.get(key)
    if (of) return of
    set(s)
    for (const o of t.discs) if (o.hub) { const [u, v] = Array.from({ length: o.turn }).reduce<[number, number]>(([a, b]) => [-b, a], [o.hub.u, o.hub.v]); o.hub.site.x = o.x + u; o.hub.site.y = o.y + v }
    const [cx, cy] = carAt(car, 0); car.lever!.x = cx + 1; car.lever!.y = cy + 1
    settle(d, area)
    // What runs by itself comes by everywhere sooner or later.
    if (runs(t, 'wheel')) for (const k of wheelAt) { const u = Math.abs((k % w) + 0.5 - wheel.x), v = Math.abs(Math.floor(k / w) + 0.5 - wheel.y); if (Math.min(u, v) <= 1 && Math.max(u, v) <= 4) area.blocked[k] = area.hurdle[k] = 0 }
    if (runs(t, 'belt')) for (const k of pit) area.hurdle[k] = 0
    const put = (l: Link, on: boolean) => { for (const k of l.tiles) area.blocked[k] = on ? 0 : 1 }
    for (const e of t.ears) put(e.link, !(e.to && e.to !== 'cuckoo' && squeaks(t, e.to)))
    put(t.shutter, driven(t, 'shutter')); put(t.deaf.link, true)
    of = new Int32Array(size).fill(-1)
    for (let k = 0, n = 0; k < size; k++) { if (of[k] >= 0 || area.blocked[k] || area.hurdle[k]) continue; const todo = [k]; of[k] = n; for (const q of todo) for (const o of [q - 1, q + 1, q - w, q + w]) if (of[o] < 0 && !area.blocked[o] && !area.hurdle[o]) { of[o] = n; todo.push(o) } n++ }
    labels.set(key, of)
    return of
  }
  const name = (s: Spot) => [s.main, s.second, ...s.turns, s.car, pieces(s)[s.k]].join()
  const near = (of: Int32Array, n: number, o: { x: number; y: number }) => { const k = tile(o); return [k - 1, k + 1, k - w, k + w].some(q => of[q] === n) }
  const mid = (o: { x: number; y: number }) => tile(o)
  const next = (s: Spot): Spot[] => {
    const of = pieces(s), n = of[s.k], all: Spot[] = []
    set(s)
    const by = (o: { x: number; y: number }) => { const k = tile(o); return [k - 1, k + 1, k - w, k + w].find(q => of[q] === n)! }
    if (near(of, n, t.clutch)) all.push({ ...s, main: (s.main + 1) % 3, k: by(t.clutch) })
    if (near(of, n, t.small)) all.push({ ...s, second: 1 - s.second, k: by(t.small) })
    for (const [i, o, room] of [[0, table, 'table'], [1, crossing, 'crossing']] as const) if (runs(t, o.name)) {
      const turns = s.turns.map((q, j) => (j === i ? (q + 1) % (i ? 2 : 4) : q)), r = named(d, room)
      // From an edge, where one stays; or on it, and round with it.
      for (const e of area.sites) if (e.piece === 'handle' && e !== o.hub!.site && e.x > r.x0 && e.x < r.x1 + 1 && e.y > r.y0 && e.y < r.y1 + 1 && near(of, n, e)) all.push({ ...s, turns, k: by(e) })
      if (of[mid(o)] === n) all.push({ ...s, turns, k: mid(o) })
    }
    if (runs(t, 'car')) {
      const to = [0, 4, 8][([0, 4, 8].indexOf(s.car) + 1) % 3], r = named(d, 'rails'), at = (i: number) => tileAt(area, ...car.path[i])
      for (const e of area.sites) if (e.piece === 'lever' && e !== car.lever && e.x > r.x0 && near(of, n, e)) all.push({ ...s, car: to, k: by(e) })
      if (of[at(s.car)] === n) all.push({ ...s, car: to, k: at(to) })
    }
    // Whoever stops the great wheel stops it somewhere.
    const many = all.flatMap(o => { set(o); const on = runs(t, 'wheel'); set(s); return !on && runs(t, 'wheel') ? [0, 1, 2, 3].map(q => ({ ...o, turns: [o.turns[0], o.turns[1], q] })) : [on ? { ...o, turns: [o.turns[0], o.turns[1], 0] } : o] })
    return many
  }
  const goals = (s: Spot): string[] => {
    const of = pieces(s), n = of[s.k], all: string[] = []
    for (const k of d.turnkeys) if (!done.gates.has(k.n) && near(of, n, k)) all.push(`gate ${k.n}`)
    d.keep!.bolts.forEach((b, i) => { const inner = d.rooms[b.link.to]; if (!done.bolts.has(i) && b.link.tiles.some(k => (b.link.ns ? [k + w * Math.sign(inner.y - b.link.y)] : [k + Math.sign(inner.x - b.link.x)]).some(q => of[q] === n))) all.push(`bolt ${i}`) })
    if (!done.can && near(of, n, t.oil.can)) all.push('can')
    if (done.can) t.oil.gears.forEach((g, i) => { if (!g.done && near(of, n, g.site)) all.push(`oil ${i}`) })
    if (of[tileAt(area, d.boss[0], d.boss[1] + 3)] === n) all.push('lord')
    if (of[tile(d.boxes.find(b => b.n === 10)!.site) + w] === n) all.push('vault')
    if (of[tile(d.keep!.lodger) + w] === n) all.push('lodger')
    return all
  }
  const doIt = (g: string) => {
    const [what, i] = g.split(' '), n = +i
    if (what === 'gate') { unlock(area, d.turnkeys[n]); done.gates.add(n) } else if (what === 'bolt') { freeLink(area, d.keep!.bolts[n].link); done.bolts.add(n) } else if (what === 'can') done.can = true; else if (what === 'oil') t.oil.gears[n].done = true
    labels.clear()
  }
  const undo = () => { for (const k of d.turnkeys) { k.link!.open = false; for (const q of k.link!.tiles) area.blocked[q] = 1 } for (const b of d.keep!.bolts) { b.link.open = false; for (const q of b.link.tiles) area.blocked[q] = 1 } done.gates.clear(); done.bolts.clear(); done.can = false; for (const g of t.oil.gears) g.done = false; labels.clear() }
  /** Everything that can come of things as they are, with the ways back. */
  const closure = (from: Spot) => {
    const all = new Map<string, { s: Spot; back: string[] }>([[name(from), { s: from, back: [] }]])
    for (const [key, { s }] of all) for (const q of next(s)) { const to = name(q); if (!all.has(to)) all.set(to, { s: q, back: [] }); all.get(to)!.back.push(key) }
    return all
  }
  let most = 0
  for (const [turn, late] of [['', 'bolt'], ['bolt', 'gate'], ['gate', 'oil']]) {
    undo()
    let from: Spot = { main: 0, second: 0, turns: [3, 1, 0], car: 0, k: exit }
    const seen: string[] = []
    for (let round = 0; round < 24; round++) {
      const all = closure(from), start = name(from), home = new Set([start]), out = [...all.values()].filter(o => { const of = pieces(o.s); return of[o.s.k] === of[exit] })
      most = Math.max(most, all.size)
      for (const key of home) for (const q of all.get(key)!.back) home.add(q)
      assert.equal(home.size, all.size, `after ${seen}: there is no way back from ${[...all.keys()].filter(q => !home.has(q)).slice(0, 3)}`)
      assert.ok(out.length, `after ${seen}: no way out`)
      const found = new Map<string, Spot>(); for (const o of all.values()) for (const g of goals(o.s)) if (!found.has(g)) found.set(g, o.s)
      for (const g of ['lord', 'vault', 'lodger']) if (found.has(g) && !seen.includes(g)) seen.push(g)
      const left = [...found.keys()].filter(g => !['lord', 'vault', 'lodger'].includes(g)).sort((a, b) => +b.startsWith(turn) - +a.startsWith(turn) || +a.startsWith(late) - +b.startsWith(late) || a.localeCompare(b))
      if (!left.length) break
      seen.push(left[0]); from = found.get(left[0])!
      doIt(left[0])
    }
    for (const g of ['lord', 'vault', 'lodger', 'gate 0', 'gate 1', 'gate 2', 'can']) assert.ok(seen.includes(g), `${g} is never got to: ${seen}`)
    assert.equal(done.bolts.size, d.keep!.bolts.length)
  }
  assert.ok(most > 40)
})

test('when the lord has fallen everything runs, and every door that listens stays open', () => {
  const sim = enter(), d = sim.area.deep! as Deep, t = machine(sim)
  sim.beaten.add(d.end); wait(sim, 1.5)
  assert.ok(t.ears.every(e => e.link.open) && t.deaf.link.open && t.shutter.open && runs(t, 'belt') && runs(t, 'wheel') && runs(t, 'car') && runs(t, 'table'))
  sim.swing(0); wait(sim, 0.2); assert.ok(t.ears.every(e => e.link.open))
})

test('what stands about in it stands there, and is in nobody\u2019s way', () => {
  const area = makeDeep({ kind: 'engine', land: Colorless, depth: 4, castle: false, keep: true, key: 'hold/8' }, 'x', 1) as Area, d = area.deep!, own = d.stands.filter(o => !o.what.startsWith('hall '))
  assert.ok(own.length > 90, `${own.length}`)
  for (const s of area.sites) { assert.ok(s.lines?.every(l => l.length <= 178) ?? true); if (s.piece !== 'exit' && s.kind === 'thing' && d.rock[tileAt(area, s.x, s.y)] === 0) assert.notEqual(d.rock[tileAt(area, s.ex, s.ey)], 1, `${s.name} can be stood before`) }
})
