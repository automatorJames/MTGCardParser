import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Compass, QUARTER } from '../src/compass.ts'

const near = (a: number, b: number) => Math.abs(((((a - b) % (Math.PI * 2)) + Math.PI * 3) % (Math.PI * 2)) - Math.PI) < 1e-6
const settled = (bearing: number) => { const c = new Compass(); c.start(bearing); c.settle(); return c }

test('a movement of the mouse turns the bearing by the same amount whichever way one is going', () => {
  for (let from = -3; from <= 3; from += 0.5) for (const side of [1, -1]) for (const off of [0.8, 1.6, 2.8]) {
    const c = settled(from), to = from + side * off
    c.move(Math.cos(to) * 10, Math.sin(to) * 10)
    assert.ok(near(c.bearing, from + (side * (10 / QUARTER) * Math.PI) / 2), `${from} ${side} ${off}`)
  }
})

test('left is left and down is down in the end, never further, and nothing moves it but the mouse', () => {
  for (const [x, y] of [[-1, 0], [1, 0], [0, 1], [0, -1]]) for (let from = -3; from <= 3; from += 0.37) {
    const c = settled(from)
    for (let i = 0; i < 40; i++) c.move(x * 5, y * 5)
    assert.ok(near(c.bearing, Math.atan2(y, x)))
    const was = c.bearing
    assert.equal(c.move(0, 0), false)
    assert.equal(c.bearing, was)
  }
})

test('turning is the same in one movement or in many', () => {
  const a = settled(0), b = settled(0)
  a.move(0, 24)
  for (let i = 0; i < 24; i++) b.move(0, 1)
  assert.ok(near(a.bearing, b.bearing))
})

test('from a standstill the first flick sets the way outright, and a trembling hand does not', () => {
  const c = new Compass()
  c.start(0)
  assert.equal(c.move(-1, 1), false)
  assert.equal(c.bearing, 0)
  assert.equal(c.move(-6, 0), true)
  assert.ok(Math.cos(c.bearing) < -0.95)
  c.move(0, 5)
  assert.ok(Math.cos(c.bearing) < -0.9, 'and from then on it is only turned')
})
