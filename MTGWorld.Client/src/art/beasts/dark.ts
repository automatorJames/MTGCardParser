import { type Fill, hex, lit, mix, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, type BeastView, INK, IRON, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

/** A forked line of lightning: a hot core with a colored edge. */
const bolt = (p: Pixels, pts: [number, number][], edge: RGB, core: RGB, wide = 2) => {
  for (const [c, w, o] of [[edge, wide + 2, -1], [core, wide, 0]] as [RGB, number, number][]) for (let i = 1; i < pts.length; i++) p.line(pts[i - 1][0] + o, pts[i - 1][1], pts[i][0] + o, pts[i][1], c, w)
}
/** A head ten across, larger than most people's: these are all face. */
const head = (p: Pixels, x: number, y: number, skin: RGB, view: BeastView) => {
  p.rect(x + 1, y, 8, 10, skin); p.rect(x, y + 1, 10, 8, skin); p.rect(x + 8, y + 1, 2, 8, lit(skin, 0.8)); p.rect(x + 1, y + 9, 8, 1, lit(skin, 0.8))
  if (view === 'side') p.rect(x + 10, y + 4, 1, 3, lit(skin, 0.92))
}
/** Two legs under a coat. */
const stride = (p: Pixels, cx: number, hip: number, foot: number, view: BeastView, s: number, cloth: RGB, shoe: RGB) => {
  for (const d of view === 'side' ? [-1, 1] : [1, -1]) {
    const up = (view === 'side' ? d : -d) * s > 0 ? 0 : s ? 2 : 0, x = view === 'side' ? cx - 2 + d * s * 3 : cx + (d < 0 ? -5 : 1), f = d < 0 && view === 'side' ? 0.7 : 1
    p.rect(x, hip, 4, foot - hip - up, lit(cloth, f)); p.rect(x, foot - 1 - up, view === 'side' ? 6 : 4, 2, lit(shoe, f))
  }
}

/** The Dark. */
export const DARK = {
  /** A ball of white fire in a crimson haze, running on forks of lightning, with a train of little ones about it. */
  ballLightning: { w: 48, h: 48, body: 31, glow: 0.5, spark(p, _view, step) {
    const cx = 24, cy = 25 - sink(step) * 2, rose = hex('#ff5a86')
    // They come up on one side, swell, go over the top and die away on the other.
    for (let i = 0; i < 5; i++) {
      const t = (i + step / 4) / 5, a = Math.PI * (1.12 - t * 1.24), x = Math.round(cx + Math.cos(a) * 19), y = Math.round(cy + 1 - Math.sin(a) * 19), r = Math.sin(t * Math.PI) * 1.9 + 0.8
      p.ellipse(x, y, r + 1, r + 1, rose); p.ellipse(x, y, r, r, WHITE)
    }
  }, paint(p, view, step) {
    const cx = 24, foot = 46, cy = 25 - sink(step) * 2, s = legs(step), red = hex('#c21f4e'), rose = hex('#ff6f96'), blush = hex('#ffc4d2'), side = view === 'side', back = view === 'back'
    // The legs are four strokes, and never the same twice.
    const leg = (x: number, d: number, lift: number, far: boolean) => { const k = d * (side ? 5 : 2); bolt(p, [[x, cy + 8], [x + d * 6 + k * 0.4, cy + 12], [x + d * 0.5 + k * 0.5, cy + 15], [x + d * 5 + k, foot - lift]], far ? lit(red, 0.75) : red, far ? rose : WHITE, 2) }
    if (side) { leg(cx - 5, s > 0 ? 0.4 : -1, s > 0 ? 3 : 0, true); leg(cx + 5, s > 0 ? -0.4 : 1, s > 0 ? 0 : 3 * Math.abs(s), true); leg(cx - 4, s < 0 ? 0.4 : -1, s < 0 ? 3 : 0, false); leg(cx + 4, s < 0 ? -0.4 : 1, s < 0 ? 0 : 3 * Math.abs(s), false) }
    else { leg(cx - 6, -1, s > 0 ? 3 : 0, false); leg(cx + 5, 1, s < 0 ? 3 : 0, false) }
    // Arms, or a train of sparks behind.
    if (side) bolt(p, [[cx - 8, cy - 2], [cx - 13, cy - 5 + s], [cx - 14, cy - 1], [cx - 20, cy - 4 - s]], red, WHITE, 2)
    else for (const d of [-1, 1]) bolt(p, [[cx + d * 8, cy], [cx + d * 13, cy - 3 - d * s * 2], [cx + d * 14, cy + 1 - d * s * 2], [cx + d * 19, cy - 4 - d * s * 4]], red, WHITE, 2)
    // One fork stands up on the crown.
    const u = step > 1 ? -1 : 1; bolt(p, [[cx, cy - 9], [cx - u * 3, cy - 13], [cx + u * 2, cy - 14], [cx - u, cy - 18]], red, WHITE, 1)
    p.ellipse(cx, cy, 11, 11, red); p.ellipse(cx, cy, 10, 10, rose); p.ellipse(cx, cy, 8.8, 8.8, blush); p.ellipse(cx - 0.5, cy - 0.5, 7.6, 7.6, WHITE)
    if (back) { p.line(cx + 2, cy - 6, cx - 3, cy, rose, 2); p.line(cx - 3, cy, cx + 2, cy, rose, 2); p.line(cx + 2, cy, cx - 2, cy + 5, rose, 2); return }
    const eye = hex('#6a0f34'), x = side ? cx + 3 : cx - 5
    if (side) { p.rect(x + 1, cy - 3, 3, 4, eye); p.set(x + 3, cy - 3, WHITE); p.line(x - 1, cy - 6, x + 4, cy - 4, eye); p.rect(x, cy + 4, 5, 1, eye); p.rect(x + 1, cy + 5, 3, 1, eye); p.set(x - 1, cy + 3, eye) }
    else { p.rect(x, cy - 2, 3, 4, eye); p.rect(x + 7, cy - 2, 3, 4, eye); p.set(x + 1, cy - 2, WHITE); p.set(x + 8, cy - 2, WHITE); p.line(x - 1, cy - 5, x + 3, cy - 3, eye); p.line(x + 10, cy - 5, x + 6, cy - 3, eye); p.rect(x + 2, cy + 4, 6, 1, eye); p.rect(x + 3, cy + 5, 4, 1, eye); p.set(x + 1, cy + 3, eye); p.set(x + 8, cy + 3, eye) }
  } },

  /** A black coat, a great wave of auburn hair, and a fist in the air. He has brought his pulpit, and looks out over it. */
  preacher: { w: 44, h: 48, body: 33, paint(p, view, step) {
    const cx = 22, foot = 46, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', coat = hex('#3a3644'), dark = hex('#23202c'), sheen = hex('#6d6880'), skin = hex('#eebd95'), wave = hex('#a4512c'), glint = hex('#d98a4e'), oak = hex('#9a6238'), shirt = hex('#f2efe6'), ribbon = hex('#d8364a')
    const bx = side ? cx - 5 : cx, top = 20 + d, hx = bx - 5 + (side ? 2 : 0), hy = top - 10
    const planks = (x: number, w: number): Fill => u => ((u - x) % 5 === 4 ? lit(oak, 0.62) : u > x + w * 0.7 ? lit(oak, 0.8) : oak)
    const pulpit = (x: number, w: number) => { p.rect(x, 29 + d, w, 12, planks(x, w)); p.rect(x, 39 + d, w, 2, lit(oak, 0.7)); p.rect(x - 2, 27 + d, w + 4, 1, lit(oak, 1.35)); p.rect(x - 2, 28 + d, w + 4, 1, oak); p.rect(x - 1, 29 + d, w + 2, 1, lit(oak, 0.6)) }
    const fist = (x: number, y: number) => { p.rect(x, y, 5, 5, skin); p.rect(x + 4, y + 1, 1, 4, lit(skin, 0.75)); p.rect(x + 1, y + 2, 3, 1, lit(skin, 0.72)); p.rect(x, y + 5, 5, 1, shirt) }
    const shake = [0, -2, 0, 1][step % 4]
    if (back) pulpit(cx - 11, 22)
    stride(p, bx, 37, foot, view, s, hex('#2f2b38'), dark)
    const bw = side ? 9 : 14, l = bx - Math.floor(bw / 2)
    p.rect(l, top, bw, 17, slab(coat, l, bw)); p.rect(l + 1, top - 1, bw - 2, 1, coat); p.rect(l + 1, top, 3, 1, sheen)
    if (side) p.poly([[l, top + 8], [l + 4, top + 8], [l + 1, foot - 3], [l - 3 - s, foot - 4]], coat)
    if (back) { p.poly([[l, top + 12], [bx - 1, top + 12], [bx - 2 - s, foot - 2], [l - 1 - s, foot - 3]], coat); p.poly([[bx + 1, top + 12], [l + bw, top + 12], [l + bw + 1 - s, foot - 3], [bx + 1 - s, foot - 2]], lit(coat, 0.8)); p.rect(bx - 1, top + 9, 1, 8, dark); p.rect(bx - 3, top + 8, 1, 1, sheen); p.rect(bx + 2, top + 8, 1, 1, sheen) }
    if (!back) { if (side) p.rect(bx + 3, top, 2, 8, shirt); else { p.poly([[bx - 4, top - 1], [bx + 4, top - 1], [bx + 1, top + 9], [bx - 1, top + 9]], shirt); p.rect(bx, top + 2, 1, 1, INK); p.rect(bx, top + 5, 1, 1, INK) } }
    // The pulpit, with the book on it and its ribbon hanging down.
    if (view === 'front') { pulpit(cx - 11, 22); p.rect(cx - 5, 25 + d, 12, 2, hex('#2a2634')); p.rect(cx - 4, 24 + d, 11, 1, shirt); p.rect(cx + 3, 25 + d, 2, 9 + step % 2, ribbon); p.rect(cx + 10, 26 + d, 4, 3, skin); p.rect(cx + 11, 28 + d, 1, 1, lit(skin, 0.7)); p.line(cx + 6, top + 1, cx + 11, 25 + d, coat, 3) }
    if (side) { pulpit(cx + 3, 11); p.poly([[cx + 3, 27 + d], [cx + 14, 27 + d], [cx + 14, 25 + d], [cx + 4, 23 + d]], hex('#2a2634')); p.line(cx + 5, 23 + d, cx + 14, 24 + d, shirt); p.rect(cx + 8, 26 + d, 2, 8 + step % 2, ribbon) }
    head(p, hx, hy, skin, view)
    if (!back) p.rect(hx + 1, hy - 2, 8, 2, skin)
    // Hair swept up and back, with a flick at each end and one curl come loose.
    if (side) {
      p.poly([[hx - 1, hy + 7], [hx - 4, hy + 4], [hx - 2, hy - 3], [hx + 3, hy - 7], [hx + 9, hy - 7], [hx + 11, hy - 3], [hx + 9, hy + 2], [hx + 5, hy + 2], [hx + 4, hy + 6]], wave)
      p.line(hx, hy - 3, hx + 5, hy - 6, glint); p.line(hx - 2, hy + 1, hx + 5, hy - 3, glint); p.line(hx - 2, hy + 4, hx + 2, hy, glint); p.rect(hx - 5, hy + 3, 2, 2, wave); p.rect(hx + 9, hy + 1, 1, 2, wave)
    } else {
      p.poly([[hx, hy + 6], [hx - 3, hy + 3], [hx - 5, hy + 2], [hx - 3, hy], [hx - 3, hy - 4], [hx, hy - 7], [hx + 4, hy - 6], [hx + 7, hy - 8], [hx + 12, hy - 6], [hx + 13, hy - 2], [hx + 13, hy], [hx + 15, hy + 1], [hx + 13, hy + 3], [hx + 10, hy + 6], [hx + 9, hy + (back ? 8 : 0)], [hx + 5, hy + (back ? 9 : -1)], [hx + 1, hy + (back ? 8 : 0)]], wave)
      const deep = lit(wave, 0.66)
      for (const [a, b, c, e, f] of [[-2, 2, -1, -4, glint], [0, 0, 1, -5, deep], [1, -2, 4, -5, glint], [5, -2, 7, -6, deep], [7, -3, 10, -6, glint], [10, 0, 10, -4, deep], [11, 2, 12, -2, glint]] as [number, number, number, number, RGB][]) p.line(hx + a, hy + b, hx + c, hy + e, f)
      if (back) { p.line(hx + 2, hy + 6, hx + 4, hy, glint); p.line(hx + 5, hy + 7, hx + 5, hy + 1, deep); p.line(hx + 8, hy + 6, hx + 7, hy, glint) } else { p.rect(hx + 4, hy - 1, 2, 2, wave); p.set(hx + 5, hy + 1, wave); p.set(hx + 4, hy + 2, wave); p.set(hx + 6, hy - 1, glint) }
    }
    // The arm he makes his points with.
    const ax = side ? bx + 12 : back ? cx + 12 : cx - 16, ay = hy + 3 + shake
    if (side) p.line(bx, top + 2, ax - 1, ay + 7, lit(coat, 1.15), 3); else p.line(back ? cx + 5 : cx - 7, top + 1, ax + 1, ay + 9, lit(coat, back ? 0.85 : 1.15), 4)
    p.rect(ax, ay + 6, 5, 4, lit(coat, back ? 0.85 : 1.15)); fist(ax, ay)
    if (back) return
    const shut = step % 2, brow = lit(wave, 0.6)
    if (side) { p.rect(hx + 7, hy + 4, 2, 2, WHITE); p.rect(hx + 8, hy + 4, 1, 2, INK); p.line(hx + 6, hy + 2, hx + 9, hy + 3, brow); p.rect(hx + 6, hy + 7, 4, 2, WHITE); p.rect(hx + 6, hy + 8, 4, shut ? 1 : 2, shut ? WHITE : INK) }
    else { for (const [u, e] of [[1, 2], [6, 6]]) { p.rect(hx + u, hy + 4, 2, 2, WHITE); p.rect(hx + e, hy + 4, 1, 2, INK) } p.line(hx, hy + 2, hx + 3, hy + 3, brow); p.line(hx + 9, hy + 2, hx + 6, hy + 3, brow); p.rect(hx + 2, hy + 7, 6, 1, WHITE); p.rect(hx + 2, hy + 8, 6, shut ? 1 : 2, INK); if (!shut) p.rect(hx + 3, hy + 9, 4, 1, WHITE) }
  } },

  /** Pale green folds around a mouth like a cavern, two little red eyes, and somebody's tower still standing on its back. */
  leviathan: { w: 78, h: 62, body: 41, spark(p, view, step) {
    const [x, y] = view === 'side' ? [25, 15 + sink(step)] : [view === 'front' ? 50 : 28, 8 + sink(step)], f = step === 2 ? hex('#ffb04a') : hex('#ffd66a')
    p.rect(x, y + 3, 2, 3, f); p.rect(x + 2, y + 9, 2, 3, f)
  }, paint(p, view, step) {
    const foot = 60, d = sink(step), s = legs(step), side = view === 'side', sea = hex('#8fcdb8'), foam = hex('#dff5e6'), deep = hex('#4a9a98'), eye = hex('#ff5a3a')
    const tower = (x: number, y: number) => { const stone = hex('#5a5566'); p.poly([[x - 7, y + 18], [x - 3, y + 11], [x + 7, y + 11], [x + 11, y + 18]], hex('#4b4350')); p.rect(x - 1, y, 6, 13, slab(stone, x - 1, 6)); p.poly([[x - 3, y + 1], [x + 1, y - 5], [x + 3, y - 5], [x + 7, y + 1]], hex('#3a3348')); p.rect(x - 2, y, 8, 1, hex('#6d6480')); p.rect(x + 5, y + 8, 3, 5, lit(stone, 0.8)) }
    // Wet folds: pale crests over the deeper green.
    const folds = (cx: number, cy: number, rx: number, ry: number): Fill => { const b = ball(sea, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const r = Math.hypot((x - cx) / rx, (y - cy) / ry), k = Math.sin(r * 15 + Math.sin(x * 0.35) * 0.9 + y * 0.12); return k > 0.82 ? mix(b(x, y), foam, 0.75) : k < -0.86 ? mix(b(x, y), deep, 0.6) : b(x, y) } }
    // The throat, ring within ring.
    const maw = (cx: number, cy: number, rx: number, ry: number, u: number, v: number) => { for (let i = 0; i < 6; i++) { const k = 1 - i / 6, c = mix(hex('#0b2436'), deep, k * k * 0.85), x = cx + u * (1 - k), y = cy + v * (1 - k); p.ellipse(x, y, rx * k, ry * k, mix(c, sea, 0.3)); p.ellipse(x + 0.6, y + 1, rx * k - 0.6, ry * k - 0.6, c) } }
    const fin = (x: number, dir: number, lift: number) => { p.poly([[x, foot - 15], [x + dir * 13, foot - 5 - lift], [x + dir * 15, foot - lift], [x + dir * 6, foot + 1 - lift], [x - dir * 3, foot - 3]], lit(sea, 0.86)); for (const k of [4, 8, 12]) p.line(x + dir * k * 0.5, foot - 9, x + dir * k, foot - 1 - lift, deep) }
    if (side) {
      const sway = [0, 2, 0, -2][step % 4]
      // The tail, up and over, and the long back.
      const tail: [number, number, number][] = []; for (let i = 0; i <= 14; i++) { const k = i / 14; tail.push([6 + k * 30, foot - 6 - k * 9 - Math.sin((1 - k) * 2.6) * (5 + sway * (1 - k)), 2.5 + k * 11]) }
      const [tx, ty] = tail[0]; p.poly([[tx + 3, ty], [tx - 3, ty - 9 - sway], [tx + 1, ty - 8 - sway], [tx + 7, ty - 3]], deep); p.poly([[tx + 1, ty - 1], [tx - 4, ty + 4 - sway], [tx + 4, ty + 2]], deep)
      tower(24, 15 + d); for (const [x, y, r] of tail) p.ellipse(x, y, r, r, ball(sea, x, y, r, r))
      for (let i = 2; i < 13; i += 2) { const [x, y, q] = tail[i]; p.line(x - 1, y - q + 1, x - 3, y + q - 3, i % 4 ? foam : lit(deep, 1.1)) }
      fin(35, -1, s > 0 ? 3 : 0)
      const cx = 52, cy = foot - 23 + d
      p.ellipse(cx - 4, cy + 1, 20, 21, folds(cx - 4, cy + 1, 20, 21))
      p.poly([[cx - 10, cy - 18], [cx + 4, cy - 23], [cx + 17, cy - 21], [cx + 23, cy - 15], [cx + 21, cy - 9], [cx - 4, cy - 2]], folds(cx - 4, cy + 1, 20, 21))
      const gape = d * 2; p.poly([[cx - 10, cy + 16], [cx - 4, cy + 4], [cx + 18, cy + 11 - gape], [cx + 22, cy + 15 - gape], [cx + 17, cy + 21], [cx, cy + 22]], folds(cx - 4, cy + 1, 20, 21))
      // Inside it the throat, darkest at the back, and the far lip.
      p.poly([[cx + 21, cy - 11], [cx + 6, cy - 12], [cx - 3, cy - 4], [cx - 3, cy + 5], [cx + 4, cy + 10], [cx + 19, cy + 12 - gape], [cx + 15, cy + 2]], (x, y) => { const q = Math.hypot((x - cx + 9) / 30, (y - cy) / 24), c = mix(hex('#0b2436'), deep, Math.min(1, q * q * 1.1)); return Math.floor(q * 9 + 0.4) % 2 ? lit(c, 1.18) : c })
      p.line(cx + 20, cy - 10, cx + 15, cy + 1, foam, 2); p.line(cx + 15, cy + 1, cx + 18, cy + 11 - gape, foam, 2)
      p.line(cx + 6, cy - 13, cx + 22, cy - 11, foam, 1); p.line(cx + 5, cy + 11, cx + 19, cy + 12 - gape, foam, 1)
      p.poly([[cx - 1, cy - 20], [cx - 5, cy - 29], [cx + 6, cy - 21]], lit(sea, 0.9))
      p.ellipse(cx - 9, cy - 6, 4.5, 3.8, deep); p.ellipse(cx - 9, cy - 6, 3, 2.4, foam); p.rect(cx - 9, cy - 7, 2, 2, eye); p.line(cx - 13, cy - 10, cx - 5, cy - 9, foam)
      fin(cx - 8, -1, s < 0 ? 3 : 0)
      return
    }
    const cx = 39, cy = foot - 22 + d
    if (view === 'back') {
      p.ellipse(cx, cy, 26, 21, folds(cx, cy, 26, 21)); fin(cx - 20, -1, s > 0 ? 3 : 0); fin(cx + 20, 1, s < 0 ? 3 : 0); tower(27, 8 + d)
      for (let i = 0; i <= 12; i++) { const k = i / 12, r = 15 - k * 11.5, x = cx + Math.sin(k * 3 + step * 1.57) * 5 * k, y = cy + 1 + k * 16; if (i % 3 === 0) p.ellipse(x, y - 1, r + 0.5, r * 0.8, i % 2 ? deep : foam); p.ellipse(x, y, r, r * 0.8, ball(sea, x, y, r, r)) }
      const x = cx + Math.sin(3 + step * 1.57) * 5; p.poly([[x - 2, foot - 5], [x - 10, foot - 2], [x - 8, foot + 1], [x, foot - 2], [x + 8, foot + 1], [x + 10, foot - 2], [x + 2, foot - 5]], deep)
      return
    }
    tower(49, 8 + d); fin(cx - 20, -1, s > 0 ? 3 : 0); fin(cx + 20, 1, s < 0 ? 3 : 0)
    p.ellipse(cx, cy, 27, 22, folds(cx, cy, 27, 22)); p.poly([[cx - 6, cy - 20], [cx - 4, cy - 29], [cx + 3, cy - 20]], lit(sea, 0.9))
    const ry = [15, 13, 15, 13][step % 4]; p.ellipse(cx, cy + 3, 19, ry + 1.5, foam); maw(cx, cy + 3, 17.5, ry, 4, -3)
    for (const u of [-1, 1]) { const x = cx + u * 17; p.ellipse(x, cy - 11, 5, 4, deep); p.ellipse(x, cy - 11, 3.4, 2.7, foam); p.rect(x - (u > 0 ? 2 : 0), cy - 12, 2, 2, eye) }
  } },

  /** A hermit in a hairy brown robe with a beard down to his belt and an axe held crosswise, from which his only friend hangs on a string. */
  uncleIstvan: { w: 48, h: 40, body: 31, paint(p, view, step) {
    const cx = 25, foot = 38, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', fur = hex('#7a5440'), skin = hex('#d7a277'), teal = hex('#3f8080'), gray = hex('#4b4a56'), pale = hex('#c9ccd6'), bone = hex('#efe6cc'), cord = hex('#c8584e')
    const shag = (x0: number, w: number): Fill => (x, y) => { const k = (x * 7 + y * 13 + (x * y) % 5 + Math.floor(x / 3) * 4) % 9, f = x > x0 + w * 0.7 ? 0.78 : 1; return k === 0 ? lit(fur, 1.28 * f) : k === 3 || k === 6 ? lit(fur, 0.76 * f) : lit(fur, f) }
    const top = 16 + d, hx = cx - 5 + (side ? 1 : 0), hy = top - 10, bw = side ? 11 : 16, l = cx - bw / 2
    // The axe: a long crooked haft and a great notched head.
    const axe = (x0: number, y0: number, x1: number, y1: number) => { const u = x1 > x0 ? 1 : -1; p.line(x0, y0, x1, y1, hex('#8c8a4e'), 2); p.poly([[x1 - u * 1, y1 - 3], [x1 + u * 6, y1 - 3], [x1 + u * 7, y1 + 9], [x1 - u * 4, y1 + 9]], (_x, y) => (y > y1 + 6 ? STEEL : y < y1 - 1 ? lit(IRON, 0.8) : IRON)) }
    const friend = (x: number, y: number) => { const w = Math.round(s * 1.5); for (let i = 0; i < 4; i++) p.set(x + w * i / 4, y + i, i % 2 ? bone : cord); x += w - 2; y += 4; p.rect(x, y, 6, 4, bone); p.rect(x + 1, y + 4, 4, 2, back ? lit(bone, 0.8) : bone); if (back) return; p.rect(x + 1, y + 2, 1, 2, INK); p.rect(x + 4, y + 2, 1, 2, INK); p.set(x + 2, y + 5, INK); p.set(x + 4, y + 5, INK) }
    for (const u of [-1, 1]) { const x = side ? cx - 2 + u * s * 3 : cx + u * 4 - 2, up = u * s > 0 ? 1 : 0; p.rect(x, foot - 3 - up, side ? 5 : 4, 4, lit(hex('#4a3a34'), u < 0 ? 0.8 : 1)) }
    if (back) { axe(cx - 14, top + 10, cx + 14, top + 5); friend(cx + 13, top + 8) }
    const hem: [number, number][] = [[l, top], [l + bw, top], [l + bw + 2 + (side ? -1 : 0), foot - 3]]; for (let i = 5; i >= 0; i--) hem.push([l - 2 + (bw + 4) * i / 6 - (side ? s : 0), foot - (i % 2 ? 0 : 3)])
    p.poly(hem, shag(l - 2, bw + 4)); p.rect(l + 1, top - 1, bw - 2, 1, lit(fur, 1.2))
    if (!back) { if (side) p.poly([[cx + 2, top + 2], [cx + 6, top + 2], [cx + 7, foot - 4], [cx + 4, foot - 4]], teal); else { p.poly([[cx - 2, top + 2], [cx + 3, top + 2], [cx + 4, foot - 2], [cx - 3, foot - 2]], slab(teal, cx - 3, 7)); for (let x = cx - 4; x < cx + 5; x++) p.set(x, top + 15, x % 2 ? bone : cord); p.rect(cx + 2, top + 16, 1, 3, bone) } }
    else { for (let x = l - 1; x < l + bw + 1; x++) p.set(x, top + 11, x % 2 ? bone : cord); p.poly([[cx - 5, top], [cx + 5, top], [cx, top + 7]], lit(fur, 0.72)) }
    head(p, hx, hy, skin, view)
    p.rect(hx + 1, hy - 1, 8, 1, lit(gray, 1.35)); p.rect(hx, hy, 10, back ? 5 : 2, (x, y) => ((x + y) % 3 ? hex('#77757f') : hex('#9a99a3')))
    if (side) { p.rect(hx, hy + 1, 3, 4, hex('#77757f')); p.rect(hx + 3, hy + 4, 2, 3, lit(skin, 0.8)) } else { p.rect(hx - 2, hy + 4, 2, 3, skin); p.rect(hx + 10, hy + 4, 2, 3, lit(skin, 0.8)) }
    if (back) { const sl = lit(fur, 1.1); p.rect(l - 2, top + 2, 3, 6, sl); p.rect(l + bw - 1, top + 2, 3, 5, lit(fur, 0.8)); return }
    // The beard, which the wind has got hold of.
    const blow = [0, 1, 2, 1][step % 4]
    const lock = (x0: number, y0: number, x1: number, y1: number, c: RGB, w = 2) => { p.line(x0, y0, (x0 + x1) / 2 + 1, (y0 + y1) / 2 + 1, c, w); p.line((x0 + x1) / 2 + 1, (y0 + y1) / 2 + 1, x1, y1, c, w) }
    if (side) { axe(cx - 8, top + 11, cx + 14, top + 4); friend(cx + 10, top + 8) } else { axe(cx + 15, top + 10, cx - 14, top + 5); friend(cx - 9, top + 8) }
    if (side) { p.poly([[hx + 3, hy + 6], [hx + 10, hy + 7], [hx + 11, hy + 12], [hx + 9 - blow, hy + 18], [hx + 5 - blow, hy + 16], [hx + 3, hy + 10]], gray); lock(hx + 8, hy + 8, hx + 8 - blow, hy + 16, pale, 1); lock(hx + 5, hy + 8, hx + 5 - blow, hy + 14, pale, 1) }
    else { p.poly([[hx, hy + 6], [hx + 10, hy + 6], [hx + 9, hy + 12], [hx + 3 - blow, hy + 18], [hx - 4 - blow, hy + 19], [hx, hy + 12]], gray); lock(hx + 2, hy + 8, hx - 4 - blow, hy + 19, pale, 1); lock(hx + 5, hy + 9, hx - 1 - blow, hy + 19, pale, 1); lock(hx + 8, hy + 8, hx + 3 - blow, hy + 18, pale, 1) }
    // Hands on the haft, and a look that goes on too long.
    const arm = (x: number, y: number, w: number, f: number) => { p.rect(x, y, w, 4, lit(fur, 1.1 * f)); p.rect(x + w - 1, y + 3, 3, 3, lit(skin, f)) }
    if (side) { p.line(cx - 2, top + 3, cx + 3, top + 7, lit(fur, 1.15), 4); p.rect(cx + 5, top + 6, 4, 4, skin) } else { p.rect(l - 2, top + 2, 4, 5, lit(fur, 1.15)); p.rect(l - 3, top + 6, 4, 3, skin); arm(l + bw - 2, top + 3, 4, 0.85); p.rect(l + bw - 1, top + 7, 4, 3, lit(skin, 0.9)) }
    const wide = step === 2 ? 1 : 0
    if (side) { p.rect(hx + 6, hy + 3, 3, 3, WHITE); p.set(hx + 8, hy + 4, INK); p.rect(hx + 6, hy + 2, 4, 1, gray) }
    else { p.rect(hx + 1, hy + 3, 3, 3, WHITE); p.set(hx + 2, hy + 4, INK); p.rect(hx + 6, hy + 3 + wide, 3, 2 - wide, WHITE); p.set(hx + 7, hy + 4, INK); p.rect(hx + 1, hy + 2, 3, 1, gray); p.rect(hx + 6, hy + 2, 3, 1, gray); p.rect(hx + 4, hy + 5, 2, 2, lit(skin, 0.75)); p.rect(hx + 3, hy + 8, 4, 1, hex('#e8d9b0')) }
  } },

  /** A pale face looking up from under wet black hair, black lips and dark red beads, and the shadow she keeps about her. */
  elvesOfDeepShadow: { w: 42, h: 38, body: 29, spark(p, view, step) {
    const x = view === 'side' ? 32 : view === 'back' ? 34 : 7, y = 20 + sink(step), c = hex('#a87cf0')
    for (let i = 0; i < 4; i++) { const a = i * 1.57 + step * 0.39; p.set(x + Math.cos(a) * 4, y + Math.sin(a) * 4, c) }
  }, paint(p, view, step) {
    const cx = 21, foot = 36, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', shade = hex('#352c4e'), hem = hex('#5b4a85'), gown = hex('#2a2538'), skin = hex('#e9c3a4'), locks = hex('#27222f'), wet = hex('#9fb4d8'), bead = hex('#b02a3c')
    const top = 17 + d, hx = cx - 5 + (side ? 1 : 0), hy = top - 10
    // The shadow comes up behind her like a cloak and frays where it meets the ground.
    const cloak = (x0: number, x1: number, y0: number) => { const n = 6, pts: [number, number][] = [[x0 + 5, y0], [x1 - 5, y0], [x1 - 1, y0 + 8]]; for (let i = n; i >= 0; i--) pts.push([x0 + (x1 - x0) * i / n, foot + 1 - ((i + step) % 2 ? 5 : 0)]); pts.push([x0 + 1, y0 + 8]); p.poly(pts, (x, y) => ((x + Math.floor(y / 3) + step) % 6 === 0 && y > y0 + 6 ? hem : shade)) }
    if (side) cloak(cx - 14, cx + 3, top - 1); else if (!back) cloak(cx - 12, cx + 12, top - 1)
    const bw = side ? 8 : 10, l = cx - bw / 2
    for (const u of [-1, 1]) { const x = side ? cx - 2 + u * s * 3 : cx + u * 2 - 1, up = u * s > 0 ? 1 : 0; p.rect(x, foot - 2 - up, 3, 3, INK) }
    p.poly([[l, top], [l + bw, top], [l + bw - 1, top + 7], [l + bw + 2, foot - 2], [l - 2 + (side ? -s : 0), foot - 2], [l + 1, top + 7]], slab(gown, l - 1, bw + 3)); p.rect(l + 1, top + 8, bw - 2, 1, hem)
    // Sleeves of black lace.
    const lace: Fill = (x, y) => ((x + y) % 2 ? hem : gown), orbAt: [number, number] = side ? [cx + 11, top + 3] : back ? [cx + 13, top + 3] : [cx - 14, top + 3]
    if (back) cloak(cx - 12, cx + 12, top - 1)
    if (side) { p.line(cx - 1, top + 2, cx + 6, top + 5, lace, 3); p.rect(cx + 8, top + 6, 3, 2, skin) }
    else { const u = back ? 1 : -1; p.line(cx + u * 5 - 1, top + 1, cx + u * 10 - 1, top + 5, lace, 3); p.rect(cx + u * 12 - 1, top + 7, 3, 2, skin); if (!back) { p.line(cx + 4, top + 1, cx + 6, top + 8 + s, lace, 2); p.rect(cx + 6, top + 9 + s, 2, 2, lit(skin, 0.85)) } }
    // What she draws from the wood: a little ball of the dark.
    orb(p, orbAt[0], orbAt[1], 2.8, 2.8, hex('#1c1430')); p.rect(orbAt[0] - 1, orbAt[1] - 1, 2, 1, hex('#8a62d8')); p.set(orbAt[0] - 1, orbAt[1], hex('#8a62d8'))
    head(p, hx, hy, skin, view)
    const strand = (x: number, y: number, long: number, c: RGB) => { p.line(x, y, x, y + long * 0.5, c); p.line(x, y + long * 0.5, x + (step % 2 ? 1 : 0), y + long, c) }
    if (side) {
      p.poly([[hx + 9, hy + 1], [hx + 8, hy - 2], [hx + 3, hy - 3], [hx - 1, hy - 1], [hx - 3, hy + 5], [hx - 4 - (step % 2), hy + 17], [hx + 1, hy + 16], [hx + 3, hy + 8], [hx + 5, hy + 2]], locks); for (const [x, y, n] of [[hx + 1, hy - 1, 7], [hx - 1, hy + 2, 12], [hx + 4, hy - 2, 3]]) strand(x, y, n, wet)
      p.poly([[hx + 4, hy + 4], [hx - 3, hy + 1], [hx + 4, hy + 8]], skin); p.set(hx + 2, hy + 5, lit(skin, 0.7))
    } else {
      p.poly([[hx - 1, hy + 2], [hx + 1, hy - 2], [hx + 5, hy - 3], [hx + 9, hy - 2], [hx + 11, hy + 2], [hx + 12, hy + 15], [hx + 9, hy + 15], [hx + 9, hy + (back ? 15 : 3)], [hx + 5, hy + (back ? 17 : 1)], [hx + 1, hy + (back ? 15 : 3)], [hx + 1, hy + 13], [hx - 2, hy + 14]], locks)
      for (const [x, y, n] of back ? [[hx + 2, hy - 1, 9], [hx + 5, hy + 1, 13], [hx + 8, hy, 7], [hx, hy + 4, 7]] : [[hx + 7, hy - 2, 3], [hx + 8, hy - 1, 3], [hx + 10, hy + 1, 12], [hx + 11, hy + 7, 5], [hx + 5, hy - 2, 1], [hx - 1, hy + 9, 4]]) strand(x, y, n, wet)
      for (const u of [-1, 1]) { const x = u < 0 ? hx : hx + 9; p.poly([[x, hy + 3], [x + u * 6 + (u > 0 ? 1 : 0), hy + 1], [x, hy + 7]], lit(skin, u < 0 ? 1 : 0.8)) }
    }
    if (back) return
    const lilac = hex('#f0ecff'), iris = hex('#7a5cc0')
    if (side) { p.rect(hx + 7, hy + 4, 2, 2, lilac); p.rect(hx + 8, hy + 4, 1, 2, iris); p.line(hx + 6, hy + 2, hx + 9, hy + 3, INK); p.rect(hx + 7, hy + 7, 3, 1, INK); for (let i = 0; i < 4; i++) p.set(cx + 2 + (i % 2), top + i, bead) }
    else { p.rect(hx + 1, hy + 4, 3, 2, lilac); p.rect(hx + 6, hy + 4, 3, 2, lilac); p.rect(hx + 2, hy + 4, 1, 2, iris); p.rect(hx + 7, hy + 4, 1, 2, iris); p.line(hx + 1, hy + 3, hx + 3, hy + 4, INK); p.line(hx + 8, hy + 3, hx + 6, hy + 4, INK); p.rect(hx + 3, hy + 7, 4, 1, hex('#3a1230')); p.rect(hx + 4, hy + 8, 2, 1, lit(skin, 0.72)); p.rect(cx - 2, top, 4, 2, skin); for (const [x, y] of [[-3, 0], [-2, 2], [-1, 3], [1, 3], [2, 2], [3, 0]]) p.rect(cx + x - (x > 0 ? 1 : 0), top + y, 1, 1, bead) }
  } },
} satisfies Record<string, Beast>
