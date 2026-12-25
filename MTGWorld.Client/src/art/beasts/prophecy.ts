import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, FLAME, GOLD, INK, IRON, legs, membrane, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  p.poly([[x0 + u, y0 + v], [x1 + u, y1 + v], [x1 - u, y1 - v], [x0 - u, y0 - v]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })
/** Something in front of what is painted already, with a dark edge where the two meet. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Points along a smooth curve with two handles. */
const curve = (a: Pt, b: Pt, c: Pt, d: Pt, n: number): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t; return [0, 1].map(k => u * u * u * a[k] + 3 * u * u * t * b[k] + 3 * u * t * t * c[k] + t * t * t * d[k]) as Pt })

const PAPER = hex('#f7e9c9'), CREASE = hex('#d3b98d'), FOLD = hex('#8d7860'), CHALK = hex('#a9cdf0'), AMBER = hex('#f28a1e')
/** A ruff folded out of paper: so many pleats around, light on one side and dark on the other, ending in points. */
const pleats = (p: Pixels, cx: number, cy: number, rx: number, ry: number, n: number, turn: number) => p.ellipse(cx, cy, rx, ry, (x, y) => {
  const u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, r = Math.hypot(u, v), f = ((Math.atan2(v, u) / (Math.PI * 2) + 1) * n + turn) % 1
  return r > 1 - Math.abs(f - 0.5) * 0.4 ? null : lit(f < 0.5 ? PAPER : FOLD, (r < 0.62 ? 0.78 : 1) * (v > 0.45 ? 0.88 : 1))
})
/** A leg of folded paper, creased down the middle, on a paw with claws as long as pencils. */
const folded = (p: Pixels, hip: Pt, knee: Pt, [x, y]: Pt, wide: number, k: number, side: boolean) => {
  bar(p, hip, knee, wide + 1, lit(CREASE, k)); bar(p, knee, [x, y - 2], wide, lit(CREASE, k)); p.line(hip[0] - 1, hip[1], knee[0] - 1, knee[1], lit(PAPER, k), 2); p.line(knee[0] - 1, knee[1], x - 1, y - 3, lit(PAPER, k), 2)
  p.poly([[x - wide / 2 - 1, y - 4], [x + wide / 2 + 1, y - 4], [x + wide / 2 + (side ? 3 : 2), y - 1], [x - wide / 2 - (side ? 0 : 2), y - 1]], lit(CREASE, k)); for (let i = 0; i < 3; i++) p.rect(x - wide / 2 + (side ? 1 : 0) + i * 2.4, y - 2, 1, 3, lit(PAPER, k))
}

const TEAL = hex('#3aa3ad'), SKY = hex('#8fe3d6'), DEEP = hex('#1e5a78'), SHELL = hex('#fbf3df')
/** The upper half of its egg, worn as a hat, cracked along the brim. */
const eggshell = (p: Pixels, x: number, y: number, r: number) => {
  p.ellipse(x, y, r, r + 1, (u, v) => (v > y - 1 + (Math.abs(Math.round(u - x) + 20) % 4 < 2 ? 1 : -1) ? null : u > x + r * 0.35 ? hex('#d8c9ac') : SHELL))
  for (const [u, v] of [[-3, -3], [1, -5], [3, -2]]) p.set(x + u, y + v, hex('#7fb6c4'))
}
/** The spikes at the end of its tail: a great one, and two that stand off from it. */
const spikes = (p: Pixels, x: number, y: number, a: number, len: number) => { for (const [d, k, w] of [[-0.8, 0.72, 2.6], [0.8, 0.72, 2.6], [0, 1.2, 3.4]]) { const u = x + Math.cos(a + d) * len * k, v = y - Math.sin(a + d) * len * k, c = Math.sin(a + d) * w, s = Math.cos(a + d) * w; p.poly([[x - c, y - s], [u, v], [x + c, y + s]], (m, n) => (Math.hypot(m - u, n - v) < len * k * 0.45 ? WHITE : (m - x) * c + (n - y) * s < 0 ? SKY : TEAL)); p.set(u, v, WHITE) } }

const SILK = hex('#2e293d'), SHEEN = hex('#544b70'), INDIGO = hex('#4549ad'), PALLID = hex('#f3e9ea'), HAFT = hex('#7a4a36')
/** Her scythe: a crooked haft from the heel to the crook, and a blade that hangs from it like a heron's bill. */
const scythe = (p: Pixels, heel: Pt, [x, y]: Pt, dir: number) => {
  limb(p, [heel, [(heel[0] * 2 + x) / 3, (heel[1] * 2 + y) / 3 + 1], [(heel[0] + x * 2) / 3, (heel[1] + y * 2) / 3 - 1], [x, y]], 2.4, HAFT)
  p.poly([[x - dir * 3, y - 1], [x - dir, y - 6], [x + dir * 2, y - 9], [x + dir * 6, y - 1], [x + dir * 10, y + 9], [x + dir * 9, y + 20], [x + dir * 6, y + 10], [x + dir * 2, y + 3]], (u, v) => ((u - x) * dir > 2 + (v - y) * 0.42 ? hex('#cfc3d6') : hex('#6b5268')))
  p.rect(x - 1, y - 1, 3, 3, GOLD)
}
/** Her hat, as wide as a table: a black crescent moon whose horns come down on both sides of the face. */
const crescent = (p: Pixels, cx: number, y: number) => {
  const half: Pt[] = [[0, -7], [5, -10], [12, -9], [18, -4], [20, 3], [18, 11], [13, 18], [14, 10], [12, 4], [8, 0], [0, -1]]
  p.poly([...half.map(([u, v]) => [cx + u, y + v] as Pt), ...half.slice(1, -1).reverse().map(([u, v]) => [cx - u, y + v] as Pt)], (u, v) => { const a = Math.abs(u + 0.5 - cx); return v < y - 6 || (u < cx && v < y + 6 && v < y - 13 + a) ? SHEEN : v > y + 4 || (a < 9 && v > y - 3) || u > cx + 13 ? hex('#1f1b2b') : SILK })
}

const PLATE = hex('#a8733f'), HIDE = hex('#7c7f92'), KELD = hex('#c23a2c')
/** A tower of planks on its back, with nobody in it: a rail, four stakes, and a pennant that flaps. */
const howdah = (p: Pixels, x: number, y: number, w: number, step: number, dir: number) => {
  const plank = hex('#b98a58')
  p.rect(x + 2, y - 13, w - 4, 13, (u, v) => ((u - x) % 5 === 0 ? lit(plank, 0.6) : u > x + w * 0.66 ? lit(plank, 0.78) : v < y - 11 ? lit(plank, 1.25) : plank)); p.rect(x + 1, y - 8, w - 2, 2, lit(plank, 0.55))
  p.rect(x - 1, y - 1, w + 2, 3, lit(plank, 0.7)); p.rect(x - 1, y - 1, w + 2, 1, lit(plank, 1.2))
  for (const [u, h] of [[x, 17], [x + w - 2, 16]]) { p.rect(u, y - h, 2, h, lit(plank, 0.62)); p.rect(u, y - h - 2, 1, 2, STEEL) }
  const px = Math.round(x + w / 2), wave = [0, 1, 0, -1][step]
  p.rect(px, y - 24, 1, 12, IRON); p.poly([[px + (dir > 0 ? 1 : 0), y - 24], [px + dir * 7, y - 23 + wave], [px + dir * 12, y - 20 - wave], [px + dir * 6, y - 19 + wave], [px + (dir > 0 ? 1 : 0), y - 18]], (_, v) => (v > y - 21 ? lit(KELD, 0.75) : KELD))
}
/** A horn of steel in rings, to a point. */
const horn = (p: Pixels, a: Pt, b: Pt, wide: number) => { for (let i = 0; i <= 14; i++) { const t = i / 14, r = wide * (1 - t * 0.8); p.ellipse(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, r, r, i % 4 === 3 ? IRON : t > 0.5 ? WHITE : STEEL) } }

const FUZZ = hex('#e9ecd6'), MOSS = hex('#a9b196'), YOLK = hex('#f4c92c')
/** A round thing grown all over with pale mold: tufts inside it, and tufts out over the rim from one angle to another. */
const mold = (p: Pixels, cx: number, cy: number, rx: number, ry: number, from: number, to: number, long: number, sway: number, k = 1) => {
  const n = Math.max(2, Math.round((to - from) * (rx + ry) / 6.5))
  for (let i = 0; i <= n; i++) { const a = from + ((to - from) * i) / n, l = long * (i % 3 === 0 ? 1.25 : i % 2 ? 0.7 : 1), x = cx + Math.cos(a) * (rx - 1), y = cy - Math.sin(a) * (ry - 1); p.line(x, y, x + Math.cos(a) * l + sway, y - Math.sin(a) * l, lit(i % 2 ? FUZZ : MOSS, k * (i % 2 ? 1.2 : 1.1)), 1); p.line(x + 1, y, x + 1 + Math.cos(a) * l * 0.5, y - Math.sin(a) * l * 0.5, lit(FUZZ, k)) }
  const round = ball(lit(FUZZ, k), cx, cy, rx, ry) as (x: number, y: number) => RGB
  p.ellipse(cx, cy, rx, ry, (x, y) => { const c = round(x, y), h = Math.abs(Math.imul(x * 73 + (y >> 1) * 179, 2654435)) % 100; return h < 11 ? lit(MOSS, k * (c[0] < 200 ? 0.8 : 1.05)) : c })
}
/** An eye like the yolk of an egg, with a slit in it. */
const yolk = (p: Pixels, x: number, y: number, r: number, shut: boolean) => { p.ellipse(x, y, r + 1, r + 1, hex('#6f6a4a')); if (shut) { p.ellipse(x, y, r, r, MOSS); p.rect(x - r + 1, y, r * 2 - 2, 1, INK) } else { p.ellipse(x, y, r, r, ball(YOLK, x, y, r, r)); p.rect(x - 1, y - r + 1, 2, r * 2 - 2, INK); p.rect(x - 3, y - 2, 1, 2, WHITE) } }

const toadstool = (p: Pixels, x: number, y: number, w: number) => before(p, q => { q.rect(x - 1, y, 2, 4, SHELL); q.ellipse(x, y, w, w * 0.8, (a, b) => (b > y ? null : (a + b) % 4 === 0 ? SHELL : hex('#c98a5a'))) })

/** Prophecy. */
export const PROPHECY = {
  /** A lion folded out of cream paper, with a ruff of pleats like a great fan, which roars as widely as it can and rustles. */
  glitteringLion: { w: 64, h: 50, body: 32, paint(p, view, step) {
    const s = legs(step), foot = 48, d = sink(step), open = step % 2 ? 2 : 0, turn = step % 2 ? 0.25 : 0, grin = hex('#4b5560')
    const tuft = (x: number, y: number, dir: number) => { p.poly([[x, y - 5], [x + 3, y], [x + dir, y + 6], [x - 3, y]], PAPER); p.line(x, y - 4, x + dir, y + 4, FOLD, 1) }
    if (view === 'side') {
      const tail = curve([9, 27 + d], [1, 26], [0, 14], [7 + s, 10], 12); tail.forEach(([x, y]) => p.rect(x, y, 2, 2, CREASE)); tuft(8 + s, 7, 1)
      folded(p, [14, 32], [10 - s, 39], [14 - s * 3, foot - (s < 0 ? 1 : 0)], 4, 0.7, true); folded(p, [34, 33], [35 + s, 40], [36 + s * 3, foot - (s > 0 ? 1 : 0)], 4, 0.7, true)
      p.poly([[8, 27 + d], [13, 22 + d], [26, 24 + d], [38, 19 + d], [42, 34 + d], [30, 37 + d], [20, 34 + d], [12, 37 + d]], CREASE)
      p.poly([[8, 27 + d], [13, 22 + d], [26, 24 + d], [22, 29 + d]], PAPER); p.poly([[26, 24 + d], [38, 19 + d], [36, 28 + d]], lit(PAPER, 0.94)); p.poly([[20, 34 + d], [30, 37 + d], [36, 31 + d], [24, 31 + d]], FOLD); p.line(22, 29 + d, 36, 28 + d, CHALK)
      before(p, q => { q.poly([[9, 27 + d], [17, 25 + d], [20, 33 + d], [13, 39], [9, 35]], PAPER); q.poly([[17, 25 + d], [20, 33 + d], [13, 39]], CREASE); folded(q, [14, 35], [11 + s, 41], [15 + s * 3, foot - (s > 0 ? 1 : 0)], 5, 1, true) })
      before(p, q => folded(q, [36, 32], [37 - s, 40], [39 - s * 3, foot - (s < 0 ? 1 : 0)], 5, 1, true))
      const hx = 41, hy = 20 + d
      before(p, q => pleats(q, hx - 2, hy, 13 + open * 0.5, 18.5 + (open ? 0.5 : 0), 20, turn))
      // The head comes out of the ruff in facets.
      before(p, q => {
        q.poly([[hx - 1, hy - 8], [hx + 5, hy - 11], [hx + 10, hy - 6], [hx + 18, hy - 3], [hx + 19, hy + 2], [hx + 10, hy + 4], [hx + 2, hy + 6], [hx - 2, hy]], PAPER); q.poly([[hx + 2, hy + 4], [hx + 7, hy + 3], [hx + 9, hy + 9 + open], [hx + 16, hy + 8 + open], [hx + 15, hy + 12 + open], [hx + 6, hy + 13 + open], [hx, hy + 7]], CREASE)
      })
      p.poly([[hx + 7, hy + 3], [hx + 18, hy + 2], [hx + 16, hy + 8 + open], [hx + 9, hy + 9 + open]], grin); p.poly([[hx + 15, hy + 2], [hx + 18, hy + 2], [hx + 17, hy + 7]], WHITE); p.poly([[hx + 13, hy + 9 + open], [hx + 16, hy + 9 + open], [hx + 15, hy + 5 + open]], WHITE)
      p.poly([[hx - 1, hy - 8], [hx + 3, hy - 13], [hx + 5, hy - 7]], CREASE); p.line(hx + 9, hy - 5, hx + 11, hy + 2, CHALK); p.poly([[hx + 11, hy + 3], [hx + 10, hy - 2], [hx + 18, hy + 1]], CREASE)
      p.rect(hx + 16, hy - 4, 4, 3, INK); p.rect(hx + 5, hy - 5, 5, 4, INK); p.rect(hx + 6, hy - 4, 3, 2, AMBER); p.set(hx + 8, hy - 4, INK); p.line(hx + 4, hy - 7, hx + 10, hy - 5, INK)
      return
    }
    const cx = 32, back = view === 'back', cy = 21 + d
    if (!back) { const t = curve([cx + 8, 36], [cx + 24, 40], [cx + 25, 26], [cx + 24 + s, 18], 14); t.forEach(([x, y]) => p.rect(x, y, 2, 2, CREASE)); tuft(cx + 25 + s, 14, 1) }
    for (const e of [-1, 1]) folded(p, [cx + e * 8, 34], [cx + e * 11, 40], [cx + e * 10, foot - 1], 4, 0.72, false)
    if (back) {
      pleats(p, cx, cy, 19 + open * 0.5, 18.5, 26, turn); for (const e of [-1, 1]) before(p, q => q.poly([[cx + e * 6, cy - 15], [cx + e * 11, cy - 20], [cx + e * 12, cy - 11]], CREASE))
      before(p, q => { q.poly([[cx - 6, cy - 2], [cx + 6, cy - 2], [cx + 11, 32], [cx + 9, 41], [cx - 9, 41], [cx - 11, 32]], CREASE); q.poly([[cx - 6, cy - 2], [cx, cy - 4], [cx, 41], [cx - 9, 41], [cx - 11, 32]], PAPER) }); p.line(cx, cy - 2, cx, 40, FOLD); p.line(cx - 10, 32, cx, 27, CHALK); p.line(cx, 27, cx + 10, 32, FOLD)
      for (const e of [-1, 1]) before(p, q => folded(q, [cx + e * 6, 37], [cx + e * 8, 42], [cx + e * 7, foot - (s * e > 0 ? 3 : 0)], 5, e < 0 ? 1 : 0.86, false))
      const t = curve([cx, 33], [cx + 2, 42], [cx + 14, 42], [cx + 14 + s * 2, 31], 14); before(p, q => { for (const [x, y] of t) q.rect(x, y, 2, 2, PAPER) }); before(p, q => { const x = cx + 15 + s * 2, y = 27; q.poly([[x, y - 5], [x + 3, y], [x + 1, y + 6], [x - 3, y]], PAPER); q.line(x, y - 4, x + 1, y + 4, FOLD) })
      return
    }
    for (const e of [-1, 1]) folded(p, [cx + e * 6, 34], [cx + e * 7, 41], [cx + e * 7, foot - (s * e > 0 ? 4 : 0)], 6, e < 0 ? 1 : 0.88, false)
    before(p, q => pleats(q, cx, cy, 19 + open * 0.5, 18.5 + open * 0.4, 26, turn))
    for (const e of [-1, 1]) before(p, q => { q.poly([[cx + e * 4, cy - 9], [cx + e * 10, cy - 17], [cx + e * 11, cy - 5], [cx + e * 8, cy - 3]], e < 0 ? PAPER : CREASE); q.poly([[cx + e * 7, cy - 9], [cx + e * 9, cy - 13], [cx + e * 10, cy - 7]], FOLD) })
    const m = cy + 2, jaw = m + 9 + open
    before(p, q => { q.poly([[cx - 5, cy - 10], [cx + 5, cy - 10], [cx + 9, cy - 4], [cx + 8, cy + 3], [cx + 6, jaw], [cx + 3, jaw + 3], [cx - 3, jaw + 3], [cx - 6, jaw], [cx - 8, cy + 3], [cx - 9, cy - 4]], PAPER); q.poly([[cx + 2, cy - 10], [cx + 5, cy - 10], [cx + 9, cy - 4], [cx + 8, cy + 3], [cx + 6, jaw], [cx + 3, jaw + 3], [cx + 4, cy]], CREASE) })
    p.poly([[cx - 5, m], [cx + 5, m], [cx + 5, m + 3], [cx + 4, jaw], [cx - 4, jaw], [cx - 5, m + 3]], grin); p.poly([[cx - 5, m - 2], [cx + 5, m - 2], [cx + 6, m + 1], [cx + 2, m + 2], [cx, m], [cx - 2, m + 2], [cx - 6, m + 1]], PAPER); p.rect(cx - 2, jaw - 2, 4, 2, hex('#e0869a'))
    for (const e of [-1, 1]) { p.poly([[cx + e * 5, m], [cx + e * 2, m], [cx + e * 4, m + 5]], WHITE); p.set(cx + (e < 0 ? -4 : 3), jaw - 1, WHITE); p.set(cx + (e < 0 ? -4 : 3), jaw - 2, WHITE) }
    p.rect(cx - 2, cy - 1, 4, 2, INK); p.rect(cx - 1, cy + 1, 2, 1, INK); p.line(cx - 2, cy - 7, cx - 2, cy - 2, CHALK); p.line(cx + 1, cy - 7, cx + 1, cy - 2, CREASE); for (const v of [-9, -7]) p.rect(cx - 1, cy + v, 3, 1, INK)
    for (const e of [-1, 1]) { const x = e < 0 ? cx - 8 : cx + 3; p.rect(x, cy - 4, 5, 4, INK); p.rect(x + 1, cy - 3, 3, 2, AMBER); p.rect(x + (e < 0 ? 0 : 4), cy - 4, 1, 1, e < 0 ? PAPER : CREASE); p.set(x + 2, cy - 2, INK); p.set(x + (e < 0 ? 4 : 0), cy, e < 0 ? PAPER : CREASE); p.line(cx + (e < 0 ? -9 : 8), cy - 7, cx + (e < 0 ? -4 : 3), cy - 5, INK); p.line(cx + e * 7 - (e < 0 ? 1 : 0), cy + 1, cx + e * 5 - (e < 0 ? 1 : 0), jaw, e < 0 ? WHITE : FOLD) }
  }, spark(p, view, step) {
    const at: Pt[] = view === 'side' ? [[30, 7], [21, 24], [47, 36], [12, 30]] : [[17, 12], [46, 26], [40, 6], [20, 34]], [x, y] = at[step]
    for (let i = -2; i <= 2; i++) { p.set(x + i, y, i ? CHALK : WHITE); p.set(x, y + i, i ? CHALK : WHITE) }
  } },

  /** A sea-green drake just out of the egg, still wearing the top of it, with a tail of spikes far too big for it and a curling pink tongue. */
  spiketailHatchling: { w: 68, h: 58, body: 40, flies: true, paint(p, view, step) {
    const up = [6, 0, -7, 0][step], s = legs(step), pink = hex('#ff7fb2'), web = hex('#2f8fb0'), d = [0, 1, 2, 1][step]
    const foot = (x: number, y: number) => { p.rect(x, y, 4, 2, TEAL); p.rect(x, y + 2, 1, 1, WHITE); p.rect(x + 3, y + 2, 1, 1, WHITE) }
    if (view === 'side') {
      const tail = curve([25, 42 + d], [14, 50], [7, 40], [12 + s, 25], 18); tail.forEach(([x, y], i) => { const r = 4 - i * 0.14; if (i % 4 === 2) p.line(x, y, x - 6, y + (i > 8 ? 0 : 3), SKY, 2); p.ellipse(x, y, r, r, i % 3 ? TEAL : DEEP) }); spikes(p, 12 + s, 25, 1.75 - s * 0.06, 14)
      membrane(p, 33, 34 + d, 1, 19, up * 0.7 + 4, lit(web, 0.72), lit(TEAL, 0.8))
      limb(p, [[29, 45 + d], [31 - s, 51]], 3, DEEP); foot(30 - s, 53)
      p.ellipse(31, 41 + d, 9, 7, ball(TEAL, 31, 41 + d, 9, 7)); p.ellipse(33, 44 + d, 6, 3.4, SKY)
      const neck = curve([37, 38 + d], [47, 38 + d], [41, 29], [47, 25 + d], 10); neck.forEach(([x, y]) => { p.ellipse(x, y, 3.6, 3.6, TEAL); p.rect(x + 1, y + 1, 2, 2, SKY) })
      const hx = 49, hy = 22 + d
      before(p, q => { orb(q, hx, hy, 8, 7, TEAL); q.poly([[hx + 4, hy - 3], [hx + 13, hy + 1], [hx + 14, hy + 4], [hx + 11, hy + 6], [hx + 1, hy + 6]], TEAL); q.poly([[hx + 1, hy + 5], [hx + 12, hy + 5], [hx + 8, hy + 8], [hx + 1, hy + 7]], SKY) })
      p.line(hx + 3, hy + 5, hx + 12, hy + 5, DEEP); p.set(hx + 12, hy + 2, INK); p.rect(hx + 1, hy - 3, 5, 6, INK); p.rect(hx + 2, hy - 2, 2, 2, WHITE); p.set(hx + 4, hy + 1, SKY)
      if (step % 2) { p.line(hx + 12, hy + 6, hx + 14, hy + 9, pink); p.line(hx + 14, hy + 9, hx + 15, hy + 8, pink) } else { p.line(hx + 12, hy + 6, hx + 13, hy + 8, pink) }
      before(p, q => eggshell(q, hx - 2, hy - 4, 7)); p.poly([[hx - 6, hy + 1], [hx - 12, hy - 1], [hx - 6, hy + 5]], SKY)
      limb(p, [[25, 45 + d], [23 + s * 2, 51]], 3.4, TEAL); foot(22 + s * 2, 53); limb(p, [[37, 43 + d], [41, 46 + d + s], [44, 44 + d + s]], 2, TEAL)
      before(p, q => membrane(q, 29, 36 + d, -1, 27, up, web, SKY))
      return
    }
    const cx = 34, back = view === 'back', e = back ? -1 : 1, cy = 42 + d
    const wings = () => { membrane(p, cx + 5, cy - 6, 1, 25, up, lit(web, 0.85), SKY); membrane(p, cx - 6, cy - 6, -1, 25, up, web, SKY) }
    const tail = (q: Pixels) => { const t = curve([cx, cy + 5], [cx + e * 13, cy + 14], [cx + e * 21, cy + 6], [cx + e * (18 + s), cy - 7], 16); t.forEach(([x, y], i) => { const r = 3.6 - i * 0.12; if (i % 4 === 1 && i > 4) q.line(x, y, x + e * 6, y + (i > 10 ? 0 : 3), SKY, 2); q.ellipse(x, y, r, r, i % 3 ? TEAL : DEEP) }); spikes(q, t[16][0], t[16][1], 1.57 - e * (0.25 + s * 0.08), 14) }
    if (!back) { wings(); before(p, tail) }
    for (const k of [-1, 1]) { limb(p, [[cx + k * 4, cy + 5], [cx + k * 6, cy + 9 + (k * s > 0 ? 0 : 1)]], 3.4, k < 0 ? TEAL : DEEP); foot(cx + k * 6 - 2, 53 - (k * s > 0 ? 1 : 0)) }
    p.ellipse(cx, cy, 8.5, 8, ball(TEAL, cx, cy, 8.5, 8)); if (!back) { p.ellipse(cx, cy + 1, 5.4, 6, SKY); for (const v of [-2, 1, 4]) p.rect(cx - 4, cy + v, 8, 1, hex('#5fc0bd')) }
    if (back) { wings(); before(p, tail); p.ellipse(cx, cy - 1, 6, 7, ball(TEAL, cx, cy, 7, 7)); for (const v of [-5, -1, 3]) p.poly([[cx - 2, cy + v + 2], [cx, cy + v - 1], [cx + 2, cy + v + 2]], SKY) }
    else for (const k of [-1, 1]) limb(p, [[cx + k * 7, cy - 3], [cx + k * 8, cy + 1 + s * k], [cx + k * 5, cy + 3 + s * k]], 2, k < 0 ? TEAL : DEEP)
    limb(p, [[cx, cy - 6], [cx, cy - 11]], 6, TEAL)
    const hy = 25 + d
    for (const k of [-1, 1]) p.poly([[cx + k * 7, hy - 2], [cx + k * 14, hy - 4 + s * k], [cx + k * 12, hy], [cx + k * 13, hy + 3], [cx + k * 7, hy + 3]], k < 0 ? SKY : TEAL)
    before(p, q => { orb(q, cx, hy, 10, 8, TEAL); if (!back) { q.poly([[cx - 6, hy + 1], [cx + 6, hy + 1], [cx + 5, hy + 8], [cx + 3, hy + 10], [cx - 3, hy + 10], [cx - 5, hy + 8]], lit(TEAL, 1.12)); q.rect(cx - 4, hy + 8, 8, 2, SKY) } })
    if (!back) {
      for (const k of [-1, 1]) { const x = k < 0 ? cx - 8 : cx + 3; p.rect(x, hy - 2, 5, 6, INK); p.rect(x + 1, hy - 1, 2, 2, WHITE); p.set(x + 3, hy + 2, SKY); p.set(cx + (k < 0 ? -2 : 1), hy + 5, INK) }
      p.rect(cx - 4, hy + 7, 8, 1, DEEP); p.rect(cx - 1, hy + 8, 2, step % 2 ? 4 : 2, pink); if (step % 2) p.rect(cx + 1, hy + 11, 2, 1, pink)
    }
    before(p, q => eggshell(q, cx, hy - 4, 9))
  } },

  /** A pale lady in black under a hat like a crescent moon, blue paint across her eyes, who carries her scythe as others do an umbrella. */
  avatarOfWoe: { w: 60, h: 62, body: 39, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 60, gown = (x: number, w: number): Fill => (u, v) => { const t = (u - x) / w; return t < 0.2 ? SHEEN : (u + Math.floor(v / 9)) % 5 === 0 ? hex('#1f1b2b') : t > 0.72 ? hex('#1f1b2b') : SILK }, glove = hex('#221d30')
    if (view === 'side') {
      const cx = 27, top = 27 + d
      p.poly([[cx - 4, 40], [cx + 4, 40], [cx + 6 + s, foot], [cx - 10 - s, foot]], gown(cx - 9, 16)); p.rect(cx + 2 + s * 3, foot - 1, 5, 2, glove)
      p.poly([[cx - 4, 40], [cx - 7 - s, foot - 4], [cx - 14 - s * 2, foot - 1], [cx - 7, 44]], SILK)
      p.poly([[cx - 4, top], [cx + 3, top], [cx + 4, top + 6], [cx + 3, 41], [cx - 4, 41]], gown(cx - 4, 8)); p.rect(cx - 4, 39, 8, 1, GOLD)
      p.poly([[cx - 6, top], [cx + 3, top - 1], [cx + 5, top + 5], [cx - 2, top + 4], [cx - 7, top + 5]], INDIGO); p.line(cx - 6, top + 4, cx - 1, top + 3, lit(INDIGO, 1.35))
      before(p, q => scythe(q, [cx - 14, 53 + s], [cx + 16, 27 - s], 1))
      before(p, q => limb(q, [[cx - 1, top + 4], [cx, top + 9], [cx + 7, 37 - s * 0.4]], 3, PALLID)); p.rect(cx + 6, 35, 4, 4, glove); p.rect(cx + 8, 36, 2, 2, PALLID); p.rect(cx - 1, top + 8, 3, 1, glove)
      p.rect(cx - 2, top - 3, 4, 4, PALLID); p.rect(cx - 2, top - 2, 4, 1, glove)
      const hx = cx - 4, hy = top - 12; p.rect(hx, hy, 8, 9, PALLID); p.rect(hx + 1, hy + 9, 6, 1, PALLID); p.set(hx + 8, hy + 6, PALLID); p.rect(hx, hy + 2, 8, 3, lit(INDIGO, 1.1)); p.rect(hx + 5, hy + 3, 2, 1, WHITE); p.rect(hx + 6, hy + 6, 2, 1, INK); p.rect(hx + 6, hy + 7, 2, 1, hex('#5a2f52')); p.rect(hx, hy, 3, 9, lit(PALLID, 0.8))
      // From the side it is one horn of the moon, hanging before the ear.
      before(p, q => q.poly([[cx + 6, hy + 1], [cx + 7, hy - 4], [cx + 3, hy - 10], [cx - 4, hy - 10], [cx - 11, hy - 5], [cx - 13, hy + 3], [cx - 11, hy + 11], [cx - 5, hy + 18], [cx - 5, hy + 12], [cx - 2, hy + 6], [cx - 1, hy + 1]], (u, v) => (v < hy - 6 || u < cx - 9 + Math.max(0, v - hy - 4) * 0.7 ? SHEEN : v > hy + 4 || v > hy - 2 && u > cx - 3 ? hex('#1f1b2b') : SILK)))
      p.rect(cx - 1, hy - 1, 7, 1, GOLD); for (const u of [1, 4]) p.line(cx + u, hy - 5, cx + u + 1, hy - 2, GOLD); p.rect(cx - 5, hy + 18 - d, 1, 3, GOLD); p.set(cx - 5, hy + 21 - d, SKY)
      return
    }
    const cx = 30, back = view === 'back', top = 27 + d, e = back ? -1 : 1, hy = top - 12
    const arms = () => {
      before(p, q => scythe(q, [cx - e * 17, 53 + s], [cx + e * 17, 32 - s], e))
      before(p, q => { limb(q, [[cx + e * 6, top + 3], [cx + e * 10, top + 7], [cx + e * 9, 35 - s * 0.6]], 3, PALLID); limb(q, [[cx - e * 6, top + 3], [cx - e * 10, top + 9], [cx - e * 8, 46 + s * 0.6]], 3, PALLID) })
      p.rect(cx + e * 9 - 2, 33, 4, 3, glove); p.rect(cx - e * 8 - 2, 42, 4, 3, glove)
    }
    if (back) arms()
    p.poly([[cx - 4, 39], [cx + 4, 39], [cx + 8 + s, foot], [cx - 8 + s, foot]], gown(cx - 7, 14)); if (!back) p.rect(cx - 4 + (s > 0 ? 5 : s < 0 ? -1 : 2), foot - 1, 4, 2, glove)
    p.poly([[cx - 6, top + 1], [cx + 6, top + 1], [cx + 4, 40], [cx - 4, 40]], gown(cx - 5, 10)); p.rect(cx - 4, 39, 8, 1, GOLD)
    if (!back) p.poly([[cx - 3, top], [cx + 3, top], [cx, top + 5]], PALLID)
    p.poly(back ? [[cx - 8, top + 1], [cx, top - 1], [cx + 8, top + 1], [cx + 8, top + 4], [cx, top + 8], [cx - 8, top + 4]] : [[cx - 8, top + 1], [cx - 3, top - 1], [cx, top + 6], [cx + 3, top - 1], [cx + 8, top + 1], [cx + 8, top + 4], [cx, top + 10], [cx - 8, top + 4]], INDIGO); p.line(cx - 7, top + 1, cx - 1, top + (back ? 0 : 6), lit(INDIGO, 1.35)); for (const u of [-8, 6]) p.rect(cx + u, top, 2, 2, SILK)
    if (!back) arms()
    if (back) { p.rect(cx - 2, top - 3, 4, 3, PALLID); before(p, q => { q.ellipse(cx, hy + 4, 6, 6.5, SILK); q.rect(cx + 2, hy + 2, 3, 6, hex('#1f1b2b')) }); p.rect(cx - 2, hy + 9, 4, 3, PALLID); before(p, q => crescent(q, cx, hy + d)); for (const u of [-6, 0, 6]) p.line(cx + u * 0.6, hy - 5 + d, cx + u, hy - 1 + d, GOLD); return }
    p.rect(cx - 2, top - 3, 4, 4, PALLID); p.rect(cx - 2, top - 2, 4, 1, glove)
    before(p, q => crescent(q, cx, hy))
    p.rect(cx - 4, hy, 8, 9, PALLID); p.rect(cx - 3, hy + 9, 6, 1, PALLID); p.rect(cx + 3, hy, 1, 9, lit(PALLID, 0.82)); p.rect(cx - 4, hy + 2, 8, 3, lit(INDIGO, 1.1)); for (const u of [-3, 1]) p.rect(cx + u, hy + 3, 2, 1, WHITE); p.rect(cx - 1, hy + 6, 2, 1, INK); p.rect(cx - 1, hy + 7, 2, 1, hex('#5a2f52'))
    p.rect(cx - 5, hy - 1, 10, 1, GOLD); for (const u of [-4, -1, 2]) p.rect(cx + u + (u < 0 ? 0 : 1), hy - 4, 1, 3, GOLD); for (const u of [-14, 13]) { p.rect(cx + u, hy + 18 - d, 1, 3, GOLD); p.set(cx + u, hy + 21 - d, SKY) }
  } },

  /** A mountain of a beast in bronze plates with three steel horns, carrying a whole tower on its back and in no hurry at all. */
  lesserGargadon: { w: 78, h: 66, body: 42, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 64, hi = lit(PLATE, 1.3), lo = lit(PLATE, 0.62), green = lit(HIDE, 0.75)
    const leg = (q: Pixels, x: number, y: number, far: boolean, lift: number, reach: number) => { limb(q, [[x, y], [x + reach * 0.4, y + 8], [x + reach, foot - 5 - lift]], 9, far ? green : HIDE); q.rect(x + reach - 5, foot - 3 - lift, 10, 3, far ? green : HIDE); for (let i = 0; i < 3; i++) q.rect(x + reach - 4 + i * 3, foot - 2 - lift, 2, 2, hex('#e5d8b0')) }
    const plates: Fill = (x, y) => { const u = x + (y - 40) * (y - 40) * 0.03 + 72, n = Math.floor(u % 8); return n === 0 ? lo : n === 1 ? hi : n === 4 && Math.floor(y) % 6 === 1 ? FLAME : y < 32 ? lit(PLATE, 1.15) : y > 43 ? lit(PLATE, 0.8) : PLATE }
    const fringe = (q: Pixels, x0: number, x1: number, y: (x: number) => number) => { for (let x = x0; x < x1; x += 4) q.poly([[x, y(x)], [x + 4, y(x)], [x + 2, y(x) + 5]], (x - x0) % 8 ? KELD : GOLD) }
    if (view === 'side') {
      const y = 41 + d
      p.line(9, y - 2, 4, y + 8 + s, HIDE, 3); p.rect(3, y + 8 + s, 3, 4, KELD)
      leg(p, 20, y + 6, true, s < 0 ? 2 : 0, -s * 3); leg(p, 45, y + 6, true, s > 0 ? 2 : 0, s * 3)
      p.ellipse(33, y + 2, 15, 12, green); before(p, q => leg(q, 17, y + 8, false, s > 0 ? 2 : 0, s * 3)); before(p, q => q.ellipse(32, y - 1, 24, 14.5, (u, v) => (v > y + 6 ? null : plates(u, v)))); fringe(p, 10, 54, () => y + 6)
      before(p, q => leg(q, 42, y + 8, false, s < 0 ? 2 : 0, -s * 3))
      // A shoulder piece of three plates, one over another, over the bands of the flank.
      for (const [k, v] of [[0, 9], [1, 3], [2, -3]]) before(p, q => { q.poly([[33 + k, y - 12], [49 - k, y - 13], [54 - k, y - 4], [52 - k, y + v], [43, y + v + 2], [34 + k, y + v], [31 + k, y - 4]], (a, b) => (b > y + v - 1 ? hi : a < 38 ? lit(PLATE, 1.15) : a > 48 ? lit(PLATE, 0.75) : PLATE)); q.rect(42, y + v - 3, 2, 2, FLAME) })
      before(p, q => howdah(q, 17, 27 + d, 27, step, -1))
      const hx = 60, hy = 36 + d + (step === 1 ? 1 : 0)
      horn(p, [hx + 1, hy - 7], [hx + 5, hy - 19], 2.6)
      before(p, q => { q.poly([[hx - 12, hy - 8], [hx - 2, hy - 10], [hx + 6, hy - 6], [hx + 11, hy + 6], [hx + 13, hy + 15], [hx + 9, hy + 19], [hx + 4, hy + 17], [hx, hy + 9], [hx - 10, hy + 9]], ball(PLATE, hx, hy + 2, 13, 13)); q.poly([[hx + 5, hy + 12], [hx + 13, hy + 12], [hx + 13, hy + 15], [hx + 9, hy + 19], [hx + 4, hy + 17]], HIDE) })
      p.line(hx - 3, hy - 8, hx + 9, hy + 10, hi, 2); p.line(hx - 2, hy + 9, hx + 3, hy + 3, lo); p.rect(hx + 1, hy - 1, 5, 4, INK); p.rect(hx + 2, hy, 3, 2, AMBER); p.set(hx + 4, hy + 1, INK); p.rect(hx + 10, hy + 13, 2, 2, INK); p.line(hx + 6, hy + 17, hx + 11, hy + 17, INK)
      before(p, q => horn(q, [hx - 4, hy - 7], [hx - 8, hy - 18], 2.8)); before(p, q => horn(q, [hx + 6, hy - 3], [hx + 15, hy - 11], 2.6)); before(p, q => { q.poly([[hx - 3, hy - 3], [hx - 9, hy - 3], [hx - 16, hy + 3 + s], [hx - 8, hy + 3], [hx - 3, hy + 1]], HIDE); q.line(hx - 5, hy - 1, hx - 11, hy + 1, hex('#c79a9a')) })
      return
    }
    const cx = 39, back = view === 'back', y = 41 + d
    for (const e of [-1, 1]) leg(p, cx + e * 11, y + 7, e > 0, e * s > 0 ? 3 : 0, 0)
    p.ellipse(cx, y + 1, 19, 16, green); p.ellipse(cx, y - 1, 20, 16.5, (u, v) => { if (v > y + 6) return null; const r = Math.hypot((u - cx) / 20, (v - y - 6) / 23); return Math.abs(r - 0.62) < 0.03 || Math.abs(r - 0.86) < 0.03 ? lo : u < cx - 7 ? hi : u > cx + 9 ? lit(PLATE, 0.75) : PLATE }); fringe(p, cx - 20, cx + 20, x => y + 6 - Math.round(Math.abs(x + 2 - cx) * 0.1))
    for (const [u, v] of [[-16, 1], [15, 1], [-10, -8], [9, -8]]) p.rect(cx + u, y + v, 2, 2, GOLD)
    before(p, q => howdah(q, cx - 12, 27 + d, 24, step, back ? -1 : 1))
    if (back) {
      for (const [w, v] of [[17, 7], [15, 1], [12, -5]]) before(p, q => { q.poly([[cx - w + 3, y - 12], [cx + w - 3, y - 12], [cx + w, y + v - 5], [cx + w - 2, y + v], [cx, y + v + 3], [cx - w + 2, y + v], [cx - w, y + v - 5]], (a, b) => (b >= y + v + 1 - Math.abs(a - cx) * 0.18 ? hi : a > cx + w * 0.4 ? lit(PLATE, 0.78) : PLATE)); for (const e of [-1, 1]) q.rect(cx + e * (w - 5) - 1, y + v - 4, 2, 2, FLAME) })
      before(p, q => { limb(q, [[cx, y - 1], [cx + s, y + 6], [cx + s * 3, y + 11]], 3, HIDE); q.rect(cx - 2 + s * 3, y + 11, 4, 5, KELD) }); return
    }
    const hy = 38 + d + (step === 1 ? 1 : 0)
    for (const e of [-1, 1]) before(p, q => { q.poly([[cx + e * 7, hy - 3], [cx + e * 14, hy - 1 + (e * s > 0 ? 1 : 0)], [cx + e * 12, hy + 4], [cx + e * 6, hy + 3]], e < 0 ? HIDE : green) })
    before(p, q => { q.poly([[cx - 8, hy - 8], [cx + 8, hy - 8], [cx + 9, hy], [cx + 6, hy + 10], [cx + 6, hy + 17], [cx + 3, hy + 20], [cx - 3, hy + 20], [cx - 6, hy + 17], [cx - 6, hy + 10], [cx - 9, hy]], slab(PLATE, cx - 9, 18)); q.poly([[cx - 6, hy + 12], [cx + 6, hy + 12], [cx + 6, hy + 17], [cx + 3, hy + 20], [cx - 3, hy + 20], [cx - 6, hy + 17]], HIDE) })
    p.rect(cx - 1, hy - 7, 2, 18, hi); p.rect(cx - 6, hy + 11, 12, 1, lo); for (const e of [-1, 1]) { const x = e < 0 ? cx - 8 : cx + 4; p.rect(x, hy, 4, 4, INK); p.rect(x + (e < 0 ? 1 : 0), hy + 1, 3, 2, AMBER); p.set(x + (e < 0 ? 3 : 0), hy + 2, INK); p.rect(cx + (e < 0 ? -4 : 2), hy + 14, 2, 2, INK); p.line(cx + e * 2 - (e < 0 ? 1 : 0), hy + 1, cx + e * 8 - (e < 0 ? 1 : 0), hy - 2, lo) } p.rect(cx - 3, hy + 18, 6, 1, INK)
    for (const e of [-1, 1]) before(p, q => horn(q, [cx + e * 7, hy - 5], [cx + e * 18, hy - 14], 2.8)); before(p, q => horn(q, [cx, hy - 5], [cx, hy - 18], 3))
  } },

  /** A frog so moldy that it has gone white and shaggy, all yellow eyes and wide mouth, giving off spores at every hop. */
  sporeFrog: { w: 50, h: 40, body: 28, paint(p, view, step) {
    const s = legs(step), d = step % 2 ? 0 : 1, foot = 38, sway = s * 0.8, shut = step === 3, toes = (x: number, y: number, dir: number) => { for (let i = 0; i < 3; i++) p.line(x, y - 1, x + dir * (3 + i) - (i === 1 ? 0 : dir), y + i - 1, i % 2 ? MOSS : FUZZ) }
    const lip = hex('#7d7450')
    if (view === 'side') {
      const hop = step % 2 ? 1 : 0
      // The far legs, then the body sloping back, then the near thigh.
      limb(p, [[31, 26 - hop], [33 + s, 32], [34 + s * 2, foot - 2]], 4, MOSS); toes(35 + s * 2, foot - 1, 1)
      mold(p, 20, 23 - hop + d, 13, 8.5, 0.6, 3.6, 4, -sway); mold(p, 32, 16 - hop + d, 11, 8.5, 1.3, 2.8, 4, -sway)
      p.poly([[34, 10 - hop + d], [45, 15 - hop + d], [46, 18 - hop + d], [42, 22 - hop + d], [30, 23 - hop + d]], FUZZ); for (let i = 0; i < 5; i++) p.line(30 + i * 3, 22 - hop + d, 29 + i * 3 - sway, 26 - hop + d + (i % 2) * 2, i % 2 ? WHITE : MOSS)
      p.line(31, 19 - hop + d, 45, 18 - hop + d, lip); p.set(30, 18 - hop + d, lip); p.set(44, 14 - hop + d, INK)
      yolk(p, 36, 11 - hop + d, 5, shut); for (const a of [2.6, 2.1, 1.6, 1.1]) p.line(36 + Math.cos(a) * 6, 11 - hop + d - Math.sin(a) * 6, 36 + Math.cos(a) * 8 - sway, 11 - hop + d - Math.sin(a) * 8, WHITE)
      toadstool(p, 20, 13 - hop + d, 4); toadstool(p, 13, 18 - hop + d, 2)
      before(p, q => mold(q, 13 - hop, 27 - hop * 0.5, 7, 6.5, 1.2, 4.2, 3, -sway)); limb(p, [[15 - hop, 32], [10 - hop, 34], [15 - hop * 2, foot - 2]], 4, FUZZ); toes(16 - hop * 2, foot - 1, 1); p.rect(10 - hop * 2, foot - 2, 8, 2, FUZZ)
      before(p, q => { limb(q, [[27, 26 - hop], [26 - s, 31], [28 - s * 2, foot - 2]], 4.5, FUZZ); for (let i = 0; i < 3; i++) q.line(25, 26 + i * 3, 23 - sway, 28 + i * 3, WHITE) }); toes(29 - s * 2, foot - 1, 1)
      return
    }
    const cx = 25, back = view === 'back', y = 26 + d
    for (const e of [-1, 1]) { before(p, q => mold(q, cx + e * 13, 29, 6.5, 7, e < 0 ? 1.8 : -1, e < 0 ? 4.2 : 1.4, 2.6, sway, e < 0 ? 1 : 0.88)); p.rect(cx + e * 14 - 4, foot - 2, 8, 2, MOSS); for (let i = 0; i < 3; i++) p.rect(cx + e * 14 - 4 + i * 3, foot - 1, 2, 2, FUZZ) }
    mold(p, cx, y, 13, 10, 0, Math.PI, 3, sway)
    if (back) {
      before(p, q => mold(q, cx, 19 + d, 15, 10, 0.2, 2.94, 4, sway)); for (const e of [-1, 1]) before(p, q => { mold(q, cx + e * 9, 11 + d, 5.5, 5.5, 0.7, 2.4, 3, sway); q.ellipse(cx + e * 9, 12 + d, 4, 4, FUZZ) })
      // Toadstools have come up on it.
      for (const [u, v, w] of [[-6, 22, 3], [5, 18, 4], [1, 27, 2]]) toadstool(p, cx + u, v + d, w)
      return }
    p.ellipse(cx, y + 3, 9, 6 + (step === 1 ? 1 : 0), hex('#c6c3dd'))
    for (const e of [-1, 1]) { const up = e * s > 0 ? 2 : 0; before(p, q => limb(q, [[cx + e * 8, 28], [cx + e * 9, 33], [cx + e * 7, foot - 2 - up]], 4.5, e < 0 ? FUZZ : lit(FUZZ, 0.88))); for (let i = -1; i < 2; i++) p.rect(cx + e * 7 + i * 3 - 1, foot - 2 - up, 2, 3, i ? MOSS : FUZZ) }
    before(p, q => mold(q, cx, 18 + d, 16, 8, -0.3, 3.44, 4, sway))
    for (let i = 0; i < 9; i++) p.line(cx - 12 + i * 3, 24 + d, cx - 12 + i * 3 + sway, 27 + d + (i % 2) * 2, i % 2 ? WHITE : MOSS)
    p.rect(cx - 12, 21 + d, 24, 1, lip); p.rect(cx - 14, 20 + d, 2, 1, lip); p.rect(cx + 12, 20 + d, 2, 1, lip); for (const u of [-2, 1]) p.set(cx + u, 16 + d, INK)
    for (const e of [-1, 1]) { before(p, q => yolk(q, cx + e * 9, 11 + d, 5, shut)); for (const a of [0.7, 1.2, 1.7, 2.2]) { const x = cx + e * 9, c = e * Math.cos(a); p.line(x + c * 6, 11 + d - Math.sin(a) * 6, x + c * 8 + sway, 11 + d - Math.sin(a) * 9, WHITE) } }
  }, spark(p, view, step) {
    const f = hex('#d8f0a0')
    for (let i = 0; i < 7; i++) { const t = (i * 0.37 + step * 0.25) % 1, x = (view === 'side' ? 14 : 25) + Math.sin(i * 2.3 + t * 4) * (view === 'side' ? 9 : 19), y = 20 - t * 18; p.set(x, y, t > 0.6 ? lit(f, 0.8) : f); if (i % 3 === 0 && t < 0.6) p.set(x + 1, y, WHITE) }
  } },
} satisfies Record<string, Beast>
