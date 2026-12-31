import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, LANDS, tileAt } from '../src/world/area.ts'
import { type Deep, type KeepKind, type Link, unlock } from '../src/world/dungeons/deep.ts'
import { crowd, kindOf, makeDeep, reveal, wayInto } from '../src/world/dungeons/index.ts'
import { shine, sunOf } from '../src/world/dungeons/keeps/citadel.ts'
import { KEEP_OF } from '../src/world/dungeons/keeps/index.ts'
import { lodgerOf, lordOf, postOf } from '../src/world/guardians/index.ts'
import { goInside, leave } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import type { Deeps } from '../src/world/systems/deep.ts'
import { DEPARTS, FALL, guardiansOf } from '../src/world/systems/guardians.ts'
import { until, worldSeven } from './field.ts'

// KEEP=spire tries only that one.
const KEEPS = LANDS.map(land => [KEEP_OF[land]!, land] as const).filter(([kind]) => !process.env.KEEP || kind === process.env.KEEP)
const make = (kind: KeepKind, land: number, seed = 1) => makeDeep({ kind, land, depth: 4, castle: false, keep: true, key: `hold/${land}` }, 'x', seed)
const keepOf = (sim: Sim, land: number) => sim.world.sites.find(s => s.kind === 'keep' && s.region === land)!
const within = (land: number): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, keepOf(sim, land)); until(sim, () => false, 0.5); return sim }
const at = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0 }); sim.stop() }
const use = (sim: Sim, s: { ex: number; ey: number; act?: unknown }) => { at(sim, s.ex, s.ey); (s.act as (sim: Sim, s: unknown) => void)(sim, s) }

/** Everything one can get to from a spot by sound floor, and through a door as long as it is open: what is shut is shut. */
function reach(area: Area, from = tileAt(area, area.start.x, area.start.y)): Set<number> {
  const all = new Set([from]), todo = [from]
  for (const k of todo) for (const o of [k - 1, k + 1, k - area.w, k + area.w]) if (!all.has(o) && o >= 0 && o < area.blocked.length && !area.blocked[o] && !area.hurdle[o]) { all.add(o); todo.push(o) }
  return all
}
const near = (area: Area, all: Set<number>, x: number, y: number) => [[0, 1], [1, 0], [-1, 0], [0, -1]].some(([u, v]) => all.has(tileAt(area, x + u, y + v)))
const shut = (area: Area, l: Link) => { for (const k of l.tiles) area.blocked[k] = 1 }
/** All of the kind's own tricks done: every door of its open, and no holes. What is still shut are gates, bolts and the trove. */
function solved(area: Area) {
  const d = area.deep!, own = new Set<Link>([...d.turnkeys.map(t => t.link!), ...d.keep!.bolts.map(b => b.link), d.keep!.trove])
  area.hurdle.fill(0)
  for (const l of d.links) if (!own.has(l)) for (const k of l.tiles) area.blocked[k] = 0
}

test('each keep is whole and large: all of it can be got to, with a fountain in the last room before its lord', () => {
  for (const [kind, land] of KEEPS) for (let seed = 1; seed < 6; seed++) {
    const area = make(kind, land, seed), d = area.deep!, keep = d.keep!, n = crowd({ kind, land, depth: 4, castle: false, key: '' }), boss = d.rooms.find(o => o.role === 'boss')!
    assert.ok(d.rooms.length >= 16, `${kind}: ${d.rooms.length} rooms`)
    assert.deepEqual([d.foes.length, d.wanderers.length, d.turnkeys.length], [n.stay, n.about, n.keys], kind)
    assert.ok(n.stay >= 6 && n.stay <= 9 && n.about >= 2 && n.about <= 4 && n.keys === 3, `${kind}: ${JSON.stringify(n)}`)
    // The only way to the lord is from the fountain, and nobody stands between.
    const last = d.links.filter(l => l.from === boss.id || l.to === boss.id)
    assert.equal(last.length, 1, kind)
    const before = d.rooms[last[0].from === boss.id ? last[0].to : last[0].from]
    assert.equal(before.role, 'fountain', kind)
    assert.equal(kindOf(kind).drawing!.rooms[before.name!].foes ?? 0, 0)
    for (const o of ['entry', 'boss', 'fountain', 'lodger', 'trove']) assert.equal(d.rooms.filter(r => r.role === o).length, 1, `${kind}: ${o}`)
    assert.ok(boss.x1 - boss.x0 >= 14 && boss.y1 - boss.y0 >= 10, `${kind}: a hall`)
    const boxes = d.boxes.map(b => b.n).sort((a, b) => a - b)
    assert.equal(new Set(boxes).size, boxes.length)
    for (const o of [0, 1, 2, 3, 4, 5, 6, 7, 8, 9]) assert.ok(boxes.includes(o), `${kind}: chest ${o}`)
    assert.ok(boxes.at(-1)! < 16)
    // Rooms and ways don't run into each other.
    d.rooms.forEach((a, i) => d.rooms.slice(i + 1).forEach(b => assert.ok(a.x1 + 1 < b.x0 || b.x1 + 1 < a.x0 || a.y1 + 1 < b.y0 || b.y1 + 1 < a.y0, `${kind}: ${a.name} and ${b.name}`)))
    for (const l of d.links) for (const o of d.rooms) if (o.id !== l.from && o.id !== l.to) assert.ok(l.x1 + 1 < o.x0 || l.x0 - 1 > o.x1 || l.y1 + 1 < o.y0 || l.y0 - 1 > o.y1, `${kind}: a way through ${o.name}`)
    solved(area); reveal(area)
    for (const l of d.links) for (const k of l.tiles) area.blocked[k] = 0
    const all = reach(area)
    for (const s of area.sites) assert.ok(near(area, all, s.x, s.y) || all.has(tileAt(area, s.ex, s.ey)), `${kind}: no way to ${s.name}`)
    for (const [x, y] of [...d.foes, ...d.wanderers, ...d.turnkeys.map(t => [t.x, t.y]), [keep.lodger.x, keep.lodger.y]]) assert.ok(all.has(tileAt(area, x, y)), `${kind}: nobody can get to whoever is at ${x}, ${y}`)
    for (const k of all) assert.ok(d.rock[k] !== 1 || k === d.secret.k || (k % area.w >= d.secret.x0 && k % area.w <= d.secret.x1), `${kind}: a hole in the wall`)
  }
})

test('nobody gets to the lord but by all three turnkeys, each of whom can be got to in time, and nobody needs the lodger for it', () => {
  for (const [kind, land] of KEEPS) {
    const area = make(kind, land), d = area.deep!, to = (all: Set<number>, p: readonly [number, number]) => all.has(tileAt(area, p[0], p[1] + 3))
    solved(area)
    // The lodger's room is shut up altogether: the way to the lord doesn't go through it.
    const lodging = d.links.filter(l => [l.from, l.to].includes(d.keep!.lodger.room))
    for (const l of lodging) shut(area, l)
    const left = [...d.turnkeys]
    while (left.length) {
      const all = reach(area)
      assert.ok(!to(all, d.boss), `${kind}: a way round gate ${left.map(t => t.n)}`)
      const next = left.findIndex(t => near(area, all, t.x, t.y) || all.has(tileAt(area, t.x, t.y)))
      assert.ok(next >= 0, `${kind}: no way to any of the turnkeys ${left.map(t => t.n)}`)
      unlock(area, left.splice(next, 1)[0])
    }
    assert.ok(to(reach(area), d.boss), `${kind}: no way to the lord`)
    // Each gate matters: with the other two open, the third still keeps one from the lord.
    for (const n of [0, 1, 2]) {
      const again = make(kind, land), e = again.deep!
      solved(again)
      for (const t of e.turnkeys) if (t.n !== n) unlock(again, t)
      // A bolt is drawn from one side only.
      for (let i = 0; i < e.keep!.bolts.length; i++) { const all = reach(again); for (const b of e.keep!.bolts) if (all.has(tileAt(again, e.rooms[b.link.to].x, e.rooms[b.link.to].y + 2))) for (const k of b.link.tiles) again.blocked[k] = 0 }
      assert.ok(!reach(again).has(tileAt(again, e.boss[0], e.boss[1] + 3)), `${kind}: gate ${n} can be passed by`)
    }
  }
})

test('the ways of the citadel can all be opened by light, one after another, and no turn of a mirror spoils that', () => {
  const area = make('citadel', 0), d = area.deep!, t = sunOf(d)
  let open = 0
  for (let round = 0; round < 12; round++) {
    const all = reach(area)
    for (const k of d.turnkeys) if (!k.link!.open && near(area, all, k.x, k.y)) unlock(area, k)
    const mine = t.mirrors.filter(m => near(area, all, m.site.x, m.site.y))
    assert.ok(mine.length <= 24)
    // Those of one room at a time, with each way the light can come in.
    for (const [dx, dy] of [[-1, 0], [0, -1], [1, 0]]) {
      t.great.dx = dx; t.great.dy = dy
      // Follows the light, trying both ways for each mirror as it comes to it.
      const tried = new Map<object, 0 | 1>(), go = (left: number) => {
        for (const l of shine(d, area)) { l.open = true; for (const k of l.tiles) area.blocked[k] = 0; open++ }
        const hit = mine.find(m => !tried.has(m) && t.rays.some(q => Math.hypot(q.x1 - m.site.x, q.y1 - m.site.y) < 0.1))
        if (!hit || !left) return
        for (const lean of [0, 1] as const) { hit.lean = lean; tried.set(hit, lean); go(left - 1); tried.delete(hit) }
      }
      go(14)
    }
  }
  assert.deepEqual(t.doors.filter(o => !o.link.open).map(o => d.rooms[o.link.to].name), [])
  assert.equal(open, t.doors.length)
})

/** Whoever is at a post is met and dueled. */
const fight = (sim: Sim, post: string, won: boolean) => {
  const a = sim.actors.find(o => o.post === post)!
  assert.ok(a, post)
  at(sim, a.x, a.y + 2.6); sim.encounter = { foe: a, how: 'challenge', left: 1, dueling: true }; sim.dismiss(won); until(sim, () => false, 0.1)
}
const boxes = (d: Deep) => d.boxes.filter(b => b.open).map(b => b.n)

test('a keep is done in one go or not at all: only chests stay open, and the lodger gone', () => {
  for (const [, land] of KEEPS) {
    const sim = within(land), d = sim.area.deep!, [t] = d.turnkeys, lodger = postOf(lodgerOf(land))
    assert.equal(wayInto(sim, keepOf(sim, land))!.key, d.key)
    assert.ok(sim.actors.some(a => a.post === d.end) && sim.actors.some(a => a.post === lodger))
    fight(sim, t.post, true)
    assert.ok(t.link!.open)
    use(sim, d.boxes.find(b => b.n === 4)!.site); use(sim, d.boxes.find(b => b.n === 0)!.site)
    use(sim, d.boxes.find(b => b.n === 7)!.site); use(sim, d.boxes.find(b => b.n === 3)!.site)
    assert.deepEqual(boxes(d).sort(), [0, 4])
    d.fountain.drunk = true
    fight(sim, d.key + '/0', false)
    assert.equal(sim.area.kind, 'world')
    assert.ok(!sim.beaten.has(t.post))
    // Taken up again from what was kept, it is just the same.
    const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
    for (const s of [sim, again]) {
      goInside(s, keepOf(s, land))
      const e = s.area.deep!
      assert.ok(!e.turnkeys[0].link!.open && !e.fountain.drunk)
      assert.deepEqual(boxes(e).sort(), [0, 4])
      assert.ok(s.actors.some(a => a.post === `${e.key}/0`) && s.actors.some(a => a.post === t.post))
      leave(s)
    }
    // The lodger is beaten for good, and what is theirs is to be had, though the way to the lord isn't done.
    goInside(sim, keepOf(sim, land))
    const f = sim.area.deep!
    fight(sim, lodger, true); until(sim, () => !guardiansOf(sim).fall, DEPARTS.over + 1)
    assert.ok(!sim.scene && !sim.actors.some(a => a.post === lodger) && f.keep!.trove.open, 'the lodger is gone')
    use(sim, f.boxes.find(b => b.n === 7)!.site)
    assert.ok(boxes(f).includes(7))
    leave(sim)
    goInside(sim, keepOf(sim, land))
    until(sim, () => false, 0.4)
    const g = sim.area.deep!
    assert.ok(!sim.actors.some(a => a.post === lodger) && g.keep!.trove.open && boxes(g).includes(7) && !boxes(g).includes(8))
  }
})

test('to lose to the lord is to be put out, and to beat them empties the keep for good', () => {
  for (const [, land] of KEEPS) {
    const sim = within(land), lord = postOf(lordOf(land)), lodger = postOf(lodgerOf(land)), door = keepOf(sim, land)
    fight(sim, lord, false)
    assert.equal(sim.area.kind, 'world')
    goInside(sim, door)
    const d = sim.area.deep!
    fight(sim, lord, true); until(sim, () => !guardiansOf(sim).fall, FALL.over + 1)
    until(sim, () => false, 0.3)
    assert.deepEqual(sim.actors.map(a => a.post).sort(), [lord, lodger].sort())
    assert.ok(d.turnkeys.every(t => t.link!.open))
    use(sim, d.boxes.find(b => b.n === 3)!.site); assert.ok(boxes(d).includes(3))
    leave(sim); goInside(sim, door)
    assert.deepEqual(sim.actors.map(a => a.post).sort(), [lord, lodger].sort())
    // The lodger can still be tried, and losing to them undoes nothing.
    fight(sim, lodger, false)
    assert.equal(sim.area.kind, 'world')
    goInside(sim, door)
    assert.ok(sim.area.deep!.turnkeys.every(t => t.link!.open) && !sim.actors.some(a => a.post?.startsWith('hold/')))
  }
})

test('a duel with a lord that was won with the page closed is won, and one that was lost is lost', () => {
  for (const how of ['won', 'lost'] as const) {
    const sim = within(2), lord = postOf(lordOf(2)), a = sim.actors.find(o => o.post === lord)!
    at(sim, a.x, a.y + 2.6); sim.encounter = { foe: a, how: 'challenge', left: 1, dueling: true }
    const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
    assert.ok(again.wants.some(w => w.kind === 'ask' && w.ask === 'deep-resumed') || again.area.deep)
    again.system<Deeps>('deep').resumed(again, how)
    until(again, () => !!guardiansOf(again).fall || again.area.kind === 'world', 2)
    assert.equal(again.beaten.has(lord), how === 'won')
    assert.equal(again.area.kind === 'world', how === 'lost')
  }
})
