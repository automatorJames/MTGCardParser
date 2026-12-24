import assert from 'node:assert/strict'
import { test } from 'node:test'
import { hsl, Hues, PLAIN } from '../src/art/hues.ts'
import { rng } from '../src/world/rng.ts'
import { field } from './field.ts'

const DT = 1 / 60
const apart = (a: readonly number[], b: readonly number[]) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2])

test('a run of slashes starts with the plain one every time, and gets wilder the longer it goes on', () => {
  assert.deepEqual(hsl(0, 1, 0.5).map(Math.round), [255, 0, 0]); assert.deepEqual(hsl(1 / 3, 1, 0.5).map(Math.round), [0, 255, 0]); assert.deepEqual(hsl(-1 / 3, 1, 0.5).map(Math.round), [0, 0, 255])
  let early = 0, late = 0
  for (let seed = 1; seed <= 60; seed++) {
    const h = new Hues(rng(seed)), run = Array.from({ length: 24 }, (_, i) => h.next(i))
    assert.equal(run[0], PLAIN)
    for (const [edge, mid, inner] of run) {
      for (const c of [edge, mid, inner]) assert.ok(c.every(v => v >= 0 && v <= 255.001), String(c))
      assert.ok(Math.min(...edge) + Math.max(...edge) > 350, `the edge is lost: ${edge}`)
    }
    for (let i = 1; i < run.length; i++) assert.ok(apart(run[i][1], run[i - 1][1]) > 0.5)
    early += apart(run[2][1], run[1][1]) + apart(run[3][1], run[2][1]); late += apart(run[22][1], run[21][1]) + apart(run[23][1], run[22][1])
    assert.equal(h.next(0), PLAIN)
  }
  assert.ok(late > early * 1.3, `${early} early and ${late} late`)
})

test('slashes that follow in time make a run, and a rest ends it', () => {
  const sim = field(), runs: number[] = [], go = (t: number) => { for (let i = 0; i < t; i += DT) sim.step(DT, { x: 0, y: 0 }) }
  for (let i = 0; i < 4; i++) { sim.swing(0); runs.push(sim.streak); go(0.2) }
  go(sim.measure)
  sim.swing(0); runs.push(sim.streak)
  assert.deepEqual(runs, [0, 1, 2, 3, 0])
})
