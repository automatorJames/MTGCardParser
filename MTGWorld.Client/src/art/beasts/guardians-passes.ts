import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, IRON, membrane, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  p.poly([[x0 + u, y0 + v], [x1 + u, y1 + v], [x1 - u, y1 - v], [x0 - u, y0 - v]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** One of four things, by the step: they hardly walk, so each step is a moment of a fidget. */
const at = <T>(step: number, a: T, b: T, c: T, d: T): T => [a, b, c, d][step % 4]
/** Small letters, three by five, a string of fifteen bits each. */
const LETTERS: Record<string, string> = { P: '110101110100100', U: '101101101101111', L: '100100100100111' }
const letters = (p: Pixels, x: number, y: number, text: string, f: RGB) => [...text].forEach((c, i) => [...LETTERS[c]].forEach((b, k) => { if (b === '1') p.set(x + i * 4 + (k % 3), y + Math.floor(k / 3), f) }))

/** Those who hold the passes. */
export const GUARDIANS_PASSES = {
  /** A heron of a clerk, all leg and neck, in a waistcoat and a green eyeshade, stamping a form. */
  quibble: { w: 72, h: 94, body: 31, paint(p, view, step) {
    const cx = 34, foot = 92, d = sink(step), side = view === 'side', back = view === 'back', up = at(step, 5, 9, 5, 0)
    const gray = hex('#8fa3bd'), pale = hex('#eef2f5'), coat = hex('#2f4778'), leg = hex('#d39a45'), beak = hex('#f0a93a'), shade = hex('#3fae74'), black = hex('#26263a'), red = hex('#d0403c'), paper = hex('#fbf6e4')
    const shank = (x: number, lift: number, f: RGB, dir: number) => {
      if (lift) { bar(p, [x, 62], [x + dir * 6, 74], 2.4, f); p.ellipse(x + dir * 6, 74, 2, 2, f); bar(p, [x + dir * 6, 74], [x + dir, 82], 2.2, f); p.line(x + dir, 82, x + dir * 4, 85, f, 2); p.line(x + dir, 82, x - dir * 2, 85, f, 2); return }
      p.rect(x - 1, 62, 3, foot - 62, slab(f, x - 1, 3)); p.ellipse(x + 0.5, 76, 2.5, 2.5, f)
      if (side) { p.rect(x - 4, foot - 1, 12, 2, f); p.rect(x + 7, foot, 2, 1, lit(f, 0.6)) } else { p.line(x, foot - 3, x - 5, foot, f, 2); p.line(x, foot - 3, x + 5, foot, f, 2); p.rect(x, foot - 2, 2, 3, lit(f, 1.2)) }
    }
    const stamp = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 3, 2.6, lit(WOOD, 1.2)); q.rect(x - 1, y + 2, 3, 4, WOOD); q.rect(x - 5, y + 6, 11, 4, slab(WOOD, x - 5, 11)); q.rect(x - 5, y + 10, 11, 1, red) }
    const form = (q: Pixels, x: number, y: number, w: number) => { q.poly([[x + 2, y - 2], [x + w + 2, y - 2], [x + w, y + 7], [x, y + 7]], WOOD); q.poly([[x + 4, y - 1], [x + w, y - 1], [x + w - 2, y + 5], [x + 2, y + 5]], paper); q.rect(x + 5, y + 1, 5, 1, IRON); q.rect(x + 4, y + 3, 7, 1, IRON); q.rect(x + w - 7, y, 5, 4, red); q.rect(x + w - 6, y + 1, 3, 2, paper) }
    if (side) {
      shank(cx - 5, 0, lit(leg, 0.72), 1); shank(cx + 1, step === 2 ? 1 : 0, leg, 1)
      // Coat tails, and a tail of his own under them.
      p.poly([[cx - 12, 50 + d], [cx - 26, 66 + d], [cx - 22, 70 + d], [cx - 4, 64]], lit(gray, 0.75)); p.poly([[cx - 12, 46 + d], [cx - 24, 70 + d], [cx - 17, 71 + d], [cx - 13, 66 + d], [cx - 10, 71 + d], [cx, 62]], lit(coat, 0.8))
      p.ellipse(cx - 3, 51 + d, 13, 15, ball(coat, cx - 3, 51 + d, 13, 15)); p.poly([[cx + 5, 40 + d], [cx + 10, 46 + d], [cx + 10, 56 + d], [cx + 5, 62 + d], [cx + 3, 50 + d]], pale); for (let i = 0; i < 3; i++) p.set(cx + 4, 48 + i * 5 + d, GOLD)
      limb(p, [[cx + 3, 41 + d], [cx + 9, 33 + d], [cx + 3, 24 + d], [cx + 5, 15 + d]], 6, pale); for (let i = 0; i < 5; i++) p.rect(cx + 7 - Math.abs(i - 1), 35 - i * 3 + d, 2, 1, gray)
      p.poly([[cx + 3, 38 + d], [cx + 10, 36 + d], [cx + 10, 42 + d], [cx + 4, 41 + d]], red)
      const hx = cx + 6, hy = 13 + d
      p.poly([[hx - 2, hy - 5], [hx - 13, hy + at(step, 0, 2, 0, -1)], [hx - 20, hy + at(step, 5, 8, 5, 3)], [hx - 11, hy + 3], [hx - 3, hy + 1]], black)
      orb(p, hx, hy, 6.5, 5.6, pale); p.poly([[hx + 4, hy - 2], [hx + 29, hy + 4], [hx + 28, hy + 5], [hx + 4, hy + 4]], beak); p.line(hx + 4, hy + 1, hx + 26, hy + 4, lit(beak, 0.62)); p.rect(hx + 7, hy, 2, 1, lit(beak, 0.5))
      p.rect(hx - 6, hy - 4, 11, 2, black); p.poly([[hx + 3, hy - 5], [hx + 12, hy - 1], [hx + 11, hy + 1], [hx + 3, hy - 2]], shade)
      p.ellipse(hx + 2.5, hy + 0.5, 2.6, 2.6, GOLD); p.ellipse(hx + 2.5, hy + 0.5, 1.7, 1.7, WHITE); p.set(hx + 3, hy, INK); p.set(hx + 3, hy + 1, INK); p.line(hx - 4, hy, hx, hy, GOLD)
      before(p, q => { form(q, cx + 12, 58 + d, 17); limb(q, [[cx - 1, 46 + d], [cx + 2, 60 + d], [cx + 13, 63 + d]], 5, lit(gray, 0.85)) })
      before(p, q => { stamp(q, cx + 21, 43 + d - up); limb(q, [[cx - 3, 44 + d], [cx + 6, 52 + d - up * 0.4], [cx + 19, 45 + d - up]], 6, gray); for (let i = 0; i < 3; i++) q.line(cx + 1 + i * 3, 52 + d - up * 0.4 - i, cx - 1 + i * 3, 57 + d - up * 0.4 - i, lit(gray, i % 2 ? 0.7 : 1.15), 2) })
      return
    }
    shank(cx - 7, step === 2 ? 1 : 0, leg, back ? 1 : -1); shank(cx + 6, 0, lit(leg, 0.82), 1)
    if (!back) { p.poly([[cx - 11, 56], [cx - 13, 72 + d], [cx - 7, 73 + d], [cx, 60], [cx + 7, 73 + d], [cx + 13, 72 + d], [cx + 11, 56]], lit(coat, 0.7)) }
    p.ellipse(cx, 51 + d, 14, 15, ball(back ? coat : gray, cx, 51 + d, 14, 15))
    const head = (q: Pixels) => {
      const hy = 14 + d
      if (back) { q.rect(cx - 6, hy - 5, 13, 2, shade); orb(q, cx, hy, 6.6, 6, pale); q.rect(cx - 6, hy - 2, 13, 2, black); q.poly([[cx - 3, hy - 5], [cx + 3, hy - 5], [cx + 4, hy + 6], [cx + 7 + at(step, 0, 1, 0, -1), hy + 19], [cx + 1, hy + 9]], black); return }
      q.poly([[cx + 3, hy - 5], [cx + 13, hy - 1], [cx + 15 + at(step, 0, 1, 0, -1), hy + 11], [cx + 9, hy + 3]], black)
      orb(q, cx, hy, 6.8, 6, pale)
      q.poly([[cx - 4, hy + 1], [cx + 4, hy + 1], [cx + 2, hy + 11], [cx, hy + 19], [cx - 2, hy + 11]], slab(beak, cx - 4, 8)); q.line(cx, hy + 6, cx, hy + 17, lit(beak, 0.6)); q.set(cx - 2, hy + 4, lit(beak, 0.5)); q.set(cx + 1, hy + 4, lit(beak, 0.5))
      for (const e of [-1, 1]) { const x = cx + e * 4.5; q.ellipse(x, hy + 0.5, 3.4, 3.2, GOLD); q.ellipse(x, hy + 0.5, 2.4, 2.3, WHITE); q.rect(x - 0.5 + (step === 3 ? 0 : e * -0.6), hy + (step === 3 ? 1 : 0), 1, 2, INK) }
      q.rect(cx - 1, hy - 1, 2, 1, GOLD); q.poly([[cx - 8, hy - 2], [cx - 5, hy - 6], [cx + 5, hy - 6], [cx + 8, hy - 2]], shade); q.rect(cx - 8, hy - 3, 16, 1, lit(shade, 1.35)); q.rect(cx - 6, hy - 6, 12, 1, black)
    }
    if (back) {
      p.poly([[cx - 10, 50 + d], [cx - 13, 73 + d], [cx - 6, 75 + d], [cx, 62], [cx + 6, 75 + d], [cx + 13, 73 + d], [cx + 10, 50 + d]], slab(coat, cx - 13, 26)); p.line(cx, 40 + d, cx, 62 + d, lit(coat, 0.6)); p.rect(cx - 5, 56 + d, 3, 2, GOLD); p.rect(cx + 3, 56 + d, 3, 2, GOLD)
      limb(p, [[cx, 40 + d], [cx - 4, 31 + d], [cx + 2, 23 + d], [cx, 15 + d]], 7, pale); p.rect(cx - 5, 37 + d, 10, 3, red); before(p, head)
      before(p, q => limb(q, [[cx - 12, 44 + d], [cx - 19, 52 + d], [cx - 16, 50 + d - up]], 6, gray)); before(p, q => { stamp(q, cx - 16, 40 + d - up); q.rect(cx - 18, 42 + d - up, 5, 3, gray) }); before(p, q => limb(q, [[cx + 12, 44 + d], [cx + 17, 55 + d], [cx + 12, 62 + d]], 6, lit(gray, 0.85)))
      return
    }
    p.poly([[cx - 13, 47 + d], [cx - 7, 38 + d], [cx, 54 + d], [cx, 65 + d], [cx - 10, 61 + d]], slab(coat, cx - 13, 26)); p.poly([[cx + 13, 47 + d], [cx + 7, 38 + d], [cx, 54 + d], [cx, 65 + d], [cx + 10, 61 + d]], lit(coat, 0.8)); p.poly([[cx - 7, 38 + d], [cx + 7, 38 + d], [cx, 54 + d]], pale)
    limb(p, [[cx, 40 + d], [cx + 4, 32 + d], [cx - 3, 24 + d], [cx, 15 + d]], 7, pale); p.rect(cx + 1, 33 + d, 2, 2, gray); p.rect(cx - 2, 27 + d, 2, 2, gray)
    before(p, q => { q.poly([[cx - 7, 36 + d], [cx, 39 + d], [cx + 7, 36 + d], [cx + 7, 43 + d], [cx, 40 + d], [cx - 7, 43 + d]], red); q.rect(cx - 1, 38 + d, 3, 3, lit(red, 0.7)) })
    before(p, head)
    before(p, q => { form(q, cx - 13, 58 + d, 20); limb(q, [[cx - 13, 45 + d], [cx - 20, 55 + d], [cx - 12, 63 + d]], 6, gray); for (let i = 0; i < 3; i++) q.rect(cx - 13 + i * 2, 62 + d + (i % 2), 2, 3, lit(gray, i % 2 ? 0.75 : 1.15)) })
    before(p, q => { stamp(q, cx - 2, 44 + d - up); limb(q, [[cx + 13, 45 + d], [cx + 20, 53 + d - up * 0.5], [cx + 1, 46 + d - up]], 6, lit(gray, 0.88)); q.rect(cx - 4, 44 + d - up, 5, 3, lit(gray, 1.1)) })
  } },

  /** A newt in a top hat, not up to anyone's belt; and out of his feet his shadow, which is, and has claws and a smile. */
  percival: { w: 88, h: 88, body: 31, paint(p, view, step) {
    const cx = 44, foot = 86, d = sink(step), side = view === 'side', back = view === 'back'
    const dusk = hex('#3b2f63'), deep = hex('#241b40'), rim = hex('#6a58a8'), skin = hex('#58a878'), belly = hex('#ff9a3c'), cape = hex('#2a2438'), lining = hex('#c8324a'), eye = hex('#fff3b0')
    const gloom: Fill = (x, y) => { const t = (y - 8) / 78 + Math.sin(x * 0.55 + Math.sin(y * 0.09 + step * 1.57) * 1.4) * 0.09 + ((x + y) % 2 ? 0.035 : -0.035); return t > 0.66 ? deep : t < 0.22 ? lit(dusk, 1.14) : t > 0.5 ? lit(dusk, 0.8) : dusk }
    const claw = (q: Pixels, x: number, y: number, dir: number, down: number) => { q.ellipse(x, y, 5, 4.5, gloom); for (let i = 0; i < 4; i++) q.poly([[x - 5 + i * 2.8, y], [x - 2 + i * 2.8, y], [x - 5 + i * 3.4 + dir * 2, y + down * (11 - Math.abs(i - 1.5) * 1.6)]], i % 2 ? rim : lit(rim, 0.8)) }
    const hat = (q: Pixels, x: number, y: number, k: number, f: Fill, band: RGB) => { q.poly([[x - 7 * k, y - 14 * k], [x + 7 * k, y - 14 * k], [x + 5.5 * k, y], [x - 5.5 * k, y]], f); q.rect(x - 9.5 * k, y - 1 * k, 19 * k, 2.4 * k, f); q.rect(x - 5.5 * k, y - 4 * k, 11 * k, 2 * k, band) }
    // Gregory. He stands on Percival's own feet, and thins to nothing there.
    p.ellipse(side ? cx - 2 : cx, foot - 2, 17, 2.6, deep)
    if (side) {
      const n = d + at(step, 0, 0, 1, 0)
      p.poly([[cx + 6, foot - 1], [cx - 16, foot - 6], [cx - 30, 62], [cx - 34 + at(step, 0, 1, 2, 1), 44], [cx - 26, 30 + n], [cx - 6, 24 + n], [cx + 8, 32 + n], [cx + 4, 46], [cx - 6, 58], [cx + 2, 72]], gloom)
      for (let i = 0; i < 5; i++) p.poly([[cx - 31 + i * 2, 38 + i * 8], [cx - 39 + i * 3 + at(step, 0, 1, 0, -1), 35 + i * 8], [cx - 30 + i * 2, 31 + i * 8]], dusk)
      before(p, q => { q.ellipse(cx + 2, 28 + n, 14, 10, gloom); q.poly([[cx + 6, 21 + n], [cx + 25, 27 + n], [cx + 26, 33 + n], [cx + 8, 38 + n]], gloom); hat(q, cx - 3, 20 + n, 1.3, gloom, rim) })
      p.poly([[cx + 7, 31 + n], [cx + 24, 30 + n], [cx + 20, 35 + n], [cx + 10, 36 + n]], eye); for (let i = 0; i < 5; i++) p.rect(cx + 9 + i * 3, 31 + n, 1, 5, deep); p.line(cx + 7, 33 + n, cx + 21, 33 + n, deep)
      if (step === 3) p.line(cx + 7, 25 + n, cx + 12, 25 + n, eye, 2); else { p.ellipse(cx + 10, 25 + n, 3.6, 3, eye); p.rect(cx + 11, 25 + n, 2, 2, deep) }
      before(p, q => { limb(q, [[cx - 14, 38 + n], [cx + 2, 48 + n], [cx + 18, 42 + n + at(step, 0, 2, 0, -3)]], 7, gloom); claw(q, cx + 22, 43 + n + at(step, 0, 2, 0, -3), 1, 1) })
    } else {
      const a = at(step, 0, 2, 0, -1), wave = step === 2 ? 1 : 0
      p.poly([[cx - 3, foot - 1], [cx - 9, 74], [cx - 20, 62], [cx - 22 + a, 44], [cx - 19, 34 + d], [cx + 19, 34 + d], [cx + 22 + a, 44], [cx + 20, 62], [cx + 9, 74], [cx + 3, foot - 1]], gloom)
      for (const e of [-1, 1]) for (let i = 0; i < 3; i++) p.poly([[cx + e * (20 - i * 3), 58 + i * 6], [cx + e * (28 - i * 4) + a, 66 + i * 6], [cx + e * (14 - i * 3), 66 + i * 6]], deep)
      for (const e of [-1, 1]) before(p, q => {
        const w = e > 0 && wave, x = cx + e * (w ? 34 : 33), y = (w ? 20 : 25) + d + (e < 0 ? a : -a)
        limb(q, [[cx + e * 17, 39 + d], [cx + e * 30, 44 + d], [x, y + 4]], 8, gloom); claw(q, x, y, w ? 1 : e * 0.6, w ? -1 : 1)
      })
      before(p, q => {
        q.ellipse(cx, 30 + d, 17, 11, gloom); for (const e of [-1, 1]) q.poly([[cx + e * 14, 25 + d], [cx + e * 25, 22 + d + a * 0.5], [cx + e * 15, 34 + d]], gloom); hat(q, cx, 20 + d, 1.3, gloom, back ? dusk : rim)
        if (back) return
        for (const e of [-1, 1]) if (step === 3) { q.line(cx + e * 11, 29 + d, cx + e * 7.5, 26 + d, eye, 2); q.line(cx + e * 7.5, 26 + d, cx + e * 4, 29 + d, eye, 2) } else { q.ellipse(cx + e * 7.5, 28 + d, 4, 3.4, eye); q.rect(cx + e * 7.5 - 1 , 28 + d, 2, 3, deep) }
        q.poly([[cx - 12, 33 + d], [cx, 35 + d], [cx + 12, 33 + d], [cx + 7, 39 + d], [cx - 7, 39 + d]], eye); for (let i = -3; i <= 3; i++) q.rect(cx + i * 3.2 - 0.5, 33 + d, 1, 7, deep); q.line(cx - 11, 36 + d, cx + 10, 36 + d, deep)
      })
    }
    // Percival.
    const x = side ? cx + 9 : cx, y = foot
    before(p, q => {
      if (side) {
        q.line(x - 4, y - 3, x - 11, y - 2, skin, 3); q.line(x - 11, y - 2, x - 15, y - 5 + at(step, 0, -1, 0, 1), skin, 2)
        q.rect(x - 3, y - 4, 3, 4, lit(skin, 0.75)); q.rect(x + 1, y - 4, 3, 4, skin); q.rect(x + 2, y - 1, 4, 1, skin)
        q.poly([[x - 1, y - 12], [x + 4, y - 11], [x + 5, y - 4], [x - 3, y - 4]], belly); q.poly([[x - 1, y - 13], [x + 2, y - 12], [x - 1, y - 3], [x - 7 - d, y - 2]], cape); q.line(x + 1, y - 11, x - 1, y - 3, lining)
        orb(q, x + 2, y - 15, 6, 4.6, skin); q.rect(x + 6, y - 15, 4, 3, skin); q.line(x + 4, y - 13, x + 9, y - 13, INK); q.ellipse(x + 3.5, y - 17.5, 2.4, 2.4, WHITE); q.rect(x + 4, y - 18, 1, 2, INK)
        q.rect(x - 4, y - 20, 10, 1, cape); q.rect(x - 2, y - 26, 7, 6, cape); q.rect(x - 2, y - 22, 7, 1, lining)
        q.line(x + 2, y - 8, x + 7, y - 8 - at(step, 0, 1, 0, -1), lit(skin, 1.15), 2); q.rect(x + 8, y - 10 - at(step, 0, 1, 0, -1), 2, 3, lit(skin, 1.15))
        return
      }
      const h = at(step, 0, 2, 0, -1)
      if (back) q.line(x + 2, y - 3, x + 9, y - 1, skin, 3)
      q.rect(x - 4, y - 4, 3, 4, skin); q.rect(x + 1, y - 4, 3, 4, lit(skin, 0.8)); q.rect(x - 6, y - 1, 5, 1, skin); q.rect(x + 1, y - 1, 5, 1, lit(skin, 0.8))
      if (!back) { q.poly([[x - 4, y - 13], [x + 4, y - 13], [x + 8, y - 3], [x - 8, y - 3]], cape); q.poly([[x - 4, y - 12], [x + 4, y - 12], [x + 6, y - 4], [x - 6, y - 4]], lining); orb(q, x, y - 7, 4.4, 5, belly) }
      for (const e of [-1, 1]) { q.line(x + e * 4 - 1, y - 10, x + e * 9 - 1, y - 13 - h * e, skin, 2); for (const u of [-1, 0, 1]) q.set(x + e * 10 - 0.5 + u, y - 15 - h * e + Math.abs(u), skin) }
      if (back) { q.poly([[x - 4, y - 13], [x + 4, y - 13], [x + 7, y - 2], [x - 7, y - 2]], slab(cape, x - 7, 14)); q.rect(x - 7, y - 3, 14, 1, lining) }
      orb(q, x, y - 15, 6.6, 4.6, skin)
      if (!back) { for (const e of [-1, 1]) { q.ellipse(x + e * 4, y - 17.5, 2.6, 2.6, WHITE); q.rect(x + e * 4 - (e < 0 ? 0 : 1), y - 18, 1, 2, INK) } q.rect(x - 3, y - 13, 6, 1, INK); if (d) q.rect(x - 2, y - 13, 4, 2, INK) }
      q.rect(x - 5, y - 20, 11, 1, cape); q.rect(x - 3, y - 26, 7, 6, slab(cape, x - 3, 7)); q.rect(x - 3, y - 22, 7, 1, lining)
    })
  } },

  /** A demon as wide as his kitchen, under a singed white hat, with a pot of something on his arm. */
  brimble: { w: 96, h: 94, body: 31, paint(p, view, step) {
    const cx = 48, foot = 92, d = sink(step), side = view === 'side', back = view === 'back', lift = at(step, 0, 3, 0, -2)
    const hide = hex('#c04438'), dark = lit(hide, 0.66), linen = hex('#f4ecda'), fold = hex('#cfc3ad'), black = hex('#2a2030'), horn = hex('#e9d6a4'), soot = hex('#55484e'), iron = hex('#4d5363'), soup = hex('#8fb040'), trouser = hex('#4a4a68')
    const leg = (x: number, f: number) => { p.poly([[x - 8, 72], [x + 8, 72], [x + 6, foot - 4], [x - 6, foot - 4]], (a, b) => lit((Math.floor(a / 3) + Math.floor(b / 3)) % 2 ? trouser : linen, f)); p.ellipse(x + (side ? 3 : 0), foot - 1.5, side ? 9 : 7.5, 3, lit(black, f + 0.1)); p.rect(x + (side ? 6 : 0), foot - 4, 1, 4, dark) }
    const pot = (q: Pixels, x: number, y: number) => {
      q.poly([[x - 11, y], [x + 11, y], [x + 9, y + 11], [x + 5, y + 14], [x - 5, y + 14], [x - 9, y + 11]], slab(iron, x - 11, 22)); q.ellipse(x, y, 12, 3, lit(iron, 1.3)); q.ellipse(x, y, 10, 2, soup)
      q.set(x - 4 + at(step, 0, 1, 2, 1), y, lit(soup, 1.5)); q.rect(x + 2 - at(step, 0, 1, 2, 1), y - 1, 2, 1, lit(soup, 1.4)); q.rect(x + 5, y - 2, 3, 2, hex('#e8894a')); q.line(x + 11, y + 2, x + 9, y + 9, soup, 2)
    }
    const toque = (q: Pixels, x: number, y: number) => {
      for (const [u, v, k] of [[-9, -12, 6.5], [8, -12, 6.5], [-3, -16, 7], [5, -16, 6], [0, -11, 7]]) q.ellipse(x + u, y + v, k, k * 0.86, ball(linen, x, y - 11, 14, 9))
      q.rect(x - 9, y - 8, 18, 9, slab(linen, x - 9, 18)); for (let i = 0; i < 4; i++) q.rect(x - 6 + i * 4, y - 8, 1, 8, fold); q.rect(x - 9, y, 18, 1, fold)
      // It has been too near the stove.
      q.ellipse(x + 11, y - 14, 3.6, 3.4, soot); q.rect(x + 7, y - 16, 2, 2, soot); q.rect(x + 9, y - 10, 2, 1, soot)
    }
    const spoon = (q: Pixels, x: number, y: number) => { q.line(x, y + 8, x, y - 16, STEEL, 2); q.ellipse(x + 1, y - 19, 5.4, 4.4, lit(IRON, 1.2)); q.ellipse(x + 1, y - 20, 3.8, 2.4, soup); q.rect(x + 3, y - 16, 2, 3 + d * 2, soup) }
    const tail = (q: Pixels, dir: number, y: number) => { const w = at(step, 0, 3, 5, 2); limb(q, [[cx + dir * 14, y], [cx + dir * 27, y + 9], [cx + dir * 37, y + 4 - w], [cx + dir * 38, y - 8 - w]], 4, dark); q.poly([[cx + dir * 38 - 6, y - 8 - w], [cx + dir * 38, y - 18 - w], [cx + dir * 38 + 6, y - 8 - w], [cx + dir * 38, y - 11 - w]], hide) }
    if (side) {
      tail(p, -1, 70 + d); membrane(p, cx - 12, 44 + d, -1, 24, at(step, 0, 4, 0, -2), hex('#7e2f3c'), dark)
      leg(cx - 7, 0.72); leg(cx + 5, 1)
      orb(p, cx - 2, 47 + d, 16, 14, hide); orb(p, cx + 2, 62 + d, 22, 18, hide)
      p.poly([[cx + 6, 42 + d], [cx + 13, 44 + d], [cx + 23, 56 + d], [cx + 25, 66 + d], [cx + 18, 80 + d], [cx + 2, 81 + d], [cx + 4, 56 + d]], ball(linen, cx + 13, 60 + d, 16, 22)); p.line(cx + 4, 57 + d, cx - 19, 60 + d, linen, 2); p.poly([[cx - 19, 58 + d], [cx - 27, 64 + d], [cx - 22, 70 + d], [cx - 18, 62 + d]], linen); p.line(cx + 6, 43 + d, cx - 4, 34 + d, linen, 2)
      p.ellipse(cx + 16, 64 + d, 3, 2.4, soup); p.ellipse(cx + 10, 72 + d, 2, 3, hex('#d9803c')); p.rect(cx + 18, 70 + d, 2, 2, soot)
      before(p, q => {
        const x = cx + 6, y = 30 + d
        orb(q, x, y, 12, 10, hide); q.ellipse(x + 8, y + 4, 9, 6, ball(hide, x + 6, y + 3, 11, 7)); q.poly([[x - 8, y - 2], [x - 17, y - 5], [x - 8, y + 4]], hide)
        q.ellipse(x + 15, y - 1, 3.4, 3, lit(hide, 1.25)); q.poly([[x + 15, y + 3], [x + 6, y + 2], [x + 2, y + 6], [x - 1, y + 1], [x - 3, y + 5], [x + 1, y + 10], [x + 8, y + 7]], black); q.rect(x + 8, y + 8, 7, 1, INK); q.rect(x + 10, y + 6, 2, 2, WHITE); q.poly([[x + 4, y + 10], [x + 12, y + 9], [x + 9, y + 16]], black)
        if (step === 2) q.rect(x + 5, y - 3, 4, 1, INK); else { q.rect(x + 5, y - 4, 4, 3, FLAME); q.rect(x + 7, y - 4, 2, 2, INK) } q.line(x + 3, y - 7, x + 9, y - 5, black, 2)
        toque(q, x - 1, y - 6)
      })
      before(p, q => { const x = cx + 6, y = 30 + d; limb(q, [[x - 5, y - 5], [x - 13, y - 7], [x - 17, y - 14]], 4, horn); limb(q, [[x - 17, y - 14], [x - 15, y - 21]], 2.4, lit(horn, 1.2)) })
      before(p, q => { pot(q, cx + 30, 57 + d); limb(q, [[cx + 2, 47 + d], [cx + 9, 64 + d], [cx + 22, 72 + d], [cx + 34, 73 + d]], 7, lit(hide, 0.86)); for (let i = 0; i < 3; i++) q.rect(cx + 28 + i * 3, 70 + d, 1, 4, dark) })
      before(p, q => { spoon(q, cx + 31, 40 + d - lift); limb(q, [[cx - 6, 46 + d], [cx + 6, 55 + d - lift * 0.5], [cx + 30, 45 + d - lift]], 10, lit(hide, 1.08)); q.ellipse(cx + 31, 45 + d - lift, 5, 5, lit(hide, 1.08)); q.rect(cx + 27, 45 + d - lift, 8, 1, dark) })
      return
    }
    for (const e of [-1, 1]) membrane(p, cx + e * 13, 42 + d, e, 26, at(step, 0, 4, 0, -2), hex(e < 0 ? '#8e3541' : '#742c39'), dark)
    if (!back) tail(p, 1, 72 + d)
    leg(cx - 11, 1); leg(cx + 11, 0.78)
    orb(p, cx, 47 + d, 20, 13, hide); orb(p, cx, 62 + d, 25, 18, hide)
    if (back) {
      p.rect(cx - 23, 60 + d, 46, 2, linen); for (const e of [-1, 1]) { p.line(cx + e * 11, 40 + d, cx + e * 4, 60 + d, linen, 2); p.poly([[cx, 61 + d], [cx + e * 10, 55 + d], [cx + e * 11, 65 + d]], linen); p.poly([[cx, 61 + d], [cx + e * 7, 76 + d], [cx + e * 2, 77 + d]], fold) } p.rect(cx - 2, 59 + d, 4, 4, fold)
      before(p, q => tail(q, -1, 72 + d))
    } else {
      p.poly([[cx - 11, 42 + d], [cx + 11, 42 + d], [cx + 14, 54 + d], [cx + 20, 62 + d], [cx + 18, 82 + d], [cx - 18, 82 + d], [cx - 20, 62 + d], [cx - 14, 54 + d]], slab(linen, cx - 20, 40)); p.line(cx - 19, 58 + d, cx - 24, 57 + d, linen, 2); p.line(cx + 18, 58 + d, cx + 23, 57 + d, linen, 2)
      p.rect(cx - 9, 68 + d, 18, 1, fold); p.rect(cx - 9, 68 + d, 1, 8, fold); p.rect(cx + 8, 68 + d, 1, 8, fold); p.rect(cx - 9, 76 + d, 18, 1, fold)
      p.ellipse(cx + 5, 60 + d, 4, 3, soup); p.rect(cx + 4, 62 + d, 2, 4, soup); p.ellipse(cx - 8, 64 + d, 2.4, 2, hex('#d9803c')); p.rect(cx + 12, 73 + d, 3, 2, soot); p.rect(cx + 2, 72 + d, 2, 2, hex('#d9803c'))
    }
    before(p, q => {
      const y = 30 + d
      for (const e of [-1, 1]) { const f = lit(horn, e < 0 ? 1.05 : 0.82); q.line(cx + e * 9 - 1, y - 5, cx + e * 18 - 1, y - 8, f, 4); q.line(cx + e * 18 - 1, y - 8, cx + e * 20 - 1, y - 15, f, 3); q.line(cx + e * 20 - 1, y - 15, cx + e * 17 - 1, y - 19, lit(f, 1.2), 2); q.poly([[cx + e * 10, y - 2], [cx + e * 21, y - 3], [cx + e * 11, y + 5]], lit(hide, e < 0 ? 1.12 : 0.8)) }
      orb(q, cx, y, 13, 10.5, hide); if (back) { q.rect(cx - 9, y + 4, 18, 2, dark); q.rect(cx - 7, y + 7, 14, 1, dark); toque(q, cx, y - 6); return }
      q.ellipse(cx, y + 5, 12, 6.5, ball(hide, cx, y + 4, 13, 8))
      for (const e of [-1, 1]) { const x = cx + e * 6 - 2; if (step === 2) q.rect(x, y - 2, 4, 1, INK); else { q.rect(x, y - 3, 4, 3, FLAME); q.rect(x + 1 + (step === 3 ? -1 : 0), y - 3 + (step === 3 ? 1 : 0), 2, 2, INK) } q.line(cx + e * 9 - 1, y - 6 - (e > 0 ? d : 0), cx + e * 3 - 1, y - 4, black, 2) }
      q.rect(cx - 6, y + 8, 12, 2, INK); q.rect(cx - 5, y + 7, 2, 3, WHITE); q.rect(cx + 3, y + 7, 2, 3, WHITE); q.poly([[cx - 4, y + 10], [cx + 4, y + 10], [cx, y + 17 + d]], black)
      for (const e of [-1, 1]) { q.poly([[cx, y + 2], [cx + e * 9, y + 4], [cx + e * 14, y + 1], [cx + e * 16, y - 3], [cx + e * 18, y + 1], [cx + e * 14, y + 8], [cx + e * 6, y + 8], [cx, y + 5]], black); q.line(cx + e * 6, y + 4, cx + e * 12, y + 4, lit(black, 1.35)) }
      q.ellipse(cx, y + 1, 3.6, 3, lit(hide, 1.25)); toque(q, cx, y - 6)
    })
    const l = back ? 1 : -1
    if (back) {
      before(p, q => { limb(q, [[cx + 19, 46 + d], [cx + 31, 57 + d], [cx + 27, 67 + d]], 10, lit(hide, 0.86)) }); before(p, q => { spoon(q, cx - 34, 42 + d - lift); limb(q, [[cx - 19, 46 + d], [cx - 31, 56 + d], [cx - 33, 45 + d - lift]], 10, hide) })
      return
    }
    before(p, q => limb(q, [[cx + l * 19, 46 + d], [cx + l * 34, 55 + d], [cx + l * 40, 65 + d]], 10, lit(hide, 1.08))); before(p, q => pot(q, cx + l * 29, 58 + d)); before(p, q => { limb(q, [[cx + l * 41, 67 + d], [cx + l * 36, 73 + d], [cx + l * 25, 74 + d]], 6, lit(hide, 1.08)); for (let i = 0; i < 3; i++) q.rect(cx + l * 25 + i * 3, 71 + d, 1, 4, dark) })
    before(p, q => { spoon(q, cx + 34, 42 + d - lift); limb(q, [[cx + 19, 46 + d], [cx + 32, 57 + d], [cx + 34, 46 + d - lift]], 10, lit(hide, 0.86)); q.rect(cx + 30, 44 + d - lift, 9, 1, dark); q.rect(cx + 30, 47 + d - lift, 9, 1, dark) })
  }, spark(p, view, step) {
    if (view === 'back') return
    const x = view === 'side' ? 78 : 17, y = 50 + sink(step), steam = hex('#e4f0c8')
    for (let i = 0; i < 4; i++) { const k = (i * 4 + step * 4) % 16; p.ellipse(x + Math.sin(i * 2.1 + step) * 5, y - k, 2.2 - k * 0.1, 1.6 - k * 0.06, lit(steam, 1 - k * 0.012)) }
  } },

  /** Something between a moose and a hill, in a shawl and spectacles, knitting. */
  nana: { w: 96, h: 92, body: 31, paint(p, view, step) {
    const cx = view === 'side' ? 42 : 48, foot = 90, d = sink(step), side = view === 'side', back = view === 'back', k = at(step, 0, 2, 0, -2)
    const fur = hex('#8a5a38'), dim = lit(fur, 0.68), tan = hex('#c99a6c'), shawl = hex('#9a78cc'), lace = hex('#e8dcf4'), bone = hex('#e2c896'), hair = hex('#f0ece6'), hoof = hex('#3c2c2c'), wool = ['#d8483e', '#f0b63c', '#3f9e74', '#4a7fc4', '#e8e0cc'].map(hex)
    const shag: Fill = (x, y) => { const t = (x * 7 + (y >> 2) * 5) % 11; return t < 2 ? dim : t > 9 ? lit(fur, 1.14) : fur }
    const fringe = (x0: number, x1: number, y: number, f: RGB) => { for (let x = x0; x < x1; x += 3) p.poly([[x, y - 3], [x + 4, y - 3], [x + 1 + ((x * 5) % 3), y + 3 + ((x * 7) % 4)]], (x / 3) % 2 ? lit(f, 0.82) : f) }
    // The scarf: each few rows another color, and it has been going on for some time.
    const scarf = (q: Pixels, pts: Pt[], wide: number) => { let n = 0; pts.forEach((a, i) => { if (!i) return; const [x0, y0] = pts[i - 1], m = Math.ceil(Math.hypot(a[0] - x0, a[1] - y0)), flat = Math.abs(a[0] - x0) > Math.abs(a[1] - y0); for (let j = 0; j < m; j++, n++) { const f = wool[Math.floor(n / 4) % 5], x = x0 + (a[0] - x0) * j / m, y = y0 + (a[1] - y0) * j / m; q.rect(flat ? x : x - wide / 2, flat ? y - wide / 2 : y, flat ? 2 : wide, flat ? wide : 2, n % 2 ? f : lit(f, 0.88)) } }) }
    const antler = (q: Pixels, x: number, y: number, e: number, s: number, f: RGB) => {
      q.line(x, y, x + e * 8 * s, y - 3, f, 4); q.poly([[x + e * 6 * s, y - 1], [x + e * 12 * s, y - 10], [x + e * 30 * s, y - 13], [x + e * 33 * s, y - 7], [x + e * 22 * s, y + 2], [x + e * 10 * s, y + 3]], ball(f, x + e * 18 * s, y - 5, 16 * s, 9))
      for (const [u, v, w, z] of [[13, -9, 12, -17], [19, -11, 19, -21], [25, -12, 27, -21], [31, -11, 35, -18]]) q.poly([[x + e * (u - 2.4) * s, y + v], [x + e * w * s, y + z], [x + e * (u + 2.4) * s, y + v]], f)
    }
    const needle = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 1.6, STEEL); q.ellipse(b[0], b[1], 2, 2, wool[0]) }
    if (side) {
      p.poly([[cx - 27, 72], [cx + 24, 72], [cx + 26, foot - 3], [cx - 29, foot - 3]], shag); fringe(cx - 30, cx + 25, foot - 2, fur)
      p.ellipse(cx - 2, 62 + d, 27, 24, shag); p.ellipse(cx - 29, 66 + d, 4, 5, dim); p.ellipse(cx + 20, foot - 4, 9, 5, shag); p.ellipse(cx + 27, foot - 3, 4.5, 4, hoof)
      before(p, q => antler(q, cx + 8, 24 + d, 1, 0.8, lit(bone, 0.7)))
      p.poly([[cx + 5, 38 + d], [cx + 16, 48 + d], [cx + 12, 58 + d], [cx - 6, 62 + d], [cx - 34, 74 + d], [cx - 27, 48 + d], [cx - 8, 36 + d]], (x, y) => (x + y * 2) % 7 < 2 ? lace : shawl); for (let i = 0; i < 12; i++) p.rect(cx + 11 - i * 4, 58 + d + i * 1.35, 2, 4, lace)
      before(p, q => {
        const x = cx + 14, y = 29 + d
        q.ellipse(x - 4, y + 5, 10, 11, shag); q.poly([[x - 8, y - 4], [x - 20, y - 1 - (step === 2 ? 3 : 0)], [x - 9, y + 4]], fur)
        q.poly([[x - 8, y - 8], [x + 5, y - 9], [x + 16, y], [x + 24, y + 6], [x + 24, y + 14], [x + 16, y + 17], [x + 4, y + 13], [x - 6, y + 9]], ball(fur, x + 8, y + 3, 18, 14)); q.ellipse(x + 18, y + 9, 9, 7.5, ball(tan, x + 18, y + 9, 9, 8)); q.ellipse(x + 23, y + 5, 2, 1.6, hoof); q.line(x + 12, y + 14, x + 22, y + 13, hoof); q.line(x + 11, y + 13, x + 10, y + 11, hoof)
        for (const [u, v] of [[-8, -9], [-3, -11], [2, -11], [6, -9]]) q.ellipse(x + u, y + v, 4, 3.4, ball(hair, x + u, y + v, 4, 4))
        q.ellipse(x + 8, y, 4.6, 4.4, GOLD); q.ellipse(x + 8, y, 3.4, 3.2, WHITE); if (step === 3) q.rect(x + 6, y, 5, 1, INK); else q.rect(x + 8, y - 1, 2, 3, INK); q.line(x + 3, y, x - 6, y - 2, GOLD)
      })
      before(p, q => antler(q, cx + 6, 26 + d, -1, 0.82, bone))
      before(p, q => { scarf(q, [[cx + 32, 64 + d], [cx + 33, foot - 6], [cx + 34, foot - 4]], 11); scarf(q, [[cx + 28, foot - 4], [cx + 50, foot - 4]], 7) })
      before(p, q => { needle(q, [cx + 28, 63 + d], [cx + 44, 52 + d + k]); needle(q, [cx + 38, 64 + d], [cx + 25, 50 + d - k]); limb(q, [[cx + 4, 52 + d], [cx + 13, 65 + d], [cx + 28, 62 + d + k * 0.5]], 10, shag); q.ellipse(cx + 32, 61 + d + k * 0.5, 4.5, 4.5, hoof) })
      return
    }
    p.poly([[cx - 27, 70], [cx + 27, 70], [cx + 31, foot - 3], [cx - 31, foot - 3]], shag); fringe(cx - 32, cx + 30, foot - 2, fur); p.ellipse(cx, 62 + d, 29, 25, shag)
    if (back) {
      before(p, q => { q.poly([[cx - 11, 36 + d], [cx + 11, 36 + d], [cx + 29, 52 + d], [cx, 84 + d], [cx - 29, 52 + d]], (x, y) => (x + y) % 8 < 2 || (x - y + 400) % 8 < 2 ? lace : shawl); for (let i = 0; i <= 14; i++) for (const e of [-1, 1]) q.rect(cx + e * (29 - i * 2.05) - 1, 52 + d + i * 2.3, 2, 5, lace) })
      before(p, q => { scarf(q, [[cx - 27, foot - 4], [cx - 44, foot - 4]], 7) })
    } else {
      for (const e of [-1, 1]) before(p, q => { q.ellipse(cx + e * 17, foot - 7, 10, 7, shag); q.ellipse(cx + e * 17, foot - 5, 6, 5, e < 0 ? lit(hoof, 1.2) : hoof); q.rect(cx + e * 17 - 0.5, foot - 9, 1, 7, lit(hoof, 0.6)) })
      before(p, q => { for (const e of [-1, 1]) q.poly([[cx + e * 2, 60 + d], [cx + e * 13, 36 + d], [cx + e * 25, 44 + d], [cx + e * 32, 62 + d], [cx + e * 22, 62 + d]], (x, y) => (x + y) % 8 < 2 || (x - y + 400) % 8 < 2 ? lace : e < 0 ? shawl : lit(shawl, 0.84)) ; q.ellipse(cx, 58 + d, 3, 3, GOLD) })
    }
    before(p, q => {
      for (const e of [-1, 1]) antler(q, cx + e * 7, 25 + d, e, 1, e < 0 ? bone : lit(bone, 0.86))
      const y = 28 + d
      for (const e of [-1, 1]) q.poly([[cx + e * 8, y - 1], [cx + e * 22, y + 1 + (step === 2 && e > 0 ? -4 : 0)], [cx + e * 10, y + 7]], e < 0 ? fur : dim)
      orb(q, cx, y + 1, 11.5, 10, fur)
      if (!back) { q.poly([[cx - 9, y + 2], [cx + 9, y + 2], [cx + 11, y + 16], [cx - 11, y + 16]], ball(fur, cx, y + 8, 12, 12)); q.ellipse(cx, y + 16, 12.5, 8.5, ball(tan, cx, y + 16, 13, 9)); q.ellipse(cx - 5, y + 13, 2, 1.7, hoof); q.ellipse(cx + 5, y + 13, 2, 1.7, hoof); q.rect(cx - 5, y + 20, 10, 1, hoof); q.set(cx - 6, y + 19, hoof); q.set(cx + 5, y + 19, hoof); q.rect(cx - 1, y + 16, 2, 4, lit(tan, 0.75)) }
      for (const [u, v] of back ? [[-8, -6], [8, -6], [0, -8], [-5, -2], [5, -2], [0, 2]] : [[-9, -6], [-4, -9], [2, -10], [8, -7]]) q.ellipse(cx + u, y + v, 5, 4.4, ball(hair, cx + u, y + v, 5, 5))
      if (back) { orb(q, cx, y - 9, 6, 5, hair); needle(q, [cx - 10, y - 13], [cx + 9, y - 6]); return }
      for (const e of [-1, 1]) { const x = cx + e * 5.5; q.ellipse(x, y + 3, 5, 4.6, GOLD); q.ellipse(x, y + 3, 3.7, 3.4, WHITE); if (step === 3) q.rect(x - 2, y + 3, 4, 1, INK); else q.rect(x - 1, y + 3, 2, 3, INK) }
      q.rect(cx - 1, y + 2, 2, 1, GOLD)
    })
    if (back) return
    before(p, q => { scarf(q, [[cx, 66 + d], [cx, foot - 6]], 15); q.rect(cx - 8, foot - 8, 16, 6, wool[1]); scarf(q, [[cx + 4, foot - 4], [cx + 42, foot - 4]], 7) })
    before(p, q => { needle(q, [cx - 8, 66 + d], [cx + 13, 53 + d + k]); needle(q, [cx + 8, 66 + d], [cx - 13, 53 + d - k]) })
    for (const e of [-1, 1]) before(p, q => { limb(q, [[cx + e * 23, 54 + d], [cx + e * 24, 66 + d], [cx + e * 12, 65 + d + e * k * 0.5]], 10, shag); q.ellipse(cx + e * 9, 65 + d + e * k * 0.5, 4.6, 4.6, e < 0 ? lit(hoof, 1.2) : hoof) })
  } },

  /** A knight in armor who has stood so long that he is half a garden: moss, ivy, a sapling, and a wren in a nest on his helmet. */
  oswin: { w: 78, h: 96, body: 31, paint(p, view, step) {
    const cx = 38, foot = 94, d = sink(step), side = view === 'side', back = view === 'back', sway = at(step, 0, 1, 0, -1)
    const plate = hex('#9fb0a8'), dull = lit(plate, 0.7), moss = hex('#7fae48'), leaf = hex('#4c9a4a'), pink = hex('#f58ab0'), cloth = hex('#ece6d0'), bark = hex('#7a5638'), twig = hex('#a5804e'), rust = hex('#b0683c'), breast = hex('#f0a25a'), wren = hex('#8a5a3c')
    const ivy = (q: Pixels, pts: Pt[]) => pts.forEach((a, i) => { if (i) { const b = pts[i - 1]; q.line(b[0], b[1], a[0], a[1], lit(leaf, 0.6)); const n = Math.ceil(Math.hypot(a[0] - b[0], a[1] - b[1]) / 4); for (let j = 0; j < n; j++) { const x = b[0] + (a[0] - b[0]) * j / n, y = b[1] + (a[1] - b[1]) * j / n; q.rect(x - 1 + (j % 2) * 2, y - 1, 2, 2, j % 3 ? leaf : lit(leaf, 1.3)); q.set(x + (j % 2 ? -1 : 2), y + 1, lit(leaf, 0.75)) } } })
    const bloom = (q: Pixels, x: number, y: number, f = pink) => { q.rect(x - 1, y, 3, 1, f); q.rect(x, y - 1, 1, 3, f); q.set(x, y, FLAME) }
    const cap = (q: Pixels, x: number, y: number, w: number) => { q.ellipse(x, y, w, w * 0.42, ball(moss, x, y, w, 4)); for (let i = -w + 1; i < w - 1; i += 3) q.rect(x + i, y + 1, 2, 2 + ((i * i) % 3), i % 2 ? moss : lit(moss, 0.75)) }
    const leg = (x: number, f: number) => {
      p.rect(x - 5, 66, 10, 24, slab(lit(plate, f), x - 5, 10)); p.ellipse(x + (side ? 1 : 0), 77, 5.5, 4, ball(lit(plate, f), x, 77, 6, 4)); p.rect(x - 5, 82, 10, 1, lit(dull, f)); p.rect(x - 5, 70, 10, 1, lit(dull, f))
      p.ellipse(x + (side ? 3 : 0), foot - 2.5, side ? 9 : 7, 4, ball(lit(plate, f), x, foot - 3, 8, 4)); p.rect(x - (side ? 5 : 6), foot - 1, side ? 16 : 12, 2, lit(moss, 0.8 * f)); p.rect(x + 1, 86, 2, 1, rust)
    }
    const sword = (q: Pixels, x: number) => { q.poly([[x - 3.5, 62], [x + 3.5, 62], [x + 3, 91], [x, 95], [x - 3, 91]], u => (u < x ? STEEL : lit(STEEL, 0.72))); q.rect(x - 0.5, 64, 1, 22, lit(STEEL, 0.6)); q.rect(x - 9, 59, 18, 3, slab(GOLD, x - 9, 18)); q.rect(x - 1.5, 50, 3, 9, bark); q.ellipse(x, 48, 3, 3, GOLD); q.rect(x - 2, 78, 2, 3, rust); ivy(q, [[x - 4, 92], [x + 4, 85], [x - 4, 77], [x + 4, 69]]) }
    const nest = (q: Pixels, x: number, y: number) => {
      const hop = at(step, 0, 0, 3, 0), face = step === 3 ? -1 : 1
      q.ellipse(x - 5, y - 2, 2.2, 2.6, hex('#bfe0e8')); q.ellipse(x + 5, y - 2, 2.2, 2.6, hex('#bfe0e8'))
      // The wren.
      const bx = x, by = y - 5 - hop; q.poly([[bx - face * 3, by - 1], [bx - face * 8, by - 6], [bx - face * 4, by + 2]], wren); q.ellipse(bx, by, 4.4, 3.8, wren); q.ellipse(bx + face * 1.4, by + 1, 2.8, 2.6, breast); q.ellipse(bx + face * 2.4, by - 3.4, 2.8, 2.6, wren); q.rect(bx + face * 3 - 0.5, by - 4, 1, 1, INK); q.rect(bx + face * 5.4 - 0.5, by - 3.5, 2, 1, GOLD)
      if (hop) { q.line(bx - face, by - 1, bx - face * 6, by - 5, lit(wren, 0.7), 2) }
      q.ellipse(x, y + 1, 10, 3.6, twig); for (let i = 0; i < 9; i++) q.line(x - 10 + i * 2.2, y + ((i * 5) % 4) - 1, x - 7 + i * 2.2, y + ((i * 7) % 4) - 1, i % 2 ? bark : lit(twig, 1.25)); q.line(x + 8, y, x + 12, y - 2, bark); q.line(x - 9, y + 1, x - 13, y + 3, twig)
    }
    const tree = (q: Pixels, x: number, y: number) => { q.line(x, y, x + 1, y - 10, bark, 2); q.line(x + 1, y - 7, x + 5, y - 11, bark); for (const [u, v, r] of [[-3, -14, 5], [5, -14, 5], [1, -18, 5.5]]) q.ellipse(x + u + sway * 0.6, y + v, r, r * 0.86, ball(leaf, x + u, y + v, r, r)); q.rect(x + 4 + sway * 0.6, y - 14, 2, 2, hex('#d8483e')); q.rect(x - 4 + sway * 0.6, y - 12, 2, 2, hex('#d8483e')) }
    const visor = (q: Pixels, x: number, y: number) => {
      orb(q, x, y, 9.5, 10.5, plate)
      if (back) { q.rect(x - 0.5, y - 9, 1, 17, dull); q.rect(x - 8, y + 5, 16, 1, dull); return }
      if (side) { q.poly([[x - 1, y - 5], [x + 9, y - 3], [x + 16, y + 3], [x + 8, y + 9], [x - 1, y + 8]], ball(plate, x + 6, y + 2, 9, 8)); q.rect(x + 1, y - 3, 9, 3, INK); q.ellipse(x - 1, y + 1, 2, 2, GOLD); for (let i = 0; i < 3; i++) q.rect(x + 5 + i * 2, y + 4, 1, 3, INK); if (step !== 3) q.rect(x + 6, y - 2, 2, 1, FLAME); return }
      q.poly([[x - 9, y - 3], [x + 9, y - 3], [x + 7, y + 7], [x, y + 12], [x - 7, y + 7]], slab(plate, x - 9, 18)); q.rect(x - 7, y - 2, 14, 3, INK); q.rect(x - 0.5, y - 3, 1, 14, lit(plate, 1.3)); for (const e of [-1, 1]) for (let i = 0; i < 3; i++) q.rect(e < 0 ? x - 3 - i * 2 : x + 2 + i * 2, y + 4, 1, 3 - (i >> 1), INK); if (step !== 3) for (const e of [-1, 1]) q.rect(x + e * 4 - 1, y - 1, 2, 1, FLAME)
    }
    if (side) {
      leg(cx - 6, 0.74); before(p, q => tree(q, cx - 8, 38 + d)); leg(cx + 1, 1)
      p.poly([[cx - 12, 56 + d], [cx + 12, 56 + d], [cx + 11, 76], [cx - 14, 78 + sway]], slab(cloth, cx - 14, 26)); ivy(p, [[cx + 9, 58 + d], [cx + 6, 74]])
      orb(p, cx, 50 + d, 14, 14, plate); p.rect(cx - 12, 60 + d, 25, 2, GOLD); p.rect(cx + 7, 48 + d, 2, 2, rust)
      before(p, q => { visor(q, cx + 2, 28 + d); ivy(q, [[cx - 7, 25 + d], [cx - 7, 38 + d]]) }); before(p, q => nest(q, cx + 1, 16 + d))
      before(p, q => { sword(q, cx + 22); limb(q, [[cx + 4, 44 + d], [cx + 10, 56], [cx + 21, 54]], 7, lit(plate, 0.8)) })
      before(p, q => { limb(q, [[cx - 1, 45 + d], [cx + 4, 57], [cx + 20, 55]], 8, plate); q.ellipse(cx + 4, 57, 4.6, 4.6, ball(plate, cx + 4, 57, 5, 5)); q.ellipse(cx + 21.5, 54, 4.4, 4, dull); orb(q, cx - 2, 42 + d, 9, 8, plate); cap(q, cx - 2, 37 + d, 9); bloom(q, cx - 7, 36 + d); bloom(q, cx, 34 + d, WHITE); bloom(q, cx + 4, 39 + d); bloom(q, cx + 2, 52); ivy(q, [[cx + 5, 41 + d], [cx + 6 + sway, 52 + d]]) })
      return
    }
    leg(cx - 8, 1); leg(cx + 8, 0.8)
    p.poly([[cx - 13, 58 + d], [cx + 13, 58 + d], [cx + 15, 70], [cx + 9, 76], [cx - 9, 76], [cx - 15, 70]], slab(plate, cx - 15, 30)); for (const y of [64, 70]) p.rect(cx - 14, y, 28, 1, dull)
    p.poly([[cx - 7, 56 + d], [cx + 7, 56 + d], [cx + 8, 82 + sway], [cx + 3, 80 + sway], [cx - 2, 84 + sway], [cx - 8, 81 + sway]], slab(cloth, cx - 8, 16))
    if (back) before(p, q => { q.poly([[cx - 13, 40 + d], [cx + 13, 40 + d], [cx + 17, 82 + sway], [cx + 10, 79], [cx + 4, 84 + sway], [cx - 5, 80], [cx - 12, 84 + sway], [cx - 17, 79]], slab(hex('#5f8a58'), cx - 17, 34)); for (let i = 0; i < 5; i++) q.line(cx - 11 + i * 5.5, 44 + d, cx - 13 + i * 6.5, 78, hex('#4c7048')); ivy(q, [[cx + 12, 42 + d], [cx + 5, 54 + d], [cx + 11, 66], [cx + 6, 78]]); ivy(q, [[cx - 12, 44 + d], [cx - 8, 58]]); cap(q, cx, 43 + d, 12); bloom(q, cx + 7, 56); bloom(q, cx + 9, 68); bloom(q, cx - 9, 53, WHITE); bloom(q, cx + 6, 44 + d) })
    else { orb(p, cx, 49 + d, 16, 14, plate); p.rect(cx - 0.5, 38 + d, 1, 22, lit(plate, 1.25)); p.rect(cx - 13, 60 + d, 26, 2, GOLD); p.rect(cx - 9, 52 + d, 2, 3, rust); p.rect(cx + 8, 46 + d, 2, 2, rust) }
    const l = back ? 1 : -1
    before(p, q => tree(q, cx - l * 19, 38 + d))
    if (!back) before(p, q => sword(q, cx))
    for (const e of [-1, 1]) before(p, q => {
      const flowers = e === l, x = cx + e * 18, f = e < 0 ? 1 : 0.84
      if (back) limb(q, [[x, 45 + d], [cx + e * 24, 58], [cx + e * 17, 64]], 8, lit(plate, f)); else { limb(q, [[x, 45 + d], [cx + e * 23, 57], [cx + e * 5, 56]], 8, lit(plate, f)); q.ellipse(cx + e * 23, 57, 4.6, 4.6, ball(lit(plate, f), cx + e * 23, 57, 5, 5)); q.ellipse(cx + e * 3, 55 + (e > 0 ? 2 : -1), 4.6, 3.4, lit(dull, f + 0.1)) }
      orb(q, x, 42 + d, 9, 8.5, lit(plate, f)); q.rect(x - 8, 47 + d, 16, 1, lit(dull, f)); cap(q, x, 37 + d, 9)
      if (flowers) { bloom(q, x - 5, 36 + d); bloom(q, x + 1, 34 + d, WHITE); bloom(q, x + 6, 37 + d); bloom(q, x - 1, 41 + d); bloom(q, cx + e * 23, 55); bloom(q, cx + e * 20, 61, WHITE); ivy(q, [[x + e * 5, 42 + d], [x + e * 7 + sway, 56 + d]]) } else ivy(q, [[x - e * 4, 42 + d], [x - e * 1, 54 + d]])
    })
    before(p, q => { visor(q, cx, 28 + d); ivy(q, [[cx + (back ? -8 : 8), 24 + d], [cx + (back ? -9 : 9), 37 + d]]); if (back) cap(q, cx, 21 + d, 8) }); before(p, q => nest(q, cx, 17 + d))
    // Toadstools at his feet.
    for (const [u, k] of [[-19, 1], [-15, 0.7], [18, 0.8]]) { p.rect(cx + u, foot - 4 * k, 2, 4 * k + 1, cloth); p.ellipse(cx + u + 1, foot - 5 * k, 4 * k, 2.6 * k, hex('#d8483e')); p.set(cx + u, foot - 6 * k, WHITE) }
  } },

  /** A door in its stone frame, on two stone feet: barred windows for eyes, a brass knocker for a nose, a letter slot for a mouth. */
  lintel: { w: 88, h: 94, body: 31, paint(p, view, step) {
    const cx = 44, foot = 92, d = sink(step), side = view === 'side', back = view === 'back', knock = at(step, 0, 3, 0, 0)
    const stone = hex('#a8a29a'), seam = lit(stone, 0.62), oak = hex('#a06a3c'), gap = lit(oak, 0.55), iron = hex('#4c4f60'), brass = hex('#e0a83a'), moss = hex('#7fa050'), glow = hex('#ffd98a'), paper = hex('#f6efdc'), twine = hex('#d8c49a')
    const blocks: Fill = (x, y) => { const row = Math.floor((y - d) / 8), u = x + (row % 2) * 6; return (y - d + 800) % 8 < 1 || (u + 120) % 12 < 1 ? seam : (y - d + 800) % 8 < 2 ? lit(stone, 1.2) : (row * 7 + Math.floor(u / 12) * 5) % 4 === 0 ? lit(stone, 0.88) : stone }
    const boards: Fill = x => { const u = (((x - cx) % 6) + 6) % 6; return u < 1 ? gap : u < 2 ? lit(oak, 1.18) : (Math.floor((x - cx) / 6) & 1) ? oak : lit(oak, 0.9) }
    const shin = (x: number, f: number) => { p.rect(x - 7, 78, 14, foot - 82, slab(lit(stone, f * 0.86), x - 7, 14)); p.rect(x - 7 + (side ? 0 : -1), foot - 6, side ? 19 : 16, 7, slab(lit(stone, f), x - 7, 17)); p.rect(x - 7, foot - 6, side ? 18 : 14, 1, lit(stone, f * 1.15)); p.rect(x - 1, foot - 3, 1, 4, lit(seam, f)) }
    const chain = (q: Pixels, pts: Pt[]) => pts.forEach((a, i) => { if (!i) return; const b = pts[i - 1], n = Math.max(1, Math.round(Math.hypot(a[0] - b[0], a[1] - b[1]) / 4)); for (let j = 0; j <= n; j++) { const x = b[0] + (a[0] - b[0]) * j / n, y = b[1] + (a[1] - b[1]) * j / n; q.ellipse(x, y, 2.6, 2.6, j % 2 ? iron : IRON); if (j % 2) q.rect(x - 0.5, y - 0.5, 1, 1, INK) } })
    const fist = (q: Pixels, x: number, y: number, f: number) => { q.rect(x - 6, y - 5, 12, 11, slab(lit(stone, f), x - 6, 12)); for (let i = 0; i < 3; i++) q.rect(x - 3 + i * 3, y, 1, 6, seam); q.rect(x - 6, y - 5, 12, 1, lit(stone, 1.2 * f)); q.rect(x - 6, y - 1, 12, 1, seam) }
    const lamp = (q: Pixels, x: number, y: number, dir: number) => { q.line(x, y, x + dir * 7, y, iron, 2); q.line(x + dir * 6, y, x + dir * 6 + at(step, 0, 0, 1, 0), y + 4, iron); const l = x + dir * 6 + at(step, 0, 0, 1, 0); q.rect(l - 3, y + 4, 7, 2, iron); q.rect(l - 2, y + 6, 5, 7, glow); q.rect(l, y + 7, 1, 5, EMBER); q.rect(l - 3, y + 13, 7, 2, iron) }
    const tufts = (q: Pixels, pts: Pt[]) => pts.forEach(([x, y], i) => { q.ellipse(x, y + d, 5, 2, ball(moss, x, y + d, 5, 2)); q.rect(x - 2 + (i % 3), y + 1 + d, 2, 3 + (i % 2) * 2, lit(moss, 0.8)) })
    if (side) {
      shin(cx - 5, 0.72); before(p, q => { chain(q, [[cx + 1, 48 + d], [cx + 5, 62 + d], [cx + 8, 68 + d]]); fist(q, cx + 10, 72 + d, 0.8) })
      const l = cx - 14, w = 25
      p.rect(l, 14 + d, w, 68, blocks); p.ellipse(l + w / 2, 14 + d, w / 2, 7, blocks); p.rect(l - 2, 78 + d, w + 5, 5, slab(stone, l - 2, w + 5)); p.rect(l - 2, 20 + d, w + 6, 4, slab(stone, l - 2, w + 6)); p.rect(l - 2, 20 + d, w + 6, 1, lit(stone, 1.25))
      // The leaf of the door stands a little proud of the frame.
      p.rect(l + w, 30 + d, 4, 49, oak); p.rect(l + w + 3, 30 + d, 1, 49, lit(oak, 1.2)); for (const y of [50, 74]) p.rect(l + w - 3, y + d, 8, 3, iron)
      p.rect(l + w - 6, 34 + d, 9, 11, INK); if (step !== 2) { p.rect(l + w - 4, 36 + d, 6, 7, glow); p.rect(l + w, 38 + d, 2, 3, INK) } else p.rect(l + w - 4, 40 + d, 6, 1, glow); p.poly([[l + w - 8, 33 + d], [l + w + 7, 29 + d], [l + w + 7, 32 + d], [l + w - 8, 36 + d]], stone)
      p.ellipse(l + w + 5, 52 + d, 3.4, 4, brass); p.line(l + w + 6, 54 + d, l + w + 8 + knock, 62 + d - knock, brass, 2); p.rect(l + w + 7 + knock, 61 + d - knock, 3, 3, lit(brass, 1.2))
      p.rect(l + w + 3, 67 + d, 3, 5, brass); p.poly([[l + w + 5, 69 + d], [l + w + 12, 72 + d], [l + w + 11, 76 + d], [l + w + 5, 71 + d]], paper)
      tufts(p, [[cx - 9, 9], [cx - 13, 22], [cx + 2, 8]]); shin(cx + 1, 1)
      before(p, q => { chain(q, [[cx - 5, 47 + d], [cx - 6 - at(step, 0, 1, 0, 0), 60 + d], [cx - 1, 68 + d]]); fist(q, cx + 1, 73 + d, 1.05); q.ellipse(cx - 5, 46 + d, 4, 4, iron); q.set(cx - 5, 45 + d, STEEL) })
      return
    }
    shin(cx - 15, 1); shin(cx + 15, 0.82)
    p.rect(cx - 29, 33 + d, 58, 49, blocks); p.ellipse(cx, 33 + d, 29, 27, blocks); p.rect(cx - 32, 78 + d, 64, 5, slab(stone, cx - 32, 64)); p.rect(cx - 32, 78 + d, 64, 1, lit(stone, 1.25))
    for (let i = -3; i <= 3; i++) { const a = i * 0.42; p.line(cx + Math.sin(a) * 20, 33 + d - Math.cos(a) * 19, cx + Math.sin(a) * 28, 33 + d - Math.cos(a) * 26, seam) }
    p.rect(cx - 20, 33 + d, 40, 45, INK); p.ellipse(cx, 33 + d, 20, 18, INK); p.rect(cx - 19, 33 + d, 38, 45, boards); p.ellipse(cx, 33 + d, 19, 17, boards)
    const ajar = at(step, 0, 0, 0, 1); p.rect(cx - 0.5, 17 + d, 1 + ajar, 61, ajar ? glow : INK)
    for (const y of [48, 73]) { p.rect(cx - 19, y + d, 38, 3, iron); for (let i = 0; i < 6; i++) p.set(cx - 17 + i * 7, y + 1 + d, STEEL) }
    p.poly([[cx - 6, 3 + d], [cx + 6, 3 + d], [cx + 4, 18 + d], [cx - 4, 18 + d]], slab(stone, cx - 6, 12)); p.rect(cx - 6, 3 + d, 12, 1, lit(stone, 1.3))
    tufts(p, [[cx - 20, 14], [cx - 11, 8], [cx + 22, 17], [cx - 28, 34], [cx + 27, 77]])
    if (back) {
      // What it says on the side that nobody reads.
      before(p, q => { q.rect(cx - 22, 58 + d, 44, 6, slab(oak, cx - 22, 44)); for (const e of [-1, 1]) q.rect(cx + e * 18 - 3, 55 + d, 6, 12, iron) })
      before(p, q => { q.line(cx - 8, 28 + d, cx, 22 + d, twine, 1); q.line(cx + 8, 28 + d, cx, 22 + d, twine, 1); q.rect(cx - 11, 28 + d + (step === 1 ? 1 : 0), 22, 11, paper); letters(q, cx - 8, 31 + d + (step === 1 ? 1 : 0), 'PULL', hex('#b03434')) })
    } else {
      for (const e of [-1, 1]) {
        const x = cx + e * 10, look = step === 3 ? -1.5 : 0
        p.rect(x - 6, 30 + d, 12, 14, iron); p.ellipse(x, 30 + d, 6, 5, iron); p.rect(x - 5, 30 + d, 10, 13, INK); p.ellipse(x, 30 + d, 5, 4, INK)
        if (step === 2) p.rect(x - 4, 37 + d, 8, 1, glow); else { p.ellipse(x, 36 + d, 5, 5, glow); p.rect(x - 1 + look, 35 + d, 2, 4, INK) }
        for (const u of [-4, 3]) p.rect(x + u, 27 + d, 1, 16, iron)
        // Its brows are sad ones.
        before(p, q => q.poly([[cx + e * 3, 21 + d - ajar], [cx + e * 19, 26 + d], [cx + e * 19, 30 + d], [cx + e * 3, 25 + d - ajar]], slab(stone, cx + e * 11 - 8, 16)))
      }
      before(p, q => { q.ellipse(cx, 59 + d - knock * 0.4, 6.5, 6.5 - knock * 0.6, brass); q.ellipse(cx, 58 + d - knock * 0.4, 4, 4, boards) }); before(p, q => { orb(q, cx, 50 + d, 5.4, 5, brass); q.rect(cx - 3, 49 + d, 2, 1, INK); q.rect(cx + 1, 49 + d, 2, 1, INK); q.rect(cx - 2, 52 + d, 4, 1, INK) })
      before(p, q => { q.poly([[cx - 12, 68 + d], [cx + 12, 68 + d], [cx + 14, 74 + d], [cx - 14, 74 + d]], slab(brass, cx - 14, 28)); q.poly([[cx - 9, 69 + d], [cx + 9, 69 + d], [cx + 11, 73 + d], [cx - 11, 73 + d]], INK) }); before(p, q => { q.poly([[cx + 1, 71 + d], [cx + 9, 71 + d], [cx + 11, 79 + d], [cx + 2, 80 + d]], paper); q.rect(cx + 7, 76 + d, 2, 2, hex('#d8483e')) })
    }
    const l = back ? -1 : 1
    before(p, q => lamp(q, cx + l * 28, 34 + d, l))
    for (const e of [-1, 1]) before(p, q => { q.ellipse(cx + e * 29, 54 + d, 4, 4, iron); q.set(cx + e * 29, 53 + d, STEEL); chain(q, [[cx + e * 30, 55 + d], [cx + e * (35 + at(step, 0, 1, 0, 0)), 63 + d], [cx + e * 34, 70 + d]]); fist(q, cx + e * 35, 75 + d, e < 0 ? 1.05 : 0.84) })
  }, spark(p, view, step) {
    if (view === 'side') return
    const x = view === 'back' ? 10 : 78, y = 44 + sink(step); for (const [u, v] of [[-5, 0], [5, 1], [0, -7]]) if ((u + v + step) % 2) p.set(x + u, y + v, hex('#fff0b8'))
  } },

  /** A hermit crab with a lorgnette, whose shell is a cabinet of curiosities with a roof and a clock. */
  ottoline: { w: 96, h: 92, body: 31, paint(p, view, step) {
    const cx = 48, foot = 90, d = sink(step), side = view === 'side', back = view === 'back', wag = at(step, 0, 3, 0, -3)
    const shell = hex('#ec6a48'), dim = lit(shell, 0.7), pale = hex('#ffcfa0'), wood = hex('#8a5230'), dark = hex('#3c2430'), trim = hex('#c98a4c'), roof = hex('#3f7a86'), cream = hex('#f6ecd0'), bone = hex('#ece4d0'), jade = hex('#4cb088'), plum = hex('#9a5aa8'), blue = hex('#5a8ad0'), rose = hex('#e05a6a')
    const clock = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 6, 6, GOLD); q.ellipse(x, y, 4.6, 4.6, cream); q.line(x - 0.5, y - 0.5, x - 0.5, y - 4, INK); q.line(x - 0.5, y - 0.5, x + at(step, 2.5, 2, 1, 2), y + at(step, 0, 1, 2, 1), rose) }
    // One of everything, by its place on the shelves.
    const things: ((q: Pixels, x: number, y: number) => void)[] = [
      (q, x, y) => { q.ellipse(x, y - 5, 4, 3.6, bone); q.rect(x - 2, y - 3, 4, 3, bone); q.rect(x - 2.5, y - 6, 2, 2, INK); q.rect(x + 1, y - 6, 2, 2, INK); q.rect(x - 1, y - 2, 1, 2, INK) },
      (q, x, y) => { q.poly([[x - 2, y - 9], [x + 2, y - 9], [x + 1, y - 6], [x + 4, y - 3], [x + 2, y], [x - 2, y], [x - 4, y - 3], [x - 1, y - 6]], slab(blue, x - 4, 8)); q.rect(x - 3, y - 4, 6, 1, WHITE) },
      (q, x, y) => { q.poly([[x - 3, y - 9], [x + 1, y - 9], [x + 1, y - 4], [x + 5, y - 3], [x + 5, y], [x - 3, y]], hex('#7a4a34')); q.rect(x - 3, y - 9, 4, 2, trim); q.rect(x - 3, y - 1, 8, 1, INK) },
      (q, x, y) => { q.poly([[x, y - 9], [x + 4, y - 5], [x, y], [x - 4, y - 5]], ball(jade, x, y - 5, 4, 5)); q.line(x - 2, y - 6, x, y - 8, WHITE) },
      (q, x, y) => { for (const [u, f, h] of [[-5, rose, 8], [-2, jade, 9], [1, plum, 7], [4, GOLD, 8]] as [number, RGB, number][]) { q.rect(x + u, y - h, 2, h, f); q.rect(x + u, y - h + 2, 2, 1, cream) } },
      (q, x, y) => { q.poly([[x - 5, y - 6], [x - 3, y - 3], [x, y - 8], [x + 3, y - 3], [x + 5, y - 6], [x + 4, y], [x - 4, y]], GOLD); q.rect(x - 1, y - 2, 2, 1, rose) },
    ]
    const cell = (q: Pixels, x: number, y: number, w: number, h: number, i: number) => { q.rect(x, y, w, h, dark); q.rect(x, y, w, 2, lit(dark, 0.7)); things[i % things.length](q, x + w / 2, y + h) }
    const gable = (q: Pixels, x0: number, x1: number, y: number, h: number) => { const m = (x0 + x1) / 2; q.poly([[x0 - 4, y], [m - 6, y - h], [m + 6, y - h], [x1 + 4, y]], (x, v) => ((v - y + 100) % 4 < 1 ? lit(roof, 0.7) : (Math.floor(x) + ((v - y + 100) >> 2) * 3) % 6 === 0 ? lit(roof, 0.8) : x < m - 8 ? lit(roof, 1.15) : roof)); q.rect(x0 - 5, y, x1 - x0 + 10, 3, slab(trim, x0 - 5, x1 - x0 + 10)) }
    const spoon = (q: Pixels, x: number, y: number) => { const u = at(step, 0, 1, 0, -1); q.line(x, y, x + u, y + 5, trim); q.rect(x + u - 0.5, y + 5, 2, 9, STEEL); q.ellipse(x + u + 0.5, y + 16, 3, 4, STEEL); q.ellipse(x + u + 0.5, y + 16, 1.6, 2.6, IRON) }
    const leg = (q: Pixels, x: number, y: number, dir: number, long: number, lift: number, f: RGB) => { limb(q, [[x, y], [x + dir * long * 0.55, y - 5 - lift], [x + dir * long, foot - 5 - lift]], 4, f); q.poly([[x + dir * long - 2.5, foot - 7 - lift], [x + dir * long + 2.5, foot - 7 - lift], [x + dir * (long + 2), foot + 1 - lift]], pale) }
    const claw = (q: Pixels, x: number, y: number, r: number, dir: number, gape: number, f: RGB) => {
      q.ellipse(x, y, r, r * 0.8, ball(f, x, y, r, r)); q.poly([[x - r * 0.8, y - r * 0.2], [x - r * 0.9 - gape * 0.5, y - r * 1.5], [x - r * 0.1, y - r * 1.9 - gape * 0.4], [x - r * 0.25, y - r * 0.9], [x, y]], f)
      q.poly([[x + r * 0.85, y - r * 0.1], [x + r * 0.95 + gape * 0.5, y - r * 1.2], [x + r * 0.45 + gape * 0.2, y - r * 1.6], [x + r * 0.2, y - r * 0.8], [x, y]], lit(f, dir > 0 ? 0.86 : 1.14)); q.rect(x - r * 0.4, y - r * 0.1, 2, 2, pale); q.rect(x + r * 0.2, y + r * 0.3, 2, 1, pale)
    }
    const duster = (q: Pixels, x: number, y: number) => { q.line(x, y + 7, x + wag * 0.5, y - 9, trim, 2); for (const [u, v, r] of [[-3, -13, 3.6], [3, -13, 3.6], [0, -17, 4], [0, -12, 4]]) q.ellipse(x + u + wag, y + v, r, r, ball(plum, x + wag, y - 14, 7, 7)); q.rect(x - 1 + wag, y - 18, 1, 6, lit(plum, 1.4)) }
    const eye = (q: Pixels, x: number, y: number, x0: number, y0: number, look: number) => { limb(q, [[x0, y0], [x, y + 3]], 3, shell); q.ellipse(x, y, 4.4, 4.6, WHITE); if (step === 2 && look < 0.5) { q.rect(x - 4, y - 5, 8, 5, shell); q.rect(x - 4, y, 8, 1, INK) } else q.rect(x - 1 + look, y - 1, 2, 4, INK) }
    if (side) {
      // The cabinet is roped on and leans back; its end is all little drawers.
      for (const [u, l, k] of [[4, -16, 0], [12, -12, 1], [20, 12, 0]]) leg(p, cx + u, 78 + d, Math.sign(l), Math.abs(l), k && step === 1 ? 2 : 0, dim)
      p.rect(cx - 36, 25 + d, 46, 52, slab(wood, cx - 36, 46)); gable(p, cx - 36, cx + 10, 22 + d, 13); p.rect(cx - 39, 76 + d, 52, 4, slab(trim, cx - 39, 52))
      for (let r = 0; r < 3; r++) for (let c = 0; c < 2; c++) cell(p, cx - 33 + c * 21, 28 + d + r * 16, 19, 13, r * 2 + c + 1)
      p.rect(cx - 29, 5 + d, 6, 6, hex('#a04a38')); p.rect(cx - 30, 4 + d, 8, 2, lit(hex('#a04a38'), 0.7)); before(p, q => clock(q, cx - 13, 16 + d))
      before(p, q => spoon(q, cx + 13, 25 + d))
      p.line(cx - 36, 60 + d, cx + 16, 72 + d, cream, 1); p.line(cx - 36, 61 + d, cx + 16, 73 + d, lit(cream, 0.7), 1)
      before(p, q => { limb(q, [[cx + 28, 70 + d], [cx + 36, 62 + d]], 6, dim); claw(q, cx + 38, 58 + d, 6, 1, at(step, 0, 2, 0, 1), dim) })
      before(p, q => { q.ellipse(cx + 18, 72 + d, 17, 10, ball(shell, cx + 18, 72 + d, 17, 10)); q.ellipse(cx + 22, 78 + d, 11, 3.6, pale); for (let i = 0; i < 5; i++) q.rect(cx + 18 + i * 3, 78 + d - i * 1.2, 2, 2, i % 2 ? jade : GOLD); q.line(cx + 30, 72 + d, cx + 34, 73 + d, INK); q.line(cx + 32, 66 + d, cx + 43, 70 + d + wag * 0.4, dim); q.line(cx + 32, 67 + d, cx + 44, 76 + d - wag * 0.4, dim) })
      before(p, q => { eye(q, cx + 30, 50 + d, cx + 28, 64 + d, 1) }); before(p, q => { eye(q, cx + 22, 48 + d + at(step, 0, 0, 0, 1), cx + 21, 64 + d, 1.4) })
      before(p, q => q.ellipse(cx + 32, 50 + d, 4, 6.8, (x, y) => (Math.hypot((x + 0.5 - cx - 32) * 1.7, y + 0.5 - 50 - d) > 5 ? GOLD : null))); p.line(cx + 33, 56 + d, cx + 36, 62 + d, GOLD, 2)
      before(p, q => { leg(q, cx + 8, 79 + d, -1, 13, 0, shell); leg(q, cx + 16, 80 + d, 1, 5, step === 3 ? 2 : 0, shell); leg(q, cx + 24, 79 + d, 1, 13, 0, shell) })
      before(p, q => { duster(q, cx + 2, 48 + d); limb(q, [[cx + 14, 70 + d], [cx + 6, 66 + d], [cx + 2, 60 + d]], 6, shell); claw(q, cx + 2, 58 + d, 6.5, -1, 0, shell) })
      return
    }
    for (const e of [-1, 1]) for (let i = 0; i < 2; i++) leg(p, cx + e * (12 + i * 4), 79 + d, e, 18 + i * 9, step === (e < 0 ? 1 : 3) && i ? 2 : 0, e < 0 ? shell : dim)
    const l = cx - 27, w = 54
    p.rect(l, 25 + d, w, 55, slab(wood, l, w)); gable(p, l, l + w, 22 + d, 15); p.rect(l - 3, 77 + d, w + 6, 4, slab(trim, l - 3, w + 6)); p.rect(cx + 12, 3 + d, 6, 9, hex('#a04a38')); p.rect(cx + 11, 2 + d, 8, 2, hex('#7a3830'))
    if (back) {
      for (let y = 26; y < 77; y++) if ((y - 26) % 9 === 0) p.rect(l + 1, y + d, w - 2, 1, lit(wood, 0.6)); for (let i = 0; i < 6; i++) p.rect(l + 3 + ((i * 23) % 47), 30 + d + i * 9, 1, 3, lit(wood, 0.6))
      // Labels, for the things she can't show.
      for (const [u, v, a] of [[6, 30, 13], [35, 38, 12], [8, 58, 12], [34, 60, 14]]) { p.rect(l + u, v + d, a, 7, cream); p.rect(l + u + 2, v + 2 + d, a - 5, 1, IRON); p.rect(l + u + 2, v + 4 + d, a - 7, 1, IRON); p.set(l + u + a - 2, v + 1 + d, rose) }
      before(p, q => { q.line(l + 24, 40 + d, l + 24, 44 + d, trim, 2); q.ellipse(l + 25, 50 + d, 7, 7, blue); q.ellipse(l + 25, 50 + d, 5, 5, hex('#8fc06a')); q.ellipse(l + 23, 49 + d, 3, 4, blue); q.rect(l + 21, 57 + d, 9, 2, GOLD) }); before(p, q => spoon(q, l - 5, 27 + d))
      before(p, q => { for (const e of [-1, 1]) { q.line(l + (e < 0 ? 0 : w), 34 + d, cx, 72 + d, cream, 2) } q.ellipse(cx, 72 + d, 3, 3, cream) })
      before(p, q => { q.ellipse(cx, 81 + d, 14, 5, ball(shell, cx, 81 + d, 14, 6)) })
      before(p, q => { duster(q, cx - 36, 48 + d); limb(q, [[cx - 24, 74 + d], [cx - 35, 68 + d], [cx - 36, 60 + d]], 6, shell); claw(q, cx - 36, 58 + d, 7, -1, 0, shell) }); before(p, q => { limb(q, [[cx + 24, 74 + d], [cx + 34, 71 + d]], 7, dim); claw(q, cx + 36, 66 + d, 9, 1, at(step, 0, 2, 0, 1), dim) })
      return
    }
    for (let r = 0; r < 2; r++) for (let c = 0; c < 3; c++) cell(p, l + 3 + c * 17, 28 + d + r * 16, 14, 13, r * 3 + c)
    before(p, q => clock(q, cx, 14 + d)); before(p, q => spoon(q, l + w + 4, 27 + d))
    before(p, q => {
      q.ellipse(cx, 74 + d, 21, 11, ball(shell, cx, 74 + d, 21, 11)); q.ellipse(cx, 81 + d, 14, 4, pale); for (const [u, v] of [[-14, 71], [12, 69], [-9, 67], [15, 74]]) q.rect(cx + u, v + d, 2, 1, pale)
      for (let i = -4; i <= 4; i++) { const y = 83 + d - i * i * 0.5; if (i) q.rect(cx + i * 3 - 1, y - 1, 2, 2, i % 2 ? jade : GOLD); else q.ellipse(cx, y, 2.4, 2.4, plum) } q.rect(cx - 3, 74 + d, 6, 1, INK); q.set(cx - 4, 73 + d, INK); q.set(cx + 3, 73 + d, INK); if (d) q.rect(cx - 2, 75 + d, 4, 1, INK)
      for (const e of [-1, 1]) { q.line(cx + e * 8, 68 + d, cx + e * 18, 62 + d + wag * 0.3 * e, dim); q.line(cx + e * 18, 62 + d + wag * 0.3 * e, cx + e * 22, 64 + d, dim) }
    })
    before(p, q => { eye(q, cx - 8, 55 + d, cx - 6, 67 + d, step === 3 ? -1.5 : 0); eye(q, cx + 8, 54 + d + at(step, 0, 0, -1, 0), cx + 6, 67 + d, step === 3 ? -1.5 : 0.6) })
    // The lorgnette, on its stick.
    before(p, q => q.ellipse(cx + 8, 54.5 + d, 6.8, 6.8, (x, y) => (Math.hypot(x + 0.5 - cx - 8, y + 0.5 - 54.5 - d) > 5.2 ? GOLD : null))); p.line(cx + 14, 59 + d, cx + 25, 66 + d, GOLD, 2)
    before(p, q => { limb(q, [[cx + 18, 74 + d], [cx + 30, 74 + d]], 7, dim); claw(q, cx + 31, 70 + d, 9, 1, at(step, 0, 2, 0, 1), lit(shell, 0.88)) })
    before(p, q => { duster(q, cx - 36, 48 + d); limb(q, [[cx - 18, 74 + d], [cx - 32, 70 + d], [cx - 36, 61 + d]], 6, shell); claw(q, cx - 36, 59 + d, 7, -1, 0, shell) })
  } },

  /** A tin juggernaut off a nursery shelf: a drum on wheels, a helmet with horns, great painted teeth, and a key in its back. */
  gormagog: { w: 40, h: 36, body: 52, paint(p, view, step) {
    const cx = view === 'side' ? 21 : 20, foot = 34, side = view === 'side', back = view === 'back', d = sink(step), shake = at(step, 0, 1, 0, -1)
    const tin = hex('#d63c34'), navy = hex('#34508a'), cream = hex('#fbeecb'), dull = lit(tin, 0.68)
    const wheel = (x: number, r: number, f = 1) => { p.ellipse(x, foot - r + 1, r, r, lit(navy, f)); p.ellipse(x, foot - r + 1, r - 1.6, r - 1.6, lit(GOLD, f)); const a = step * 0.52; for (const u of [0, 2.09, 4.19]) p.line(x - 0.5, foot - r + 0.5, x - 0.5 + Math.cos(a + u) * (r - 2), foot - r + 0.5 + Math.sin(a + u) * (r - 2), lit(navy, f)); p.set(x, foot - r + 0.5, STEEL) }
    // It turns by quarters, so it is seen broad, then thin.
    const key = (q: Pixels, x: number, y: number, seen: 'broad' | 'side') => {
      const k = at(step, 1, 0.55, 0.2, 0.55)
      if (seen === 'side') { q.rect(x - 5, y, 6, 2, GOLD); for (const e of [-1, 1]) q.ellipse(x - 7, y + 1 + e * 3.6 * k, 2.6, Math.max(1.4, 3.2 * k), GOLD); if (k > 0.5) for (const e of [-1, 1]) q.rect(x - 8, y + 0.5 + e * 3.6 * k, 1, 1, lit(GOLD, 0.45)); return }
      const a = step * 0.785; for (const e of [-1, 1]) q.ellipse(x + Math.cos(a) * 4.4 * e, y + Math.sin(a) * 4.4 * e, 3.4, 3.4, GOLD); for (const e of [-1, 1]) q.rect(x + Math.cos(a) * 4.6 * e - 0.5, y + Math.sin(a) * 4.6 * e - 0.5, 1, 1, lit(GOLD, 0.45)); q.ellipse(x, y, 2, 2, lit(GOLD, 0.75))
    }
    const horn = (q: Pixels, x: number, y: number, e: number, f: number) => { q.line(x, y, x + e * 4, y - 1, lit(cream, f), 2); q.line(x + e * 4, y - 1, x + e * 5, y - 5, lit(cream, f), 2) }
    if (side) {
      wheel(cx - 6, 4.5, 0.7); wheel(cx + 7, 4.5, 0.7); before(p, q => key(q, cx - 9, 19 + d, 'side'))
      p.rect(cx - 9, 14 + d, 17, 15, slab(tin, cx - 9, 17)); p.rect(cx - 9, 16 + d, 17, 1, GOLD); p.rect(cx - 9, 26 + d, 18, 2, navy); for (let i = 0; i < 4; i++) p.set(cx - 7 + i * 4, 27 + d, STEEL)
      before(p, q => {
        q.poly([[cx + 2, 18 + d], [cx + 12, 18 + d], [cx + 13, 25 + d], [cx + 3, 26 + d]], INK); for (let i = 0; i < 3; i++) { q.poly([[cx + 4 + i * 3, 18 + d], [cx + 7 + i * 3, 18 + d], [cx + 5.5 + i * 3, 21 + d]], WHITE); q.poly([[cx + 4 + i * 3, 26 + d + (d ? 1 : 0)], [cx + 7 + i * 3, 26 + d + (d ? 1 : 0)], [cx + 5.5 + i * 3, 22 + d]], WHITE) } q.rect(cx + 2, 25 + d + (d ? 1 : 0), 12, 2, navy)
        q.poly([[cx - 6, 14 + d], [cx - 4, 8 + d], [cx + 5, 7 + d], [cx + 10, 12 + d], [cx + 12, 18 + d], [cx - 6, 18 + d]], ball(navy, cx + 2, 13 + d, 9, 6)); q.rect(cx - 6, 17 + d, 18, 1, GOLD); q.rect(cx + 6, 13 + d, 4, 3, FLAME); q.rect(cx + 8, 14 + d, 2, 2, INK); q.line(cx + 4, 11 + d, cx + 9, 13 + d, INK)
      }); before(p, q => horn(q, cx - 1, 9 + d, -1, 1))
      wheel(cx - 5, 5); wheel(cx + 8, 5)
      before(p, q => { limb(q, [[cx - 3, 20 + d], [cx + 1, 23 + d], [cx + 3, 19 + d - shake]], 2.6, STEEL); q.ellipse(cx + 3.5, 17.5 + d - shake, 2.6, 2.4, cream) })
      return
    }
    for (const e of [-1, 1]) { p.rect(cx + e * 11 - 2, foot - 9, 4, 11, lit(navy, e < 0 ? 1.1 : 0.8)); for (let i = 0; i < 3; i++) p.rect(cx + e * 11 - 2, foot - 8 + ((i * 4 + step) % 10), 4, 1, GOLD) }
    p.rect(cx - 9, 14 + d, 18, 16, slab(tin, cx - 9, 18)); p.rect(cx - 9, 29 + d, 18, 2, navy)
    const arm = (e: number) => before(p, q => { const up = e > 0 ? 9 + d - shake * 2 : 24 + d; limb(q, [[cx + e * 9, 19 + d], [cx + e * 14, 19 + d], [cx + e * 14, up + (e > 0 ? 3 : 0)]], 2.6, e < 0 ? STEEL : lit(STEEL, 0.8)); q.ellipse(cx + e * 14, up, 3, 2.8, cream) })
    const dome = (q: Pixels) => { q.poly([[cx - 10, 17 + d], [cx - 9, 10 + d], [cx - 4, 6 + d], [cx + 4, 6 + d], [cx + 9, 10 + d], [cx + 10, 17 + d]], ball(navy, cx, 12 + d, 11, 7)); q.rect(cx - 10, 16 + d, 20, 1, GOLD); q.rect(cx - 0.5, 4 + d, 1, 3, GOLD); q.ellipse(cx, 3.5 + d, 1.5, 1.5, tin) }
    if (back) {
      before(p, q => { dome(q); for (const e of [-1, 1]) horn(q, cx + e * 8 - 1, 9 + d, e, e < 0 ? 1 : 0.85) }); p.rect(cx - 9, 19 + d, 18, 1, GOLD); for (const u of [-7, 6]) p.set(cx + u, 27 + d, STEEL)
      arm(-1); before(p, q => key(q, cx, 23 + d, 'broad')); return
    }
    before(p, q => {
      const gape = d; q.rect(cx - 8, 17 + d, 16, 10 + gape, INK); for (let i = 0; i < 4; i++) { q.poly([[cx - 8 + i * 4, 17 + d], [cx - 4 + i * 4, 17 + d], [cx - 6 + i * 4, 21.5 + d]], WHITE); q.poly([[cx - 8 + i * 4, 27 + d + gape], [cx - 4 + i * 4, 27 + d + gape], [cx - 6 + i * 4, 22.5 + d + gape]], WHITE) } q.rect(cx - 9, 27 + d + gape, 18, 2, dull)
      dome(q); for (const e of [-1, 1]) { horn(q, cx + e * 8 - 1, 9 + d, e, e < 0 ? 1 : 0.85); q.rect(cx + e * 4 - 2, 12 + d, 4, 3, FLAME); q.rect(cx + e * 3 - 1, 13 + d, 2, 2, INK); q.line(cx + e * 7 - (e < 0 ? 0 : 1), 9 + d, cx + e * 2 - (e < 0 ? 0 : 1), 12 + d, INK) }
    })
    arm(-1); arm(1)
  } },
} satisfies Record<string, Beast>
