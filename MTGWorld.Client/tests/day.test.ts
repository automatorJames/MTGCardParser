import assert from 'node:assert/strict'
import { test } from 'node:test'
import { between, blush, DAY, dawnsBy, gloom, hourAt, isNight, lampAt } from '../src/world/day.ts'

test('a day goes round, and is five times as long as the night', () => {
  let night = 0
  for (let t = 0; t < DAY; t++) { assert.ok(hourAt(t) >= 0 && hourAt(t) < 24); if (isNight(hourAt(t))) night++ }
  assert.ok(Math.abs(hourAt(0) - hourAt(DAY)) < 1e-6 && !isNight(hourAt(0)))
  assert.ok(Math.abs(night - DAY / 6) <= 1, `${night}`)
  for (const from of [0, 3, 8.5, 19.9, 20, 23]) for (const to of [0, 5, 7, 12, 20.5]) {
    const t = between(8.5, from) + between(from, to), off = Math.abs(hourAt(t) - to)
    assert.ok(Math.min(off, 24 - off) < 1e-6, `${from} to ${to}`)
  }
  assert.ok(dawnsBy(0) === 0 && dawnsBy(between(8.5, 5.9)) === 0 && dawnsBy(between(8.5, 6.1)) === 1)
})

test('shadows swing from west to east, are long at either end of the day and short at noon, and never fall towards the viewer', () => {
  const long = (h: number) => { const l = lampAt(h); return Math.hypot(l.x, l.y) / l.up }
  assert.ok(lampAt(7).x > 0.5 && lampAt(19).x < -0.5 && Math.abs(lampAt(13).x) < 0.01)
  assert.ok(long(7) > 3 && long(19) > 3 && long(13) < 0.7)
  for (let h = 0; h < 24; h += 0.1) { const l = lampAt(h); assert.ok(l.y > 0 && Math.abs(Math.hypot(l.x, l.y, l.up) - 1) < 1e-9) }
})

test('nothing about the light ever jumps, not even where the sun gives way to the moon', () => {
  let was: number[] | null = null
  for (let h = 0; h <= 24; h += 0.01) {
    const l = lampAt(h % 24), now = [l.x * l.strength, l.y * l.strength, l.up * l.strength, gloom(h % 24), blush(h % 24)]
    if (was) now.forEach((v, i) => assert.ok(Math.abs(v - was![i]) < 0.03, `${i} at ${h}`))
    was = now
  }
  assert.ok(gloom(0) === 1 && gloom(13) === 0 && blush(13) === 0 && blush(6.4) === 1)
})
