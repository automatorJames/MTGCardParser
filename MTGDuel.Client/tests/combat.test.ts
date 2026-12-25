// The blocking preview's arithmetic (src/duel/combat.ts), run with `npm test`.
import assert from 'node:assert/strict'
import test from 'node:test'
import { previewAttacked, previewBlocks } from '../src/duel/combat.ts'
import type { ObjectView } from '../src/duel/types.ts'

let next = 1
function creature(power: number, toughness: number, extra: Partial<ObjectView> = {}): ObjectView {
  return { id: next++, name: 'Creature', zone: 'Battlefield', owner: 0, controller: 0, power, toughness, ...extra } as ObjectView
}

test('unblocked attackers come off the defender’s life, double strike twice', () => {
  const a = creature(3, 3, { attacking: true })
  const b = creature(2, 2, { attacking: true, keywords: ['Double strike'] })
  const p = previewBlocks([a, b], [], 20)
  assert.equal(p.lifeAfter, 13)
  assert.equal(p.damage.size, 0)
})

test('an attacker at a planeswalker takes loyalty, not life, blocked or trampling over', () => {
  const kaito = { ...creature(0, 0), types: ['Planeswalker'], loyalty: 4 } as ObjectView
  const at = { attacking: true, attackTarget: { object: kaito.id } }
  const a = creature(4, 4, at)
  const other = creature(2, 2, { attacking: true })
  const open = previewBlocks([kaito, a, other], [], 20)
  assert.equal(open.lifeAfter, 18)
  assert.equal(open.damage.get(kaito.id), 4)
  const chump = creature(1, 1)
  assert.equal(previewBlocks([kaito, a, chump], [{ blocker: chump.id, attacker: a.id }], 20).damage.has(kaito.id), false)
  const trampler = creature(4, 4, { ...at, keywords: ['Trample'] })
  const over = previewBlocks([kaito, trampler, chump], [{ blocker: chump.id, attacker: trampler.id }], 20)
  assert.equal(over.damage.get(kaito.id), 3)
  assert.equal(over.lifeAfter, 20)
})

test('what an attacked planeswalker would lose shows without a blocking prompt, until damage', () => {
  const kaito = { ...creature(0, 0), types: ['Planeswalker'], loyalty: 4 } as ObjectView
  const a = creature(3, 3, { attacking: true, attackTarget: { object: kaito.id } })
  const other = creature(2, 2, { attacking: true })
  const seen = previewAttacked([kaito, a, other], 'DeclareAttackers', 20)
  assert.deepEqual([...(seen?.damage ?? [])], [[kaito.id, 3]])
  assert.equal(seen?.lifeAfter, 20)
  const blocker = creature(1, 1, { blocking: [a.id] })
  assert.equal(previewAttacked([kaito, a, blocker], 'DeclareBlockers', 20)?.damage.size, 0)
  assert.equal(previewAttacked([kaito, a], 'EndOfCombat', 20), null)
  assert.equal(previewAttacked([kaito, other], 'DeclareAttackers', 20), null)
})

test('a blocked attacker deals its damage to the blocker and takes the blocker’s', () => {
  const a = creature(4, 3, { attacking: true, keywords: ['Double strike'] })
  const blocker = creature(3, 3)
  const p = previewBlocks([a, blocker], [{ blocker: blocker.id, attacker: a.id }], 20)
  assert.equal(p.lifeAfter, 20)
  assert.equal(p.damage.get(blocker.id), 8)
  assert.equal(p.damage.get(a.id), 3)
})

test('trample carries what’s beyond lethal to the defender; marked damage counts toward lethal', () => {
  const a = creature(6, 6, { attacking: true, keywords: ['Trample'] })
  const blocker = creature(2, 4, { damage: 1 })
  const p = previewBlocks([a, blocker], [{ blocker: blocker.id, attacker: a.id }], 10)
  assert.equal(p.damage.get(blocker.id), 3)
  assert.equal(p.lifeAfter, 7)
})

test('two blockers: lethal to the first, the rest to the last; both deal damage back', () => {
  const a = creature(5, 5, { attacking: true })
  const first = creature(1, 2)
  const second = creature(2, 2)
  const p = previewBlocks([a, first, second], [{ blocker: first.id, attacker: a.id }, { blocker: second.id, attacker: a.id }], 20)
  assert.equal(p.damage.get(first.id), 2)
  assert.equal(p.damage.get(second.id), 3)
  assert.equal(p.damage.get(a.id), 3)
  assert.equal(p.lifeAfter, 20)
})

test('a deathtouch attacker needs only one damage per blocker before trampling over', () => {
  const a = creature(4, 4, { attacking: true, keywords: ['Deathtouch', 'Trample'] })
  const blocker = creature(1, 5)
  const p = previewBlocks([a, blocker], [{ blocker: blocker.id, attacker: a.id }], 20)
  assert.equal(p.damage.get(blocker.id), 1)
  assert.equal(p.lifeAfter, 17)
})
