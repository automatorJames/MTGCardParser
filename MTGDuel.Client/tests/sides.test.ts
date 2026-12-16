// Which side of the table each permanent is drawn on (src/duel/sides.ts), run with `npm test`.
import assert from 'node:assert/strict'
import test from 'node:test'
import { sideOf } from '../src/duel/sides.ts'
import type { ObjectView } from '../src/duel/types.ts'

const at = (id: number, controller: number, attachedTo?: number): ObjectView =>
  ({ id, zone: 'Battlefield', owner: controller, controller, hidden: false, attachedTo } as ObjectView)

test("an aura on an opponent's creature is drawn on that creature's side", () => {
  const theirs = at(1, 1)
  const myAura = at(2, 0, 1)
  const mine = at(3, 0)
  const objects = [theirs, myAura, mine]
  assert.deepEqual(sideOf(objects, 0).map((x) => x.id), [3])
  assert.deepEqual(sideOf(objects, 1).map((x) => x.id), [1, 2])
})

test('an aura on an aura goes with the creature under both', () => {
  const objects = [at(1, 1), at(2, 0, 1), at(3, 0, 2)]
  assert.deepEqual(sideOf(objects, 1).map((x) => x.id), [1, 2, 3])
  assert.deepEqual(sideOf(objects, 0), [])
})

test("an aura whose host is gone (or not on the battlefield) stays on its controller's side", () => {
  const objects = [at(2, 0, 99), { ...at(5, 1), zone: 'Graveyard' } as ObjectView]
  assert.deepEqual(sideOf(objects, 0).map((x) => x.id), [2])
  assert.deepEqual(sideOf(objects, 1), [])
})
