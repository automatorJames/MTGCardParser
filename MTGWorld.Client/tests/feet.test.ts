import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Feet, fit, type Footfall, type Pulse, STRETCH } from '../src/feet.ts'
import { WALKS } from '../src/gaits.ts'
import { Clock, halves, swing } from '../src/sound/clock.ts'
import { beatsOf, type Track, TRACKS } from '../src/sound/score.ts'
import { WALK } from '../src/world/sim.ts'

const ALL = Object.entries(TRACKS as Record<string, Track>)

/** Where a track is at a moment, having begun at none. */
function pulse(name: string, t: number, dark = false): Pulse {
  const track = (TRACKS as Record<string, Track>)[name], c = new Clock()
  c.tempo = dark ? track.night.tempo : track.tempo
  return { at: halves(c.beatAt(t), track.swing), until: h => c.when(swing(h / 2, track.swing)) - t, rate: c.tempo / 30, meter: track.meter, late: 0.06, dark, walk: WALKS[name as keyof typeof WALKS] ?? null }
}
/** Walks for a while to a track, and tells when each step was to be heard, and where in the music that is. */
function walk(name: string | null, speed: number, fps: number, { dark = false, from = 0.37, wet = false } = {}) {
  const feet = new Feet(), dt = 1 / fps, heard: (Footfall & { at: number; half: number })[] = []
  let fell = 0, highest = 0
  for (let t = from; t < from + 14; t += dt) {
    feet.step(dt, speed, true, wet, name === null ? null : pulse(name, t, dark))
    if (feet.fell) fell++
    highest = Math.max(highest, feet.pose.up)
    if (feet.heard) { const at = t + feet.heard.wait; heard.push({ ...feet.heard, at, half: name === null ? 0 : pulse(name, at, dark).at }) }
  }
  return { heard, fell, highest }
}

test('the first step falls at once and every other one where the pattern has it, at any frame rate, by day and by night', () => {
  for (const [name, t] of ALL) for (const dark of [false, true]) for (const fps of [30, 60, 144]) for (const from of [0.1, 0.37, 0.62]) {
    const { heard, fell } = walk(name, WALK, fps, { dark, from }), w = WALKS[name as keyof typeof WALKS], what = `${name}${dark ? ' by night' : ''} at ${fps}`
    assert.ok(heard[0].at - from < 0.05, `${what}: late off the mark`)
    assert.ok(Math.abs(fell - heard.length) <= 1, `${what}: ${fell} fell and ${heard.length} were heard`)
    const rate = heard.length / 14
    assert.ok(rate > 1.9 && rate < 6, `${what}: ${rate} steps a second`)
    heard.forEach((h, i) => {
      if (!i) return
      assert.ok(h.at - heard[i - 1].at > 0.08, `${what}: two steps on top of each other`)
      const six = Math.round(h.half * 2), bar = t.meter * 4, off = Math.abs(pulse(name, h.at, dark).until(six / 2))
      assert.ok(off < 0.001, `${what}: ${off * 1000} ms off`)
      if (w) assert.match(w.bars[Math.floor(six / bar) % w.bars.length][six % bar], dark ? /[Xx+*]/ : /[Xx.+*]/, `${what}: a step where there is none`)
    })
    // And none of them is missed out, but for one or two on top of the first.
    if (w) {
      let want = 0
      const last = Math.round(heard.at(-1)!.half * 2)
      for (let six = Math.ceil(pulse(name, from + 0.3, dark).at * 2); six <= last; six++) if ((dark ? 'Xx+' : 'Xx.+').includes(w.bars[Math.floor(six / bar(t)) % w.bars.length][six % bar(t)])) want++
      assert.ok(Math.abs(heard.filter(h => h.at > from + 0.3).length - want) <= 1, `${what}: ${heard.length} of ${want}`)
    }
  }
  function bar(t: Track) { return t.meter * 4 }
})

test('a pattern comes round with the sections of its tune, and is written right', () => {
  for (const [name, w] of Object.entries(WALKS)) {
    const t = (TRACKS as Record<string, Track>)[name]
    for (const b of w.bars) { assert.equal(b.length, t.meter * 4, `${name}: ${b}`); assert.match(b, /^[X*][-Xx.+*]*$/) }
    for (const v of [t, t.night]) for (const f of v.form) assert.equal(v.parts[f.part].bars % w.bars.length, 0, name)
    assert.ok(beatsOf(t, t.meter) > 0)
  }
})

test('the skipper hops twice on each foot, and the shambler always comes down hard on the same one', () => {
  const skip = walk('jig', WALK, 60).heard.slice(2, 8).map(h => h.left)
  assert.ok(skip.some((l, i) => i > 0 && l === skip[i - 1]) && skip.includes(true) && skip.includes(false))
  for (const h of walk('tiptoe', WALK, 60).heard) assert.equal(h.left, h.force === 2)
  // No one's feet leave the ground by much in no-man's land.
  assert.equal(walk('flats', WALK, 60).highest, 0)
  assert.ok(walk('jig', WALK, 60).highest > 0.15)
})

test('in water it is always the left and then the right, slow and quite even, whatever the tune or with none', () => {
  for (const name of [...ALL.map(([n]) => n), null]) for (const dark of [false, true]) for (const from of [0.1, 0.37, 0.8]) {
    const { heard } = walk(name, WALK / 2, 60, { wet: true, dark, from }), apart = heard.slice(2).map((h, i) => h.at - heard[i + 1].at)
    heard.forEach((h, i) => { assert.equal(h.gait, 'wade'); assert.equal(h.left, i % 2 === 0, `${name}: out of turn`) })
    assert.ok(Math.max(...apart) - Math.min(...apart) < 0.04, `${name}: from ${Math.min(...apart)} to ${Math.max(...apart)} s`)
    assert.ok(apart[0] > 0.4 && apart[0] < 0.85, `${name}: ${apart[0]} s`)
    assert.equal(new Set(heard.slice(1).map(h => h.force)).size, 1)
  }
})

test('each gait has a flourish, at its height just where it is written, between two steps', () => {
  for (const [name, w] of Object.entries(WALKS)) for (const dark of [false, true]) for (const fps of [30, 144]) {
    const feet = new Feet(), dt = 1 / fps, bar = w.bars[0].length, seen: number[] = [], legs = new Set<number>(), plain = new Set<number>()
    for (let t = 0.2; t < 100; t += dt) {
      const p = pulse(name, t, dark)
      feet.step(dt, WALK, true, false, p)
      const six = Math.floor(p.at * 2), here = w.bars[Math.floor(six / bar) % w.bars.length][six % bar]
      ;(here === '*' ? legs : plain).add(feet.pose.legs)
      if (feet.flourish !== null) { assert.equal(feet.heard, null); seen.push(pulse(name, t + feet.flourish, dark).at * 2) }
      assert.ok(Math.abs(feet.pose.tilt) + Math.abs(feet.pose.lean) < 0.08, 'the arms and legs do the talking')
    }
    assert.ok(seen.length >= 1, `${name}: ${seen.length}`)
    for (const s of seen) { assert.ok(Math.abs(s - Math.round(s)) < 1e-6); assert.equal(w.bars[Math.floor(Math.round(s) / bar) % w.bars.length][Math.round(s) % bar], '*') }
    // Every other time it comes round, and never the first bar.
    const stars = w.bars.filter(b => b.includes('*')).length, came = (pulse(name, 100, dark).at * 2 * stars) / (bar * w.bars.length)
    assert.ok(seen.length >= Math.floor(came / 2) && seen.length <= Math.ceil(came / 2), `${name}: ${seen.length} of ${came}`)
    for (let i = 1; i < seen.length; i++) assert.ok(Math.abs(seen[i] - seen[i - 1] - (bar * w.bars.length * 2) / stars) < 1, `${name}: ${seen}`)
    assert.ok(legs.size > 0)
  }
  const flats = new Feet()
  for (let t = 0.2; t < 40; t += 1 / 60) { flats.step(1 / 60, WALK, true, false, pulse('flats', t)); assert.equal(flats.flourish, null) }
})

test('a flourish is only for one who has walked for a bar without a stop', () => {
  // The forest's comes three beats and more into the eighth bar.
  const at = 7 * 16 + 12, bar = (4 * 60) / TRACKS.glade.tempo, star = pulse('glade', 0).until(at / 2)
  for (const [before, want] of [[bar * 0.7, 0], [bar * 1.6, 1]]) {
    const feet = new Feet()
    let seen = 0
    for (let t = star - bar * 4; t < star + 0.5; t += 1 / 60) { feet.step(1 / 60, t < star - before && t > star - before - 0.2 ? 0 : WALK, true, false, pulse('glade', t)); if (feet.flourish !== null) seen++ }
    assert.equal(seen, want, `${before} s before`)
  }
})

test('going slowly it is a plain walk; with no beat the ground covered settles it', () => {
  assert.ok(walk('parade', WALK * 0.4, 60).heard.every(h => h.gait === 'plain'))
  assert.ok(walk('parade', WALK * 0.4, 60).heard.length < walk('parade', WALK, 60).heard.length * 0.7)
  assert.ok(Math.abs(walk(null, WALK, 60).heard.length - (14 * WALK) / 0.8) < 4)
})

test('a jump is made to come down with the music, and never lasts much longer or shorter for it', () => {
  const natural = 0.562
  let beats = 0, n = 0, missed = 0
  for (const [name] of ALL) for (const dark of [false, true]) for (const least of [STRETCH.short, STRETCH.clearing]) for (let t = 0.05; t < 6; t += 0.037) {
    const p = pulse(name, t, dark), long = fit(natural, least, STRETCH.long, p), down = pulse(name, t + long, dark).at * 2
    assert.ok(long >= natural * least - 1e-9 && long <= natural * STRETCH.long + 1e-9)
    if (least < 1) { if (Math.abs(down - Math.round(down)) > 1e-6) missed++; n++; if (Math.abs(down / 2 - Math.round(down / 2)) < 1e-6) beats++ }
  }
  // Where the music is very slow there may be nothing near enough.
  assert.ok(missed / n < 0.04, `${missed} of ${n} missed`)
  assert.ok(beats / n > 0.6, `only ${beats} of ${n} on a beat or the and of one`)
})

test('a jump made on a beat as it is heard comes down on the next, or where that is too far off on the half, for a hand a little early or late as well', () => {
  const natural = 0.562
  for (const [name, t] of ALL) for (const dark of [false, true]) {
    const beat = 60 / (dark ? t.night.tempo : t.tempo), lands = []
    for (let ms = -40; ms <= 40; ms += 10) {
      const now = 40 * beat + pulse(name, 0).late + ms / 1000, p = pulse(name, now, dark)
      lands.push(+(pulse(name, now + fit(natural, STRETCH.short, STRETCH.long, p), dark).at / 2 - 40).toFixed(3))
    }
    // The slow ones are between the two.
    assert.ok(lands.every(l => l === 1 || (l === 0.5 && beat > 0.7)), `${name} ${dark ? 'by night' : ''}: ${lands}`)
  }
})

test('a jump that follows another at once keeps on coming down with the music', () => {
  for (const [name, t] of ALL) for (const dark of [false, true]) {
    let now = (40 * 60) / (dark ? t.night.tempo : t.tempo)
    for (let i = 0; i < 6; i++) {
      now += fit(0.562, STRETCH.short, STRETCH.long, { ...pulse(name, now + 1e-6, dark), late: 0 })
      const at = pulse(name, now, dark).at
      assert.ok(Math.abs(at - Math.round(at)) < 1e-3, `${name} ${dark}: jump ${i} at ${at / 2}`)
      if (60 / t.tempo < 0.7 && !dark) assert.ok(Math.abs(at / 2 - Math.round(at / 2)) < 1e-3, `${name}: jump ${i} off the beat at ${at / 2}`)
    }
  }
})

test('the clock glides from one tempo to another without skipping a beat, and swing can be undone', () => {
  const c = new Clock()
  let was = c.beatAt(0)
  for (let t = 0.05; t < 10; t += 0.05) { c.turn(t, 138 - t * 7); const b = c.beatAt(t); assert.ok(b > was && b - was < 0.13); was = b; assert.ok(Math.abs(c.when(c.beatAt(t + 1)) - t - 1) < 1e-9) }
  for (const late of [0.5, 0.6, 0.64]) for (let b = -2; b < 6; b += 0.13) assert.ok(Math.abs(halves(swing(b, late), late) - b * 2) < 1e-9)
})
