// The keywords a card is marked as having gained (src/duel/keywords.ts), run with `npm test`.
import assert from 'node:assert/strict'
import test from 'node:test'
import { buffLabel, gainedKeywords } from '../src/duel/keywords.ts'

test('power and toughness given read as a card prints them', () => {
  assert.deepEqual([[5, 0], [2, 2], [-2, 0], [0, -1], [3, -3]].map(([power, toughness]) => buffLabel({ power, toughness })), ['+5/+0', '+2/+2', '-2/-0', '-0/-1', '+3/-3'])
})

test('a keyword the printed text lacks is gained; one it prints is not', () => {
  // Dashing Bloodsucker given indestructible by Hardened Escort.
  assert.deepEqual(gainedKeywords(['Flying', 'Indestructible'], 'Flying\nWhenever this creature attacks, it gets +2/+0.', 'Battlefield'), ['Indestructible'])
  assert.deepEqual(gainedKeywords(['Flying', 'Vigilance'], 'Flying, vigilance', 'Battlefield'), [])
})

test('a keyword the engine calls by one word is said as cards print it', () => {
  // White Knight, whose own words had been marked on it as "FirstStrike" and "ProtectionFromBlack".
  const text = "First strike (This creature deals combat damage before creatures without first strike.)\nProtection from black (This creature can't be blocked, targeted, dealt damage, or enchanted by anything black.)"
  assert.deepEqual(gainedKeywords(['FirstStrike', 'ProtectionFromBlack'], text, 'Battlefield'), [])
  assert.deepEqual(gainedKeywords(['FirstStrike'], 'Flying', 'Battlefield'), ['First strike'])
  // Red Ward gives one protection, not two.
  assert.deepEqual(gainedKeywords(['Protection', 'Protection from red'], 'Flying', 'Battlefield'), ['Protection from red'])
})

test('a keyword with a cost or a quality is printed when its line starts with it', () => {
  assert.deepEqual(gainedKeywords(['Ward {2}', 'Kicker {R}'], 'Kicker {R} (You may pay an additional {R} as you cast this spell.)\nWard {2}', 'Battlefield'), [])
  assert.deepEqual(gainedKeywords(['Protection from red'], 'Protection from red', 'Battlefield'), [])
})

test('reminder text and other lines that merely mention a keyword do not count as printing it', () => {
  assert.deepEqual(gainedKeywords(['Flying'], 'Another target creature gains flying until end of turn.', 'Battlefield'), ['Flying'])
})

test('nothing is marked off the battlefield or without printed text', () => {
  assert.deepEqual(gainedKeywords(['Haste'], 'Flying', 'Hand'), [])
  assert.deepEqual(gainedKeywords(['Haste'], undefined, 'Battlefield'), [])
})

test('keywords that work only from another zone are not marked on a permanent', () => {
  // Slavering Branchsnapper: the engine calls Forestcycling "Typecycling".
  assert.deepEqual(gainedKeywords(['Trample', 'Typecycling'], 'Trample\nForestcycling {2}', 'Battlefield'), [])
  assert.deepEqual(gainedKeywords(['Flashback {1}{R}', 'Haste'], 'Flying', 'Battlefield'), ['Haste'])
})
