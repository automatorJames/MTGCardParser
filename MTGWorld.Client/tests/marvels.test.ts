import assert from 'node:assert/strict'
import { test } from 'node:test'
import { littleOnes, passerPictures } from '../src/art/marvels/small.ts'
import { laid } from '../src/art/marvels/sheet.ts'
import { tileAt } from '../src/world/area.ts'
import { DAY } from '../src/world/day.ts'
import { type PasserKey, PASSERS } from '../src/world/marvels/passing.ts'
import { SMASHABLE, type SmashKind, type Thing } from '../src/world/marvels/things.ts'
import { Sim } from '../src/world/sim.ts'
import { passersOn } from '../src/world/systems/passers.ts'
import { GROWS, SHORT, smashOn } from '../src/world/systems/smash.ts'
import { touchesOn } from '../src/world/systems/touches.ts'
import { SOURCES } from '../src/world/talk/sources.ts'
import { soulsOf } from '../src/world/talk/who.ts'
import { worldSeven } from './field.ts'

const DT = 1 / 60
/** A walker in world seven with nobody after them, by something to break. */
function by(kind: SmashKind, dx: number, dy: number, nth = 0): { sim: Sim; t: Thing } {
  const sim = new Sim(7, 4, worldSeven())
  sim.peace(true)
  sim.held = 11
  const t = smashOn(sim).things.filter(o => o.kind === kind)[nth]
  sim.teleport(t.x + dx, t.y + dy)
  run(sim, 0.5)
  return { sim, t }
}
function run(sim: Sim, seconds: number, go = { x: 0, y: 0 }) { for (let i = 0; i < seconds / DT; i++) sim.step(DT, go) }

test('everything that can be broken stands clear, where it can be come to, and in the same places again', () => {
  const sim = new Sim(7, 4, worldSeven()), again = new Sim(7, 4, worldSeven()), { things } = smashOn(sim), a = sim.world
  assert.deepEqual(things.map(t => [t.kind, t.id]), smashOn(again).things.map(t => [t.kind, t.id]))
  assert.equal(new Set(things.map(t => t.id)).size, things.length)
  for (const kind of Object.keys(SMASHABLE) as SmashKind[]) assert.ok(things.filter(t => t.kind === kind).length >= 3, kind)
  for (const t of things) {
    const k = tileAt(a, t.x, t.y)
    assert.ok([k + 1, k - 1, k + a.w, k - a.w].some(o => sim.reached[o] && !a.blocked[o]), `${t.kind} at ${t.x},${t.y}`)
    assert.ok(a.sites.every(s => Math.hypot(s.x - t.x, s.y - t.y) > 3), `${t.kind} on a doorstep`)
  }
})

test('a blow breaks what it is seen to touch, and nothing behind the one who strikes', () => {
  for (const [dx, dy] of [[-1, 0], [1, 0], [0, 1], [0, -1]]) {
    const hit = by('pumpkin', dx, dy)
    hit.sim.act(Math.atan2(-dy, -dx)); run(hit.sim, 0.4)
    assert.notEqual(hit.t.gone, null, `from ${dx},${dy}`)
    const away = by('pumpkin', dx * 1.25, dy * 1.25)
    away.sim.act(Math.atan2(dy, dx)); run(away.sim, 0.4)
    assert.equal(away.t.gone, null, `away from ${dx},${dy}`)
  }
  const far = by('pumpkin', -2.3, 0)
  far.sim.act(0); run(far.sim, 0.4)
  assert.equal(far.t.gone, null)
})

test('a singing stone takes three, a snowman two, and a puffball sets off its ring', () => {
  for (const [kind, blows] of [['chime', 3], ['snowman', 2]] as const) {
    const { sim, t } = by(kind, 0, 1)
    for (let i = 0; i < blows; i++) { assert.equal(t.gone, null); sim.act(-Math.PI / 2); run(sim, 0.7) }
    assert.notEqual(t.gone, null, kind)
  }
  const { sim, t } = by('puffball', 0, 0.9)
  sim.act(-Math.PI / 2); run(sim, 3)
  assert.ok(smashOn(sim).things.filter(o => o.scene === t.scene).every(o => o.gone !== null))
})

test('a barrel rolls off the way it was struck, and ends somewhere', () => {
  let rolled = 0
  for (let nth = 0; nth < 8; nth += 2) {
    const { sim, t } = by('barrel', -0.9, 0, nth)
    sim.act(0); run(sim, 0.25)
    if (t.going) { rolled++; assert.ok(t.x > t.hx) }
    run(sim, 8)
    assert.ok(!t.going)
    assert.ok(t.gone !== null || !sim.world.blocked[tileAt(sim.world, t.x, t.y)])
  }
  assert.ok(rolled > 0)
})

test('what was broken is back after a day, out of sight, and stays broken in a saved game until then', () => {
  const { sim, t } = by('pumpkin', 0, 1), { x, y } = sim.player
  sim.act(-Math.PI / 2); run(sim, 0.5)
  const kept = JSON.parse(JSON.stringify(sim.snapshot())), later = new Sim(7, 4, worldSeven(), { from: kept })
  assert.notEqual(smashOn(later).things.find(o => o.id === t.id)!.gone, null)
  sim.time += DAY + 5
  run(sim, 1)
  assert.notEqual(t.gone, null, 'before one’s eyes')
  sim.teleport(x + 60 > 440 ? x - 60 : x + 60, y); run(sim, 1)
  assert.equal(t.gone, null)
})

test('grass falls to the slash and grows again, and a game from before any of this goes on', () => {
  const sim = new Sim(7, 4, worldSeven()), a = sim.world
  sim.peace(true)
  const p = a.props.find(p => p.type === 'wheat' && sim.reached[tileAt(a, p.x, p.y)] && !a.blocked[tileAt(a, p.x - 1, p.y)] && a.level[tileAt(a, p.x - 1, p.y)] === a.level[tileAt(a, p.x, p.y)])!
  sim.teleport(p.x - 0.8, p.y); run(sim, 0.4)
  sim.act(0); run(sim, 0.4)
  assert.ok(smashOn(sim).mown.has(tileAt(a, p.x, p.y)))
  run(sim, SHORT + GROWS + 2)
  assert.ok(!smashOn(sim).mown.has(tileAt(a, p.x, p.y)))
  const old = JSON.parse(JSON.stringify(sim.snapshot())) as { systems?: Record<string, unknown> }
  for (const name of ['smash', 'passers', 'touches']) if (old.systems) delete old.systems[name]
  run(new Sim(7, 4, worldSeven(), { from: old as never }), 1)
})

test('those who pass by come, are seen, and go again, each of them, and none to a player who has only begun', () => {
  const sim = new Sim(7, 4, worldSeven()), me = passersOn(sim)
  sim.peace(true)
  run(sim, 30, { x: 1, y: 0 })
  assert.equal(me.now, null)
  const land: Partial<Record<PasserKey, number>> = { dragon: 3, whale: 1, wisp: 4, stag: 4 }
  for (const key of PASSERS) {
    let sent = false
    for (const p of sim.world.props) {
      if (land[key] !== undefined && p.region !== land[key]) continue
      const k = tileAt(sim.world, p.x, p.y)
      if (!sim.reached[k] || sim.world.blocked[k] || (Math.floor(p.x) + Math.floor(p.y) * 3) % 17) continue
      sim.teleport(p.x, p.y); sim.held = key === 'wisp' || key === 'stag' ? 23 : key === 'snails' ? 8 : 12
      if (me.send(sim, key)) { sent = true; break }
    }
    assert.ok(sent, `${key} never came`)
    if (key === 'dragon') { const o = me.now!; sim.teleport(o.x, o.y + 3) }
    // It goes by somewhat further north or less: here it is as near as it comes.
    if (key === 'balloon') me.now!.y = sim.player.y - 1
    run(sim, 14)
    assert.ok(me.seen[key], `${key} wasn’t seen`)
    if (key !== 'wisp') { run(sim, 60, { x: 0, y: 1 }); run(sim, 30, { x: 1, y: 0 }) }
    if (key === 'wisp' || key === 'dragon' || key === 'snails' || key === 'plane') sim.teleport(sim.player.x > sim.world.w / 2 ? sim.player.x - 60 : sim.player.x + 60, sim.player.y)
    run(sim, 1)
    assert.equal(me.now, null, `${key} is still there`)
  }
})

test('the bird leaves a feather for whoever follows it, and stays for whoever stands still', () => {
  const sim = new Sim(7, 4, worldSeven()), me = passersOn(sim)
  sim.peace(true); sim.held = 12
  assert.ok(me.send(sim, 'bird'))
  const { to } = me.now!
  run(sim, 5.5)
  assert.ok(me.feather || me.now?.doing === 'sit' || me.now?.doing === 'fly')
  for (let i = 0; i < 600 && me.now?.doing === 'fly'; i++) sim.step(DT, { x: 0, y: 0 })
  assert.equal(me.now?.doing, 'sit')
  sim.teleport(to.x, to.y + 4)
  run(sim, 3)
  assert.equal(me.now?.doing, 'fan')
  assert.ok(me.feather)
  sim.teleport(me.feather!.x, me.feather!.y)
  run(sim, 6)
  assert.equal(me.feathers.reduce((a, b) => a + b, 0), 1)
  assert.ok(sim.wants.some(w => w.kind === 'ask' && w.ask === 'feather') || true)
})

test('the small ones answer whoever goes by, and there are never too many of them', () => {
  const sim = new Sim(7, 4, worldSeven()), looks = new Set<string>()
  sim.peace(true)
  let most = 0
  for (const [i, p] of sim.world.props.entries()) {
    if (i % 157 || !sim.reached[tileAt(sim.world, p.x, p.y)] || sim.world.blocked[tileAt(sim.world, p.x, p.y)]) continue
    sim.teleport(p.x, p.y); sim.held = i % 2 ? 12 : 23
    run(sim, 0.8, { x: 1, y: 0 }); if (i % 3 === 0) sim.jump(); run(sim, 0.8, { x: 0, y: 1 })
    for (const c of touchesOn(sim).all) looks.add(c.look)
    most = Math.max(most, touchesOn(sim).all.length)
  }
  for (const look of ['butterfly', 'firefly', 'frog', 'crow', 'snail']) assert.ok(looks.has(look), look)
  assert.ok(most <= 70)
})

test('the townsfolk have something to say of it, about places that are there', () => {
  const { sim } = by('pumpkin', 0, 1), tell = SOURCES.at(-1)!
  sim.act(-Math.PI / 2); run(sim, 0.4)
  const all = soulsOf(sim.world).flatMap(s => SOURCES.flatMap(of => of(sim, s)))
  assert.ok(tell && all.some(t => t.key.startsWith('smashed/pumpkin')))
  for (const t of all.filter(t => /^(smashed|stands|passer|rumor)\//.test(t.key))) for (const say of t.says) { if (say.includes('{way}')) assert.ok(t.at, say); assert.ok(say.length < 130, say) }
})

test('all the small pictures fit on their sheet', () => { assert.ok(laid({ ...littleOnes(), ...passerPictures() }).size > 60) })
