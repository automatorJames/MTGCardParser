import assert from 'node:assert/strict'
import { test } from 'node:test'
import { load, save } from '../src/cards/state.ts'
import { world } from '../src/cards/world.ts'

test('a game that was thrown out keeps no other from being kept, and what the server missed is sent again', async t => {
  const puts: string[] = [], nth: number[] = []
  let away = false
  t.mock.method(globalThis, 'fetch', (async (path: string, how?: RequestInit) => {
    const [, id, state, n] = /players\/(\d+)(\/state\/.*&nth=(\d+))?$/.exec(path)!
    if (!state) return Response.json({ id: Number(id), cards: [], decks: [], state: {} })
    nth.push(Number(n))
    if (away) throw new TypeError('away')
    puts.push(`${id} ${how!.body}`)
    return new Response(null, { status: id === '1' ? 404 : 204 })
  }) as typeof fetch)
  const settle = () => new Promise(f => setTimeout(f, 5))
  await world.open(1)
  save('world', 'a', true)
  await settle()
  save('world', 'b', true)
  await settle()
  assert.deepEqual(puts, ['1 "a"'], 'the server is asked only once')
  await world.open(2)
  save('world', 'c', true)
  await settle()
  assert.deepEqual(puts, ['1 "a"', '2 "c"'])
  away = true
  save('world', 'd', true)
  await settle()
  away = false
  save('dueled', 7, true)
  await settle()
  assert.deepEqual(puts.slice(2).sort(), ['2 "d"', '2 7'])
  assert.equal(load('world'), 'd')
  assert.ok(nth.every((n, i) => !i || n > nth[i - 1]), 'each is counted, so that an earlier one never takes the place of a later')
})
