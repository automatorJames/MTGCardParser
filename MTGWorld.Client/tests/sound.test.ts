import assert from 'node:assert/strict'
import { test } from 'node:test'
import { beatsOf, pitchOf, readChord, readTune, type Track, TRACKS, whenIs } from '../src/sound/score.ts'

test('every track can be read: bars are whole, chords are known, and long notes belong to their chord', () => {
  assert.equal(pitchOf('A4'), 69); assert.equal(pitchOf('Ab5'), 80)
  assert.throws(() => readTune('C5 D5'))
  for (const [name, t] of Object.entries(TRACKS as Record<string, Track>)) {
    assert.ok(beatsOf(t) > 100)
    for (const f of t.form) assert.ok(t.parts[f.part], `${name}: ${f.part}`)
    for (const [key, p] of Object.entries(t.parts)) {
      assert.equal(p.chords.length, p.bars * 2)
      const notes = readTune(p.tune)
      assert.ok(notes.at(-1)!.at < p.bars * 4)
      for (const n of notes) {
        const { root, over } = readChord(p.chords[Math.floor(n.at / 2)])
        if (n.beats >= 1) assert.ok(over.includes((n.pitch - root + 120) % 12), `${name} ${key}: beat ${n.at} jars`)
      }
      if (p.second) readTune(p.second)
    }
  }
})

test('swing moves what falls between the beats and never the beats', () => {
  const t = TRACKS.wander
  for (let b = 0; b < 8; b++) assert.ok(Math.abs(whenIs(t, b) - (b * 60) / t.tempo) < 1e-9)
  for (let b = 0; b < 8; b += 0.25) assert.ok(whenIs(t, b + 0.25) > whenIs(t, b))
})
