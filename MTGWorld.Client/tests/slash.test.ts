import assert from 'node:assert/strict'
import { test } from 'node:test'
import { slash } from '../src/sound/effects.ts'
import type { Synth } from '../src/sound/synth.ts'
import { LANDS, readChord, type Track, type TrackName, TRACKS } from '../src/sound/score.ts'
import { Arpeggio, tonesOf } from '../src/sound/slash.ts'

test('a blow sounds a note of the chord, whatever the tune', () => {
  for (const t of Object.values(TRACKS as Record<string, Track>)) for (const v of [t, t.night]) for (const p of Object.values(v.parts)) for (const c of p.chords) {
    const { root, over } = readChord(c), tones = tonesOf(c)
    assert.ok(tones.length >= 4 && tones.every(n => n >= 62 && n <= 81 && over.includes((n - root + 120) % 12)), `${c}: ${tones}`)
  }
})

test('blows one after another go up and come down again, and begin anew after a rest', () => {
  const a = new Arpeggio(), run = Array.from({ length: 8 }, (_, i) => a.next('C', i * 0.5)[0]), top = Math.max(...run), at = run.indexOf(top)
  for (let i = 1; i < 8; i++) assert.ok(i <= at ? run[i] > run[i - 1] : run[i] < run[i - 1], run.join())
  assert.equal(a.next('C', 20)[0], run[0])
})

test('what goes with a note is the rest of the chord, going up from it', () => {
  for (const t of Object.values(TRACKS as Record<string, Track>)) for (const p of Object.values(t.parts)) for (const c of p.chords) {
    const a = new Arpeggio(), { root, over } = readChord(c)
    for (let i = 0; i < 9; i++) {
      const [n, x, y] = a.next(c, i * 0.2)
      assert.ok(n < x && x < y && y <= n + 12 && [n, x, y].every(q => over.includes((q - root + 120) % 12)), `${c}: ${n} ${x} ${y}`)
    }
  }
})

test('every land has a slash of its own', () => {
  const tell = (name: TrackName) => { const said: unknown[] = []; slash({ tone: (t: unknown) => said.push(t), hiss: (h: unknown) => said.push(h) } as unknown as Synth, name, 440, [554, 659]); return JSON.stringify(said.map(q => ({ ...(q as object), vol: 0 }))) }
  assert.equal(new Set(LANDS.map(tell)).size, LANDS.length)
})
