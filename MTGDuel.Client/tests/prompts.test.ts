import assert from 'node:assert/strict'
import test from 'node:test'
import { createDuelStore } from '../src/duel/store.ts'
import type { DuelTransport } from '../src/duel/transport.ts'
import type { ObjectView, PromptView } from '../src/duel/types.ts'

function asked(prompt: Partial<PromptView>) {
  Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: () => null } })
  const answers: unknown[] = []
  const duel = createDuelStore({ interactive: true, answer: async (answer) => { answers.push(answer) } } as DuelTransport)
  duel.store.setState({ prompt: { seq: 3, text: '', min: 0, max: 0, ...prompt } as PromptView })
  return { ...duel, answers, click: (id: number) => duel.actions.clickObject({ id } as ObjectView), refused: () => duel.store.getState().ui.refused }
}

test('an X is the one shown, and can be thought better of', () => {
  const x = { kind: 'number', min: 0, max: 6, suggested: 6, cancelable: true } as const
  const most = asked(x); most.actions.submit()
  const less = asked(x); less.actions.setNumber(2); less.actions.submit()
  const none = asked(x); none.actions.cancel()
  const must = asked({ ...x, cancelable: false }); must.actions.cancel()
  assert.deepEqual([most.answers, less.answers, none.answers, must.answers], [[{ seq: 3, number: 6 }], [{ seq: 3, number: 2 }], [{ seq: 3, cancel: true }], []])
})

test('in a larger game Ctrl+Z takes back one step, and only where the prompt says there is one', async () => {
  let undone = 0
  const ask = (undo: boolean) => { const d = asked({ kind: 'action', actions: [], undo }); d.actions.transport.undo = async () => { undone++; return true }; return d }
  const none = ask(false), one = ask(true)
  none.actions.undoTap(); one.actions.undoTap()
  await Promise.resolve()
  assert.equal(undone, 1)
  assert.deepEqual(one.store.getState().redo, [])
})

test('a block that cannot be says why, until the next click', () => {
  const { click, refused, store } = asked({
    kind: 'blockers', blocks: [{ blocker: 1, attacker: 8 }],
    refusals: [{ blocker: 1, attacker: 9, why: 'It flies.' }, { blocker: 2, attacker: null, why: 'It is tapped.' }, { blocker: 3, attacker: 8, why: 'It has fear.' }],
  })
  click(2)
  assert.equal(refused(), 'It is tapped.')
  click(1)
  assert.equal(refused(), null)
  click(9)
  assert.equal(refused(), 'It flies.')
  click(8)
  assert.deepEqual([refused(), store.getState().ui.blocks], [null, [{ blocker: 1, attacker: 8 }]])
  click(3)
  assert.equal(refused(), 'It has fear.')
})
