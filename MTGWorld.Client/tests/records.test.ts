import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ALL, by, type DraftRecord, places, seen, share, tally } from '../src/draft/records.ts'

const NOW = Date.parse('2027-01-10T12:00:00Z')
const match = (won: boolean | null, gamesWon: number, gamesLost: number) => ({ round: 1, for: '', foe: 'Hob', colors: 'R', won, gamesWon, gamesLost, how: 'played', games: [] })
const draft = (id: number, more: Partial<DraftRecord>): DraftRecord => ({ id, set: 'lea', name: 'Alpha', number: 0, menu: false, game: 'Old', town: 'Fairfield', began: '2027-01-09T12:00:00Z', changed: '2027-01-09T13:00:00Z', phase: 'over', over: true, place: 1, bestOf: 3, lent: false, colors: 'UR', matches: [], ...more })
const SOME = [
  draft(1, { matches: [match(true, 2, 0), match(true, 2, 1), match(true, 2, 1)] }),
  draft(2, { set: 'ice', name: 'Ice Age', menu: true, place: 6, bestOf: 1, colors: 'BR', matches: [match(false, 0, 1), match(true, 1, 0), match(false, 0, 1)], began: '2026-12-01T12:00:00Z' }),
  draft(3, { place: null, colors: '' }),
  draft(4, { place: null, over: false, phase: 'playing', menu: true, matches: [match(true, 2, 0), match(null, 0, 0)] }),
]

test('drafts are counted, and a match that is still open is not', () => {
  const t = tally(SOME)
  assert.deepEqual([t.drafts, t.finished, t.firsts, t.place], [4, 2, 1, 3.5])
  assert.deepEqual([t.matches, t.games], [[5, 2], [9, 4]])
  assert.deepEqual([share(t.matches), share([0, 0]), tally([]).place], ['71%', '\u2013', null])
  assert.deepEqual(places(SOME), [1, 0, 0, 0, 0, 1, 0, 0])
})

test('every filter leaves what it says, and together they leave less', () => {
  const ids = (f: Partial<typeof ALL>) => seen(SOME, { ...ALL, ...f }, NOW).map(d => d.id)
  assert.deepEqual(ids({}), [1, 2, 3, 4])
  assert.deepEqual([ids({ where: 'menu' }), ids({ where: 'world' }), ids({ set: 'ice' }), ids({ color: 'U' }), ids({ bestOf: '1' })], [[2, 4], [1, 3], [2], [1, 4], [2]])
  assert.deepEqual([ids({ result: 'won' }), ids({ result: 'top' }), ids({ result: 'bottom' }), ids({ result: 'left' }), ids({ result: 'going' })], [[1], [1], [2], [3], [4]])
  assert.deepEqual([ids({ days: 7 }), ids({ where: 'menu', days: 7 })], [[1, 3, 4], [4]])
})

test('a deck of two colors counts for both', () => {
  assert.deepEqual(by(SOME, 'color').map(x => [x.key, x.tally.drafts]), [['R', 3], ['U', 2], ['B', 1]])
  assert.deepEqual(by(SOME, 'set').map(x => [x.name, x.tally.drafts]), [['Alpha', 3], ['Ice Age', 1]])
})
