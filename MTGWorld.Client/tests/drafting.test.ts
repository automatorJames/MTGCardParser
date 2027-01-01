import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { test } from 'node:test'
import { drafter, drafters } from '../src/draft/cast.ts'
import { byColor, byCost, entries, landsFor, type Laid, made, size, today } from '../src/draft/piles.ts'
import { cardsIn, PACKS } from '../src/draft/wrapper.ts'
import { SET_NAMES } from '../src/world/mobs.ts'

const card = (at: number, name: string, colors = '', manaValue = 0, types = 'Creature'): Laid => ({ at, name, colors: [...colors], types: types.split(' '), manaValue })
const POOL = [card(0, 'Hill Giant', 'R', 4), card(1, 'Lightning Bolt', 'R', 1, 'Instant'), card(2, 'Sol Ring', '', 1, 'Artifact'), card(3, 'Hill Giant', 'R', 4), card(4, 'Craw Wurm', 'G', 6), card(5, 'Badlands', '', 0, 'Land'), card(6, 'Scaled Wurm', 'G', 8), card(7, 'Fireball', 'R', 1, 'Sorcery'), card(8, 'Mox Ruby', '', 0, 'Artifact')]

test('a pool is laid by color, and in each pile by cost, with every card in one', () => {
  const piles = byColor(POOL)
  assert.deepEqual(piles.map(p => p.section), [3, 4, 6, 7])
  assert.deepEqual(piles[0].cards.map(c => c.at), [7, 1, 0, 3])
  assert.equal(piles.reduce((n, p) => n + p.cards.length, 0), POOL.length)
})

test('a deck is laid by cost, with its creatures before the rest and lands last', () => {
  assert.deepEqual(byCost(POOL).map(p => p.map(c => c.at)), [[8, 7, 1, 2], [], [], [0, 3], [], [4, 6], [5]])
})

test('a deck in the making comes back from its list as it was', () => {
  const list = [{ name: 'Hill Giant', count: 1 }, { name: 'Badlands', count: 1 }, { name: 'Mountain', count: 9 }, { name: 'Forest', count: 8 }], m = made(POOL, list)
  assert.deepEqual([[...m.chosen], m.lands, size(m)], [[0, 5], [0, 0, 0, 9, 8], 19])
  assert.deepEqual(entries(POOL, m).sort((a, b) => (a.name < b.name ? -1 : 1)), list.toSorted((a, b) => (a.name < b.name ? -1 : 1)))
  // Of two alike either may be left out; the list only counts them.
  assert.deepEqual(entries(POOL, { chosen: new Set([0, 3]), lands: [0, 0, 0, 0, 0] }), [{ name: 'Hill Giant', count: 2 }])
})

test('basic lands are shared out by what the spells ask for', () => {
  assert.deepEqual(landsFor(['{1}{G}{G}', '{G}', '{2}{R}'], 16), [0, 0, 0, 4, 12])
  // Even a color that is only touched has a land.
  assert.deepEqual(landsFor([...Array(30).fill('{U}'), '{5}{B}'], 17), [0, 16, 1, 0, 0])
  for (const [costs, n] of [[['{W}', '{U}', '{B}', '{R}', '{G}'], 3], [['{3}'], 17], [[], 17], [['{W/B}{B}', '{X}{R}'], 17], [['{W}'], -4]] as const) assert.equal(landsFor(costs, n).reduce((a, b) => a + b, 0), Math.max(0, n))
})

test('a town drafts the newest set every day, and with it others that come and go', () => {
  assert.deepEqual(today(['lea'], 3, 9), ['lea'])
  const sets = ['ice', 'fem', 'drk', 'leg', 'atq', 'arn', 'lea'], seen = new Set<string>()
  for (let day = 0; day < 40; day++) {
    const some = today(sets, 5, day)
    assert.deepEqual([some[0], some.length, new Set(some).size], ['ice', 3, 3])
    assert.deepEqual(some, today(sets, 5, day))
    for (const s of some) seen.add(s)
  }
  assert.equal(seen.size, sets.length)
})

test('everyone the server may seat has a face and words', () => {
  const server = readFileSync(new URL('../../MTGWorld.Server/Draft/Drafters.cs', import.meta.url), 'utf8')
  const names = [...server.matchAll(/^ {8}new\("([^"]+)", \d, "[a-z]+", \d,/gm)].map(m => m[1])
  assert.equal(names.length, 22)
  assert.deepEqual(names.toSorted(), drafters.toSorted())
  assert.equal(new Set(drafters.map(n => `${drafter(n).region}/${drafter(n).variant}`)).size, drafters.length)
  for (const n of drafters) { const d = drafter(n); assert.ok(d.glad.length > 1 && d.sad.length > 1 && [...d.glad, ...d.sad, d.hello, d.won, d.lost].every(s => s && s.length < 90), n) }
})

test('every set has a wrapper of its own', () => {
  const sets = JSON.parse(readFileSync(new URL('../../MTGWorld.Server/Calendar/sets.json', import.meta.url), 'utf8')) as unknown
  const text = JSON.stringify(sets)
  assert.equal(Object.keys(PACKS).length, SET_NAMES.length)
  for (const [code, p] of Object.entries(PACKS)) {
    assert.ok(text.includes(`"${code}"`), code)
    assert.ok(text.includes(JSON.stringify(p.card).slice(1, -1)), `${code}: ${p.card}`)
    assert.ok(p.emblem.length === 9 && p.emblem.every(r => r.length === 9), `${code}: ${p.emblem.map(r => r.length)}`)
  }
  assert.equal(new Set(Object.values(PACKS).map(p => p.emblem.join())).size, SET_NAMES.length)
})

test('a pack has as many cards on its wrapper as are in it', () => {
  const sheets = JSON.parse(readFileSync(new URL('../../MTGWorld.Server/Calendar/sheets.json', import.meta.url), 'utf8')) as { code: string; pack?: number[]; layouts?: { slots: Record<string, number> }[] }[]
  assert.ok(sheets.length >= SET_NAMES.length)
  for (const s of sheets) for (const pack of s.pack ? [s.pack] : s.layouts!.map(x => Object.values(x.slots))) assert.equal(cardsIn(s.code), pack.reduce((a, b) => a + b), s.code)
})
