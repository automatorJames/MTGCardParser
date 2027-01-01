import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Pacer } from '../src/pacer.ts'
import { FINEST, parse } from '../src/settings.ts'

test('settings kept from another time are read without trusting them', () => {
  assert.deepEqual(parse(null), FINEST)
  assert.deepEqual(parse('not json'), FINEST)
  assert.deepEqual(parse('null'), FINEST)
  assert.deepEqual(parse('{"music":0,"sounds":9}'), { ...FINEST, music: 0 })
  assert.deepEqual(parse('{"day":"night","beat":false}'), { ...FINEST, debug: true, day: 'night', beat: false })
  assert.deepEqual(parse('{"day":"teatime"}'), FINEST)
  assert.ok(FINEST.lands && !parse('{"lands":false}').lands)
  assert.ok(!FINEST.teleport && parse('{"teleport":true}').teleport)
  assert.ok(FINEST.tunes && !FINEST.oneClick)
  assert.deepEqual(parse('{"tunes":false,"oneClick":true}'), { ...FINEST, tunes: false, oneClick: true })
  assert.deepEqual(parse('{"bloom":false,"resolution":7,"cap":30,"shadows":"no"}'), { ...FINEST, bloom: false, cap: 30 })
})

test('a frame cap is kept to on every screen, and lost time is not made up in a rush', () => {
  for (const screen of [59.94, 60, 75, 120, 144, 240]) for (const cap of [60, 30, 0]) {
    const p = new Pacer()
    p.cap = cap
    let drawn = 0
    // Each moment comes up to half a millisecond off.
    for (let i = 0; i < screen * 10; i++) if (p.ready(5000 + (i * 1000) / screen + Math.sin(i * 7) * 0.5)) drawn++
    const want = Math.min(cap || screen, screen)
    assert.ok(Math.abs(drawn / 10 - want) < 1, `${drawn / 10} a second of ${want} at ${screen} Hz`)
  }
  const p = new Pacer()
  p.cap = 60
  p.ready(0)
  let rush = 0
  for (let t = 2000; t < 2020; t++) if (p.ready(t)) rush++
  assert.ok(rush <= 3, `${rush} frames in 20 ms after a stall`)
})
