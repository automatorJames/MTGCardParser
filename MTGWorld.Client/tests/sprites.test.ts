import assert from 'node:assert/strict'
import { test } from 'node:test'
import { paintCharacter, type View } from '../src/art/characters.ts'

test('the hero has eight different pictures for the eight ways to face, in every color and step', () => {
  const turn: [View, boolean][] = [['side', false], ['quarter', false], ['front', false], ['quarter', true], ['side', true], ['away', true], ['back', false], ['away', false]]
  for (let color = 0; color < 5; color++) for (let step = 0; step < 4; step++) {
    const seen = new Set(turn.map(([view, left]) => { const p = paintCharacter('hero', color, view, step, left); return Buffer.from((left ? p.mirror() : p).data).toString('base64') }))
    assert.equal(seen.size, 8, `color ${color}, step ${step}`)
  }
})
