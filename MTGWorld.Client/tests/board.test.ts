import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Black, Blue, Colorless, Green, LANDS, Red, type Territory, White } from '../src/world/area.ts'
import { beat, dawn, fell, held, holder, limitOf, opening, reach, type Tiding } from '../src/world/factions/board.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { rng } from '../src/world/rng.ts'

const COLORS = [White, Blue, Black, Red, Green], DAYS = 100
/** Worlds take a while to make, and nothing here changes them. */
const made = new Map<number, Territory[]>()
const listOf = (seed: number) => made.get(seed) ?? made.set(seed, makeOverworld(seed).territories!).get(seed)!

test('a hundred days in thirty worlds: the borders move, one patch at a time, and no color ever holds everything or nothing', () => {
  const gained = new Map<number, number>(LANDS.map(l => [l, 0])), moves: number[] = []
  let stuck = 0
  for (let seed = 1; seed <= 30; seed++) {
    const list = listOf(seed), b = opening(list), r = rng(seed * 7), ever = new Set<number>()
    let n = 0
    for (let day = 1; day <= DAYS; day++) {
      const before = { ...b.owners }, told = dawn(b, list, day, r), taken = told.filter(t => t.kind === 'taken'), moved = Object.keys(before).filter(id => before[+id] !== b.owners[+id])
      assert.ok(moved.length <= 1, `${moved.length} at once in world ${seed}`)
      assert.equal(moved.length, taken.length)
      for (const t of taken) {
        n++
        ever.add(t.at)
        gained.set(t.by, gained.get(t.by)! + 1)
        assert.ok(!list[t.at - 1].heart, 'a heart never changes hands')
        assert.ok(reach(list, t.at).some(o => holder(b, list[o - 1]) === t.by), 'whoever takes it can get there')
      }
      for (const c of COLORS) assert.ok(held(b, c) >= 1 && held(b, c) <= 5, `color ${c} has ${held(b, c)} in world ${seed} on day ${day}`)
      assert.ok(held(b, Colorless) <= 2)
      assert.equal(LANDS.reduce((sum, l) => sum + held(b, l), 0), 12)
    }
    moves.push(n)
    if (ever.size < 6) stuck++
  }
  assert.ok(Math.min(...moves) >= 12 && Math.max(...moves) <= 50, `between ${Math.min(...moves)} and ${Math.max(...moves)} changes`)
  assert.ok(stuck <= 2, `${stuck} worlds in which hardly anywhere is ever fought over`)
  const all = moves.reduce((a, b) => a + b)
  for (const [l, n] of gained) assert.ok(n > all * (l === Colorless ? 0.03 : 0.08) && n < all * 0.35, `land ${l} took ${n} of ${all}`)
})

test('word of an attack is there two days before it, and three of theirs beaten turn it back', () => {
  let foiled = 0, came = 0
  for (let seed = 1; seed <= 12; seed++) {
    const list = listOf(seed)
    for (const fight of [false, true]) {
      const b = opening(list), r = rng(seed)
      let day = 0, m: Tiding | undefined
      while (!m && day < 40) m = dawn(b, list, ++day, r).find(t => t.kind === 'muster')
      assert.ok(m?.kind === 'muster')
      const was = b.owners[m.at], push = b.push[LANDS.indexOf(m.by as 0)]
      if (fight) {
        const told = [1, 2, 3].flatMap(() => beat(b, list, (m as { by: number }).by, 0))
        assert.deepEqual(told, [{ kind: 'foiled', by: m.by, at: m.at }])
        assert.ok(b.push[LANDS.indexOf(m.by as 0)] < push && !b.campaign)
        foiled++
      }
      const next = dawn(b, list, day + 1, r)
      assert.ok(!next.some(t => t.kind === 'taken'))
      const last = dawn(b, list, day + 2, r)
      if (fight) assert.equal(b.owners[m.at], was)
      else { assert.ok(last.some(t => t.kind === 'taken' && t.at === (m as { at: number }).at)); came++ }
    }
  }
  assert.deepEqual([foiled, came], [12, 12])
})

test('ground hunted hard grows wary, is empty for two days, and then the strongest neighbor moves in', () => {
  for (let seed = 1; seed <= 12; seed++) {
    const list = listOf(seed)
    for (const t of [list[0], list[6], list[11]]) {
      const b = opening(list), r = rng(seed), told: Tiding[] = []
      dawn(b, list, 1, r)
      b.campaign = null
      for (let i = 0; i < limitOf(t); i++) told.push(...beat(b, list, holder(b, t), t.id))
      assert.deepEqual(told.filter(x => x.kind !== 'foiled').map(x => x.kind), ['wary', 'quiet'])
      assert.deepEqual(beat(b, list, holder(b, t), t.id), [], 'there is nothing more to hunt out')
      const was = holder(b, t)
      dawn(b, list, 2, r)
      assert.ok(b.quiet[t.id])
      const then = dawn(b, list, 3, r).find(x => (x.kind === 'taken' || x.kind === 'guests') && x.at === t.id)!
      assert.ok(then && 'by' in then && then.by !== was && !b.quiet[t.id])
      assert.equal(b.guests[t.id].of, then.by)
      if (t.heart) assert.equal(holder(b, t), was, 'a heart stays whose it is, whoever lives there')
      for (let day = 4; day <= 7; day++) dawn(b, list, day, r)
      assert.ok(!b.guests[t.id], 'and in time things are as they were')
    }
  }
})

test('hunting a little does no harm, however long one goes on', () => {
  const list = listOf(7), b = opening(list), r = rng(3)
  for (let day = 1; day <= 60; day++) {
    dawn(b, list, day, r)
    for (let i = 0; i < 2; i++) assert.ok(!beat(b, list, White, list[0].id).some(t => t.kind === 'quiet'))
  }
})

test('a patch whose castle has fallen goes to a neighbor at the next dawn', () => {
  let went = 0
  for (let seed = 1; seed <= 20; seed++) {
    const list = listOf(seed), b = opening(list), r = rng(seed), id = 7 + (seed % 12), was = b.owners[id]
    dawn(b, list, 1, r)
    fell(b, list, id)
    const told = dawn(b, list, 2, r)
    if (b.owners[id] !== was) { went++; assert.ok(told.some(t => t.kind === 'taken' && t.at === id && t.how === 'castle')) }
  }
  assert.ok(went >= 15, `${went} of 20`)
  assert.deepEqual(fell(opening(listOf(1)), listOf(1), 1), [], 'a heart has no such lord')
})
