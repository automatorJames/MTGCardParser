import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { Mine } from '../src/cards/hooks.ts'
import { ALL, flip, layOut, type Sift, sifted } from '../src/cards/shelf.ts'
import type { Copy } from '../src/cards/world.ts'

let id = 0
const copy = (worth: number, set = 'lea'): Copy => ({ id: ++id, set, worth, stored: false } as Copy)
const card = (name: string, copies: Copy[], more: Partial<Mine> = {}): Mine => ({ name, copies, count: copies.length, colors: [], types: ['Creature'], rarity: 0, carried: 0, used: 0, ...more } as Mine)
const mine = [
  card('Bolt', [copy(10), copy(12), copy(14, 'leb')], { colors: ['R'], types: ['Instant'], carried: 1, used: 2 }),
  card('Angel', [copy(90)], { colors: ['W'], rarity: 1 }),
  card('Legend', [copy(50, 'leg')], { colors: ['W', 'U'], rarity: 2 }),
  card('Golem', [copy(5)], { types: ['Artifact', 'Creature'], carried: 1, used: 1 }),
]
const hand = (all: Copy[]) => [...all].sort((a, b) => a.worth - b.worth)
const names = (s: Partial<Sift> = {}, words = '') => layOut(mine, { ...ALL, ...s }, hand, c => c.worth, c => c.name.startsWith(words)).map(p => p.card.name)

test('what the decks need isn’t laid out unless one asks for it, and of a card there are more of, only what is left', () => {
  assert.deepEqual(names(), ['Angel', 'Legend', 'Bolt'])
  const bolts = (s: Partial<Sift>) => layOut(mine, { ...ALL, ...s }, hand, c => c.worth, c => c.name === 'Bolt')[0].copies.map(c => c.worth)
  assert.deepEqual(bolts({}), [10])
  assert.deepEqual(bolts({ inDecks: true }), [10, 12, 14])
  assert.deepEqual(names({ inDecks: true }), ['Angel', 'Legend', 'Bolt', 'Golem'])
})

test('it is by what it brings, or by the alphabet', () => {
  assert.deepEqual(names({ inDecks: true, order: 'name' }), ['Angel', 'Bolt', 'Golem', 'Legend'])
})

test('by set, rarity, kind and color: one of each group is enough, but every group counts', () => {
  assert.deepEqual(names({ set: 'leg' }), ['Legend'])
  assert.deepEqual(layOut(mine, { ...ALL, set: 'leb' }, hand, c => c.worth, () => true).map(p => p.low.worth), [14])
  assert.deepEqual(names({ rarities: [1, 2] }), ['Angel', 'Legend'])
  assert.deepEqual(names({ hues: ['U'] }), ['Legend'])
  assert.deepEqual(names({ hues: ['C'], inDecks: true }), ['Golem'])
  assert.deepEqual(names({ kinds: ['Artifact', 'Instant'], inDecks: true }), ['Bolt', 'Golem'])
  assert.deepEqual(names({ kinds: ['Creature'], hues: ['W'], rarities: [2] }), ['Legend'])
  assert.deepEqual(names({}, 'Bo'), ['Bolt'])
  assert.equal(sifted(ALL), false)
  assert.equal(sifted({ ...ALL, inDecks: true, order: 'name' }), false)
  assert.equal(sifted({ ...ALL, hues: flip(ALL.hues, 'W') }), true)
  assert.deepEqual(flip(['a', 'b'], 'a'), ['b'])
})
