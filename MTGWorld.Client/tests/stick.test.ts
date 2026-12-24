import assert from 'node:assert/strict'
import { test } from 'node:test'
import { REACH, REST, Stick } from '../src/stick.ts'

const off = (a: number, b: number) => Math.abs(((((a - b) % (Math.PI * 2)) + Math.PI * 3) % (Math.PI * 2)) - Math.PI)
const drag = (s: Stick, x: number, y: number) => { const n = Math.ceil(Math.hypot(x, y)); for (let i = 0; i < n; i++) s.move(x / n, y / n) }

test('a sweep of the mouse ends up going the way it went, from any bearing', () => {
  for (let from = -3; from <= 3; from += 0.37) for (let to = -3; to <= 3; to += 0.5) {
    const s = new Stick()
    s.start(from)
    drag(s, Math.cos(to) * 110, Math.sin(to) * 110)
    assert.ok(off(s.bearing!, to) < 0.13, `${from} to ${to}: ${s.bearing}`)
  }
})

test('turning about goes straight across the hub, and not round by the side', () => {
  const s = new Stick()
  s.start(0)
  for (let i = 0; i < REACH + REST + 1; i++) { s.move(-1, 0); assert.ok(off(s.bearing!, 0) < 1e-6 || off(s.bearing!, Math.PI) < 1e-6) }
  assert.ok(off(s.bearing!, Math.PI) < 1e-6)
})

test('the leash holds, so that no push has to be undone first', () => {
  const s = new Stick()
  s.start(0)
  drag(s, 900, 0)
  assert.ok(Math.hypot(s.x, s.y) <= REACH + 1e-6)
})

test('at rest it says nothing until it is pushed, and near the hub what it said last holds', () => {
  const s = new Stick()
  s.start(null)
  s.move(3, 3)
  assert.equal(s.bearing, null)
  s.move(10, -3)
  assert.ok(off(s.bearing!, 0) < 1e-6)
  s.move(-12, 1)
  assert.ok(off(s.bearing!, 0) < 1e-6)
})
