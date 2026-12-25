import assert from 'node:assert/strict'
import { test } from 'node:test'
import { Pixels } from '../src/art/pixels.ts'
import { openSleeve, paintSwag, SIZES, SWAG, type SwagKind } from '../src/art/swag/index.ts'

const kinds = Object.keys(SWAG) as SwagKind[], every = kinds.flatMap(kind => SWAG[kind].map(s => ({ kind, s })))
const painted = new Map(every.map(({ kind, s }) => [s.key, paintSwag(kind, s.key)!]))

test('there is as much swag of each kind as there should be', () => {
  assert.deepEqual(kinds.map(k => [k, SWAG[k].length]), [['mats', 20], ['backs', 16], ['sleeves', 14], ['boxes', 10], ['dice', 12]])
})

test('every piece has a key, a name and a blurb of its own, a fair price, and somewhere it comes from', () => {
  for (const what of ['key', 'name', 'blurb'] as const) assert.equal(new Set(every.map(({ s }) => s[what])).size, every.length, what)
  for (const { s } of every) {
    assert.match(s.key, /^[a-z][A-Za-z]+$/)
    assert.ok(s.name.length > 0 && s.name.length <= 36, `${s.key}: a name of ${s.name.length}`)
    assert.ok(s.blurb.length >= 10 && s.blurb.length < 90, `${s.key}: a blurb of ${s.blurb.length}`)
    assert.ok(Number.isInteger(s.price) && s.price >= 10 && s.price <= 800, `${s.key}: ${s.price} coins`)
    assert.ok(['shop', 'guardian', 'draft', 'set', 'night', 'bounty'].includes(s.from), `${s.key}: from ${s.from}`)
  }
  for (const from of ['shop', 'guardian', 'draft', 'set', 'night', 'bounty']) assert.ok(every.some(({ s }) => s.from === from), from)
})

test('every piece is painted at its size, whole, and unlike any other', () => {
  const seen = new Set<string>()
  for (const { kind, s } of every) {
    const p = painted.get(s.key)!, [w, h] = SIZES[kind]
    assert.deepEqual([p.w, p.h, p.data.length], [w, h, w * h * 4], s.key)
    let on = 0; for (let k = 3; k < p.data.length; k += 4) on += p.data[k] ? 1 : 0
    assert.ok(on >= w * h * (kind === 'mats' ? 1 : kind === 'boxes' || kind === 'dice' ? 0.4 : 0.98), `${s.key}: ${on} of ${w * h} pixels`)
    seen.add(Buffer.from(p.data).toString('base64'))
  }
  assert.equal(seen.size, every.length)
})

test('a piece is painted the same each time', () => {
  for (const { kind, s } of every) { const again = new Pixels(SIZES[kind][0], SIZES[kind][1]); s.paint(again); assert.ok(Buffer.from(again.data).equals(Buffer.from(painted.get(s.key)!.data)), s.key) }
})

test('the middle of a playmat is quiet enough for cards to lie on', () => {
  for (const s of SWAG.mats) {
    const p = painted.get(s.key)!, l = (x: number, y: number) => { const k = (y * p.w + x) * 4; return p.data[k] * 0.3 + p.data[k + 1] * 0.59 + p.data[k + 2] * 0.11 }
    // Six places for a card, each measured by itself: a sky may change slowly from one to the next.
    for (const top of [72, 108]) for (const left of [84, 156, 228]) {
      let sum = 0, square = 0, jump = 0, n = 0
      for (let y = top; y < top + 36; y++) for (let x = left; x < left + 72; x++) { const v = l(x, y); sum += v; square += v * v; jump += Math.abs(v - l(x + 1, y)) > 40 ? 1 : 0; n++ }
      const spread = Math.sqrt(Math.max(0, square / n - (sum / n) ** 2))
      assert.ok(spread < 30, `${s.key} at ${left}, ${top}: tones spread by ${spread.toFixed(1)}`)
      assert.ok(jump / n < 0.08, `${s.key} at ${left}, ${top}: ${(jump / n * 100).toFixed(1)}% of it is hard edges`)
    }
  }
})

test('an opened sleeve shows the card through a window of its size', () => {
  const [w, h] = SIZES.backs
  for (const s of SWAG.sleeves) {
    const p = openSleeve(painted.get(s.key)!)
    let clear = 0; for (let k = 3; k < p.data.length; k += 4) clear += p.data[k] < 40 ? 1 : 0
    assert.ok(clear >= w * h && clear < w * h + 60, `${s.key}: ${clear}`)
    assert.ok(p.solid(4, 90) && p.solid(70, 3), s.key)
  }
})
