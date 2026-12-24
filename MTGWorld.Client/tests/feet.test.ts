import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Feet } from '../src/feet.ts'
import { Clock, halves, swing } from '../src/sound/clock.ts'
import { type Track, TRACKS } from '../src/sound/score.ts'
import { WALK } from '../src/world/sim.ts'

/** Walks for a while to a track, and tells when each step was to be heard. */
function walk(track: Track | null, speed: number, fps: number, tempo = track?.tempo ?? 100, from = 0.37) {
  const feet = new Feet(), clock = new Clock(), dt = 1 / fps, late = track?.swing ?? 0.5, heard: { at: number; strong: boolean; off: number }[] = []
  clock.tempo = tempo
  let fell = 0
  for (let t = from; t < from + 14; t += dt) {
    feet.step(dt, speed, true, track && { halves: halves(clock.beatAt(t), late), rate: tempo / 30 })
    if (feet.fell) fell++
    if (feet.heard) { const at = t + feet.heard.wait, h = halves(clock.beatAt(at), late); heard.push({ at, strong: feet.heard.strong, off: h }) }
  }
  return { heard, fell }
}

test('the first step falls at once, and within a second and a half every one is on the beat, at any frame rate', () => {
  for (const [name, t] of Object.entries(TRACKS as Record<string, Track>)) for (const tempo of [t.tempo, t.night.tempo]) for (const fps of [30, 60, 144]) for (const from of [0.1, 0.37, 0.62]) {
    const { heard, fell } = walk(t, WALK, fps, tempo, from)
    assert.ok(heard[0].at - from < 0.05, `${name}: late off the mark`)
    const rate = heard.length / 14
    assert.ok(rate > 2.2 && rate < 5.2, `${name} at ${tempo}: ${rate} steps a second`)
    assert.ok(Math.abs(fell - heard.length) <= 1, `${name}: ${fell} fell and ${heard.length} were heard`)
    for (const h of heard) {
      if (h.at < from + 1.5) continue
      const per = Math.round(rate / (tempo / 30)) >= 2 ? 2 : 1, off = Math.abs(h.off * per - Math.round(h.off * per)) / per / (tempo / 30)
      assert.ok(off < 0.02, `${name} at ${tempo}, ${fps} fps: ${(off * 1000).toFixed(0)} ms off the beat at ${h.at.toFixed(2)}`)
    }
  }
})

test('walking slowly takes fewer steps, still on the beat; with no beat the ground covered settles it', () => {
  const t = TRACKS.wander
  assert.ok(walk(t, WALK * 0.4, 60).heard.length < walk(t, WALK, 60).heard.length * 0.6)
  assert.ok(Math.abs(walk(null, WALK, 60).heard.length - (14 * WALK) / 0.8) < 3)
})

test('the clock glides from one tempo to another without skipping a beat, and swing can be undone', () => {
  const c = new Clock()
  let was = c.beatAt(0)
  for (let t = 0.05; t < 10; t += 0.05) { c.turn(t, 138 - t * 7); const b = c.beatAt(t); assert.ok(b > was && b - was < 0.13); was = b; assert.ok(Math.abs(c.when(c.beatAt(t + 1)) - t - 1) < 1e-9) }
  for (const late of [0.5, 0.6, 0.64]) for (let b = 0; b < 6; b += 0.13) assert.ok(Math.abs(halves(swing(b, late), late) - b * 2) < 1e-9)
})
