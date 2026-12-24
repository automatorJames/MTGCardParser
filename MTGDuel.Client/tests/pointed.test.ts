import assert from 'node:assert/strict'
import test from 'node:test'
import { pointedAt, raised } from '../src/duel/pointed.ts'
import type { StackItemView } from '../src/duel/types.ts'

const item = (id: number, object: number) => ({ id, targets: [{ object }] }) as unknown as StackItemView

test('the cards pointed at come to the top of their pile, the rest keep their order', () => {
  const pile = [1, 2, 3, 4].map((id) => ({ id }))
  assert.deepEqual(raised(pile, new Set([2])).map((x) => x.id), [1, 3, 4, 2])
  assert.deepEqual(raised(pile, new Set([3, 1])).map((x) => x.id), [2, 4, 1, 3])
  assert.equal(raised(pile, new Set()), pile)
})

test('arrows point from the top of the stack, unless another item or a log line is hovered', () => {
  const stack = [item(1, 10), item(2, 20)]
  assert.deepEqual(pointedAt(stack, null, null), [{ object: 20 }])
  assert.deepEqual(pointedAt(stack, 1, null), [{ object: 10 }])
  assert.deepEqual(pointedAt(stack, 1, { objects: [5], targets: [{ object: 30 }] as never }), [{ object: 30 }])
  assert.deepEqual(pointedAt([], null, null), [])
})
