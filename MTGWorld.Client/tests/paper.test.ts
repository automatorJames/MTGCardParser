import assert from 'node:assert/strict'
import { test } from 'node:test'
import { type Facts, type News, printed } from '../src/world/mulligan/edition.ts'
import { STORIES } from '../src/world/mulligan/pages.ts'
import { Sim } from '../src/world/sim.ts'
import { paperOn } from '../src/world/systems/paper.ts'
import { worldSeven } from './field.ts'

const at = (n: number) => `2026-01-01T00:${String(n).padStart(2, '0')}:00Z`
const duel = (n: number, won: boolean, subject = 'Craw Wurm', more = {}): News => ({ kind: 'duel', subject, count: 1, at: at(n), card: 'Llanowar Elves', price: 40, set: null, detail: { won, turns: 7, foe: subject, place: 'pass/3', ...more } })
const facts = (more: Partial<Facts> = {}): Facts => ({ player: 'Maro', town: 'Briarshade', land: 4, color: 4, news: [], since: null, falls: 0, newTown: false, where: () => 'the Ribgate', told: [], ...more })
const whole = (e: ReturnType<typeof printed>) => [...e.stories.flatMap(s => [s.headline, s.body]), e.weather, e.correction].join(' ')

test('no issue has a blank left in it, whatever there is to tell', () => {
  const some: News[] = [
    duel(9, true, 'quorum'), duel(8, true), duel(7, false), { kind: 'release', subject: 'arn', count: 1, at: at(6), card: null, price: 0, set: 'Arabian Nights', detail: { set: 1 } },
    { kind: 'found', subject: 'Fog', count: 1, at: at(5), card: 'Fog', price: 5, set: null, detail: { place: 'chest/12', coins: 3 } }, { kind: 'sold', subject: 'Fog', count: 1, at: at(4), card: 'Fog', price: 5, set: null, detail: { coins: 2 } },
    { kind: 'draft', subject: 'lea', count: 1, at: at(3), card: null, price: 0, set: 'Alpha', detail: { won: 3, lost: 0 } }, { kind: 'bounty', subject: 'goat', count: 1, at: at(2), card: null, price: 0, set: null, detail: { bounty: 'The Goat', price: 50 } }, duel(1, true, 'Craw Wurm', { won: null }),
  ]
  for (let i = 0; i < 60; i++) {
    const e = printed(facts({ news: some.slice(i % 9), falls: i % 4, newTown: i % 5 === 0 }), i, i)
    assert.ok(e.stories.length >= 2, `issue ${i} has ${e.stories.length}`)
    assert.doesNotMatch(whole(e), /[{}]|undefined|null|NaN/)
    assert.equal(new Set(e.stories.map(s => s.headline)).size, e.stories.length)
  }
})

test('the largest news leads, and what was in the last issue is not in the next', () => {
  const news = [duel(5, true), duel(4, true, 'quorum'), duel(3, false)], e = printed(facts({ news }), 0, 0)
  assert.equal(e.stories[0].when, 'guardian')
  assert.equal(e.upto, at(5))
  const next = printed(facts({ news, since: e.upto, told: e.told }), 1, 1)
  assert.deepEqual([...new Set(next.stories.map(s => s.when))], ['idle'])
})

test('a run of wins is told once it is three long, and not as long as nobody has won since', () => {
  const three = [duel(3, true), duel(2, true), duel(1, true)]
  assert.equal(printed(facts({ news: three }), 0, 0).stories[0].when, 'streak')
  assert.ok(printed(facts({ news: three, since: at(3) }), 0, 0).stories.every(s => s.when === 'idle'))
  assert.ok(printed(facts({ news: three.slice(1) }), 0, 0).stories.every(s => s.when !== 'streak'))
})

test('stories told of late are left alone while there are others', () => {
  const lost = STORIES.flatMap((s, i) => (s.when === 'idle' ? [i] : [])), told = lost.slice(0, -2)
  assert.deepEqual(new Set(printed(facts({ told }), 0, 0).stories.map(s => s.story)), new Set(lost.slice(-2)))
})

test('the issue on the stand stays the same until something has happened', () => {
  const sim = new Sim(7, 4, worldSeven()), paper = paperOn(sim)
  sim.enterTown(sim.world.sites.find(s => s.kind === 'town')!)
  const one = paper.read(sim, [duel(1, true)])
  assert.equal(paper.read(sim, [duel(1, true)]), one)
  const two = paper.read(sim, [duel(2, false), duel(1, true)])
  assert.equal(two.number, one.number + 1)
  assert.ok(two.stories.every(s => s.when !== 'duelWon'))
  paper.call('  Maro ')
  const again = paperOn(new Sim(7, 4, worldSeven(), { from: JSON.parse(JSON.stringify(sim.snapshot())) }))
  assert.deepEqual([again.called, again.latest], ['Maro', two])
})
