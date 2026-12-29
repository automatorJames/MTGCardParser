import { VERDICTS } from '../src/world/talk/sets.ts'
import assert from 'node:assert/strict'
import { test } from 'node:test'
import { openPass, type Site } from '../src/world/area.ts'
import { GUARDIANS, holders, postOf } from '../src/world/guardians/index.ts'
import type { News } from '../src/world/mulligan/edition.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { type Actor, Sim, type Snapshot } from '../src/world/sim.ts'
import { landsOpen, linksOf } from '../src/world/systems/links.ts'
import { sightsOn } from '../src/world/systems/sights.ts'
import { voicesOf } from '../src/world/systems/voices.ts'
import { aFoe, theFoe } from '../src/world/talk/deeds.ts'
import type { Fact } from '../src/world/talk/facts.ts'
import { MINDS, wordOn } from '../src/world/talk/guardians.ts'
import { type Line, LINES, SIGHT_LINES } from '../src/world/talk/lines.ts'
import { SOURCES } from '../src/world/talk/sources.ts'
import { soulOf, soulsIn, tiesOf } from '../src/world/talk/who.ts'
import { TRADES } from '../src/world/people.ts'
import { until, worldSeven } from './field.ts'

const still = { x: 0, y: 0 }
const fresh = (from?: Snapshot) => new Sim(7, 4, worldSeven(), { from })
const again = (sim: Sim) => fresh(JSON.parse(JSON.stringify(sim.snapshot())) as Snapshot)
const towns = (sim: Sim): Site[] => { const open = landsOpen(sim), { cell, w } = sim.world; return sim.world.sites.filter(s => s.kind === 'town' && open.has(cell![Math.floor(s.ey) * w + Math.floor(s.ex)])) }
const beat = (sim: Sim, foe: Actor, won = true) => { sim.encounter = { foe, how: 'challenge', left: 1, dueling: true }; sim.dismiss(won) }
const roamer = (sim: Sim) => sim.mobs.find(m => m.traits?.behavior === 'roam' && m.traits.deck && !m.post)!
const wait = (sim: Sim, seconds: number) => until(sim, () => false, seconds, () => { sim.shield = 9; return still })
/** Everything that can be said by somebody, blanks and all. */
const facts = (sim: Sim, id: string): Fact[] => voicesOf(sim).sayable(sim, soulOf(sim.world, id)!)
const keys = (sim: Sim, id: string) => facts(sim, id).map(f => f.key)
const plain = (l: Line) => (typeof l === 'string' ? l : l.say)
const every = [...Object.values(VERDICTS).flatMap(v => [...v.for, ...v.against]), ...Object.values(LINES).flat().map(plain), ...SIGHT_LINES.flatMap(s => [...s.seen, ...s.passed, ...s.tip])]

test('no line is longer than a balloon, or more than two sentences and a cry', () => {
  for (const l of every) {
    assert.ok(l.length <= 178, `${l.length}: ${l}`)
    const sentences = l.replace(/“[^”]*”/g, 'x').split(/[.!?]+(?:\s|$)/).filter(Boolean)
    assert.ok(sentences.length <= (l.includes('!') || l.length < 125 ? 3 : 2), l)
    assert.ok(!/--|[—;]{2}|'/.test(l), l)
  }
  assert.equal(new Set(every).size, every.length, 'and none is there twice')
  const trades = new Set([...TRADES.map(t => t.name), 'Innkeeper', 'Shopkeeper', 'Marshal'])
  for (const l of Object.values(LINES).flat() as Line[]) if (typeof l !== 'string') for (const t of l.by.split(',')) assert.ok(trades.has(t), t)
})

test('in every town everybody has a good deal to say on the first day, all of it whole, and nothing twice over', () => {
  const sim = fresh(), voices = voicesOf(sim)
  wait(sim, 1)
  for (const t of sim.world.sites.filter(s => s.kind === 'town')) {
    const first = new Set<string>()
    for (const s of soulsIn(sim.world, t.id)) {
      const said: string[] = []
      for (let i = 0; i < 6; i++) said.push(voices.speak(sim, s))
      for (const l of said) assert.ok(!/[{}]|undefined|NaN|the The| {2}/.test(l) && l.length > 20 && l.length < 260, `${s.name} in ${t.name}: ${l}`)
      assert.equal(new Set(said).size, said.length, `${s.name} in ${t.name}`)
      first.add(said[0])
    }
    assert.ok(first.size >= soulsIn(sim.world, t.id).length - 1, `${t.name}: ${first.size}`)
  }
})

test('somebody says everything they have before they begin again', () => {
  const sim = fresh(), s = soulsIn(sim.world, towns(sim)[0].id, 'street')[0], n = facts(sim, s.id).length, voices = voicesOf(sim), heard = new Set<string>()
  assert.ok(n > 20, `${n}`)
  for (let i = 0; i < n; i++) heard.add(voices.speak(sim, s))
  assert.ok(heard.size >= n - 1, `${heard.size} of ${n}`)
})

test('nobody sends the player where they can’t go, but to a gate, or to somebody behind one', () => {
  const sim = fresh(), open = landsOpen(sim), { cell, w } = sim.world
  for (const t of towns(sim)) for (const s of soulsIn(sim.world, t.id, 'street')) for (const f of facts(sim, s.id)) {
    const town = f.b.town && sim.world.sites.find(o => o.kind === 'town' && o.name === f.b.town)
    if (town && !open.has(cell![Math.floor(town.ey) * w + Math.floor(town.ex)])) assert.ok(/^tie\/.*\/far$/.test(f.key) || f.key === 'threat' || f.key.startsWith('was/'), f.key)
  }
})

test('a duel is spoken of, in the next town it has grown, and it is laid at the door of who told it', () => {
  const sim = fresh(), foe = roamer(sim), name = theFoe(foe.traits!.deck!), [a, b, c] = towns(sim), voices = voicesOf(sim)
  wait(sim, 1)
  beat(sim, foe)
  const deed = voices.deeds.find(d => d.kind === 'won')!
  assert.equal(deed.b.foe, name)
  const tells = (t: Site) => { for (const s of soulsIn(sim.world, t.id, 'street')) for (let i = 0; i < 12; i++) { const top = voices.speak(sim, s); if (deed.tellers?.some(o => o.town === t.id)) return { s, top } } throw new Error(t.name) }
  const first = tells(a)
  assert.ok(facts(sim, soulsIn(sim.world, a.id)[5].id).some(f => f.key === `deed/${deed.id}` && f.b.teller === undefined))
  const grown = facts(sim, soulsIn(sim.world, b.id)[2].id).find(f => f.key === `deed/${deed.id}`)!
  assert.deepEqual([grown.b.teller, grown.b.from], [first.s.first, a.name])
  assert.equal(grown.lines, LINES.wonGrown)
  tells(b)
  assert.equal(facts(sim, soulsIn(sim.world, c.id)[2].id).find(f => f.key === `deed/${deed.id}`)!.lines, LINES.wonTall)
  // And it is all still so in the saved game.
  const next = again(sim)
  assert.equal(facts(next, soulsIn(next.world, c.id)[2].id).find(f => f.key === `deed/${deed.id}`)!.lines, LINES.wonTall)
})

test('a word is carried to somebody’s kin, who has an answer, and what came of it is heard at home', () => {
  const sim = fresh(), here = new Set(towns(sim).map(t => t.id)), voices = voicesOf(sim)
  const tie = tiesOf(sim.world).find(t => t.kind === 'kin' && here.has(t.a.town.id) && here.has(t.b.town.id))!, ask = `tie/${tie.id}/Ask`
  const until_ = (id: string, key: string) => { for (let i = 0; i < 90; i++) { const f = facts(sim, id).find(o => o.key === key); if (!f) return i; voices.speak(sim, soulOf(sim.world, id)!) } throw new Error(key) }
  assert.ok(keys(sim, tie.a.id).includes(ask) && keys(sim, tie.b.id).includes(ask))
  until_(tie.a.id, ask)
  assert.ok(!keys(sim, tie.b.id).includes(ask), 'the other end asks nothing now')
  assert.equal(facts(sim, tie.b.id)[0].key, `tie/${tie.id}/Carried`, 'it is the first thing they say')
  const next = again(sim), said = voicesOf(next).speak(next, soulOf(next.world, tie.b.id)!)
  assert.ok(said.includes(tie.a.first), said)
  assert.equal(facts(next, tie.a.id).find(f => f.key.startsWith(`tie/${tie.id}`))!.key, `tie/${tie.id}/Back`)
})

test('what goes on is told as it stands: a gate, a threat, a fallen guardian', () => {
  const sim = fresh(), t = towns(sim)[0], me = soulsIn(sim.world, t.id)[1].id, [gate, holder] = [...holders(sim.world)].find(([s]) => keys(sim, me).includes(`gate/${s.id}`))!
  wait(sim, 1)
  sim.beaten.add(postOf(holder))
  openPass(sim.world, gate.id)
  wait(sim, 1)
  assert.ok(!keys(sim, me).includes(`gate/${gate.id}`))
  const fell = facts(sim, me).find(f => f.key === `deed/${postOf(holder)}`)!
  assert.equal(fell.b.guardian, holder.name)
  linksOf(sim).threat = { key: `attacker/${t.id}/9`, town: t.id, due: sim.day + 1, side: 1, name: 'Overdue Grizzly Bears', deck: 'Grizzly Bears', strength: 1, life: 20 }
  const threat = facts(sim, me).find(f => f.key.startsWith('threat/'))!
  assert.deepEqual([threat.lines, threat.b.foe, threat.b.days], [LINES.threatHere, 'the Overdue Grizzly Bear', 'one day'])
  const far = towns(sim).find(o => o !== t)!
  assert.ok(facts(sim, soulsIn(sim.world, far.id)[1].id).some(f => f.lines === LINES.threatThere && f.b.town === t.name))
  sim.beaten.add(linksOf(sim).threat!.key)
  assert.ok(!keys(sim, me).some(k => k.startsWith('threat/')))
})

test('a sight that has been tried is spoken of as shared, one gone by as passed, and any other is a tip', () => {
  const sim = fresh(), s = sim.world.sites.find(o => o.kind === 'landmark' && towns(sim).some(t => keys(sim, soulsIn(sim.world, t.id)[1].id).includes(`sight/${o.which}`)))!
  const me = towns(sim).map(t => soulsIn(sim.world, t.id)[1].id).find(id => keys(sim, id).includes(`sight/${s.which}`))!, of = () => facts(sim, me).find(f => f.key === `sight/${s.which}`)!.lines
  assert.equal(of(), SIGHT_LINES[s.which!].tip)
  sim.teleport(s.ex, s.ey + 1); wait(sim, 1)
  assert.equal(of(), SIGHT_LINES[s.which!].passed)
  sightsOn(sim).seen[s.which!] = true
  assert.equal(of(), SIGHT_LINES[s.which!].seen)
})

test('what the server tells is joined to what was seen, and what is of an earlier day is not said to be of this one', () => {
  const sim = fresh(), foe = roamer(sim), voices = voicesOf(sim), at = (n: number) => `2026-12-25T10:0${n}:00Z`
  const news = (n: number, kind: string, detail: Record<string, unknown>, card: string | null = null, subject = ''): News => ({ kind, subject, count: 1, at: at(n), detail, card, price: 0, set: null })
  voices.heard(sim, [news(1, 'duel', { won: true, foe: 'The Craw Wurm' }, 'Giant Growth')])
  assert.deepEqual(voices.deeds.map(d => [d.kind, d.day, d.b.foe, d.b.card]), [['won', null, 'the Craw Wurm', 'Giant Growth']])
  beat(sim, foe)
  const town = towns(sim)[2]
  voices.heard(sim, [news(3, 'sold', { shop: town.id, coins: 90 }, 'Mox Pearl'), news(2, 'duel', { won: true, foe: foe.name }, 'Shock'), news(1, 'duel', { won: true, foe: 'The Craw Wurm' }, 'Giant Growth')])
  assert.deepEqual(voices.deeds.map(d => [d.kind, d.day, d.b.card]), [['won', null, 'Giant Growth'], ['won', 0, 'Shock'], ['sold', 0, 'Mox Pearl']])
  assert.ok(facts(sim, soulsIn(sim.world, towns(sim)[0].id)[1].id).some(f => f.lines === LINES.sold && f.b.town === town.name && f.b.keeper))
})

test('fifty days on, with much done, everybody has still something to say, and of all sorts', () => {
  const sim = fresh(), voices = voicesOf(sim)
  for (let i = 0; i < 25; i++) { beat(sim, roamer(sim), i % 3 > 0); sim.happen('fall', sim.player) }
  for (const [s, g] of [...holders(sim.world)].slice(0, 6)) { sim.beaten.add(postOf(g)); openPass(sim.world, s.id) }
  sim.released = 14
  wait(sim, 1)
  sim.day = 50
  for (const s of voices.deeds) if (s.day !== null) s.day = 49
  const sorts = new Set<readonly Line[]>()
  for (const t of sim.world.sites.filter(s => s.kind === 'town')) for (const s of soulsIn(sim.world, t.id)) {
    const l = voices.speak(sim, s)
    assert.ok(!/[{}]|undefined|NaN|the The/.test(l), l)
    for (const f of facts(sim, s.id)) sorts.add(f.lines)
  }
  assert.ok(sorts.size > 45, `${sorts.size}`)
})

test('what others know of is spoken of with the way to it, and not of what lies beyond a gate', () => {
  const sim = fresh(), t = towns(sim)[0], beyond = sim.world.sites.find(s => s.kind === 'town' && !towns(sim).includes(s))!
  SOURCES.push(() => [{ key: 'nook/1', says: ['There’s a cove, {way}.'], at: { x: t.ex + 30, y: t.ey } }, { key: 'nook/2', says: ['There’s a cave, {way}.'], at: { x: beyond.ex, y: beyond.ey } }])
  const me = soulsIn(sim.world, t.id)[1].id
  assert.ok(keys(sim, me).includes('nook/1') && !keys(sim, me).includes('nook/2'))
  assert.equal(facts(sim, me).find(f => f.key === 'nook/1')!.b.way, 'a short walk east of here')
  SOURCES.pop()
})

test('one creature is spoken of as one, whatever its card is called', () => {
  assert.deepEqual(['Grizzly Bears', 'Akroma, Angel of Wrath', 'Elves of Deep Shadow', 'Uninvited Llanowar Elves', 'The Craw Wurm', 'Nicol Bolas'].map(theFoe), ['the Grizzly Bear', 'Akroma', 'the Elf of Deep Shadow', 'the Uninvited Llanowar Elf', 'the Craw Wurm', 'Nicol Bolas'])
  assert.deepEqual(['Obsianus Golem', 'Savannah Lions', 'Draco'].map(aFoe), ['an Obsianus Golem', 'a Savannah Lion', 'Draco'])
  for (const k of ROSTER) assert.ok(!/(Lions|Bears|Elves|Bees|Mammoths|Beebles|Nomads)\b/.test(theFoe(k.name)), k.name)
})

test('the guardians speak of each other, of the fallen before the others, and always of somebody', () => {
  const sim = fresh()
  for (const g of GUARDIANS) {
    assert.ok(MINDS[g.key], g.key)
    for (const o of Object.keys(MINDS[g.key].of ?? {})) assert.ok(GUARDIANS.some(k => k.key === o), o)
    for (let n = 0; n < 5; n++) assert.ok(!/[{}]|undefined/.test(wordOn(sim, g, n)!))
  }
  const [a, b] = GUARDIANS
  sim.beaten.add(postOf(b))
  assert.ok(wordOn(sim, a, 0)!.includes(b.name))
})

test('people of a town say one thing after another when spoken to', () => {
  const sim = fresh()
  sim.enterTown(towns(sim)[0])
  const who = sim.actors.find(a => a.soul)!, heard = new Set<string>()
  sim.visit(who)
  until(sim, () => !!sim.speech, 25)
  for (let i = 0; i < 5; i++) { heard.add(sim.speech!.text); wait(sim, 0.5); sim.act() }
  assert.equal(heard.size, 5)
})
