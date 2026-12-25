import { GUARDIANS_KEEPS as KEEPS } from '../beasts/guardians-keeps.ts'
import { GUARDIANS_PASSES as PASSES } from '../beasts/guardians-passes.ts'
import { ROBBERS } from '../beasts/robbers.ts'
import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { hash2, rng } from '../../world/rng.ts'
import { all, centered, clamp, cloudy, colors, creature, curve, frame, leaf, limb, piece, type Pt, ramp, stamp, star, strewn, type Swag, TAU, text, tint, under, weave, wide } from './kit.ts'

// The other ten playmats: roads, nights, ponds, and paper.

const INK = hex('#1c1526'), CREAM = hex('#f7eed8')
const out = (x: number, y: number) => Math.hypot((x - 192) / 192, (y - 108) / 108)

export const MATS_WORLD: Swag[] = [
  { key: 'matMulligan', name: 'The Daily Mulligan, Page One', price: 60, from: 'shop', blurb: 'Yesterday\u2019s. The fog was front-page news, and took up most of the page.', paint(p) {
    const paper = hex('#ece3cb'), ink = hex('#39332f'), gray = hex('#a59b88'), pale = hex('#cfc5ae')
    all(p, (x, y) => (cloudy(x, y, 60, 4) > 0.56 && weave(x, y) < 0.25 ? hex('#e4dabf') : paper))
    centered(p, 'THE DAILY MULLIGAN', 192, 8, ink, 4)
    for (const y of [32, 34, 43]) p.rect(8, y, 368, 1, ink)
    text(p, 'NO. 7 (AGAIN)', 10, 36, ink); centered(p, 'WE LOOK AGAIN SO THAT YOU NEEDN\'T', 192, 36, ink); text(p, 'ONE COIN', 376 - wide('ONE COIN'), 36, ink)
    // Words, from too far off to read.
    const column = (x: number, y: number, w: number, h: number, seed: number) => { const r = rng(seed); for (let v = y; v < y + h; v += 4) { let u = x + ((v - y) % 28 ? 0 : 5); const end = (v - y + 4) % 28 ? x + w : x + w * 0.6; while (u < end - 2) { const n = Math.min(end - u, 3 + Math.floor(r() * 8)); p.rect(u, v, n, 2, (_a, b) => (b === v ? gray : pale)); u += n + 2 } } }
    const heads: [string[], number, number][] = [[['GOAT', 'DENIES IT'], 10, 48], [['FOG', 'EXPECTED', 'IF SEEN'], 324, 48]]
    for (const [rows, x, y] of heads) rows.forEach((s, i) => text(p, s, x, y + i * 7, ink))
    column(10, 64, 50, 56, 3); column(324, 71, 50, 49, 5); p.rect(65, 48, 1, 160, gray); p.rect(318, 48, 1, 160, gray)
    // A picture of the event.
    p.rect(71, 48, 242, 146, ink); const mist = colors('c4bba6 cec5b0 d8cfba')
    p.rect(72, 49, 240, 144, (x, y) => ramp(mist, cloudy(x, y * 2, 70, 9) * 1.5 - 0.25, x, y, 0.8))
    const goat = new Pixels(60, 44), g = hex('#b6ac96'); goat.ellipse(26, 22, 16, 9, g); goat.rect(12, 26, 4, 16, g); goat.rect(20, 28, 3, 14, g); goat.rect(32, 28, 4, 14, g); goat.rect(38, 26, 3, 16, g); goat.poly([[36, 20], [42, 8], [50, 8], [56, 14], [50, 18], [44, 28]], g); goat.line(44, 9, 38, 1, g, 2); goat.line(47, 9, 43, 0, g, 2); goat.rect(50, 18, 2, 6, g)
    stamp(p, goat, 238, 138, { ink: (_c, u, v) => (weave(u, v) < 0.62 ? g : null) })
    centered(p, 'FOG, YESTERDAY. (GOAT NOT PICTURED.)', 192, 199, ink)
    // Small things at the foot: a chess problem nobody has solved since Alpha, and the weather.
    p.rect(9, 126, 51, 51, ink); for (let j = 0; j < 8; j++) for (let i = 0; i < 8; i++) p.rect(10 + i * 6, 127 + j * 6, 6, 6, (i + j) % 2 ? gray : CREAM)
    const man = (i: number, j: number, white: boolean, tall: number) => { const x = 10 + i * 6, y = 127 + j * 6, f = white ? hex('#ffffff') : ink; p.rect(x + 1, y + 4, 4, 1, f); p.rect(x + 2, y + 5 - tall, 2, tall, f); if (white) { p.rect(x + 1, y + 5, 4, 1, ink); p.set(x + 1, y + 5 - tall, ink) } }
    man(4, 0, false, 5); man(3, 1, false, 3); man(6, 2, false, 4); man(1, 3, false, 3); man(4, 5, true, 5); man(6, 6, true, 3); man(0, 7, true, 4); man(7, 7, false, 5)
    text(p, 'ANY MOVE', 10, 181, ink); text(p, 'TO DRAW', 10, 188, ink); column(10, 197, 50, 11, 8)
    frame(p, 323, 126, 53, 46, ink); text(p, 'WEATHER', 328, 130, ink); p.ellipse(350, 154, 9, 9, ink); p.ellipse(350, 154, 7.5, 7.5, paper); for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU; p.line(350 + Math.cos(a) * 11, 154 + Math.sin(a) * 11, 350 + Math.cos(a) * 14, 154 + Math.sin(a) * 14, ink) } p.rect(346, 152, 2, 2, ink); p.rect(352, 152, 2, 2, ink); p.line(347, 158, 353, 158, ink)
    text(p, 'SOME.', 341, 176, ink); column(324, 186, 50, 24, 12)
  } },

  { key: 'matMap', name: 'The Badly Folded Map', price: 90, from: 'shop', blurb: 'All six lands, in nearly the right order. It will never go back in its cover.', paint(p) {
    const q = new Pixels(384, 216), paper = hex('#e6d5a8'), ink = hex('#6a4a34'), sea = colors('b9cbb8 c4d2ba'), land = colors('e2cf96 a9c4b4 aba0ab d6a683 aebf85 cfcabd'), at: Pt[] = [[92, 58], [292, 50], [336, 132], [246, 182], [70, 166], [192, 108]]
    const shore = (x: number, y: number) => 1.02 - Math.hypot((x - 192) / 186, (y - 108) / 102) + (cloudy(x, y, 30, 14, 4) - 0.5) * 0.5
    const owner = (x: number, y: number) => { let n = 0, b = 1e9; at.forEach(([u, v], i) => { const d = Math.hypot(u - x, (v - y) * 1.15) * (i === 5 ? 0.86 : 1) + (cloudy(x, y, 24, 31) - 0.5) * 50; if (d < b) { b = d; n = i } }); return n }
    const who = new Int8Array(384 * 216); for (let y = 0; y < 216; y++) for (let x = 0; x < 384; x++) who[y * 384 + x] = shore(x, y) > 0 ? owner(x, y) : -1
    const w = (x: number, y: number) => who[clamp(y, 0, 215) * 384 + clamp(x, 0, 383)]
    all(q, (x, y) => { const n = w(x, y); if (n < 0) { const s = shore(x, y); return (s > -0.06 && s < -0.04) ? hex('#94ad9f') : (y % 9 === 0 && Math.sin(x / 7 + y) > 0.7) ? hex('#a5bcab') : ramp(sea, cloudy(x, y, 40, 2), x, y) } if (w(x + 1, y) < 0 || w(x, y + 1) < 0 || w(x - 1, y) < 0 || w(x, y - 1) < 0) return ink; if (w(x + 1, y) !== n || w(x, y + 1) !== n) return (x + y) % 4 < 2 ? hex('#b0966c') : land[n]; return mix(land[n], paper, 0.28) })
    // What stands in each land, as mapmakers draw it.
    const tree = (x: number, y: number) => { q.rect(x, y, 1, 3, ink); q.ellipse(x + 0.5, y - 2, 3, 3.5, ink); q.ellipse(x + 0.5, y - 2, 2, 2.5, hex('#8aa764')) }, peak = (x: number, y: number) => { q.poly([[x - 7, y + 3], [x, y - 7], [x + 7, y + 3]], (u, v) => (u > x + (v - y) * 0.2 ? hex('#a8745a') : hex('#ecd2b0'))); q.line(x - 7, y + 3, x, y - 7, ink); q.line(x, y - 7, x + 7, y + 3, ink) }, wave = (x: number, y: number) => { for (let i = 0; i < 9; i++) q.set(x + i, y + (i % 4 < 2 ? 0 : 1), hex('#4f7f94')) }, tomb = (x: number, y: number) => { q.rect(x, y - 2, 1, 6, ink); q.rect(x - 2, y, 5, 1, ink) }, corn = (x: number, y: number) => { for (const d of [-2, 0, 2]) q.line(x, y + 3, x + d, y - 2, hex('#b08a34')) }
    const marks = [corn, wave, tomb, peak, tree, null]
    for (const [x, y] of strewn(9, 120, 380, 212, 15, (x, y) => w(x, y) >= 0 && w(x, y) < 5 && w(x + 9, y + 4) === w(x, y) && w(x - 7, y - 6) === w(x, y) && out(x, y) > 0.72)) marks[w(x, y)]?.(x, y)
    const keep = (x: number, y: number, f: RGB) => piece(q, a => { a.rect(x - 7, y - 4, 15, 10, CREAM); a.rect(x - 7, y - 10, 4, 7, CREAM); a.rect(x + 4, y - 10, 4, 7, CREAM); a.poly([[x - 9, y - 10], [x - 2, y - 10], [x - 5, y - 17]], f); a.poly([[x + 3, y - 10], [x + 10, y - 10], [x + 6, y - 17]], f); a.rect(x - 1, y + 1, 3, 5, ink) })
    const roofs = colors('c9973a 2f78a8 5a3d78 b8391f 3f7d3a'); at.slice(0, 5).forEach(([x, y], i) => keep(x, y, roofs[i]))
    for (const [a, b] of [[0, 1], [1, 2], [2, 3], [3, 4], [4, 0]]) { const m: Pt = [(at[a][0] + at[b][0]) / 2 + (a - 2) * 5, (at[a][1] + at[b][1]) / 2 + (b - 2) * 5]; curve([at[a], m, at[b]], 1).forEach(([x, y], i, c) => { if (i % 7 < 4 && i > 14 && i < c.length - 14) q.set(x, y, hex('#9a4a34')) }) }
    piece(q, a => limb(a, curve([[2, 112], [12, 104], [20, 112], [28, 106]]), 3, 1, colors('2f5a50 4f8a78 74ab94 a6cdb4')), 0.3); for (const x of [352, 364, 376]) q.ellipse(x, 24, 5, 3, hex('#4f8a78')); q.rect(344, 24, 40, 5, sea[1])
    text(q, 'HERE BE', 8, 8, ink); text(q, 'NOTHING MUCH', 8, 15, ink); q.rect(328, 53, 47, 11, paper); frame(q, 328, 53, 47, 11, ink); text(q, 'THIS WAY UP', 330, 56, ink)
    q.rect(262, 190, 48, 19, paper); frame(q, 262, 190, 48, 19, ink); text(q, 'YOU WERE', 275, 194, hex('#a02a20')); text(q, 'HERE', 275, 201, hex('#a02a20')); q.line(265, 195, 271, 201, hex('#a02a20'), 2); q.line(271, 195, 265, 201, hex('#a02a20'), 2)
    const cx = 356, cy = 196; for (let i = 0; i < 8; i++) { const a = (i / 8) * TAU, r = i % 2 ? 7 : 14; q.poly([[cx + Math.cos(a) * r, cy + Math.sin(a) * r], [cx + Math.cos(a + 0.8) * 3, cy + Math.sin(a + 0.8) * 3], [cx, cy]], i % 2 ? hex('#b08a5a') : ink); q.poly([[cx + Math.cos(a) * r, cy + Math.sin(a) * r], [cx + Math.cos(a - 0.8) * 3, cy + Math.sin(a - 0.8) * 3], [cx, cy]], CREAM) } text(q, 'N?', cx - 3, cy - 21, ink)
    // Now fold it. Some squares go back where they were, and some don't.
    const wrong: Record<string, [number, number, boolean]> = { '0 2': [5, -3, false], '5 0': [0, 0, true], '1 0': [-4, 2, false], '4 2': [6, 4, false], '0 1': [0, 6, false], '5 2': [-3, -4, false], '3 0': [0, 5, false], '2 2': [5, 0, false] }
    for (let j = 0; j < 3; j++) for (let i = 0; i < 6; i++) { const [dx, dy, over] = wrong[`${i} ${j}`] ?? [0, 0, false]; p.rect(i * 64, j * 72, 64, 72, (x, y) => { const u = x - i * 64, v = y - j * 72, c = over ? under(q, i * 64 + 63 - u, j * 72 + 71 - v) : under(q, x + dx, y + dy); return u === 0 || v === 0 ? lit(c, 1.22) : u === 63 || v === 71 ? lit(c, 0.84) : u < 3 || v < 3 ? lit(c, 1.08) : lit(c, ((i + j) % 2 ? 0.95 : 1.02) - (u > 58 ? 0.05 : 0)) }) }
    p.poly([[0, 184], [40, 216], [0, 216]], hex('#4a3a3a')); p.poly([[0, 184], [40, 216], [33, 180]], (x, y) => (x + y > 208 ? hex('#d8c494') : hex('#f2e5c0'))); p.line(0, 184, 40, 216, ink)
  } },

  { key: 'matMoon', name: 'The Other Moon, Fishing', price: 360, from: 'night', blurb: 'It says that it\u2019s the moon. The moon has been informed.', paint(p) {
    const sky = colors('10163a 18204c 222c60 2e3b76 41508c')
    all(p, (x, y) => { const band = Math.exp(-Math.pow((y - 74 - (x - 192) * 0.3) / 34, 2)) * (cloudy(x, y, 30, 5) - 0.25) * 0.5; return ramp(sky, Math.pow(y / 210, 1.5) * 0.95 + Math.max(0, band), x, y, 0.5) })
    const r = rng(5); for (const [x, y] of strewn(2, 150, 384, 168, 9)) { const far = out(x, y) > 0.72, big = far && r() > 0.86; star(p, x, y, big ? 2 : 0, far ? (r() > 0.7 ? hex('#ffe9b0') : hex('#cfd8f6')) : hex('#5d6ca8')) }
    // The moon itself, not amused.
    p.ellipse(54, 44, 34, 34, tint(p, hex('#8f9ad0'), 0.25)); p.ellipse(54, 44, 27, 27, hex('#e8d9a8')); p.ellipse(51, 41, 23, 23, hex('#f8efcc')); for (const [x, y, s] of [[40, 32, 4], [66, 58, 5], [36, 54, 3], [70, 34, 3]]) p.ellipse(x, y, s, s, hex('#e2d29c'))
    for (const x of [45, 62]) { p.rect(x - 4, 38, 9, 7, CREAM); p.rect(x - 4, 37, 9, 3, hex('#cdb878')); p.rect(x + 2, 40, 3, 4, INK) } p.rect(48, 54, 12, 2, hex('#8f7a48')); p.rect(46, 55, 3, 2, hex('#8f7a48')); p.rect(59, 55, 3, 2, hex('#8f7a48'))
    // Roofs, and those still up.
    const hill = (base: number, amp: number, k: number, f: RGB) => { for (let x = 0; x < 384; x++) { const h = base + Math.sin(x / k + base) * amp + Math.pow((x - 192) / 192, 2) * -14; for (let y = Math.floor(h); y < 216; y++) p.set(x, y, y - h < 1.4 ? hex('#2f3c78') : f) } }
    hill(196, 4, 38, hex('#1c2650')); const house = (x: number, y: number, w: number, h: number, on: number) => { p.rect(x, y, w, h, u => (u > x + w * 0.65 ? hex('#141a3c') : hex('#202a58'))); p.poly([[x - 3, y + 1], [x + w + 3, y + 1], [x + w * 0.72, y - h * 0.6], [x + w * 0.28, y - h * 0.6]], (u, v) => (v < y - h * 0.6 + 2 ? hex('#5c6db4') : u > x + w * 0.6 ? hex('#252f66') : hex('#36438a'))); p.rect(x + w * 0.7, y - h * 0.8, 4, h * 0.4, hex('#141a3c')); for (let i = 0; i < w - 6; i += 8) if ((on >> (i / 8)) & 1) { p.rect(x + 3 + i, y + 5, 4, 5, hex('#ffcf6a')); p.rect(x + 3 + i, y + 5, 4, 1, hex('#fff0b8')) } else p.rect(x + 3 + i, y + 5, 4, 5, hex('#10153a')) }
    house(4, 178, 30, 30, 2); house(42, 186, 22, 24, 1); house(72, 180, 28, 30, 5); house(108, 190, 24, 22, 0); house(140, 192, 30, 20, 4); house(184, 193, 22, 20, 0); house(214, 191, 28, 22, 1); hill(210, 3, 25, hex('#121838'))
    p.ellipse(330, 214, 76, 26, hex('#1c2650')); p.ellipse(332, 218, 74, 26, hex('#121838'))
    const him = creature(ROBBERS.otherMoon, 'front'); stamp(p, him, 268, 104, { flip: true })
  } },

  { key: 'matQuilt', name: 'Mrs. Dimity\u2019s Quilt', price: 200, from: 'night', blurb: 'Something under it would like you to keep your feet up. It asked nicely.', paint(p) {
    const calm = colors('7c8bb4 8592ba 7583ae 8a96b8'), loud = colors('c8606a e8b85a 6aa58a f1e6d0 8f6fae 5a86b8'), S = 32
    all(p, (x, y) => {
      const i = Math.floor(x / S), j = Math.floor((y + 4) / S), u = x % S, v = (y + 4) % S, rim = i === 0 || j === 0 || i === 11 || j >= 5, n = Math.floor(hash2(i, j, 5) * 97)
      if (u === 0 || v === 0) return rim ? hex('#4a3f63') : hex('#66749f')
      if ((u === 3 || u === 29) && v % 4 < 2 && v > 2 && v < 30 || (v === 3 || v === 29) && u % 4 < 2 && u > 2 && u < 30) return rim ? CREAM : hex('#a3aecb')
      const soft = u === 31 || v === 31 ? 0.88 : u === 1 || v === 1 ? 1.1 : 1
      if (!rim) return lit(calm[(i * 3 + j * 5) % 4], soft)
      const a = loud[(i + j * 2) % 6], b = loud[(i + j * 2 + 3) % 6], U = u - 16, V = v - 16
      const hit = [((u >> 2) + (v >> 2)) % 2 === 0, Math.hypot(((u + 4) % 8) - 4, ((v + 4) % 8) - 4) < 2, (u + v) % 8 < 4, Math.abs(U) + Math.abs(V) < 11 && Math.abs(U) + Math.abs(V) > 5, Math.pow(U / 9, 2) + Math.pow((1 - V) / 8 - Math.sqrt(Math.abs(U) / 9) * 0.7, 2) < 1, u % 6 < 2][n % 6]
      return lit(hit ? (n % 6 === 4 ? hex('#c8606a') : b) : n % 6 === 4 ? CREAM : a, soft)
    })
    // The hem, and who holds it up.
    const hem = (x: number) => 186 - Math.exp(-Math.pow((x - 192) / 84, 2)) * 9 + Math.abs(Math.sin(x / 12.2)) * 5
    for (let x = 0; x < 384; x++) for (let y = Math.floor(hem(x)); y < 216; y++) { const d = y - hem(x); p.set(x, y, d < 1 ? CREAM : d < 4 ? hex('#c8606a') : d < 5 ? hex('#8a3a50') : ramp(colors('140f20 221932 32254a'), (y - 190) / 40 + 0.05, x, y)) }
    for (const s of [-1, 1]) { const x = 192 + s * 22; p.ellipse(x, 201, 11, 10, INK); p.ellipse(x, 201, 9, 8, hex('#ffe24a')); p.ellipse(x - s * 2, 199, 4, 4, INK); p.set(x - s * 2 - 1, 197, CREAM) }
    for (const s of [-1, 1]) piece(p, q => { const fur = colors('2a1c4a 5a3f92 7c5cba a58ad8'); limb(q, curve([[192 + s * 104, 226], [192 + s * 96, 212], [192 + s * 82, 203]]), 15, 17, fur); for (let i = 0; i < 4; i++) { const x = 192 + s * (62 + i * 13), y = 190 - (i === 1 || i === 2 ? 3 : 0); limb(q, [[x + s * 2, y + 12], [x + s, y + 6], [x, y]], 8, 7, fur); q.poly([[x - 3, y - 4], [x + 4, y - 4], [x - s, y - 13]], u => (u < x ? hex('#fffaf0') : hex('#d8c9a8'))) } for (let i = 0; i < 9; i++) q.line(192 + s * (72 + i * 4), 205 + (i % 3) * 2, 192 + s * (73 + i * 4), 209 + (i % 3) * 2, fur[1]) })
  } },

  { key: 'matPond', name: 'Carp Diem', price: 240, from: 'draft', blurb: 'They come up whenever a card is played. They think that it\u2019s bread.', paint(p) {
    const water = colors('1f5a63 25666c 2c7276')
    all(p, (x, y) => ramp(water, cloudy(x + Math.sin(y / 9) * 4, y * 1.6, 46, 7) * 1.7 - 0.35, x, y, 0.3))
    for (const [x, y, n] of [[150, 84, 3], [246, 132, 2], [92, 150, 2]]) for (let k = 1; k <= n; k++) for (let i = 0; i < 300; i++) { const a = (i / 300) * TAU; if (Math.sin(a * 3 + k * 2) > -0.35) p.set(x + Math.cos(a) * k * 11, y + Math.sin(a) * k * 6, hex('#39848a')) }
    const koi = (pts: Pt[], base: RGB, spots: RGB, seed: number) => {
      const c = curve(pts, 0.5), n = c.length, w = (t: number) => (t < 0.12 ? 4.5 + t * 26 : 7.6 * Math.pow(1 - (t - 0.12) / 0.88, 0.8) + 1)
      const body = (q: Pixels, dx: number, dy: number, f: (x: number, y: number) => RGB) => { for (let i = 0; i < n; i++) q.ellipse(c[i][0] + dx, c[i][1] + dy, w(i / n), w(i / n), f); const [tx, ty] = c[n - 1], [bx, by] = c[n - 14], a = Math.atan2(ty - by, tx - bx); for (const s of [-0.55, 0.55]) q.poly([[tx + dx, ty + dy], [tx + dx + Math.cos(a + s) * 16, ty + dy + Math.sin(a + s) * 16], [tx + dx + Math.cos(a) * 9, ty + dy + Math.sin(a) * 9]], (x, y) => ((x + y) % 3 ? f(x, y) : lit(f(x, y), 0.86))); const m = c[Math.floor(n * 0.26)], b = c[Math.floor(n * 0.26) + 8], g = Math.atan2(b[1] - m[1], b[0] - m[0]); for (const s of [-1, 1]) q.poly([[m[0] + dx, m[1] + dy], [m[0] + dx + Math.cos(g + s * 1.1) * 17, m[1] + dy + Math.sin(g + s * 1.1) * 17], [m[0] + dx + Math.cos(g + s * 0.45) * 15, m[1] + dy + Math.sin(g + s * 0.45) * 15]], (x, y) => ((x + y) % 3 ? f(x, y) : lit(f(x, y), 0.86))) }
      const sh = new Pixels(384, 216); body(sh, 7, 9, () => water[0]); stamp(p, sh, 0, 0, { ink: () => hex('#184a53') })
      piece(p, q => { body(q, 0, 0, (x, y) => (cloudy(x, y, 9, seed, 2) > 0.52 ? spots : base)); for (let i = 6; i < n * 0.8; i += 2) q.set(c[i][0], c[i][1], lit(base, 0.8)); const [hx, hy] = c[5], [kx, ky] = c[12], g = Math.atan2(ky - hy, kx - hx); for (const s of [-1, 1]) q.rect(hx + Math.cos(g + s * 1.45) * 4 - 0.5, hy + Math.sin(g + s * 1.45) * 4 - 0.5, 2, 2, INK) })
    }
    const red = hex('#e2583a'), white = hex('#fbf1dd'), gold = hex('#f2b23c'), black = hex('#2c2a38')
    koi([[96, 34], [70, 26], [44, 36], [28, 58]], white, red, 3); koi([[286, 182], [314, 190], [340, 180], [354, 156]], gold, hex('#f7cf6a'), 5); koi([[352, 92], [362, 66], [350, 42], [326, 30]], red, white, 8); koi([[26, 124], [22, 148], [36, 172], [62, 182]], black, gold, 11); koi([[180, 196], [204, 201], [226, 194], [244, 199]], white, red, 21); koi([[214, 20], [190, 14], [168, 20], [148, 15]], gold, white, 27)
    const pad = (x: number, y: number, s: number, cut: number) => { p.ellipse(x + 4, y + 5, s, s * 0.8, hex('#184a53')); piece(p, q => { q.ellipse(x, y, s, s * 0.8, (u, v) => { const a = Math.atan2((v - y) / 0.8, u - x), d = Math.hypot(u - x, (v - y) / 0.8), gap = Math.abs(((a - cut + TAU * 1.5) % TAU) - Math.PI); return gap < 0.24 ? null : d > s - 2 ? hex('#86bd5c') : Math.abs((((a - cut) / TAU) * 11 + 22) % 1 - 0.5) < 0.05 + 0.5 / d ? hex('#7bb255') : (u - x) * 0.5 + (v - y) > s * 0.3 ? hex('#478a44') : hex('#5a9e4b') }) }) }
    pad(18, 20, 23, 0.6); pad(52, 4, 14, 2.4); pad(366, 196, 25, 3.8); pad(330, 212, 15, 5); pad(372, 12, 18, 2.2); pad(8, 200, 17, 5.6); pad(122, 208, 15, 4.4); pad(272, 6, 13, 1.4)
    const lotus = (x: number, y: number) => piece(p, q => { for (const [n, R, f] of [[8, 11, '#e58aa8'], [7, 8, '#f3b4c4'], [5, 5, '#fde3e4']] as [number, number, string][]) for (let i = 0; i < n; i++) leaf(q, x, y, (i / n) * TAU + R, R, R * 0.34, hex(f), lit(hex(f), 0.88)); q.ellipse(x, y, 2.5, 2.5, hex('#f7c948')) })
    lotus(20, 18); lotus(364, 196)
    piece(p, q => { q.ellipse(122, 203, 8, 6, hex('#8fcf5a')); q.ellipse(117, 197, 3, 3, hex('#a6e070')); q.ellipse(127, 197, 3, 3, hex('#a6e070')); q.rect(116, 196, 2, 2, INK); q.rect(126, 196, 2, 2, INK); q.line(118, 204, 126, 204, hex('#4f8f3c')); q.ellipse(114, 207, 4, 2, hex('#74b548')); q.ellipse(130, 207, 4, 2, hex('#74b548')) })
  } },

  { key: 'matParade', name: 'Everyone You\u2019ve Beaten, Going Home', price: 420, from: 'set', blurb: 'They\u2019re not upset. They\u2019re just walking. All together. In that direction.', paint(p) {
    const sky = colors('2e2050 4b2a62 72356c 9c4470 c55a6c e2785e f29a56 fbc268')
    all(p, (x, y) => ramp(sky, Math.pow(y / 176, 1.15), x, y, 0.55))
    for (const [x, y] of strewn(3, 40, 384, 60, 18)) star(p, x, y, out(x, y) > 1 && x % 4 === 0 ? 1 : 0, out(x, y) > 0.8 ? hex('#e8c9dc') : hex('#8a5a90'))
    p.ellipse(322, 168, 28, 28, hex('#fdd98a')); p.ellipse(322, 168, 24, 24, hex('#ffeab4'))
    for (const [x, y, w] of [[70, 66, 70], [20, 84, 50], [336, 72, 66], [366, 96, 46], [120, 128, 40], [318, 147, 46], [340, 155, 36]]) { p.ellipse(x, y, w, 2.4, lit(under(p, x, y), 1.22)); p.ellipse(x + w * 0.2, y - 2, w * 0.45, 2, lit(under(p, x, y - 8), 1.3)) }
    for (let x = 0; x < 384; x++) { const h = 168 + Math.sin(x / 55) * 6 + cloudy(x, 2, 18, 4) * 5; for (let y = Math.floor(h); y < 216; y++) p.set(x, y, hex('#8a3a5e')) }
    // Two and two along the ridge, smallest where it likes.
    const ridge = (x: number) => 202 + Math.sin(x / 47 + 1) * 4, dark = hex('#1f1436'), rim = hex('#d9665a')
    const line: [Pixels, number, number][] = [[creature(PASSES.lintel, 'side'), 0.56, -6], [creature(KEEPS.rexTacet, 'side', 1), 0.62, 30], [creature(KEEPS.quercus, 'side', 1), 0.62, 88], [creature(PASSES.nana, 'side', 1), 0.62, 110], [creature(PASSES.quibble, 'side', 1), 0.6, 168], [creature(KEEPS.simmer, 'side', 1), 0.58, 206], [creature(PASSES.gormagog, 'side', 1), 0.74, 262], [creature(KEEPS.ossric, 'side', 1), 0.6, 290], [creature(KEEPS.reveille, 'side', 1), 0.6, 330]]
    for (const [s, k, x] of line) { const w = s.w * k, y = ridge(x + w / 2) - s.h * k + 3, light = (u: number, v: number) => u > 0 && v > 0 && !s.solid(u + 2, v - 1); stamp(p, s, x, y, { size: k, ink: (_c, u, v) => (light(u, v) ? rim : dark) }) }
    for (let x = 0; x < 384; x++) { const h = ridge(x); for (let y = Math.floor(h); y < 216; y++) p.set(x, y, y - h < 1 && x > 190 ? rim : dark); if (hash2(x, 7) > 0.86) p.rect(x, h - 2, 1, 4, dark) }
  } },

  { key: 'matSnow', name: 'Not Many People Come Up Here', price: 150, from: 'draft', blurb: 'The footprints go all the way round. So does the scarf. So did we.', paint(p) {
    const snow = colors('c9d8ec d6e2f1 e2ebf6'), blue = hex('#a9bfdc')
    all(p, (x, y) => ramp(snow, cloudy(x, y * 1.8, 74, 6) * 1.6 - 0.3 + (out(x, y) > 0.9 ? -0.08 : 0), x, y, 0.35))
    const step = curve([[-6, 92], [46, 104], [72, 146], [120, 178], [196, 190], [268, 178], [312, 146]], 1)
    for (let i = 0; i < step.length; i += 9) { const [x, y] = step[i], s = (i / 9) % 2 ? 2 : -2; p.ellipse(x, y + s, 2.4, 1.5, blue); p.set(x - 1, y + s + 1, CREAM); p.set(x, y + s + 1, CREAM) }
    const pine = (x: number, y: number, s: number) => { p.ellipse(x - s * 0.9, y + 1, s * 1.5, s * 0.3, blue); piece(p, q => { q.rect(x - 1, y - 3, 4, 5, hex('#5a4038')); for (let k = 0; k < 4; k++) { const w = s * (1 - k * 0.21), v = y - 3 - k * s * 0.52; q.poly([[x + 1 - w, v], [x + 1 + w, v], [x + 1, v - s * 0.95]], (a, b) => { const e = (b - (v - s * 0.95)) / (s * 0.95); return a < x + 1 - w * e + 4 || b < v - s * 0.62 ? hex('#f6faff') : a > x + 2 ? hex('#2c5a58') : hex('#3f7468') }) } }) }
    for (const [x, y, s] of [[24, 40, 15], [58, 32, 12], [92, 24, 10], [6, 62, 13], [370, 52, 15], [306, 24, 10], [276, 18, 8], [374, 100, 10], [22, 206, 18], [4, 176, 12], [58, 212, 14], [130, 16, 8]]) pine(x, y, s)
    // One cabin, one light.
    p.ellipse(314, 148, 40, 7, blue)
    piece(p, q => { q.rect(310, 110, 52, 34, (x, y) => (y % 6 === 0 ? hex('#5a382c') : x > 348 ? hex('#7a4c38') : hex('#96614a'))); q.poly([[304, 112], [368, 112], [354, 86], [318, 86]], (_x, y) => (y > 106 ? hex('#cbdcf0') : hex('#f6faff'))); q.rect(346, 74, 9, 20, hex('#8d8794')); q.rect(345, 72, 11, 4, hex('#f6faff')); q.rect(316, 122, 11, 11, hex('#5a382c')); q.rect(317, 123, 9, 9, hex('#ffd25a')); q.rect(317, 123, 9, 2, hex('#fff2b8')); q.rect(321, 123, 1, 9, hex('#5a382c')); q.rect(334, 121, 13, 23, hex('#4a6a8a')); q.rect(343, 133, 2, 2, hex('#f0c84a')) })
    for (let y = 134; y < 156; y++) for (let x = 306; x < 340; x++) if (y > 145 && Math.abs(x - 320) < (y - 134) * 0.7 && weave(x, y) < 0.7 - (y - 145) / 16) p.set(x, y, hex('#fbe6a8'))
    for (let i = 0; i < 44; i++) { const x = 350 + Math.sin(i / 8) * 5 + i * 0.3, s = 1 + i / 11; if (72 - i > 0 && i % 3 === 0) p.ellipse(x, 68 - i, s, s, hex('#eef3fa')) }
    // A snowman, and Nana's scarf.
    const stripes = colors('d8483f f0b63c 4f9a6a 4a78b8 f3ead6'), scarf = curve([[346, 176], [330, 186], [318, 200], [280, 206], [214, 204], [150, 209], [96, 200], [84, 208], [70, 222]], 0.5)
    for (const [x, y] of scarf) p.ellipse(x - 1, y + 4, 4, 3, blue)
    piece(p, q => scarf.forEach(([x, y], i) => q.ellipse(x, y, 3.6, 3.2, (_u, v) => { const c = stripes[Math.floor(i / 15) % 5]; return v > y + 1 ? lit(c, 0.8) : c })))
    p.ellipse(338, 203, 26, 5, blue)
    piece(p, q => { const ball = (x: number, y: number, r: number) => q.ellipse(x, y, r, r, (u, v) => ((u - x) * 0.6 + (v - y) * 0.8 > r * 0.45 ? hex('#cddbee') : hex('#fbfdff'))); ball(354, 190, 15); ball(354, 167, 10); q.rect(344, 174, 20, 5, x => stripes[Math.floor(x / 4) % 5]); q.rect(346, 156, 17, 3, INK); q.rect(349, 146, 11, 11, hex('#3a3048')); q.rect(349, 153, 11, 2, hex('#c8324a')); q.rect(350, 164, 2, 2, INK); q.rect(357, 164, 2, 2, INK); q.poly([[352, 167], [343, 170], [353, 170]], hex('#f08a2c')); for (const y of [184, 191]) q.rect(353, y, 2, 2, INK); q.line(368, 188, 380, 178, hex('#5a4038')); q.line(375, 182, 380, 184, hex('#5a4038')) })
  } },

  { key: 'matRug', name: 'The Good Rug', price: 480, from: 'shop', blurb: 'Guests are asked to lose on it quietly. The cat came with it.', paint(p) {
    const red = hex('#7d2630'), deep = hex('#6d1f2b'), navy = hex('#22284c'), gold = hex('#d9a441'), sand = hex('#ecd9ae'), teal = hex('#3f7f7c')
    all(p, hex('#2b2030')); for (let y = 6; y < 210; y += 3) for (const x of [2, 374]) { const f = y % 2 ? sand : hex('#d0bb8c'); p.rect(x, y + (y % 4 ? 0 : 1), 9, 1, f) }
    const L = 10, T = 5, W = 364, H = 206
    p.rect(L, T, W, H, (x, y) => {
      const u = Math.min(x - L, L + W - 1 - x), v = Math.min(y - T, T + H - 1 - y), d = Math.min(u, v), s = u < v ? y - 108 : x - 192, on = Math.abs(s + 0.5)
      if (d < 2) return gold; if (d < 4) return navy
      if (d < 9) { const k = Math.floor(on) % 10; return Math.abs(k - 5) + Math.abs(d - 6) < 3 ? sand : red }
      if (d < 10) return gold
      if (d < 28) { const k = on % 26, a = Math.abs(k - 13), b = Math.abs(d - 18.5); if (a + b < 3) return gold; if (a + b < 6) return deep; if (a + b < 8) return sand; if (Math.hypot(Math.min(k, 26 - k), b - 5) < 3) return teal; if (Math.hypot(Math.min(k, 26 - k), b - 5) < 4.2) return gold; if (Math.min(k, 26 - k) < 1) return hex('#5a8f8c'); return navy }
      if (d < 29) return gold
      if (d < 34) return (Math.floor(on / 2) + d) % 4 < 1 ? sand : teal
      if (d < 35) return gold
      // The field: a medallion one hardly sees, and hooks in the corners.
      const X = Math.abs(x - 191.5), Y = Math.abs(y - 107.5), m = X / 96 + Y / 58
      const near = Math.abs(m - 1) < 0.035 || Math.abs(m - 0.62) < 0.03 || (m < 0.3 && m > 0.24) || (m < 1 && m > 0.62 && (Math.floor(X / 6) + Math.floor(Y / 6)) % 4 === 0 && X % 6 < 3 && Y % 6 < 3)
      const corner = (147 - X) / 44 + (68 - Y) / 34
      if (corner < 1) return Math.abs(corner - 0.9) < 0.07 ? gold : navy
      return near ? hex('#8c323a') : hash2(Math.floor(x / 3), y, 2) > 0.86 ? deep : red
    })
    // Pile: every other row is a little darker, and somebody spilled something.
    for (let y = T; y < T + H; y += 2) for (let x = L; x < L + W; x++) p.set(x, y, lit(under(p, x, y), 0.95))
    // Asleep since the first owner.
    p.ellipse(330, 186, 36, 15, tint(p, INK, 0.4))
    piece(p, q => {
      const fur = hex('#e09a4c'), lo = hex('#b87030'), hi = hex('#f3bd74')
      q.ellipse(328, 176, 33, 19, (x, y) => { const s = Math.sin((x - 328) / 3.6 + (y - 176) * 0.13); const t = (x - 328) / 33 * 0.4 + (y - 176) / 19 * 0.9; return s > 0.72 && y < 180 ? lo : t < -0.45 ? hi : t > 0.5 ? lo : fur })
      limb(q, curve([[358, 180], [354, 193], [334, 197], [312, 194], [300, 190]]), 5, 4, [lo, lo, fur, hi]); q.ellipse(300, 190, 5, 4, CREAM)
      q.poly([[294, 168], [297, 156], [305, 164]], fur); q.poly([[312, 163], [321, 156], [322, 169]], fur); q.poly([[297, 165], [299, 160], [303, 165]], hex('#e58a8a')); q.ellipse(308, 174, 15, 11, (_x, y) => (y < 168 ? hi : fur)); q.ellipse(307, 179, 8, 5, CREAM)
      for (const x of [300, 314]) { q.line(x - 3, 173, x - 1, 175, INK); q.line(x - 1, 175, x + 1, 175, INK); q.line(x + 1, 175, x + 3, 173, INK) } q.rect(306, 176, 3, 2, hex('#c8505a')); q.line(307, 163, 307, 167, lo); q.line(303, 164, 303, 167, lo); q.line(311, 164, 311, 167, lo)
    })
  } },

  { key: 'matWave', name: 'The Great Wave off Somewhere', price: 380, from: 'set', blurb: 'The boats are folded from commons. They\u2019re doing better than expected.', paint(p) {
    const sky = colors('cfc3a4 ddd0ae e9ddbd f1e8cd'), navy = hex('#1d3358'), blue = hex('#2f5c8a'), pale = hex('#86b0c4'), foam = hex('#f7f2e2')
    all(p, (x, y) => ramp(sky, 0.15 + y / 200, x, y, 0.4))
    p.ellipse(330, 42, 20, 20, hex('#d8644a'))
    p.poly([[214, 172], [252, 138], [260, 138], [300, 172]], (x, y) => (y < 146 + ((x * 7) % 5) ? foam : x < 254 ? hex('#7d8fa0') : hex('#66788c')))
    // Swell behind.
    for (let x = 0; x < 384; x++) { const h = 172 + Math.sin(x / 33 + 2) * 8 + Math.pow(Math.abs(x - 200) / 200, 2) * -22; for (let y = Math.floor(h); y < 216; y++) { const d = y - h; p.set(x, y, d < 1.5 ? foam : (d + Math.sin(x / 20) * 3) % 11 < 3 ? pale : blue) } }
    const crest = (pts: Pt[], inner: Pt[], flip: boolean, seed: number) => piece(p, q => {
      const F = ([x, y]: Pt): Pt => [flip ? 384 - x : x, y], a = curve(pts), b = curve(inner), r = rng(seed)
      q.poly([...a, ...b.slice().reverse()].map(F), blue)
      for (let k = 1; k < 7; k++) { const t = k / 7; for (let i = 0; i < 260; i++) { const s = i / 260, A: Pt = a[Math.floor(s * (a.length - 1))], B = b[Math.floor(s * (b.length - 1))], [x, y] = F([A[0] + (B[0] - A[0]) * t, A[1] + (B[1] - A[1]) * t]).map(Math.floor); if (q.solid(x, y)) q.rect(x, y, 2, 2, k % 2 ? navy : pale) } }
      // Fingers of foam along the edge and over the lip.
      a.forEach(([x, y], i) => { if (i % 7 === 0) { const s = 2 + (i / a.length) * 4, [u, v] = F([x, y]); q.ellipse(u, v, s, s, foam) } })
      for (let i = 0; i < 12; i++) { const c = a[Math.floor((a.length - 1) * (0.56 + i * 0.04))], g = 0.95 + i * 0.1, n = (i % 2 ? 11 : 17) + r() * 4, at = (k: number, d: number): Pt => [c[0] + Math.cos(g + d) * n * k, c[1] + Math.sin(g + d) * n * k]; limb(q, curve([c, at(0.5, -0.25), at(0.85, 0.05), at(1, 0.5)].map(F)), 4.5, 0.9, [i % 2 ? pale : navy, foam, foam, foam]) }
    }, 0.1)
    crest([[-6, 150], [10, 96], [36, 54], [74, 32], [110, 36], [132, 56]], [[-6, 226], [46, 216], [60, 150], [70, 104], [94, 76], [122, 70]], false, 3); crest([[-6, 178], [14, 140], [40, 118], [68, 116], [84, 128]], [[-6, 226], [40, 218], [44, 172], [54, 150], [74, 140]], true, 9)
    for (const [x, y] of [[146, 58], [152, 70], [140, 78], [160, 50], [150, 88], [128, 24], [142, 34], [286, 116], [280, 128], [290, 138], [294, 106]]) p.ellipse(x, y, 1.5, 1.5, foam)
    for (let x = 0; x < 384; x++) { const h = 192 + Math.sin(x / 26) * 6; for (let y = Math.floor(h); y < 216; y++) { const d = y - h; p.set(x, y, d < 2 ? foam : d < 3 ? navy : (d + Math.sin(x / 13) * 2.5) % 8 < 2.4 ? pale : navy) } }
    // Boats.
    const boat = (x: number, y: number, tip: number, f: RGB) => piece(p, q => { const T = (u: number, v: number): Pt => [x + u * Math.cos(tip) - v * Math.sin(tip), y + u * Math.sin(tip) + v * Math.cos(tip)]; q.poly([T(-9, 0), T(9, 0), T(0, -17)], CREAM); q.poly([T(0, 0), T(9, 0), T(0, -17)], hex('#d8cdb4')); q.poly([T(-4, -2), T(3, -2), T(0, -9)], f); q.poly([T(-20, -5), T(-10, 0), T(10, 0), T(20, -5), T(12, 8), T(-12, 8)], CREAM); q.poly([T(-14, 5), T(14, 5), T(12, 8), T(-12, 8)], hex('#cfc0a0')) })
    boat(156, 188, 0.16, hex('#d8644a')); boat(236, 193, -0.14, hex('#3f7f7c')); boat(196, 176, -0.05, hex('#d9a441'))
  } },

  { key: 'matMarket', name: 'The Night Market, Closing', price: 340, from: 'night', blurb: 'Everything must go. Some of it has already gone, and is being looked for.', paint(p) {
    const dusk = colors('1a1733 221d40 2b244c 372b56'), lamps: [number, number, number][] = [], glow = colors('ff9a4a ffc460 ffe59a')
    const string = (a: Pt, b: Pt, sag: number, n: number, k: number) => { const f = (t: number): Pt => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t + Math.sin(Math.PI * t) * sag]; for (let i = 1; i < n; i++) { const [x, y] = f(i / n); lamps.push([x, y + 7, (i + k) % 3]) } return f }
    const lines = [string([-10, 4], [150, -4], 34, 7, 0), string([234, -4], [394, 4], 34, 7, 1), string([140, -6], [244, -6], 16, 5, 2)]
    all(p, (x, y) => { let g = 0; for (const [u, v] of lamps) g += 120 / (120 + Math.pow(Math.hypot(u - x, v - y), 2)); return ramp(dusk, 0.12 + g * 0.42 + (y / 216) * 0.3, x, y, 0.6) })
    for (const f of lines) for (let i = 0; i <= 260; i++) { const [x, y] = f(i / 260); p.set(x, y, hex('#0f0c22')) }
    const hues = colors('e2583a f0b63c 6ab08a')
    for (const [x, y, c] of lamps) piece(p, q => { q.rect(x - 2, y - 7, 5, 2, hex('#4a3040')); q.ellipse(x + 0.5, y, 6.5, 6, (u, v) => (Math.abs(u - x) < 2 && v < y + 3 ? mix(hues[c], glow[2], 0.7) : (u - x) % 4 === 0 ? lit(hues[c], 0.84) : hues[c])); q.rect(x - 2, y + 6, 5, 1, hex('#4a3040')); q.rect(x, y + 7, 1, 3, hues[c]) })
    // Stalls, half packed.
    const stall = (x: number, y: number, w: number, a: RGB, sign: string) => piece(p, q => {
      q.rect(x + 3, y, 3, 216 - y, hex('#4d3348')); q.rect(x + w - 6, y, 3, 216 - y, hex('#4d3348')); q.rect(x + 6, y + 10, w - 12, 34, hex('#3c2440')); q.rect(x + 6, y + 12, w - 12, 22, (u, v) => (weave(u, v) < 0.55 - Math.abs(u - x - w / 2) / w ? hex('#8a4a48') : null))
      for (let i = 0; i < w; i += 9) { const f = (i / 9) % 2 ? CREAM : a; q.poly([[x + i, y + 8], [x + i + 9, y + 8], [x + i * 0.86 + w * 0.07 + 8, y - 10], [x + i * 0.86 + w * 0.07, y - 10]], f); q.ellipse(x + i + 4.5, y + 9, 4.6, 5, (_u, v) => (v >= y + 8 ? lit(f, 0.84) : null)) }
      q.rect(x, y + 44, w, 4, hex('#a8704a')); q.rect(x + 2, y + 48, w - 4, 216 - y - 48, u => ((u - x) % 9 === 0 ? hex('#4d3040') : hex('#6e4650'))); const n = wide(sign); q.rect(x + w / 2 - n / 2 - 3, y + 54, n + 6, 11, CREAM); text(q, sign, Math.round(x + w / 2 - n / 2), y + 57, INK)
    })
    stall(-4, 132, 86, hex('#c84a52'), 'SOLD OUT'); stall(302, 132, 86, hex('#3f8a86'), 'SOLD')
    piece(p, q => { for (const [x, c, h] of [[8, '#6ab08a', 12], [22, '#e2583a', 9], [34, '#8f6fae', 14], [56, '#f0b63c', 8]] as [number, string, number][]) { const f = hex(c); q.ellipse(x, 176 - h * 0.35, 5, h * 0.36, f); q.rect(x - 1, 176 - h, 3, h * 0.5, f); q.rect(x - 2, 175 - h, 5, 2, hex('#b98a58')); q.rect(x - 3, 176 - h * 0.5, 2, 2, lit(f, 1.5)) } for (const [x, a] of [[314, '#c84a52'], [328, '#4a78b8'], [338, '#e8b13f'], [358, '#6ab08a']] as [number, string][]) { q.rect(x, 163, 9, 13, CREAM); q.rect(x + 1, 164, 7, 6, hex(a)); q.rect(x + 1, 171, 7, 1, hex('#a89a8a')); q.rect(x + 1, 173, 5, 1, hex('#a89a8a')) } })
    // The last customers, none of whom paid.
    p.rect(0, 206, 384, 10, (x, y) => ((x + Math.floor(y / 5) * 7) % 16 === 0 || y % 5 === 1 ? hex('#1a1530') : hex('#30284e')))
    stamp(p, creature(ROBBERS.underwoods, 'front'), 84, 146); stamp(p, creature(ROBBERS.lapel, 'side'), 298, 50, { flip: true }); stamp(p, creature(ROBBERS.fingers, 'side'), 236, 166, { flip: true })
  } },
]
