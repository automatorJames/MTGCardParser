import { GUARDIANS_KEEPS as KEEPS } from '../beasts/guardians-keeps.ts'
import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { hash2, rng } from '../../world/rng.ts'
import { all, along, centered, clamp, cloudy, colors, creature, curve, frame, leaf, limb, mirrored, piece, type Pt, ramp, rounded, SIZES, stamp, star, strewn, type Swag, TAU, text, tint, turned, under, weave, wide } from './kit.ts'

// Card backs. Most of them are the same either way up, as a back should be; those that aren't have their reasons.

const INK = hex('#1c1526'), CREAM = hex('#f7eed8'), [W, H] = SIZES.backs, CX = W / 2, CY = H / 2
/** An edge, a line, and a field within it. */
const card = (p: Pixels, edge: RGB, line: RGB, field: RGB | ((x: number, y: number) => RGB), at = 5) => { all(p, edge); p.rect(at + 2, at + 2, W - at * 2 - 4, H - at * 2 - 4, field); frame(p, at, at, W - at * 2, H - at * 2, line) }
const done = (p: Pixels) => rounded(p, 6)

export const BACKS: Swag[] = [
  { key: 'backMoths', name: 'Two Moths, One Moon', price: 140, from: 'night', blurb: 'Neither will say who saw it first.', paint(p) {
    const night = colors('0f2430 143240 1b4350 25565f'), gold = hex('#d9b45c'), wing = colors('2f7f74 7cc4a0 c9ecc0 f4f7d8')
    card(p, hex('#0b1a24'), gold, (x, y) => ramp(night, 1.05 - Math.hypot(x - CX, y - CY) / 88, x, y, 0.5))
    for (const [x, y] of strewn(4, 30, W, H / 2, 9, (x, y) => x > 12 && x < W - 12 && y > 12)) star(p, x, y, x % 4 ? 0 : 1, hex('#8fc0b0'))
    p.ellipse(CX, CY, 21, 21, tint(p, hex('#f4f7d8'), 0.14)); p.ellipse(CX, CY, 15, 15, hex('#f4f7d8')); p.ellipse(CX - 1, CY - 1, 12, 12, hex('#fffdec'))
    // One moth, in halves: fore wing, hind wing with its long tail, and a body like a little fur coat.
    const grown = (pts: Pt[], k: number, o: Pt) => pts.map(([x, y]): Pt => [o[0] + (x - o[0]) * k, o[1] + (y - o[1]) * k]), o: Pt = [62, 36]
    piece(p, q => {
      const hind = curve([[61, 40], [44, 42], [30, 50], [30, 58], [36, 64], [35, 74], [28, 82], [36, 83], [44, 72], [48, 60], [60, 50]], 1), fore = curve([[62, 38], [50, 22], [30, 15], [13, 17], [16, 28], [20, 40], [34, 44], [52, 42], [62, 42]], 1)
      for (const shape of [hind, fore]) { q.poly(shape, wing[0]); q.poly(grown(shape, 0.92, o), wing[1]); q.poly(grown(shape, 0.8, o), (x, y) => ((x * 2 + y * 3) % 9 < 1 ? wing[1] : wing[2])) }
      for (const [x, y] of [[24, 24], [22, 34], [36, 20]]) q.line(60, 38, x, y, wing[1])
      q.line(61, 36, 48, 21, hex('#c86a86')); q.line(48, 21, 30, 14, hex('#c86a86')); q.line(30, 14, 13, 16, hex('#c86a86')); q.line(48, 22, 30, 15, hex('#e8a0ae'))
      for (const [x, y, r] of [[33, 30, 5], [42, 54, 4]]) { q.ellipse(x, y, r, r, wing[0]); q.ellipse(x, y, r - 1, r - 1, gold); q.ellipse(x, y, r - 2.4, r - 2.4, INK); q.set(x - 1, y - 1, CREAM) }
      q.ellipse(63, 46, 5, 12, (_x, y) => (Math.floor(y / 2) % 2 ? hex('#e6d9b0') : CREAM)); q.ellipse(63, 35, 6.5, 7, CREAM); q.ellipse(63, 28, 4.5, 4, hex('#e6d9b0')); q.rect(59, 27, 2, 2, INK)
      const horn = curve([[61, 25], [55, 19], [46, 17]], 1); horn.forEach(([x, y], i) => { q.set(x, y, gold); if (i % 2) { q.set(x - 1, y - 2, gold); q.set(x, y - 1, gold); q.set(x + 1, y + 2, gold); q.set(x, y + 1, gold) } })
    }, 0.2)
    mirrored(p); turned(p); done(p)
  } },

  { key: 'backAtlas', name: 'Atlas of the Lesser Stars', price: 160, from: 'draft', blurb: 'The Spoon rises in autumn. The Goat rises when it likes.', paint(p) {
    const gold = hex('#d8b25a'), dim = hex('#6f6a7c'), sky = colors('151a3c 1b224c 232c5e')
    card(p, hex('#0f1330'), gold, (x, y) => ramp(sky, cloudy(x, y, 26, 6) * 1.4 - 0.2, x, y, 0.5))
    const ring = (r: number, f: RGB, dash = 0) => { for (let i = 0; i < 900; i++) { const a = (i / 900) * TAU; if (!dash || Math.floor((a / TAU) * dash) % 2) p.set(CX + Math.cos(a) * r, CY + Math.sin(a) * r, f) } }
    p.ellipse(CX, CY, 52, 52, (x, y) => ramp(colors('1b224c 232c5e 2d3873'), cloudy(x, y, 20, 9) * 1.3 - 0.15, x, y, 0.5))
    ring(53, gold); ring(49, gold); ring(33, dim, 60); ring(17, gold); ring(15, dim)
    for (let i = 0; i < 72; i++) { const a = (i / 72) * TAU, n = i % 6 ? 1 : 3; for (let k = 0; k < n; k++) p.set(CX + Math.cos(a) * (50.4 + k), CY + Math.sin(a) * (50.4 + k), gold) }
    for (let i = 0; i < 12; i++) { const a = ((i + 0.5) / 12) * TAU; for (let r = 18; r < 48; r += 3) p.set(CX + Math.cos(a) * r, CY + Math.sin(a) * r, dim) }
    for (let i = 0; i < 16; i++) { const a = (i / 16) * TAU, r = i % 2 ? 7 : 13; for (const s of [-1, 1]) p.poly([[CX + Math.cos(a) * r, CY + Math.sin(a) * r], [CX + Math.cos(a + s * 0.36) * 4.5, CY + Math.sin(a + s * 0.36) * 4.5], [CX, CY]], s > 0 ? hex('#a87f38') : hex('#f6dc94')) }
    p.ellipse(CX, CY, 3.5, 3.5, hex('#fff3c8'))
    const join = (pts: Pt[], lines: number[][]) => { for (const [a, b] of lines) p.line(pts[a][0], pts[a][1], pts[b][0], pts[b][1], hex('#8b8fb8')); pts.forEach(([x, y], i) => star(p, x, y, i % 3 ? 1 : 2, CREAM, gold)) }
    // The Goat, the Spoon; and above them the Teapot, which pours toward whoever is losing.
    join([[36, 74], [44, 70], [50, 57], [56, 52], [47, 47], [36, 57], [27, 60], [27, 76]], [[0, 5], [1, 5], [5, 2], [2, 3], [2, 4], [5, 6], [6, 7]]); join([[72, 47], [80, 54], [87, 62], [95, 66], [99, 74], [92, 77], [86, 70]], [[0, 1], [1, 2], [2, 3], [3, 4], [4, 5], [5, 6], [6, 2]])
    join([[18, 18], [26, 26], [30, 16], [46, 15], [50, 27], [28, 31], [57, 20]], [[0, 1], [1, 2], [2, 3], [3, 4], [4, 5], [5, 1], [3, 6], [6, 4]])
    centered(p, 'THE TEAPOT', 92, 20, gold); for (const [x, y] of [[74, 31], [106, 28], [114, 14], [112, 40], [14, 42], [68, 13]]) star(p, x, y, 1, CREAM, gold)
    turned(p); done(p)
  } },

  { key: 'backOssric', name: 'The King of Both Ends', price: 220, from: 'guardian', blurb: 'King Ossric the Hale, twice. He feels twice as well.', paint(p) {
    const purple = hex('#5a2a5c'), gold = hex('#d8a83a'), pale = hex('#ecdfca')
    all(p, CREAM); frame(p, 4, 4, W - 8, H - 8, purple); frame(p, 6, 6, W - 12, H - 12, gold)
    p.rect(18, 12, W - 36, H - 24, (x, y) => ((x + y) % 10 === 0 || (x - y + 400) % 10 === 0 ? hex('#d9c4c0') : (x + y) % 10 === 5 && (x - y + 400) % 10 === 5 ? hex('#b98a9a') : pale)); frame(p, 17, 11, W - 34, H - 22, purple)
    const him = creature(KEEPS.ossric, 'front')
    // Cut along a sash, so that the two of him meet in the middle.
    const sash = (x: number) => CY + (x - CX) * 0.42
    stamp(p, him, 27, 20, { ink: (c, u, v) => (v + 20 < sash(u + 27) - 3 ? c : null) })
    for (let x = 18; x < W - 18; x++) for (let k = -3; k < 0; k++) p.set(x, sash(x) + k, k === -3 ? purple : gold)
    for (const [rows, y, f] of [[['#.#.#', '#####', '#####'], 13, gold], [['.###.', '#####', '#.#.#', '#####', '.#.#.'], 18, purple]] as [string[], number, RGB][]) rows.forEach((row, j) => [...row].forEach((b, i) => { if (b === '#') p.set(10 + i, y + j, f) }))
    const n = W * H; for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (y + 0.5 > CY + (x + 0.5 - CX) * 0.42) { const i = y * W + x; p.data.set(p.data.slice((n - 1 - i) * 4, (n - i) * 4), i * 4) }
    done(p)
  } },

  { key: 'backDragons', name: 'Dragons, Sharing', price: 380, from: 'bounty', blurb: 'There\u2019s one pearl. They take it in turns, and count out loud.', paint(p) {
    const red = colors('7a1620 8c1c26 9b242c'), gold = hex('#e0ae48'), skin = [hex('#2a0d18'), hex('#a8742a'), hex('#e0ae48'), hex('#fbe08c')]
    card(p, hex('#4e0f1c'), gold, (x, y) => ramp(red, 1.1 - Math.hypot(x - CX, y - CY) / 90, x, y, 0.4))
    // Clouds, curled the old way.
    const curl = (x: number, y: number, s: number) => { for (const [r, f] of [[s, '#c8505a'], [s - 1.4, '#8c1c26'], [s - 3, '#c8505a'], [s - 4.4, '#8c1c26']] as [number, string][]) if (r > 0.5) p.ellipse(x, y, r, r, hex(f)) }
    for (const [x, y, s] of [[20, 20, 8], [31, 23, 6], [42, 25, 5], [106, 20, 8], [96, 24, 6], [16, 74, 6], [17, 84, 5], [110, 82, 6]]) curl(x, y, s)
    turned(p); frame(p, 9, 9, W - 18, H - 18, hex('#a8742a'))
    const one = new Pixels(W, H), path = curve([[60, 124], [38, 112], [22, 90], [28, 60], [54, 42], [84, 42], [102, 58], [98, 76], [84, 80]], 0.5), n = path.length, R = (i: number) => 1.5 + 7.5 * Math.pow(Math.sin(Math.PI * clamp(0.04 + (i / n) * 0.72)), 0.8)
    // Back fins first, then the body in scales, then the face.
    for (let i = 10; i < n - 26; i += 9) { const [u, v] = along(path, i), [x, y] = path[i], r = R(i); one.poly([[x + v * r * 0.6 - u * 5, y - u * r * 0.6 - v * 5], [x + v * (r + 6) - u * 3, y - u * (r + 6) - v * 3], [x + v * r * 0.6 + u * 4, y - u * r * 0.6 + v * 4]], hex('#d8503a')) }
    path.forEach(([x, y], i) => one.ellipse(x, y, R(i), R(i), skin[1])); path.forEach(([x, y], i) => { const [u, v] = along(path, i), r = R(i); one.ellipse(x + v * r * 0.18, y - u * r * 0.18, r * 0.8, r * 0.8, i % 6 < 2 ? skin[1] : skin[2]) })
    path.forEach(([x, y], i) => { const [u, v] = along(path, i), r = R(i); if (r > 3) { one.ellipse(x - v * r * 0.66, y + u * r * 0.66, r * 0.3, r * 0.3, i % 6 < 2 ? hex('#d8b878') : CREAM); if (i % 6 === 4) one.rect(x + v * r * 0.4, y - u * r * 0.4, 2, 2, skin[3]) } })
    for (const i of [Math.floor(n * 0.36), Math.floor(n * 0.66)]) { const [x, y] = path[i], [u, v] = along(path, i), f: Pt = [x - v * 17 + u * 6, y + u * 17 + v * 6]; limb(one, curve([[x - v * 5, y + u * 5], [x - v * 12 - u * 4, y + u * 12 - v * 4], f]), 3, 2, [skin[1], skin[1], skin[2], skin[3]]); for (const d of [-0.7, 0, 0.7]) { const a = Math.atan2(u, -v) + d - 0.4; one.line(f[0], f[1], f[0] + Math.cos(a) * 5, f[1] + Math.sin(a) * 5, CREAM) } }
    const flame = (x: number, y: number, a: number, l: number) => one.poly([[x - Math.sin(a) * 3, y + Math.cos(a) * 3], [x + Math.cos(a) * l, y + Math.sin(a) * l], [x + Math.sin(a) * 3, y - Math.cos(a) * 3]], hex('#d8503a'))
    for (const [a, l] of [[-0.9, 14], [-0.45, 16], [0, 13]]) flame(97, 74, a, l); for (const a of [-0.2, 0.4, 1]) flame(60, 124, a, 11)
    one.ellipse(89, 77, 9, 7.5, skin[2]); one.poly([[86, 71], [72, 75], [69, 79], [71, 82], [86, 82]], skin[2]); one.poly([[88, 83], [74, 84], [73, 87], [86, 88]], skin[1]); one.poly([[86, 82], [73, 82], [74, 84], [86, 84]], INK); for (const x of [74, 78, 82]) one.rect(x, 82, 1, 2, CREAM); one.ellipse(71, 77, 2, 2, skin[3]); one.set(70, 77, INK)
    one.ellipse(84, 73, 3, 2.5, CREAM); one.rect(83, 73, 2, 2, INK); one.line(80, 70, 88, 70, skin[1], 1); limb(one, curve([[90, 70], [96, 64], [96, 56]]), 1.6, 0.8, [skin[1], CREAM, CREAM, CREAM]); limb(one, curve([[94, 72], [102, 68], [106, 60]]), 1.6, 0.8, [skin[1], CREAM, CREAM, CREAM]); curve([[71, 80], [62, 74], [60, 66], [66, 62]], 0.8).forEach(([x, y]) => one.set(x, y, skin[3])); one.ellipse(92, 82, 4, 3, hex('#d8503a'))
    one.outline(0.2); stamp(p, one, 0, 0, { over: true }); stamp(p, one, 0, 0)
    p.ellipse(CX, CY, 9, 9, hex('#4e0f1c')); p.ellipse(CX, CY, 8, 8, hex('#b9cfe0')); p.ellipse(CX - 0.7, CY - 0.7, 6.5, 6.5, hex('#e4eef4')); p.ellipse(CX - 2, CY - 2.5, 2.4, 2, hex('#ffffff'))
    done(p)
  } },

  { key: 'backAcorns', name: 'Rootwood Damask', price: 70, from: 'shop', blurb: 'From the hall of the Eventual King. He planned the curtains first.', paint(p) {
    const dark = hex('#1f3d2a'), mid = hex('#2c5638'), leafy = hex('#4c8050'), gold = hex('#cf9f42')
    card(p, hex('#183020'), gold, dark)
    // One motif, repeated in half drops. Everything is drawn over the edge and then trimmed by the border.
    const q = new Pixels(W, H); q.rect(0, 0, W, H, dark)
    for (let j = -1; j < 6; j++) for (let i = -1; i < 4; i++) {
      const x = CX + (i - 1) * 38 + (j % 2 ? 19 : 0), y = CY + (j - 2.5) * 34 + 19
      for (const s of [-1, 1]) { curve([[x, y + 17], [x + s * 15, y + 9], [x + s * 18, y - 6], [x + s * 10, y - 17]], 0.7).forEach(([u, v]) => q.rect(u, v, 1, 1, leafy)); for (const [d, a, l] of [[3, 0.55, 12], [-3, -0.25, 11], [9, 1.15, 9]]) { const A = s > 0 ? a : Math.PI - a; for (const k of [0.45, 0.75, 1]) q.ellipse(x + s * 3 + Math.cos(A) * l * k, y + d * 0.4 + Math.sin(A) * l * k, 4 - k * 1.4, 3.6 - k * 1.2, hex('#3f7046')); q.line(x + s * 3, y + d * 0.4, x + s * 3 + Math.cos(A) * l, y + d * 0.4 + Math.sin(A) * l, hex('#76a567')) } }
      q.ellipse(x, y - 3, 5, 7, hex('#8a5f2a')); q.ellipse(x - 0.8, y - 3.5, 3.6, 5.6, gold); q.set(x - 2, y - 5, CREAM); q.set(x - 2, y - 4, CREAM); q.rect(x - 0.5, y + 4, 1, 2, gold); q.ellipse(x, y - 8, 6, 3.2, (u, v) => ((u + v) % 2 ? hex('#6b4a24') : hex('#a87a38'))); q.rect(x - 0.5, y - 13, 1, 3, hex('#a87a38'))
      for (const s of [-1, 0, 1]) q.poly([[x + s * 3 - 1.5, y - 14], [x + s * 3 + 1.5, y - 14], [x + s * 4.5, y - 18]], gold)
    }
    p.rect(7, 7, W - 14, H - 14, (x, y) => under(q, x, y)); frame(p, 9, 9, W - 18, H - 18, mid); done(p)
  } },

  { key: 'backEyes', name: 'It\u2019s Only the Dark', price: 90, from: 'night', blurb: 'Quite empty. We counted all of them, and it\u2019s quite empty.', paint(p) {
    const dark = colors('0e0c18 14111f 1a1628'); card(p, hex('#0a0812'), hex('#3b3354'), (x, y) => ramp(dark, cloudy(x, y, 24, 5) * 1.6 - 0.3, x, y, 0.6))
    type Look = [number, number, number, number, string, string]
    const eyes: Look[] = [[34, 28, 7, 10, 'ffe24a', 'round'], [88, 24, 3, 5, 'f7eed8', 'dots'], [76, 48, 9, 13, 'a6e070', 'slit'], [26, 58, 4, 6, 'ff8a5a', 'round'], [104, 70, 5, 7, '8fd0ff', 'sleepy'], [52, 82, 11, 15, 'f7eed8', 'glasses'], [22, 104, 5, 8, 'c89af0', 'slit'], [96, 104, 7, 10, 'ffcf4a', 'cross'], [44, 122, 3, 5, 'a6e070', 'dots'], [74, 134, 8, 11, 'ff9ac0', 'round'], [28, 148, 7, 9, 'ffe24a', 'sleepy'], [106, 150, 4, 6, 'f7eed8', 'round'], [52, 62, 2, 4, 'ff8a5a', 'dots'], [112, 42, 2, 3, 'c89af0', 'dots'], [60, 158, 2, 4, '8fd0ff', 'dots'], [104, 128, 2, 4, 'f7eed8', 'dots'], [58, 18, 2, 4, '8fd0ff', 'dots'], [16, 80, 2, 3, 'f7eed8', 'dots']]
    for (const [x, y, r, gap, c, kind] of eyes) {
      const f = hex('#' + c), low = lit(f, 0.72)
      for (const s of [-1, 1]) {
        const X = x + s * gap
        if (kind === 'dots') { p.ellipse(X, y, r * 0.7, r * 0.7, f); continue }
        p.ellipse(X, y, r + 1.5, r + 1.5, tint(p, f, 0.16)); p.ellipse(X, y, r, r * 0.9, low); p.ellipse(X - 0.4, y - 0.4, r * 0.86, r * 0.78, f)
        if (kind === 'slit') p.ellipse(X, y, Math.max(1.2, r * 0.22), r * 0.72, INK); else { p.ellipse(X + 0.5, y + (kind === 'sleepy' ? r * 0.35 : 0.5), r * 0.42, r * 0.46, INK); p.rect(X - r * 0.25, y - r * 0.25 + (kind === 'sleepy' ? r * 0.4 : 0), r > 6 ? 2 : 1, r > 6 ? 2 : 1, CREAM) }
        if (kind === 'sleepy') p.ellipse(X, y - r * 0.5, r + 1, r * 0.75, (_u, v) => (v > y - r * 0.02 ? null : hex('#3b3354')))
        if (kind === 'cross') p.poly([[X - r - 2, y - r - 2], [X + r + 2, y - r - 2], [X + s * (r + 1), y - r * 0.75], [X - s * (r + 1), y - r * 0.05]], dark[1])
        if (kind === 'glasses') { for (let i = 0; i < 120; i++) { const a = (i / 120) * TAU; p.rect(X + Math.cos(a) * (r + 2.4), y + Math.sin(a) * (r + 2.4), 2, 2, hex('#d8a83a')) } }
      }
      if (kind === 'glasses') p.rect(x - 2, y - 2, 5, 2, hex('#d8a83a'))
    }
    done(p)
  } },

  { key: 'backDoor', name: 'A Door, as Far as You Know', price: 200, from: 'guardian', blurb: 'It says PULL. Lintel has stopped mentioning it.', paint(p) {
    const stone = colors('6f6a70 8a858a a5a0a2 bdb8b6'), wood = colors('5c3a24 784e30 90623c a87848'), iron = hex('#4a4c5e'), brass = colors('8a6424 d8a83a f6dc8a'), moss = hex('#7fae4e')
    all(p, stone[0])
    // The arch, in blocks.
    const arch = (x: number, y: number) => (y > 66 ? Math.abs(x - CX) : Math.hypot(x - CX, y - 66))
    p.rect(0, 0, W, H, (x, y) => {
      const d = arch(x + 0.5, y + 0.5); if (d < 44) return INK
      if (d < 60) { const k = y > 66 ? Math.floor((y - 66) / 19) : 100 + Math.floor(((Math.atan2(y - 66, x - CX) + Math.PI) / Math.PI) * 9), e = y > 66 ? (y - 66) % 19 : ((((Math.atan2(y - 66, x - CX) + Math.PI) / Math.PI) * 9) % 1) * 17; return d < 45.2 || d > 58.8 || e < 1 ? stone[0] : e < 2.4 || d > 56 ? stone[3] : stone[1 + Math.floor(hash2(k, x > CX ? 1 : 0, 3) * 2)] }
      const r = Math.floor(y / 14), u = (x + (r % 2) * 13) % 26; return u < 1 || y % 14 < 1 ? hex('#4d4a54') : y % 14 < 2 ? stone[1] : hash2(Math.floor((x + (r % 2) * 13) / 26), r) > 0.5 ? hex('#66626c') : hex('#5e5a66')
    })
    p.rect(20, 24, 86, 144, (x, y) => { if (arch(x + 0.5, y + 0.5) >= 42) return null; const u = (x - 21) % 14; return u < 1 ? wood[0] : u < 3 ? wood[3] : Math.sin(y / 5 + Math.sin(y / 17) * 3 + Math.floor((x - 21) / 14) * 2) > 0.9 && u > 5 && u < 11 ? wood[1] : wood[2] })
    for (const y of [70, 146]) { p.rect(21, y, 84, 7, (_x, v) => (v === y ? hex('#6a6c80') : v === y + 6 ? INK : iron)); for (const x of [26, 44, 81, 99]) { p.rect(x, y + 2, 2, 2, hex('#b9bccb')) } }
    // His face, such as it is: two barred windows, a knocker and a letter slot.
    for (const s of [-1, 1]) { const x = CX + s * 18; piece(p, q => { q.rect(x - 9, 42, 18, 21, iron); q.rect(x - 7, 44, 14, 17, hex('#ffdf8a')); q.rect(x - 7, 58, 14, 3, hex('#e8a848')); q.rect(x - 1 - s * 2, 49, 4, 8, INK); for (const k of [-4, 4]) q.rect(x + k - 0.5, 44, 1, 17, iron) }); piece(p, q => q.poly([[x - 11, 41 - (s > 0 ? 6 : 1)], [x + 11, 41 - (s > 0 ? 1 : 6)], [x + 11, 45 - (s > 0 ? 1 : 6)], [x - 11, 45 - (s > 0 ? 6 : 1)]], (_u, v) => (v < 39 ? stone[3] : stone[2]))) }
    piece(p, q => { for (let i = 0; i < 260; i++) { const a = (i / 260) * TAU; q.ellipse(CX + Math.cos(a) * 9, 100 + Math.sin(a) * 9, 1.8, 1.8, Math.sin(a) < -0.2 ? brass[2] : brass[1]) } q.ellipse(CX, 88, 8.5, 8, brass[1]); q.ellipse(CX - 1, 87, 6, 5.5, brass[2]); q.rect(CX - 5, 85, 3, 1, brass[0]); q.rect(CX + 2, 85, 3, 1, brass[0]); q.rect(CX - 1, 86, 2, 4, brass[1]); q.rect(CX - 4, 92, 8, 1, brass[0]) })
    piece(p, q => { q.rect(CX - 19, 128, 38, 11, brass[1]); q.rect(CX - 19, 128, 38, 2, brass[2]); q.rect(CX - 15, 131, 30, 5, INK) }); piece(p, q => q.poly([[CX - 2, 133], [CX + 11, 131], [CX + 14, 144], [CX + 1, 146]], CREAM)); p.rect(CX + 7, 138, 3, 3, hex('#c8463a'))
    piece(p, q => { q.line(CX - 12, 112, CX, 106, hex('#d8cdb4')); q.line(CX + 12, 112, CX, 106, hex('#d8cdb4')); q.rect(CX - 14, 111, 28, 12, CREAM); frame(q, CX - 14, 111, 28, 12, hex('#c8463a')); centered(q, 'PULL', CX, 115, hex('#c8463a')) })
    for (const [x, y, s] of [[14, 12, 9], [30, 6, 6], [108, 10, 8], [118, 30, 5], [6, 96, 5], [120, 118, 5], [10, 170, 10], [24, 172, 7], [114, 171, 9]]) { p.ellipse(x, y, s, s * 0.45, hex('#4f7a35')); p.ellipse(x, y - 1, s * 0.9, s * 0.35, moss); for (let i = -s * 0.7; i < s * 0.8; i += 3) p.rect(x + i, y + 1, 1, 2 + hash2(i, x) * 5, hex('#639044')) }
    p.rect(18, 168, 90, 8, (x, y) => (y === 168 ? stone[3] : (x + (y > 171 ? 9 : 0)) % 24 === 0 ? stone[0] : stone[2])); done(p)
  } },

  { key: 'backLetter', name: 'Return to Sender', price: 110, from: 'guardian', blurb: 'Mr. Quibble opened it, read it, resealed it, and refused it.', paint(p) {
    const paper = hex('#efe4c8'), fold = hex('#cdbd98'), red = hex('#c8463a'), blue = hex('#2f5f9a')
    all(p, (x, y) => { const d = Math.min(x, y, W - 1 - x, H - 1 - y); if (d > 6) return paper; const k = Math.floor((x + y + 600) / 8) % 4; return k === 0 ? red : k === 2 ? blue : CREAM })
    p.rect(7, 7, W - 14, H - 14, (x, y) => (cloudy(x, y, 30, 8) > 0.55 && weave(x, y) < 0.3 ? hex('#e6d9b8') : paper))
    // The flaps, all four, meeting under the seal.
    for (const [a, b] of [[[7, 7], [CX, 92]], [[W - 7, 7], [CX, 92]], [[7, H - 7], [CX, 84]], [[W - 7, H - 7], [CX, 84]]] as [Pt, Pt][]) { const n = Math.hypot(b[0] - a[0], b[1] - a[1]) * 2, down = a[1] < 80; for (let i = 0; i < n; i++) { const t = i / n, x = a[0] + (b[0] - a[0]) * t, y = a[1] + (b[1] - a[1]) * t; if (!down && y < 90) continue; p.set(x, y, fold); for (let k = 1; k < (down ? 5 : 3); k++) if (weave(x, y + k) < 0.7 - k * 0.14) p.set(x, y + k, hex('#ddcfa9')); p.set(x, y - 1, CREAM) } }
    piece(p, q => { for (const [x, y, r] of [[CX, 90, 15], [CX - 9, 98, 6], [CX + 11, 96, 6], [CX + 8, 80, 6], [CX - 12, 84, 5]]) q.ellipse(x, y, r, r, hex('#a82a34')); q.ellipse(CX - 1, 89, 13, 13, hex('#c83a42')); q.ellipse(CX, 90, 10.5, 10.5, hex('#a82a34')) }, 0.15)
    // His own seal: a heron, looking down on it.
    const wax = hex('#e8747a'); limb(p, curve([[CX + 3, 97], [CX + 3, 92], [CX - 2, 89], [CX + 1, 84]], 0.5), 1.4, 1, [wax, wax, wax, wax]); p.ellipse(CX + 4, 94, 4, 2.5, wax); p.line(CX, 84, CX - 7, 86, wax); p.line(CX + 3, 96, CX + 3, 99, wax); p.line(CX + 1, 83, CX + 6, 82, wax)
    const over = (s: string, cx: number, cy: number, slope: number, k: number, f: RGB) => { const q = new Pixels(wide(s, k) + 12, 5 * k + 12); frame(q, 0, 0, q.w, q.h, f, 2); text(q, s, 6, 6, f, k); for (let v = 0; v < q.h; v++) for (let u = 0; u < q.w; u++) if (q.solid(u, v) && hash2(u, v, 4) > 0.07) p.set(cx - q.w / 2 + u, cy - q.h / 2 + v + Math.round((u - q.w / 2) * slope), f) }
    over('DENIED', 72, 34, -0.2, 3, red); over('NOT HERE', 48, 146, 0.12, 2, blue)
    for (let i = 0; i < 3; i++) for (let x = 0; x < 26; x++) p.set(88 + x, 122 + i * 4 + Math.sin(x / 2.6) * 1.4, hex('#7d7484')); for (let i = 0; i < 160; i++) { const a = (i / 160) * TAU; p.set(94 + Math.cos(a) * 11, 126 + Math.sin(a) * 11, hex('#7d7484')); p.set(94 + Math.cos(a) * 8, 126 + Math.sin(a) * 8, hex('#7d7484')) }
    done(p)
  } },

  { key: 'backSunMoon', name: 'Early Shift, Late Shift', price: 130, from: 'shop', blurb: 'They\u2019ve never met. Each leaves the other notes about the kitchen.', paint(p) {
    const day = colors('f2c46a f6d48a f9e2ae'), night = colors('1c2350 252e63 303b78'), gold = hex('#c8842a')
    card(p, hex('#7a3f24'), hex('#f2c46a'), (x, y) => ramp(day, 1.2 - Math.hypot(x - CX, y - CY) / 74, x, y, 0.4))
    for (let i = 0; i < 24; i++) { const a = (i / 24) * TAU + TAU / 48, long = i % 2 ? 54 : 72, wave = i % 2; for (let r = 30; r < long; r += 0.5) { const k = 1 - (r - 30) / (long - 30), b = a + (wave ? Math.sin(r / 4) * 0.045 : 0), w = 3.6 * k + 0.4; for (let j = -w; j <= w; j += 0.5) p.set(CX + Math.cos(b) * r - Math.sin(b) * j, CY + Math.sin(b) * r + Math.cos(b) * j, j < 0 ? hex('#e8923a') : hex('#cf6a30')) } }
    p.ellipse(CX, CY, 33, 33, hex('#7a3f24')); p.ellipse(CX, CY, 31.5, 31.5, hex('#f6b93e')); p.ellipse(CX - 2, CY - 2, 28, 28, hex('#fbcf5c'))
    // One face for the day.
    for (const s of [-1, 1]) { const x = CX + s * 12; p.ellipse(x, 77, 6, 5, CREAM); p.ellipse(x, 78, 3, 3.5, hex('#7a3f24')); p.rect(x - 2, 76, 1, 1, CREAM); curve([[x - 7, 70], [x, 66 + (s > 0 ? -1 : 0)], [x + 7, 70]], 0.6).forEach(([u, v]) => p.rect(u, v, 1, 2, gold)); p.ellipse(CX + s * 21, 84, 4, 3, hex('#f08a4a')) }
    p.line(CX - 1, 76, CX - 3, 84, gold); p.line(CX - 3, 84, CX + 2, 85, gold)
    for (const x of [14, W - 15]) for (const y of [14]) { p.ellipse(x, y, 4, 4, gold); p.ellipse(x, y, 2.4, 2.4, hex('#fbe9b8')) }
    // And one for the night, upside down to the first, which has the lower half.
    const q = new Pixels(W, H); card(q, hex('#141838'), hex('#c3cbe8'), (x, y) => ramp(night, 1.15 - Math.hypot(x - CX, y - CY) / 78, x, y, 0.4))
    for (const [x, y] of strewn(6, 34, W, 80, 10, (x, y) => Math.hypot(x - CX, y - CY) > 40 && x > 11 && y > 11 && x < W - 12)) star(q, x, y, x % 5 === 0 ? 3 : x % 2, x % 3 ? CREAM : hex('#ffe08a'))
    for (const r of [38, 44]) for (let i = 0; i < 300; i++) if (r < 40 || i % 10 < 5) q.set(CX + Math.cos((i / 300) * TAU) * r, CY + Math.sin((i / 300) * TAU) * r, hex('#6a76b4'))
    q.ellipse(CX, CY, 33, 33, hex('#141838')); q.ellipse(CX, CY, 31.5, 31.5, hex('#a9b4d8')); q.ellipse(CX + 3, CY - 2, 27, 28, hex('#d4dbef')); for (const [x, y, r] of [[-20, -13, 4], [18, -20, 3], [-2, -25, 3], [24, -7, 2]]) q.ellipse(CX + x, CY + y, r, r, hex('#b9c3e2'))
    for (const s of [-1, 1]) { const x = CX + s * 12; curve([[x - 6, 77], [x, 81], [x + 6, 77]], 0.5).forEach(([u, v]) => q.rect(u, v, 1, 2, hex('#3c4780'))); for (const k of [-4, 0, 4]) q.line(x + k, 81 - Math.abs(k) * 0.4, x + k * 1.4, 84 - Math.abs(k) * 0.4, hex('#3c4780')); q.ellipse(CX + s * 21, 84, 4, 2.6, hex('#c9a8d0')) } q.line(CX + 1, 77, CX + 2, 84, hex('#7f8bbc')); q.line(CX + 2, 84, CX - 2, 85, hex('#7f8bbc'))
    for (let y = CY; y < H; y++) for (let x = 0; x < W; x++) p.set(x, y, under(q, W - 1 - x, H - 1 - y)); p.rect(5, CY - 1, W - 10, 2, hex('#7a3f24')); done(p)
  } },

  { key: 'backMaze', name: 'The Way Out', price: 100, from: 'shop', blurb: 'It can be solved. Humphrey has asked to be told when it is.', paint(p) {
    const S = 7, C = 16, R = 23, wall = hex('#f0e2c2'), floor = hex('#2f5f66'), low = hex('#1f474e'), ox = 7, oy = 7, r = rng(77)
    card(p, hex('#173a40'), wall, floor)
    // Carved in the upper half and turned about, with one way between the halves, so that all of it hangs together.
    const open = new Set<string>(), seen = new Set<string>(), key = (x: number, y: number, d: number) => `${x} ${y} ${d}`, half = (x: number, y: number) => x >= 0 && x < C && y >= 0 && (y < 11 || (y === 11 && x < C / 2)), room = (x: number, y: number) => y >= 9 && y <= 13 && x >= 5 && x <= 10
    const cut = (x: number, y: number, d: number) => { open.add(key(x, y, d)); const [u, v] = [[1, 0], [0, 1], [-1, 0], [0, -1]][d]; open.add(key(x + u, y + v, (d + 2) % 4)) }
    const stack: Pt[] = [[0, 0]]; seen.add('0 0')
    while (stack.length) { const [x, y] = stack[stack.length - 1], ways = [0, 1, 2, 3].filter(d => { const [u, v] = [[1, 0], [0, 1], [-1, 0], [0, -1]][d]; return half(x + u, y + v) && !room(x + u, y + v) && !seen.has(`${x + u} ${y + v}`) }); if (!ways.length) { stack.pop(); continue } const d = ways[Math.floor(r() * ways.length)], [u, v] = [[1, 0], [0, 1], [-1, 0], [0, -1]][d]; cut(x, y, d); cut(C - 1 - x, R - 1 - y, (d + 2) % 4); seen.add(`${x + u} ${y + v}`); stack.push([x + u, y + v]) }
    cut(2, 11, 1); cut(C - 3, R - 1 - 11, 3); cut(8, 8, 1); cut(C - 9, R - 9, 3); cut(0, 0, 3); cut(C - 1, R - 1, 1)
    for (let y = 0; y < R; y++) for (let x = 0; x < C; x++) { if (room(x, y)) continue; const X = ox + x * S, Y = oy + y * S; if (!open.has(key(x, y, 0))) p.rect(X + S - 1, Y - 1, 2, S + 2, wall); if (!open.has(key(x, y, 1))) p.rect(X - 1, Y + S - 1, S + 2, 2, wall); if (!open.has(key(x, y, 2))) p.rect(X - 1, Y - 1, 2, S + 2, wall); if (!open.has(key(x, y, 3))) p.rect(X - 1, Y - 1, S + 2, 2, wall) }
    for (let y = H - 9; y > 7; y--) for (let x = W - 9; x > 7; x--) if (under(p, x, y)[0] < 60 && under(p, x, y - 1)[0] > 200) p.set(x, y, low)
    p.rect(ox + 5 * S + 1, oy + 9 * S + 1, 6 * S - 2, 5 * S - 2, hex('#3f747a'))
    // Humphrey, who lives here, and has a map of somewhere else.
    piece(p, q => { const fur = hex('#a8683c'); q.ellipse(CX, 98, 12, 9, lit(fur, 0.85)); q.ellipse(CX, 86, 9, 8.5, fur); q.ellipse(CX, 91, 6.5, 4.5, hex('#e0b088')); for (const s of [-1, 1]) { limb(q, curve([[CX + s * 7, 80], [CX + s * 13, 79], [CX + s * 14, 73]]), 2, 0.8, [CREAM, hex('#d8cdb4'), CREAM, CREAM]); q.ellipse(CX + s * 10.5, 85, 3, 2, lit(fur, 0.8)); q.rect(CX + s * 4 - 1, 84, 2, 3, INK); q.rect(CX + s * 2.5 - 0.5, 91, 1, 1, INK); q.line(CX + s * 6 - 1, 81, CX + s * 2, 80, lit(fur, 0.6)) } q.rect(CX - 8, 97, 16, 9, CREAM); q.line(CX, 97, CX, 105, hex('#cdbd98')); q.line(CX - 6, 100, CX - 2, 103, hex('#c8463a')); q.line(CX + 2, 99, CX + 5, 103, hex('#4f8f94')); q.ellipse(CX - 9, 101, 2.5, 2.5, fur); q.ellipse(CX + 9, 101, 2.5, 2.5, fur) })
    done(p)
  } },

  { key: 'backMushrooms', name: 'Mushrooms, One Edible', price: 80, from: 'shop', blurb: 'The key was printed separately, for reasons of space.', paint(p) {
    const paper = hex('#f3e8cc'), edge = hex('#6b4a34'); card(p, edge, hex('#d9b98a'), (x, y) => (cloudy(x, y, 26, 3) > 0.56 && weave(x, y) < 0.3 ? hex('#eadcb8') : paper))
    const cap = (x: number, y: number, w: number, h: number, f: RGB, shape: string, spots: RGB | null, stem: RGB, tall: number, bend = 0) => piece(p, q => {
      const base = y + 14, c = curve([[x + bend * 1.6, base], [x + bend * 0.3, base - tall * 0.5], [x, base - tall]], 0.5); limb(q, c, w * 0.24, w * 0.17, [lit(stem, 0.7), lit(stem, 0.8), stem, lit(stem, 1.2)]); if (shape !== 'cone') q.ellipse(x, base - tall * 0.62, w * 0.34, 1.6, lit(stem, 0.86))
      const top = base - tall
      if (shape === 'dome' || shape === 'flat') { q.ellipse(x, top, w, h, (u, v) => (v > top + 1 ? null : (u - x) / w * 0.6 + (v - top) / h < -0.75 ? lit(f, 1.3) : (u - x) / w > 0.45 ? lit(f, 0.76) : f)); q.ellipse(x, top + 1, w, 2, (u, v) => (v < top + 1 ? null : u % 2 ? lit(stem, 0.76) : stem)) }
      if (shape === 'cone') q.poly([[x - w, top + 3], [x - w * 0.5, top - h * 0.7], [x, top - h * 1.5], [x + w * 0.5, top - h * 0.7], [x + w, top + 3]], (u, v) => (((u + v) >> 1) % 3 === 0 ? lit(f, 0.66) : u < x ? lit(f, 1.15) : f))
      if (shape === 'cup') { q.poly([[x - w, top - h], [x + w, top - h], [x + w * 0.3, top + 5], [x - w * 0.3, top + 5]], (u, v) => ((u - x) * (v - top - 9) % 7 > 4 ? lit(f, 0.8) : u < x - 2 ? lit(f, 1.2) : f)); q.ellipse(x, top - h, w, 2.6, lit(f, 0.7)) }
      if (spots) for (const [u, v, r] of [[-0.5, -0.35, 1.8], [0.1, -0.65, 1.6], [0.52, -0.25, 1.5], [-0.1, -0.2, 1.1]]) q.ellipse(x + u * w, top + v * h, r, r, spots)
    }, 0.4)
    const cols = [30, 63, 96], rows = [28, 66, 104, 142], cream = hex('#f0e2c4')
    cap(cols[0], rows[0], 11, 11, hex('#d8483f'), 'dome', CREAM, cream, 13); cap(cols[1], rows[0], 9, 8, hex('#a8743c'), 'cone', null, hex('#ead9b4'), 13); cap(cols[2], rows[0], 11, 7, hex('#e8a83a'), 'cup', null, hex('#e8b85a'), 11, 1)
    for (const [d, t] of [[-7, 9], [6, 11], [-1, 16]]) cap(cols[0] + d, rows[1], 5, 6, hex('#7a5a9a'), 'dome', null, cream, t, d * 0.2); cap(cols[1], rows[1], 13, 8, hex('#8a5a38'), 'dome', null, hex('#e6d0a8'), 12); cap(cols[2], rows[1], 8, 14, hex('#b9c7cf'), 'dome', null, hex('#e6ecec'), 9, -2)
    cap(cols[0], rows[2], 12, 5, hex('#4f9a8a'), 'flat', hex('#a8dcc4'), hex('#dfe8d0'), 17, 3); cap(cols[2], rows[2], 7, 10, hex('#e58aa8'), 'dome', hex('#fde3e4'), cream, 16, -2); cap(cols[2] - 10, rows[2], 4, 5, hex('#e58aa8'), 'dome', null, cream, 7)
    // This one has noticed the reader.
    cap(cols[1], rows[2], 12, 11, hex('#e07b3a'), 'dome', hex('#fbe0b0'), cream, 14); for (const s of [-1, 1]) p.rect(cols[1] + s * 2 - 0.5, rows[2] + 5, 1, 2, INK); p.rect(cols[1] - 1, rows[2] + 9, 2, 1, hex('#c8505a'))
    piece(p, q => { q.ellipse(cols[0], rows[3] + 4, 11, 10, (x, y) => ((x * 3 + y * 5) % 11 < 1 ? hex('#a89a80') : x > cols[0] + 4 ? hex('#cfc3a6') : CREAM)); q.ellipse(cols[0] + 1, rows[3] - 4, 2, 1.4, hex('#7a6a50')) }, 0.4); cap(cols[1], rows[3], 10, 13, hex('#3f3a4c'), 'dome', null, hex('#c8c0c8'), 12); piece(p, q => { for (const [d, h] of [[-8, 13], [-3, 19], [3, 16], [8, 11], [0, 9]]) limb(q, curve([[cols[2] + d * 0.4, rows[3] + 14], [cols[2] + d * 0.9, rows[3] + 8], [cols[2] + d, rows[3] + 14 - h]]), 2, 1.4, colors('a8442a c85a34 e87a4a f8a878')) }, 0.4)
    for (const x of cols) for (const y of rows) { p.rect(x - 11, y + 15, 23, 2, hex('#8a9a5a')); p.rect(x - 7, y + 17, 15, 1, hex('#b5bd86')); for (let k = -10; k < 11; k += 3) p.rect(x + k, y + 13 + (k & 1), 1, 2, hex('#8a9a5a')); const n = rows.indexOf(y) * 3 + cols.indexOf(x) + 1; centered(p, `${n}.`, x + 1, y + 20, edge) }
    done(p)
  } },

  { key: 'backCoat', name: 'One Ordinary Gentleman', price: 150, from: 'night', blurb: 'Six feet tall, weighs nothing, asked twice about the bins.', paint(p) {
    const coat = colors('8a6238 a87a48 c49a62 dcb880')
    all(p, (x, y) => { const f = Math.sin(x / 9 + Math.sin(y / 40) * 1.5) * 0.3 + 0.5 - (x - CX) / 200; return ramp(coat.slice(1), f, x, y, 0.35) }); for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if ((x + y) % 4 === 0 && (x - y + 400) % 8 < 4) p.set(x, y, lit(under(p, x, y), 0.96))
    p.rect(CX + 8, 40, 2, H, coat[0]); p.rect(CX + 10, 40, 1, H, coat[3]); for (let y = 46; y < H; y += 4) p.rect(CX + 12, y, 1, 2, coat[0])
    // Gaps, and who is in them.
    const peep = (y: number, h: number, c: RGB, squint = false) => { p.poly([[CX - 22, y], [CX - 6, y - h], [CX + 9, y - h * 0.8], [CX + 9, y + h * 0.8], [CX - 6, y + h]], coat[0]); p.poly([[CX - 20, y], [CX - 6, y - h + 1.5], [CX + 8, y - h * 0.7], [CX + 8, y + h * 0.7], [CX - 6, y + h - 1.5]], hex('#17131f')); for (const x of [CX - 9, CX + 2]) { p.ellipse(x, y, 3.6, squint ? 1.8 : 3.2, c); p.ellipse(x + 0.6, y, 1.4, squint ? 1.4 : 2, INK); p.set(x - 0.5, y - 1, CREAM) } }
    peep(76, 9, hex('#ffe24a')); peep(148, 9, hex('#a6e070'), true)
    for (const y of [58, 94, 130, 166]) for (const x of [CX - 16, CX + 24]) piece(p, q => { q.ellipse(x, y, 5, 5, hex('#5a3a22')); q.ellipse(x - 0.5, y - 0.5, 3.8, 3.8, hex('#7a5232')); for (const [u, v] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) q.set(x + u, y + v, INK) })
    // Lapels, turned up against questions.
    piece(p, q => { q.poly([[CX - 8, -2], [CX + 10, 42], [CX - 24, 34], [CX - 42, 22], [CX - 34, 16], [CX - 46, -2]], (x, y) => ((x + y * 2) % 23 < 1 ? coat[1] : coat[2])); q.poly([[CX + 14, -2], [CX + 10, 42], [CX + 34, 32], [CX + 46, 20], [CX + 38, 15], [CX + 48, -2]], (x, y) => ((x * 2 - y) % 25 === 0 ? coat[0] : coat[1])); q.poly([[CX - 8, -2], [CX + 14, -2], [CX + 9, 26]], CREAM); q.poly([[CX, -2], [CX + 8, -2], [CX + 10, 22], [CX + 6, 28], [CX + 2, 20]], (x, y) => ((x + y) % 6 < 2 ? hex('#e8b13f') : hex('#a83a4a'))) })
    piece(p, q => { q.rect(-2, 104, W + 4, 13, (_x, y) => (y < 106 ? coat[2] : y > 114 ? coat[0] : coat[1])); q.rect(CX - 6, 101, 20, 19, hex('#d8a83a')); q.rect(CX - 2, 105, 12, 11, coat[1]); q.rect(CX + 2, 109, 10, 3, hex('#f6dc8a')); for (const x of [16, 104]) q.rect(x, 100, 6, 21, coat[2]) })
    // The pockets: one has a tail in it, and one a ticket for the bins.
    for (const x of [8, 90]) piece(p, q => { q.poly([[x, 132], [x + 27, 128], [x + 27, 137], [x, 141]], coat[2]) })
    piece(p, q => { const c = curve([[20, 131], [16, 122], [22, 112], [14, 100], [18, 88]], 0.5); c.forEach(([x, y], i) => q.ellipse(x, y, 5.5 - (i / c.length) * 2, 5.5 - (i / c.length) * 2, Math.floor(i / 11) % 2 ? hex('#3c3848') : hex('#a8a3b4'))) }); piece(p, q => q.poly([[8, 134], [35, 130], [35, 137], [8, 141]], coat[2]))
    piece(p, q => { q.poly([[98, 119], [111, 117], [113, 131], [100, 133]], CREAM); q.rect(101, 122, 9, 1, hex('#8a8494')); q.rect(102, 125, 7, 1, hex('#8a8494')) }); piece(p, q => q.poly([[90, 132], [117, 128], [117, 135], [90, 139]], coat[2]))
    done(p)
  } },

  { key: 'backSea', name: 'A Perfectly Quiet Sea', price: 120, from: 'set', blurb: 'Look for the boat. The other thing has already found it.', paint(p) {
    const navy = hex('#16305a'), blue = hex('#2a5a92'), mid = hex('#4f8fb8'), pale = hex('#bfe0e4'), foam = hex('#f3f2e2')
    const q = new Pixels(W, H); q.rect(0, 0, W, H, navy)
    const scale = (x: number, y: number, eye: boolean) => { for (const [r, f] of [[12.5, pale], [11.3, navy], [9.4, blue], [6.6, navy], [5, mid], [2.4, navy]] as [number, RGB][]) q.ellipse(x, y, r, r, f); if (eye) { q.ellipse(x, y - 4, 8.5, 6.5, hex('#ffe24a')); q.ellipse(x, y - 5.5, 6, 4, hex('#fff2a0')); q.ellipse(x, y - 4, 1.8, 6, INK); q.rect(x - 4, y - 8, 2, 2, CREAM) } }
    for (let j = 0; j < 34; j++) for (let i = -1; i < 7; i++) { const x = CX + (i - 2.5) * 24 + (j % 2 ? 12 : 0), y = -2 + j * 6; scale(x, y, j === 22 && (i === 3 || i === 4)); if (j === 10 && i === 2) piece(q, a => { a.poly([[x - 14, y - 10], [x + 14, y - 10], [x + 8, y], [x - 8, y]], CREAM); a.poly([[x - 1, y - 27], [x + 10, y - 11], [x - 1, y - 11]], hex('#d8cdb4')); a.poly([[x - 1, y - 27], [x - 1, y - 11], [x - 10, y - 11]], foam); a.poly([[x - 1, y - 30], [x + 7, y - 27], [x - 1, y - 24]], hex('#d8483f')); a.rect(x - 11, y - 7, 22, 2, hex('#d8483f')) }) }
    card(p, navy, foam, (x, y) => under(q, x, y)); done(p)
  } },

  { key: 'backCrayon', name: 'By a Grandchild, Aged Four', price: 50, from: 'guardian', blurb: 'Nana kept it on the big rock for years. It\u2019s a horse. It\u2019s you on a horse.', paint(p) {
    all(p, hex('#fbf6e8')); const r = rng(31)
    // Wax: a fat line that skips where the paper has teeth.
    const wax = (pts: Pt[], f: RGB, w = 2) => { for (const [x, y] of curve(pts, 0.5)) for (let i = 0; i < w * 3; i++) { const u = x + (r() - 0.5) * w * 1.6, v = y + (r() - 0.5) * w * 1.6; if (hash2(Math.floor(u), Math.floor(v), 9) > 0.18) p.set(u, v, r() > 0.75 ? lit(f, 1.2) : f) } }
    const scribble = (x0: number, y0: number, x1: number, y1: number, f: RGB, gap = 3) => { for (let y = y0; y < y1; y += gap) wax([[x0 + r() * 3, y + r() * 2], [x1 - r() * 3, y + gap * 0.5 + r() * 2]], f, 1.6) }
    const blue = hex('#4a86c8'), green = hex('#55a04e'), brown = hex('#96603a'), red = hex('#d84a3f'), yellow = hex('#f0b92e'), black = hex('#3a3440'), pink = hex('#ee8fa8')
    scribble(2, 5, W - 2, 22, blue, 4); scribble(2, 150, W - 2, 172, green, 3.4); for (let x = 6; x < W - 4; x += 7) wax([[x, 152], [x + 2, 143 + r() * 4]], green, 1.4)
    for (let k = 0; k < 6; k++) wax([[8, 34 - k * 3], [16 + k * 2, 32 - k], [26 - k * 2, 14 + k]], yellow, 2.4); for (let i = 0; i < 6; i++) { const a = -0.1 + i * 0.34; wax([[14 + Math.cos(a) * 20, 22 + Math.sin(a) * 20], [14 + Math.cos(a) * 32, 22 + Math.sin(a) * 32]], yellow, 1.8) }
    // The horse. It has the right number of legs, if one counts the tail.
    scribble(38, 98, 92, 120, brown, 3); wax([[36, 98], [62, 94], [92, 97], [95, 110], [90, 122], [60, 124], [38, 121], [34, 108], [36, 98]], brown, 2.4); for (const x of [40, 52, 66, 78, 89]) wax([[x, 122], [x + r() * 3 - 1, 136], [x, 149]], brown, 2.4)
    wax([[90, 100], [98, 86], [102, 78]], brown, 5); wax([[98, 74], [110, 72], [118, 80], [112, 88], [100, 87], [97, 78], [98, 74]], brown, 2.4); scribble(100, 76, 115, 86, brown, 3); wax([[99, 73], [98, 65]], brown); wax([[105, 72], [106, 64]], brown); for (let i = 0; i < 6; i++) wax([[96 - i * 1.6, 76 + i * 4], [89 - i * 1.6, 75 + i * 4 + r() * 4]], black, 1.4); wax([[35, 102], [22, 108], [18, 122]], black, 2); wax([[35, 103], [25, 113], [24, 124]], black, 1.6)
    p.ellipse(107, 78, 3.4, 3.4, hex('#ffffff')); p.ellipse(108, 78, 1.8, 1.8, black); wax([[108, 85], [113, 86], [116, 83]], black, 1)
    // You, with a card.
    wax([[62, 96], [62, 82], [62, 70]], red, 2.6); wax([[62, 90], [54, 97], [55, 106]], blue, 2.4); wax([[62, 78], [50, 72], [43, 66]], pink, 1.8); wax([[62, 78], [72, 76], [79, 70]], pink, 1.8); for (const k of [8, 7]) wax([[62 - k, 61], [62, 61 - k], [62 + k, 61], [62, 61 + k], [62 - k, 61]], black, 1.2); p.rect(58, 58, 2, 3, black); p.rect(65, 58, 2, 3, black); wax([[57, 63], [62, 67], [67, 63]], red, 1.2); for (let i = 0; i < 6; i++) wax([[55 + i * 3, 54], [53 + i * 3.6, 47]], yellow, 1.4)
    wax([[74, 54], [87, 52], [89, 70], [76, 72], [74, 54]], black, 1.4); wax([[79, 60], [84, 66]], red, 1.6); wax([[84, 59], [79, 66]], red, 1.6)
    // A magnet, and tape, and a grade.
    wax([[34, 34], [39, 42]], black, 1.5); wax([[45, 33], [39, 43], [36, 52]], black, 1.5); wax([[53, 38], [48, 43], [52, 49], [57, 44], [53, 38]], black, 1.5); wax([[62, 36], [62, 45], [67, 47], [70, 36]], black, 1.5); piece(p, q => { q.poly([[50, -2], [78, -2], [76, 9], [52, 9]], hex('#e8dcae')) }, 0.8); star(p, 106, 34, 1, yellow); piece(p, q => { const s: Pt[] = []; for (let i = 0; i < 10; i++) { const a = -Math.PI / 2 + (i / 10) * TAU, R = i % 2 ? 5 : 12; s.push([106 + Math.cos(a) * R, 36 + Math.sin(a) * R]) } q.poly(s, (x, y) => (x + y < 138 ? hex('#ffe27a') : yellow)) })
    frame(p, 0, 0, W, H, hex('#d9cdb0')); done(p)
  } },

  { key: 'backWorks', name: 'The Quiet Works', price: 300, from: 'guardian', blurb: 'Rex Tacet\u2019s own stomach, through the glass. It\u2019s ticking about you.', paint(p) {
    const brass = colors('5a3d1c 8f6428 c08c38 e4b85a f8e09c'), plate = colors('8c6a3a a57f46 b98f52'), dark = colors('121c24 1a2a32 233842')
    all(p, (x, y) => ramp(plate, cloudy(x, y, 40, 4) * 0.9 + 0.02, x, y, 0.4))
    frame(p, 0, 0, W, H, brass[0], 2); frame(p, 4, 4, W - 8, H - 8, brass[1]); frame(p, 5, 5, W - 8, H - 8, brass[3]); for (const [x, y] of [[11, 11], [CX, 11], [W - 12, 11], [11, 40], [W - 12, 40]]) { p.ellipse(x, y, 3.5, 3.5, brass[0]); p.ellipse(x - 0.4, y - 0.4, 2.6, 2.6, brass[3]); p.line(x - 1, y + 1, x + 1, y - 1, brass[1]) }
    for (const y of [26]) { p.rect(24, y, W - 48, 9, brass[0]); p.rect(25, y + 1, W - 50, 7, brass[3]); centered(p, 'DO NOT LISTEN', CX, y + 2, brass[0]) }
    turned(p)
    p.ellipse(CX, CY, 55, 55, brass[0]); p.ellipse(CX, CY, 53.5, 53.5, (x, y) => ((x - CX) + (y - CY) * 1.5 < -30 ? brass[4] : (x - CX) + (y - CY) * 1.5 < 20 ? brass[3] : brass[2])); p.ellipse(CX, CY, 47, 47, brass[0]); for (let i = 0; i < 12; i++) { const a = ((i + 0.5) / 12) * TAU; p.ellipse(CX + Math.cos(a) * 50.2, CY + Math.sin(a) * 50.2, 2, 2, brass[1]); p.set(CX + Math.cos(a) * 50.2 - 1, CY + Math.sin(a) * 50.2 - 1, brass[4]) }
    const inside = new Pixels(W, H); inside.ellipse(CX, CY, 45.5, 45.5, (x, y) => ramp(dark, 1 - Math.hypot(x - CX, y - CY) / 50, x, y, 0.5))
    const gear = (cx: number, cy: number, r: number, n: number, [, lo, mid, hi]: RGB[], turn = 0, spokes = 5) => { const g = new Pixels(W, H); g.rect(0, 0, W, H, (x, y) => { const u = x + 0.5 - cx, v = y + 0.5 - cy, d = Math.hypot(u, v), a = Math.atan2(v, u) + turn, t = Math.cos(a * n), R = r + (t > 0.1 ? 2.4 : -0.6); if (d > R) return null; const s = ((a / TAU) * spokes + 10) % 1, hole = d < r * 0.72 && d > r * 0.34 && Math.abs(s - 0.5) < 0.36 - 0.6 / d; if (hole || d < r * 0.12) return null; const l = (u + v * 1.4) / r; return d > r * 0.72 && d < r * 0.8 ? lo : l < -0.7 ? hi : l > 0.8 ? lo : mid }); g.outline(0.2); for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (g.solid(x, y) && inside.solid(x, y)) inside.set(x, y, under(g, x, y)) }
    const steel = colors('1a2028 6a7684 9fabb8 dbe4ea'), copper = colors('2a1410 8a4228 c4683c f0a070'), gold = [INK, brass[2], brass[3], brass[4]]
    gear(CX + 27, CY - 27, 19, 14, copper, 0.2, 6); gear(CX - 30, CY + 24, 22, 16, steel, 0, 4); gear(CX - 12, CY - 12, 25, 20, gold, 0.1); gear(CX + 24, CY + 18, 18, 14, gold, 0.3, 4); gear(CX - 34, CY - 32, 10, 9, steel, 0.3, 3); gear(CX + 4, CY + 38, 10, 9, copper, 0, 3); gear(CX + 41, CY - 3, 7, 7, steel, 0.4, 3)
    for (const [x, y, r] of [[-12, -12, 4], [24, 18, 3.4], [27, -27, 3], [-30, 24, 3]]) { inside.ellipse(CX + x, CY + y, r, r, hex('#7a1f2c')); inside.ellipse(CX + x - 0.5, CY + y - 0.5, r - 1, r - 1, hex('#d8485a')); inside.set(CX + x - 1.5, CY + y - 1.5, CREAM) }
    stamp(p, inside, 0, 0); for (let t = 0; t < 1; t += 0.004) for (const [R, w] of [[40, 3], [34, 1]]) { const a = Math.PI + 0.35 + t * 0.9; for (let k = 0; k < w; k++) { const x = CX + Math.cos(a) * (R - k), y = CY + Math.sin(a) * (R - k); p.set(x, y, mix(under(inside, x, y), hex('#dff4f0'), 0.16)) } }
    done(p)
  } },

  { key: 'backHares', name: 'Three Hares, Three Ears', price: 260, from: 'draft', blurb: 'Each has two. We\u2019ve been over it with a pencil. Each has two.', paint(p) {
    const plum = colors('3a2347 452a54 513262'), gold = hex('#dcae52'), hue = colors('e9dcc0 d98a5a 9fb4c8')
    card(p, hex('#2a1836'), gold, (x, y) => ramp(plum, 1.1 - Math.hypot(x - CX, y - CY) / 95, x, y, 0.4))
    // Flowering stems up the corners.
    const stem = (pts: Pt[]) => { const c = curve(pts, 0.6); c.forEach(([x, y]) => p.set(x, y, hex('#8a9a5a'))); for (let i = 8; i < c.length - 4; i += 13) { const [u, v] = along(c, i), s = (i % 2 ? 1 : -1); leaf(p, c[i][0], c[i][1], Math.atan2(v, u) + s * 0.9, 7, 2.2, hex('#7f9450')) } const [x, y] = c[c.length - 1]; for (let i = 0; i < 6; i++) p.ellipse(x + Math.cos((i / 6) * TAU) * 3.2, y + Math.sin((i / 6) * TAU) * 3.2, 2.1, 2.1, i % 2 ? hex('#e58aa8') : hex('#f3b4c4')); p.ellipse(x, y, 1.8, 1.8, gold) }
    stem([[63, 12], [44, 18], [30, 15], [18, 20]]); stem([[62, 12], [80, 20], [94, 14], [108, 20]]); stem([[12, 46], [16, 36], [28, 34], [34, 27]]); stem([[114, 46], [109, 36], [98, 34], [92, 27]]); turned(p)
    for (const [r, f] of [[52, gold], [50, hex('#2a1836')]] as [number, RGB][]) p.ellipse(CX, CY, r, r, f); p.ellipse(CX, CY, 48.5, 48.5, (x, y) => ramp(colors('24406a 2c4f7c 365e8e'), 1.1 - Math.hypot(x - CX, y - CY) / 58, x, y, 0.4))
    for (let i = 0; i < 36; i++) { const a = (i / 36) * TAU; p.ellipse(CX + Math.cos(a) * 51, CY + Math.sin(a) * 51, i % 3 ? 0.8 : 1.6, i % 3 ? 0.8 : 1.6, i % 3 ? hex('#8a6a34') : CREAM) }
    // All three run the same way round, noses to scuts; each ear belongs to two.
    const ring: Pt[] = [0, 1, 2].map(k => { const a = -1.3 + (k / 3) * TAU; return [CX + Math.cos(a) * 25, CY + Math.sin(a) * 25] })
    piece(p, q => { for (let k = 0; k < 3; k++) { const a = ring[k], b = ring[(k + 1) % 3], c = curve([a, [(a[0] + b[0]) / 2 + ((a[0] + b[0]) / 2 - CX) * 0.12, (a[1] + b[1]) / 2 + ((a[1] + b[1]) / 2 - CY) * 0.12], b], 0.4); for (const [grow, f] of [[1.2, hex('#cdb98e')], [0, CREAM], [-1.7, hex('#ee9fb4')]] as [number, RGB][]) c.forEach(([x, y], i) => { const w = 1.4 + 3 * Math.sin((Math.PI * i) / c.length) + grow; if (w > 0.5) q.ellipse(x, y, w, w, f) }) } }, 0.15)
    for (let k = 0; k < 3; k++) {
      const a = (k / 3) * TAU, T = ([x, y]: Pt): Pt => [CX + x * Math.cos(a) - y * Math.sin(a), CY + x * Math.sin(a) + y * Math.cos(a)], f = hue[k], shades = [lit(f, 0.6), lit(f, 0.76), f, lit(f, 1.25)]
      piece(p, q => {
        const part = (pts: Pt[], r0: number, r1: number, s = shades) => limb(q, curve(pts, 0.5).map(T), r0, r1, s)
        part([[-22, -31], [-30, -22], [-39, -21]], 3, 1.6); part([[-24, -30], [-34, -27], [-41, -14]], 2.8, 1.6); part([[4, -30], [14, -33], [23, -29]], 2.6, 1.5); part([[5, -31], [14, -37], [24, -35]], 2.4, 1.5)
        part([[-23, -32], [-10, -37], [3, -32]], 8, 6.5); part([[2, -32], [8, -27], [11, -23]], 5.5, 4.6); part([[10, -23], [16, -21]], 5, 3); part([[-30, -36], [-31, -38]], 3, 2.6, [CREAM, CREAM, CREAM, CREAM])
        const [ex, ey] = T([12, -24]); q.rect(ex - 1, ey - 1, 2, 2, INK); const [nx, ny] = T([18.5, -20]); q.rect(nx - 0.5, ny - 0.5, 1, 1, hex('#c8505a'))
      }, 0.15)
    }
    done(p)
  } },
]
