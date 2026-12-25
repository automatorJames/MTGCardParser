// Deck groups' pure logic (src/decks/groups.ts).
import assert from 'node:assert/strict'
import test from 'node:test'
import { inGroup, matches } from '../src/decks/groups.ts'

const curated = { id: 'a', name: 'DSK Curated B/G Delirium', setName: 'Duskmourn: House of Horror', tags: ['custom'] }
const pauper = { id: 'b', name: 'Pauper Affinity 919152', setName: null, tags: ['netdeck', 'format:pauper', 'bot-playtest'] }

test('every word of a filter has to be somewhere in the name, set or tags', () => {
  assert.ok(matches(curated, ''))
  assert.ok(matches(curated, 'curated dsk'))
  assert.ok(matches(curated, 'HORROR delirium'))
  assert.ok(!matches(curated, 'dsk rooms'))
  assert.ok(matches(pauper, 'netdeck affinity'))
})

test('a word after a minus leaves out what has it', () => {
  assert.ok(!matches(pauper, '-bot-playtest'))
  assert.ok(matches(curated, 'dsk -rooms'))
  // A minus just typed leaves nothing out yet.
  assert.ok(matches(curated, 'dsk -'))
})

test('a group narrows the decks to its own; no group, all of them', () => {
  assert.deepEqual(inGroup([curated, pauper], { id: 'g', name: 'DSK', deckIds: ['a', 'gone'] }), [curated])
  assert.deepEqual(inGroup([curated, pauper], null), [curated, pauper])
})
