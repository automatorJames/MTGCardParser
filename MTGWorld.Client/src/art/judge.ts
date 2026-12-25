import { hash2 } from '../world/rng.ts'
import { hex, lit, mix, Pixels, type RGB } from './pixels.ts'
import { cloudy, colors, curve, limb, type Pt, ramp, star, TAU, under } from './swag/kit.ts'

// The Universal Judge: a very tall person with a very small book. Of the robe one sees the lower end, which comes down until the
// shoes are on the ground, however long that takes; then the rest of the Judge leans down from out of the picture to have a look.

const INK = hex('#0c0a1c'), GOLD = hex('#e8bc58'), CREAM = hex('#f7eed8'), NIGHT = colors('0d0c26 171642 27225e 40307c 6a4690 a0609c'), CLOTH = NIGHT.slice(0, 5)
const WIG = colors('6a5f98 a89cd0 d6cdf0 fbf6ff'), SKIN = colors('5a4668 a88aa0 dcc2c4 f8e6da')

export const ROBE = [132, 560] as const
/** The robe from as high as one likes to the shoes: the night sky, with a hem of the moon's phases. */
export function paintRobe(): Pixels {
  const [w, h] = ROBE, p = new Pixels(w, h), cx = w / 2, hem = h - 30
  // The shoes, pointing out to either side, buckled.
  for (const s of [-1, 1]) {
    const x = cx + s * 24
    p.ellipse(x + s * 11, h - 9, 21, 9, INK); p.rect(x - 14, h - 24, 28, 17, INK); p.ellipse(x + s * 11, h - 10, 19, 7, (_, v) => (v < h - 13 ? hex('#4a4468') : hex('#262238'))); p.rect(x - 11, h - 24, 22, 14, hex('#1c1830'))
    p.rect(x - 32 + (s > 0 ? 14 : 14), h - 2, 38, 2, INK); p.rect(x + s * 7 - 7, h - 20, 14, 10, GOLD); p.rect(x + s * 7 - 4, h - 17, 8, 4, hex('#1c1830')); p.rect(x + s * 7 - 7, h - 20, 14, 1, hex('#fff0b8'))
  }
  const half = (y: number) => 41 + (y / hem) * 17 + Math.sin(y / 60) * 1.2
  for (let y = 0; y < hem; y++) {
    const r = half(y)
    for (let x = Math.ceil(cx - r); x <= cx + r; x++) {
      const u = (x - cx) / r, fold = Math.sin(u * 9.5 + Math.sin(y / 90) * 0.5) * 0.5 + 0.5, round = Math.sqrt(Math.max(0, 1 - u * u)), milk = Math.max(0, cloudy(x + 40, y * 0.55 + x * 0.5, 34, 12, 4) - 0.42) * 2.3
      if (Math.abs(u) > 0.975) { p.set(x, y, INK); continue }
      p.set(x, y, ramp(CLOTH, 0.05 + round * 0.24 + fold * 0.13 - (u > 0.35 ? 0.12 : 0) + milk * 0.62, x, y, 0.75))
    }
  }
  // Stars, and here and there a world, going about its business.
  for (let i = 0; i < 330; i++) { const y = hash2(i, 1) * (hem - 20), x = cx + (hash2(i, 2) - 0.5) * 1.9 * half(y), b = hash2(i, 3); if (b > 0.94) star(p, x, y, 1, hex('#ffffff'), hex('#b9a8ec')); else p.set(x, y, b > 0.6 ? CREAM : hex('#a79ad8')) }
  const world = (x: number, y: number, r: number, cols: RGB[], ring?: RGB) => {
    if (ring) for (let a = Math.PI; a < TAU; a += 0.02) p.set(x + Math.cos(a) * r * 1.9, y + Math.sin(a) * r * 0.5 + Math.cos(a) * r * 0.45, lit(ring, 0.6))
    p.ellipse(x, y, r + 1, r + 1, INK); p.ellipse(x, y, r, r, (u, v) => { const d = Math.hypot(u - x + r * 0.4, v - y + r * 0.4) / (r * 1.5); return ramp(cols, 1 - d + Math.sin(v * 0.9 + cloudy(u, v, 6, 4) * 5) * 0.14, u, v, 0.7) })
    if (ring) for (let a = 0; a < Math.PI; a += 0.02) for (const k of [1.9, 1.66]) p.set(x + Math.cos(a) * r * k, y + Math.sin(a) * r * 0.5 * (k / 1.9) + Math.cos(a) * r * 0.45 * (k / 1.9), ring)
  }
  world(cx - 17, h - 128, 12, colors('3a1c3c 8a3c4a d87a4a f6c67a'), GOLD); world(cx + 25, h - 196, 7, colors('123048 2f7f96 8fd8c4')); world(cx + 6, h - 262, 16, colors('241c4a 5a4aa0 a69be0 efe8ff')); world(cx - 28, h - 330, 6, colors('4a2018 b8543a f2a86a')); world(cx + 20, h - 412, 11, colors('1c3a2a 4a8a50 b8d880'), hex('#b8e0c8')); world(cx - 14, h - 500, 9, colors('4a3818 b8862f ffe39a'))
  // The hem: gold, the moon in all her moods, gold.
  for (let x = 0; x < w; x++) for (let y = hem - 27; y < hem; y++) { if (!p.solid(x, y) || Math.abs(x - cx) > half(y) * 0.975) continue; const d = hem - 1 - y; if (d < 3 || d > 23) p.set(x, y, d === 1 || d === 25 ? hex('#fff0b8') : d === 0 || d === 26 ? hex('#7a5422') : GOLD); else p.set(x, y, mix(under(p, x, y), INK, 0.6)) }
  for (let i = -3; i <= 3; i++) { const x = cx + i * 16, y = hem - 14, r = 5.6; p.ellipse(x, y, r, r, hex('#2f2a56')); p.ellipse(x, y, r, r, (u) => { const t = (u + 0.5 - x) / r, lim = (3 - Math.abs(i)) / 3; return i === 0 || (i < 0 ? t > 1 - lim * 2 : t < lim * 2 - 1) ? CREAM : null }) }
  return p
}

export const LEAN = [330, 190] as const
/** Where, at rest, the eyes are, and the hand that takes the card. */
export const HAND: Pt = [36, 122]
/**
 * The Judge above the shoulders, leaning down into the picture: from 0, out of sight, to 1, as low as a card is held. The robe goes on up out
 * of it at the right. The reading hand holds the book open once reading is 1, and mouth is how wide it stands.
 */
export function paintLean(down: number, reading: number, mouth = 0, blink = false): Pixels {
  const [w, h] = LEAN, p = new Pixels(w, h), k = 1 - Math.pow(1 - down, 2), up = (1 - k) * 175, X = 150 + (1 - k) * 60, Y = 72 - up, neck: Pt = [X + 34, Y + 17]
  // The back is one long bow, like a street lamp's.
  const back = curve([[w - 32, -90], [w - 38, -34 - up * 0.4], [w - 66, 6 - up * 0.7], [neck[0] + 28, Y + 12], neck], 1.6), sky = (dark: number) => [INK, lit(NIGHT[1], dark), lit(NIGHT[2], dark), lit(NIGHT[3], dark)]
  const arm = (pts: Pt[], dark: number) => limb(p, curve(pts, 1.4), 15, 11, sky(dark))
  const cuff = (x: number, y: number) => { p.ellipse(x, y, 13, 8, INK); p.ellipse(x, y, 12, 7, GOLD); p.ellipse(x, y + 1.5, 9.5, 5, hex('#2a1c3a')); for (let i = -3; i <= 3; i++) p.ellipse(x + i * 2.8, y + 5 - Math.abs(i) * 0.5, 2.4, 3.2, i % 2 ? CREAM : hex('#d8cce0')) }
  /** A hand hanging from its cuff: long fingers. */
  const hand = (x: number, y: number, way: number) => { for (let i = 0; i < 4; i++) { const f: Pt[] = [[x + (i - 1.5) * 3.6, y + 2], [x + (i - 1.5) * 4.2 + way * 2, y + 10], [x + (i - 1.5) * 3.4 + way * (6 - i), y + 17 - Math.abs(i - 1.4) * 1.6]]; limb(p, curve(f, 0.8), 2.5, 1.6, SKIN) } p.ellipse(x, y + 2, 7.4, 5.6, SKIN[0]); p.ellipse(x, y + 1.4, 6.5, 4.8, SKIN[2]) }
  // The far arm, down to the card.
  const reach = Math.max(0, k * 1.6 - 0.6), hx = HAND[0] + (1 - reach) * 120, hy = HAND[1] - (1 - reach) * 150
  hand(hx, hy, 1); arm([[neck[0] + 14, Y + 14], [X - 24 + (1 - reach) * 60, Y + 46 - (1 - reach) * 40], [hx + 26, hy - 20], [hx + 3, hy - 8]], 0.8); cuff(hx + 1, hy - 5)
  limb(p, back, 31, 21, [INK, NIGHT[1], NIGHT[2], NIGHT[2]])
  // The sky goes on up the back.
  for (let y = 0; y < h; y++) for (let x = 60; x < w; x++) { const c = under(p, x, y); if (!p.solid(x, y) || c[2] < 70 || c[0] > 110) continue; const m = cloudy(x + 10, y, 22, 31, 4); if (m > 0.5) p.set(x, y, ramp([c, NIGHT[3], NIGHT[4]], (m - 0.5) * 3.4, x, y, 0.8)); if (hash2(x, y, 6) > 0.985) p.set(x, y, hash2(x, y, 7) > 0.6 ? CREAM : hex('#b9a8ec')) }
  // A jabot, much starched.
  for (let i = 0; i < 6; i++) { const y = Y + 20 + i * 6, r = 11 - i * 0.7; p.ellipse(X + 24 + (i % 2 ? 2 : -2), y, r + 1, 5, SKIN[0]); p.ellipse(X + 24 + (i % 2 ? 2 : -2), y - 0.6, r, 4, i % 2 ? hex('#e4dcf0') : CREAM); for (let n = -3; n <= 3; n++) p.rect(X + 24 + n * 3, y, 1, 3, hex('#b8a9c8')) }
  head(p, X, Y, mouth, blink)
  // The near arm, and in the hand the book. It isn't much of a book.
  const bx = X + 66, by = Y + 74 - reading * 8
  if (k > 0.35) {
    hand(bx, by - 8, -1); arm([[neck[0] + 18, Y + 24], [neck[0] + 44, Y + 44], [bx + 16, by - 26], [bx + 2, by - 17]], 1.1); cuff(bx + 1, by - 13)
    const open = reading > 0.5
    if (open) { for (let y = -9; y < 4; y++) for (let x = -14; x < 14; x++) if (Math.hypot(x, y) < 13) { const a = 0.4 * (1 - Math.hypot(x, y) / 13); if (p.solid(bx - 6 + x, by + 10 + y)) p.set(bx - 6 + x, by + 10 + y, mix(under(p, bx - 6 + x, by + 10 + y), hex('#ffe9a8'), a)) } }
    p.rect(bx - (open ? 15 : 9), by + 5, open ? 18 : 10, 12, INK); p.rect(bx - (open ? 14 : 8), by + 6, open ? 16 : 8, 10, hex('#a8344a')); if (open) { p.rect(bx - 13, by + 5, 6, 9, CREAM); p.rect(bx - 5, by + 5, 6, 9, CREAM); for (let i = 0; i < 3; i++) { p.rect(bx - 12, by + 7 + i * 2, 4, 1, hex('#9a8a9a')); p.rect(bx - 4, by + 7 + i * 2, 4, 1, hex('#9a8a9a')) } } else { p.rect(bx - 6, by + 8, 4, 4, GOLD); p.rect(bx - 8, by + 6, 1, 10, hex('#d8586a')) }
    p.ellipse(bx - 1, by + 14, 3, 2.4, SKIN[0]); p.ellipse(bx - 1, by + 13.6, 2.4, 1.8, SKIN[3])
  }
  return p
}

/** A long face that looks down to the left, under a wig like a bank of cloud, with half-moon spectacles. */
function head(p: Pixels, X: number, Y: number, mouth: number, blink: boolean) {
  const curl = (x: number, y: number, r: number) => { p.ellipse(X + x, Y + y, r + 1, r + 1, WIG[0]); p.ellipse(X + x, Y + y, r, r, WIG[1]); p.ellipse(X + x - r * 0.16, Y + y - r * 0.2, r * 0.78, r * 0.72, WIG[2]); p.ellipse(X + x - r * 0.3, Y + y - r * 0.4, r * 0.4, r * 0.32, WIG[3]) }
  for (const [x, y, r] of [[20, -20, 13], [31, -8, 13], [34, 7, 12], [33, 22, 11], [31, 36, 9], [28, 47, 7]]) curl(x, y, r)
  // The face, from the brow to a chin that has waited a long time.
  p.poly([[X - 15, Y - 17], [X + 15, Y - 19], [X + 22, Y + 4], [X + 15, Y + 27], [X + 3, Y + 42], [X - 8, Y + 41], [X - 14, Y + 26], [X - 18, Y + 4]], SKIN[0])
  p.poly([[X - 13, Y - 16], [X + 14, Y - 18], [X + 20, Y + 4], [X + 13, Y + 26], [X + 2, Y + 40], [X - 7, Y + 39], [X - 12, Y + 25], [X - 16, Y + 4]], (x, y) => { const t = (x - X + 16) / 36 + (y - Y) / 160; return t > 0.82 ? SKIN[1] : t > 0.52 ? SKIN[2] : SKIN[3] })
  p.poly([[X + 4, Y + 24], [X + 13, Y + 14], [X + 10, Y + 27], [X + 3, Y + 34]], SKIN[1])
  // Brows, eyes and what the eyes look through.
  p.poly([[X - 17, Y - 7], [X - 7, Y - 10], [X - 6, Y - 7], [X - 15, Y - 4]], WIG[1]); p.poly([[X - 1, Y - 10], [X + 12, Y - 9], [X + 13, Y - 5], [X, Y - 7]], WIG[1]); p.line(X - 16, Y - 7, X - 8, Y - 9, WIG[3]); p.line(X, Y - 9, X + 11, Y - 8, WIG[3])
  for (const [x, r] of [[-11, 4.6], [6, 5.6]]) { p.ellipse(X + x, Y + 1, r, blink ? 1 : 3.4, blink ? SKIN[0] : CREAM); if (!blink) { p.ellipse(X + x - 1.4, Y + 2, 2.3, 2.6, hex('#4a3aa0')); p.rect(X + x - 2, Y + 1, 2, 2, INK); p.set(X + x - 2, Y + 0.5, hex('#ffffff')); p.rect(X + x - r, Y - 2.6, r * 2, 1.4, SKIN[0]) } }
  for (const [x, r] of [[-11, 6], [6, 7]]) for (let a = -0.1; a < Math.PI + 0.1; a += 0.05) p.set(X + x + Math.cos(a) * r, Y + 6 + Math.sin(a) * r * 0.72, GOLD)
  p.line(X - 17, Y + 6, X - 5, Y + 6, GOLD); p.line(X - 1, Y + 6, X + 13, Y + 6, GOLD); p.line(X + 13, Y + 6, X + 22, Y + 1, GOLD); p.rect(X - 5, Y + 6, 4, 1, GOLD)
  // The nose, which arrives first.
  p.poly([[X - 6, Y - 3], [X - 1, Y - 2], [X + 1, Y + 16], [X - 6, Y + 21], [X - 14, Y + 20], [X - 13, Y + 16]], SKIN[0]); p.poly([[X - 5, Y - 2], [X - 2, Y - 1], [X - 0.5, Y + 15], [X - 6, Y + 19.5], [X - 13, Y + 18.6], [X - 11, Y + 15]], (x) => (x > X - 4 ? SKIN[1] : SKIN[3])); p.rect(X - 6, Y + 18, 3, 1, SKIN[0])
  if (mouth > 0.1) { p.ellipse(X - 3, Y + 28, 5, 1 + mouth * 3, SKIN[0]); p.ellipse(X - 3, Y + 28, 3.8, mouth * 2.4, hex('#5a2038')) } else { p.line(X - 9, Y + 27, X + 4, Y + 28, SKIN[0]); p.set(X + 5, Y + 27, SKIN[0]) }
  p.line(X - 5, Y + 32, X, Y + 32, SKIN[1])
  for (const [x, y, r] of [[-18, -18, 9], [-9, -26, 11], [5, -30, 13], [19, -24, 10], [23, -10, 8], [24, 4, 7], [24, 16, 7], [22, 28, 6.5], [20, 38, 5.5]]) curl(x, y, r)
}
