import assert from 'node:assert/strict'
import { test } from 'node:test'
import { REGIONS } from '../src/world/area.ts'
import { loudness, Seams } from '../src/sound/seams.ts'
import { swing } from '../src/sound/clock.ts'
import { beatsOf, LANDS, pitchOf, readChord, readTune, type Track, TRACKS } from '../src/sound/score.ts'

test('every track can be read: bars are whole, chords are known, and long notes belong to their chord', () => {
  assert.equal(pitchOf('A4'), 69); assert.equal(pitchOf('Ab5'), 80)
  assert.throws(() => readTune('C5 D5'))
  const all = Object.entries(TRACKS as Record<string, Track>).flatMap(([n, t]) => [[n, { ...t }], [`${n} by night`, { ...t, ...t.night }]] as [string, Track][])
  for (const [name, t] of all) {
    assert.ok((beatsOf(t, t.meter) * 60) / t.tempo > 60, `${name} is over too soon`)
    for (const f of t.form) assert.ok(t.parts[f.part], `${name}: ${f.part}`)
    for (const [key, p] of Object.entries(t.parts)) {
      const span = (p.bars * t.meter) / p.chords.length
      assert.ok(Number.isInteger(span) && t.meter % span === 0, `${name} ${key}: chords`)
      const notes = readTune(p.tune, t.meter)
      assert.ok(notes.at(-1)!.at < p.bars * t.meter && notes.at(-1)!.at >= (p.bars - 2) * t.meter, `${name} ${key}: ${notes.at(-1)!.at} beats`)
      for (const n of notes) {
        const { root, over } = readChord(p.chords[Math.floor(n.at / span)])
        if (n.beats >= 1) assert.ok(over.includes((n.pitch - root + 120) % 12), `${name} ${key}: beat ${n.at} jars`)
      }
      if (!p.second) continue
      const under = readTune(p.second, t.meter)
      assert.ok(under.at(-1)!.at < p.bars * t.meter)
      for (const n of under) {
        const { root, over } = readChord(p.chords[Math.floor(n.at / span)])
        // The under line may pass through a beat, but not rest on it.
        if (n.beats >= 2) assert.ok(over.includes((n.pitch - root + 120) % 12), `${name} ${key}, second line: beat ${n.at} jars`)
      }
    }
  }
})

test('swing moves what falls between the beats and never the beats', () => {
  for (let b = 0; b < 8; b++) assert.ok(Math.abs(swing(b, 0.6) - b) < 1e-9)
  for (let b = 0; b < 8; b += 0.25) assert.ok(swing(b + 0.25, 0.6) > swing(b, 0.6))
})

test('by night every tune is slower, has fewer notes to the bar, and is as many sections long', () => {
  for (const [name, t] of Object.entries(TRACKS as Record<string, Track>)) {
    const busy = (v: Track | Track['night']) => v.form.reduce((n, f) => n + readTune(v.parts[f.part].tune, t.meter).length, 0) / beatsOf(v, t.meter)
    assert.ok(t.night.tempo < t.tempo, name)
    assert.ok(busy(t.night) < busy(t) * 0.95, `${name}: ${busy(t.night)} notes a beat beside ${busy(t)}`)
    assert.equal(t.night.form.length, t.form.length, name)
  }
})

const only = (region: number) => REGIONS.map((_, i) => (i === region ? 1 : 0))
const DT = 1 / 60

test('each land has a track of its own', () => {
  assert.equal(LANDS.length, REGIONS.length)
  assert.equal(new Set(LANDS).size, LANDS.length)
})

test('crossing a seam, the old track fades and the new one comes up under it: no jump, no gap, no clash', () => {
  const s = new Seams()
  for (let t = 0; t < 8; t += DT) s.step(DT, only(4))
  assert.deepEqual([...s.levels], [[LANDS[4], 1]])
  let last = new Map(s.levels), done = 0
  for (let t = 0; t < 14; t += DT) {
    s.step(DT, only(5))
    const all = [...s.levels.values()]
    for (const [k, v] of s.levels) assert.ok(Math.abs(v - (last.get(k) ?? 0)) < 0.01, 'it jumps')
    assert.ok(Math.hypot(...all.map(loudness)) > 0.45, `nearly silent at ${t}`)
    assert.ok(all.filter(v => v > 0.55).length <= 1, `two at once at ${t}`)
    if (!done && s.levels.get(LANDS[5]) === 1) done = t
    last = new Map(s.levels)
  }
  assert.ok(done > 5 && done < 9, `took ${done} s`)
  assert.deepEqual([...s.levels], [[LANDS[5], 1]])
})

test('neither walking along a seam nor cutting a corner changes the music, and a town has its own at once', () => {
  const s = new Seams()
  for (let t = 0; t < 8; t += DT) s.step(DT, only(1))
  for (let t = 0; t < 20; t += DT) { const o = 0.5 + Math.sin(t * 3) * 0.09, l = REGIONS.map(() => 0); l[1] = 1 - o; l[6] = o; s.step(DT, l) }
  for (let t = 0; t < 0.7; t += DT) s.step(DT, only(6))
  s.step(DT, only(1))
  assert.deepEqual([...s.levels], [[LANDS[1], 1]])
  s.step(DT, only(1), 'wander')
  assert.ok(s.levels.get(LANDS[1])! < 1)
  for (let t = 0; t < 9; t += DT) s.step(DT, only(1), 'wander')
  assert.deepEqual([...s.levels], [['wander', 1]])
})
