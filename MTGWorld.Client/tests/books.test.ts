import assert from 'node:assert/strict'
import { test } from 'node:test'
import { again, type Album, filled, leaves, needed, pageOf, plain, slots, tabs, toward, waiting } from '../src/books/album.ts'
import { carriers, distance, type DuelRow, entries, gait, type Guide, summary } from '../src/books/creatures.ts'
import type { Copy } from '../src/cards/world.ts'
import { ROSTER, SET_NAMES } from '../src/world/mobs.ts'
import { Sim, type Snapshot } from '../src/world/sim.ts'
import { travelsOf } from '../src/world/systems/travels.ts'
import { worldSeven } from './field.ts'

let id = 0
const copy = (set: string, more: Partial<Copy> = {}): Copy => ({ id: ++id, set, foil: false, fake: false, wear: 0, grade: 'Mint', worth: 10, stored: false, sleeve: 0, sleeveLeft: 0, how: 'found', from: null, got: '', played: 0, won: 0, ...more })
const prize = (key: string) => ({ key, coins: 10, packs: 0, card: null })
const set = (key: string, code: string, n: number, also: string[] = []) => ({
  key, name: key, code, also, released: '1993-08-05', cards: Array.from({ length: n }, (_, i) => ({ name: `Card ${i}`, rarity: i % 3 })),
  prizes: [...Array.from({ length: Math.ceil(n / 9) }, (_, i) => prize(`page/${key}/${i + 1}`)), ...['commons', 'uncommons', 'rares', 'set'].map(k => prize(`${k}/${key}`))],
})
const album: Album = { sets: [set('alpha', 'lea', 20, ['leb']), set('arabian', 'arn', 9)], more: 28, rounds: [{ key: 'clean', percent: 25, packs: 0, allPacks: 2 }, { key: 'won', percent: 100, packs: 1, allPacks: 4 }, { key: 'foil', percent: 150, packs: 2, allPacks: 10 }], press: 8 }

test('a copy lies in the pocket of its own set, and what fits nowhere is loose', () => {
  const { sets, loose } = slots(album, [{ name: 'Card 0', copies: [copy('lea'), copy('leb'), copy('arn')] }, { name: 'Elsewhere', copies: [copy('xyz')] }, { name: 'Card 1', copies: [copy('arn')] }])
  assert.deepEqual([sets[0][0].copies.length, sets[1][0].copies.length, sets[0][0].other.length], [2, 1, 1])
  assert.deepEqual([sets[0][1].copies.length, sets[0][1].other.length], [0, 1], 'one from another set is missing here')
  assert.deepEqual(loose.map(s => [s.name, s.copies.length]), [['Elsewhere', 1]])
  assert.deepEqual([filled(sets[0]), filled(sets[1])], [[1, 20], [2, 9]])
})

test('each set begins on the left, its cards nine to a page, and every page is there once', () => {
  const { sets, loose } = slots(album, [{ name: 'Elsewhere', copies: [copy('xyz')] }]), all = leaves(sets, loose)
  assert.equal(all.length % 2, 0)
  all.forEach((l, i) => { if (l.kind === 'title') assert.equal(i % 2, 0) })
  const names = all.flatMap(l => (l.kind === 'pockets' && l.set?.key === 'alpha' ? l.slots.flatMap(s => (s ? [s.no] : [])) : []))
  assert.deepEqual(names, Array.from({ length: 20 }, (_, i) => i + 1))
  assert.ok(all.some(l => l.kind === 'pockets' && !l.set && l.slots[0]?.name === 'Elsewhere'))
  assert.equal(leaves(slots(album, []).sets, []).at(-1)!.kind !== 'front', true)
  assert.equal(plain([]).length, 2)
})

test('a prize waits as soon as all it is for is there, until it has been had', () => {
  const some = (n: number) => slots(album, Array.from({ length: n }, (_, i) => ({ name: `Card ${i}`, copies: [copy('lea')] }))).sets, keys = (n: number, had: string[] = []) => waiting(album, some(n), new Set(had)).map(p => p.key)
  assert.deepEqual(keys(8), [])
  assert.deepEqual(keys(9), ['page/alpha/1'])
  assert.deepEqual(keys(9, ['page/alpha/1', 'clean/alpha/1']), [])
  assert.deepEqual(keys(20), ['page/alpha/1', 'page/alpha/2', 'page/alpha/3', 'commons/alpha', 'uncommons/alpha', 'rares/alpha', 'set/alpha'])
  const all = leaves(some(20), []), page = all[pageOf(all, prize('page/alpha/3'))]
  assert.ok(page.kind === 'pockets' && page.n === 3 && page.set?.key === 'alpha')
  assert.equal(all[pageOf(all, prize('rares/arabian'))].kind, 'title')
  assert.equal(needed(prize('page/alpha/3'), some(0)[0]).length, 2)
})

test('a page that has been full goes round again, with copies of a sort', () => {
  const laid = (more: Partial<Copy>[]) => slots(album, Array.from({ length: 9 }, (_, i) => ({ name: `Card ${i}`, copies: more.map(m => copy('leb', m)) }))).sets, had = new Set(['page/alpha/1']), keys = (more: Partial<Copy>[]) => waiting(album, laid(more), had).map(p => p.key)
  assert.deepEqual(again(album, album.sets[0], new Set(), 1), [], 'nothing before the first prize')
  assert.deepEqual(again(album, album.sets[0], had, 1).map(p => [p.key, p.coins, p.packs]), [['clean/alpha/1', 2, 0], ['won/alpha/1', 10, 1], ['foil/alpha/1', 15, 2]])
  assert.deepEqual(keys([{ wear: 40 }]), [])
  assert.deepEqual(keys([{ wear: 14 }]), ['clean/alpha/1'])
  assert.deepEqual(keys([{ wear: 40, how: 'won' }, { foil: true, wear: 60 }]), ['won/alpha/1', 'foil/alpha/1'])
  const all = laid([{ how: 'won' }]), whole = again(album, album.sets[0], new Set(['set/alpha']))
  assert.deepEqual(whole.map(p => [p.key, p.packs]), [['clean/alpha/all', 2], ['won/alpha/all', 4], ['foil/alpha/all', 10]])
  assert.deepEqual(toward(whole[1], all[0]), [9, 20])
  const pages = leaves(all, [])
  assert.equal(pages[pageOf(pages, whole[1])].kind, 'title')
  assert.equal(pages[pageOf(pages, again(album, album.sets[0], had, 1)[1])].kind, 'pockets')
})

test('the tabs open a set where a color begins', () => {
  const all = leaves(slots(album, []).sets, [])
  const at = tabs(all, album.sets[0], n => ({ colors: Number(n.slice(5)) < 10 ? ['W'] : ['U'], types: [] }))
  assert.deepEqual([at[0], at[1], at[2]], [3, 4, null])
})

const duel = (creature: string, won: boolean | null, more: Partial<DuelRow> = {}): DuelRow => ({ creature, foe: `the ${creature}`, strength: 1, won, turns: 5, deck: null, place: null, card: null, at: '2026-12-25T00:00:00Z', ...more })
const guide = (duels: DuelRow[]): Guide => ({ began: '', duels, decks: [{ creature: 'Craw Wurm', name: 'Long', of: 40, cards: [{ name: 'Fog', count: 1 }] }], coins: [], counts: [], drafts: [] })

test('the guide has every creature that is out, and only counts those met in person', () => {
  const all = entries(guide([duel('Craw Wurm', true, { card: 'Fog' }), duel('Craw Wurm', false, { card: 'Forest Thing' }), duel('Craw Wurm', null), duel('Craw Wurm', true, { foe: 'the Rubble Rat' }), duel('Craw Wurm', true, { foe: null, card: 'Fog' })]), 0)
  assert.equal(all.length, ROSTER.filter(k => k.set === 'Alpha').length)
  const e = all.find(x => x.creature.name === 'Craw Wurm')!
  assert.deepEqual([e.met, e.won, e.lost, [...e.took], [...e.gave], e.deck?.name], [4, 2, 1, [['Fog', 2]], [['Forest Thing', 1]], 'Long'])
  assert.ok(all.every(x => x === e || x.met === 0))
  assert.equal(entries(guide([]), SET_NAMES.length).length, ROSTER.length)
  // Akroma, Angel of Wrath is called Akroma to her face.
  const long = ROSTER.find(k => k.name.includes(', '))!
  assert.equal(entries(guide([duel(long.name, true, { foe: long.name.split(', ')[0] })]), SET_NAMES.length).find(x => x.creature.name === long.name)!.met, 1)
  assert.deepEqual(carriers(guide([])).get('Fog'), ['Craw Wurm'])
  assert.ok(ROSTER.every(k => /^[A-Z].*\.$/.test(gait(k)) && !gait(k).includes('undefined')))
})

test('the records count streaks, colors, strengths and the best win', () => {
  const s = summary([duel('Craw Wurm', true, { strength: 3 }), duel('Craw Wurm', true, { strength: 3, turns: 4 }), duel('Shivan Dragon', false, { strength: 5 }), duel('Grizzly Bears', null), duel('Grizzly Bears', true)])
  assert.deepEqual([s.duels, s.won, s.lost, s.drawn, s.streak, s.longest], [5, 3, 1, 1, 1, 2])
  assert.deepEqual([s.colors.get(4), s.colors.get(3), s.colors.get(0)], [[3, 3], [0, 1], [0, 0]])
  assert.deepEqual([s.strengths[2], s.strengths[4], s.best?.turns], [[2, 2], [0, 1], 4])
  assert.equal(summary([]).best, null)
  assert.deepEqual([distance(12.4), distance(1760), distance(1760 * 1234)], ['12 yards', '1.0 miles', '1,234 miles'])
})

test('the ground gone over, the jumps and the towns are counted and remembered, and being put somewhere is no walk', () => {
  const sim = new Sim(7, 1, worldSeven()), town = sim.world.sites.find(s => s.kind === 'town')!, count = () => travelsOf(sim).count
  sim.peace(true)
  for (let i = 0; i < 60; i++) sim.step(1 / 60, { x: 0, y: 1 })
  const far = count().far
  assert.ok(far > 1 && far < 6, `${far}`)
  sim.teleport(town.ex, town.ey + 1)
  sim.step(1 / 60, { x: 0, y: 0 })
  assert.ok(count().far - far < 0.5)
  sim.jump()
  for (let i = 0; i < 90; i++) sim.step(1 / 60, { x: 0, y: 0 })
  assert.deepEqual([count().jumps, count().row], [1, 1])
  sim.enterTown(town); sim.leave(); sim.enterTown(town)
  assert.deepEqual(count().towns, [town.id])
  const next = new Sim(7, 1, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) as Snapshot })
  assert.deepEqual([travelsOf(next).count.jumps, travelsOf(next).count.towns], [1, [town.id]])
  assert.ok(Math.abs(travelsOf(next).count.far - count().far) < 1)
})
