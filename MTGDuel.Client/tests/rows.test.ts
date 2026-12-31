import assert from 'node:assert/strict'
import { test } from 'node:test'
import { evenRows } from '../src/duel/rows.ts'

test('rows of cards are as few as will do and as even as can be, the longer ones first', () => {
  assert.deepEqual(evenRows(9, 8), [5, 4])
  assert.deepEqual(evenRows(15, 14), [8, 7])
  assert.deepEqual(evenRows(13, 4), [4, 3, 3, 3])
  assert.deepEqual(evenRows(22, 8), [8, 7, 7])
  assert.deepEqual(evenRows(8, 8), [8])
  assert.deepEqual(evenRows(0, 8), [])
  // Not even one fits.
  assert.deepEqual(evenRows(2, 0.4), [1, 1])
  for (let n = 1; n < 130; n++) for (let most = 1; most < 20; most++) {
    const rows = evenRows(n, most)
    assert.equal(rows.reduce((a, b) => a + b), n)
    assert.equal(rows.length, Math.ceil(n / most))
    assert.ok(rows[0] <= most && rows[0] - rows.at(-1)! <= 1, `${n} in rows of ${most}: ${rows}`)
  }
})
