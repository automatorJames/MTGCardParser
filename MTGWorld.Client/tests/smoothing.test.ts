import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Smoothing } from '../src/render/smoothing.ts'

/** How many samples are left after so many pictures that took so long. */
const after = (pictures: number, ms: number, s = new Smoothing()) => { for (let i = 0; i < pictures; i++) s.took(ms); return s.samples }

test('edges are smoothed in full for as long as the pictures come', () => {
  assert.equal(after(5000, 7), 4)
  assert.equal(after(5000, 1000 / 30), 4, 'held to thirty a second')
  const s = new Smoothing()
  for (let i = 0; i < 40; i++) { after(1, 2500, s); after(60, 7, s) }
  assert.equal(s.samples, 4, 'a hitch now and then')
})

test('where they come too slowly there are fewer samples within three seconds, and never none unless asked for', () => {
  assert.equal(after(16, 125), 2)
  assert.equal(after(500, 125), 2)
  const s = new Smoothing()
  s.want(false)
  assert.equal(after(100, 125, s), 0)
  s.want(true)
  assert.equal(s.samples, 4)
  after(100, 125, s)
  s.want(true)
  assert.equal(s.samples, 2, 'another setting changed brings it back')
})
