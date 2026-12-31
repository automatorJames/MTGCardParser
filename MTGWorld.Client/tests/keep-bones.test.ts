import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Black, Hurdle, type Site, tileAt } from '../src/world/area.ts'
import { type Deep, type Link, within } from '../src/world/dungeons/deep.ts'
import { kindOf, makeDeep } from '../src/world/dungeons/index.ts'
import { blowing, courtOf, type Flame, inDraft, LASTS, settle } from '../src/world/dungeons/keeps/bones.ts'
import { named } from '../src/world/dungeons/keeps/drawing.ts'
import { goInside } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'

const make = () => makeDeep({ kind: 'bones', land: Black, depth: 4, castle: false, keep: true, key: 'hold/2' }, 'x', 1)
const DIRS = [[1, 0], [-1, 0], [0, 1], [0, -1]] as const
/** The keep as somebody finds it who has come in, with nobody else about. */
const inside = (): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, sim.world.sites.find(s => s.kind === 'keep' && s.region === Black)!); sim.actors.length = 0; until(sim, () => false, 0.5); return sim }

/** Where one gets in one go from a tile: a step, or a jump over no more than so many tiles of nothing. all is for whoever carries a cold flame, for whom every bone holds. */
function* next(area: Area, k: number, all: boolean, leap = 2): Generator<number> {
  const { bones } = courtOf(area.deep!), sound = (o: number) => area.blocked[o] === 0 && (!area.hurdle[o] || (all && bones.has(o)))
  for (const [u, v] of DIRS) {
    const by = v * area.w + u
    if (sound(k + by)) { yield k + by; continue }
    for (let n = 1; n <= leap && area.hurdle[k + by * n] === Hurdle.Pit && !area.blocked[k + by * n]; n++) if (sound(k + by * (n + 1))) { yield k + by * (n + 1); break }
  }
}
/** Which tiles hang together, by a number each. */
function parts(area: Area, all: boolean, leap: number): Int32Array {
  const of = new Int32Array(area.blocked.length).fill(-1), { bones } = courtOf(area.deep!)
  let n = 0
  for (let k = 0; k < of.length; k++) {
    if (of[k] >= 0 || area.blocked[k] || (area.hurdle[k] && !(all && bones.has(k)))) continue
    const todo = [k]; of[k] = n
    for (const o of todo) for (const q of next(area, o, all, leap)) if (of[q] < 0) { of[q] = n; todo.push(q) }
    n++
  }
  return of
}

for (const leap of [2, 3]) test(`whatever anybody does with the flames, everything needed can still be done, and there is a way out, for whoever jumps ${leap} tiles`, () => {
  const area = make(), d = area.deep!, t = courtOf(d), { w } = area, bowls = t.fires.filter(f => !f.brazier && !f.jaw), FLAMES: (Flame | null)[] = [null, 'cold', 'warm']
  // Doors that are opened for good: gates, jaws, bolts. They stay shut while it is looked which floors hang together.
  const doors: { link: Link; bolt: boolean }[] = [...d.turnkeys.map(k => ({ link: k.link!, bolt: false })), ...t.fires.filter(f => f.jaw).map(f => ({ link: f.jaw!, bolt: false })), ...d.keep!.bolts.map(b => ({ link: b.link, bolt: true }))]
  // By how the bowls burn that stand by themselves: what hangs together as it is, and what does for whoever carries a cold flame.
  const rides = t.footmen.map(f => { const y = Math.floor(f.y), ends = [y * w + Math.floor(f.x0) - 1, y * w + Math.floor(f.x1) + 1]; for (const [i, k] of ends.entries()) { assert.ok(!area.blocked[k] && !area.hurdle[k] && !t.bones.has(k), 'firm floor at either end'); assert.ok(t.bones.has(k + (i ? -1 : 1)), 'and bones right beside it') } return ends })
  for (const f of t.footmen) f.y = -99
  const maps = Array.from({ length: 3 ** bowls.length }, (_, n) => { bowls.forEach((b, i) => { b.flame = FLAMES[Math.floor(n / 3 ** i) % 3] }); settle(d, area); const firm = parts(area, false, leap), all = parts(area, true, leap), of = new Map<number, Set<number>>(); for (const k of firm.keys()) if (firm[k] >= 0 && !t.bones.has(k)) { let s = of.get(all[k]); if (!s) of.set(all[k], (s = new Set())); s.add(firm[k]) } const one = new Map<number, number>(); for (const k of firm.keys()) if (firm[k] >= 0 && !one.has(firm[k]) && !t.bones.has(k)) one.set(firm[k], k); return { firm, all, of, one } })
  const beside = (s: Site) => DIRS.map(([u, v]) => tileAt(area, s.x + u, s.y + v))
  const before = (l: Link, room: number) => { const o = d.rooms[room], back = l.ns ? (o.y < l.y ? -w : w) : o.x < l.x ? -1 : 1; return tileAt(area, l.x, l.y) + back }
  interface State { bowls: number; torch: number; tile: number; doors: number }
  const region = (s: State) => (s.torch === 1 ? maps[s.bowls].all : maps[s.bowls].firm)[s.tile]
  const key = (s: State) => `${s.bowls} ${s.torch} ${region(s)} ${s.doors}`
  const first: State = { bowls: 0, torch: 0, tile: tileAt(area, area.start.x, area.start.y), doors: 0 }, all = new Map([[key(first), first]]), from = new Map<string, Set<string>>(), todo = [first], chests = new Set<number>()
  let lodger = false
  for (const s of todo) {
    const map = maps[s.bowls], of = s.torch === 1 ? map.all : map.firm, mine = of[s.tile], here = (k: number) => of[k] === mine, me = key(s)
    const to = (o: Partial<State>) => { const n = { ...s, ...o }; if (region(n) < 0) return; const k = key(n); if (!all.has(k)) { all.set(k, n); todo.push(n) } if (!from.has(k)) from.set(k, new Set()); from.get(k)!.add(me) }
    // It goes out, wherever one is, and one climbs out on any firm ground one may have come by.
    if (s.torch === 2) to({ torch: 0 }); if (s.torch === 1) for (const p of map.of.get(mine) ?? []) to({ torch: 0, tile: map.one.get(p)! })
    for (const f of t.fires) for (const k of beside(f.site)) if (here(k)) {
      const jaw = f.jaw ? doors.findIndex(o => o.link === f.jaw) : -1, i = bowls.indexOf(f), burns = f.brazier ? FLAMES.indexOf(f.flame) : jaw >= 0 ? (s.doors & (1 << jaw) ? 2 : 0) : Math.floor(s.bowls / 3 ** i) % 3
      if (burns) to({ torch: burns, tile: k })
      if (!s.torch || f.brazier) continue
      if (jaw >= 0) { if (s.torch === 2) to({ doors: s.doors | (1 << jaw), tile: k }) }
      else { const n = s.bowls + (s.torch - burns) * 3 ** i; if (maps[n].firm[k] >= 0) to({ bowls: n, tile: k }) }
    }
    // He stops on the first of the bones; whoever goes with him comes from the floor beside it and gets off on the floor at the other end.
    for (const [a, b] of rides) { if (here(a)) to({ tile: b }); if (here(b)) to({ tile: a }) }
    d.turnkeys.forEach((k, i) => { if (here(tileAt(area, k.x, k.y))) to({ doors: s.doors | (1 << i), torch: 0 }) })
    doors.forEach(({ link: l, bolt }, i) => {
      const [a, b] = [before(l, l.from), before(l, l.to)]
      if (bolt && here(b)) to({ doors: s.doors | (1 << i) })
      if (s.doors & (1 << i)) { if (here(a)) to({ tile: b }); if (here(b)) to({ tile: a }) }
    })
    for (const b of d.boxes) if (beside(b.site).some(here)) chests.add(b.n)
    lodger ||= here(tileAt(area, d.keep!.lodger.x, d.keep!.lodger.y))
  }
  const back = (ends: State[]) => { const seen = new Set(ends.map(key)), list = [...seen]; for (const k of list) for (const o of from.get(k) ?? []) if (!seen.has(o)) { seen.add(o); list.push(o) } return seen }
  const boss = d.rooms.find(o => o.role === 'boss')!, lord = tileAt(area, boss.x, boss.y + 3), states = [...all.values()], at = (s: State, k: number) => (s.torch === 1 ? maps[s.bowls].all : maps[s.bowls].firm)[k] === region(s), won = back(states.filter(s => at(s, lord))), out = back(states.filter(s => at(s, first.tile)))
  const say = (s: State) => `${JSON.stringify(s)} in ${d.rooms.find(o => within(o, (s.tile % w) + 0.5, Math.floor(s.tile / w) + 0.5))?.name}`
  assert.ok(states.length > 100, `${states.length} states`)
  assert.deepEqual(states.filter(s => !won.has(key(s))).slice(0, 3).map(say), [], 'no way on')
  assert.deepEqual(states.filter(s => !out.has(key(s))).slice(0, 3).map(say), [], 'no way out')
  assert.ok(lodger, 'the lodger can be found')
  for (const b of d.boxes) if (b.n !== 2 && !(b.n >= 7 && b.n < 10)) assert.ok(chests.has(b.n), `chest ${b.n}`)
})

test('nothing stands in a doorway, and without a flame no bridge can be crossed', () => {
  const area = make(), d = area.deep!, t = courtOf(d)
  for (const l of d.links) for (const o of [d.rooms[l.from], d.rooms[l.to]]) for (const s of [-1, 0, 1]) {
    const [x, y] = l.ns ? [Math.floor(l.x) + s, o.y < l.y ? o.y1 : o.y0] : [o.x < l.x ? o.x1 : o.x0, Math.floor(l.y) + s], k = y * area.w + x
    assert.ok(!area.blocked[k] && !area.hurdle[k], `${o.name} at the way to ${d.rooms[l.from === o.id ? l.to : l.from].name}`)
  }
  // Even with a footman at its end, what is missing of a bridge is too much for any jump.
  for (const end of [0, 1]) {
    for (const f of t.footmen) f.x = end ? f.x1 : f.x0
    settle(d, area)
    const rows = new Map<number, number>()
    for (const [k, holds] of t.bones) { const o = d.rooms.find(q => within(q, (k % area.w) + 0.5, Math.floor(k / area.w) + 0.5))!, row = o.id * 1000 + Math.floor(k / area.w); rows.set(row, (rows.get(row) ?? 0) + (holds ? 0 : 1)) }
    for (const [row, n] of rows) assert.ok(n >= 5, `${d.rooms[Math.floor(row / 1000)].name}: ${n} tiles`)
  }
  assert.equal(LASTS, 18, 'as the notices and the notes say')
})

/** Walks and jumps as somebody would who sees where to, and waits before a draft until it has stopped. all: with a cold flame, over whatever is bones. */
function go(sim: Sim, x: number, y: number, all = false, seconds = 40): boolean {
  const p = sim.player, { area } = sim, t = courtOf(area.deep!), goal = tileAt(area, x, y), from = tileAt(area, p.x, p.y), came = new Map([[from, from]]), todo = [from]
  for (const k of todo) { if (k === goal) break; for (const o of next(area, k, all)) if (!came.has(o)) { came.set(o, k); todo.push(o) } }
  if (!came.has(goal)) return false
  const way: number[] = []
  for (let k = goal; k !== from; k = came.get(k)!) way.unshift(k)
  let last = from
  for (const k of way) {
    const u = (k % area.w) + 0.5, v = Math.floor(k / area.w) + 0.5, far = Math.abs((k % area.w) - (last % area.w)) + Math.abs(Math.floor(k / area.w) - Math.floor(last / area.w)) > 1
    const draft = t.drafts.find(o => inDraft(o, u, v) && !inDraft(o, p.x, p.y))
    if (draft && t.torch) { until(sim, () => blowing(t, draft) > 0, 5); until(sim, () => blowing(t, draft) === 0, 3) }
    for (; seconds > 0 && Math.hypot(u - p.x, v - p.y) > 0.12; seconds -= DT) {
      const dx = u - p.x, dy = v - p.y, n = Math.hypot(dx, dy)
      if (p.mood === 'fallen') return false
      if (far && sim.grounded(p) && area.hurdle[tileAt(area, p.x + (dx / n) * 0.45, p.y + (dy / n) * 0.45)]) sim.jump()
      const hard = Math.min(1, n * 3 + 0.1)
      sim.step(DT, { x: (dx / n) * hard, y: (dy / n) * hard })
    }
    last = k
  }
  until(sim, () => sim.grounded(p), 1)
  return tileAt(area, p.x, p.y) === goal
}
const to = (sim: Sim, room: string, i: number, j: number, all = false) => { const o = named(sim.area.deep!, room); assert.ok(go(sim, o.x0 + i + 0.5, o.y0 + j + 0.5, all), `to ${room} ${i}, ${j}`) }
/** Goes up to something with a flame, or for one, and uses it. */
function use(sim: Sim, room: string, i: number, j: number, all = false) {
  const o = named(sim.area.deep!, room), s = sim.area.sites.find(q => q.x === o.x0 + i + 0.5 && q.y === o.y0 + j + 0.5)!
  for (const [u, v] of DIRS) if (go(sim, s.x + u, s.y + v, all)) { until(sim, () => false, 0.5); s.act!(sim, s); return }
  assert.fail(`no way to ${s.name} in ${room}`)
}
/** Waits for the footman and walks beside him. */
function beside(sim: Sim, room: string) {
  const t = courtOf(sim.area.deep!), f = t.footmen.find(q => q.room === named(sim.area.deep!, room).id)!, p = sim.player, west = p.x < (f.x0 + f.x1) / 2
  until(sim, () => f.x === (west ? f.x0 : f.x1), 14); assert.equal(f.x, west ? f.x0 : f.x1, 'he comes over')
  for (let s = 0; s < 20 && !(f.x === (west ? f.x1 : f.x0) && Math.abs(p.x - f.x) < 1); s += DT) { const dx = f.x - p.x, dy = f.y + 1 - p.y, n = Math.max(0.001, Math.hypot(dx, dy)), hard = Math.min(1, n * 1.5); sim.step(DT, { x: (dx / n) * hard, y: (dy / n) * hard }); assert.notEqual(p.mood, 'fallen', `beside the footman at ${p.x}`) }
  assert.equal(f.x, west ? f.x1 : f.x0)
}
const torch = (sim: Sim) => courtOf(sim.area.deep!).torch?.flame ?? null
const opens = (sim: Sim, l: Link) => { l.open = true; for (const k of l.tiles) sim.area.blocked[k] = 0 }

test('the whole of it can be walked: every door of teeth, every bridge, both footmen, and to the lord', () => {
  const sim = inside(), d = sim.area.deep!, t = courtOf(d)
  use(sim, 'vestibule', 4, 0); assert.equal(torch(sim), null)
  use(sim, 'vestibule', 2, 6); assert.equal(torch(sim), 'warm'); use(sim, 'vestibule', 4, 0)
  to(sim, 'banquet', 7, 8)
  // West: a bridge that is there for a cold flame alone, there and back.
  assert.ok(!go(sim, named(d, 'ward').x, named(d, 'ward').y)); use(sim, 'crossing', 12, 3); to(sim, 'crossing', 1, 5, true); to(sim, 'ward', 5, 5); to(sim, 'cards', 6, 5)
  use(sim, 'crossing', 0, 3); to(sim, 'crossing', 11, 5, true)
  // East: a draft, a jump and another draft with a warm one.
  use(sim, 'banquet', 3, 0); to(sim, 'drafts', 1, 5); assert.equal(torch(sim), 'warm'); use(sim, 'drafts', 14, 3); to(sim, 'kitchen', 5, 6)
  // And a bridge with a draft across it, to a chest.
  use(sim, 'wardrobe', 2, 8); to(sim, 'wardrobe', 12, 4, true); use(sim, 'wardrobe', 13, 4); assert.ok(d.boxes.find(b => b.n === 1)!.open); use(sim, 'wardrobe', 14, 0); to(sim, 'wardrobe', 3, 4, true)
  for (const n of [0, 1]) opens(sim, d.turnkeys[n].link!)
  // Beside the footman with a warm flame, to somebody who lodges there.
  use(sim, 'court', 3, 0); to(sim, 'portraits', 1, 6); beside(sim, 'portraits'); assert.equal(torch(sim), 'warm'); use(sim, 'portraits', 14, 3); to(sim, 'surgery', 6, 7)
  to(sim, 'portraits', 13, 6); beside(sim, 'portraits')
  // Two bowls with a cold flame, and over what they hold with a warm one.
  use(sim, 'court', 11, 0); use(sim, 'bedroom', 11, 3); use(sim, 'bedroom', 3, 3, true); to(sim, 'court', 7, 5, true)
  use(sim, 'court', 3, 0); assert.equal(torch(sim), 'warm'); use(sim, 'bedroom', 0, 3); to(sim, 'closet', 4, 3); use(sim, 'closet', 2, 3)
  to(sim, 'chapel', 7, 6); use(sim, 'chapel', 2, 0); to(sim, 'ossuary', 12, 7); beside(sim, 'ossuary'); assert.equal(torch(sim), 'warm', 'he waits for the draft'); use(sim, 'ossuary', 0, 4); to(sim, 'vault', 5, 5)
  to(sim, 'ossuary', 1, 7); beside(sim, 'ossuary')
  to(sim, 'study', 13, 5); opens(sim, d.turnkeys[2].link!); to(sim, 'basin', 5, 7); assert.ok(go(sim, d.boss[0], d.boss[1] + 2.5))
  assert.ok(t.fires.filter(f => f.jaw).every(f => f.jaw!.open))
})

test('a flame that goes out over a hole lets one down, and one climbs out on firm ground; it burns 18 seconds, and no draft leaves it alight', () => {
  const sim = inside(), d = sim.area.deep!, t = courtOf(d), p = sim.player, o = named(d, 'crossing'), put = (x: number, y: number) => { Object.assign(p, { x, y, z: 0, vx: 0, vy: 0, safeX: x, safeY: y }); sim.stop() }
  put(o.x0 + 11.5, o.y0 + 5.5); until(sim, () => false, 0.1); use(sim, 'crossing', 12, 3); to(sim, 'crossing', 6, 5, true); assert.ok(t.torch)
  t.torch!.left = 0.05; until(sim, () => p.mood === 'fallen', 2); assert.equal(p.mood, 'fallen'); until(sim, () => p.mood !== 'fallen', 2)
  assert.ok(p.x > o.x0 + 9.5 && !t.torch, 'back where one came from')
  put(o.x0 + 11.5, o.y0 + 5.5); use(sim, 'crossing', 12, 3); let n = 0; for (; t.torch && n < 40; n += DT) sim.step(DT, { x: 0, y: 0 }); assert.ok(Math.abs(n - LASTS) < 0.2, `${n} seconds`)
  const w = named(d, 'drafts'); use(sim, 'banquet', 3, 0); put(w.x0 + 4, w.y0 + 5.5); assert.ok(t.torch); until(sim, () => !t.torch, 5); assert.equal(t.torch, null)
  // Neither does a duel.
  use(sim, 'banquet', 3, 0); assert.ok(t.torch); sim.shield = 3; until(sim, () => false, 0.1); assert.equal(t.torch, null)
})

test('it is remembered just as it was, on a bridge too', () => {
  const sim = inside(), d = sim.area.deep!, t = courtOf(d), kind = kindOf('bones')
  use(sim, 'vestibule', 2, 6); use(sim, 'vestibule', 4, 0); use(sim, 'crossing', 12, 3); to(sim, 'crossing', 6, 5, true)
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }), e = again.area.deep!
  assert.deepEqual(again.area.hurdle, sim.area.hurdle); assert.deepEqual(kind.save!(e), kind.save!(d)); assert.equal(courtOf(e).torch?.flame, 'cold'); assert.deepEqual(courtOf(e).fires.map(f => f.jaw?.open), t.fires.map(f => f.jaw?.open))
  until(again, () => false, 0.5); assert.notEqual(again.player.mood, 'fallen')
  // With the King beaten every bridge holds and nothing blows.
  sim.beaten.add(d.end); until(sim, () => false, 0.5); assert.ok([...t.bones.values()].every(Boolean) && t.drafts.every(o => blowing(t, o) === 0) && t.fires.every(f => !f.jaw || f.jaw.open))
})
