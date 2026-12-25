import assert from 'node:assert/strict'
import { test } from 'node:test'
import { merged } from '../src/merged.ts'
import { EFFECTS } from '../src/sound/effects.ts'
import { NOISES } from '../src/sound/noises/index.ts'
import { makeSystems } from '../src/world/systems/index.ts'

test('no two noises and no two systems go by one name', () => {
  assert.ok(Object.keys(NOISES).length > 60)
  // The effects are asked first (sound.ts), so that a noise named as one of them would never be heard.
  assert.deepEqual(Object.keys(NOISES).filter(name => name in EFFECTS), [])
  const names = makeSystems().map(s => s.name)
  assert.equal(new Set(names).size, names.length)
  assert.throws(() => merged('hats', { bowler: 1 }, { cap: 1, bowler: 2 }), /two hats called bowler/)
})
