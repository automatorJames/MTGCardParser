import { type Fill, hex, lit, mix, Pixels, type RGB } from './pixels.ts'

// Equipment as it lies in the vendor's cart: each after the picture on its card, by whole pixels, on a square of so many.

export const GEAR_SIZE = 30
type Draw = (p: Pixels) => void
type At = [number, number]

const STEEL = hex('#aab4c4'), DARK = hex('#4c5164'), GOLD = hex('#e2ac3e'), BRONZE = hex('#b57a3c'), WOOD = hex('#8d5f37'), BONE = hex('#e6dcc0'), LEATHER = hex('#96633a'), WHITE = hex('#f6f2e6'), INK = hex('#2a2433')

/** As a ball is lit from above and to the left. */
const round = (cx: number, cy: number, r: number, c: RGB): Fill => (x, y) => {
  const u = (x + 0.5 - cx) / r, v = (y + 0.5 - cy) / r, z = Math.sqrt(Math.max(0, 1 - u * u - v * v)), l = z * 0.7 - u * 0.4 - v * 0.55
  return lit(c, l > 0.98 ? 1.75 : l > 0.75 ? 1.28 : l > 0.42 ? 1 : l > 0.1 ? 0.78 : 0.56)
}
const orb = (p: Pixels, cx: number, cy: number, r: number, c: RGB) => p.ellipse(cx, cy, r, r, round(cx, cy, r, c))
/** Lighter to the left, or by a line from one color to another. */
const sheen = (from: number, to: number, c: RGB): Fill => x => { const t = (x - from) / (to - from); return lit(c, t < 0.2 ? 1.1 : t < 0.42 ? 1.4 : t < 0.7 ? 1 : 0.7) }
const down = (from: number, to: number, a: RGB, b: RGB): Fill => (_, y) => mix(a, b, Math.max(0, Math.min(1, (y - from) / (to - from))))
const ring = (p: Pixels, cx: number, cy: number, r: number, wide: number, f: Fill, squash = 1) => p.ellipse(cx, cy, r, r * squash, (x, y) => Math.hypot(x + 0.5 - cx, (y + 0.5 - cy) / squash) < r - wide ? null : typeof f === 'function' ? f(x, y) : f)
/** A bar from one spot to another, so wide at either end, with its upper edge lit. */
function bar(p: Pixels, a: At, b: At, wa: number, wb: number, c: RGB, other = lit(c, 0.68)) {
  const d = Math.hypot(b[0] - a[0], b[1] - a[1]), nx = -(b[1] - a[1]) / d, ny = (b[0] - a[0]) / d, s = nx + ny * 1.4 < 0 ? 1 : -1
  p.poly([[a[0] + nx * wa * s, a[1] + ny * wa * s], [b[0] + nx * wb * s, b[1] + ny * wb * s], b, a], lit(c, 1.25))
  p.poly([a, b, [b[0] - nx * wb * s, b[1] - ny * wb * s], [a[0] - nx * wa * s, a[1] - ny * wa * s]], other)
}
/** A cut stone: every facet from the middle is lit by the way it faces. */
function gem(p: Pixels, pts: At[], c: RGB) {
  const cx = pts.reduce((n, q) => n + q[0], 0) / pts.length, cy = pts.reduce((n, q) => n + q[1], 0) / pts.length
  pts.forEach((a, i) => { const b = pts[(i + 1) % pts.length], mx = (a[0] + b[0]) / 2 - cx, my = (a[1] + b[1]) / 2 - cy, l = (-mx * 0.6 - my) / (Math.hypot(mx, my) || 1); p.poly([a, b, [cx, cy]], lit(c, 1 + l * (l > 0 ? 0.55 : 0.45))) })
  const table = pts.map(([x, y]): At => [cx + (x - cx) * 0.45, cy + (y - cy) * 0.45])
  p.poly(table, lit(c, 1.12))
  p.set(cx - 1.5, cy - 1.5, lit(c, 1.9))
}
const chain = (p: Pixels, c = STEEL) => { for (let i = 0; i <= 26; i++) { const a = Math.PI * (1 + i / 26), x = 15 + Math.cos(a) * 9, y = 11 + Math.sin(a) * 9; p.set(x, y, lit(c, i % 2 ? 1.3 : 0.75)) } }

/** A sword from its pommel at the lower left to its point: the blade of two colors, one to an edge. */
function sword(p: Pixels, one: RGB, two: RGB, hilt: RGB, stone: RGB, wide = 2.4, tip: At = [26, 3]) {
  bar(p, [8, 21], tip, wide, wide * 0.72, one, two)
  p.poly([[tip[0] - 2.4, tip[1] + 0.4], [tip[0] + 2, tip[1] - 2], [tip[0] - 0.4, tip[1] + 2.4]], lit(one, 1.3))
  bar(p, [8, 21], [3.5, 25.5], 1.1, 1.1, lit(hilt, 0.7))
  bar(p, [4.5, 16.5], [12.5, 24.5], 1.3, 1.3, hilt)
  orb(p, 3.5, 25.8, 2, stone); orb(p, 8.4, 20.8, 1.8, stone)
}
/** One of the talismans: the stone, and the claws and setting it hangs in. */
const talisman = (stone: RGB, set: RGB, claws: RGB, shape: Draw): Draw => p => { chain(p, set); p.poly([[8, 12], [22, 12], [25, 19], [15, 28], [5, 19]], down(11, 28, lit(set, 1.2), lit(set, 0.6))); for (const s of [-1, 1]) { p.poly([[15 + s * 9, 11], [15 + s * 12, 20], [15 + s * 7, 22]], claws); p.poly([[15 + s * 5, 23], [15 + s * 3, 29], [15 + s * 1, 24]], claws) } shape(p); p.set(12, 15, lit(stone, 1.9)) }
/** One of the moxen in its setting, on a chain. */
const mox = (stone: RGB, set: RGB, pts: At[]): Draw => p => { chain(p, set); const cx = 15, cy = 17; p.poly(pts.map(([x, y]): At => [cx + (x - cx) * 1.34, cy + (y - cy) * 1.34]), down(7, 28, lit(set, 1.3), lit(set, 0.6))); gem(p, pts, stone) }
const round8 = (rx: number, ry: number): At[] => Array.from({ length: 10 }, (_, i) => [15 + Math.cos(i / 10 * Math.PI * 2 + 0.3) * rx, 17 + Math.sin(i / 10 * Math.PI * 2 + 0.3) * ry])
/** A flower in rows of petals, the hindmost first: each is broad in the middle and comes to a point, light on one side. */
function lotus(p: Pixels, petal: RGB, heart: RGB, edge = lit(petal, 1.45)) {
  p.ellipse(15, 26, 12, 2.6, lit(petal, 0.4))
  for (const [spread, n, long, wide, shade] of [[1.32, 6, 15, 3.6, 0.72], [1.05, 5, 17, 4.2, 0.95], [0.62, 3, 15, 4.4, 1.15]]) for (let i = 0; i < n; i++) {
    const a = (i / (n - 1) * 2 - 1) * spread, s = Math.sin(a), c = Math.cos(a), at = (t: number, w: number): At => [15 + s * long * t + c * w, 25 - c * long * t * 1.25 + s * w]
    p.poly([at(0, 0), at(0.3, -wide * 0.8), at(0.6, -wide), at(1, 0)], lit(petal, shade * 1.25)); p.poly([at(0, 0), at(0.3, wide * 0.8), at(0.6, wide), at(1, 0)], lit(petal, shade * 0.8))
    const [x, y] = at(0.98, 0); p.set(x, y, edge); p.set(x, y + 1, edge)
  }
  orb(p, 15, 23, 2.8, heart)
}
/** A shield with a rim. */
const shield = (pts: At[], rim: RGB, face: Fill, in_ = 0.8): Draw => p => { p.poly(pts, down(3, 28, lit(rim, 1.3), lit(rim, 0.6))); p.poly(pts.map(([x, y]): At => [15 + (x - 15) * in_, 15 + (y - 15) * in_]), face) }
/** Something that hangs from a pair of shoulders, with a hood. */
const cloak = (c: RGB, lining: RGB, trim: RGB): Draw => p => {
  p.poly([[10, 9], [20, 9], [27, 28], [22, 26], [18, 29], [13, 27], [8, 29], [3, 27]], (x, y) => lit(c, [1.15, 0.72, 1, 0.85, 1.25, 0.7][Math.floor((x - 15) / (y / 9) + 15) % 6]))
  p.poly([[12, 14], [18, 14], [20, 28], [15, 26], [11, 28]], lit(lining, 0.7)); orb(p, 15, 8, 6.6, c); p.ellipse(15, 9.5, 3.8, 4.6, lit(lining, 0.42)); p.line(10, 14, 20, 14, trim, 1); orb(p, 15, 14.6, 1.6, trim)
}
const boot = (p: Pixels, x: number, y: number, c: RGB, sole: RGB, cuff: RGB) => { p.poly([[x, y], [x + 7, y], [x + 7, y + 9], [x + 13, y + 11], [x + 14, y + 15], [x, y + 15]], down(y, y + 15, lit(c, 1.25), lit(c, 0.75))); p.rect(x - 1, y + 15, 16, 2, sole); p.rect(x - 1, y - 1, 9, 3, cuff); p.line(x + 1, y + 7, x + 7, y + 7, lit(c, 0.55)) }

const DRAWN: Record<string, Draw> = {
  'ivory-cup': p => { p.poly([[5, 5], [25, 5], [22, 16], [17, 19], [13, 19], [8, 16]], sheen(5, 25, BONE)); p.ellipse(15, 5.5, 10, 2.8, lit(BONE, 0.62)); p.ellipse(15, 6, 8, 1.7, GOLD); p.rect(13, 19, 4, 6, sheen(13, 17, BONE)); p.ellipse(15, 26, 7, 2.4, sheen(8, 22, BONE)); p.line(7, 11, 23, 11, GOLD); orb(p, 15, 12, 1.8, GOLD) },
  'crystal-rod': p => { bar(p, [4, 27], [19, 12], 1.6, 1.6, hex('#b8372f')); for (const [x, y] of [[8, 23], [13, 18]]) orb(p, x, y, 2.2, GOLD); gem(p, [[17, 9], [21, 2], [27, 5], [25, 12], [19, 14]], hex('#f08a35')); gem(p, [[14, 9], [15, 4], [19, 8], [17, 12]], hex('#ffb45a')); gem(p, [[20, 14], [25, 13], [26, 17], [22, 17]], hex('#e0662a')) },
  'throne-of-bone': p => { const c = hex('#c3cdd6'); p.poly([[8, 3], [22, 3], [23, 17], [7, 17]], sheen(7, 23, c)); p.poly([[10, 6], [20, 6], [20, 16], [10, 16]], hex('#6d3a58')); for (const x of [7, 21]) { bar(p, [x + 1, 17], [x + 1, 28], 1.4, 1.4, c); orb(p, x + 1, 3, 2.4, c) } p.poly([[5, 17], [25, 17], [26, 21], [4, 21]], lit(c, 1.2)); orb(p, 15, 4, 3.4, c); p.rect(13, 3, 2, 2, INK); p.rect(16, 3, 2, 2, INK); for (const x of [4, 25]) bar(p, [x, 14], [x, 28], 1.2, 1.2, lit(c, 0.9)) },
  'iron-star': p => { const c = hex('#9299a8'); for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4, r = i % 2 ? 10 : 14, at = (t: number, far: number): At => [15 + Math.cos(a + t) * far, 15 + Math.sin(a + t) * far]; p.poly([[15, 15], at(-0.39, 5.6), at(0, r)], lit(c, i < 4 ? 0.72 : 1.35)); p.poly([[15, 15], at(0, r), at(0.39, 5.6)], lit(c, i < 4 ? 0.5 : 0.98)) } orb(p, 15, 15, 2.6, hex('#d8dde6')) },
  'wooden-sphere': p => { for (const [x, y] of [[4, 28], [11, 29], [19, 29], [26, 28]]) bar(p, [15, 21], [x, y], 2.2, 0.8, lit(WOOD, 0.75)); orb(p, 15, 13, 10.5, hex('#a9743f')); for (const [x, y, r] of [[11, 10, 4], [19, 14, 4.4], [12, 18, 3]]) { ring(p, x, y, r, 1, lit(WOOD, 0.62)); ring(p, x, y, r - 2, 1, lit(WOOD, 0.7)) } p.set(10, 6, WHITE) },
  'travelers-amulet': p => { chain(p); p.poly([[15, 10], [20, 16], [15, 29], [10, 16]], sheen(10, 20, STEEL)); p.poly([[5, 14], [25, 14], [15, 18]], lit(STEEL, 1.2)); orb(p, 15, 16, 2.6, hex('#5b8fd8')) },
  'bone-saw': p => { const c = hex('#8c2f38'); p.poly([[9, 17], [24, 2], [28, 7], [14, 22]], (x, y) => lit(c, x + y > 27 ? 0.8 : 1.2)); for (let i = 0; i < 6; i++) p.poly([[14.5 + i * 2.4, 21.5 - i * 2.5], [17 + i * 2.4, 19 - i * 2.5], [18 + i * 2.4, 22.5 - i * 2.5]], BONE); bar(p, [4, 27], [11, 20], 2.2, 2, BONE); orb(p, 4, 27, 2.8, BONE); p.line(14, 15, 22, 7, lit(c, 1.5)) },
  'cathars-shield': p => { shield([[4, 4], [15, 2], [26, 4], [25, 17], [15, 29], [5, 17]], STEEL, down(4, 26, lit(WOOD, 1.15), lit(WOOD, 0.75)))(p); p.poly([[9, 11], [15, 8], [21, 9], [18, 13], [20, 20], [16, 17], [13, 22], [12, 15]], GOLD); p.poly([[10, 14], [7, 9], [14, 10]], lit(GOLD, 1.4)); p.set(19, 10, INK) },
  'wayfarers-bauble': p => { for (let i = 0; i < 9; i++) { const a = i * Math.PI * 2 / 9; p.poly([[15 + Math.cos(a - 0.3) * 7, 15 + Math.sin(a - 0.3) * 7], [15 + Math.cos(a) * 14, 15 + Math.sin(a) * 14], [15 + Math.cos(a + 0.3) * 7, 15 + Math.sin(a + 0.3) * 7]], lit(hex('#a34a30'), i > 4 ? 1.3 : 0.75)) } orb(p, 15, 15, 8.6, hex('#8a3a2a')); orb(p, 15, 15, 4.8, hex('#74e08a')) },
  'short-sword': p => sword(p, STEEL, lit(STEEL, 0.62), GOLD, hex('#b8372f'), 2.6, [22, 7]),
  'blazing-torch': p => { bar(p, [6, 28], [15, 16], 1.5, 2.2, WOOD); bar(p, [13, 18.6], [16.4, 14], 2.8, 3, DARK); p.poly([[11, 13], [10, 7], [14, 9], [15, 1], [20, 6], [24, 4], [23, 13], [18, 17]], hex('#e8622c')); p.poly([[13, 13], [14, 8], [17, 10], [18, 5], [21, 9], [20, 14], [17, 16]], hex('#ffb13c')); p.poly([[15, 13], [17, 9], [19, 13], [17, 15]], hex('#fff0a8')) },
  'swiftfoot-boots': p => { for (const [x, y] of [[2, 12], [12, 15], [6, 4], [1, 20]]) p.poly([[x + 6, y + 9], [x, y], [x + 9, y + 3]], hex('#f08a35')); boot(p, 5, 3, LEATHER, DARK, GOLD); boot(p, 13, 11, lit(LEATHER, 1.15), DARK, GOLD); for (const [x, y] of [[4, 18], [12, 25]]) p.poly([[x + 7, y + 3], [x - 3, y - 2], [x + 2, y + 5]], hex('#ffcf5a')) },
  'trailblazers-boots': p => { boot(p, 3, 3, hex('#7c5334'), hex('#3fa065'), BONE); boot(p, 13, 10, hex('#8f6240'), hex('#4fc37d'), BONE); p.line(14, 15, 20, 18, BONE); p.line(14, 18, 20, 15, BONE); orb(p, 17, 11, 1.6, hex('#4fc37d')) },
  'whispersilk-cloak': cloak(hex('#a79ad6'), hex('#5a4a8a'), WHITE),
  'flying-carpet': p => { p.poly([[2, 13], [19, 5], [28, 13], [11, 23]], (x, y) => { const u = Math.floor((x + y * 1.7) / 3), v = Math.floor((x - y * 1.9) / 3); return (u + v) % 3 === 0 ? hex('#2f9a98') : (u * v) % 4 === 0 ? GOLD : hex('#b8342f') }); p.line(2, 13, 11, 23, GOLD, 2); p.line(19, 5, 28, 13, GOLD, 2); for (const [x, y] of [[2, 14], [5, 17], [8, 20], [11, 23]]) p.line(x, y, x - 1, y + 4, BONE); p.ellipse(15, 28, 9, 1.4, lit(INK, 1.4)) },
  'bonesplitter': p => { bar(p, [6, 28], [20, 6], 1.5, 1.4, lit(BONE, 0.85)); for (const [x, y] of [[8, 25], [10, 21.5]]) bar(p, [x - 1.6, y - 1], [x + 1.6, y + 1], 1, 1, hex('#a8452c')); p.poly([[14, 8], [19, 2], [27, 3], [29, 12], [24, 18], [19, 13]], (x, y) => lit(hex('#e59a4a'), x > 25 || y > 14 ? 1.5 : x + y < 24 ? 0.8 : 1)); orb(p, 18.5, 8.5, 2.4, BONE) },
  'ornithopter': p => { p.poly([[15, 12], [2, 2], [1, 9], [5, 11], [4, 15], [14, 17]], (x, y) => (x + y) % 5 === 0 ? lit(WOOD, 1.1) : lit(BONE, 1.1)); p.poly([[15, 12], [28, 2], [29, 9], [25, 11], [26, 15], [16, 17]], (x, y) => (x - y + 40) % 5 === 0 ? lit(WOOD, 0.9) : lit(BONE, 0.85)); p.poly([[12, 9], [18, 9], [19, 20], [15, 27], [11, 20]], sheen(11, 19, BRONZE)); orb(p, 15, 9, 3.2, BRONZE); p.poly([[15, 22], [10, 28], [20, 28]], lit(WOOD, 1.2)); p.set(14, 8, hex('#8ee6ff')); p.set(16, 8, hex('#8ee6ff')) },
  'howling-mine': p => { const c = hex('#8a8078'); orb(p, 15, 15, 13.4, c); p.ellipse(15, 18, 9.6, 8, INK); p.ellipse(15, 19.5, 6, 4.6, hex('#5a2436')); for (let i = 0; i < 5; i++) { p.poly([[6.5 + i * 3.4, 11.5 + Math.abs(2 - i)], [10 + i * 3.4, 11.5 + Math.abs(2 - i)], [8.2 + i * 3.4, 17]], BONE); p.poly([[7.5 + i * 3, 25.5 - Math.abs(2 - i)], [10.5 + i * 3, 25.5 - Math.abs(2 - i)], [9 + i * 3, 20.6]], lit(BONE, 0.8)) } for (const x of [9, 21]) { p.ellipse(x, 7.4, 2.8, 2, INK); p.rect(x - 1, 7, 2, 1, hex('#ffcf5a')) } },
  'leonin-scimitar': p => { p.poly([[8, 20], [13, 10], [22, 3], [29, 2], [26, 9], [20, 16], [11, 23]], (x, y) => lit(STEEL, x + y > 31 ? 0.72 : x + y < 28 ? 1.4 : 1.05)); p.poly([[23, 3], [29, 2], [27, 7]], hex('#ffe98a')); bar(p, [8, 21], [3, 27], 1.3, 1.3, LEATHER); bar(p, [5, 17], [12, 24], 1.2, 1.2, GOLD); orb(p, 3, 27, 2.1, GOLD) },
  'elixir-of-immortality': p => { orb(p, 15, 19, 9.6, hex('#e88a2e')); p.ellipse(15, 14, 7, 2, hex('#ffd07a')); p.rect(12, 5, 6, 6, sheen(12, 18, hex('#bfe0e6'))); p.rect(11, 9, 8, 2, hex('#dff2f4')); p.rect(12, 1, 6, 5, lit(WOOD, 1.2)); for (const [x, y] of [[12, 21], [17, 18], [19, 23], [14, 25]]) p.set(x, y, hex('#fff0a8')); p.line(9, 15, 8, 21, WHITE) },
  'sunglasses-of-urza': p => { p.line(3, 9, 1, 4, BRONZE, 2); p.line(26, 9, 28, 4, BRONZE, 2); for (const x of [8.5, 21.5]) { orb(p, x, 16, 7.2, BRONZE); orb(p, x, 16, 5.6, hex('#c0302f')); p.line(x - 3, 15, x - 1, 13, hex('#ffb0a0')) } p.rect(13, 13, 4, 2, lit(BRONZE, 1.3)) },
  'magnifying-glass': p => { bar(p, [27, 28], [19, 19], 2, 1.6, WOOD); orb(p, 12, 12, 10.6, BRONZE); orb(p, 12, 12, 8.4, hex('#a8dce8')); p.line(7, 11, 11, 6, WHITE, 2); p.ellipse(15, 15, 2.6, 2, hex('#7fb7cc')) },
  'explorers-scope': p => { bar(p, [4, 24], [12, 17], 2.4, 2.4, BRONZE); bar(p, [11, 18], [19, 11], 3.4, 3.4, GOLD); bar(p, [18, 12], [25, 6], 4.4, 4.6, BRONZE); p.ellipse(25.5, 5.6, 3, 4, hex('#8ee6ff')); for (let i = 0; i < 14; i++) p.set(7 + i * 1.2, 23 + Math.sin(i / 13 * Math.PI) * 4 - i * 0.6, lit(STEEL, i % 2 ? 1.3 : 0.7)) },
  'amulet-of-kroog': p => { chain(p); orb(p, 15, 18, 10, STEEL); ring(p, 15, 18, 8, 1, lit(STEEL, 0.55)); for (let i = 0; i < 8; i++) p.set(15 + Math.cos(i * 0.785) * 5.6, 18 + Math.sin(i * 0.785) * 5.6, lit(STEEL, 0.5)); orb(p, 15, 18, 3.6, hex('#d8343f')) },
  'golden-urn': p => { p.poly([[10, 6], [20, 6], [25, 13], [22, 22], [18, 27], [12, 27], [8, 22], [5, 13]], sheen(5, 25, GOLD)); p.rect(9, 3, 12, 3, lit(GOLD, 1.3)); p.ellipse(15, 3.4, 5, 1.4, INK); p.rect(10, 27, 10, 2, lit(GOLD, 0.7)); p.line(6, 13, 24, 13, lit(GOLD, 0.55)); p.line(7, 19, 23, 19, lit(GOLD, 0.55)); for (let x = 7; x < 24; x += 3) p.set(x, 16, hex('#a8452c')); for (const x of [3, 25]) ring(p, x + 1, 12, 3.4, 1.2, GOLD) },
  'mirror-shield': p => { orb(p, 15, 15, 13.6, hex('#6b7a3c')); for (let i = 0; i < 8; i++) orb(p, 15 + Math.cos(i * 0.785 + 0.4) * 11.6, 15 + Math.sin(i * 0.785 + 0.4) * 11.6, 1.6, GOLD); p.ellipse(15, 15, 9.4, 9.4, (x, y) => ((x + y) % 11 < 3 ? WHITE : (x + y) % 11 < 5 ? hex('#cfe2ee') : hex('#9db8cc'))); p.ellipse(15, 15, 3, 4, hex('#8399ad')); p.set(14, 14, INK); p.set(16, 14, INK) },
  'haunted-cloak': cloak(hex('#5f8f6b'), hex('#1f3a33'), hex('#a8ffc0')),
  'thieves-tools': p => { ring(p, 7, 7, 5, 1.4, BRONZE); for (const [x, y, k] of [[13, 27, 0], [20, 25, 1], [26, 19, 2]]) { bar(p, [8.5, 9.5], [x, y], 1, 1, lit(STEEL, 0.9 + k * 0.12)); if (k === 0) p.rect(x, y - 2, 4, 2, STEEL); else if (k === 1) { p.rect(x, y - 1, 3, 2, STEEL); p.rect(x - 1, y - 5, 3, 1, STEEL) } else orb(p, x, y, 1.9, STEEL) } },
  'bag-of-holding': p => { p.poly([[8, 9], [22, 9], [27, 20], [24, 28], [6, 28], [3, 20]], down(9, 28, lit(LEATHER, 1.2), lit(LEATHER, 0.62))); p.poly([[9, 3], [13, 6], [17, 3], [21, 4], [20, 9], [10, 9]], lit(LEATHER, 1.35)); p.rect(8, 8, 14, 2, GOLD); p.ellipse(15, 18, 6, 4.4, INK); for (let i = 0; i < 4; i++) { p.poly([[9.6 + i * 2.8, 14.6], [12.2 + i * 2.8, 14.6], [10.9 + i * 2.8, 18]], WHITE); p.poly([[10 + i * 2.6, 21.8], [12.4 + i * 2.6, 21.8], [11.2 + i * 2.6, 19]], lit(BONE, 0.85)) } p.set(10, 12, GOLD); p.set(20, 12, GOLD) },
  'mask-of-avacyn': p => { p.poly([[5, 6], [15, 3], [25, 6], [24, 18], [15, 28], [6, 18]], sheen(5, 25, hex('#b9b6c4'))); for (const s of [-1, 1]) { p.poly([[15 + s * 2.4, 13], [15 + s * 8, 10.6], [15 + s * 7, 14.6]], INK); p.poly([[15 + s * 6, 5], [15 + s * 13, 1], [15 + s * 10, 9]], lit(BONE, s < 0 ? 1.15 : 0.8)) } p.line(15, 6, 15, 20, lit(STEEL, 0.55)); p.line(12, 22, 18, 22, INK); p.poly([[15, 4], [17, 7], [15, 10], [13, 7]], GOLD) },
  'kite-shield': shield([[6, 3], [15, 1], [24, 3], [25, 12], [15, 29], [5, 12]], hex('#c9a878'), (x, y) => ((x < 15) === (y < 13) ? hex('#3f6fb5') : hex('#e6d3a8'))),
  'nacre-talisman': talisman(hex('#f2ecf4'), hex('#b9a06a'), BONE, p => orb(p, 15, 18, 6.4, hex('#f0e6f2'))),
  'lapis-lazuli-talisman': talisman(hex('#2f5fd0'), GOLD, lit(GOLD, 0.8), p => gem(p, [[15, 10], [21, 17], [15, 26], [9, 17]], hex('#2f62d8'))),
  'onyx-talisman': talisman(hex('#3a3444'), BONE, BONE, p => p.ellipse(15, 18, 6, 7.4, round(15, 18, 7, hex('#453d52')))),
  'hematite-talisman': talisman(hex('#8a4444'), hex('#7c8092'), STEEL, p => { orb(p, 15, 18, 6.6, hex('#a83a38')); ring(p, 15, 18, 4, 1, hex('#6a2028')) }),
  'malachite-talisman': talisman(hex('#3fa065'), BONE, lit(BONE, 0.8), p => { orb(p, 12, 16, 4, hex('#3aa86a')); orb(p, 18.6, 18, 4.2, hex('#2f8f58')); orb(p, 14, 22, 3.4, hex('#58c786')) }),
  'wooden-stake': p => { p.poly([[4, 23], [22, 6], [27, 2], [25, 8], [8, 28]], (x, y) => ((x * 3 + y * 5) % 11 === 0 ? lit(WOOD, 0.6) : lit(hex('#d8c39c'), x + y > 30 ? 0.75 : 1.1))); p.poly([[22, 6], [28, 1], [25, 8]], lit(WOOD, 1.4)); bar(p, [6, 22], [11, 27], 1.4, 1.4, hex('#8c2f38')) },
  'wolfhunters-quiver': p => { for (const [x, c] of [[12, '#d8573f'], [17, '#e6d3a8'], [22, '#7fb7cc']] as const) { bar(p, [x - 3, 12], [x + 1, 4], 0.7, 0.7, WOOD); p.poly([[x - 1, 6], [x + 1, 0], [x + 5, 2], [x + 2, 8]], hex(c)) } p.poly([[7, 9], [23, 12], [17, 29], [7, 27]], down(9, 29, lit(DARK, 1.15), lit(DARK, 0.6))); bar(p, [7, 10], [23, 13], 1.4, 1.4, LEATHER); bar(p, [7, 22], [19, 24], 1.1, 1.1, LEATHER); orb(p, 13, 17, 2.4, STEEL) },
  'heavy-arbalest': p => { const c = hex('#8c2f38'); bar(p, [6, 27], [22, 9], 2.2, 1.8, c); p.poly([[10, 3], [19, 6], [25, 12], [28, 21], [25, 20], [21, 13], [16, 9], [9, 6]], sheen(9, 28, DARK)); p.line(10, 4, 20, 14, BONE); p.line(27, 20, 16, 13, BONE); bar(p, [14, 18], [27, 3], 0.9, 0.7, STEEL); p.poly([[24, 4], [29, 1], [27, 7]], lit(STEEL, 1.4)); orb(p, 11, 22, 2, GOLD) },
  'viridian-claw': p => { for (let i = 0; i < 4; i++) p.poly([[9 + i * 4, 17], [12 + i * 4.4, 3 + Math.abs(1.5 - i) * 2], [18 + i * 3.4, 1 + i * 2], [15.5 + i * 3.4, 8 + i], [13 + i * 3.4, 18]], (x, y) => lit(DARK, (x + y) % 6 < 2 ? 1.5 : 0.85)); p.poly([[7, 15], [24, 16], [22, 23], [9, 23]], hex('#3f8f62')); p.poly([[9, 23], [21, 23], [19, 29], [11, 29]], lit(LEATHER, 0.8)); for (const x of [10, 14, 18, 22]) orb(p, x, 18, 1.4, hex('#8ff0b0')) },
  'ivory-tower': p => { const c = hex('#f0e9d6'); p.poly([[9, 8], [21, 8], [23, 28], [7, 28]], sheen(8, 22, c)); p.rect(7, 5, 16, 4, sheen(7, 23, c)); for (const x of [7, 12, 17, 21]) p.rect(x, 2, 2, 3, c); p.rect(13, 21, 4, 7, hex('#5a4a5a')); for (const [x, y] of [[11, 12], [17, 14], [12, 17]]) p.rect(x, y, 2, 3, hex('#4a6a9a')); p.line(8, 11, 22, 11, lit(c, 0.7)); p.ellipse(15, 28, 11, 1.6, hex('#6a8a5a')) },
  'angels-feather': p => { p.poly([[4, 28], [6, 18], [14, 7], [26, 1], [27, 9], [20, 19], [9, 25]], (x, y) => lit(hex('#f2c878'), (x - y + 40) % 4 === 0 ? 0.75 : x + y > 32 ? 0.92 : 1.3)); p.line(3, 28, 25, 3, WHITE); p.poly([[24, 9], [27, 9], [20, 13]], WHITE) },
  'krakens-eye': p => { orb(p, 15, 15, 13.4, hex('#3a6a86')); for (let i = 0; i < 10; i++) orb(p, 15 + Math.cos(i * 0.63) * 11.6, 15 + Math.sin(i * 0.63) * 11.6, 1.5, hex('#6aa8b8')); orb(p, 15, 15, 8.8, hex('#f0c83c')); p.ellipse(15, 15, 6, 2.6, INK); p.rect(11, 13, 2, 1, WHITE) },
  'demons-horn': p => { p.poly([[5, 27], [3, 19], [8, 10], [18, 4], [28, 2], [20, 9], [15, 16], [14, 26]], (x, y) => lit(hex('#4e3a4a'), (x * 2 + y) % 7 < 2 ? 0.7 : x < 9 ? 1.5 : 1.05)); p.poly([[3, 20], [15, 18], [14, 23], [4, 25]], hex('#3f8fc0')); orb(p, 9, 22, 1.8, hex('#a8e8ff')) },
  'dragons-claw': p => { orb(p, 13, 18, 11, hex('#c8562c')); for (let y = 10; y < 28; y += 4) for (let x = 4 + (y % 8 ? 2 : 0); x < 24; x += 4) if (Math.hypot(x - 13, y - 18) < 9) p.line(x, y, x + 2, y + 1, lit(hex('#c8562c'), 0.55)); p.poly([[9, 21], [10, 11], [18, 4], [29, 2], [22, 9], [18, 17], [16, 24]], sheen(9, 26, BONE)); orb(p, 13, 22, 3, GOLD) },
  'wurms-tooth': p => { p.poly([[6, 4], [21, 3], [23, 12], [18, 22], [10, 29], [11, 19], [6, 12]], (x, y) => lit(hex('#b8d89a'), x > 18 ? 0.72 : x < 10 ? 1.4 : y > 20 ? 1.1 : 1)); p.poly([[4, 2], [23, 1], [23, 7], [5, 8]], hex('#4f8f3f')); orb(p, 9, 5, 1.8, hex('#e8c33c')); orb(p, 18, 4.6, 1.8, hex('#e8c33c')) },
  'jesters-cap': p => { const a = hex('#3f6fd0'), b = hex('#f0ead8'); p.poly([[7, 21], [8, 13], [5, 10], [3, 12], [3, 19], [0, 18], [1, 8], [6, 4], [12, 8], [15, 21]], lit(a, 1.15)); p.poly([[23, 21], [22, 13], [25, 10], [27, 12], [27, 19], [30, 18], [29, 8], [24, 4], [18, 8], [15, 21]], lit(a, 0.78)); p.poly([[10, 21], [11, 10], [15, 3], [19, 10], [20, 21]], sheen(9, 21, b)); p.poly([[5, 20], [25, 20], [24, 26], [15, 28], [6, 26]], x => (x % 6 < 3 ? GOLD : lit(GOLD, 0.7))); for (const [x, y] of [[2.4, 20], [27.6, 20], [15, 2.6]]) { orb(p, x, y, 2.5, GOLD); p.set(x, y + 1, INK) } },
  'gauntlets-of-chaos': p => { for (const [x, y, k] of [[2, 2, 1.1], [14, 8, 0.95]]) { p.poly([[x + 2, y + 12], [x + 11, y + 12], [x + 13, y + 21], [x, y + 21]], sheen(x, x + 13, lit(STEEL, k))); p.rect(x, y + 12, 13, 2, hex('#c0302f')); p.rect(x + 1, y + 5, 11, 8, sheen(x, x + 12, lit(STEEL, k))); for (let i = 0; i < 4; i++) p.rect(x + 1 + i * 3, y + (i % 3 ? 0 : 1), 2, 6, lit(STEEL, k * (i % 2 ? 0.85 : 1.2))) } },
  'crystal-ball': p => { p.poly([[7, 23], [23, 23], [26, 29], [4, 29]], hex('#a8322f')); p.rect(8, 21, 14, 3, GOLD); orb(p, 15, 12.5, 10.8, hex('#4fb98a')); p.ellipse(16, 14, 4.6, 3, hex('#b8ffd8')); p.ellipse(16, 14, 2, 2, hex('#2f7a5a')); p.line(8, 9, 11, 5, WHITE, 2) },
  'lightning-greaves': p => { for (const x of [3, 15]) { p.poly([[x + 1, 3], [x + 11, 3], [x + 10, 18], [x + 8, 24], [x + 3, 24], [x + 1, 16]], sheen(x, x + 11, BRONZE)); p.poly([[x + 1, 23], [x + 9, 23], [x + 12, 28], [x, 28]], lit(BRONZE, 0.75)); orb(p, x + 6, 6, 3, GOLD); p.poly([[x + 8, 9], [x + 3, 16], [x + 6, 16], [x + 4, 22], [x + 10, 14], [x + 7, 14]], hex('#d8f6ff')) } },
  'aladdins-lamp': p => { p.poly([[2, 14], [9, 16], [20, 15], [22, 20], [17, 25], [9, 25], [5, 20]], down(13, 25, lit(GOLD, 1.35), lit(GOLD, 0.65))); ring(p, 23, 17, 4.6, 1.5, GOLD); p.ellipse(14, 15, 6, 2, lit(GOLD, 1.5)); orb(p, 14, 12, 2, GOLD); p.poly([[9, 25], [18, 25], [21, 28], [6, 28]], lit(GOLD, 0.8)); for (const [x, y, r] of [[3, 11, 1.8], [5, 7, 2.4], [9, 4, 2.6], [15, 3, 2]]) orb(p, x, y, r, hex('#b9a6e8')) },
  'icy-manipulator': p => { for (const [x, y] of [[4, 26], [26, 26], [15, 29]]) bar(p, [15, 17], [x, y], 1.8, 1.2, DARK); orb(p, 15, 12, 10.6, hex('#5fa8e8')); for (const [a, b] of [[7, 9], [20, 6], [18, 17]]) { p.line(a - 2, b, a + 2, b, WHITE); p.line(a, b - 2, a, b + 2, WHITE) } ring(p, 15, 12, 10.6, 1.4, sheen(4, 26, STEEL), 0.4) },
  'zuran-orb': p => { p.poly([[8, 24], [22, 24], [20, 29], [10, 29]], hex('#7a4a3a')); bar(p, [15, 24], [13, 15], 1.6, 1, WOOD); for (const [x, y, r] of [[8, 17, 4], [20, 18, 4], [15, 20, 3.6]]) orb(p, x, y, r, hex('#4f8f4f')); orb(p, 15, 9, 7.8, hex('#3f7fe0')); p.ellipse(15, 11, 4, 2, hex('#9fd0ff')) },
  'skullclamp': p => { orb(p, 15, 18, 8.4, BONE); p.poly([[11, 22], [19, 22], [18, 29], [12, 29]], lit(BONE, 0.85)); for (const x of [11.6, 18.4]) p.ellipse(x, 18.4, 2.2, 2.4, INK); for (const x of [13, 15, 17]) p.line(x, 26, x, 28, INK); p.poly([[3, 20], [4, 8], [10, 2], [20, 2], [26, 8], [27, 20], [23, 20], [22, 11], [18, 7], [12, 7], [8, 11], [7, 20]], sheen(3, 27, hex('#8a6fb0'))); bar(p, [15, 0], [15, 11], 1.4, 1, STEEL); orb(p, 5, 20, 2, STEEL); orb(p, 25, 20, 2, STEEL) },
  'basilisk-collar': p => { ring(p, 15, 16, 11, 3.4, sheen(4, 26, hex('#5f7a3c')), 0.8); for (let i = 0; i < 11; i++) { const a = i * Math.PI * 2 / 11 + 0.2, x = 15 + Math.cos(a) * 10, y = 16 + Math.sin(a) * 8; p.poly([[x - 1.8, y], [15 + Math.cos(a) * 14.6, 16 + Math.sin(a) * 13], [x + 1.8, y]], lit(BONE, 1.1)) } orb(p, 15, 24.4, 2.8, hex('#e8c33c')); p.line(15, 23, 15, 26, INK) },
  'jandors-saddlebags': p => { p.poly([[7, 8], [15, 4], [23, 8], [23, 12], [15, 8], [7, 12]], hex('#a8322f')); for (const x of [2, 17]) { p.rect(x, 11, 11, 15, sheen(x, x + 11, LEATHER)); p.poly([[x, 10], [x + 11, 10], [x + 11, 16], [x + 5.5, 20], [x, 16]], lit(LEATHER, 1.25)); orb(p, x + 5.5, 18, 1.8, GOLD); p.rect(x, 26, 11, 2, lit(LEATHER, 0.6)) } },
  'trading-post': p => { bar(p, [15, 29], [15, 3], 1.8, 1.8, WOOD); p.poly([[3, 6], [25, 6], [28, 9.5], [25, 13], [3, 13]], sheen(3, 28, lit(WOOD, 1.3))); p.poly([[27, 15], [7, 15], [4, 18.5], [7, 22], [27, 22]], sheen(4, 27, lit(WOOD, 1.1))); for (const [x, y] of [[8, 9.5], [13, 9.5], [18, 9.5]]) orb(p, x, y, 1.9, GOLD); p.line(10, 18, 23, 18, INK); p.line(12, 20, 20, 20, INK) },
  'darksteel-plate': p => { const c = hex('#4a5068'); p.poly([[4, 5], [11, 3], [15, 7], [19, 3], [26, 5], [28, 12], [23, 14], [22, 27], [15, 29], [8, 27], [7, 14], [2, 12]], sheen(2, 28, c)); p.line(15, 8, 15, 28, lit(c, 0.5)); for (const s of [-1, 1]) { p.line(15 + s * 3, 11, 15 + s * 6, 17, hex('#8ee6ff')); p.line(15 + s * 6, 17, 15 + s * 3, 24, hex('#8ee6ff')) } p.ellipse(15, 5, 3, 2, INK) },
  'nim-deathmantle': p => { p.poly([[2, 10], [8, 4], [15, 8], [22, 4], [28, 10], [26, 20], [21, 16], [19, 28], [15, 24], [11, 28], [9, 16], [4, 20]], (x, y) => lit(hex('#8f8a4a'), (x + y * 2) % 7 < 2 ? 0.6 : x < 13 ? 1.2 : 0.85)); for (const [x, y] of [[8, 9], [22, 9], [15, 13]]) orb(p, x, y, 2.4, hex('#a8e05a')); for (const x of [5, 25]) p.poly([[x - 2, 9], [x, 1], [x + 2, 9]], lit(DARK, 1.2)) },
  'vulshok-morningstar': p => { bar(p, [4, 27], [16, 14], 1.6, 1.4, WOOD); for (let i = 0; i < 9; i++) { const a = i * Math.PI * 2 / 9; p.poly([[19 + Math.cos(a - 0.4) * 5, 10.5 + Math.sin(a - 0.4) * 5], [19 + Math.cos(a) * 10, 10.5 + Math.sin(a) * 10], [19 + Math.cos(a + 0.4) * 5, 10.5 + Math.sin(a + 0.4) * 5]], lit(STEEL, i > 4 ? 1.35 : 0.8)) } orb(p, 19, 10.5, 6.4, hex('#8f98ac')); bar(p, [6, 22.6], [9, 25.6], 1, 1, hex('#c8562c')) },
  'champions-helm': p => { p.poly([[5, 12], [9, 4], [15, 2], [21, 4], [25, 12], [24, 24], [18, 28], [12, 28], [6, 24]], sheen(5, 25, GOLD)); for (const s of [-1, 1]) p.poly([[15 + s * 1.6, 15], [15 + s * 8, 12], [15 + s * 7, 17]], INK); p.poly([[13.6, 15], [16.4, 15], [17, 21], [13, 21]], lit(GOLD, 1.4)); p.rect(12, 24, 6, 1, INK); p.poly([[13, 5], [15, 0], [17, 5], [16, 11], [14, 11]], hex('#d8343f')); for (let i = 0; i < 7; i++) p.set(7 + i * 2.6, 28 + (i % 2), lit(STEEL, 1.2)) },
  'senseis-divining-top': p => { p.poly([[3, 12], [27, 12], [22, 18], [16, 27], [14, 27], [8, 18]], sheen(3, 27, BRONZE)); p.ellipse(15, 12, 12, 3.6, lit(BRONZE, 1.3)); ring(p, 15, 12, 8.6, 1.2, hex('#5a3a22'), 0.3); bar(p, [15, 12], [15, 2], 1.5, 1.2, lit(WOOD, 1.2)); p.set(15, 28, STEEL); for (const [x, y] of [[8, 16], [15, 18], [21, 16]]) p.rect(x, y, 2, 2, hex('#7fe0c8')) },
  'sword-of-fire-and-ice': p => sword(p, hex('#f0662a'), hex('#5fb4f0'), GOLD, hex('#d8dde6')),
  'sword-of-light-and-shadow': p => sword(p, WHITE, hex('#5a3a7a'), STEEL, hex('#b08fe0')),
  'sword-of-feast-and-famine': p => sword(p, hex('#a8d04a'), hex('#33303c'), BRONZE, hex('#6fae3a')),
  'sword-of-war-and-peace': p => sword(p, hex('#d83a2c'), hex('#f6e4a8'), GOLD, WHITE),
  'sword-of-body-and-mind': p => sword(p, hex('#4fae5a'), hex('#3f7fe0'), hex('#8f7ab0'), hex('#8ee6ff')),
  'sol-ring': p => { for (let i = 0; i < 12; i++) { const a = i * Math.PI / 6; p.poly([[15 + Math.cos(a - 0.2) * 9, 16 + Math.sin(a - 0.2) * 9], [15 + Math.cos(a) * (i % 2 ? 12 : 14.6), 16 + Math.sin(a) * (i % 2 ? 12 : 14.6)], [15 + Math.cos(a + 0.2) * 9, 16 + Math.sin(a + 0.2) * 9]], hex(i % 2 ? '#f0862a' : '#ffc84a')) } ring(p, 15, 16, 10, 3.6, (x, y) => lit(hex('#ffd23c'), x + y < 27 ? 1.45 : x + y > 37 ? 0.7 : 1)); orb(p, 15, 7.6, 2.8, hex('#ff8a3c')) },
  'black-lotus': p => lotus(p, hex('#3a4478'), hex('#d8b8ff'), hex('#8fa0e8')),
  'mox-pearl': mox(hex('#f2eef6'), STEEL, [[15, 8], [19, 14], [20, 20], [15, 25], [10, 20], [11, 14]]),
  'mox-sapphire': mox(hex('#2f6fe8'), GOLD, [[15, 9], [22, 15], [15, 26], [8, 15]]),
  'mox-jet': mox(hex('#4a4258'), hex('#8a8fa4'), round8(5.6, 7.6)),
  'mox-ruby': mox(hex('#e02f3c'), GOLD, round8(7.4, 6)),
  'mox-emerald': mox(hex('#2fae5a'), BRONZE, [[9, 12], [21, 12], [21, 23], [9, 23]]),
  'urzas-armor': p => { const c = hex('#3f8f98'); p.poly([[3, 5], [10, 2], [15, 6], [20, 2], [27, 5], [29, 14], [23, 14], [23, 27], [15, 29], [7, 27], [7, 14], [1, 14]], sheen(1, 29, c)); for (const x of [5, 25]) orb(p, x, 8, 4.4, hex('#c87a48')); p.poly([[10, 11], [20, 11], [15, 24]], hex('#c87a48')); orb(p, 15, 14, 3, hex('#8ee6ff')); p.line(8, 25, 22, 25, GOLD) },
  'umezawas-jitte': p => { bar(p, [7, 23], [25, 4], 1.6, 0.9, STEEL); p.poly([[11, 16], [17, 11], [19, 13], [14, 18]], lit(STEEL, 0.8)); bar(p, [17.5, 12], [21, 13.6], 1, 0.8, STEEL); bar(p, [7, 23], [2, 28], 1.9, 1.9, hex('#a8322f')); for (const [x, y] of [[3.6, 26.4], [5.8, 24.2]]) p.line(x - 1, y - 1, x + 1, y + 1, GOLD); orb(p, 8, 22, 2.2, GOLD); p.line(2, 28, 8, 29, hex('#a8322f')) },
  'loxodon-warhammer': p => { bar(p, [5, 28], [18, 11], 1.7, 1.6, WOOD); p.poly([[9, 6], [17, 0], [28, 13], [21, 19]], (x, y) => lit(STEEL, x + y < 22 ? 1.35 : x + y > 34 ? 0.65 : 1)); p.line(12, 8, 21, 18, lit(STEEL, 0.5)); p.line(16, 3, 26, 14, WHITE); orb(p, 18, 10, 2.4, GOLD); bar(p, [6, 24], [9, 27], 1, 1, LEATHER) },
  'mirari': p => { p.poly([[13, 21], [17, 21], [20, 26], [24, 29], [6, 29], [10, 26]], sheen(6, 24, hex('#8f98ac'))); p.line(13, 27, 18, 22, INK); orb(p, 15, 12, 11, hex('#b8c4d8')); p.ellipse(15, 14, 7, 3, hex('#7c8fb8')); p.ellipse(15, 15.6, 5, 1.6, hex('#d8a878')); p.line(8, 9, 12, 4, WHITE, 2) },
  'smugglers-copter': p => { p.ellipse(15, 5, 13.6, 1.8, lit(STEEL, 1.1)); p.rect(14, 5, 2, 6, DARK); p.poly([[3, 14], [10, 10], [22, 10], [28, 16], [24, 23], [8, 23]], down(10, 23, lit(BRONZE, 1.25), lit(BRONZE, 0.6))); p.poly([[18, 11], [22, 11], [27, 16], [18, 17]], hex('#5fd0c8')); for (const x of [8, 13]) orb(p, x, 16, 2.2, hex('#5fd0c8')); p.line(6, 27, 25, 27, DARK, 1); p.line(10, 23, 9, 27, DARK); p.line(21, 23, 22, 27, DARK); p.poly([[3, 14], [0, 8], [7, 12]], lit(BRONZE, 0.9)) },
  'gilded-lotus': p => lotus(p, hex('#e0a838'), hex('#5fb4f0'), hex('#fff0a8')),
}

const kept = new Map<string, Pixels>()
/** The picture of a piece of equipment, by its key. */
export function gearArt(key: string): Pixels {
  let p = kept.get(key)
  if (!p) { p = new Pixels(GEAR_SIZE + 2, GEAR_SIZE + 2); const q = new Pixels(GEAR_SIZE, GEAR_SIZE); DRAWN[key]?.(q); for (let y = 0; y < GEAR_SIZE; y++) for (let x = 0; x < GEAR_SIZE; x++) { const k = (y * GEAR_SIZE + x) * 4; if (q.data[k + 3]) p.set(x + 1, y + 1, [q.data[k], q.data[k + 1], q.data[k + 2]]) } kept.set(key, p.outline()) }
  return p
}
export const isDrawn = (key: string): boolean => key in DRAWN
