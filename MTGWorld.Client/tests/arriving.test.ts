import assert from 'node:assert/strict'
import { test } from 'node:test'
import { arrived, aside, queue } from '../src/cards/arriving.ts'

test('of every card that comes it is said in one sentence how it came', () => {
  const found = (from: string | null) => arrived('Spell Blast', { how: 'found', from })
  assert.equal(found('a courier'), 'The courier dropped Spell Blast.')
  assert.equal(found('under Nana, who was lying on it'), 'Nana was lying on a card: Spell Blast.')
  assert.equal(found('a chest'), 'You found Spell Blast in a chest.')
  assert.equal(found(null), 'You found Spell Blast.')
  assert.equal(arrived('Spell Blast', undefined), 'You found Spell Blast.')
  assert.equal(arrived('Spell Blast', { how: 'won', from: 'the Llanowar Elves' }), 'You won Spell Blast from the Llanowar Elves.')
})

test('cards that come together wait for one another, and one that was wished for as well is shown once', () => {
  const a = { n: 1, card: 'Spell Blast', coins: 3 }, b = { n: 2, card: 'Fog', coins: 0 }, wish = { n: 3, card: 'Fog', coins: 0, line: 'Your wish came true.' }
  assert.deepEqual(queue(queue([], a), b), [a, b])
  assert.deepEqual(queue([a, b], wish), [a, { ...b, line: wish.line }])
  assert.equal(queue([a], { ...a, n: 4 }).length, 2)
})

test('what was in the newest chest takes the place of what is still to be shown of those before it, and of nothing else', () => {
  const won = { n: 1, card: 'Fog', coins: 0 }, old = [2, 3].map(n => ({ n, card: `Old ${n}`, coins: 0, chest: 'castle/7/0' })), one = { n: 4, card: 'Mox Jet', coins: 5, chest: 'castle/7/1' }, two = { ...one, n: 5, card: 'Shivan Dragon' }
  assert.deepEqual(queue(old, one), [one])
  assert.deepEqual(queue(queue([won, ...old], one), two), [won, one, two], 'all of one chest is shown, and what came another way')
  assert.deepEqual(queue(old, won), [...old, won])
  assert.deepEqual(aside([won, ...old], 'castle/7/2'), [won], 'also for one with no card in it')
})
