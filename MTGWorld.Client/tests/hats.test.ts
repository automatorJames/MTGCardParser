import assert from 'node:assert/strict'
import { test } from 'node:test'
import { paintCharacter, SPRITE_H, SPRITE_W, type View } from '../src/art/characters.ts'
import { HAT_ABOVE, HAT_KEYS, HAT_SIDE, type HatArt, HATS, hatAlone, hatTick, headAt, wear, WORN_H, WORN_W } from '../src/art/hats.ts'
import type { Pixels } from '../src/art/pixels.ts'
import { PASSES } from '../src/world/guardians/passes.ts'
import { KEEPS } from '../src/world/guardians/keeps.ts'
import { HAT_WORDS, REMARKS } from '../src/world/hats/words.ts'
import { ROSTER } from '../src/world/mobs.ts'

const TURN: [View, boolean][] = [['side', false], ['quarter', false], ['front', false], ['quarter', true], ['side', true], ['away', true], ['back', false], ['away', false]]
/** Every picture there is of the hero but for those of an arm held out. */
const STEPS = Array.from({ length: 23 }, (_, i) => i), SORE = [13, 14]
const picture = (p: Pixels) => Buffer.from(p.data).toString('base64')
const isEye = (p: Pixels, x: number, y: number) => { const k = (y * p.w + x) * 4; return p.data[k] === 0x20 && p.data[k + 1] === 0x18 && p.data[k + 2] === 0x2a }
const framesOf = (h: HatArt) => h.frames ?? 1

test('the head is where the hero is painted with one', () => {
  for (const [view, left] of TURN) for (const step of STEPS) {
    const h = headAt(view, step), p = paintCharacter('hero', 0, view, step, left), eyes: number[] = []
    for (let x = 0; x < 8; x++) if (isEye(p, h.x + x, h.y + 4)) eyes.push(x)
    const sore = SORE.includes(step), want = h.view === 'side' ? (h.turned ? [1] : sore ? [5, 6, 7] : [6]) : h.view === 'front' ? (sore ? [1, 2, 5, 6] : [2, 5]) : h.view === 'quarter' ? (sore ? [2, 3, 6, 7] : [3, 6]) : []
    assert.deepEqual(eyes, want, `${view}, step ${step}`)
    assert.ok(p.solid(h.x + 3, h.y - 1) && !p.solid(h.x + 3, h.y - 3), `${view}, step ${step}: the top of the hair`)
  }
})

test('every hat sits on every picture of the player, whole and clear of the eyes', () => {
  const bad = new Set<string>()
  for (const [view, left] of TURN) for (const step of STEPS) {
    const frame = paintCharacter('hero', 3, view, step, left), before = picture(frame), h = headAt(view, step)
    for (const key of HAT_KEYS) for (let t = 0; t < framesOf(HATS[key]); t++) {
      const p = wear(frame, key, view, step, left, t), at = `${key}, ${view}, step ${step}, moment ${t}`
      if (p.w !== WORN_W || p.h !== WORN_H) bad.add(`${at}: the wrong size`)
      for (let x = 0; x < p.w; x++) if (p.solid(x, 0)) bad.add(`${at}: cut off at the top`)
      for (let y = 0; y < p.h; y++) if (p.solid(0, y) || p.solid(p.w - 1, y)) bad.add(`${at}: cut off at a side`)
      for (let y = 4; y < 6; y++) for (let x = 0; x < 8; x++) if (isEye(frame, h.x + x, h.y + y) && !isEye(p, h.x + x + HAT_SIDE, h.y + y + HAT_ABOVE)) bad.add(`${at}: over an eye`)
      // The feet stay where they were.
      for (let x = 0; x < SPRITE_W; x++) if (frame.solid(x, SPRITE_H - 1) !== p.solid(x + HAT_SIDE, WORN_H - 1)) bad.add(`${at}: the feet have moved`)
    }
    assert.equal(picture(frame), before, 'the picture it was given is left alone')
  }
  assert.deepEqual([...bad].slice(0, 20), [])
})

test('no two hats look alike, and none looks the same from in front, from the side and from behind', () => {
  for (const view of ['front', 'side', 'back'] as View[]) assert.equal(new Set(HAT_KEYS.map(k => picture(hatAlone(k, view)))).size, HAT_KEYS.length)
  const frame = (view: View) => paintCharacter('hero', 0, view, 0)
  for (const k of HAT_KEYS) assert.equal(new Set((['front', 'side', 'back'] as View[]).map(v => picture(wear(frame(v), k, v, 0)))).size, 3, k)
})

test('a hat that moves by itself does, and comes round again', () => {
  for (const k of HAT_KEYS) {
    const h: HatArt = HATS[k], n = framesOf(h)
    if (n > 1) assert.ok(new Set(Array.from({ length: n }, (_, t) => picture(hatAlone(k, 'front', t)) + picture(hatAlone(k, 'back', t)))).size > 1, `${k} stands still`)
    assert.equal(hatTick(k, 0), 0)
    assert.ok(Array.from({ length: 200 }, (_, i) => hatTick(k, i * 0.07)).every(t => t >= 0 && t < n))
  }
})

test('every hat has its words, and comes from somewhere', () => {
  assert.equal(HAT_WORDS.length, 25)
  assert.deepEqual(HAT_WORDS.map(h => h.key).sort(), [...HAT_KEYS].sort())
  assert.equal(new Set(HAT_WORDS.map(h => h.name)).size, 25)
  const places = new Set(['shop', 'bounty', 'night', 'sundial', ...ROSTER.map(r => r.look), ...[...PASSES, ...KEEPS].map(g => g.key)])
  for (const h of HAT_WORDS) {
    assert.ok(places.has(h.from), `${h.key} from ${h.from}`)
    assert.ok(Number.isInteger(h.price) && h.price >= 20 && h.price <= 400, h.key)
    assert.ok(h.name.length <= 28 && h.blurb.length < 90, `${h.key}: ${h.name.length}, ${h.blurb.length}`)
    assert.equal(h.opinions.length, 6, h.key)
  }
})

test('what is said is short, clean and never said twice', () => {
  const remarks = Object.values(REMARKS).flat(), all = [...HAT_WORDS.flatMap(h => [h.blurb, ...h.opinions]), ...remarks]
  assert.equal(remarks.length, 40)
  assert.equal(new Set(all.map(s => s.toLowerCase())).size, all.length)
  assert.deepEqual(all.filter(s => s.length >= 90 || /['"\u2014]| {2}|^ | $/.test(s) || !/[.!?][”’]?$/.test(s)), [])
})
