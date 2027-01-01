import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Light from behind: the outermost pixels of what is painted so far, on the sides asked for. */
const rim = (p: Pixels, f: RGB, sides: Pt[], where: (x: number, y: number) => boolean = () => true) => {
  const at: Pt[] = []
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (p.solid(x, y) && where(x, y) && sides.some(([u, v]) => !p.solid(x + u, y + v))) at.push([x, y])
  for (const [x, y] of at) p.set(x, y, f)
}
/** Fur on something round: three tones that run into one another in tufts. */
const fur = (hi: RGB, mid: RGB, lo: RGB, cx: number, cy: number, rx: number, ry: number): Fill => (x, y) => {
  const t = ((x - cx) / rx) * 0.6 + ((y - cy) / ry) * 0.75 + ((x * 2 + y * 5 + 400) % 7) * 0.045 - 0.13
  return t < -0.4 ? hi : t > 0.36 ? lo : mid
}
/** Tufts that stand out around a part of something round, from one angle to another. */
const tufts = (p: Pixels, cx: number, cy: number, rx: number, ry: number, a0: number, a1: number, n: number, long: number, f: Fill, lean = 0.5) => {
  for (let i = 0; i <= n; i++) { const a = a0 + ((a1 - a0) * i) / n, x = cx + Math.cos(a) * rx, y = cy + Math.sin(a) * ry, k = long * (i % 2 ? 0.75 : 1); bar(p, [x - Math.cos(a) * 2, y - Math.sin(a) * 2], [x + Math.cos(a + lean) * k, y + Math.sin(a + lean) * k], 5, f, 0.6) }
}
const tooth = (p: Pixels, x: number, y: number, w: number, tall: number, f = WHITE) => p.poly([[x - w / 2, y], [x + w / 2, y], [x, y + tall]], f)

/** A small picture, a letter to a pixel. */
const stamp = (p: Pixels, x: number, y: number, rows: string[], ink: Record<string, RGB>, flip = false) => rows.forEach((row, v) => [...row].forEach((c, u) => { if (ink[c]) p.set(x + (flip ? row.length - 1 - u : u), y + v, ink[c]) }))
const SCREAM = ['g...............d', 'ggg..ggggggg..ddd', '.gggggggggggdddd.', '..ggwwwggwwwgdd..', '...gwrwggwrwgd...', '....ggggggggd....', '.....gmmmmgd.....', 'g....gmmmmgd....g', '.gg...ggggd...gg.', '..gggggggggggg...', '......ggggd......', '.....bbbbbbb.....']
const DASH = ['g..............', 'dgg..ggggg.....', '.dgggggggggg...', '..ddggggwwwg...', '....ggggwwrggg.', '....gggggggg...', '.....ggggmmm...', '......gggmmm..g', '......dgggg.gg.', '.....ggggggg...', '.....gggg......', '.....bbbbb.....']
/** One of the two goblins that run for their lives from the bear. */
const runaway = (p: Pixels, x: number, foot: number, view: 'front' | 'side' | 'back', step: number, f: RGB) => before(p, q => {
  const s = legs(step), lo = lit(f, 0.68), y = foot - 15 - (step % 2), eye = view === 'back' ? f : hex('#fff3d0'), ink = { g: f, d: lo, w: eye, r: view === 'back' ? f : hex('#d42a1a'), m: view === 'back' ? f : hex('#4a1418'), b: hex('#5d4a2c') }
  if (view === 'side') { bar(q, [x - 1, foot - 4], [x - 2 - s * 4, foot - (s > 0 ? 2 : 0)], 2.4, lo); bar(q, [x + 1, foot - 4], [x + 1 + s * 4, foot - (s < 0 ? 2 : 0)], 2.4, f); stamp(q, x - 7, y, DASH, ink); return }
  q.rect(x - 3, foot - 4, 2, s > 0 ? 2 : 4, f); q.rect(x + 1, foot - 4, 2, s < 0 ? 2 : 4, lo); stamp(q, x - 8, y, SCREAM, ink)
})

/** A raven far off: wings up, level and down. */
const FLOCK = [
  ['r...........r', 'kk.........tt', 'kkk...b...ttt', '.kkk.kkk.ttt.', '.kkkkkkkkttt.', '..kkkkkkkttt.', '....kkkkt....', '.....kkk.....', '....kkkkk....', '....kk.kk....'],
  ['.............', '......b......', '.....kkk.....', '..kkkkkkttt..', 'rkkkkkkkttttr', 'rkk.kkkkt.ttr', 'r....kkk....r', '.....kkk.....', '....kkkkk....', '....kk.kk....'],
  ['.............', '......b......', '.....kkk.....', '...kkkkkttt..', '..kkkkkkkttt.', '.kkk.kkk.ttt.', '.kk..kkk..tt.', 'r....kkk....r', '....kkkkk....', '....kk.kk....'],
]

export const HOBBIT = {
  // A mountain of dark fur in full roar, brown where the sun falls and green-black in the shade, one great paw out to swat; two goblins run for it.
  giganticBigBear: { w: 96, h: 62, body: 32, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), foot = 60, roar = d * 2
    const hi = hex('#6e5136'), mid = hex('#43352c'), lo = hex('#27332f'), tan = hex('#b58d5c'), claw = hex('#d8cba8'), maw = hex('#3a1216'), tongue = hex('#c0505a'), fang = hex('#fff0c0')
    const gob = hex('#c79a3a'), gob2 = hex('#a88a4a')
    const paw = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y - 3, 6, 4, lit(mid, t)); for (let i = -2; i <= 2; i++) q.rect(x + i * 2.4 + (side ? 2 : -0.5), y - 1, 1, 2, claw) }
    if (side) {
      const cx = 41, y = 29 + d
      runaway(p, 87, 54, 'side', step, gob2)
      before(p, q => { limb(q, [[cx - 14, y + 10], [cx - 12 - s * 4, y + 19], [cx - 13 - s * 8, 56]], 12, lo, 8); paw(q, cx - 12 - s * 8, foot - (s < 0 ? 2 : 0), 0.7) })
      before(p, q => { limb(q, [[cx + 15, y + 8], [cx + 20 + s * 4, y + 17], [cx + 20 + s * 8, 55]], 11, lo, 8); paw(q, cx + 21 + s * 8, foot - (s > 0 ? 3 : 0), 0.7) })
      before(p, q => { const f = fur(hi, mid, lo, cx, y, 27, 19); tufts(q, cx, y, 26, 18, -3.5, -0.5, 15, 5, f, -0.7); q.ellipse(cx, y, 27, 18.5, f); q.ellipse(cx + 14, y - 5, 15, 16, fur(hi, mid, lo, cx + 14, y - 3, 17, 18)); tufts(q, cx, y, 24, 17, 0.8, 2.4, 7, 4, lo, 0.5) })
      before(p, q => { limb(q, [[cx - 17, y + 8], [cx - 17 + s * 4, y + 19], [cx - 18 + s * 8, 56]], 15, fur(hi, mid, lo, cx - 17, y + 14, 12, 20), 9); paw(q, cx - 17 + s * 8, foot - (s > 0 ? 2 : 0), 1) })
      before(p, q => { limb(q, [[cx + 10, y + 5], [cx + 11 - s * 4, y + 17], [cx + 12 - s * 9, 55]], 14, fur(hi, mid, lo, cx + 10, y + 12, 12, 22), 9); paw(q, cx + 13 - s * 9, foot - (s < 0 ? 3 : 0), 1.08) })
      const hx = cx + 25, hy = y - 7
      before(p, q => { q.ellipse(hx + 2, hy - 11, 3.5, 4, lo) })
      before(p, q => {
        const f = fur(hi, mid, lo, hx, hy, 15, 14)
        tufts(q, hx - 1, hy + 1, 11, 11, 1.2, 4, 9, 5, f, 0.6); q.ellipse(hx, hy, 12.5, 11.5, f)
        q.poly([[hx + 3, hy + 6], [hx + 17, hy + 12 + roar], [hx + 16, hy + 16 + roar], [hx + 8, hy + 16 + roar], [hx - 3, hy + 10]], tan)
        q.poly([[hx + 2, hy + 3], [hx + 20, hy + 1], [hx + 17, hy + 12 + roar], [hx + 8, hy + 12 + roar], [hx + 1, hy + 7]], maw); q.poly([[hx + 5, hy + 8], [hx + 14, hy + 9 + roar], [hx + 15, hy + 12 + roar], [hx + 7, hy + 12 + roar]], tongue)
        q.poly([[hx + 1, hy - 4], [hx + 11, hy - 7], [hx + 21, hy - 5], [hx + 22, hy + 1], [hx + 12, hy + 4], [hx + 2, hy + 4]], tan); q.rect(hx + 18, hy - 7, 5, 4, INK); q.rect(hx + 19, hy - 7, 2, 1, hex('#77727a'))
        tooth(q, hx + 18.5, hy + 1, 3, 6, fang); tooth(q, hx + 12, hy + 3, 2.4, 3, fang); tooth(q, hx + 8, hy + 4, 2.4, 3, fang); tooth(q, hx + 15.5, hy + 13 + roar, 3, -5, fang); tooth(q, hx + 11, hy + 13 + roar, 2.4, -3, fang)
        q.poly([[hx + 2, hy - 7], [hx + 9, hy - 5], [hx + 8, hy - 2], [hx + 3, hy - 3]], INK); q.rect(hx + 5, hy - 5, 2, 2, hex('#ffc04a'))
      })
      before(p, q => { q.ellipse(hx - 6, hy - 11, 4.5, 5, mid); q.ellipse(hx - 5.5, hy - 10, 2.4, 3, hex('#6e4a3a')) })
      runaway(p, 79, 61, 'side', step + 2 & 3, gob); return
    }
    const cx = 48, y = 30 + d
    if (back) {
      runaway(p, 13, 54, 'back', step, gob)
      // The swatting paw is on its right.
      before(p, q => { limb(q, [[cx + 16, y - 4], [cx + 28, y - 7 - s * 2], [cx + 34, y - 1 - s * 4]], 13, lo, 9); for (let i = 0; i < 4; i++) q.line(cx + 30 + i * 2.5, y + 3 - s * 4, cx + 30 + i * 3, y + 6 - s * 4, claw, 1) })
      before(p, q => { q.ellipse(cx - 11, y - 20, 5, 5, mid); q.ellipse(cx + 11, y - 20, 5, 5, lo); q.ellipse(cx, y - 15, 14, 11, fur(hi, mid, lo, cx, y - 15, 14, 11)) })
      before(p, q => { q.ellipse(cx - 18, 46, 8, 12, mid); paw(q, cx - 19, foot - (s > 0 ? 3 : 0), 0.95) })
      before(p, q => { const f = fur(hi, mid, lo, cx, y, 25, 21); tufts(q, cx, y, 23, 20, -3.4, 0.3, 17, 5, f, 0.5); q.ellipse(cx, y + 1, 24, 21, f) })
      for (const u of [-1, 1]) before(p, q => { const x = cx + u * 12; q.ellipse(x, 47 + d, 10, 10, fur(hi, mid, lo, x, 48, 11, 12)); paw(q, x + u, foot - (s * u > 0 ? 2 : 0), u < 0 ? 1.05 : 0.85) })
      before(p, q => { tufts(q, cx, y + 11, 3, 3, 0, Math.PI, 4, 3, mid, 0); q.ellipse(cx, y + 11, 5, 4.5, fur(hi, mid, lo, cx, y + 11, 5, 5)) }); runaway(p, 84, foot, 'back', step + 2 & 3, gob2); return
    }
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(cx + 4 + u * 16, 47, 8, 10, lo); paw(q, cx + 4 + u * 17, 58 - (s * u < 0 ? 2 : 0), 0.7) } })
    before(p, q => { const f = fur(hi, mid, lo, cx + 1, y - 2, 26, 22); tufts(q, cx + 3, y - 3, 24, 21, -3.2, 0.5, 17, 5, f, 0.5); q.ellipse(cx + 3, y - 2, 25, 22, f) })
    before(p, q => { limb(q, [[cx + 15, y + 5], [cx + 17, y + 15], [cx + 15 + s, 55]], 15, fur(hi, mid, lo, cx + 14, y + 10, 14, 24), 10); paw(q, cx + 15 + s, foot - (s < 0 ? 3 : 0), 0.95) })
    // Out to swat: far up in one stride, down in the other.
    before(p, q => { const hx = cx - 35, hy = y + 6 - s * 6; limb(q, [[cx - 13, y - 2], [cx - 27, y - 5 - s * 3], [hx, hy]], 16, fur(hi, mid, lo, cx - 22, y, 18, 14), 11); tufts(q, cx - 22, y + 1 - s * 2, 9, 5, 0.6, 2.4, 4, 5, mid, 0.2); for (let i = 0; i < 5; i++) bar(q, [hx - 5 + i * 2.6, hy + 4], [hx - 6 + i * 2.6, hy + 9], 2, claw, 0.8) })
    const hx = cx - 3, hy = y - 5
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(hx + u * 12, hy - 12, 5, 5.5, u < 0 ? hi : mid); q.ellipse(hx + u * 12, hy - 11, 2.6, 3.2, hex('#5c3a30')) } })
    before(p, q => {
      const f = fur(hi, mid, lo, hx, hy, 17, 17)
      tufts(q, hx, hy + 1, 14, 13, -0.3, 3.44, 15, 5, f, 0.3); q.ellipse(hx, hy, 15.5, 14, f)
      q.ellipse(hx, hy + 9 + roar / 2, 10.5, 12 + roar / 2, tan)
      q.ellipse(hx, hy + 11 + roar / 2, 8.5, 8 + roar / 2, maw); q.ellipse(hx, hy + 15 + roar, 5, 3.6, tongue); q.rect(hx - 1, hy + 12 + roar, 1, 5, lit(tongue, 0.75))
      q.ellipse(hx, hy + 1, 7.5, 5, tan); q.poly([[hx - 4, hy - 3], [hx + 4, hy - 3], [hx + 3, hy + 1], [hx, hy + 2], [hx - 3, hy + 1]], INK); q.rect(hx - 2, hy - 2, 2, 1, hex('#77727a'))
      for (const u of [-1, 1]) {
        tooth(q, hx + u * 5.5, hy + 5, 3.4, 7, fang); tooth(q, hx + u * 5.5, hy + 18 + roar, 3, -5, fang); tooth(q, hx + u * 2, hy + 6, 2, 2, fang); tooth(q, hx + u * 2, hy + 19 + roar, 2, -2, fang)
        const x = hx + u * 8; q.poly([[x - u * 4, hy - 2], [x + u * 4, hy - 6], [x + u * 3, hy - 1], [x - u * 1, hy]], INK); q.rect(x - 1, hy - 3, 2, 2, hex('#ffc04a')); bar(q, [x - u * 5, hy - 4], [x + u * 4, hy - 8], 2, lo)
      }
    })
    runaway(p, 85, 50, 'front', step, gob2); runaway(p, 77, 61, 'front', step + 2 & 3, gob)
  } },

  // Gray and shaggy against a burning sky, a slab of the mountain over his head, teeth around his neck and tusks at his belt.
  stoneGiantOfHighPass: { w: 72, h: 92, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), cx = 36, foot = 90, heave = d * 2
    const skin = hex('#968f8a'), dim = hex('#665f60'), hairs = hex('#c3bdb4'), pelt = hex('#4b4142'), cloth = hex('#4a4246'), rock = hex('#5a5153'), deep = hex('#3a3336'), lava = hex('#ff6a2c'), hot = hex('#ffb255'), bone = hex('#efe6cf')
    const boot = (q: Pixels, x: number, y: number, t: number) => { q.poly([[x - 6, y - 7], [x + 5, y - 7], [x + (side ? 10 : 6), y], [x - 7, y]], lit(pelt, t)); q.line(x - 6, y - 7, x + 5, y - 7, lit(hairs, 0.7 * t), 1) }
    const stone: Fill = (x, y) => ((x * 3 + y * 7) % 23 < 2 ? deep : (x + y * 4) % 19 < 4 ? lit(rock, 1.15) : rock)
    const hands = (q: Pixels, x: number, y: number, t: number) => { q.rect(x - 4, y - 3, 8, 6, lit(skin, t)); for (let i = 0; i < 4; i++) q.rect(x - 4 + i * 2, y - 5, 1, 4, lit(skin, t * (i % 2 ? 0.8 : 1.1))) }
    const ragged = (q: Pixels, x: number, y: number, n: number, dir: number) => { for (let i = 0; i < n; i++) bar(q, [x + dir * i * 2.6, y - 2], [x + dir * (i * 2.6 + 1) + s, y + 7 + ((i * 5) % 7)], 4, i % 2 ? pelt : lit(pelt, 0.8), 1) }
    if (side) {
      const lift = heave
      before(p, q => { limb(q, [[cx, 62], [cx - 1 - s * 4, 72], [cx - 1 - s * 8, 82]], 13, lit(cloth, 0.7), 10); boot(q, cx - 1 - s * 8, foot - (s < 0 ? 3 : 0), 0.75) })
      before(p, q => { limb(q, [[cx + 3, 37 + d], [cx + 11, 29 + lift], [cx + 9, 18 + lift]], 9, dim, 8) })
      before(p, q => { limb(q, [[cx, 62], [cx + s * 5, 72], [cx + s * 8, 82]], 14, cloth, 11); boot(q, cx + s * 8, foot - (s > 0 ? 3 : 0), 1) })
      before(p, q => { q.poly([[cx - 10, 36 + d], [cx + 6, 34 + d], [cx + 13, 50 + d], [cx + 11, 62], [cx - 9, 62], [cx - 13, 48 + d]], slab(skin, cx - 12, 28)); q.ellipse(cx + 4, 53 + d, 11, 9, ball(skin, cx + 4, 53 + d, 11, 9)) })
      before(p, q => { q.rect(cx - 10, 60 + d, 24, 5, deep); q.rect(cx + 2, 60 + d, 4, 5, hairs); ragged(q, cx - 9, 66, 9, 1) }); before(p, q => { limb(q, [[cx - 4, 64 + d], [cx - 1, 69 + d], [cx + 4, 70 + d]], 3.4, bone, 1) })
      before(p, q => { q.ellipse(cx - 8, 41 + d, 9, 9, ball(pelt, cx - 8, 41 + d, 9, 9)); ragged(q, cx - 15, 46 + d, 6, 1) })
      // His head, with the nose first.
      before(p, q => { const hx = cx + 8, hy = 33 + d; q.ellipse(hx, hy, 8, 9, ball(skin, hx, hy, 8, 9)); q.poly([[hx + 4, hy - 3], [hx + 13, hy + 2], [hx + 11, hy + 5], [hx + 5, hy + 4]], lit(skin, 1.1)); q.rect(hx + 2, hy - 4, 6, 2, dim); q.rect(hx + 4, hy - 2, 2, 2, INK); q.rect(hx + 3, hy + 6, 5, 2, INK); q.rect(hx + 4, hy + 6, 1, 1, bone); q.rect(hx + 6, hy + 7, 1, 1, bone); q.poly([[hx + 6, hy - 9], [hx + 2, hy - 4], [hx, hy + 6], [hx + 1, hy + 15], [hx - 5, hy + 18 - s], [hx - 11, hy + 13 - s], [hx - 9, hy - 5], [hx - 3, hy - 10]], (x, y) => ((x * 2 - Math.floor(y / 4)) % 6 < 2 ? lit(hairs, 0.72) : hairs)) })
      for (let i = 0; i < 4; i++) before(p, q => bar(q, [cx + 7 + i * 2.5, 50 + d - i * 0.8], [cx + 8 + i * 2.6, 55 + d - i], 3, bone, 1))
      before(p, q => { q.poly([[cx - 11, 16 + lift], [cx - 13, 6 + lift], [cx - 5, 2 + lift], [cx + 15, 3 + lift], [cx + 18, 10 + lift], [cx + 13, 17 + lift]], (x, y) => (y < 6 + lift ? hot : (x * 5 + y * 3) % 17 < 3 ? hex('#8a4a34') : x < cx - 6 ? hex('#a8502e') : hex('#c86a38'))) })
      before(p, q => { limb(q, [[cx - 4, 39 + d], [cx - 9, 29 + lift], [cx - 1, 19 + lift]], 11, slab(skin, cx - 14, 18), 9); hands(q, cx, 17 + lift, 1.05); for (let i = 0; i < 3; i++) q.line(cx - 9 + i * 2.5, 24 + lift - i * 2.5, cx - 3 + i * 2.5, 28 + lift - i * 2.5, deep) })
      rim(p, lava, [[-1, 0]], (_, y) => y > 18); rim(p, hot, [[0, -1]], (_, y) => y > 18 && y < 46); return
    }
    const e = back ? -1 : 1, lift = heave
    for (const u of [-1, 1]) before(p, q => { const up = s * u > 0 ? 3 : 0; limb(q, [[cx + u * 6, 64], [cx + u * 8, 74 - up / 2], [cx + u * 9, 83 - up]], 13, u < 0 ? cloth : lit(cloth, 0.8), 11); boot(q, cx + u * 9, foot - up, u < 0 ? 1 : 0.85) })
    for (const u of [-1, 1]) before(p, q => ragged(q, cx + u * 17, 38 + d, 3, u))
    before(p, q => { q.poly([[cx - 19, 38 + d], [cx - 10, 33 + d], [cx + 10, 33 + d], [cx + 19, 38 + d], [cx + 16, 52 + d], [cx + 14, 64], [cx - 14, 64], [cx - 16, 52 + d]], slab(skin, cx - 18, 36)); q.ellipse(cx, 55 + d, 14, 10, ball(skin, cx, 55 + d, 14, 10)) })
    if (!back) { p.rect(cx, 58 + d, 2, 2, dim); p.line(cx - 10, 49 + d, cx - 3, 51 + d, dim); p.line(cx + 3, 51 + d, cx + 10, 49 + d, dim) }
    else before(p, q => { q.poly([[cx - 18, 36 + d], [cx + 18, 36 + d], [cx + 13, 56 + d], [cx + 4, 60 + d + s], [cx, 55 + d], [cx - 6, 61 + d - s], [cx - 13, 55 + d]], (x, y) => ((x * 3 + y * 2) % 9 < 2 ? lit(pelt, 1.25) : pelt)) })
    before(p, q => { q.rect(cx - 15, 61 + d, 30, 5, deep); for (let i = 0; i < 6; i++) q.rect(cx - 13 + i * 5, 62 + d, 2, 2, hairs); ragged(q, cx - 13, 67, 11, 1) })
    if (!back) before(p, q => { for (const u of [-1, 1]) limb(q, [[cx + u * 9 - 2, 62 + d], [cx + u * 9 + 2, 67 + d], [cx + u * 9 - 1, 73 + d]], 4, bone, 1) })
    before(p, q => { const a = cx - 27, b = cx + 27, y = lift, lo: Fill = (x, v) => (v > 13 + y ? deep : stone(x, v) as RGB); q.poly([[a, 7 + y], [a + 8, 2 + y], [b - 4, 2 + y], [b, 8 + y], [b - 3, 16 + y], [cx, 19 + y], [a + 5, 17 + y]], lo); q.poly(e > 0 ? [[a, 7 + y], [a + 8, 2 + y], [a + 12, 8 + y], [a + 5, 17 + y]] : [[b, 8 + y], [b - 4, 2 + y], [b - 12, 8 + y], [b - 3, 16 + y]], (x, v) => ((x + v * 2) % 11 < 2 ? lava : hex('#d8703a'))); q.line(a + 8, 2 + y, b - 5, 2 + y, hot, 1); q.line(a + 10, 3 + y, b - 9, 3 + y, lit(rock, 1.3)) })
    for (const u of [-1, 1]) before(p, q => { const x = cx + u * 20, t = u < 0 ? 1.05 : 0.8; limb(q, [[cx + u * 16, 40 + d], [cx + u * 25, 31 + lift], [x, 19 + lift]], 12, lit(skin, t), 9); hands(q, x, 17 + lift, t); if (u * e < 0) for (let i = 0; i < 4; i++) q.line(x + u * (4 - i) - 5, 21 + lift + i * 2, x + u * (4 - i) + 5, 22 + lift + i * 2, deep); tufts(q, cx + u * 17, 39 + d, 5, 5, 0.3, 2.9, 5, 5, pelt, 0); q.ellipse(cx + u * 16, 39 + d, 6, 5, ball(pelt, cx + u * 16, 39 + d, 6, 5)) })
    const hy = 33 + d, strand: Fill = (x, y) => ((x * 2 + Math.floor(y / 5)) % 6 < 2 ? lit(hairs, 0.72) : hairs)
    if (back) before(p, q => { q.ellipse(cx, hy, 11, 11, strand); q.poly([[cx - 11, hy], [cx + 11, hy], [cx + 12, hy + 14], [cx + 7, hy + 19 + s], [cx + 2, hy + 15], [cx - 4, hy + 20 - s], [cx - 12, hy + 14]], strand) })
    else {
      before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 2, hy - 10], [cx + u * 9, hy - 7], [cx + u * 12, hy + 4], [cx + u * 13, hy + 15 + s * u], [cx + u * 8, hy + 17 - s * u], [cx + u * 5, hy + 8]], strand); q.ellipse(cx, hy - 4, 9, 7, strand) })
      before(p, q => {
        q.poly([[cx - 4, hy - 8], [cx + 4, hy - 8], [cx + 8, hy - 2], [cx + 7, hy + 7], [cx + 3, hy + 11], [cx - 3, hy + 11], [cx - 7, hy + 7], [cx - 8, hy - 2]], slab(skin, cx - 8, 16))
        for (const u of [-1, 1]) { q.rect(cx + u * 4 - 2, hy - 1, 4, 3, INK); q.rect(cx + u * 4 - 0.5, hy, 1, 1, hot); bar(q, [cx + u, hy - 1], [cx + u * 8, hy - 4], 2.6, dim) }
        q.poly([[cx - 1, hy - 3], [cx + 2, hy - 3], [cx + 4, hy + 4], [cx + 2, hy + 6], [cx - 2, hy + 6], [cx - 4, hy + 4]], lit(skin, 1.35)); q.line(cx - 4, hy + 5, cx - 2, hy + 6, dim); q.line(cx + 3, hy + 2, cx + 4, hy + 4, dim, 1); q.rect(cx - 2, hy + 5, 1, 1, INK); q.rect(cx + 1, hy + 5, 1, 1, INK)
        q.rect(cx - 4, hy + 7, 9, 3 + d, INK); q.rect(cx - 3, hy + 7, 2, 2, bone); q.rect(cx + 2, hy + 7, 1, 1, bone); q.rect(cx + 1, hy + 9 + d, 2, 1, bone)
      })
      for (const [x, y, l] of [[-9, 46, 5], [-5, 48, 6], [0, 49, 7], [5, 48, 6], [9, 46, 5]]) before(p, q => bar(q, [cx + x, y + d], [cx + x * 1.15, y + l + d], 4, bone, 1))
    }
    rim(p, lava, [[-1, 0], [1, 0]], (_, y) => y > 18 + lift); rim(p, hot, [[0, -1]], (x, y) => y > 30 && y < 42 && Math.abs(x - cx) > 11)
  } },

  // A great gray warg with its jaws wide, spiked plates strapped over its shoulders, moonlight along its back.
  headOfTheHunt: { w: 88, h: 62, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), foot = 60, bite = d * 2
    const hi = hex('#9a93a6'), mid = hex('#6a6478'), lo = hex('#413f56'), moon = hex('#a5e6f5'), iron = hex('#7c879c'), dark = hex('#3a4258'), strap = hex('#8a4038'), claw = hex('#b8484a'), maw = hex('#4a1018'), tongue = hex('#d05058'), fang = hex('#ffdf8a'), eye = hex('#ff7a22')
    const paw = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y - 2, 5, 3.2, lit(mid, t)); for (const u of [-3.5, -0.5, 2.5]) q.rect(x + u + (side ? 1.5 : 0), y - 1, 2, 2, lit(claw, t)) }
    const plateAt = (q: Pixels, x: number, y: number, w: number, h: number, u: number) => { q.poly([[x - w, y - h], [x + w, y - h], [x + w * 0.8 + u, y + h], [x - w * 0.8 + u, y + h]], slab(iron, x - w, w * 2)); q.rect(x - w + 1, y - h, w * 2 - 2, 1, lit(iron, 1.5)); q.rect(x - 0.5, y, 1, 1, dark) }
    const spike = (q: Pixels, x: number, y: number, u: number, v: number) => { bar(q, [x, y], [x + u, y + v], 5, iron, 0.8); q.line(x - 1, y, x + u - 0.5, y + v, lit(iron, 1.6)) }
    if (side) {
      const cx = 39, y = 31 + d
      before(p, q => limb(q, [[cx - 20, y - 1], [cx - 27, y - 1 - s], [cx - 31, y + 5 - s * 2], [cx - 34, y + 12 - s * 3]], 8, fur(hi, mid, lo, cx - 27, y + 2, 9, 9), 5))
      before(p, q => { limb(q, [[cx - 14, y + 4], [cx - 11 - s * 5, y + 13], [cx - 17 - s * 6, y + 19], [cx - 15 - s * 8, 57]], 10, lo, 5); paw(q, cx - 13 - s * 8, foot - (s < 0 ? 2 : 0), 0.7) })
      before(p, q => { limb(q, [[cx + 15, y + 5], [cx + 17 + s * 5, y + 16], [cx + 17 + s * 10, 56]], 9, lo, 6); paw(q, cx + 19 + s * 10, foot - (s > 0 ? 3 : 0), 0.7) })
      before(p, q => { const f = fur(hi, mid, lo, cx, y, 26, 15); tufts(q, cx - 4, y, 20, 11, -2.9, -1, 9, 5, f, -0.9); q.ellipse(cx - 6, y, 19, 11, f); q.ellipse(cx + 11, y - 1, 15, 15, fur(hi, mid, lo, cx + 11, y - 1, 16, 15)); tufts(q, cx + 11, y, 13, 14, 0.5, 2.1, 6, 6, lo, 0.4) })
      before(p, q => { limb(q, [[cx - 16, y + 3], [cx - 12 + s * 5, y + 13], [cx - 19 + s * 6, y + 19], [cx - 17 + s * 8, 57]], 13, fur(hi, mid, lo, cx - 15, y + 10, 10, 18), 6); paw(q, cx - 15 + s * 8, foot - (s > 0 ? 2 : 0), 1) })
      before(p, q => { limb(q, [[cx + 9, y + 5], [cx + 10 - s * 5, y + 16], [cx + 10 - s * 10, 56]], 11, fur(hi, mid, lo, cx + 9, y + 12, 10, 20), 7); paw(q, cx + 12 - s * 10, foot - (s < 0 ? 3 : 0), 1.05) })
      // Its harness, shingled from the withers down.
      before(p, q => { for (const [x, u, v] of [[-3, -5, -9], [4, -4, -11], [11, -2, -11]]) spike(q, cx + x, y - 11 - (x > 0 ? 3 : 0), u, v) })
      before(p, q => { bar(q, [cx + 1, y - 10], [cx + 15, y + 14], 2.4, strap); bar(q, [cx - 9, y - 8], [cx - 4, y + 11], 2.4, strap) })
      for (const [x, v] of [[-5, 1], [2, 5], [9, 6], [-4, -6], [3, -4], [10, -4]]) before(p, q => plateAt(q, cx + x, y + v, 4, 5, 0))
      const hx = cx + 24, hy = y - 10
      before(p, q => q.poly([[hx - 5, hy - 5], [hx - 4, hy - 15], [hx + 3, hy - 6]], lo))
      before(p, q => {
        const f = fur(hi, mid, lo, hx - 1, hy, 13, 13)
        tufts(q, hx - 4, hy + 3, 9, 10, 1, 3.9, 8, 7, f, 0.5); q.ellipse(hx - 2, hy, 10, 9.5, f)
        q.poly([[hx, hy + 4], [hx + 15, hy + 11 + bite], [hx + 14, hy + 14 + bite], [hx + 6, hy + 14 + bite], [hx - 5, hy + 9]], mid)
        q.poly([[hx, hy + 2], [hx + 18, hy - 2], [hx + 15, hy + 11 + bite], [hx + 6, hy + 10 + bite], [hx - 1, hy + 6]], maw); q.poly([[hx + 4, hy + 6], [hx + 13, hy + 7 + bite], [hx + 13, hy + 10 + bite], [hx + 6, hy + 10 + bite]], tongue)
        q.poly([[hx - 1, hy - 5], [hx + 8, hy - 8], [hx + 19, hy - 7], [hx + 20, hy - 3], [hx + 10, hy + 1], [hx, hy + 3]], (_, v) => (v < hy - 5 ? hi : mid)); q.rect(hx + 17, hy - 9, 4, 4, INK)
        tooth(q, hx + 17, hy - 2, 3, 7, fang); for (let i = 0; i < 4; i++) tooth(q, hx + 4 + i * 3, hy + 2 - i * 0.7, 2.4, 3, fang); tooth(q, hx + 13.5, hy + 12 + bite, 3, -6, fang); tooth(q, hx + 9, hy + 11 + bite, 2.4, -3, fang)
        q.poly([[hx - 1, hy - 6], [hx + 7, hy - 4], [hx + 2, hy - 1]], INK); q.rect(hx + 2, hy - 4, 3, 2, eye)
      })
      before(p, q => { q.poly([[hx - 11, hy - 3], [hx - 13, hy - 13], [hx - 3, hy - 7]], mid) })
      rim(p, moon, [[0, -1]], (x, v) => v < y - 2 && x < hx + 10); return
    }
    const cx = 44, y = 32 + d
    if (back) {
      before(p, q => { for (const u of [-1, 1]) { limb(q, [[cx + u * 9, y + 8], [cx + u * 12, 56 - (s * u < 0 ? 3 : 0)]], 7, lo, 6); paw(q, cx + u * 12, foot - 1 - (s * u < 0 ? 3 : 0), 0.7) } })
      before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 2, y - 21], [cx + u * 10, y - 29], [cx + u * 10, y - 16]], u < 0 ? mid : lo); q.ellipse(cx, y - 15, 11, 9, fur(hi, mid, lo, cx, y - 15, 11, 9)) })
      before(p, q => { const f = fur(hi, mid, lo, cx, y - 2, 18, 18); tufts(q, cx, y - 2, 16, 16, -0.6, 3.7, 14, 5, f, 0.3); q.ellipse(cx, y - 2, 17.5, 16, f) })
      before(p, q => { for (const u of [-1, 1]) { spike(q, cx + u * 14, y - 11, u * 7, -8) } })
      for (const [x, v] of [[-12, -6], [12, -6], [0, -10], [-6, -2], [6, -2], [0, 3]]) before(p, q => plateAt(q, cx + x, y + v, 4.5, 5, 0))
      for (const u of [-1, 1]) before(p, q => { const up = s * u > 0 ? 3 : 0; q.ellipse(cx + u * 9, y + 13, 7.5, 10, fur(hi, mid, lo, cx + u * 9, y + 13, 8, 11)); limb(q, [[cx + u * 9, y + 17], [cx + u * 10, 56 - up]], 7, u < 0 ? mid : lo, 6); paw(q, cx + u * 10, foot - up, u < 0 ? 1.05 : 0.85) })
      before(p, q => limb(q, [[cx, y + 4], [cx + 2 + s * 2, y + 11], [cx + 1 + s * 5, y + 20]], 6, fur(hi, mid, lo, cx, y + 12, 6, 11), 4)); rim(p, moon, [[0, -1]], (_, v) => v < y - 2); return
    }
    before(p, q => { for (const u of [-1, 1]) { limb(q, [[cx + u * 11, y + 8], [cx + u * 14, 55]], 9, lo, 6); paw(q, cx + u * 14, foot - 2 - (s * u < 0 ? 2 : 0), 0.7) } })
    before(p, q => { spike(q, cx - 13, y - 14, -8, -8); spike(q, cx + 13, y - 14, 8, -8); spike(q, cx - 18, y - 6, -9, -4); spike(q, cx + 18, y - 6, 9, -4) })
    before(p, q => { const f = fur(hi, mid, lo, cx, y - 2, 20, 19); tufts(q, cx, y - 2, 17, 16, -0.4, 3.6, 13, 6, f, 0.3); q.ellipse(cx, y - 2, 19, 17, f) })
    before(p, q => { bar(q, [cx - 17, y - 4], [cx + 2, y + 14], 2.4, strap); bar(q, [cx + 17, y - 4], [cx - 2, y + 14], 2.4, strap); q.rect(cx - 2, y + 12, 4, 4, iron) })
    for (const u of [-1, 1]) for (const [x, v] of [[18, 2], [15, -7]]) before(p, q => plateAt(q, cx + u * x, y + v, 4.5, 5.5, -u))
    for (const u of [-1, 1]) before(p, q => { const up = s * u > 0 ? 9 : 0, t = u < 0 ? 1.05 : 0.85; limb(q, up ? [[cx + u * 9, y + 8], [cx + u * 12, y + 15], [cx + u * 7, 55 - up]] : [[cx + u * 9, y + 8], [cx + u * 10, 56]], 9, lit(mid, t), 7); q.line(cx + u * 9 - 2, y + 11, cx + u * 9 + 2, y + 12, claw); paw(q, cx + u * (up ? 7 : 10), foot - up, t) })
    const hy = y - 10
    before(p, q => { for (const u of [-1, 1]) q.poly([[cx + u * 4, hy - 8], [cx + u * 14, hy - 17], [cx + u * 12, hy - 2]], u < 0 ? mid : lo); for (const u of [-1, 1]) q.poly([[cx + u * 8, hy - 8], [cx + u * 12, hy - 13], [cx + u * 11, hy - 4]], hex('#3a2c3e')) })
    before(p, q => {
      const f = fur(hi, mid, lo, cx, hy, 14, 14)
      tufts(q, cx, hy + 2, 11, 10, -0.2, 3.34, 11, 6, f, 0.2); q.ellipse(cx, hy, 12.5, 10.5, f)
      q.poly([[cx - 8, hy + 2], [cx + 8, hy + 2], [cx + 6, hy + 18 + bite], [cx + 3, hy + 20 + bite], [cx - 3, hy + 20 + bite], [cx - 6, hy + 18 + bite]], lo); q.poly([[cx - 7, hy + 3], [cx + 7, hy + 3], [cx + 5, hy + 16 + bite], [cx, hy + 18 + bite], [cx - 5, hy + 16 + bite]], maw); q.ellipse(cx, hy + 14 + bite, 3.6, 3.6, tongue)
      q.poly([[cx - 4, hy - 8], [cx + 4, hy - 8], [cx + 7, hy + 2], [cx + 5, hy + 5], [cx - 5, hy + 5], [cx - 7, hy + 2]], slab(hi, cx - 7, 14)); q.rect(cx - 3, hy - 1, 6, 4, INK); q.rect(cx - 2, hy - 1, 2, 1, hex('#8a88a0'))
      for (const u of [-1, 1]) { tooth(q, cx + u * 5, hy + 4, 3.4, 8, fang); tooth(q, cx + u * 1.5, hy + 5, 2.4, 3, fang); tooth(q, cx + u * 4, hy + 17 + bite, 3, -6, fang); q.poly([[cx + u * 4, hy - 2], [cx + u * 11, hy - 7], [cx + u * 10, hy - 1], [cx + u * 7, hy + 1]], INK); q.rect(cx + u * 8 - 1.5, hy - 3, 3, 2, eye) }
    }); rim(p, moon, [[0, -1]], (_, v) => v < y - 4)
  }, spark(p, view, step) {
    if (view === 'back') return
    const d = sink(step), f = hex('#ffd070')
    if (view === 'side') p.rect(67, 17 + d, 1, 1, f); else { p.rect(36, 19 + d, 1, 1, f); p.rect(51, 19 + d, 1, 1, f) }
  } },

  // A raven the color of oil with rose-tipped quills and a rusty breast, a forked twig in its bill, and its flock about it in the snow.
  ravenhillFlock: { w: 96, h: 76, body: 38, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', beat = [0.35, 1, 0.35, -0.55][step & 3], bob = step === 3 ? -1 : step === 1 ? 1 : 0
    const ink = hex('#27323c'), teal = hex('#2c5a60'), sheen = hex('#4a8a88'), rose = hex('#d98a8a'), rust = hex('#8e5148'), horn = hex('#4a4856'), twig = hex('#a8794a'), leg = hex('#6b4f4a')
    /** From the shoulder out at an angle: quills fanned along the arm, the outer ones long and rosy. */
    const wing = (q: Pixels, x: number, y: number, dir: number, a: number, len: number, t: number) => {
      const wx = x + dir * Math.cos(a) * len * 0.45, wy = y - Math.sin(a) * len * 0.45, n = 9
      for (let i = 0; i <= n; i++) {
        const k = i / n, u = x + (wx - x) * Math.min(1, k * 1.5), v = y + (wy - y) * Math.min(1, k * 1.5), b = -1.35 + (a + 1.5) * k, long = len * (0.36 + 0.24 * k), ex = u + dir * Math.cos(b) * long, ey = v - Math.sin(b) * long, mx = u + (ex - u) * 0.6, my = v + (ey - v) * 0.6
        bar(q, [u, v], [mx, my], 6, lit(i % 2 ? teal : ink, t), 5); bar(q, [mx, my], [ex, ey], 5, lit(k > 0.35 ? i % 2 ? rose : lit(rose, 0.78) : i % 2 ? teal : ink, t), 1.6)
      }
      limb(q, [[x, y], [wx, wy]], 7, lit(teal, t), 5); bar(q, [x, y - 2], [wx, wy - 1.5], 2, lit(sheen, t))
    }
    const foot = (q: Pixels, x: number, y: number, t: number) => { q.line(x, y - 6, x, y - 2, lit(leg, t), 2); for (const u of [-3, 0, 3]) q.line(x, y - 2, x + u, y + 1, lit(leg, t), 1); q.set(x - 3, y + 1, INK); q.set(x + 3, y + 1, INK) }
    /** One of the others, small and far off. */
    const other = (x: number, y: number, flip: boolean, k: number) => before(p, q => stamp(q, x - 6, y - 5, FLOCK[[1, 0, 1, 2][(step + k) & 3]], { k: ink, t: teal, b: hex('#8a8694'), r: rose }, flip))
    other(11, 61 + bob, false, 1); other(84, 64 - bob, true, 2); other(side ? 13 : 48, side ? 10 - bob : 8 - bob, !side, 3)
    if (side) {
      const cx = 46, y = 51 - bob
      before(p, q => wing(q, cx + 7, y - 4, 1, 1.9 * (beat + 0.55) / 1.55 - 0.35, 33, 0.72))
      before(p, q => { for (let i = 0; i < 5; i++) bar(q, [cx - 12, y + 1], [cx - 33 + Math.abs(i - 2), y - 4 + i * 3.4 + bob], 5, i % 2 ? rose : teal, 3) })
      before(p, q => { foot(q, cx - 2 - bob, y + 17, 0.75) }); before(p, q => { foot(q, cx + 3 + bob, y + 20, 1); limb(q, [[cx, y + 7], [cx + 3 + bob, y + 13]], 6, ink, 3) })
      before(p, q => { q.ellipse(cx, y + 1, 17, 9, (x, v) => (v > y + 3 - (x - cx) * 0.15 ? (x + v * 2) % 5 < 1 ? lit(rust, 0.75) : rust : v < y - 4 ? teal : ink)); q.ellipse(cx + 15, y - 4, 9, 8, (x, v) => (v > y + 1 ? (x + v) % 4 < 1 ? lit(rust, 0.75) : rust : v < y - 8 ? sheen : x + v < cx + y + 8 ? teal : ink)); for (let i = 0; i < 4; i++) tooth(q, cx + 9 + i * 3, y + 3, 4, 4, i % 2 ? rust : lit(rust, 0.75)) })
      before(p, q => { q.poly([[cx + 21, y - 8], [cx + 30, y - 6], [cx + 36, y - 1], [cx + 34, y + 1], [cx + 22, y - 2]], (_, v) => (v < y - 5 ? lit(horn, 1.35) : horn)); q.poly([[cx + 21, y], [cx + 32, y + 3], [cx + 21, y + 4]], lit(horn, 0.8)) })
      before(p, q => { q.line(cx + 24, y - 1, cx + 29, y + 3, twig, 2); limb(q, [[cx + 29, y + 1], [cx + 35, y - 7], [cx + 38, y - 18]], 2.6, twig, 2); q.line(cx + 29, y + 2, cx + 30, y + 9, twig, 2); q.line(cx + 34, y - 6, cx + 41, y - 9, twig, 2) })
      p.rect(cx + 18, y - 8, 4, 4, INK); p.rect(cx + 19, y - 7, 2, 2, hex('#e0a050')); p.set(cx + 19, y - 7, WHITE)
      before(p, q => wing(q, cx + 2, y - 3, -1, 1.75 * (beat + 0.55) / 1.55 - 0.45, 41, 1)); return
    }
    const cx = 48, y = 48 - bob, a = beat * 0.95
    for (const u of [-1, 1]) before(p, q => wing(q, cx + u * 6, y - 4, u, a, 40, u < 0 ? 1.08 : 0.85))
    const hy = y - 12, nod = bob
    const stick = (q: Pixels) => { limb(q, [[cx - 20, hy + 1 - nod], [cx - 8, hy + 7], [cx + 12, hy + 6 + nod]], 2.6, twig, 2); q.line(cx - 14, hy + 3, cx - 19, hy + 9, twig, 2); q.line(cx + 11, hy + 6, cx + 16, hy + 2, twig, 2) }
    if (back) before(p, stick)
    if (!back) before(p, q => { for (let i = 0; i < 5; i++) bar(q, [cx, y + 4], [cx - 8 + i * 4, y + 20 - Math.abs(i - 2)], 5, i % 2 ? lit(rose, 0.7) : lit(teal, 0.8), 3) })
    if (!back) { for (const u of [-1, 1]) before(p, q => { limb(q, [[cx + u * 4, y + 9], [cx + u * 6, y + 15 + bob * u]], 6, ink, 3); foot(q, cx + u * 6, y + 23 + bob * u, u < 0 ? 1.1 : 0.9) }) }
    else for (const u of [-1, 1]) before(p, q => foot(q, cx + u * 7, y + 21 + bob * u, 0.8))
    before(p, q => { q.ellipse(cx, y + 2, 10.5, 12, back ? ball(teal, cx, y + 2, 11, 12) : (x, v) => (v < y - 3 ? ink : (x + v * 3) % 7 < 2 ? lit(rust, 0.75) : x > cx + 5 ? lit(rust, 0.85) : rust)) })
    if (back) before(p, q => { for (let i = 0; i < 5; i++) bar(q, [cx + (i - 2), y + 7], [cx - 11 + i * 5.5, y + 25 - Math.abs(i - 2)], 5, i % 2 ? teal : ink, 4); for (let i = 0; i < 5; i++) bar(q, [cx - 8 + i * 4, y + 20 - Math.abs(i - 2)], [cx - 11 + i * 5.5, y + 26 - Math.abs(i - 2)], 4, rose, 3) })
    before(p, q => { for (let i = 0; i < 5; i++) tooth(q, cx - 8 + i * 4, hy + 6, 5, 6, i % 2 ? ink : back ? sheen : rust); q.ellipse(cx, hy, 9, 8.5, ball(teal, cx, hy, 9, 8.5)); q.rect(cx - 3, hy - 9, 2, 2, sheen); q.rect(cx + 1, hy - 10, 2, 2, teal) })
    if (back) return
    before(p, q => q.poly([[cx - 4, hy + 5], [cx + 4, hy + 5], [cx, hy + 12]], lit(horn, 0.75))); before(p, stick)
    before(p, q => q.poly([[cx - 4, hy - 1], [cx + 4, hy - 1], [cx + 4, hy + 4], [cx + 1, hy + 11], [cx - 1, hy + 11], [cx - 4, hy + 4]], (x, v) => (x < cx - 1 ? lit(horn, 1.45) : v > hy + 7 ? lit(horn, 0.7) : horn)))
    for (const u of [-1, 1]) { p.rect(cx + u * 6 - 2, hy - 3, 4, 4, INK); p.rect(cx + u * 6 - 1, hy - 2, 2, 2, hex('#e0a050')); p.set(cx + u * 6 - 1, hy - 2, WHITE) }
  }, spark(p, _view, step) {
    for (const [x, y, k] of [[24, 8, 0], [68, 18, 3], [32, 66, 5], [66, 66, 2], [5, 32, 4], [90, 36, 1]]) { const v = 3 + ((y + step * 2 + k) % 68); if (!p.solid(x, v) && !p.solid(x + 1, v)) p.rect(x + (step + k) % 2, v, 2, 1, hex('#dff2fa')) }
  } },

  // A broad dwarf with a cloud of black curls and a beaded beard, an apron and great gloves, and the red axe she has just had out of the melt.
  ironHillsBlacksmith: { w: 78, h: 50, body: 38, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', s = legs(step), d = sink(step), foot = 48, cx = side ? 33 : 39
    const skin = hex('#a0663f'), curl = hex('#2c2228'), coat = hex('#3b3a50'), trim = hex('#d9a441'), red = hex('#b02c34'), apron = hex('#9a7350'), glove = hex('#7a4a2c'), axe = hex('#c32b3c'), hot = hex('#ffb13a'), wood = hex('#6b4630'), rope = hex('#d0b080')
    const puff = (q: Pixels, at: number[][]) => at.forEach(([x, y, r], i) => { q.ellipse(x, y, r, r, i % 3 ? curl : lit(curl, 1.18)); q.set(x - r * 0.4, y - r * 0.4, hex('#6a5058')) })
    const boot = (q: Pixels, x: number, lift: number, t: number) => { q.rect(x - 3, foot - 7 - lift, 6, 5, lit(hex('#4a3a3a'), t)); q.rect(x - 3, foot - 3 - lift, side ? 8 : 7, 3, lit(wood, t)) }
    /** The axe, from the butt of the shaft up to the head; the lower blade is still running. */
    const weapon = (q: Pixels, x0: number, y0: number, x1: number, y1: number) => {
      const n = Math.hypot(x1 - x0, y1 - y0), u = (x1 - x0) / n, v = (y1 - y0) / n, at = (a: number, b: number): Pt => [x1 + u * a - v * b, y1 + v * a + u * b]
      bar(q, [x0, y0], at(5, 0), 3.4, wood)
      for (const m of [-1, 1]) { const f = m * (u < 0 ? -1 : 1) > 0; q.poly([at(-3, m), at(-5, m * 5), at(-10, m * 9), at(-5, m * 12), at(0, m * 13), at(5, m * 12), at(10, m * 9), at(5, m * 5), at(3, m)], f ? axe : lit(axe, 0.78)); for (let i = 0; i < 10; i++) { const a = -10 + i * 2, e = (t: number) => m * (13 - t * t * 0.04); bar(q, at(a, e(a)), at(a + 2, e(a + 2)), 2.6, f ? hot : lit(axe, 1.35)) } if (f) { bar(q, at(-2, m * 4), at(0, m * 8), 1.2, hot); bar(q, at(0, m * 8), at(-2, m * 12), 1.2, hot) } }
      for (let i = -1; i <= 1; i++) bar(q, at(i * 2.4, -3), at(i * 2.4 + 1, 3), 1.6, i ? rope : lit(rope, 0.8)); bar(q, [x0 - u, y0 - v], [x0 + u * 2, y0 + v * 2], 5, lit(wood, 1.2))
    }
    const hand = (q: Pixels, x: number, y: number, t: number) => { q.ellipse(x, y, 4.2, 4, ball(lit(glove, t), x, y, 4, 4)) }
    if (side) {
      before(p, q => boot(q, cx - 1 - s * 4, s < 0 ? 2 : 0, 0.7)); before(p, q => boot(q, cx + s * 4, s > 0 ? 2 : 0, 1))
      before(p, q => { q.poly([[cx - 8, 24 + d], [cx + 7, 24 + d], [cx + 8, 35 + d], [cx + 8, 43], [cx - 10, 43]], slab(coat, cx - 9, 18)); q.poly([[cx + 2, 27 + d], [cx + 8, 27 + d], [cx + 10, 42], [cx + 3, 42]], apron); q.rect(cx - 9, 34 + d, 18, 3, hex('#3a2a28')); for (let i = 0; i < 4; i++) q.rect(cx - 7 + i * 4, 35 + d, 2, 1, trim); q.line(cx - 10, 42, cx + 2, 42, trim) })
      before(p, q => weapon(q, cx + 6, 35 + d, cx + 21, 28 + d - s))
      before(p, q => puff(q, [[cx - 7, 13 + d, 4.5], [cx - 8, 19 + d, 4], [cx - 5, 8 + d, 4.5], [cx + 1, 7 + d, 4.5], [cx + 5, 8 + d, 3.5], [cx - 3, 15 + d, 6], [cx - 6, 23 + d, 3.4]]))
      before(p, q => { q.ellipse(cx + 3, 14 + d, 6, 6.5, skin); q.rect(cx + 8, 14 + d, 3, 3, lit(skin, 1.15)); q.rect(cx + 5, 12 + d, 2, 3, INK); q.line(cx + 4, 10 + d, cx + 7, 10 + d, curl, 1) })
      before(p, q => { puff(q, [[cx, 19 + d, 3.5], [cx + 4, 21 + d, 4], [cx + 7, 20 + d, 3], [cx + 5, 25 + d, 3]]); q.rect(cx + 4, 27 + d, 3, 5, curl); q.rect(cx + 3.5, 30 + d, 4, 2, trim) }); p.line(cx + 7, 18 + d, cx + 9, 18 + d, hex('#d98a6a'))
      before(p, q => { q.poly([[cx - 8, 23 + d], [cx + 2, 22 + d], [cx + 4, 29 + d], [cx - 9, 30 + d]], slab(coat, cx - 9, 13)); q.line(cx - 9, 29 + d, cx + 3, 28 + d, trim, 1); q.line(cx - 7, 23 + d, cx + 2, 22 + d, red, 2) })
      before(p, q => { limb(q, [[cx - 2, 28 + d], [cx + 2, 34 + d], [cx + 10, 33 + d]], 6, lit(coat, 1.1), 5); hand(q, cx + 11, 32 + d, 1.1) }); return
    }
    const e = back ? -1 : 1
    for (const u of [-1, 1]) before(p, q => boot(q, cx + u * 5, s * u > 0 ? 2 : 0, u < 0 ? 1 : 0.8))
    if (back) { before(p, q => weapon(q, cx - 2, 34 + d, cx - 22, 27 + d - s)) }
    // The free arm swings; the other holds the axe up across her.
    before(p, q => { limb(q, [[cx - e * 10, 27 + d], [cx - e * 13, 33 + d], [cx - e * 13, 37 + d + s]], 6.5, lit(coat, e > 0 ? 1.15 : 0.85), 6); hand(q, cx - e * 13, 39 + d + s, e > 0 ? 1.1 : 0.85) })
    before(p, q => { q.poly([[cx - 10, 24 + d], [cx + 10, 24 + d], [cx + 11, 35 + d], [cx + 12, 43], [cx - 12, 43], [cx - 11, 35 + d]], slab(coat, cx - 11, 22)); q.line(cx - 12, 42, cx + 11, 42, trim); if (!back) q.poly([[cx - 6, 26 + d], [cx + 6, 26 + d], [cx + 8, 43], [cx - 8, 43]], slab(apron, cx - 8, 16)); q.rect(cx - 11, 34 + d, 22, 4, hex('#3a2a28')); for (let i = 0; i < 5; i++) { q.rect(cx - 9 + i * 4, 35 + d, 2, 2, trim) } if (back) q.line(cx, 38 + d, cx, 42, lit(coat, 0.6)) })
    before(p, q => { for (const u of [-1, 1]) { q.poly([[cx + u * 4, 23 + d], [cx + u * 12, 22 + d], [cx + u * 15, 29 + d], [cx + u * 7, 30 + d]], lit(coat, u < 0 ? 1.2 : 0.95)); q.line(cx + u * 7, 29 + d, cx + u * 14, 28 + d, trim); q.ellipse(cx + u * 8, 30 + d, 2, 2, hex('#a8a0a8')) } if (!back) q.poly([[cx - 8, 22 + d], [cx + 8, 22 + d], [cx + 5, 29 + d], [cx, 31 + d], [cx - 5, 29 + d]], red) })
    if (back) {
      before(p, q => { q.rect(cx - 8, 22 + d, 16, 3, red) })
      before(p, q => puff(q, [[cx - 8, 12 + d, 4.5], [cx + 8, 12 + d, 4.5], [cx - 8, 18 + d, 4], [cx + 8, 18 + d, 4], [cx - 5, 7 + d, 4.5], [cx + 5, 7 + d, 4.5], [cx, 7 + d, 4.5], [cx, 13 + d, 8], [cx - 4, 20 + d, 4], [cx + 4, 20 + d, 4], [cx, 21 + d, 4]]))
      before(p, q => { limb(q, [[cx - 11, 27 + d], [cx - 14, 32 + d]], 6, lit(coat, 1.1), 5) }); return
    }
    before(p, q => puff(q, [[cx - 8, 11 + d, 4.5], [cx + 8, 11 + d, 4.5], [cx - 9, 17 + d, 4], [cx + 9, 17 + d, 4], [cx - 5, 7 + d, 4.5], [cx + 5, 7 + d, 4.5], [cx, 7 + d, 4.5]]))
    before(p, q => { q.ellipse(cx, 14 + d, 7.5, 7, slab(skin, cx - 7, 14)) })
    before(p, q => { puff(q, [[cx - 6, 19 + d, 3], [cx + 6, 19 + d, 3], [cx - 3, 22 + d, 4], [cx + 3, 22 + d, 4], [cx, 24 + d, 4]]); q.rect(cx - 1.5, 27 + d, 3, 6, curl); q.rect(cx - 2, 29 + d, 4, 2, trim) })
    p.rect(cx - 2, 18 + d, 5, 1, hex('#e0a080')); p.rect(cx - 1, 15 + d, 2, 2, lit(skin, 1.25)); for (const u of [-1, 1]) { p.rect(cx + u * 4 - 1, 12 + d, 2, 3, INK); p.set(cx + u * 4 - 1, 12 + d, WHITE); p.rect(cx + u * 4 - 1.5, 10 + d, 3, 1, curl) }
    p.rect(cx, 8 + d, 1, 2, trim)
    before(p, q => weapon(q, cx + 1, 35 + d, cx + 22, 27 + d - s))
    before(p, q => { limb(q, [[cx + 12, 28 + d], [cx + 13, 34 + d], [cx + 9, 32 + d]], 6, lit(coat, 0.95), 5); hand(q, cx + 8, 32 + d, 1.1) })
  }, spark(p, view, step) {
    // What runs off the blade.
    const d = sink(step), x = view === 'side' ? 57 : view === 'front' ? 63 : 9
    for (const [u, k] of [[0, 0], [4, 2]]) { const t = (step + k) % 4; p.rect(x + u, 39 + d, 1, 2 + t, hex('#ffb13a')); p.rect(x + u, 41 + d + t * 1.5, 2, 2, hex('#ffe27a')) }
  } },
} satisfies Record<string, Beast>
