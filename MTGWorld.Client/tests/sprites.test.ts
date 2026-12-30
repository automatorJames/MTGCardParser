import assert from 'node:assert/strict'
import { test } from 'node:test'
import { MAN, paintCharacter, type View, WOMAN } from '../src/art/characters.ts'

test('the hero has eight different pictures for the eight ways to face, in every color and step', () => {
  const turn: [View, boolean][] = [['side', false], ['quarter', false], ['front', false], ['quarter', true], ['side', true], ['away', true], ['back', false], ['away', false]]
  for (const who of [MAN, WOMAN]) for (let color = 0; color < 5; color++) for (let step = 0; step < 4; step++) {
    const seen = new Set(turn.map(([view, left]) => { const p = paintCharacter('hero', color, view, step, left, false, who); return Buffer.from((left ? p.mirror() : p).data).toString('base64') }))
    assert.equal(seen.size, 8, `${who ? 'woman' : 'man'}, color ${color}, step ${step}`)
  }
})

test('the man and the woman of a color are told apart from every side', () => {
  for (let color = 0; color < 5; color++) for (const view of ['front', 'quarter', 'side', 'away', 'back'] as View[]) {
    const [a, b] = [MAN, WOMAN].map(who => Buffer.from(paintCharacter('hero', color, view, 0, false, false, who).data).toString('base64'))
    assert.notEqual(a, b, `color ${color}, ${view}`)
  }
})
