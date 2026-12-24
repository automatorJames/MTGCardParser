import assert from 'node:assert/strict'
import test from 'node:test'
import { cardTypes, graveyardCount } from '../src/duel/graveyard.ts'

test('a graveyard counts its cards and the card types among them', () => {
  const cards = [{ types: ['Artifact', 'Creature'] }, { types: ['Creature'] }, { types: ['Land'] }, { types: ['Enchantment', 'Creature'] }]
  assert.deepEqual(cardTypes(cards), ['Artifact', 'Creature', 'Enchantment', 'Land'])
  assert.equal(graveyardCount(cards), '4/4 types')
  assert.equal(graveyardCount([{ types: ['Land'] }, { types: ['Land'] }]), '2/1 type')
  assert.equal(graveyardCount([{}]), '1/0 types')
})
