import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Site, tileAt } from '../src/world/area.ts'
import { type Draft, draftsFor, type Event, heardOf, holds, type Memory, type Paid, placeWords, sinceThen, thanksFor } from '../src/world/bounties/causes.ts'
import { cornerOf, whereLies } from '../src/world/bounties/where.ts'
import type { Bounty, Collection, Fetch, Hunt } from '../src/world/bounties/written.ts'
import { holders, postOf } from '../src/world/guardians/index.ts'
import { openPass } from '../src/world/area.ts'
import { SET_NAMES } from '../src/world/mobs.ts'
import { ROBBERS_CAST } from '../src/world/robbers/cast.ts'
import { Sim } from '../src/world/sim.ts'
import { type Bounties, type Held } from '../src/world/systems/bounties.ts'
import { linksOf } from '../src/world/systems/links.ts'
import { realm } from '../src/world/systems/territories.ts'
import { matterOf } from '../src/world/talk/matters.ts'
import { other, soulOf, tiesOf } from '../src/world/talk/who.ts'
import { dayName } from '../src/world/week.ts'
import { DT, worldSeven } from './field.ts'

const NOTHING: Memory = { events: [], paid: [] }
const fresh = (day = 0) => {
  const sim = new Sim(7, 4, worldSeven()), far = (s: Site) => Math.hypot(s.x - sim.home.x, s.y - sim.home.y)
  sim.day = day
  return { sim, towns: sim.world.sites.filter(s => s.kind === 'town').sort((a, b) => far(a) - far(b)) }
}
const from = (all: readonly Draft[], cause: string) => all.filter(d => d.bounty.cause!.startsWith(cause))
const textOf = (b: Draft['bounty']) => { const x = b as unknown as Record<string, string>; return [x.name, x.title, x.notice, x.greet, x.beaten, x.found, x.joke, x.thanks, x.giver, x.place].filter(Boolean) }

/** Whatever it is about, a notice is from somebody who can be spoken to in that town, reads well, and sends one where one can go. */
function sound(sim: Sim, town: Site, d: Draft) {
  const b = d.bounty as Bounty, who = soulOf(sim.world, b.soul)
  assert.ok(who && who.town.id === town.id && b.giver.startsWith(`${who.first}, `), `${d.id}: ${b.giver}`)
  assert.ok(!(who.spot === 'inn' && !who.nth) && !(who.spot === 'hall' && who.nth) && who.spot !== 'store', `${b.soul} serves`)
  for (const t of textOf(d.bounty)) {
    assert.ok(!/['"]|  |^ | $|undefined|,,|,\./.test(t), `${d.id}: ${t}`)
    for (const [, blank] of t.matchAll(/\{(\w+)\}/g)) assert.ok(blank === 'card' && d.deckOf, `${d.id}: {${blank}}`)
  }
  assert.ok(b.notice.length > 80 && b.notice.length <= 330, `${d.id}: ${b.notice.length}`)
  assert.ok(b.name.length <= 40 && d.id.length < 100, b.name)
  if (b.kind === 'collect') return
  assert.ok(b.at && b.place, d.id)
  const a = sim.world, s = whereLies(sim, { key: d.id, town: town.id, kind: b.kind, where: (b as Fetch).where, at: b.at }), k = tileAt(a, s.x, s.y)
  assert.equal(a.cell![k], a.cell![tileAt(a, town.x, town.y)], `${d.id} is beyond a gate`)
  if (s.inside) assert.ok(b.at.startsWith(s.inside.split('/')[0] === 'town' ? 'house' : 'dungeon'))
  else {
    assert.ok(sim.reached[k] && !a.blocked[k], d.id)
    if (b.at.startsWith('patch')) assert.equal(a.territory![k], Number(b.at.split('/')[1]))
    if (b.at.startsWith('near')) { const by = a.sites.find(o => o.id === Number(b.at!.split('/')[1]))!; assert.ok(Math.hypot(by.x - s.x, by.y - s.y) < 26, `${d.id}: ${b.at}`) }
  }
}

test('on the first day every town has something of each kind to ask, and most of it is of the place', () => {
  const { sim, towns } = fresh()
  let tied = 0, all = 0
  for (const town of towns) {
    const drafts = draftsFor(sim, NOTHING, town)
    for (const kind of ['hunt', 'fetch', 'collect']) assert.ok(drafts.some(d => d.bounty.kind === kind), `${town.name}: ${kind}`)
    assert.ok(drafts.every(d => !d.strong), 'nothing has happened yet')
    for (const d of drafts) sound(sim, town, d)
    for (const kind of ['hunt', 'fetch', 'collect']) { all++; if (!drafts.find(d => d.bounty.kind === kind)!.bounty.cause!.startsWith('written')) tied++ }
    // Three hands to a board.
    assert.equal(new Set(['hunt', 'fetch', 'collect'].map(k => drafts.find(d => d.bounty.kind === k)!.bounty.soul)).size, 3, town.name)
    assert.deepEqual(draftsFor(sim, NOTHING, town).map(d => d.bounty.notice), drafts.map(d => d.bounty.notice), 'the same all day')
  }
  assert.ok(tied / all > 0.8, `${tied} of ${all}`)
})

/** The town nearest to a patch, behind the same gates. */
const patchAndTown = (sim: Sim, towns: Site[]) => {
  const a = sim.world, cell = (s: Site) => a.cell![tileAt(a, s.x, s.y)], t = a.territories!.find(t => !t.heart && t.land === 4)!
  return { patch: t, town: towns.filter(s => cell(s) === 4).sort((p, q) => Math.hypot(p.x - t.x, p.y - t.y) - Math.hypot(q.x - t.x, q.y - t.y))[0] }
}

test('a patch emptied, moved into, gathered at or taken has its notices, which are over when that is', () => {
  const { sim, towns } = fresh(6), { board } = realm(sim), { patch, town } = patchAndTown(sim, towns), id = patch.id
  const drafted = (what: string) => { const all = from(draftsFor(sim, NOTHING, town), `${what}/${id}`); assert.ok(all.length, what); for (const d of all) { sound(sim, town, d); assert.ok(d.strong && holds(sim, d.bounty.cause)); assert.equal(sinceThen(sim, d.bounty as Bounty), null) } return all }

  board.quiet[id] = 8
  let all = drafted('quiet')
  delete board.quiet[id]
  assert.match(sinceThen(sim, all[0].bounty as Bounty)!, /come back/)

  board.guests[id] = { of: 3, until: 10 }
  all = drafted('guests')
  const big = all.find(d => d.bounty.kind === 'hunt')!.bounty as Hunt
  assert.equal(big.mark, 'giant')
  assert.match(big.notice, /red army/)
  delete board.guests[id]
  assert.ok(all.every(d => !holds(sim, d.bounty.cause)))

  board.campaign = { by: 2, at: id, due: 8, left: 3 }
  all = drafted('muster')
  assert.deepEqual(all.map(d => d.bounty.kind).sort(), ['collect', 'hunt'])
  board.campaign = null
  board.owners[id] = 2; board.since[id] = 5
  assert.ok(all.every(d => !holds(sim, d.bounty.cause)))
  assert.equal(from(draftsFor(sim, NOTHING, town), 'muster').length, 0)
  all = drafted('taken')
  assert.equal(all.length, 3)
  for (const d of all) { assert.match(d.bounty.notice, /the black army/i); assert.match(d.bounty.notice, new RegExp(dayName(5))) }
  assert.equal((all.find(d => d.bounty.kind === 'collect')!.bounty as Collection & { wants: { color: string } }).wants.color, 'B')
  board.owners[id] = 1
  assert.ok(all.every(d => !holds(sim, d.bounty.cause)))
})

test('what happened to the player is spoken of where it happened, by its day, and for a few days', () => {
  const { sim, towns } = fresh(3), town = towns[0], at = { x: town.x + 12, y: town.y + 8 }
  const events: Event[] = [{ what: 'lost', who: 'Craw Wurm', day: 2, ...at }, { what: 'robber', who: 'dennis', day: 2, ...at }]
  let all = draftsFor(sim, { events, paid: [] }, town)
  for (const d of all) sound(sim, town, d)
  const lost = from(all, 'lost/Craw Wurm')
  assert.deepEqual(lost.map(d => d.bounty.kind).sort(), ['collect', 'fetch', 'hunt'])
  assert.equal((lost.find(d => d.bounty.kind === 'hunt')!.bounty as Hunt).creature, 'Craw Wurm')
  assert.equal(lost.find(d => d.bounty.kind === 'collect')!.deckOf, 'Craw Wurm')
  assert.match(from(all, 'robber/dennis')[0].bounty.notice, /Dennis on Tuesday night/)
  // Nobody beyond the gates has heard, and in a week it is forgotten.
  const away = towns.find(s => s.region === 0)!
  assert.equal(from(draftsFor(sim, { events, paid: [] }, away), 'lost').length, 0)
  sim.day = 10
  all = draftsFor(sim, { events, paid: [] }, town)
  assert.ok(all.every(d => !d.strong))
  // Everyone out at night has a line of their own.
  for (const r of ROBBERS_CAST) { sim.day = 3; const d = from(draftsFor(sim, { events: [{ what: 'robber', who: r.key, day: 3, ...at }], paid: [] }, town), 'robber')[0]; sound(sim, town, d); assert.ok(d.bounty.notice.includes(r.name.replace(/^The /, '')) || r.key === 'otherMoon' || r.key === 'dimity', d.bounty.notice) }
  // There is but one Nicol Bolas, and he has no cousins.
  assert.equal(from(draftsFor(sim, { events: [{ what: 'lost', who: 'Nicol Bolas', day: 3, ...at }], paid: [] }, town), 'lost').length, 0)
})

test('a set just out brings one of its own, cards of it are sought, and later it is nothing new', () => {
  for (const released of [1, 6, 9, 12]) {
    const { sim, towns } = fresh(9)
    sim.released = released
    const events: Event[] = [{ what: 'set', who: SET_NAMES[released], day: 8, x: 0, y: 0 }]
    let hunts = 0
    for (const town of towns.slice(0, 20)) {
      const all = from(draftsFor(sim, { events, paid: [] }, town), 'set/')
      for (const d of all) { sound(sim, town, d); assert.ok(d.bounty.notice.includes(SET_NAMES[released].replaceAll('\'', '\u2019'))) }
      hunts += all.filter(d => d.bounty.kind === 'hunt').length
      assert.deepEqual((all.find(d => d.bounty.kind === 'collect')!.bounty as Collection).wants, { count: 3, set: SET_NAMES[released] })
    }
    assert.ok(hunts > 0, SET_NAMES[released])
    sim.day = 20
    assert.equal(from(draftsFor(sim, { events, paid: [] }, towns[0]), 'set/').length, 0)
  }
})

test('a guardian who stood aside lets somebody through, who is found by that gate', () => {
  const { sim, towns } = fresh(5), a = sim.world, cell = (s: { x: number; y: number }) => a.cell![tileAt(a, s.x, s.y)]
  let seen = 0
  for (const [gate, g] of holders(a)) {
    openPass(a, gate.id)
    const town = towns.filter(t => gate.pass!.joins.includes(cell(t) as never)).sort((p, q) => Math.hypot(p.x - gate.x, p.y - gate.y) - Math.hypot(q.x - gate.x, q.y - gate.y))[0]
    if (!town || !sim.reached[tileAt(a, town.ex, town.ey)]) continue
    const all = from(draftsFor(sim, { events: [{ what: 'guardian', who: g.key, day: 4, x: gate.x, y: gate.y }], paid: [] }, town), 'gate/')
    assert.ok(postOf(g))
    for (const d of all) { seen++; sound(sim, town, d); assert.ok(d.bounty.notice.includes(g.name) || d.bounty.notice.includes(gate.name.replace(/^The /, 'the ')) || d.bounty.notice.includes(gate.name)) }
  }
  assert.ok(seen > 0)
})

test('a town with somebody at its gate is spoken of in the next', () => {
  const { sim, towns } = fresh(4), [town, next] = towns
  linksOf(sim).threat = { key: 'gate/1', town: next.id, due: 6, side: 2, name: 'Uninvited Nightmare', deck: 'Nightmare', strength: 3, life: 20 }
  const [d] = from(draftsFor(sim, NOTHING, town), 'threat/')
  sound(sim, town, d)
  assert.ok(d.bounty.notice.includes(next.name) && d.bounty.notice.includes('Uninvited Nightmare'))
  sim.beaten.add('gate/1')
  assert.ok(!holds(sim, d.bounty.cause))
})

test('whoever was helped says thanks for that very thing, somebody of theirs has heard, and it leads on, three times at the most', () => {
  const { sim, towns } = fresh(2), town = towns[0], all = sim.system<Bounties>('bounties')
  const giver = [...draftsFor(sim, NOTHING, town)].map(d => soulOf(sim.world, d.bounty.soul)!).find(s => tiesOf(sim.world, s.id).some(t => other(t, s).town !== town))!
  const paid = (step: number, kind: Paid['kind']): Paid => ({ key: `k${step}-12345678`, kind, name: 'Percival', creature: 'Grizzly Bears', thing: 'my rolling pin', soul: giver.id, town: town.id, day: 1, step })
  for (const kind of ['hunt', 'fetch', 'collect'] as const) {
    const p = paid(1, kind), next = from(draftsFor(sim, { events: [], paid: [p] }, town), 'next/')
    assert.equal(next.length, 1, kind)
    sound(sim, town, next[0])
    assert.deepEqual([next[0].strong, next[0].bounty.soul, next[0].bounty.step], [true, giver.id, 2])
    assert.equal(from(draftsFor(sim, { events: [], paid: [paid(3, kind)] }, town), 'next/').length, 0)
    const says = thanksFor(sim, p), t = tiesOf(sim.world, giver.id).find(t => other(t, giver).town !== town)!, heard = heardOf(sim, p, other(t, giver))!
    for (const s of [says, heard]) assert.ok(!/[{}'"]|undefined/.test(s), s)
    assert.ok(heard.includes(giver.first), heard)
    assert.ok(!heard.includes('my rolling pin'), heard)
  }
  // Said once, by the one it is about.
  const d = draftsFor(sim, NOTHING, town).find(d => d.bounty.soul === giver.id)!, held: Held = { id: 1, key: 'x-1', town: town.id, townName: town.name, land: 4, ready: true, bounty: d.bounty as Bounty, prize: { coins: 5, foil: false } }
  all.settled(sim, held)
  const who = sim.player, first = matterOf(sim, giver, who)!
  assert.equal(first.key, 'thanks/x-1')
  first.then!(sim)
  assert.equal(matterOf(sim, giver, who), null)
  const kin = other(tiesOf(sim.world, giver.id).find(t => other(t, giver).town !== town)!, giver), word = matterOf(sim, kin, who)!
  assert.equal(word.key, 'heard/x-1')
  word.then!(sim)
  assert.equal(matterOf(sim, kin, who), null)
})

test('one person of a town would speak of theirs, and holds out the very notice that hangs there', () => {
  const { sim, towns } = fresh(1), town = towns[0], all = sim.system<Bounties>('bounties')
  all.hold(sim, [])
  sim.actors = []
  sim.player.x = town.ex; sim.player.y = town.ey
  sim.step(DT, { x: 0, y: 0 })
  sim.enter()
  // The world stands still for a moment as one comes in.
  for (let i = 0; i < 60; i++) sim.step(DT, { x: 0, y: 0 })
  assert.equal(sim.town?.id, town.id)
  assert.deepEqual(sim.wants.splice(0).filter(w => w.kind === 'ask' && w.ask === 'bounty-board').length, 1)
  const offers = ['hunt', 'fetch', 'collect'].map(k => { const d = all.draft(sim, town).find(d => d.bounty.kind === k)!; return { key: `${d.id}-1`, bounty: d.bounty as Bounty } })
  all.hang(sim, town.id, offers)
  const { soul, offer } = all.asker!, who = sim.actors.filter(a => a.soul === soul)
  assert.ok(offers.includes(offer as (typeof offers)[number]))
  assert.equal(sim.actors.filter(a => a.soul && matterOf(sim, soulOf(sim.world, a.soul)!, a)).length, who.length)
  const m = matterOf(sim, soulOf(sim.world, soul)!, sim.player)!
  assert.equal(m.key, `offer/${offer.key}`)
  m.then!(sim)
  for (let i = 0; i < 90; i++) sim.step(DT, { x: 0, y: 0 })
  const [open] = sim.wants.splice(0).filter(w => w.kind === 'open') as { with: { only: string } }[]
  assert.equal(open.with.only, offer.key)
  // Asked and answered, whatever the answer was: nobody asks again.
  all.hang(sim, town.id, offers)
  assert.notEqual(all.asker?.offer.key, offer.key)
  // With both hands full nobody asks at all.
  all.hold(sim, offers.map((o, i): Held => ({ id: i + 1, key: `h${i}`, town: town.id, townName: town.name, land: 4, ready: false, bounty: o.bounty, prize: { coins: 5, foil: false } })))
  all.hang(sim, town.id, offers)
  assert.equal(all.asker, null)
})

test('what is remembered goes into the saved game: a duel lost is told from a draw, and a set that comes out is noticed', () => {
  const { sim } = fresh(1), all = sim.system<Bounties>('bounties'), foe = sim.mobs.find(a => a.traits?.behavior === 'roam' && !a.post)!, who = foe.traits!.deck!
  sim.step(DT, { x: 0, y: 0 })
  all.fared(sim, {})
  all.parted!(sim, foe, 'caught', false)
  all.fared(sim, { [who]: [0, 0, 1] })
  assert.equal(all.memory.events.length, 0)
  all.parted!(sim, foe, 'caught', false)
  all.fared(sim, { [who]: [0, 1, 1] })
  assert.deepEqual(all.memory.events.map(e => [e.what, e.who]), [['lost', who]])
  sim.released = 1
  sim.step(DT, { x: 0, y: 0 })
  assert.deepEqual(all.memory.events.map(e => e.what), ['lost', 'set'])
  const again = fresh().sim.system<Bounties>('bounties')
  again.load!(sim, JSON.parse(JSON.stringify(all.save!(sim))))
  assert.deepEqual(again.memory.events, all.memory.events)
})

test('what was read lately is not read again in the next town', () => {
  const { sim, towns } = fresh(), read: string[] = []
  let again = 0
  for (const town of towns.slice(0, 6)) {
    const all = draftsFor(sim, { events: [], paid: [], read }, town)
    for (const kind of ['hunt', 'fetch', 'collect']) { const { words } = all.find(d => d.bounty.kind === kind)!; if (read.includes(words)) again++; read.push(words) }
  }
  assert.ok(again <= 1, `${again} of 18`)
})

test('places are called by their names', () => {
  const { sim, towns: [a, b] } = fresh()
  assert.equal(placeWords(sim, `way/${a.id}/${b.id}`), `By the road from ${a.name} to ${b.name}`)
  assert.equal(placeWords(sim, `house/${b.id}/6`), `In a cottage in ${b.name}`)
  assert.ok(cornerOf)
})
