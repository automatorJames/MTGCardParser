import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { SeatView } from '@duel/duel'
import { how } from '../src/cards/ending.ts'

const table = (mine: object, theirs: object) => ({ viewer: 1, players: [{ id: 0, life: 9, poison: 0, libraryCount: 20, ...theirs }, { id: 1, life: 9, poison: 0, libraryCount: 20, ...mine }] }) as unknown as SeatView

test('how a duel ended is told as one would tell it', () => {
  assert.equal(how(true, 'The Grizzly Bears', 11, table({}, { life: -2 })), 'The Grizzly Bears ran out of life on turn 11.')
  assert.equal(how(false, 'The Grizzly Bears', 4, table({ libraryCount: 0 }, {})), 'You ran out of cards on turn 4.')
  assert.equal(how(false, 'The Grizzly Bears', 4, table({ poison: 10 }, {})), 'The poison got you on turn 4.')
  assert.equal(how(true, 'The Grizzly Bears', 4, table({}, {})), 'The Grizzly Bears had enough on turn 4.')
  assert.equal(how(null, 'The Grizzly Bears', 0, null), 'You both went down.')
})
