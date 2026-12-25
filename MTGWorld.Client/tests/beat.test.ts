import assert from 'node:assert/strict'
import { test } from 'node:test'
import { halvesNow, keepTime } from '../src/beat.ts'

test('figures on a screen keep to the music while there is any, and to a time of their own when there is none', () => {
  const alone = halvesNow()
  assert.ok(alone >= 0 && Math.abs(alone - (performance.now() / 1000) * (100 / 30)) < 1)
  const stop = keepTime(() => ({ at: 41.25 }) as never)
  assert.equal(halvesNow(), 41.25)
  // An older game's sound going away doesn't stop the newer one's.
  const newer = keepTime(() => ({ at: 7 }) as never)
  stop()
  assert.equal(halvesNow(), 7)
  newer()
  assert.ok(halvesNow() !== 7)
})
