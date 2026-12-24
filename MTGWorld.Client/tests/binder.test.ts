import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Kept, openingOf, pages, POCKETS, sectionOf, sought } from '../src/cards/binder.ts'

const card = (name: string, more: Partial<Kept> = {}): Kept => ({ name, count: 1, colors: [], types: ['Creature'], manaValue: 1, price: 10, rarity: 0, age: 0, ...more })
const some = [
  ...Array.from({ length: 11 }, (_, i) => card(`White ${String(i).padStart(2, '0')}`, { colors: ['W'], manaValue: 11 - i, price: i, age: i })),
  card('Sea Thing', { colors: ['U'], price: 99 }), card('Both', { colors: ['W', 'U'], age: 50 }), card('Dark Tower', { types: ['Land'] }), card('Cog', { types: ['Artifact'] }),
]

test('every card is in the binder once, nine to a page, whatever the order', () => {
  for (const order of ['name', 'cost', 'worth', 'newest'] as const) {
    const all = pages(some, order)
    assert.equal(all.length % 2, 0)
    assert.ok(all.every(p => p.cards.length === POCKETS))
    assert.deepEqual(all.flatMap(p => p.cards).filter(c => c).map(c => c!.name).sort(), some.map(c => c.name).sort())
  }
})

test('each section begins a page, and its tab opens the binder there', () => {
  const all = pages(some, 'name')
  for (const p of all) assert.ok(p.cards.every(c => !c || sectionOf(c) === p.section))
  assert.equal(openingOf(all, 0), 0)
  assert.equal(openingOf(all, 1), 1)
  assert.equal(openingOf(all, 3), null)
  assert.equal(sectionOf(card('x', { colors: ['G'], types: ['Artifact', 'Creature'] })), 4)
})

test('by worth the best is first, and by newest the last one got', () => {
  assert.equal(pages(some, 'worth')[0].cards[0]!.name, 'Sea Thing')
  assert.equal(pages(some, 'newest')[0].cards[0]!.age, 0)
  assert.equal(pages(some, 'cost')[0].cards[0]!.name, 'White 10')
})

test('an empty binder still opens', () => assert.equal(pages([], 'name').length, 2))

test('a search goes by the beginnings of words, without minding marks', () => {
  assert.ok(sought('lim', 'Lim-D\u00fbl\u2019s Vault', 'Instant', 'uncommon') && sought('dul vault', 'Lim-D\u00fbl\u2019s Vault', 'Instant', 'uncommon') && sought('limd', 'Limdul', '', ''))
  assert.ok(sought('goblin rare', 'Goblin King', 'Creature \u2014 Goblin', 'rare') && !sought('oblin', 'Goblin King', 'Creature \u2014 Goblin', 'rare'))
  assert.ok(sought('', 'Anything', '', ''))
})
