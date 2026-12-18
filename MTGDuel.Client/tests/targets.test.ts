import assert from 'node:assert/strict'
import test from 'node:test'
import { createDuelStore } from '../src/duel/store.ts'
import type { DuelTransport } from '../src/duel/transport.ts'
import type { PromptView } from '../src/duel/types.ts'

function choice(text: string, max: number) {
  Object.defineProperty(globalThis, 'localStorage', { configurable: true, value: { getItem: () => null } })
  const answers: unknown[] = []
  const { actions, store } = createDuelStore({
    interactive: true,
    answer: async (answer) => { answers.push(answer) },
  } as DuelTransport)
  store.setState({ prompt: {
    kind: 'targets', seq: 3, text, min: 0, max, candidates: [{ object: 1 }, { object: 2 }],
  } as PromptView })
  return { answers, pick: (object: number) => actions.toggleTarget({ object }) }
}

test('up to two targets submits at two, ignoring ineligible cards and allowing deselection', () => {
  const { answers, pick } = choice('Choose up to two creatures', 2)
  pick(1)
  pick(3)
  pick(1)
  pick(2)
  assert.equal(answers.length, 0)
  pick(1)
  assert.deepEqual(answers, [{ seq: 3, targets: [{ object: 2 }, { object: 1 }] }])
})

test('up to one submits immediately but sorting still waits for Done', () => {
  for (const text of ['Choose up to one creature', 'Scry 1', 'Surveil 1']) {
    const { answers, pick } = choice(text, 1)
    pick(1)
    assert.equal(answers.length, text.startsWith('Choose') ? 1 : 0)
  }
})
