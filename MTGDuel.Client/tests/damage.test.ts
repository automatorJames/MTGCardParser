// Dividing a creature's damage among those it fights (src/duel/damage.ts), run with `npm test`.
import assert from 'node:assert/strict'
import test from 'node:test'
import { adjust, fillInOrder, moveTo, nearest, suggestedDivision, unassigned } from '../src/duel/damage.ts'

const share = (lethal: number, suggested: number, object = 0) => ({ object, lethal, suggested })

test('damage is given out in order: lethal to each before the next, the rest to the one it can’t kill', () => {
  assert.deepEqual(fillInOrder(5, [2, 4, 3], [0, 1, 2]), [2, 3, 0])
  assert.deepEqual(fillInOrder(5, [2, 4, 3], [2, 0, 1]), [2, 0, 3])
  assert.deepEqual(fillInOrder(5, [2, 4, 3], [1, 0, 2]), [1, 4, 0])
  assert.deepEqual(fillInOrder(1, [2, 4], [1, 0]), [0, 1])
  // Deathtouch: 1 is lethal to each.
  assert.deepEqual(fillInOrder(2, [1, 1, 1], [2, 0, 1]), [1, 0, 1])
  // More than enough: the last has the rest, so all of it is always assigned.
  assert.deepEqual(fillInOrder(9, [2, 4], [0, 1]), [2, 7])
})

test('it opens as suggested, those killed first', () => {
  assert.deepEqual(suggestedDivision([share(4, 2), share(4, 0), share(3, 3)]), { order: [2, 0, 1], amounts: [2, 0, 3] })
  // An order that would be filled the same way.
  assert.deepEqual(fillInOrder(5, [4, 4, 3], [2, 0, 1]), [2, 0, 3])
  // Nothing can be killed: as they came.
  assert.deepEqual(suggestedDivision([share(4, 2), share(3, 0)]).order, [0, 1])
})

test('moving one gives the damage out again in the new order, and nothing changes at the ends', () => {
  const shares = [share(2, 2), share(3, 1)]
  const start = suggestedDivision(shares)
  const swapped = moveTo(start, shares, 3, 0, 1)
  assert.deepEqual(swapped, { order: [1, 0], amounts: [0, 3] })
  assert.deepEqual(moveTo(swapped, shares, 3, 1, 0), start)
  assert.equal(moveTo(start, shares, 3, 0, -1), start)
  assert.equal(moveTo(start, shares, 3, 1, 5), start)
})

test('single points move freely, never below none nor above the total', () => {
  const start = suggestedDivision([share(2, 2), share(3, 1)])
  assert.equal(adjust(start, 3, 1, 1), start)
  const less = adjust(start, 3, 0, -1)
  assert.deepEqual(less.amounts, [1, 1])
  assert.equal(unassigned(less, 3), 1)
  const free = adjust(less, 3, 1, 1)
  assert.deepEqual(free.amounts, [1, 2])
  assert.equal(unassigned(free, 3), 0)
  const none = adjust(adjust(free, 3, 0, -1), 3, 0, -1)
  assert.deepEqual(none.amounts, [0, 2])
})

test('a dragged card goes to the nearest place', () => {
  const places = [{ x: 100, y: 50 }, { x: 300, y: 50 }, { x: 100, y: 350 }]
  assert.equal(nearest(places, 190, 60), 0)
  assert.equal(nearest(places, 210, 60), 1)
  assert.equal(nearest(places, 120, 220), 2)
})
