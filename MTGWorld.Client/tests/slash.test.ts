import assert from 'node:assert/strict'
import { test } from 'node:test'
import { readChord, type Track, TRACKS } from '../src/sound/score.ts'
import { Arpeggio, tonesOf } from '../src/sound/slash.ts'

test('a blow sounds a note of the chord, whatever the tune', () => {
  for (const t of Object.values(TRACKS as Record<string, Track>)) for (const v of [t, t.night]) for (const p of Object.values(v.parts)) for (const c of p.chords) {
    const { root, over } = readChord(c), tones = tonesOf(c)
    assert.ok(tones.length >= 4 && tones.every(n => n >= 62 && n <= 81 && over.includes((n - root + 120) % 12)), `${c}: ${tones}`)
  }
})

test('blows one after another go up and come down again, and begin anew after a rest', () => {
  const a = new Arpeggio(), run = Array.from({ length: 8 }, (_, i) => a.next('C', i * 0.5)), top = Math.max(...run), at = run.indexOf(top)
  for (let i = 1; i < 8; i++) assert.ok(i <= at ? run[i] > run[i - 1] : run[i] < run[i - 1], run.join())
  assert.equal(a.next('C', 20), run[0])
})
