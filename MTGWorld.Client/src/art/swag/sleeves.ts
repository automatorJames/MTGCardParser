import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { hash2 } from '../../world/rng.ts'
import { all, along, clamp, cloudy, colors, curve, frame, leaf, limb, piece, ramp, rounded, SIZES, star, strewn, type Swag, TAU, tint, under, weave } from './kit.ts'

// Sleeves, painted whole, as they look from behind. From the front one sees the card, and eight pixels of this all round it: openSleeve cuts the window.

const [W, H] = SIZES.sleeves, CX = W / 2, CY = H / 2, IN = 8, INK = hex('#1c1526'), CREAM = hex('#f7eed8')
/** How far in from the nearest edge. */
const deep = (x: number, y: number) => Math.min(x, y, W - 1 - x, H - 1 - y)

/** The front of a sleeve: the same, with a window where the card shows, and a gleam across it. */
export function openSleeve(s: Pixels): Pixels {
  const p = new Pixels(W, H); p.data.set(s.data)
  for (let y = IN; y < H - IN; y++) for (let x = IN; x < W - IN; x++) { const g = x + y * 0.6; p.set(x, y, [255, 255, 255], (g > 52 && g < 62) || (g > 66 && g < 69) ? 34 : 0) }
  frame(p, IN - 1, IN - 1, W - IN * 2 + 2, H - IN * 2 + 2, tint(p, INK, 0.45))
  return p
}
/** Light along the upper and left edge, shade along the others, and round corners: what makes it plastic. */
const pressed = (p: Pixels) => { frame(p, 0, 0, W, H, (x, y) => (x + y < 1 || x === 0 || y === 0 ? lit(under(p, x, y), 1.35) : lit(under(p, x, y), 0.6))); rounded(p, 6) }

/** One color, with a grain, and the mark of its land pressed into the back. */
const plain = (key: string, name: string, price: number, blurb: string, color: string, mark: (x: number, y: number) => boolean): Swag => ({ key, name, price, from: 'shop', blurb, paint(p) {
  const f = hex(color), lo = lit(f, 0.9), hi = lit(f, 1.1), dark = lit(f, 0.76)
  all(p, (x, y) => { const d = deep(x, y); return d === IN - 2 ? dark : d === IN - 1 ? hi : (x + y * 2) % 4 === 0 ? lo : f })
  const on = (x: number, y: number) => mark(x - CX + 0.5, y - CY + 0.5)
  for (let y = CY - 34; y < CY + 34; y++) for (let x = CX - 34; x < CX + 34; x++) if (on(x, y)) p.set(x, y, !on(x - 1, y) || !on(x, y - 1) ? dark : !on(x + 1, y) || !on(x, y + 1) ? hi : lo)
  pressed(p)
} })

export const SLEEVES: Swag[] = [
  plain('slvDawn', 'Dawn White', 12, 'White, for one hour. After that they\u2019re cream.', '#ece4cf', (x, y) => { const d = Math.hypot(x, y), a = Math.atan2(y, x); return d < 11 || (d > 14 && d < 25 && Math.abs(((a / TAU) * 12 + 12) % 1 - 0.5) < 0.24 * (1 - (d - 14) / 13)) }),
  plain('slvTide', 'Tide Blue', 12, 'Waterproof. It\u2019s the least a blue sleeve can do.', '#3f7fb8', (x, y) => Math.abs(x) < 24 && [-12, 0, 12].some(k => { const e = y - k - Math.sin(x / 5.1) * 3.4; return e > 0 && e < 5 })),
  plain('slvBone', 'Bone Keep Black', 12, 'Goes with everything, sooner or later.', '#3f3a4a', (x, y) => (Math.hypot(x / 1.1, y + 4) < 17 || (Math.abs(x) < 10 && y > 8 && y < 20 && Math.floor(x + 20) % 5 > 0)) && Math.hypot(Math.abs(x) - 7.5, y + 3) > 5 && !(Math.abs(x) < 2.4 && y > 3 && y < 8)),
  plain('slvCinder', 'Cinder Red', 12, 'Warm to the touch. That isn\u2019t the plastic.', '#b8443a', (x, y) => { const t = (y + 26) / 48; if (t < 0 || t > 1) return false; const w = 17 * Math.pow(Math.sin(Math.PI * Math.pow(t, 1.6)), 0.8), s = Math.sin(y / 5) * 4 * (1 - t); return Math.abs(x - s) < w && Math.hypot((x + 1) / 0.7, y - 13) > 9 }),
  plain('slvRoot', 'Rootwood Green', 12, 'A shade that the forest has agreed to lend.', '#4a8a50', (x, y) => { const u = (x + y) * 0.707, v = (x - y) * 0.707, t = (u + 26) / 48; return t > 0 && t < 1 ? Math.abs(v) < 14 * Math.sin(Math.PI * Math.pow(t, 0.8)) && Math.abs(v) > 0.9 && Math.abs((u - Math.abs(v)) % 9) > 1.2 : u > 0 && u < 32 && Math.abs(v) < 1.6 }),
  plain('slvQuiet', 'Quiet Gray', 12, 'Makes no sound when shuffled. One checks, and it\u2019s still there.', '#8f98a4', (x, y) => { const d = Math.hypot(x, y), a = Math.atan2(y, x); return d > 7 && d < 18 + (Math.cos(a * 10) > 0 ? 6 : 0) }),

  { key: 'slvLinen', name: 'Sunday Linen', price: 60, from: 'shop', blurb: 'Hand-stitched. Not to be used on Sundays.', paint(p) {
    const red = hex('#c8463f'), blue = hex('#3f6f9f'), green = hex('#5f8f52'); all(p, (x, y) => (weave(x, y) < 0.28 ? hex('#dccfae') : (x + y) % 2 ? hex('#efe6cf') : hex('#e9dec3')))
    // Everything is worked in little crosses, two pixels to a stitch.
    const st = (i: number, j: number, f: RGB) => { p.rect(i * 2, j * 2, 2, 2, f); p.set(i * 2 + 1, j * 2, lit(f, 1.2)) }, w = W / 2, h = H / 2
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const d = Math.min(i, j, w - 1 - i, h - 1 - j), s = d === Math.min(j, h - 1 - j) ? i - w / 2 : j - h / 2, k = ((Math.floor(s) % 8) + 8) % 8, z = Math.abs(k - 4); if (d === 0) st(i, j, blue); else if (d === 1 + Math.round(z / 2)) st(i, j, red); else if (d === 1 && z === 4) st(i, j, green); else if (d === 5 && k % 2 === 0) st(i, j, blue) }
    const sprig = ['..R.R..', '.RRRRR.', '.RRYRR.', '..RRR..', '...G...', '.G.G.G.', '..GGG..', '...G...'], bird = ['..BB...', '.BKB...', 'YBBBB..', '..BBBBB', '..BBB.B', '...Y...'], hue: Record<string, RGB> = { R: red, G: green, Y: hex('#e0a83a'), B: blue, K: INK }
    const sew = (rows: string[], x: number, y: number, flip = false) => rows.forEach((r, j) => [...r].forEach((c, i) => { if (hue[c]) st(x + (flip ? r.length - 1 - i : i), y + j, hue[c]) }))
    for (const [x, y] of [[14, 14], [50, 14], [32, 26], [14, 38], [50, 38], [14, 62], [50, 62], [32, 72], [14, 78], [50, 78]]) sew(sprig, x, y); sew(bird, 24, 47); sew(bird, 40, 47, true); sew(['R.R', 'RRR', '.R.'], 34, 46); pressed(p)
  } },
  { key: 'slvScales', name: 'Shed by a Dragon', price: 180, from: 'bounty', blurb: 'She was finished with it. That\u2019s what we\u2019ll say if she asks.', paint(p) {
    const cols = colors('0f3a44 176070 1f8a86 4fb89a a6e0b0'); all(p, cols[0])
    for (let j = 27; j >= -1; j--) for (let i = -1; i < 13; i++) { const x = i * 12 + (j % 2 ? 6 : 0), y = j * 8, t = clamp(cloudy(x, y, 60, 6) * 1.5 - 0.3), n = 1 + Math.round(t * 2); p.ellipse(x, y, 7.5, 9.5, cols[0]); p.ellipse(x, y, 6.5, 8.5, (u, v) => { const k = (v - y) / 8.5; return Math.abs(u + 0.5 - x) < 0.8 && k < 0.5 ? cols[Math.min(4, n + 1)] : k > 0.72 ? cols[Math.min(4, n + 1)] : u - x > 2 + k * -3 ? cols[n - 1 || 1] : cols[n] }) }
    frame(p, 0, 0, W, H, hex('#7a5a22'), 3); frame(p, 1, 1, W - 2, H - 2, hex('#e0b048')); frame(p, IN - 3, IN - 3, W - IN * 2 + 6, H - IN * 2 + 6, cols[0]); frame(p, IN - 2, IN - 2, W - IN * 2 + 4, H - IN * 2 + 4, hex('#e0b048'), 1)
    pressed(p)
  } },
  { key: 'slvStars', name: 'Swept Up After Night', price: 140, from: 'night', blurb: 'Stars fall behind things. One only has to move the hills.', paint(p) {
    const sky = colors('0f1236 1c1f58 38307c 6a4796 a8609c e08a9a'); all(p, (x, y) => ramp(sky, Math.pow(y / H, 1.3) * 0.95 + (cloudy(x, y, 34, 5) - 0.5) * 0.3, x, y, 0.6))
    for (const [x, y] of strewn(8, 150, W, H, 7)) { const h = hash2(x, y); star(p, x, y, h > 0.93 ? 2 : h > 0.75 ? 1 : 0, h > 0.5 ? CREAM : hex('#c8c0f0'), hex('#8f86cc')) }
    // The border is where they were swept to.
    for (let i = 0; i < 560; i++) { const s = hash2(i, 1) * 2 * (W + H), d = Math.floor(Math.pow(hash2(i, 2), 1.7) * 6), [x, y] = s < W ? [s, d] : s < W + H ? [W - 1 - d, s - W] : s < 2 * W + H ? [s - W - H, H - 1 - d] : [d, s - 2 * W - H]; p.set(x, y, hash2(i, 3) > 0.7 ? hex('#ffffff') : hash2(i, 4) > 0.5 ? hex('#ffe39a') : hex('#f4b860')) }
    for (let k = 0; k < 13; k++) { const x = 5 + k * 11, y = k % 2 ? 4 : 5; star(p, x, y, 2, hex('#ffffff'), hex('#ffe39a')); star(p, x, H - 1 - y, 2, hex('#ffffff'), hex('#ffe39a')) } for (let k = 1; k < 16; k++) { const y = 5 + k * 12, x = k % 2 ? 3 : 4; star(p, x, y, 2, hex('#ffffff'), hex('#ffe39a')); star(p, W - 1 - x, y, 2, hex('#ffffff'), hex('#ffe39a')) }
    curve([[30, 60], [58, 84], [98, 96]], 0.4).forEach(([x, y], i, c) => { if (weave(x, y) < i / c.length) p.rect(x, y, 1 + i / c.length * 2, 1 + i / c.length * 2, i > c.length * 0.8 ? CREAM : hex('#ffe39a')) }); star(p, 100, 97, 6, hex('#ffffff'), hex('#ffe39a')); p.ellipse(100.5, 97.5, 2.5, 2.5, hex('#ffffff')); pressed(p)
  } },
  { key: 'slvIvy', name: 'Overnight Ivy', price: 110, from: 'draft', blurb: 'It was a bare frame when you went to bed. Shuffle often.', paint(p) {
    const wood = colors('4a3424 5c422c 705238 866646'); all(p, (x, y) => { const g = Math.sin(x / 2.6 + Math.sin(y / 22) * 2.4 + cloudy(x, y / 4, 14, 3) * 5); return deep(x, y) < IN ? ramp(wood, 0.55 + g * 0.35, x, y, 0.4) : ramp(wood.slice(0, 3), 0.35 + g * 0.22, x, y, 0.4) })
    const vine = (pts: [number, number][], seed: number, gap = 8) => { const c = curve(pts, 0.6); limb(p, c, 1.2, 0.8, colors('22361c 355a2c 4f7a35 6c9a48')); piece(p, q => { for (let i = 3, k = 0; i < c.length; i += gap, k++) { const [u, v] = along(c, i), h = hash2(k, seed); leaf(q, c[i][0], c[i][1], Math.atan2(v, u) + (k % 2 ? 1 : -1) * (0.7 + h * 0.7), 6 + h * 4, 2.6 + h, h > 0.55 ? hex('#6cab48') : h > 0.2 ? hex('#4f8f3c') : hex('#8fc45a')) } }) }
    const wob = (n: number, f: (t: number, s: number) => [number, number]) => Array.from({ length: n + 1 }, (_, i) => f(i / n, i % 2 ? 1.6 : -1.6))
    vine(wob(12, (t, s) => [4 + t * (W - 8), 4 + s]), 1); vine(wob(16, (t, s) => [W - 5 + s, 4 + t * (H - 8)]), 2); vine(wob(12, (t, s) => [W - 4 - t * (W - 8), H - 5 + s]), 3); vine(wob(16, (t, s) => [4 + s, H - 4 - t * (H - 8)]), 4)
    vine([[6, 150], [30, 140], [40, 112], [64, 104], [72, 78], [100, 70], [110, 44], [136, 40]], 5, 9); vine([[64, 104], [88, 116], [96, 140], [120, 150]], 6, 9); vine([[72, 78], [50, 66], [46, 40], [28, 30]], 7, 9)
    piece(p, q => { for (const [x, y] of [[8, 8], [W - 9, H - 10], [W - 9, 60], [9, 120], [84, 74], [96, 138], [44, 44]]) { for (let i = 0; i < 5; i++) q.ellipse(x + Math.cos((i / 5) * TAU) * 2.6, y + Math.sin((i / 5) * TAU) * 2.6, 2, 2, CREAM); q.ellipse(x, y, 1.5, 1.5, hex('#f0b93a')) } }); pressed(p)
  } },
  { key: 'slvLace', name: 'Mrs. Dimity\u2019s Best Lace', price: 160, from: 'night', blurb: 'She\u2019d want you to have it. She was asleep, but we asked.', paint(p) {
    const cloth = hex('#4a2340'), low = hex('#40203a'), lace = hex('#f6ecdf'), dim = hex('#cdb6bd'); all(p, (x, y) => ((x + y) % 6 < 3 === (x - y + 600) % 6 < 3 ? low : cloth))
    // Scallops round the edge, with holes in them, and a doily.
    const scallop = (x: number, y: number) => { p.ellipse(x, y, 7.5, 7.5, dim); p.ellipse(x, y, 6.8, 6.8, lace); p.ellipse(x, y, 4.8, 4.8, cloth); for (let i = 0; i < 6; i++) { const a = (i / 6) * TAU; p.line(x, y, x + Math.cos(a) * 5, y + Math.sin(a) * 5, dim) } p.ellipse(x, y, 1.6, 1.6, lace) }
    for (let i = 0; i <= 14; i++) { const x = i * ((W - 1) / 14); scallop(x, 0.5); scallop(x, H - 0.5) } for (let i = 1; i < 19; i++) { const y = i * ((H - 1) / 19); scallop(0.5, y); scallop(W - 0.5, y) } frame(p, 0, 0, W, H, lace, 2)
    all(p, (x, y) => {
      const u = x + 0.5 - CX, v = y + 0.5 - CY, d = Math.hypot(u, v), a = (Math.atan2(v, u) / TAU + 1) % 1, k = (n: number) => Math.abs(((a * n) % 1) - 0.5) * 2, rim = 44 + Math.sqrt(1 - Math.pow(k(16), 2)) * 5
      if (d > rim) return null; const s = (x + y) % 2 ? lace : lit(lace, 0.95)
      if (d > rim - 2) return s; if (d > 43 && d < 45) return s; if (d > 39 && k(48) < 0.5) return s; if (d > 37 && d <= 39) return s
      if (d > 20 && d <= 37) { const p8 = k(8), w = Math.sin(((d - 20) / 17) * Math.PI); return p8 < w * 0.72 ? (p8 < 0.09 || p8 > w * 0.72 - 0.14 ? s : (x + y) % 3 ? s : null) : (x * 3 + y) % 7 === 0 || (x - y * 3 + 900) % 7 === 0 ? dim : null }
      if (d > 18) return s; if (d > 8) return k(12) < 0.45 ? s : null; return d > 6 ? s : d < 3 ? s : null
    }); pressed(p)
  } },
  { key: 'slvGlass', name: 'Chapel Window, Reduced', price: 220, from: 'bounty', blurb: 'From a chapel that was also reduced. A giant sat down.', paint(p) {
    const lead = hex('#1e1a28'), panes = colors('c8463a e07b3a e8b83f 4f9a5a 2f8f9a 3a5fae 7a4a9a c85a8a'), pts = strewn(14, 62, W, H, 17), rose = 40
    all(p, (x, y) => {
      const d0 = deep(x, y); if (d0 < IN) { const s = d0 === Math.min(y, H - 1 - y) ? x : y + 5, n = Math.floor(s / 12); if (d0 < 1 || d0 >= IN - 1 || s % 12 < 1) return lead; const f = panes[(n * 3 + (y > CY ? 1 : 0) + (x > CX ? 2 : 0)) % 8]; return d0 < 3 ? lit(f, 1.35) : (s % 12) > 8 ? lit(f, 0.82) : f }
      const u = x + 0.5 - CX, v = y + 0.5 - CY, d = Math.hypot(u, v), light = 1.18 - clamp((x + y) / 420) * 0.5
      if (d < rose) { const n = d > 25 ? 16 : d > 9 ? 8 : 1, t = ((Math.atan2(v, u) / TAU + 1) * n) % 1, k = Math.floor(((Math.atan2(v, u) / TAU + 1) * n) % n), e = Math.min(t, 1 - t) * (TAU / n) * d; if (Math.min(Math.abs(d - rose + 1), Math.abs(d - 25), Math.abs(d - 9)) < 1.1 || (n > 1 && e < 0.8)) return lead; const f = n === 1 ? hex('#fbe08c') : n === 8 ? panes[k % 2 ? 0 : 2] : panes[[5, 4, 6, 4][k % 4]]; return lit(f, light * (e < 2.4 ? 0.9 : 1.08)) }
      let a = 1e9, b = 1e9, n = 0; pts.forEach(([s, t], i) => { const r = Math.hypot(s - x, t - y); if (r < a) { b = a; a = r; n = i } else if (r < b) b = r }); if (b - a < 1.5 || d < rose + 1.5) return lead
      return lit(panes[Math.floor(hash2(n, 6) * 5) + 3] , light * (b - a < 4 ? 0.88 : hash2(x, y, 3) > 0.96 ? 1.2 : 1))
    }); pressed(p)
  } },
  { key: 'slvScarf', name: 'Four Hundred Yards of Scarf', price: 130, from: 'guardian', blurb: 'Nana measured your deck by eye. There\u2019s some left over.', paint(p) {
    const yarn = colors('d8483f f0b63c 4f9a6a 4a78b8 f3ead6 8f6fae')
    all(p, (x, y) => { const u = x % 6, side = u < 3 ? u : 5 - u, n = y - side + 3, row = Math.floor(n / 5), v = ((n % 5) + 5) % 5, edge = Math.floor(x / 6) < 1 || Math.floor((W - 1 - x) / 6) < 1, c = edge ? yarn[(Math.floor(row / 2) + 3) % 6] : yarn[Math.floor((row + 60) / 4) % 6], k = row % 4 === 3 && !edge && Math.floor(x / 6) % 2 ? yarn[(Math.floor((row + 60) / 4) + 1) % 6] : c; return v === 4 ? lit(k, 0.74) : u === 0 || u === 5 ? lit(k, 0.88) : v === 0 ? lit(k, 1.14) : k })
    // One of the grandchildren has been at it.
    piece(p, q => { const c = curve([[70, 96], [84, 90], [92, 102], [80, 110], [70, 100], [82, 84], [104, 92], [112, 118], [98, 140]], 0.5); c.forEach(([x, y]) => q.ellipse(x, y, 1.5, 1.5, yarn[0])) }); pressed(p)
  } },
  { key: 'slvMarble', name: 'Endpapers', price: 90, from: 'set', blurb: 'Out of a very old book, which now starts rather suddenly.', paint(p) {
    const ink = colors('1f3a5c f1e6cd b83f3a f1e6cd 2f6f74 e0ac48 1f3a5c f1e6cd d9786a')
    // Bands of color floated on water and drawn once through with a comb.
    p.rect(0, 0, W, H, (x, y) => { const c = ((x + 3) % 14) / 14, comb = Math.pow(Math.abs(c - 0.5) * 2, 1.6) * 15, w = (cloudy(x, y, 30, 4) - 0.5) * 26, t = (y + comb + w + 400) / 4.2, n = Math.floor(t), f = ink[n % ink.length]; return t - n < 0.2 ? mix(f, ink[(n + ink.length - 1) % ink.length], 0.45) : f })
    // Bound at the edges in red leather, with a gilt line.
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const d = deep(x, y), corner = Math.min(x, W - 1 - x) + Math.min(y, H - 1 - y) < 34; if (d < IN - 1 || corner) p.set(x, y, hash2(x, y, 5) > 0.8 ? hex('#6a1f28') : hex('#7d2832')); if (d === IN - 2 || (d >= IN - 2 && Math.min(x, W - 1 - x) + Math.min(y, H - 1 - y) === 32)) p.set(x, y, hex('#dcae52')); if (d === 2 && (x + y) % 4 < 2) p.set(x, y, hex('#b98a3a')) }
    for (const x of [13, W - 14]) for (const y of [13, H - 14]) { star(p, x, y, 2, hex('#f6dc94'), hex('#dcae52')) } pressed(p)
  } },
]
