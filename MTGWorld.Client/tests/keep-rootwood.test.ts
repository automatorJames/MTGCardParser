import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Area, Green, Hurdle, tileAt } from '../src/world/area.ts'
import { type Deep, freeLink, type Link, shutLink } from '../src/world/dungeons/deep.ts'
import { makeDeep } from '../src/world/dungeons/index.ts'
import { BED, type Hall, hallOf, HAND, planted, type Plot, type Seed, SEEDS, settle, suits } from '../src/world/dungeons/keeps/rootwood.ts'
import { named, spot } from '../src/world/dungeons/keeps/drawing.ts'
import { goInside, leave } from '../src/world/sim/places.ts'
import { Sim } from '../src/world/sim.ts'
import { until, worldSeven } from './field.ts'

const make = (): Area => makeDeep({ kind: 'rootwood', land: Green, depth: 4, castle: false, keep: true, key: `hold/${Green}` }, 'x', 1)
const inHall = (): Sim => { const sim = new Sim(7, 4, worldSeven()); goInside(sim, sim.world.sites.find(s => s.kind === 'keep' && s.region === Green)!); sim.actors.length = 0; sim.peace(true); until(sim, () => false, 0.4); return sim }
const at = (sim: Sim, x: number, y: number) => { Object.assign(sim.player, { x, y, safeX: x, safeY: y, vx: 0, vy: 0, z: 0, vz: 0 }); sim.stop() }

/** Everything that can be got to on foot and by being thrown. */
function reach(area: Area, t: Hall, from: number): Set<number> {
  const all = new Set([from]), throws = t.plots.filter(p => planted(t, p) === 'cap' && p.kind === 'pit' && suits(p, 'cap')).map(p => p.sites.map(s => tileAt(area, s.x, s.y)))
  for (const k of all) {
    for (const o of [k - 1, k + 1, k - area.w, k + area.w]) if (o >= 0 && o < area.blocked.length && !area.blocked[o] && area.hurdle[o] !== Hurdle.Pit) all.add(o)
    for (const [a, b] of throws) if (k === a) all.add(b); else if (k === b) all.add(a)
  }
  return all
}
const beside = (area: Area, x: number, y: number) => [[0, 0], [0, 1], [1, 0], [-1, 0], [0, -1]].map(([u, v]) => tileAt(area, x + u, y + v))

test('whatever is planted where, in whatever order, one can always get to the lord, to the lodger, to every chest and out again', () => {
  const area = make(), d = area.deep!, t = hallOf(d)
  // The hall in pieces: what hangs together with every way shut and nothing planted. Each is a bit, and what leads from one to another is a pair of them.
  freeLink(area, d.keep!.trove)
  for (const l of d.links) if (t.plots.some(p => p.link === l) || d.turnkeys.some(k => k.link === l) || d.keep!.bolts.some(b => b.link === l)) shutLink(area, l)
  const piece = new Map<number, number>(); let many = 0
  for (let k = 0; k < area.blocked.length; k++) if (!d.rock[k] && !area.blocked[k] && !piece.has(k)) { for (const o of reach(area, t, k)) piece.set(o, many); many++ }
  assert.ok(many > 20 && many < 50, `${many} pieces`)
  const bit = (n: number) => 2 ** n, has = (all: number, n: number) => Math.floor(all / 2 ** n) % 2 === 1, by = (ks: number[]) => [...new Set(ks.map(k => piece.get(k)).filter(n => n !== undefined))]
  const past = (l: Link) => by(l.tiles.flatMap(k => (l.ns ? [k - area.w, k + area.w] : [k - 1, k + 1])))
  const doors = t.plots.map(p => (p.link ? past(p.link) : p.sites.flatMap(s => by([tileAt(area, s.x, s.y)])))), gates = d.turnkeys.map(k => ({ way: past(k.link!), at: by(beside(area, k.x, k.y)) })), bolts = d.keep!.bolts.map(b => ({ way: past(b.link), at: by([tileAt(area, b.site.ex, b.site.ey)]) }))
  for (const o of [...doors, ...gates.map(g => g.way), ...bolts.map(g => g.way)]) assert.equal(o.length, 2)
  const soil = t.plots.map(p => p.sites.map(s => by([tileAt(area, s.x, s.y)])[0])), beds = SEEDS.map(q => by(beside(area, t.beds[q].x, t.beds[q].y)))
  const start = piece.get(tileAt(area, area.start.x, area.start.y))!
  const wanted: [string, number[]][] = [['the way out', [start]], ['the lord', by([tileAt(area, d.boss[0], d.boss[1] + 3)])], ['the lodger', by([tileAt(area, d.keep!.lodger.x, d.keep!.lodger.y)])], ...d.boxes.filter(b => b.n !== 2).map(b => [`chest ${b.n}`, by(beside(area, b.site.x, b.site.y))] as [string, number[]])]
  // A state is where the four seeds are, which ways have been opened for good, as bits, and in which pieces one can be. Gates and bolts are opened as soon as they can be: that is never a drawback.
  interface State { at: number[]; open: number; all: number; to: string[] }
  const known = new Map<string, State>(), G = t.plots.length, B = G + gates.length
  const add = (at: number[], open: number, from: number) => {
    t.plots.forEach((p, i) => { if ((p.kind === 'sleeper' && at[2] === i) || (p.kind === 'dam' && at[3] === i)) { if (!has(open, i)) open += bit(i); if (p.kind === 'dam') at[3] = BED } })
    let all = bit(from)
    for (let more = true; more;) {
      more = false
      const join = ([a, b]: number[]) => { if (has(all, a) !== has(all, b)) { all += bit(has(all, a) ? b : a); more = true } }
      t.plots.forEach((p, i) => { if (has(open, i) || at.some((n, q) => n === i && suits(p, SEEDS[q]))) join(doors[i]) })
      gates.forEach((g, i) => { if (!has(open, G + i) && g.at.some(n => has(all, n))) { open += bit(G + i); more = true } if (has(open, G + i)) join(g.way) })
      bolts.forEach((g, i) => { if (!has(open, B + i) && g.at.some(n => has(all, n))) { open += bit(B + i); more = true } if (has(open, B + i)) join(g.way) })
    }
    const k = `${at.join()}/${open}/${all}`
    if (!known.has(k)) known.set(k, { at, open, all, to: [] })
    return k
  }
  add([BED, BED, BED, BED], 0, start)
  for (const [, o] of known) {
    const held = o.at.indexOf(HAND)
    t.plots.forEach((p, i) => p.sites.forEach((_, side) => {
      const n = soil[i][side], up = o.at.indexOf(i)
      // What is of no use where it is planted is left out, but for the bell and the walnut under logs, where one may put down what one can't carry. FULL=1 leaves out nothing, and takes a minute.
      if (!has(o.all, n) || (up < 0 && held < 0) || (!process.env.FULL && held >= 0 && !suits(p, SEEDS[held]) && !(held > 1 && p.kind === 'logs'))) return
      const at = [...o.at]; if (up >= 0) at[up] = HAND; if (held >= 0) at[held] = i
      o.to.push(add(at, o.open, n))
    }))
    beds.forEach((where, q) => { for (const n of where) if (has(o.all, n)) { const at = [...o.at]; if (held === q) at[q] = BED; else if (held >= 0) continue; else at[q] = HAND; o.to.push(add(at, o.open, n)) } })
  }
  assert.ok(known.size > 1000, `${known.size} states`)
  if (process.env.FULL) console.log(known.size, 'states')
  const back = new Map<string, string[]>()
  for (const [k, o] of known) for (const n of o.to) { const all = back.get(n); if (all) all.push(k); else back.set(n, [k]) }
  for (const [what, where] of wanted) {
    const can = new Set([...known].filter(([, o]) => where.some(n => has(o.all, n))).map(([k]) => k))
    for (const k of can) for (const n of back.get(k) ?? []) can.add(n)
    assert.equal([...known.keys()].find(k => !can.has(k)), undefined, `${what} can no longer be got to, of ${known.size} states`)
  }
  // And what was reckoned so is so: some of those states are made in the hall itself, and gone through on foot.
  let nth = 0
  for (const [k, o] of known) {
    if (nth++ % Math.ceil(known.size / 60)) continue
    SEEDS.forEach((q, i) => { t.at[q] = o.at[i] }); settle(t, area)
    const set = (l: Link, on: boolean) => (on ? freeLink(area, l) : shutLink(area, l))
    t.plots.forEach((p, i) => { if (p.link) set(p.link, has(o.open, i) || SEEDS.some(q => t.at[q] === i && suits(p, q))) })
    d.turnkeys.forEach((g, i) => set(g.link!, has(o.open, G + i))); d.keep!.bolts.forEach((b, i) => set(b.link, has(o.open, B + i)))
    const from = [...piece].find(([, n]) => has(o.all, n))![0], all = reach(area, t, from)
    for (const [q, n] of piece) if (has(o.all, n) !== all.has(q)) assert.fail(`${k}: tile ${q}`)
  }
})

/** Does with the keys and the mouse what a player does: goes to a place on foot, over whatever is there. */
const walk = (sim: Sim, x: number, y: number, long = 12) => { sim.walkTo(x, y); return until(sim, () => Math.hypot(sim.player.x - x, sim.player.y - y) < 0.4, long) }
const tendAt = (sim: Sim, p: Plot, side: 0 | 1) => { const s = p.sites[side]; at(sim, s.x, s.y); until(sim, () => false, 0.35); s.act!(sim, s) }
const take = (sim: Sim, t: Hall, s: Seed) => { until(sim, () => false, 0.35); t.beds[s].act!(sim, t.beds[s]) }
const plotIn = (d: Deep, t: Hall, room: string, n = 0) => t.plots.filter(p => { const o = named(d, room), s = p.sites[0]; return s.x > o.x0 && s.x < o.x1 + 1 && s.y > o.y0 && s.y < o.y1 + 1 })[n]

test('a bean runs across a pit, bears whoever crosses, can be pulled up from the far side, and not from under anybody', () => {
  const sim = inHall(), d = sim.area.deep!, t = hallOf(d), p = plotIn(d, t, 'potting'), [a, b] = p.sites
  take(sim, t, 'bean'); assert.equal(t.at.bean, HAND)
  tendAt(sim, p, 0); assert.equal(t.at.bean, p.id)
  until(sim, () => p.grown >= 1, 3)
  assert.ok(p.rows.flat().every(k => sim.area.hurdle[k] === Hurdle.None))
  walk(sim, b.x, b.y); assert.ok(Math.hypot(sim.player.x - b.x, sim.player.y - b.y) < 0.5, 'across')
  at(sim, a.x, a.y - 1); until(sim, () => false, 0.4); a.act!(sim, a); assert.equal(t.at.bean, p.id, 'somebody stood on it')
  tendAt(sim, p, 1); assert.equal(t.at.bean, HAND)
  until(sim, () => false, 0.1)
  assert.ok(p.rows.flat().every(k => sim.area.hurdle[k] === Hurdle.Pit))
  // A mushroom makes nothing of a small pit, and a bean nothing of a wide one.
  assert.ok(!suits(p, 'cap') && !suits(plotIn(d, t, 'cellar'), 'bean') && suits(plotIn(d, t, 'cellar'), 'cap'))
})

test('a mushroom throws whoever steps on it over a wide pit and back, and nobody who stood there while it grew', () => {
  const sim = inHall(), d = sim.area.deep!, t = hallOf(d), p = plotIn(d, t, 'cellar'), [a, b] = p.sites
  take(sim, t, 'cap'); tendAt(sim, p, 0)
  until(sim, () => false, 1.5); assert.ok(Math.hypot(sim.player.x - a.x, sim.player.y - a.y) < 0.6, 'stays where they stood')
  for (const [from, to, far] of [[a, b, 1], [b, a, 1], [a, b, 3]] as const) {
    const back = Math.sign(from.x - to.x)
    at(sim, from.x + back * far, from.y); until(sim, () => false, 0.2)
    // A click on it is a wish to be thrown, not to pull it up.
    sim.visit(from)
    until(sim, () => Math.abs(sim.player.x - to.x) < 1.3 && !sim.blown, 3)
    assert.ok(Math.abs(sim.player.x - to.x) < 1.3, `thrown to ${to.x}, is at ${sim.player.x}`)
    assert.ok(!t.pits.has(tileAt(sim.area, sim.player.x, sim.player.y)))
    until(sim, () => false, 1); assert.ok(Math.abs(sim.player.x - to.x) < 1.6, 'and stays there'); assert.equal(t.at.cap, p.id)
  }
})

test('a bluebell wakes a door for good, a mushroom holds up what lies on it, and the Regent eats his way out to a walnut', () => {
  const sim = inHall(), d = sim.area.deep!, t = hallOf(d), of = (kind: Plot['kind'], n = 0) => t.plots.filter(p => p.kind === kind)[n]
  const door = of('sleeper'), logs = of('logs'), dam = of('dam')
  take(sim, t, 'bell'); tendAt(sim, door, 0); until(sim, () => door.link!.open, 4); assert.ok(door.link!.open)
  tendAt(sim, door, 0); until(sim, () => false, 1); assert.ok(door.link!.open && t.at.bell === HAND)
  // One at a time.
  take(sim, t, 'cap'); assert.ok(t.at.bell === HAND && t.at.cap === BED)
  take(sim, t, 'bell'); take(sim, t, 'cap'); assert.ok(t.at.bell === BED && t.at.cap === HAND)
  tendAt(sim, logs, 0); until(sim, () => logs.link!.open, 2); assert.ok(logs.link!.open)
  // They don't come down on anybody.
  tendAt(sim, logs, 0); at(sim, logs.link!.x, logs.link!.y); until(sim, () => false, 0.5); assert.ok(logs.link!.open)
  at(sim, logs.link!.x - 5, logs.link!.y); until(sim, () => false, 0.5); assert.ok(!logs.link!.open)
  take(sim, t, 'cap'); take(sim, t, 'nut'); tendAt(sim, dam, 0); until(sim, () => dam.link!.open, 4)
  assert.ok(dam.link!.open && t.at.nut === BED)
})

test('the hall is just as it was when it is taken up again, begins anew when one leaves, and is no trouble to anybody once its lord is beaten', () => {
  const sim = inHall(), d = sim.area.deep!, t = hallOf(d), door = t.plots.find(p => p.kind === 'sleeper')!, pit = plotIn(d, t, 'potting')
  take(sim, t, 'bell'); tendAt(sim, door, 0); until(sim, () => door.link!.open, 4)
  take(sim, t, 'bean'); tendAt(sim, pit, 1); until(sim, () => pit.grown >= 1, 3)
  take(sim, t, 'cap')
  const again = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }), e = again.area.deep!, u = hallOf(e)
  assert.deepEqual(u.at, t.at)
  assert.deepEqual(u.plots.map(p => [p.from, p.grown, !!p.link?.open]), t.plots.map(p => [p.from, p.grown, !!p.link?.open]))
  assert.deepEqual([...again.area.hurdle], [...sim.area.hurdle])
  const doors = (s: Sim) => s.area.sites.filter(o => o.piece === 'rootdoor').map(o => o.name)
  assert.deepEqual(doors(again), doors(sim)); assert.equal(doors(sim).length, 5)
  const site = sim.world.sites.find(s => s.kind === 'keep' && s.region === Green)!
  leave(sim); goInside(sim, site)
  assert.deepEqual(hallOf(sim.area.deep!).at, { bean: BED, cap: BED, bell: BED, nut: BED })
  sim.beaten.add(sim.area.deep!.end); until(sim, () => false, 0.6)
  const f = sim.area.deep!, v = hallOf(f)
  assert.ok(v.calm)
  assert.deepEqual(v.plots.filter(p => p.link && !p.link.open).map(p => p.kind), [])
  assert.ok([...v.pits].every(k => sim.area.hurdle[k] === Hurdle.None || !v.plots.some(p => p.rows.flat().includes(k))))
  assert.ok(reach(sim.area, v, tileAt(sim.area, ...spot(f, 'potting', 0, 3))).has(tileAt(sim.area, ...spot(f, 'solar', 5, 4))))
})
