import assert from 'node:assert/strict'
import { test } from 'node:test'
import { between, DAY, hourAt } from '../src/world/day.ts'
import { ROBBERS_CAST } from '../src/world/robbers/cast.ts'
import { ANSWER, appear, type Robbing } from '../src/world/robbers/fight.ts'
import { gateOf, openTown, TOLL, watchOf } from '../src/world/robbers/gates.ts'
import { slept, UP } from '../src/world/robbers/inn.ts'
import { firstTown } from '../src/world/first/ground.ts'
import { lookArt } from '../src/art/looks/index.ts'
import { covers, MOVES, SET } from '../src/world/robbers/moves.ts'
import { Sim } from '../src/world/sim.ts'
import { HEARTS, type Night, WARNS } from '../src/world/systems/night.ts'
import { DT, field, until, worldSeven } from './field.ts'

const KEYS = ROBBERS_CAST.map(r => r.key), LATE = between(hourAt(0), 22)
const nightOf = (sim: Sim) => sim.system<Night>('night')

/** One robber, who has just begun to wind up at a player in the open at ten in the evening. */
function winding(key: string, way = 0): { sim: Sim; n: Night; r: Robbing } {
  const sim = field(), n = nightOf(sim)
  sim.time = LATE
  sim.step(DT, { x: 0, y: 0 })
  const far = (MOVES[key].begins[0] + MOVES[key].begins[1]) / 2, r = appear(sim, n, key, sim.player.x + Math.cos(way) * far, sim.player.y + Math.sin(way) * far)
  // They walk about a little meanwhile, or it would let them be.
  let t = 0
  assert.ok(until(sim, () => { n.idle = 0; t += DT; return r.doing === 'wind' }, 9) < 9, `${key} never began`)
  return { sim, n, r }
}
const touched = (sim: Sim) => nightOf(sim).hearts < HEARTS
const over = (r: Robbing) => r.doing !== 'wind' && r.doing !== 'strike'
const keepUp = (sim: Sim, so: () => boolean, long: number, steer?: () => { x: number; y: number }) => until(sim, () => { nightOf(sim).idle = 0; return so() }, long, steer)

test('nobody is told under the ground that evening is coming, but whoever comes up in time is', () => {
  const sim = field(), n = nightOf(sim), out = sim.world
  sim.area.deep = {} as never
  sim.time = between(hourAt(0), WARNS + 0.2)
  n.step!(sim, DT)
  assert.equal(n.letter, 'due')
  delete sim.area.deep
  n.step!(sim, DT)
  assert.equal(n.letter, 'shown'); assert.equal(sim.area, out)
})

test('the ground a blow strikes is all of it shown beforehand', () => {
  for (const key of KEYS) for (const go of [1.2, 2.2, 3.3]) {
    const m = MOVES[key], shown = m.ground(go)
    for (let t = 0; t < 1; t += 0.02) {
      const s = m.strikes(t, go)
      if (!s) continue
      // Where its body has got to by then, if that goes with the blow.
      const along = m.goes ? m.goes * t : m.leaps ? go * Math.min(1, t / 0.86) : 0
      for (let x = -6; x <= 6; x += 0.1) for (let y = -6; y <= 6; y += 0.1) if (covers(s, 0, x - along, y)) assert.ok(covers(shown, 0, x, y, 0.05) || (key === 'fingers' && x < 0), `${key} at ${t}: ${x}, ${y}`)
    }
  }
})

test('whoever stays where they are, but is there, is struck by every one of them, and by none before its windup is over', () => {
  for (const key of KEYS) for (const way of [0, 1.5, Math.PI, -1.5]) {
    const { sim, r } = winding(key, way), wind = r.kind.move.windup
    const took = keepUp(sim, () => touched(sim) || over(r), 4)
    assert.ok(touched(sim), `${key} from ${way} missed whoever stood still`)
    assert.ok(took > wind - 0.05, `${key} struck after ${took}, and winds up for ${wind}`)
  }
})

test('every blow can be got out of by walking, begun a good quarter of a second after it shows', () => {
  for (const key of KEYS) for (const way of [0, 2.4]) {
    let clear = 0
    for (let i = 0; i < 12; i++) {
      const { sim, r } = winding(key, way), go = (i / 12) * Math.PI * 2
      keepUp(sim, () => false, 0.28)
      keepUp(sim, () => touched(sim) || over(r), 4, () => ({ x: Math.cos(go), y: Math.sin(go) }))
      if (!touched(sim)) clear++
    }
    // The ring in the ground is the one there is no outrunning from close by; that is what jumping is for.
    assert.ok(clear >= (key === 'dimity' ? 0 : 2), `${key} from ${way}: ${clear} ways of 12 lead out`)
  }
})

test('a jump clears the low ones, and only those', () => {
  for (const { key, move } of ROBBERS_CAST) {
    assert.equal(!!MOVES[key].clear, move.leap, key)
    if (!move.leap) continue
    let clear = 0
    for (let at = 0.2; at < 1.6; at += 0.05) {
      const { sim, r } = winding(key)
      let jumped = false
      keepUp(sim, () => { if (!jumped && r.doing !== 'dizzy' && r.t + (r.doing === 'strike' ? move.windup : 0) >= at) { jumped = true; sim.jump() } return touched(sim) || over(r) }, 4)
      if (!touched(sim)) clear++
    }
    assert.ok(clear >= 4, `${key}: ${clear * 50} ms in which a jump will do`)
  }
})

test('a blow as theirs is about to land answers it; one too early, or hammering, does not', () => {
  for (const { key, move } of ROBBERS_CAST) {
    const answered = (at: number) => {
      const { sim, r } = winding(key)
      let done = false
      keepUp(sim, () => { if (!done && r.doing === 'wind' && r.t >= at) { done = true; sim.act(Math.PI) } return touched(sim) || r.doing === 'dizzy' || over(r) }, 4)
      return sim.happenings.some(h => h.kind === 'parry') && !touched(sim)
    }
    assert.ok(answered(move.windup - ANSWER * 0.6), `${key} can't be answered`)
    assert.ok(!answered(move.windup * 0.2), `${key} is answered by anything`)
    const { sim, r } = winding(key)
    let since = 0
    keepUp(sim, () => { if ((since += DT) > 0.12) { since = 0; sim.act() } return touched(sim) || over(r) }, 4)
    assert.ok(!sim.happenings.some(h => h.kind === 'parry'), `hammering answers ${key}`)
    if (!MOVES[key].frail && r.hearts > 0) assert.ok(touched(sim) || r.doing === 'dizzy', `hammering stopped ${key}`)
  }
})

test('a third or more of the windup is left once it has made up its mind where', () => assert.ok(SET <= 0.67))

test('someone away from the keyboard is let be all night', () => {
  const sim = field(), n = nightOf(sim)
  sim.time = LATE
  for (const key of ['underwoods', 'crumpet', 'wick']) appear(sim, n, key, sim.player.x + 6, sim.player.y)
  until(sim, () => false, 8)
  const hearts = n.hearts
  until(sim, () => false, 60)
  assert.equal(n.hearts, hearts)
  assert.ok(n.robbers.every(r => Math.hypot(r.a.x - sim.player.x, r.a.y - sim.player.y) > 2))
})

test('what was snatched comes back when the thief is caught, and is gone when they get away', () => {
  const { sim, n, r } = winding('underwoods')
  keepUp(sim, () => touched(sim), 4)
  const ask = sim.wants.find(w => w.kind === 'ask' && w.ask === 'rob')
  assert.ok(ask, 'the server is asked what it got')
  n.took(sim, r.a.id, { id: 1, coins: 12, card: null })
  assert.ok(keepUp(sim, () => r.doing === 'thief', 3) < 3)
  // They run it down.
  assert.ok(keepUp(sim, () => sim.wants.some(w => w.kind === 'ask' && w.ask === 'unrob'), 20, () => { const x = r.a.x - sim.player.x, y = r.a.y - sim.player.y, d = Math.hypot(x, y) || 1; return { x: x / d, y: y / d } }) < 20, 'it can be caught on foot')
  const away = winding('lapel')
  keepUp(away.sim, () => touched(away.sim), 4)
  away.n.took(away.sim, away.r.a.id, { id: 2, coins: 0, card: 'Plains' })
  assert.ok(keepUp(away.sim, () => away.sim.wants.some(w => w.kind === 'ask' && w.ask === 'robbed'), 40) < 40)
  assert.ok(!away.sim.mobs.includes(away.r.a))
})

test('out of hearts, one wakes in the morning outside the last inn, whole again', () => {
  const sim = new Sim(7, 0, worldSeven()), n = nightOf(sim)
  sim.time = LATE
  sim.step(DT, { x: 0, y: 0 })
  const day = sim.day, r = appear(sim, n, 'wick', sim.player.x + 1, sim.player.y)
  n.hearts = 1
  n.touched(sim, r)
  assert.ok(until(sim, () => n.faint === null, 4) < 4)
  until(sim, () => false, 0.5)
  assert.ok(sim.hour > 6 && sim.hour < 8 && sim.day === day + 1, `${sim.hour} on day ${sim.day}, after ${day}`)
  assert.ok(until(sim, () => n.hearts === HEARTS, 1) < 1)
  const inn = sim.world.sites.filter(s => s.kind === 'town').find(s => Math.hypot(s.ex - sim.player.x, s.ey - sim.player.y) < 4)
  assert.ok(inn, 'by a town')
  assert.equal(n.robbers.length, 0)
  assert.ok(sim.wants.some(w => w.kind === 'ask' && w.ask === 'woke'))
})

test('some towns are shut at night, some take a few coins and some none; no two neighbors are both shut, and the first never is', () => {
  for (const color of [0, 1, 2, 3, 4]) {
    const sim = new Sim(7, color, worldSeven()), towns = sim.world.sites.filter(s => s.kind === 'town'), n = nightOf(sim), many = (g: string) => towns.filter(t => gateOf(sim, t) === g).length / towns.length
    assert.ok(many('shut') > 0.12 && many('shut') < 0.35, `${many('shut')} shut`)
    assert.ok(many('toll') > 0.15 && many('free') > 0.25, `${many('toll')} toll, ${many('free')} free`)
    assert.equal(gateOf(sim, firstTown(sim)), 'free')
    for (const t of towns) {
      assert.ok(lookArt(watchOf(t).look))
      assert.equal(n.safe(sim, t.x + 5, t.y), gateOf(sim, t) !== 'shut' || towns.some(o => gateOf(sim, o) !== 'shut' && Math.hypot(o.x - t.x - 5, o.y - t.y) < 9))
      if (gateOf(sim, t) !== 'shut') continue
      const by = towns.filter(o => o !== t).sort((a, b) => Math.hypot(a.x - t.x, a.y - t.y) - Math.hypot(b.x - t.x, b.y - t.y))[0]
      assert.notEqual(gateOf(sim, by), 'shut', `${t.name} and ${by.name}`)
      assert.equal(openTown(sim, t)!.town, by)
    }
  }
})

test('by day one walks into a town, and at night there is somebody at the gate, or nobody opens', () => {
  const sim = new Sim(7, 0, worldSeven()), towns = sim.world.sites.filter(s => s.kind === 'town'), of = (g: string) => towns.find(t => gateOf(sim, t) === g)!
  const go = (g: string) => { const t = of(g); sim.wants.length = 0; sim.notice = null; sim.mobs.length = 0; sim.freeze = 0; sim.player.x = t.ex; sim.player.y = t.ey; sim.step(DT, { x: 0, y: 0 }); assert.equal(sim.near?.name, t.name); sim.enter() }
  go('shut'); assert.equal(sim.area.kind, 'town'); sim.leave()
  sim.time = LATE
  for (const [g, toll] of [['free', 0], ['toll', TOLL]] as const) {
    go(g)
    assert.equal(sim.area, sim.world)
    const w = sim.wants.find(w => w.kind === 'open' && w.screen === 'gate') as { with: { toll: number } }
    assert.equal(w.with.toll, toll)
  }
  go('shut')
  assert.equal(sim.area, sim.world); assert.ok(!sim.wants.some(w => w.kind === 'open') && /nobody in at night/.test(sim.notice!))
  // Let in, the night is over.
  const day = sim.day
  sim.enterTown(of('toll')); slept(sim); sim.freeze = 0; sim.step(DT, { x: 0, y: 0 })
  assert.ok(sim.area.kind === 'town' && sim.day === day + 1 && Math.abs(sim.hour - UP) < 0.1 && nightOf(sim).inn === of('toll').id)
})

test('after a night in a bed it is morning, and one is whole again', () => {
  const sim = field()
  sim.time = LATE
  nightOf(sim).hearts = 2
  slept(sim)
  assert.ok(sim.hour >= 6.9 && sim.hour < 7.2)
  sim.step(DT, { x: 0, y: 0 })
  assert.equal(nightOf(sim).hearts, HEARTS)
})

test('the creatures of the day sleep at night, whatever goes on, and are up again by day; and no robber is about then', () => {
  const sim = field(), n = nightOf(sim), a = sim.spawn('roam', sim.player.x + 3, sim.player.y, 2)
  sim.time = LATE
  assert.ok(until(sim, () => n.sleeps(a), 20) < 20)
  a.x = sim.player.x + 1.2; a.y = sim.player.y; a.hx = a.x; a.hy = a.y
  const at = a.x
  until(sim, () => false, 6, () => ({ x: 0.01, y: 0 }))
  assert.ok(Math.abs(a.x - at) < 0.8 && !sim.encounter, 'it didn’t mind')
  sim.act(0)
  // Pushed far enough, it goes back to where it lay.
  assert.ok(until(sim, () => sim.sinceSwing > 1 && n.sleeps(a), 6) < 6)
  assert.ok(!sim.encounter && n.robbers.length < 2)
  sim.time = DAY * 2 + between(hourAt(0), 17)
  until(sim, () => false, 3)
  assert.ok(!n.sleeps(a))
  let y = 0
  assert.equal(until(sim, () => n.robbers.length > 0, 60, () => ({ x: 0, y: Math.sin((y += DT)) })), Infinity)
})

test('robbers come to whoever walks at night, one at a time the first night, and none within the lanterns of a town', () => {
  const sim = field(), n = nightOf(sim)
  sim.time = LATE - 20
  let t = 0
  const pace = () => ({ x: Math.cos((t += DT) * 1.5), y: Math.sin(t * 1.5) })
  assert.ok(until(sim, () => n.robbers.length > 0, 60, pace) < 60)
  assert.equal(n.robbers[0].kind.key, 'underwoods')
  const safe = field(), m = nightOf(safe)
  safe.world.sites.push({ id: 1, kind: 'town', name: 'Here', region: 4, x: 80, y: 80, ex: 80, ey: 81 } as never)
  safe.time = LATE - 20
  t = 0
  assert.equal(until(safe, () => m.robbers.length > 0, 60, pace), Infinity)
})

test('hearts, the inn and the letter are remembered, and what was in a robber’s hands is asked for', () => {
  const sim = field(), n = nightOf(sim)
  n.hearts = 3; n.inn = 5; n.letter = 'read'; n.nights = 2
  const r = appear(sim, n, 'wick', sim.player.x + 5, sim.player.y)
  r.loot = { id: 3, coins: 4, card: null }
  const other = new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }), m = nightOf(other)
  assert.deepEqual([m.hearts, m.inn, m.letter, m.nights], [3, 5, 'read', 2])
  assert.ok(other.wants.some(w => w.kind === 'ask' && w.ask === 'night-open'))
})
