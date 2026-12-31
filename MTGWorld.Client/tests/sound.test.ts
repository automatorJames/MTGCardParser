import assert from 'node:assert/strict'
import { readdirSync, readFileSync } from 'node:fs'
import { test } from 'node:test'
import { EFFECTS } from '../src/sound/effects.ts'
import { NOISES } from '../src/sound/noises/index.ts'
import { REGIONS } from '../src/world/area.ts'
import { loudness, Seams } from '../src/sound/seams.ts'
import { Clock, swing } from '../src/sound/clock.ts'
import { isKnown, kindOf } from '../src/sound/kinds.ts'
import { lowOf, strokes } from '../src/sound/hard.ts'
import { arrange, lows } from '../src/sound/music.ts'
import { pieceOf } from '../src/sound/pieces.ts'
import { QUIET } from '../src/sound/quiet.ts'
import { beatsOf, LANDS, pitchOf, readChord, readTune, type Track, TRACKS } from '../src/sound/score.ts'
import { GRADES, homeOf, showdown } from '../src/sound/showdown.ts'
import { GUARDS, AMBUSHERS, COURIERS } from '../src/world/waylayers.ts'
import { ROSTER } from '../src/world/mobs.ts'
import { KEEPS } from '../src/world/guardians/keeps.ts'
import { LODGERS } from '../src/world/guardians/lodgers.ts'
import { PASSES } from '../src/world/guardians/passes.ts'

/** Everything that is played round and round: the lands' music, the quiet, and the showdowns of three keys. */
const LOOPS: Record<string, Track> = { ...TRACKS, ...QUIET }
const DUELS = Object.fromEntries([...LANDS, 'wander' as const].flatMap(l => GRADES.map(g => [`showdown/${l}/${g}`, showdown(l, g)])))

test('every track can be read: bars are whole, chords are known, and long notes belong to their chord', () => {
  assert.equal(pitchOf('A4'), 69); assert.equal(pitchOf('Ab5'), 80)
  assert.throws(() => readTune('C5 D5'))
  const all = Object.entries({ ...LOOPS, ...DUELS }).flatMap(([n, t]) => [[n, { ...t }], [`${n} by night`, { ...t, ...t.night }]] as [string, Track][])
  for (const [name, t] of all) {
    assert.ok((beatsOf(t, t.meter) * 60) / t.tempo > (name.startsWith('showdown') ? 28 : 60), `${name} is over too soon`)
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

test('a clock struck anew has a beat fall just then, and goes on counting', () => {
  const c = new Clock()
  c.turn(3, 90)
  const was = c.beatAt(10.3), n = c.strike(10.3, 132)
  assert.ok(Number.isInteger(n) && n >= was && n < was + 1)
  assert.equal(c.beatAt(10.3), n); assert.ok(Math.abs(c.when(n + 2) - 10.3 - 120 / 132) < 1e-9)
})

test('swing moves what falls between the beats and never the beats', () => {
  for (let b = 0; b < 8; b++) assert.ok(Math.abs(swing(b, 0.6) - b) < 1e-9)
  for (let b = 0; b < 8; b += 0.25) assert.ok(swing(b + 0.25, 0.6) > swing(b, 0.6))
})

test('by night every tune is slower, has fewer notes to the bar, and is as many sections long', () => {
  for (const [name, t] of Object.entries(LOOPS)) {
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
    for (const [k, v] of s.levels) assert.ok(Math.abs(v - (last.get(k) ?? 0)) < 0.02, 'it jumps')
    assert.ok(Math.hypot(...all.map(loudness)) > 0.45, `nearly silent at ${t}`)
    assert.ok(all.filter(v => v > 0.55).length <= 1, `two at once at ${t}`)
    if (!done && s.levels.get(LANDS[5]) === 1) done = t
    last = new Map(s.levels)
  }
  assert.ok(done > 1.2 && done < 2, `took ${done} s`)
  assert.deepEqual([...s.levels], [[LANDS[5], 1]])
})

test('whoever goes to and fro over a border keeps the music they came to, until they have gone for good', () => {
  const s = new Seams(), share = (to: number) => { const l = REGIONS.map(() => 0); l[1] = 1 - to; l[2] = to; return l }
  let turns = 0, was = LANDS[1] as string
  for (let t = 0; t < 40; t += DT) {
    s.step(DT, share(t < 5 ? 0 : 0.5 - Math.cos((t - 5) * 2.2) * 0.32))
    if (s.piece !== was) { turns++; was = s.piece! }
  }
  assert.equal(turns, 1)
  for (let t = 0; t < 2; t += DT) s.step(DT, share(0))
  assert.equal(s.piece, LANDS[1])
  // Well inside, there is nothing left to be slow about.
  for (let t = 0; t < 0.6; t += DT) s.step(DT, share(1))
  assert.equal(s.piece, LANDS[2])
})

test('the walk goes over to the louder of two pieces, and on a beat', () => {
  const s = new Seams(), rate = 1.7
  let beat = 0.3, changed = -1
  for (let t = 0; t < 3; t += DT) { s.step(DT, only(1)); s.follow((beat += DT * rate)) }
  assert.equal(s.lead, LANDS[1])
  for (let t = 0; t < 3 && changed < 0; t += DT) { s.step(DT, only(4)); s.follow((beat += DT * rate)); if (s.lead === LANDS[4]) changed = t }
  assert.ok(beat % 1 < DT * rate + 1e-9, `on ${beat}`)
  assert.ok(changed > 0.4 && changed < 2, `after ${changed} s`)
  s.step(DT, only(4), 'wander'); s.follow(beat + 0.5)
  assert.equal(s.lead, 'wander')
})

test('neither walking along a seam nor cutting a corner changes the music, and a town has its own at once', () => {
  const s = new Seams()
  for (let t = 0; t < 8; t += DT) s.step(DT, only(1))
  for (let t = 0; t < 20; t += DT) { const o = 0.5 + Math.sin(t * 3) * 0.09, l = REGIONS.map(() => 0); l[1] = 1 - o; l[6] = o; s.step(DT, l) }
  for (let t = 0; t < 0.3; t += DT) s.step(DT, only(6))
  s.step(DT, only(1))
  assert.deepEqual([...s.levels], [[LANDS[1], 1]])
  s.step(DT, only(1), 'wander')
  assert.ok(s.cut)
  assert.deepEqual([...s.levels], [['wander', 1]])
  // Out again it is the land's at once, and from there to the next land it is slow.
  s.step(DT, only(1))
  assert.ok(s.cut)
  assert.deepEqual([...s.levels], [[LANDS[1], 1]])
  for (let t = 0; t < 0.6; t += DT) s.step(DT, only(2))
  assert.ok(!s.cut && s.piece === LANDS[2] && s.levels.get(LANDS[1])! > 0.7)
})

test('the quiet has much more silence than notes, no drums, and nothing over nothing under', () => {
  for (const [name, t] of Object.entries(QUIET as Record<string, Track>)) for (const v of [t, t.night]) {
    assert.ok(v.tempo <= 66 && v.form.every(f => !f.drums && !f.second), name)
    for (const p of Object.values(v.parts)) {
      const notes = readTune(p.tune)
      assert.ok(notes.length <= p.bars * 1.3, `${name}: ${notes.length} notes in ${p.bars} bars`)
      assert.ok(p.tune.split('|').filter(b => b.trim() === '_/4').length >= 3, `${name}: it never rests`)
      for (let i = 1; i < notes.length; i++) assert.ok(Math.abs(notes[i].pitch - notes[i - 1].pitch) <= 12, `${name}: a leap at beat ${notes[i].at}`)
    }
  }
})

test('a showdown is in the minor of its land, never far from where it was written, and grows with who sits down', () => {
  for (const land of [...LANDS, 'wander' as const]) {
    const home = homeOf(land)
    const all = GRADES.map(g => pieceOf(`showdown/${land}/${g}`))
    for (const t of all) {
      const first = readChord(t.parts.A.chords[0]), last = readChord(t.parts.A.chords.at(-1)!)
      assert.equal(first.root, home); assert.equal(first.over[1], 3)
      assert.equal(last.root, (home + 7) % 12, 'it comes round by the dominant')
      for (const p of Object.values(t.parts)) for (const n of readTune(p.tune)) assert.ok(n.pitch >= 62 && n.pitch <= 88, `${land}: ${n.pitch}`)
    }
    const busy = (t: Track) => { const v = arrange(t, 4); return (v.reduce((n, s) => n + s.events.length, 0) / v.reduce((n, s) => n + s.beats, 0)) * t.tempo }
    for (let g = 1; g < 5; g++) { assert.ok(all[g].tempo > all[g - 1].tempo); assert.ok(busy(all[g]) > busy(all[g - 1]) * 1.15, `${g + 1} is hardly more than ${g}: ${all.map(busy)}`) }
  }
})

test('no two lines of a showdown go from beat one to beat one in fifths or octaves, and no leading note is doubled', () => {
  for (const [name, t] of Object.entries(DUELS)) for (const f of t.form) {
    const p = t.parts[f.part], next = t.parts[t.form[(t.form.indexOf(f) + 1) % t.form.length].part]
    const at = (q: typeof p, bar: number, line: 'tune' | 'second') => readTune(q[line]!).find(n => n.at === bar * 4)?.pitch
    const voices = Array.from({ length: p.bars + 1 }, (_, b) => { const q = b < p.bars ? p : next, bar = b % p.bars, c = readChord(q.chords[bar]); return { bass: c.bass + 36, tune: at(q, bar, 'tune')!, second: at(q, bar, 'second')!, leading: q.chords[bar].includes('7') && c.over[1] === 4 ? (c.root + 4) % 12 : -1 } })
    for (const [a, b] of [['bass', 'tune'], ['bass', 'second'], ['second', 'tune']] as const) for (let i = 0; i < voices.length; i++) {
      const v = voices[i], gap = (((v[b] - v[a]) % 12) + 12) % 12
      if (v.leading >= 0) assert.ok(gap !== 0 || v[b] % 12 !== v.leading, `${name} ${f.part}, bar ${i + 1}: ${a} and ${b} both have the leading note`)
      const w = voices[i + 1]
      if (!w || (gap !== 0 && gap !== 7)) continue
      const then = (((w[b] - w[a]) % 12) + 12) % 12
      assert.ok(then !== gap || w[b] === v[b] || (w[a] - v[a]) % 12 === 0, `${name} ${f.part}, bar ${i + 1}: ${a} and ${b} in ${gap ? 'fifths' : 'octaves'}`)
    }
  }
})

test('the bass under one who holds a place goes down by half steps, in every key', () => {
  for (const land of [...LANDS, 'wander' as const]) {
    const bass = lows(showdown(land, 6)).slice(0, 8)
    assert.deepEqual(bass.map(p => p - bass[0]), [0, -1, -2, -3, -4, -5, -7, -5], land)
    assert.ok(Math.min(...bass) >= 36)
  }
})

test('everybody one can meet has a flourish of a kind that somebody chose', () => {
  for (const { name } of [...ROSTER, ...GUARDS, ...AMBUSHERS, ...COURIERS]) assert.ok(isKnown(name), name)
  for (const { key } of [...PASSES, ...KEEPS, ...LODGERS]) assert.ok(isKnown(key), key)
  assert.equal(kindOf('bounty/3', 'shivanDragon'), 'dragon')
  assert.equal(kindOf('nobody', undefined), 'beast')
})

test('whatever happens in a keep is to be heard', () => {
  // (Any word will do for a happening, so nothing else notices a sound that isn't there.)
  const keeps = new URL('../src/world/dungeons/keeps/', import.meta.url), found = new Set<string>()
  for (const file of readdirSync(keeps)) for (const [, kind] of readFileSync(new URL(file, keeps), 'utf8').matchAll(/happen(?:At)?\('(\w+)'/g)) found.add(kind)
  assert.ok(found.size > 10)
  for (const kind of found) assert.ok(kind in EFFECTS || kind in NOISES, `no sound: ${kind}`)
})

test('played hard, a tune has a drum on every beat and a bass between them, on the root of whatever chord is on', () => {
  for (const meter of [3, 4]) for (const slow of [false, true]) for (let beat = 0; beat < meter * 2; beat++) {
    const all = [0, 1, 2, 3].map(q => strokes(beat, q, meter, slow))
    assert.ok(all[0].includes('kick') && !all[0].includes('bass'), `beat ${beat} of ${meter}`)
    assert.ok(all.slice(1).some(x => x.includes('bass') || x.includes('high')))
    if (slow) assert.ok(all[2].includes('kick'))
  }
  for (const v of Object.values(LOOPS).flatMap(t => [t, t.night])) for (const c of Object.values(v.parts).flatMap(p => p.chords)) {
    const low = lowOf(c)
    assert.ok(low >= 29 && low <= 40 && low % 12 === readChord(c).bass, c)
  }
})
