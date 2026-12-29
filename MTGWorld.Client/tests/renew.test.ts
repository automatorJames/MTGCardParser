import assert from 'node:assert/strict'
import { test } from 'node:test'
import { beforeHiding, save } from '../src/cards/state.ts'
import { world } from '../src/cards/world.ts'
import { resumed, watcher } from '../src/renew.ts'

test('when another build answers, the page keeps what there is, loads itself anew once and goes on in the same game', async t => {
  const store = new Map<string, string>(), did: string[] = []
  Object.defineProperty(globalThis, 'sessionStorage', { configurable: true, value: { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => store.set(k, v), removeItem: (k: string) => store.delete(k) } })
  t.after(() => { delete (globalThis as { sessionStorage?: unknown }).sessionStorage })
  let build: string | null = 'a', out: { type?: string; status: number } | null = null
  t.mock.method(globalThis, 'fetch', (async (path: string, how?: RequestInit) => {
    if (path === '/api/build') { if (out) return out as Response; if (!build) throw new TypeError('away'); return Response.json({ build }) }
    if (how?.method !== 'PUT') return Response.json({ id: 5, cards: [], decks: [], state: {} })
    await new Promise(f => setTimeout(f, 10))
    did.push(`kept ${how.body}`)
    return new Response(null, { status: 204 })
  }) as typeof fetch)
  await world.open(5)
  save('world', 'before', true)
  const where = () => save('world', 'here')
  beforeHiding.add(where)
  t.after(() => { beforeHiding.delete(where) })
  const ask = watcher(() => did.push('anew'))
  assert.equal(await ask(), false)
  build = null
  assert.equal(await ask(), false, 'while it is being published the page waits')
  build = 'b'
  assert.deepEqual(await Promise.all([ask(), ask()]), [true, true])
  assert.equal(await ask(), true)
  assert.deepEqual(did, ['kept "before"', 'kept "here"', 'anew'], 'it is kept before the page goes, which it does once')
  assert.equal(resumed(), 5)
  assert.equal(resumed(), null, 'only the first time')
  for (out of [{ status: 401 }, { type: 'opaqueredirect', status: 0 }]) {
    assert.equal(await watcher(() => did.push('asked again'))(), true)
    assert.equal(did.pop(), 'asked again', 'who has to say again who they are gets the page that asks')
    assert.equal(resumed(), 5, 'and goes on where they were')
  }
})
