import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Blue, Hurdle, type Site, tileAt } from '../src/world/area.ts'
import { type Deep, type Link, type Room, within } from '../src/world/dungeons/deep.ts'
import { kindOf, makeDeep } from '../src/world/dungeons/index.ts'
import { named, wayOf } from '../src/world/dungeons/keeps/drawing.ts'
import { floatAt, type Mark, settle, tideOf } from '../src/world/dungeons/keeps/spire.ts'
import { goInside } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'

const make = () => makeDeep({ kind: 'spire', land: Blue, depth: 4, castle: false, keep: true, key: 'hold/1' }, 'x', 1)
const DIRS = [[1, 0], [-1, 0], [0, 1], [0, -1]] as const
/** The keep as somebody finds it who has come in, with nobody else about. */
const inside = (): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, sim.world.sites.find(s => s.kind === 'keep' && s.region === Blue)!); sim.actors.length = 0; until(sim, () => false, 0.5); return sim }

/** Where one gets in one go from a tile: a step, or a jump over no more than two tiles of water. */
function* next(area: Area, k: number): Generator<number> {
  const sound = (o: number) => area.blocked[o] === 0 && !area.hurdle[o]
  for (const [u, v] of DIRS) {
    const by = v * area.w + u
    if (sound(k + by)) { yield k + by; continue }
    for (let n = 1; n <= 2 && area.hurdle[k + by * n] === Hurdle.Pit && !area.blocked[k + by * n]; n++) if (sound(k + by * (n + 1))) { yield k + by * (n + 1); break }
  }
}
/** Which tiles hang together, by a number each. */
function parts(area: Area): Int32Array {
  const of = new Int32Array(area.blocked.length).fill(-1)
  let n = 0
  for (let k = 0; k < of.length; k++) {
    if (of[k] >= 0 || area.blocked[k] || area.hurdle[k]) continue
    const todo = [k]; of[k] = n
    for (const o of todo) for (const q of next(area, o)) if (of[q] < 0) { of[q] = n; todo.push(q) }
    n++
  }
  return of
}

test('whatever anybody does with the water, everything needed can still be done, and there is a way out', () => {
  const area = make(), d = area.deep!, t = tideOf(d), { w } = area
  // Doors that are opened for good: gates, bolts, the vote. They stay shut while it is looked which floors hang together.
  const doors: { link: Link; bolt: boolean }[] = [...d.turnkeys.map(k => ({ link: k.link!, bolt: false })), { link: t.vote, bolt: false }, ...d.keep!.bolts.map(b => ({ link: b.link, bolt: true }))]
  const at = ([0, 1, 2] as Mark[]).map(mark => { t.mark = mark; t.level = mark; settle(d, area); return parts(area) })
  const beside = (s: Site) => DIRS.map(([u, v]) => tileAt(area, s.x + u, s.y + v)), middle = (o: Room) => tileAt(area, o.x, o.y + 3)
  /** The tile before a door on the side of one of its rooms. */
  const before = (l: Link, room: number) => { const o = d.rooms[room], back = l.ns ? (o.y < l.y ? -w : w) : o.x < l.x ? -1 : 1; return tileAt(area, l.x, l.y) + back }
  interface State { mark: Mark; back: Mark | -1; tile: number; doors: number; ayes: number; green: boolean }
  const key = (s: State) => `${s.mark} ${s.back} ${at[s.mark][s.tile]} ${s.doors} ${s.ayes} ${s.green}`
  const first: State = { mark: 0, back: -1, tile: tileAt(area, area.start.x, area.start.y), doors: 0, ayes: 0, green: false }
  const all = new Map([[key(first), first]]), from = new Map<string, Set<string>>(), todo = [first]
  let chests = new Set<number>(), lodger = false
  for (const s of todo) {
    const mine = at[s.mark][s.tile], here = (k: number) => at[s.mark][k] === mine, me = key(s)
    const to = (o: Partial<State>) => { const n = { ...s, ...o }; if (at[n.mark][n.tile] < 0) return; const k = key(n); if (!all.has(k)) { all.set(k, n); todo.push(n) } if (!from.has(k)) from.set(k, new Set()); from.get(k)!.add(me) }
    // The water goes back while one is anywhere in that room, or as near firm ground as one is put.
    if (s.back !== -1) { const o = d.rooms.find(q => within(q, (s.tile % w) + 0.5, Math.floor(s.tile / w) + 0.5))!; for (let y = o.y0; y <= o.y1; y++) for (let x = o.x0; x <= o.x1; x++) if (here(y * w + x) && !floatAt(t, x + 0.5, y + 0.5)) to({ mark: s.back as Mark, back: -1, tile: y * w + x }) }
    for (const q of t.wheels) for (const k of beside(q.site)) if (here(k) && !(q.desk && q.mark === 1 && !s.green)) to({ mark: q.mark, back: q.how === 'wheel' ? -1 : s.back === -1 ? s.mark : s.back, tile: k, green: s.green || q.mark === 1 })
    t.ayes.forEach((a, i) => { if (beside(a.site).some(here)) { const ayes = s.ayes | (1 << i); to({ ayes, doors: ayes === 7 ? s.doors | (1 << 3) : s.doors }) } })
    d.turnkeys.forEach((k, i) => { if (here(tileAt(area, k.x, k.y))) to({ doors: s.doors | (1 << i) }) })
    doors.forEach(({ link: l, bolt }, i) => {
      const [a, b] = [before(l, l.from), before(l, l.to)]
      if (bolt && here(b)) to({ doors: s.doors | (1 << i) })
      if (s.doors & (1 << i)) { if (here(a)) to({ tile: b }); if (here(b)) to({ tile: a }) }
    })
    for (const b of d.boxes) if (beside(b.site).some(here)) chests.add(b.n)
    lodger ||= here(tileAt(area, d.keep!.lodger.x, d.keep!.lodger.y))
  }
  const back = (ends: State[]) => { const seen = new Set(ends.map(key)), list = [...seen]; for (const k of list) for (const o of from.get(k) ?? []) if (!seen.has(o)) { seen.add(o); list.push(o) } return seen }
  const lord = middle(d.rooms.find(o => o.role === 'boss')!), states = [...all.values()], won = back(states.filter(s => at[s.mark][s.tile] === at[s.mark][lord])), out = back(states.filter(s => at[s.mark][s.tile] === at[s.mark][first.tile]))
  const say = (s: State) => `${JSON.stringify(s)} in ${d.rooms.find(o => within(o, (s.tile % w) + 0.5, Math.floor(s.tile / w) + 0.5))?.name}`
  assert.ok(states.length > 100, `${states.length} states`)
  assert.deepEqual(states.filter(s => !won.has(key(s))).slice(0, 3).map(say), [], 'no way on')
  assert.deepEqual(states.filter(s => !out.has(key(s))).slice(0, 3).map(say), [], 'no way out')
  assert.ok(lodger, 'the lodger can be found')
  for (const b of d.boxes) if (b.n !== 2 && !(b.n >= 7 && b.n < 10)) assert.ok(chests.has(b.n), `chest ${b.n}`)
})

test('the rooms are as wide as they are drawn, and every way with a float in it is too wide to be jumped', () => {
  const area = make(), d = area.deep!, t = tideOf(d)
  assert.equal(t.ayes.length, 3)
  for (const f of t.floats) if (f.link) assert.ok((f.link.ns ? f.y1 - f.y0 : f.x1 - f.x0) >= 3, `${d.rooms[f.link.from].name} to ${d.rooms[f.link.to].name}`)
  for (const l of d.links) for (let y = l.y0; y <= l.y1; y++) for (let x = l.x0; x <= l.x1; x++) if (!floatAt(t, x + 0.5, y + 0.5)) assert.ok(!area.hurdle[y * area.w + x])
  // Nobody stands before the door of a room, nor on the water there.
  for (const l of d.links) for (const o of [d.rooms[l.from], d.rooms[l.to]]) for (const s of [-1, 0, 1]) {
    const [x, y] = l.ns ? [Math.floor(l.x) + s, o.y < l.y ? o.y1 : o.y0] : [o.x < l.x ? o.x1 : o.x0, Math.floor(l.y) + s], k = y * area.w + x
    assert.ok(!area.blocked[k] && !area.hurdle[k], `${o.name} at the way to ${d.rooms[l.from === o.id ? l.to : l.from].name}`)
  }
})

/** Walks and jumps by what is sound just now, as somebody would who sees where to. */
function go(sim: Sim, x: number, y: number, seconds = 40): boolean {
  const p = sim.player, { area } = sim, goal = tileAt(area, x, y), from = tileAt(area, p.x, p.y), came = new Map([[from, from]]), todo = [from]
  for (const k of todo) { if (k === goal) break; for (const o of next(area, k)) if (!came.has(o)) { came.set(o, k); todo.push(o) } }
  if (!came.has(goal)) return false
  const way: number[] = []
  for (let k = goal; k !== from; k = came.get(k)!) way.unshift(k)
  let last = from
  for (const k of way) {
    const u = (k % area.w) + 0.5, v = Math.floor(k / area.w) + 0.5, far = Math.abs((k % area.w) - (last % area.w)) + Math.abs(Math.floor(k / area.w) - Math.floor(last / area.w)) > 1
    for (; seconds > 0 && Math.hypot(u - p.x, v - p.y) > 0.12; seconds -= DT) {
      const dx = u - p.x, dy = v - p.y, n = Math.hypot(dx, dy)
      if (far && sim.grounded(p) && area.hurdle[tileAt(area, p.x + (dx / n) * 0.45, p.y + (dy / n) * 0.45)]) sim.jump()
      const hard = Math.min(1, n * 3 + 0.1)
      sim.step(DT, { x: (dx / n) * hard, y: (dy / n) * hard })
    }
    last = k
  }
  until(sim, () => sim.grounded(p), 1)
  return tileAt(area, p.x, p.y) === goal
}
const to = (sim: Sim, room: string, i: number, j: number) => { const o = named(sim.area.deep!, room); assert.ok(go(sim, o.x0 + i + 0.5, o.y0 + j + 0.5), `to ${room} ${i}, ${j}`) }
const still = (sim: Sim) => until(sim, () => tideOf(sim.area.deep!).rests, 4)
/** Goes up to something in a room and uses it. */
function use(sim: Sim, room: string, piece: string, mark?: Mark) {
  const d = sim.area.deep!, o = named(d, room), all = sim.area.sites.filter(s => s.piece === piece && within(o, s.x, s.y) && (mark === undefined || tideOf(d).wheels.find(w => w.site === s)?.mark === mark))
  for (const s of all.sort((a, b) => Math.hypot(a.x - sim.player.x, a.y - sim.player.y) - Math.hypot(b.x - sim.player.x, b.y - sim.player.y))) for (const [u, v] of DIRS) if (go(sim, s.x + u, s.y + v)) { s.act!(sim, s); return }
  assert.fail(`no ${piece} ${mark ?? ''} to be got to in ${room}`)
}

test('the whole of it can be walked: to the lord, by way of every wheel, pump, plug and arm, and to the lodger', () => {
  const sim = inside(), d = sim.area.deep!, t = tideOf(d), wheel = (room: string, mark: Mark) => { use(sim, room, 'wheel', mark); still(sim) }
  assert.ok(!go(sim, named(d, 'well').x, named(d, 'well').y0 + 1.5), 'the first water is in the way')
  wheel('waiting', 2); to(sim, 'waiting', 6, 1)
  // West: by the high water in, by the low across, and by the high out again.
  to(sim, 'records', 8, 4); wheel('records', 0); to(sim, 'drying', 5, 5); wheel('records', 2); to(sim, 'cloaks', 9, 1)
  for (const b of d.keep!.bolts.filter(o => o.link !== wayOf(d, 'clerks', 'committee'))) { b.link.open = true; for (const k of b.link.tiles) sim.area.blocked[k] = 0 }
  // East: over the floating seats.
  to(sim, 'well', 1, 1); wheel('well', 0); to(sim, 'jury', 0, 5); wheel('jury', 2); to(sim, 'gallery', 5, 5); wheel('jury', 0); to(sim, 'robing', 5, 2)
  // The arms: one for a jump, one for a pump, one for a plug.
  use(sim, 'clerks', 'aye'); to(sim, 'chamber', 7, 6)
  wheel('chamber', 1); assert.equal(t.mark, 0, 'the middle wheel is with the committee')
  to(sim, 'pumps', 14, 5); use(sim, 'pumps', 'pump'); until(sim, () => t.level > 1.97, 4); assert.ok(t.back === 0); to(sim, 'pumps', 8, 8)
  assert.equal(t.back, 0, 'there is time to spare'); until(sim, () => t.back === null && t.rests, 9); assert.equal(t.level, 0)
  use(sim, 'pumps', 'aye'); use(sim, 'pumps', 'chest'); assert.ok(d.boxes.find(b => b.n === 10)!.open)
  use(sim, 'pumps', 'pump'); until(sim, () => t.level > 1.97, 4); to(sim, 'pumps', 13, 8); until(sim, () => t.back === null && t.rests, 9)
  wheel('chamber', 2); to(sim, 'committee', 1, 5); wheel('committee', 1); assert.ok(t.green)
  to(sim, 'tea', 1, 4); use(sim, 'tea', 'plug'); until(sim, () => t.level < 0.03, 4); to(sim, 'tea', 9, 4); until(sim, () => t.back === null && t.rests, 9)
  assert.ok(!t.vote.open); use(sim, 'tea', 'aye'); assert.ok(t.vote.open)
  use(sim, 'tea', 'plug'); until(sim, () => t.level < 0.03, 4); to(sim, 'tea', 1, 4); until(sim, () => t.back === null && t.rests, 9)
  wheel('committee', 0); to(sim, 'committee', 3, 9)
  { const l = wayOf(d, 'clerks', 'committee'); for (const k of l.tiles) sim.area.blocked[k] = 0 }
  to(sim, 'whip', 5, 5)
  // The middle mark: the chest in the well, that of the jury, and somebody who isn't there.
  wheel('chamber', 1); use(sim, 'well', 'chest'); to(sim, 'jury', 7, 1); to(sim, 'ninth', 6, 5)
  to(sim, 'basin', 5, 7); assert.ok(go(sim, d.boss[0], d.boss[1] + 2.5))
})

test('whoever stands on a float when it goes is put on firm ground, and nobody is ever stuck in the water', () => {
  const sim = inside(), d = sim.area.deep!, t = tideOf(d), p = sim.player
  let seed = 5
  const r = () => (seed = (seed * 16807) % 2147483647) / 2147483647
  for (let n = 0; n < 60; n++) {
    const mark = Math.floor(r() * 3) as Mark, w = t.wheels.filter(o => o.mark === mark && !(o.desk && mark === 1 && !t.green)); w[Math.floor(r() * w.length)].turned = -9
    const wheel = w[Math.floor(r() * w.length)]; wheel.turned = -9; (wheel.site.act as (sim: Sim, s: Site) => void)(sim, wheel.site); until(sim, () => t.rests, 4)
    const all = t.floats.filter(f => f.mark === t.mark), f = all[Math.floor(r() * all.length)]
    Object.assign(p, { x: f.x0 + 0.5 + r() * (f.x1 - f.x0), y: f.y0 + 0.5 + r() * (f.y1 - f.y0), z: 0, vx: 0, vy: 0, safeX: f.x0 + 0.5, safeY: f.y0 + 0.5 })
    until(sim, () => false, 0.1)
    const then = (t.mark + 1 + Math.floor(r() * 2)) % 3, other = t.wheels.find(o => o.how === 'wheel' && !o.desk && o.mark === then)!; other.turned = -9; (other.site.act as (sim: Sim, s: Site) => void)(sim, other.site)
    until(sim, () => false, 3)
    const k = tileAt(sim.area, p.x, p.y)
    assert.ok(p.mood !== 'fallen' && !sim.area.blocked[k] && !sim.area.hurdle[k] && p.z === 0, `${n}: mood ${p.mood} at ${p.x}, ${p.y}`)
  }
})

test('it is remembered just as it was, in the middle of the water\u2019s rising too', () => {
  const one = make(), d = one.deep!, t = tideOf(d), kind = kindOf('spire'), twice = (e: Deep, area: Area) => { const other = make(); kind.load!(other.deep!, other, JSON.parse(JSON.stringify(kind.save!(e)))); assert.deepEqual(kind.save!(other.deep!), kind.save!(e)); assert.deepEqual(other.blocked, area.blocked); assert.deepEqual(other.hurdle, area.hurdle); assert.deepEqual(other.deep!.links.map(l => l.open), e.links.map(l => l.open)) }
  Object.assign(t, { mark: 1, level: 1, green: true }); settle(d, one); twice(d, one)
  Object.assign(t, { mark: 2, level: 0.7, back: 0, left: 3.2 }); t.ayes[1].up = true; settle(d, one); twice(d, one)
  const sim = inside(), door = tideOf(sim.area.deep!)
  use(sim, 'waiting', 'wheel', 2); until(sim, () => false, 0.4)
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.deepEqual(again.area.hurdle, sim.area.hurdle); assert.equal(tideOf(again.area.deep!).level, door.level)
})
