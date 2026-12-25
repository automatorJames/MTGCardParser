import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { beastOf, paintBeast } from '../src/art/bestiary.ts'
import { bountiesJson } from '../src/world/bounties/json.ts'
import { GIVERS, LOST_AGAIN, MADE_COLLECTIONS, MADE_HUNTS, NAMES } from '../src/world/bounties/making.ts'
import { whereLies } from '../src/world/bounties/where.ts'
import { type Bounty, FETCHES, HUNTS } from '../src/world/bounties/written.ts'
import { tileAt } from '../src/world/area.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { Sim } from '../src/world/sim.ts'
import { type Bounties, CLOSE, type Held, huntedAs } from '../src/world/systems/bounties.ts'
import { DT, until, worldSeven } from './field.ts'

const fresh = () => { const sim = new Sim(7, 4, worldSeven()); return { sim, all: sim.system<Bounties>('bounties'), towns: sim.world.sites.filter(s => s.kind === 'town') } }
const held = (id: number, bounty: Bounty, town: number, more: Partial<Held> = {}): Held => ({ id, key: bounty.id, town, townName: 'Elmstead', land: 0, ready: false, bounty, prize: { coins: 5, foil: false }, fits: null, ...more })
const still = { x: 0, y: 0 }
const step = (sim: Sim, n = 40) => { for (let i = 0; i < n; i++) sim.step(DT, still) }

test('the server reads the bounties as they are written here', () => {
  const kept = readFileSync(new URL('../../MTGWorld.Server/Bounties/bounties.json', import.meta.url), 'utf8').replaceAll('\r\n', '\n')
  assert.equal(kept, bountiesJson(), 'run npm run bounties')
})

test('what bounties are made of is whole, and has no blanks the server does not fill', () => {
  for (const n of [NAMES, GIVERS]) assert.equal(new Set(n).size, n.length)
  const words = [...Object.values(MADE_HUNTS).flatMap(m => Object.values(m).flat()), ...LOST_AGAIN.notices, ...LOST_AGAIN.found, ...LOST_AGAIN.thanks, ...MADE_COLLECTIONS.flatMap(c => [c.name, c.notice, c.thanks])]
  for (const w of words) {
    for (const [, blank] of w.matchAll(/\{(\w+)\}/g)) assert.ok(['name', 'creature', 'thing', 'color'].includes(blank), w)
    assert.ok(!/['"]/.test(w), `straight quote: ${w}`)
  }
  for (const m of Object.values(MADE_HUNTS)) for (const all of Object.values(m)) assert.ok(all.length >= 2)
})

test('everything lies where one can get at it, in the land it was asked for in, and always at the same spot', () => {
  const { sim, towns } = fresh(), a = sim.world, at: Record<string, number> = {}
  for (const town of towns) for (const b of [...HUNTS.slice(0, 3), ...FETCHES]) {
    const of = { key: b.id, town: town.id, kind: b.kind, where: 'where' in b ? b.where : undefined }, s = whereLies(sim, of)
    assert.deepEqual(s, whereLies(sim, of))
    assert.equal(a.cell![tileAt(a, s.x, s.y)], a.cell![tileAt(a, town.x, town.y)], `${b.id} from ${town.name}`)
    if (s.inside) {
      const [kind, id] = s.inside.split('/')
      assert.ok(a.sites.some(o => o.kind === kind && o.id === Number(id)), s.inside)
    } else {
      assert.ok(sim.reached[tileAt(a, s.x, s.y)] && !a.blocked[tileAt(a, s.x, s.y)], `${b.id} from ${town.name}`)
      assert.ok(Math.hypot(s.x - town.x, s.y - town.y) > 5)
    }
    if (of.where) at[`${of.where} ${s.inside.split('/')[0] || s.about || 'open'}`] = (at[`${of.where} ${s.inside.split('/')[0] || s.about || 'open'}`] ?? 0) + 1
  }
  console.log(at)
  // What lies in a place lies in one, but for the odd town with none in its land.
  const share = (where: string, how: string) => (at[`${where} ${how}`] ?? 0) / (towns.length * 4)
  for (const [where, how] of [['house', 'town'], ['dungeon', 'dungeon'], ['wreck', 'wreck']]) assert.ok(share(where, how) > 0.7, `${where}: ${share(where, how)}`)
})

test('a hunted creature is there to be met, by its own name and look, and comes back if it is not beaten', () => {
  const { sim, all, towns } = fresh(), b = HUNTS.find(h => h.mark === 'crown')!, h = held(5, b, towns[0].id)
  step(sim, 5)
  all.hold(sim, [h])
  step(sim)
  const its = () => sim.mobs.filter(a => a.post === huntedAs(5))
  assert.equal(its().length, 1)
  const [a] = its(), s = all.spotOf(5)!
  assert.deepEqual([a.name, a.traits!.deck, a.traits!.strength], [b.name, 'bounty/5', b.strength])
  assert.ok(a.look.endsWith('+crown') && beastOf(a.look))
  assert.ok(Math.hypot(a.hx - s.x, a.hy - s.y) < 1)
  step(sim)
  assert.equal(its().length, 1)

  const meet = (won: boolean) => {
    const [a] = its()
    sim.player.x = a.x + 0.2; sim.player.y = a.y; sim.grace = sim.shield = 0; sim.away = false
    a.mood = 'chase'
    assert.ok(until(sim, () => !!sim.encounter, 6) < 6)
    assert.equal((sim.wants.find(w => w.kind === 'ante') as { deck: string }).deck, 'bounty/5')
    sim.dismiss(won)
  }
  meet(false)
  // It makes off, and is back after a while, once the player isn't standing where it would be.
  assert.ok(until(sim, () => its().length === 0, 30) < 30)
  sim.teleport(sim.home.x, sim.home.y)
  assert.ok(until(sim, () => its().length === 1, 40) < 40)
  meet(true)
  assert.equal(its().length, 0)
  assert.equal(sim.speech?.text, b.beaten)
  step(sim, 60 * 30)
  assert.equal(its().length, 0)
  all.hold(sim, [{ ...h, ready: true }])
  step(sim)
  assert.equal(its().length, 0)
  assert.equal(all.marks!(sim).length, 0)
})

test('a lost thing lies where it is said to, is picked up with the right button, and is gone once the server knows', () => {
  for (const where of ['dungeon', 'house', 'wreck', 'castle'] as const) {
    const { sim, all, towns } = fresh(), b = FETCHES.find(f => f.where === where)!, h = held(3, b, towns[0].id)
    sim.mobs.length = 0
    all.hold(sim, [h])
    const s = all.spotOf(3)!
    const steps = s.inside ? s.inside.split('/') : []
    for (let i = 0; i < steps.length; i += 2) {
      const site = sim.area.sites.find(o => o.kind === steps[i] && String(o.id) === steps[i + 1])!
      assert.ok(site, `${s.inside} in ${sim.area.name}`)
      if (site.kind === 'town') sim.enterTown(site); else sim.enterHouse(site)
      step(sim)
    }
    // Whoever lives there would be struck at first.
    sim.actors.length = 0
    if (!s.inside) { sim.teleport(s.x, s.y + 0.8); step(sim) }
    const [l] = all.lying
    assert.ok(l, where)
    const k = tileAt(sim.area, l.site.x, l.site.y)
    assert.ok(!sim.area.blocked[k] && !sim.area.hurdle[k])
    // As far in as one comes in a dungeon with its gate shut, and past the first hole.
    if (where === 'dungeon' && !sim.area.deep) assert.ok(l.site.y < 44, `${l.site.y}`)
    assert.ok(all.leadTo(sim, 3)!.here)
    sim.teleport(l.site.x, l.site.y + 0.7)
    step(sim)
    sim.player.facing = Math.atan2(l.site.y - sim.player.y, l.site.x - sim.player.x)
    step(sim, 3)
    sim.act(sim.player.facing)
    const asked = sim.wants.filter(w => w.kind === 'ask' && w.ask === 'bounty-found')
    assert.equal(asked.length, 1, where)
    assert.equal(sim.speech?.text, b.found)
    step(sim, 40)
    sim.act(sim.player.facing)
    assert.equal(sim.wants.filter(w => w.kind === 'ask' && w.ask === 'bounty-found').length, 1, 'it is asked for once')
    all.hold(sim, [{ ...h, ready: true }])
    assert.ok(!sim.area.sites.some(o => o.name === b.name))
    assert.equal(all.lying.length, 0)
  }
})

test('a courier gives up what it carries, and nothing else', () => {
  const { sim, all, towns } = fresh(), b = FETCHES.find(f => f.where === 'courier')!
  all.hold(sim, [held(8, b, towns[0].id)])
  step(sim)
  const a = sim.mobs.find(m => m.post === huntedAs(8))!
  sim.player.x = a.x + 0.2; sim.player.y = a.y; sim.grace = 0; sim.away = false
  assert.ok(until(sim, () => sim.wants.length > 0, 5) < 5)
  assert.deepEqual(sim.wants.map(w => w.kind), ['ask'])
  assert.equal(sim.encounter, null)
  assert.ok(!sim.mobs.includes(a))
  step(sim, 60 * 25)
  assert.ok(!sim.mobs.some(m => m.post === huntedAs(8)))
})

test('the notice board opens the bounties of its town, and without a server says what it always has', () => {
  const { sim, all, towns } = fresh()
  sim.enterTown(towns[2])
  step(sim)
  const board = () => sim.area.sites.find(s => s.name === 'Notice Board')!
  board().act!(sim, board())
  assert.deepEqual([sim.wants.length, !!sim.speech], [0, true])
  all.hold(sim, [])
  board().act!(sim, board())
  assert.deepEqual(sim.wants, [{ kind: 'open', screen: 'bounties', with: { town: towns[2].id, name: towns[2].name, land: towns[2].region } }])
})

test('the map marks what is sought, and the way is told until one is close', () => {
  const { sim, all, towns } = fresh()
  all.hold(sim, [held(1, HUNTS[0], towns[0].id), held(2, FETCHES[0], towns[1].id, { ready: true })])
  assert.deepEqual(all.marks!(sim).map(m => m.label), [HUNTS[0].name])
  const l = all.leadTo(sim, 1)!, s = all.spotOf(1)!
  assert.ok(l.far > CLOSE && Math.abs(l.far - Math.hypot(s.x - sim.player.x, s.y - sim.player.y)) < 3)
  assert.equal(all.leadTo(sim, 2), null)
})

test('each hunted one can be told from others of its kind', () => {
  const looks = Object.fromEntries(ROSTER.map(r => [r.name, r.look]))
  for (const h of HUNTS) {
    if (h.mark === 'giant' || h.mark === 'tiny') continue
    for (const view of ['front', 'side'] as const) {
      const p = paintBeast(`${looks[h.creature]}+${h.mark}`, view, 1), q = paintBeast(looks[h.creature], view, 1)
      let n = 0
      for (let k = 0; k < p.data.length; k += 4) if (p.data[k] !== q.data[k] || p.data[k + 3] !== q.data[k + 3]) n++
      assert.ok(n > 6, `${h.name} from the ${view}`)
    }
  }
})
