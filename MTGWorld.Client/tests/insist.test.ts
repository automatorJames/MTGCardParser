import assert from 'node:assert/strict'
import { test } from 'node:test'
import { insist } from '../src/cards/insist.ts'
import { ASLEEP } from '../src/cards/world.ts'

test('a server that is away is asked until it is back, and one that says no is asked once', async () => {
  let asked = 0
  const said: boolean[] = [], tell = (is: boolean) => { said.push(is) }
  assert.equal(await insist(async () => { if (++asked < 4) throw new Error(ASLEEP); return 'up' }, tell, () => false, 1), 'up')
  assert.deepEqual([asked, said], [4, [true, true, true, false]])
  asked = 0
  await assert.rejects(insist(async () => { asked++; throw new Error('There is no such duel.') }, tell, () => false, 1), /no such duel/)
  assert.equal(asked, 1)
  // Whoever has gone to the menu asks no more.
  await assert.rejects(insist(async () => { asked++; throw new Error(ASLEEP) }, tell, () => asked > 3, 1))
  assert.equal(asked, 4)
})
