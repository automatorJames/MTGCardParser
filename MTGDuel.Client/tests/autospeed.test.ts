import assert from 'node:assert/strict'
import { test } from 'node:test'
import { AUTO_PAUSES, notch, speedText, USUAL_SPEED } from '../src/duel/autospeed.ts'

test('the slider goes from slow to no waiting at all, by way of the usual speed', () => {
  assert.deepEqual([...AUTO_PAUSES], [...AUTO_PAUSES].sort((a, b) => b - a))
  assert.equal(AUTO_PAUSES.at(-1), 0)
  assert.equal(AUTO_PAUSES[USUAL_SPEED], 700)
  assert.equal(speedText(AUTO_PAUSES.length - 1), 'As fast as the bots can play')
  assert.equal(speedText(USUAL_SPEED), '0.7 s for each move')
  assert.equal(speedText(5), '0.45 s for each move')
})

test('what the browser kept is only taken if it is a notch of the slider', () => {
  assert.equal(notch(0), 0)
  for (const odd of [undefined, null, 'fast', -1, 99, 1.5]) assert.equal(notch(odd), USUAL_SPEED)
})
