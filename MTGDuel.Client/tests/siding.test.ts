import assert from 'node:assert/strict'
import { test } from 'node:test'
import { kindsOf, manaValue, moved, pileOf, total, typesOf } from '../src/duel/siding.ts'

test('a mana cost comes to what the rules say', () => {
  for (const [cost, value] of [['{2}{U}{U}', 4], ['', 0], ['{X}{R}', 1], ['{2/W}{2/W}', 4], ['{W/U}{G/P}', 2], ['{10}', 10], ['{1}{R} // {3}{U}', 2]] as const) assert.equal(manaValue(cost), value, cost)
})

test('cards are counted by kind, a creature before anything else it is', () => {
  const line = (l: string, count = 1) => ({ types: typesOf(l), count })
  assert.deepEqual(kindsOf([line('Artifact Creature \u2014 Golem', 2), line('Creature \u2014 Bear'), line('Instant'), line('Legendary Enchantment', 4), line('Basic Land \u2014 Forest', 17), line('Land Creature \u2014 Forest Dryad')]),
    ['3 creatures', '1 instant', '4 enchantments', '18 lands'])
  assert.deepEqual(kindsOf([]), [])
})

test('a card lies in the pile of its cost, and a land with the lands', () => {
  assert.deepEqual([0, 1, 2, 5, 6, 12].map((v) => pileOf(['Creature'], v)), [0, 0, 1, 4, 5, 5])
  assert.equal(pileOf(['Land'], 0), 6)
})

test('a copy moved keeps the cards the same altogether', () => {
  const deck = [{ name: 'Bears', count: 2 }, { name: 'Bolt', count: 1 }], side = [{ name: 'Bears', count: 1 }]
  const [a, b] = moved('Bears', deck, side)
  assert.deepEqual([a, b], [[{ name: 'Bears', count: 1 }, { name: 'Bolt', count: 1 }], [{ name: 'Bears', count: 2 }]])
  const [c, d] = moved('Bolt', a, b)
  assert.deepEqual([c, d], [[{ name: 'Bears', count: 1 }], [{ name: 'Bears', count: 2 }, { name: 'Bolt', count: 1 }]])
  assert.deepEqual(moved('Bolt', c, d), [c, d])
  assert.equal(total(c) + total(d), 4)
})
