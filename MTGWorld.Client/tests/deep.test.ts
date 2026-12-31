import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Colorless, tileAt } from '../src/world/area.ts'
import { type Car, HALF } from '../src/world/dungeons/archive.ts'
import { footpath } from '../src/world/dungeons/catacomb.ts'
import type { Sleepers } from '../src/world/dungeons/cellar.ts'
import type { Bells } from '../src/world/dungeons/crypt.ts'
import { type Deep, freeLink, KIND_OF, type KindName, unlock, within } from '../src/world/dungeons/deep.ts'
import { beat, heat, type Forge } from '../src/world/dungeons/foundry.ts'
import { about, depthOf, keyed, kindOf, makeDeep, many, restingPlaces, reveal, wayInto } from '../src/world/dungeons/index.ts'
import { KEEP_OF } from '../src/world/dungeons/keeps/index.ts'
import type { Waters } from '../src/world/dungeons/library.ts'
import { promptOf } from '../src/world/places/index.ts'
import { goInside } from '../src/world/sim/places.ts'
import { Sim, type Steer } from '../src/world/sim.ts'
import type { Deeps } from '../src/world/systems/deep.ts'
import { until, worldSeven } from './field.ts'

const LAND: [KindName, number][] = Object.entries(KIND_OF).map(([land, kind]) => [kind!, +land])
const make = (kind: KindName, land: number, depth: number, castle: boolean, seed: number) => makeDeep({ kind, land, depth, castle, key: 'dungeon/1' }, 'x', seed)

/** The player at the door of a dungeon of a land, and inside. */
function below(kind: KindName, alone = true): Sim {
  const sim = new Sim(7, 4, worldSeven()), land = LAND.find(l => l[0] === kind)![1]
  goInside(sim, sim.world.sites.find(s => s.kind === 'dungeon' && s.region === land)!)
  assert.equal(sim.area.deep!.kind, kind)
  if (alone) sim.actors.length = 0
  until(sim, () => false, 0.5)
  return sim
}
const at = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0 }); sim.stop() }
/** Goes on foot to within reach of a spot, and does what there is to do there. */
function use(sim: Sim, s: { x: number; y: number; ex: number; ey: number; act?: unknown }) { at(sim, s.ex, s.ey); (s.act as (sim: Sim, s: unknown) => void)(sim, s) }

/** Everything one can get to from the way in by sound floor alone. */
function reach(area: Area): Set<number> {
  const from = tileAt(area, area.start.x, area.start.y), all = new Set([from]), todo = [from]
  for (const k of todo) for (const o of [k - 1, k + 1, k - area.w, k + area.w]) if (!all.has(o) && o >= 0 && o < area.blocked.length && !area.blocked[o] && !area.hurdle[o]) { all.add(o); todo.push(o) }
  return all
}

test('every dungeon that chance lays out is whole: all of it can be got to, and nothing else', () => {
  for (const [kind, land] of [...LAND, ['hive', Colorless] as [KindName, number]]) for (let depth = 1; depth <= 5; depth++) for (let seed = 0; seed < 12; seed++) for (const castle of depth < 3 ? [false, true] : [false]) {
    if (castle && land === Colorless) continue
    const area = make(kind, land, depth, castle, seed), d = area.deep!, what = `${kind} ${depth} ${seed}${castle ? ' castle' : ''}`
    assert.ok(d.rooms.length >= 7 && d.rooms.length <= 15, `${what}: ${d.rooms.length} rooms`)
    assert.deepEqual([d.foes.length, d.wanderers.length, d.turnkeys.length], [many(d.depth, castle), about(d.depth, castle), keyed(d.depth, castle)], what)
    assert.deepEqual(d.boxes.map(b => b.n), [0, 1, 2, 3, ...d.turnkeys.map(t => 4 + t.n)], what)
    assert.equal(area.blocked[d.secret.k], 1)
    // As it stands once every door is open.
    reveal(area)
    const all = new Set<number>()
    if (kind === 'library') { const t = d.trick as Waters; for (const high of [true, false]) { t.high = high; for (const l of t.wet) for (let y = l.link.y0; y <= l.link.y1; y++) for (let x = l.link.x0; x <= l.link.x1; x++) area.hurdle[y * area.w + x] = 0 } }
    if (kind === 'hive') area.hurdle.fill(0)
    for (const l of d.links) if (kind !== 'archive') for (const k of l.tiles) area.blocked[k] = 0
    if (kind === 'archive') for (let k = 0; k < d.rock.length; k++) if (d.rock[k] === 2 && !area.sites.some(s => tileAt(area, s.x, s.y) === k)) area.blocked[k] = 0
    for (const l of d.links) for (const k of l.tiles) area.blocked[k] = 0
    for (const k of reach(area)) all.add(k)
    const near = (x: number, y: number) => [[0, 1], [1, 0], [-1, 0], [0, -1]].some(([u, v]) => all.has(tileAt(area, x + u, y + v)))
    for (const s of area.sites) assert.ok(near(s.x, s.y) || all.has(tileAt(area, s.ex, s.ey)), `${what}: no way to ${s.name}`)
    for (const [x, y] of [...d.foes, ...d.wanderers, ...d.turnkeys.map(t => [t.x, t.y]), d.boss]) assert.ok(all.has(tileAt(area, x, y)), `${what}: nobody can get to whoever is at ${x}, ${y}`)
    for (const k of all) assert.ok(d.rock[k] !== 1 || k === d.secret.k || (k % area.w >= d.secret.x0 && k % area.w <= d.secret.x1), `${what}: a hole in the wall at ${k % area.w}, ${Math.floor(k / area.w)}`)
    assert.ok(restingPlaces(area).length >= 2, `${what}: places to lay things`)
  }
})

test('whoever has a key can be got to before the gate it is for, and nobody gets to the end but by all of them', () => {
  for (const [kind, land] of [...LAND, ['hive', Colorless] as [KindName, number]]) for (let depth = 1; depth <= 5; depth++) for (let seed = 0; seed < 12; seed++) for (const castle of depth < 3 && land !== Colorless ? [false, true] : [false]) {
    if (kind === 'archive') continue
    const area = make(kind, land, depth, castle, seed), d = area.deep!, what = `${kind} ${depth} ${seed}${castle ? ' castle' : ''}`, own = new Set(d.turnkeys.map(t => t.link))
    // With all the kind's own tricks done, and only the gates still shut.
    if (kind !== 'catacomb') area.hurdle.fill(0)
    for (const l of d.links) if (!own.has(l)) for (const k of l.tiles) area.blocked[k] = 0
    for (const t of d.turnkeys) {
      const got = reach(area)
      assert.ok(got.has(tileAt(area, t.x, t.y)), `${what}: no way to turnkey ${t.n}`)
      assert.ok(!got.has(tileAt(area, d.boss[0], d.boss[1])), `${what}: a way round gate ${t.n}`)
      assert.ok(!t.link!.open && got.has(tileAt(area, t.lock!.ex, t.lock!.ey)), `${what}: no way to lock ${t.n}`)
      unlock(area, t)
      assert.ok(!area.sites.includes(t.lock!))
    }
    assert.ok(reach(area).has(tileAt(area, d.boss[0], d.boss[1])), what)
  }
})

/** Whoever is at a post is met and dueled. */
const fight = (sim: Sim, post: string, won: boolean) => { const a = sim.actors.find(o => o.post === post)!; at(sim, a.x, a.y + 1); sim.encounter = { foe: a, how: 'challenge', left: 1, dueling: true }; sim.dismiss(won); until(sim, () => false, 0.1) }

test('a turnkey beaten opens their gate and their chest for good, however often one is put out', () => {
  const sim = below('crypt', false), d = sim.area.deep!, [t] = d.turnkeys, chest = d.boxes.find(b => b.n === 4)!, door = sim.world.sites.find(s => s.kind === 'dungeon' && s.region === 0)!
  assert.ok(sim.actors.find(a => a.post === t.post)!.name.startsWith('Turnkey ') && t.name.startsWith('Turnkey '))
  use(sim, t.lock!); assert.match(sim.speech!.text, new RegExp(t.name))
  use(sim, chest.site); assert.ok(!chest.open)
  fight(sim, t.post, true)
  assert.ok(t.link!.open && t.link!.tiles.every(k => !sim.area.blocked[k]) && !sim.area.sites.includes(t.lock!))
  use(sim, chest.site); assert.ok(chest.open)
  assert.ok(sim.wants.some(w => w.kind === 'ask' && w.ask === 'deep-box' && (w.with as { box: number }).box === 4))
  fight(sim, `${d.key}/0`, true); fight(sim, `${d.key}/1`, false)
  assert.equal(sim.area.kind, 'world')
  assert.ok(sim.beaten.has(t.post) && !sim.beaten.has(`${d.key}/0`))
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  goInside(again, door)
  const e = again.area.deep!
  assert.ok(e.turnkeys[0].link!.open && e.turnkeys[0].link!.tiles.every(k => !again.area.blocked[k]) && e.boxes.find(b => b.n === 4)!.open)
  assert.ok(!again.actors.some(a => a.post === t.post) && again.actors.some(a => a.post === `${d.key}/0`))
})

test('a turnkey whose duel is skipped is gone, and their gate open', () => {
  const sim = below('crypt', false), d = sim.area.deep!, [t] = d.turnkeys, a = sim.actors.find(o => o.post === t.post)!
  at(sim, a.x, a.y + 1); sim.encounter = { foe: a, how: 'challenge', left: 1, dueling: true }; sim.skip()
  until(sim, () => false, 0.1)
  assert.ok(t.link!.open && !sim.actors.includes(a))
})

test('the drawer a turnkey minds stays shut until they are beaten', () => {
  const sim = below('archive', false), d = sim.area.deep!, c = d.trick as Car, [t] = d.turnkeys, drawer = c.drawers.find(o => within(d.rooms[t.room], o.site.x, o.site.y))!
  use(sim, drawer.site); assert.ok(!drawer.pulled)
  fight(sim, t.post, true)
  use(sim, drawer.site); assert.ok(drawer.pulled)
})

test('those who go about get from room to room, over sound floor, and never to the door', () => {
  for (const kind of ['crypt', 'catacomb', 'foundry', 'cellar', 'library'] as KindName[]) {
    const sim = below(kind, false), d = sim.area.deep!, who = sim.actors.filter(a => a.post?.startsWith(`${d.key}/w`)), been = who.map(() => new Set<number>())
    assert.equal(who.length, d.wanderers.length)
    until(sim, () => { sim.grace = 9; who.forEach((a, i) => { assert.ok(a.mood !== 'fallen', `${kind}: fell`); for (const o of d.rooms) if (within(o, a.x, a.y)) { been[i].add(o.id); assert.ok(o.role !== 'entry' && o.role !== 'boss') } }); return false }, 120)
    assert.ok(been.some(b => b.size > 1), `${kind}: ${been.map(b => b.size)}`)
  }
})

test('it is the same dungeon each time, and deeper further from home', () => {
  const a = make('crypt', 0, 3, false, 5), b = make('crypt', 0, 3, false, 5)
  assert.deepEqual(a.blocked, b.blocked)
  assert.deepEqual((a.deep!.trick as Bells).cantors.map(c => c.phrase), (b.deep!.trick as Bells).cantors.map(c => c.phrase))
  const sim = new Sim(7, 4, worldSeven()), all = sim.world.sites.filter(s => s.kind === 'dungeon')
  assert.ok(new Set(all.map(s => depthOf(sim, s))).size >= 3)
  // No-man's land keeps the dragon.
  assert.ok(all.every(s => !!wayInto(sim, s) === (s.region < 5 || s.region === 8)))
})

test('bells rung back in the order they were heard open the door, and in any other they don\u2019t', () => {
  const sim = below('crypt'), t = sim.area.deep!.trick as Bells, c = t.cantors[0], room = sim.area.deep!.rooms[c.room]
  at(sim, room.x, room.y)
  let heard: number[] = []
  const listen = () => { heard = []; until(sim, () => { heard.push(...sim.happenings.filter(h => /^bell\d/.test(h.kind)).map(h => +h.kind[4])); sim.happenings = []; return heard.length >= c.phrase.length && c.playing < 0 }, 12) }
  listen()
  assert.deepEqual(heard, c.phrase)
  const ring = (note: number) => { use(sim, t.bells.find(b => b.room === c.room && b.note === note)!.site); until(sim, () => false, 0.5) }
  ring(c.phrase[0]); ring(t.bells.find(b => b.room === c.room && b.note !== c.phrase[1])!.note)
  assert.equal(c.got, 0)
  assert.ok(!c.link.open)
  at(sim, room.x, room.y); sim.happenings = []; listen()
  assert.deepEqual(heard, c.phrase, 'he does it again')
  for (const n of c.phrase) ring(n)
  assert.ok(c.link.open && c.link.tiles.every(k => !sim.area.blocked[k]))
})

test('no turn of the wheels shuts anyone in: there is a wheel wherever one can be left standing', () => {
  for (let depth = 1; depth <= 5; depth++) for (let seed = 0; seed < 8; seed++) {
    const sim = below('library'), area = make('library', 1, depth, false, seed), d = area.deep!, t = d.trick as Waters
    for (const k of d.turnkeys) unlock(area, k)
    sim.area = area
    // From each side of the water, by what can be walked to and the wheels in it, everything is to be had.
    const full = new Set<string>(), turn = (n: number) => { t.level = t.high ? 1 : 0; t.wheels[n].site.act!(sim, t.wheels[n].site); t.level = t.high ? 1 : 0 }
    const from = (x: number, y: number) => { const a = area.start; area.start = { x, y }; const r = reach(area); area.start = a; return r }
    const grow = (x: number, y: number) => { const r = from(x, y), id = `${t.high}/${[...r].sort((a, b) => a - b)[0]}/${r.size}`; if (full.has(id)) return; full.add(id); const here = t.wheels.map((w, n) => ({ n, w })).filter(({ w }) => r.has(tileAt(area, w.site.ex, w.site.ey))); assert.ok(here.length || r.has(tileAt(area, area.start.x, area.start.y)) || r.size > 40, `${depth} ${seed}: stuck`); seen.push(...r); for (const { n, w } of here) { turn(n); grow(w.site.ex, w.site.ey); turn(n) } }
    const seen: number[] = []
    grow(area.start.x, area.start.y)
    const got = new Set(seen)
    for (const [x, y] of [...d.foes, d.boss]) assert.ok(got.has(tileAt(area, x, y)), `${depth} ${seed}: ${x}, ${y}`)
  }
})

test('the small flame goes ahead to the end by floor that holds, and never out of reach of whoever follows', () => {
  const sim = below('catacomb', false), d = sim.area.deep!, boss = d.boss, f = (d.trick as { flame: { x: number; y: number; way: [number, number][] } }).flame
  const key = d.turnkeys[0], first = f.way.at(-1)!
  assert.ok(Math.hypot(first[0] - key.x, first[1] - key.y) < 2, 'to whoever has the key first')
  sim.actors = sim.actors.filter(a => a.post === `${d.key}/boss`)
  until(sim, () => false, 0.5)
  assert.ok(footpath(sim.area, tileAt(sim.area, sim.player.x, sim.player.y), tileAt(sim.area, boss[0], boss[1] + 2)).length > 20)
  const p = sim.player
  let fell = 0
  const steer = (): Steer => { const to = f.way[0] ?? [p.x, p.y - 1], x = to[0] - p.x, y = to[1] - p.y, l = Math.hypot(x, y) || 1; return { x: (x / l) * 0.8, y: (y / l) * 0.8 } }
  const took = until(sim, () => { fell += +(p.mood === 'fallen'); assert.ok(Math.hypot(f.x - p.x, f.y - p.y) < 9); return !!sim.encounter || Math.hypot(p.x - boss[0], p.y - boss[1]) < 3.5 }, 200, steer)
  assert.ok(took < 200, `at ${p.x}, ${p.y}`)
  assert.equal(fell, 0)
})

test('a plate glows before it is hot, and whoever is on it then is seen off to sound ground, unharmed', () => {
  const sim = below('foundry'), d = sim.area.deep!, t = d.trick as Forge
  for (const f of t.floors) for (let y = f.y0; y <= f.y1; y++) for (let x = f.x0; x <= f.x1; x++) for (let n = 0; n < 8; n++) { const now = (n + 0.5) * beat(d); if (heat(d, f, x, y, now) === 2) assert.equal(heat(d, f, x, y, now - beat(d)), 1) }
  const f = t.floors[0]
  at(sim, d.rooms[f.room].x, f.y1 + 1.5); until(sim, () => false, 0.2)
  at(sim, d.rooms[f.room].x, f.y1 - 1); t.safe = { x: d.rooms[f.room].x, y: f.y1 + 1.5 }
  assert.ok(until(sim, () => !!sim.blown, 5) < 5)
  until(sim, () => !sim.blown, 3)
  assert.ok(Math.hypot(sim.player.x - t.safe.x, sim.player.y - t.safe.y) < 1 && sim.soot > 0)
  // Whoever minds the beat gets over, a plate at a time, with none of them ever hot that is stood on or stepped to.
  for (const g of t.floors) {
    const p = sim.player, room = d.rooms[g.room], slot = beat(d) / 2, hot = (x: number, y: number, n: number) => y >= g.y0 && y <= g.y1 && heat(d, g, x, y, (n + 0.5) * slot) === 2
    const x0 = Math.floor(room.x), first = Math.ceil(sim.time / slot) + 6, back = new Map<string, string>(), from = `${x0},${g.y1 + 1},${first}`, todo = [from]
    back.set(from, '')
    let end = ''
    for (const s of todo) {
      const [x, y, n] = s.split(',').map(Number)
      if (y < g.y0) { end = s; break }
      for (const [u, v] of [[0, -1], [1, 0], [-1, 0], [0, 0], [0, 1]]) { const to = `${x + u},${y + v},${n + 1}`; if (x + u < g.x0 || x + u > g.x1 || y + v > g.y1 + 1 || back.has(to) || hot(x, y, n) || hot(x + u, y + v, n)) continue; back.set(to, s); todo.push(to) }
      if (back.size > 40000) break
    }
    assert.ok(end, `${g.how}: a way over`)
    const plan = new Map<number, [number, number]>()
    for (let s = end; s; s = back.get(s)!) { const [x, y, n] = s.split(',').map(Number); plan.set(n, [x + 0.5, y + 0.5]) }
    at(sim, room.x, g.y1 + 1.5); sim.soot = 0
    const steer = (): Steer => { const to = plan.get(Math.floor(sim.time / slot) + 1) ?? (sim.time < first * slot ? [room.x, g.y1 + 1.5] : [p.x, g.y0 - 1]), x = to[0] - p.x, y = to[1] - p.y, l = Math.hypot(x, y); return l < 0.05 ? { x: 0, y: 0 } : { x: (x / l) * Math.min(1, l * 2.5), y: (y / l) * Math.min(1, l * 2.5) } }
    assert.ok(until(sim, () => p.y < g.y0, 25, steer) < 25, `${g.how}: at ${p.x}, ${p.y}`)
    assert.equal(sim.soot, 0, `${g.how}: singed`)
  }
})

test('each door sleeps in its own way, and gives way to what it minds', () => {
  const sim = below('cellar'), t = sim.area.deep!.trick as Sleepers
  assert.deepEqual(new Set(t.doors.map(o => o.temper)).size, 3)
  for (const o of t.doors) {
    at(sim, o.site.ex, o.site.ey)
    const knock = () => { sim.sinceSwing = 9; sim.swing(Math.atan2(o.link.y - sim.player.y, o.link.x - sim.player.x)); until(sim, () => false, 0.5) }
    if (o.temper === 'log') { for (let n = 0; n < 3; n++) { assert.ok(!o.up); knock() } assert.ok(o.up); continue }
    if (o.temper === 'light') { knock(); assert.ok(!o.up); assert.ok(until(sim, () => o.up, 6) < 6); continue }
    assert.ok(until(sim, () => o.link.open, 14) < 14)
    assert.ok(until(sim, () => !o.link.open, 4) < 4)
  }
  // From as far off as the prompt is to be read, whichever way the cursor points.
  const again = below('cellar'), o = (again.area.deep!.trick as Sleepers).doors.find(o => o.temper === 'log')!, u = o.site.ex - o.link.x, v = o.site.ey - o.link.y, k = 2 / Math.hypot(u, v)
  at(again, o.link.x + u * k, o.link.y + v * k); until(again, () => false, 0.1)
  assert.equal(promptOf(again, again.near!), 'Knock on the door')
  for (let n = 0; n < 3; n++) { assert.ok(!o.up); again.act(Math.atan2(v, u)); until(again, () => false, 0.5) }
  assert.ok(o.up && o.link.open)
})

test('whatever a blow does to a thing in a dungeon, the button that reads and opens things does too', () => {
  const doors = Object.entries(KEEP_OF).map(([land]) => ({ kind: 'keep', region: +land })), all = [...LAND.map(([, region]) => ({ kind: 'dungeon', region })), ...doors, { kind: 'hive', region: Colorless }]
  let tried = 0
  for (const door of all) {
    const sim = new Sim(7, 4, worldSeven()), into = sim.world.sites.find(s => s.kind === door.kind && (door.kind === 'hive' || s.region === door.region))!
    goInside(sim, into)
    const { area } = sim, d = area.deep!, state = () => JSON.stringify([kindOf(d.kind).save?.(d), /* A yawner opens by itself. */ d.kind !== 'cellar' && d.links.map(l => l.open)]).replace(/\d+\.\d+/g, '')
    for (const s of area.sites.filter(s => s.kind === 'thing' && s.piece !== 'chest' && s.piece !== 'fountain')) {
      const go = (how: () => void) => { let changed = false; for (let n = 0; n < 3; n++) { sim.actors.length = 0; sim.encounter = null; sim.blown = null; at(sim, s.ex, s.ey); sim.freeze = 0; until(sim, () => false, 0.06); if (sim.near !== s || sim.area !== area) return changed; const was = state(); sim.sinceSwing = 9; how(); until(sim, () => false, 0.45); changed ||= state() !== was } return changed }
      const before = state(), did = go(() => sim.act())
      // A car takes a while to get there, and what was pumped up a while to run out again.
      if (!did) until(sim, () => state() !== before, 14)
      if (did || state() !== before) { tried++; continue }
      assert.ok(!go(() => sim.swing(Math.atan2(s.y - sim.player.y, s.x - sim.player.x))), `${d.kind}: a blow does something to ${s.name}, and the button only \u201c${promptOf(sim, s)}\u201d`)
    }
  }
  assert.ok(tried > 40, `${tried}`)
})

test('the car takes one along, stops where there are rooms, and goes no further than one is filed for', () => {
  const sim = below('archive'), d = sim.area.deep!, c = d.trick as Car, p = sim.player
  const ride = (way: 1 | -1) => { at(sim, c.x, c.y); const h = c.handles.find(o => o.way === way)!; h.site.act!(sim, h.site); until(sim, () => c.to === null, 20, () => ({ x: 1, y: 0.4 })) }
  for (let n = 1; n < c.stops.length; n++) {
    ride(1)
    assert.equal(c.at, n)
    assert.ok(Math.abs(p.x - c.x) < HALF && Math.abs(p.y - c.y) < HALF, 'and is in it still')
    ride(1); assert.equal(c.at, n)
    const drawer = c.drawers.find(o => o.stop === n)!, way = footpath(sim.area, tileAt(sim.area, c.x, c.y), tileAt(sim.area, drawer.site.ex, drawer.site.ey))
    assert.ok(way.length > 5, 'there is a way to the drawer')
    use(sim, drawer.site)
  }
  at(sim, c.x, c.y); until(sim, () => false, 0.1)
  assert.ok(footpath(sim.area, tileAt(sim.area, c.x, c.y), tileAt(sim.area, d.boss[0], d.boss[1])).length > 5)
  ride(-1); assert.equal(c.at, c.stops.length - 2)
})

test('a game taken up again in a dungeon has the doors open that were, to walk through as well as to look at', () => {
  const sim = below('crypt', false), d = sim.area.deep!, link = (d.trick as Bells).cantors[0].link
  freeLink(sim.area, link)
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }), on = again.area.deep!.links.find(l => l.id === link.id)!
  assert.ok(on.open)
  assert.deepEqual([...again.area.blocked], [...sim.area.blocked])
  assert.deepEqual(link.tiles.map(k => again.world.blocked[k]), link.tiles.map(k => sim.world.blocked[k]), 'and the world outside is as it was')
})

test('to lose is to be put outside, with all of them up again, and doors, chests and what was found as they were', () => {
  const sim = below('crypt', false), d = sim.area.deep!, foe = sim.actors.find(a => a.post === `${d.key}/0`)!
  const fight = (won: boolean) => { const a = sim.actors.find(o => o.post === foe.post) ?? sim.actors.find(o => o.post?.startsWith(d.key))!; at(sim, a.x, a.y); sim.encounter = { foe: a, how: 'caught', left: 1, dueling: true }; sim.dismiss(won) }
  fight(true)
  assert.ok(sim.beaten.has(foe.post!) && sim.area.deep)
  sim.area.deep!.boxes[0].open = true
  reveal(sim.area)
  sim.wants = []
  fight(false)
  assert.equal(sim.area.kind, 'world')
  assert.ok(sim.system<Deeps>('deep').out < 1)
  assert.ok(!sim.beaten.has(foe.post!) && sim.wants.some(w => w.kind === 'ask' && w.ask === 'deep-out'))
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  goInside(again, again.world.sites.find(s => s.kind === 'dungeon' && s.region === 0)!)
  assert.ok(again.area.deep!.boxes[0].open && again.area.deep!.secret.found)
  assert.equal(again.actors.length, d.foes.length + d.wanderers.length + d.turnkeys.length + 1)
  // Beaten, the one at the end stays so, and the great chest can be opened.
  const boss = again.actors.find(a => a.post?.endsWith('/boss'))!, chest = again.area.deep!.boxes.find(b => b.n === 3)!
  use(again, chest.site); assert.ok(!chest.open)
  again.encounter = { foe: boss, how: 'challenge', left: 1, dueling: true }; again.dismiss(true)
  use(again, chest.site); assert.ok(chest.open)
  again.leave(); goInside(again, again.world.sites.find(s => s.kind === 'dungeon' && s.region === 0)!)
  assert.equal(again.actors.length, 0)
  const later = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(again.snapshot())) })
  assert.equal(later.area.deep?.kind, 'crypt', 'and a game left in there is gone on with in there')
  assert.ok((later.area.deep as Deep).boxes.find(b => b.n === 3)!.open)
  assert.ok(!later.wants.some(w => w.kind === 'ask' && w.ask === 'deep-in'))
})

test('a duel that was over before the player came back to it goes as it went', () => {
  const back = (how: 'won' | 'lost' | 'neither') => {
    const sim = below('crypt', false), key = sim.area.deep!.key, saved = JSON.parse(JSON.stringify(sim.snapshot()))
    const again = new Sim(7, 4, worldSeven(), { from: { ...saved, against: `${key}/0` } })
    assert.ok(again.wants.some(w => w.kind === 'ask' && w.ask === 'deep-resumed'))
    again.system<Deeps>('deep').resumed(again, how)
    until(again, () => false, 2)
    return { sim: again, foe: again.actors.some(a => a.post === `${key}/0`), beaten: again.beaten.has(`${key}/0`) }
  }
  const won = back('won'), lost = back('lost'), neither = back('neither')
  assert.ok(won.sim.area.deep && won.beaten && !won.foe)
  assert.equal(lost.sim.area.kind, 'world')
  assert.ok(neither.sim.area.deep && !neither.beaten && neither.foe)
  assert.equal(neither.sim.snapshot().against, undefined)
})
