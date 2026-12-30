import assert from 'node:assert/strict'
import { test } from 'node:test'
import { kept, LEAST, MOST, widthOf } from '../src/cards/size.ts'

test('cards are as large as was chosen, if there is room, and as usual until then', () => {
  assert.equal(widthOf(0, 131, 500), 131)
  assert.equal(widthOf(240, 131, 500), 240)
  assert.equal(widthOf(400, 131, 320), 320)
  assert.equal(widthOf(200, 131, 40), LEAST)
})

test('nothing is kept that is no size', () => {
  for (const said of [null, '', 'large', 'NaN', '-5', String(LEAST - 1), String(MOST + 1), 'Infinity']) assert.equal(kept(said), 0)
  assert.equal(kept('215'), 215)
})
