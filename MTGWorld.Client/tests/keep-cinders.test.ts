import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Red, tileAt } from '../src/world/area.ts'
import { type Deep, freeLink, roomAt, shutLink } from '../src/world/dungeons/deep.ts'
import { makeDeep } from '../src/world/dungeons/index.ts'
import { crossable, crustOf, holdOf, type Lava, MELTS, running, trayAt, TRAYS, WAYS } from '../src/world/dungeons/keeps/cinders.ts'
import { named, spot } from '../src/world/dungeons/keeps/drawing.ts'
import { goInside, leave } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { DT, until, worldSeven } from './field.ts'

const make = (): Area => makeDeep({ kind: 'cinders', land: Red, depth: 4, castle: false, keep: true, key: `hold/${Red}` }, 'x', 1)
const inHold = (): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, sim.world.sites.find(s => s.kind === 'keep' && s.region === Red)!); sim.actors.length = 0; until(sim, () => false, 0.3); return sim }
const at = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0, vz: 0 }); sim.stop() }

/** What can be done about the place, apart from where one is: the wheels, the damper, and which doors are open, by letters. */
interface State { a: number; b: number; c: number; damper: boolean; open: string }
/** Everything that can be got to by floor, by crusts that hold now and then, and by trays. */
function reach(area: Area, from: number): Set<number> {
  const t = holdOf(area.deep!), all = new Set([from])
  for (const k of all) for (const o of [k - 1, k + 1, k - area.w, k + area.w]) { const l = t.at.get(o); if (o >= 0 && o < area.blocked.length && !area.blocked[o] && (!l || crossable(t, l))) all.add(o) }
  return all
}
const near = (area: Area, all: Set<number>, x: number, y: number) => [[0, 1], [1, 0], [-1, 0], [0, -1]].some(([u, v]) => all.has(tileAt(area, x + u, y + v)))
/** Sets everything as it is in a state, once the lava has got to where it is sent. */
function set(d: Deep, area: Area, s: State) {
  const t = holdOf(d), open = new Set(s.open)
  Object.assign(t, { a: s.a, b: s.b, c: s.c, damper: s.damper })
  const on = running(t)
  t.doors.forEach((o, i) => { const up = o.steam ? on[o.stream] : on[o.stream] || open.has(`${i}`); if (up) { freeLink(area, o.link); if (!o.steam) open.add(`${i}`) } else shutLink(area, o.link) })
  d.turnkeys.forEach(k => { if (open.has('xyz'[k.n])) freeLink(area, k.link!); else shutLink(area, k.link!) })
  d.keep!.bolts.forEach((b, i) => { if (open.has('uvw'[i])) freeLink(area, b.link); else shutLink(area, b.link) })
  return { ...s, open: [...open].sort().join('') }
}

test('whatever is done in the hold, in whatever order, one can always get to the lord, to the lodger, to every chest and out again', () => {
  const area = make(), d = area.deep!, t = holdOf(d), way = tileAt(area, area.start.x, area.start.y), corner = (all: Set<number>) => Math.min(...all)
  freeLink(area, d.keep!.trove)
  // Each state by what is done and by which part of the place one is in, and what leads on from it.
  const known = new Map<string, { s: State; at: number; to: string[]; all: Set<number> }>(), key = (s: State, all: Set<number>) => `${s.a}${s.b}${s.c}${+s.damper}${s.open}@${corner(all)}`
  const add = (s: State, from: number) => { const now = set(d, area, s), all = reach(area, from), k = key(now, all); if (!known.has(k)) known.set(k, { s: now, at: from, to: [], all }); return k }
  const first = add({ a: t.a, b: t.b, c: t.c, damper: false, open: '' }, way)
  for (const [, o] of known) {
    const { s, all, at: from } = o, by = (site: { x: number; y: number }) => near(area, all, site.x, site.y), then = (next: Partial<State>, site: { ex: number; ey: number }) => { const k = tileAt(area, site.ex, site.ey); o.to.push(add({ ...s, ...next }, all.has(k) ? k : from)) }
    for (const w of t.wheels) if (by(w.site)) then({ [w.which]: (s[w.which] + 1) % WAYS[w.which].length }, w.site)
    if (!s.damper && by(t.lever)) then({ damper: true }, t.lever)
    for (const k of d.turnkeys) if (!s.open.includes('xyz'[k.n]) && by(k)) then({ open: s.open + 'xyz'[k.n] }, { ex: k.x, ey: k.y })
    d.keep!.bolts.forEach((b, i) => { const far = d.rooms[b.link.to]; if (!s.open.includes('uvw'[i]) && all.has(tileAt(area, b.site.ex, b.site.ey)) && roomAt(d, b.link.x, b.link.y) === undefined && [...all].some(k => k === tileAt(area, far.x, far.y1 - 0.5) || k === tileAt(area, far.x, far.y0 + 0.5))) then({ open: s.open + 'uvw'[i] }, b.site) })
  }
  assert.ok(known.size > 100, `${known.size} states`)
  // From each, by what leads on from it, all of these can still be had.
  const wanted: [string, (all: Set<number>) => boolean][] = [
    ['the way out', all => all.has(way)], ['the lord', all => all.has(tileAt(area, d.boss[0], d.boss[1] + 3))], ['the lodger', all => all.has(tileAt(area, d.keep!.lodger.x, d.keep!.lodger.y))],
    ...d.boxes.filter(b => b.n !== 2).map(b => [`chest ${b.n}`, (all: Set<number>) => near(area, all, b.site.x, b.site.y)] as [string, (all: Set<number>) => boolean]),
  ]
  const back = new Map<string, string[]>()
  for (const [k, o] of known) for (const n of o.to) back.set(n, [...back.get(n) ?? [], k])
  for (const [what, has] of wanted) {
    const can = new Set([...known].filter(([, o]) => has(o.all)).map(([k]) => k))
    for (const k of can) for (const n of back.get(k) ?? []) can.add(n)
    const stuck = [...known.keys()].filter(k => !can.has(k))
    assert.deepEqual(stuck, [], `${what} is out of reach`)
  }
  // Nothing of it lies open to begin with but the first rooms.
  assert.deepEqual([...new Set([...known.get(first)!.all].map(k => roomAt(d, k % area.w, Math.floor(k / area.w))?.name))].filter(Boolean).sort(), ['cloak', 'morning', 'scullery', 'step'])
})

/** Walks from one spot to another as soon as all of the lava between them has just got its crust, and says where that ended. */
function dash(sim: Sim, from: [number, number], to: [number, number]) {
  const d = sim.area.deep!, t = holdOf(d), far = Math.hypot(to[0] - from[0], to[1] - from[1]), on: Lava[] = []
  for (let s = 0; s <= far; s += 0.2) { const l = t.at.get(tileAt(sim.area, from[0] + ((to[0] - from[0]) * s) / far, from[1] + ((to[1] - from[1]) * s) / far)); if (l && !on.includes(l)) on.push(l) }
  at(sim, ...from)
  assert.ok(on.length >= 3, 'there is lava between')
  const ready = () => { let s = 0.4 / 4; return on.every(l => { s += 1 / 4.2; return ['hard', 'going'].includes(crustOf(t, l, sim.time + s)) }) }
  assert.ok(until(sim, ready, 14) < 14, `no moment to cross ${on[0].melt} at ${roomAt(d, ...from)?.name}`)
  until(sim, () => Math.hypot(sim.player.x - to[0], sim.player.y - to[1]) < 0.3 || !!sim.blown, 5, () => ({ x: (to[0] - from[0]) / far, y: (to[1] - from[1]) / far }))
  assert.ok(!sim.blown, `singed on ${on[0].melt} at ${roomAt(d, ...from)?.name}`)
  assert.ok(Math.hypot(sim.player.x - to[0], sim.player.y - to[1]) < 0.4)
}

test('every crust can be crossed at a walk, both ways, and the longest ones by way of the bellows', () => {
  const sim = inHold(), d = sim.area.deep!, t = holdOf(d), go = (room: string, u: number, v: number, x: number, y: number) => { dash(sim, spot(d, room, u, v), spot(d, room, x, y)); dash(sim, spot(d, room, x, y), spot(d, room, u, v)) }
  Object.assign(t, { a: 1, b: 0 }); until(sim, () => false, 1.2)
  go('morning', 2, 1, 2, -4)
  // Half of the way, a rest on the crust, and the other half: at a walk without a stop it is too far.
  go('scullery', 3, 1, 3, -4)
  go('caldera', 0, 5, 0, 1); go('caldera', -6, 0, -1, 0); go('laundry', 1, 2, -4, 2); go('nursery', 3, 3, -2, 3)
  go('ballroom', 0, 5, 0, 1); go('ballroom', 0, -1, 0, -5); go('ballroom', 1, 0, 6, 0); go('ballroom', -1, 0, -6, 0)
  t.b = 1; until(sim, () => false, 1.2); go('tearoom', 1, 2, -4, 2)
  t.a = 2; t.damper = true; until(sim, () => false, 1.2)
  const l = d.links.find(o => d.rooms[o.from].name === 'kitchen' && d.rooms[o.to].name === 'larder')!
  dash(sim, [l.x, l.y0 - 0.5], [l.x, l.y1 + 1.5]); dash(sim, [l.x, l.y1 + 1.5], [l.x, l.y0 - 0.5])
  // Without the bellows nobody walks across these.
  for (const [room, from, to] of [['fuming', [5, 0], [-3, 0]], ['nursery', [-4, 1], [-4, -5]]] as const) {
    const lava = t.lava.filter(o => o.room === named(d, room).id && MELTS[o.melt].round === 3)
    assert.ok(lava.length > 20)
    for (const b of t.bellows.filter(o => o.room === named(d, room).id)) {
      const here = Math.hypot(b.site.x - spot(d, room, ...from)[0], b.site.y - spot(d, room, ...from)[1]) < 6, [p, q] = here ? [from, to] : [to, from], goal = spot(d, room, ...q)
      at(sim, b.site.x + (b.site.x < named(d, room).x ? 1 : -1), b.site.y)
      b.site.act!(sim, b.site)
      const stages = [spot(d, room, ...p), goal]
      until(sim, () => { const s = stages[0]; if (Math.hypot(sim.player.x - s[0], sim.player.y - s[1]) < 0.35) stages.shift(); return !stages.length || !!sim.blown }, 6, () => { const s = stages[0] ?? goal, f = Math.hypot(s[0] - sim.player.x, s[1] - sim.player.y) || 1; return { x: (s[0] - sim.player.x) / f, y: (s[1] - sim.player.y) / f } })
      assert.ok(!sim.blown && !stages.length, `${room}: over on one breath`)
    }
  }
})

test('a tray takes one over to the other side, and to the teapot in the middle', () => {
  const sim = inHold(), d = sim.area.deep!, t = holdOf(d), p = sim.player
  Object.assign(t, { a: 2, damper: true }); until(sim, () => false, 1.2)
  const [cx, cy] = spot(d, 'saucers')
  for (const way of [-1, 1]) {
    at(sim, cx + way * 5, cy)
    // One waits for a tray to come by, steps on, stands still, and steps off once there is floor beside it.
    const by = () => Array.from({ length: TRAYS }, (_, n) => trayAt(d, n, sim.time)).find(q => Math.abs(q.x + 1 - (cx + way * 3.5)) < 0.7 && Math.abs(q.y + 1 - p.y) < 0.6)
    assert.ok(until(sim, () => !!by(), 12) < 12, 'a tray comes by')
    until(sim, () => Math.abs(p.x - cx) < 3.7 || !!sim.blown, 1, () => ({ x: -way, y: 0 }))
    until(sim, () => (p.x - cx) * -way > 3 || !!sim.blown, 9)
    until(sim, () => (p.x - cx) * -way > 4.8 || !!sim.blown, 2, () => ({ x: -way, y: 0 }))
    assert.ok(!sim.blown && (p.x - cx) * -way > 4.7, `over: ${p.x - cx}`)
  }
})

test('lava with no crust throws one back to where there was floor, and costs nothing; a click waits for the crust', () => {
  const sim = inHold(), d = sim.area.deep!, t = holdOf(d), p = sim.player, [x, y] = spot(d, 'morning', 3, 1), over = spot(d, 'morning', 3, -4)
  at(sim, x, y); until(sim, () => false, 0.1)
  // Straight in, whatever the count.
  let thrown = 0
  for (let n = 0; n < 6; n++) { until(sim, () => false, 1.7); sim.jump(); until(sim, () => !!sim.blown, 2.4, () => ({ x: 0, y: -0.5 })); if (sim.blown) { thrown++; until(sim, () => !sim.blown, 2); assert.ok(!t.at.has(tileAt(sim.area, p.x, p.y))) } at(sim, x, y) }
  assert.ok(thrown > 1)
  for (let n = 0; n < 7; n++) {
    at(sim, x, y); until(sim, () => false, 0.9 * n)
    sim.walkTo(...over)
    let sore = false
    until(sim, () => { sore ||= !!sim.blown; return Math.hypot(p.x - over[0], p.y - over[1]) < 0.4 }, 14)
    assert.ok(!sore && Math.hypot(p.x - over[0], p.y - over[1]) < 0.4, `a click at ${n}`)
  }
})

test('the hold is as it was when a game is taken up again, and anew when one has left; and calm once the lord is beaten', () => {
  const sim = new Sim(7, 4, worldSeven()), door = sim.world.sites.find(s => s.kind === 'keep' && s.region === Red)!
  goInside(sim, door); sim.peace(true); until(sim, () => false, 0.3)
  const d = sim.area.deep!, t = holdOf(d), key = sim.where
  Object.assign(t, { a: 0 }); until(sim, () => false, 3)
  assert.ok(t.doors[0].link.open && !t.doors[1].link.open)
  t.lever.act!(sim, t.lever); t.a = 2; until(sim, () => false, 3)
  assert.ok(t.doors[1].link.open && t.doors[2].link.open)
  const look = (s: Sim) => { const e = s.area.deep!, q = holdOf(e); return { a: q.a, b: q.b, c: q.c, damper: q.damper, level: q.level, doors: q.doors.map(o => o.link.open), sites: s.area.sites.map(o => o.name).sort(), hurdle: [...s.area.hurdle], blocked: [...s.area.blocked] } }
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) })
  assert.equal(again.where, key)
  // Both a step on, as it is then that the crusts are looked at.
  sim.step(DT, { x: 0, y: 0 }); again.time = sim.time - DT; again.freeze = 0; again.step(DT, { x: 0, y: 0 })
  assert.deepEqual(look(again), look(sim))
  leave(sim); goInside(sim, door)
  const e = sim.area.deep!, q = holdOf(e)
  assert.deepEqual([q.a, q.b, q.c, q.damper, q.doors.filter(o => !o.steam && o.link.open).length], [1, 1, 1, false, 0])
  sim.beaten.add(e.end); until(sim, () => false, 0.6)
  assert.ok(q.calm && q.doors.every(o => o.link.open) && q.lava.every(l => !sim.area.hurdle[l.k]))
})
