import assert from 'node:assert/strict'
import test from 'node:test'
import { makeRoom, type Placed } from '../src/duel/align.ts'

const apart = (cards: Placed[], at: number[], gap = 8) => {
  const order = cards.map((c, i) => ({ left: at[i], right: at[i] + c.width })).sort((a, b) => a.left - b.left)
  order.slice(1).forEach((c, i) => assert.ok(c.left + 0.5 >= order[i].right + gap, `${JSON.stringify(order)}`))
}

test('a card in the way of a blocker moves aside, to the nearest free space', () => {
  // Tunnel Surveyor and its Glimmer: the Surveyor goes where the Glimmer lies.
  const cards = [{ left: 346, width: 100, wanted: 440 }, { left: 454, width: 100 }]
  const at = makeRoom(cards, 0, 900, 8)
  assert.equal(at[0], 440)
  assert.equal(at[1], 548)
  apart(cards, at)
})

test('cards not in the way stay, and without blocks nothing moves', () => {
  const row = [{ left: 0, width: 100 }, { left: 108, width: 100 }, { left: 216, width: 100 }]
  assert.deepEqual(makeRoom(row, 0, 900, 8), [0, 108, 216])
  assert.deepEqual(makeRoom([{ ...row[0], wanted: 500 }, row[1], row[2]], 0, 900, 8), [500, 108, 216])
})

test('blockers of attackers close together stand side by side', () => {
  const cards = [{ left: 0, width: 100, wanted: 300 }, { left: 108, width: 100, wanted: 340 }, { left: 216, width: 100 }]
  const at = makeRoom(cards, 0, 900, 8)
  apart(cards, at)
})

test('in a full row all of them move up, none covered and none outside', () => {
  const cards = Array.from({ length: 8 }, (_, i): Placed => ({ left: i * 108, width: 100, wanted: i === 0 ? 390 : undefined }))
  const at = makeRoom(cards, 0, 860, 8)
  apart(cards, at)
  assert.ok(Math.min(...at) >= 0 && Math.max(...at) + 100 <= 860)
})
