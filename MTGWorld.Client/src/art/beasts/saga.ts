import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, membrane, sink, slab, STEEL, WHITE } from './tools.ts'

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
/** Lays one picture on another, turned about if asked, each color passed through. */
const lay = (p: Pixels, q: Pixels, dx: number, flip = false, tint = (c: RGB) => c) => {
  const s = flip ? q.mirror() : q
  for (let y = 0; y < s.h; y++) for (let x = 0; x < s.w; x++) if (s.solid(x, y)) { const k = (y * s.w + x) * 4; p.set(x + dx, y, tint([s.data[k], s.data[k + 1], s.data[k + 2]])) }
}

/** Silver, with the red of the desert in its shadows. */
const silver = (cx: number, cy: number, rx: number, ry: number, k = 1): Fill => (x, y) => {
  const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8
  return lit(hex(t < -0.62 ? '#ffffff' : t < -0.15 ? '#d6d8e4' : t < 0.36 ? '#a9a6b6' : '#7c6a78'), k)
}
const BIRD = hex('#4aa3e8')
/** A bluebird, hopping about where it sits. */
const bluebird = (p: Pixels, x: number, y: number, dir: number, step: number, back = false) => {
  const q = (u: number, v: number, w: number, h: number, f: RGB) => p.rect(dir > 0 ? x + u : x - u - w + 1, y + v, w, h, f), up = step === 1 ? 1 : 0
  q(-5, -4 - up, 3, 2, lit(BIRD, 0.7)); q(-3, -5 - up, 5, 4, BIRD); if (!back) q(0, -3 - up, 3, 2, hex('#f2925a')); q(0, -8 - up, 4, 4, lit(BIRD, 1.15)); q(-3, -4 - up, 3, 2, lit(BIRD, 0.7)); q(4, -6 - up, 1, 1, GOLD); if (!back) q(2, -7 - up, 1, 1, INK); q(0, -1, 1, 1, INK)
}

const PURPLE = hex('#7c3f78')

/** Urza's Saga. */
export const SAGA = {
  /** A bald silver giant in a collar of pipes who will not hurt a soul; a bluebird has worked this out and moved into his palm. */
  karn: { w: 74, h: 60, body: 38, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 58, dark = hex('#6f5560'), dim = hex('#8a8090'), rune = hex('#f0d84a')
    const orbS = (q: Pixels, x: number, y: number, rx: number, ry: number, k = 1) => q.ellipse(x, y, rx, ry, silver(x, y, rx, ry, k))
    const collar = (x: number, y: number, rx: number, ry: number): Fill => (u, v) => { const t = ((u - x) / rx) * 0.55 + ((v - y) / ry) * 0.8; return Math.round(v + 40) % 5 === 0 ? dark : hex(t < -0.4 ? '#c0a8a6' : t < 0.3 ? '#9a7f84' : '#785f68') }
    const waist = (q: Pixels, x: number, w: number) => { for (let i = 0; i < 3; i++) { q.rect(x - w + i, 32 + i * 3 + d, (w - i) * 2, 3, slab(hex('#8c6c74'), x - w, w * 2)); q.rect(x - w + i, 34 + i * 3 + d, (w - i) * 2, 1, lit(dark, 0.7)) } }
    const leg = (q: Pixels, x: number, lift: number, k: number, ahead = 0) => {
      orbS(q, x + ahead * 0.5, 44 + d - lift * 0.5, 5.5, 6, k); limb(q, [[x + ahead * 0.6, 46], [x + ahead, foot - 5 - lift]], 7, silver(x + ahead, 50, 5, 9, k * 0.92)); q.rect(x + ahead - 5, foot - 4 - lift, view === 'side' ? 12 : 10, 5, silver(x + ahead, foot - 2 - lift, 7, 4, k)); q.rect(x + ahead - 4, foot - 7 - lift, 8, 1, lit(dim, k * 0.8))
    }
    const arm = (q: Pixels, a: Pt, b: Pt, k: number) => { limb(q, [a, b], 5.5, lit(dim, k)); }
    const fist = (q: Pixels, x: number, y: number, k = 1) => { orbS(q, x, y - 6, 5.5, 6.5, k); q.rect(x - 4, y - 1, 8, 6, silver(x, y + 2, 5, 5, k)); q.rect(x - 4, y + 1, 1, 4, lit(dim, k)); for (const u of [-1, 2]) q.rect(x + u, y + 1, 1, 4, lit(dark, k)) }
    if (view === 'side') {
      const cx = 32, ay = Math.round(-s * 0.6)
      before(p, q => { arm(q, [cx + 2, 24 + d], [cx - 5 - s * 4, 33 + d], 0.75); fist(q, cx - 5 - s * 5, 41 + d, 0.75) })
      leg(p, cx - 1, s > 0 ? 1 : 0, 0.76, -s * 6)
      before(p, q => leg(q, cx - 1, s < 0 ? 1 : 0, 1, s * 6))
      before(p, q => waist(q, cx, 7))
      before(p, q => { orbS(q, cx + 1, 25 + d, 12, 9.5); q.rect(cx + 9, 26 + d, 2, 1, rune); q.rect(cx + 10, 28 + d, 1, 2, rune) })
      before(p, q => { orbS(q, cx + 8, 12 + d, 6.5, 7.5); q.poly([[cx + 11, 14 + d], [cx + 15, 13 + d], [cx + 15, 16 + d], [cx + 14, 19 + d], [cx + 8, 20 + d]], silver(cx + 10, 14 + d, 6, 6)) })
      p.rect(cx + 10, 9 + d, 5, 1, dim); p.rect(cx + 12, 10 + d, 2, 2, INK); p.set(cx + 13, 10 + d, rune); p.rect(cx + 12, 16 + d, 3, 1, dark); p.rect(cx + 6, 11 + d, 2, 3, dim)
      before(p, q => limb(q, [[cx + 1, 7 + d], [cx + 1, 14 + d], [cx + 6, 20 + d], [cx + 13, 21 + d]], 4.4, collar(cx + 4, 13 + d, 9, 9)))
      before(p, q => { arm(q, [cx, 25 + d], [cx + 8, 33 + d], 1); limb(q, [[cx + 9, 33 + d], [cx + 18, 32 + ay]], 9, silver(cx + 13, 32, 8, 6)); q.poly([[cx + 20, 28 + ay], [cx + 32, 28 + ay], [cx + 31, 32 + ay], [cx + 20, 35 + ay]], silver(cx + 26, 31 + ay, 7, 4)); q.rect(cx + 31, 26 + ay, 2, 4, hex('#dcdde6')) })
      p.rect(cx + 24, 31 + ay, 7, 1, dim)
      before(p, q => orbS(q, cx - 2, 23 + d, 8.5, 8)); p.set(cx - 5, 26 + d, dim); p.rect(cx, 24 + d, 2, 1, dim)
      bluebird(p, cx + 26, 27 + ay, -1, step)
      return
    }
    // As seen from in front; from behind, right and left change places.
    const back = view === 'back', cx = back ? 32 : 41, e = back ? 1 : -1, ay = s
    leg(p, cx - 7, s > 0 ? 2 : 0, back ? 1 : 1, 0); leg(p, cx + 7, s < 0 ? 2 : 0, 0.84, 0)
    before(p, q => waist(q, cx, 9))
    before(p, q => { q.poly([[cx - 13, 17 + d], [cx + 13, 17 + d], [cx + 12, 28 + d], [cx + 8, 34 + d], [cx - 8, 34 + d], [cx - 12, 28 + d]], silver(cx - 1, 25 + d, 14, 10)) })
    if (back) { p.rect(cx - 1, 20 + d, 2, 13, dark); for (const u of [-1, 1]) for (let i = 0; i < 3; i++) p.line(cx + u * 3, 24 + i * 3 + d, cx + u * 8, 22 + i * 3 + d, dim) }
    else { p.rect(cx - 5, 26 + d, 3, 1, rune); p.rect(cx - 3, 27 + d, 1, 4, rune); p.rect(cx - 5, 29 + d, 2, 1, rune); p.rect(cx + 1, 26 + d, 1, 4, rune); p.rect(cx + 1, 26 + d, 3, 1, rune); p.rect(cx + 3, 29 + d, 1, 2, rune) }
    // The fist that swings.
    before(p, q => { arm(q, [cx - e * 14, 24 + d], [cx - e * 18, 34 + s * e], 0.9); fist(q, cx - e * 18, 42 + s * e, e < 0 ? 0.88 : 1) })
    before(p, q => orbS(q, cx - e * 14, 21 + d, 7.5, 7, e < 0 ? 0.9 : 1))
    // The open hand.
    before(p, q => { arm(q, [cx + e * 14, 25 + d], [cx + e * 19, 36 + d], 1); limb(q, [[cx + e * 19, 37 + d], [cx + e * 24, 33 + ay]], 9, silver(cx + e * 21, 35, 7, 6)) })
    before(p, q => orbS(q, cx + e * 15, 21 + d, 9, 8))
    p.set(cx + e * 17, 24 + d, dim); p.rect(cx + e * 13, 25 + d, 2, 1, dim)
    before(p, q => { const x = cx + e * 26; q.poly([[x - 7, 28 + ay], [x + 7, 28 + ay], [x + 5, 33 + ay], [x - 5, 33 + ay]], silver(x, 30 + ay, 7, 4)); q.rect(x + e * 6 - 1, 25 + ay, 2, 5, hex('#dcdde6')); q.rect(x - 3, 31 + ay, 1, 2, dim); q.rect(x + 1, 31 + ay, 1, 2, dim) })
    bluebird(p, cx + e * 25, 27 + ay, -e, step, back)
    before(p, q => { orbS(q, cx, 12 + d, 7, 8); if (!back) q.rect(cx - 5, 15 + d, 10, 5, silver(cx, 14 + d, 7, 7)) })
    if (!back) {
      p.rect(cx - 5, 10 + d, 10, 1, dim); for (const x of [cx - 4, cx + 2]) { p.rect(x, 11 + d, 2, 2, INK); p.set(x + (x < cx ? 1 : 0), 11 + d, rune) } p.rect(cx - 1, 12 + d, 2, 3, hex('#dcdde6')); p.rect(cx - 1, 15 + d, 2, 1, dim); p.rect(cx - 3, 17 + d, 6, 1, dark)
    } else { p.line(cx - 3, 7 + d, cx + 3, 7 + d, dim) }
    before(p, q => { for (const u of [-1, 1]) limb(q, [[cx + u * 8, 8 + d], [cx + u * 9, 15 + d], [cx + u * 5, back ? 18 + d : 21 + d], [cx, back ? 18 + d : 22 + d]], 4, collar(cx, 14 + d, 11, 9)) })
  } },

  /** Two of the same pale tinkerer in goggles and a checkered collar, who walk in step and stare at each other. One hasn't got the skin quite right. */
  morphling: { w: 58, h: 46, body: 35, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 44, black = hex('#2b2634'), leather = hex('#474a5c'), red = hex('#a52a30'), skin = hex('#f6dcc0'), lips = hex('#c0343c'), brass = hex('#d9973f'), glass = hex('#c6dc3c')
    const check: Fill = (x, y) => ((Math.floor(x / 2) + Math.floor(y / 2)) % 2 ? WHITE : INK)
    const flask = (q: Pixels, x: number, y: number) => { q.rect(x, y, 4, 1, brass); q.rect(x, y + 1, 4, 7, glass); q.rect(x + 3, y + 1, 1, 7, lit(glass, 0.7)); q.rect(x, y + 6, 4, 2, hex('#5a4a9c')); q.rect(x, y + 8, 4, 1, brass); q.rect(x + 1, y - 2, 2, 2, black) }
    const skirt = (q: Pixels, x: number, wide: number) => {
      q.poly([[x - 4, 27], [x + 4, 27], [x + wide, foot + 1], [x - wide, foot + 1]], (u, v) => { const t = Math.round(u - (x + s * (v - 27) * 0.12)); return t % 4 === 0 ? lit(red, 0.62) : u < x - 2 ? lit(red, 1.2) : u > x + 3 ? lit(red, 0.8) : red })
      q.rect(x - wide + 1, foot, wide * 2 - 2, 1, lit(red, 0.5)); q.rect(x - 3 + s * 2, foot, 3, 1, black)
    }
    const strand = (x: number): Fill => (u, v) => (Math.abs(Math.round(u - x + Math.sin(v * 0.5) + 60)) % 3 === 0 ? hex('#4d465c') : black)
    // A head in profile looking right, hair and all.
    const head = (q: Pixels, x: number, y: number, away: boolean) => {
      q.poly([[x - 5, y - 3], [x - 2, y - 6], [x + 3, y - 6], [x + 5, y - 3], [x + 4, y + 2], ...(away ? [[x + 2, y + 9], [x - 5, y + 11]] as Pt[] : [[x, y + 6]] as Pt[]), [x - 6, y + 5]], strand(x))
      if (away) { q.rect(x + 3, y - 1, 2, 5, skin); q.set(x + 5, y + 1, skin) }
      else {
        q.rect(x, y - 2, 5, 7, skin); q.rect(x + 5, y, 1, 3, skin); q.set(x + 6, y + 1, skin); q.rect(x, y + 4, 2, 2, lit(skin, 0.8)); q.rect(x + 1, y + 5, 3, 1, lit(skin, 0.8))
        q.rect(x + 3, y - 1, 1, 2, INK); q.rect(x + 2, y + 1, 1, 1, lit(skin, 0.75)); q.rect(x + 4, y + 3, 2, 1, lips)
      }
      q.rect(x - 4, y - 4, 9, 1, hex('#7a4a2c')); q.rect(x + 2, y - 5, 4, 3, brass); if (!away) q.rect(x + 3, y - 4, 2, 1, hex('#8fd0e8'))
    }
    const tail = (q: Pixels, x: number, y: number) => { const c = hex('#7c5a4c'), w = s; q.line(x, y, x - 4, y + 2 + w, c, 2); q.line(x - 4, y + 2 + w, x - 7, y - 1 + w, c, 2); q.rect(x - 7, y - 3 + w, 3, 2, c); q.set(x - 4, y - 1 + w, c) }
    /** One of the pair, turned to its right: from in front, from behind or from the side. */
    const one = (q: Pixels, x: number, away: boolean, side: boolean) => {
      const y = 15 + d
      tail(q, x - 4, 28 + d)
      if (!away) q.poly([[x - 6, y - 8], [x + 2, y - 8], [x, y + 6], [x - 5, y + 10], [x - 9 - s * 0.5, y + 8], [x - 8, y]], strand(x))
      if (side) limb(q, [[x + 1, y + 6], [x - 1 - s * 2, y + 12], [x + 2 - s * 3, y + 16]], 3, lit(red, 0.6))
      before(q, r => skirt(r, x, 7))
      // Leather, laced and studded.
      before(q, r => { r.poly([[x - 5, y + 4], [x + 5, y + 4], [x + 4, y + 14], [x - 4, y + 14]], slab(leather, x - 5, 10)); r.rect(x - 4, y + 13, 9, 1, brass); for (let i = 0; i < 3; i++) r.rect(x - 3 + i * 3, y + 10, 1, 1, lit(leather, 1.6)) })
      if (!side) before(q, r => { limb(r, [[x - 6, y + 6], [x - 7, y + 11 + s], [x - 5, y + 15 + s]], 3.4, red); r.rect(x - 8, y + 9 + s, 3, 1, brass); r.rect(x - 7, y + 15 + s, 3, 3, black) })
      if (away) before(q, r => { r.poly([[x - 6, y + 3], [x + 6, y + 3], [x + 4, y + 9], [x - 4, y + 9]], check) })
      else before(q, r => { r.poly(side ? [[x - 4, y + 3], [x + 4, y + 3], [x + 5, y + 7], [x - 1, y + 10], [x - 5, y + 7]] : [[x + 1, y + 2], [x + 6, y + 2], [x + 8, y + 5], [x + 7, y + 9], [x + 4, y + 9]], check) })
      if (!away && !side) before(q, r => r.poly([[x - 1, y + 2], [x - 6, y + 2], [x - 8, y + 5], [x - 7, y + 9], [x - 4, y + 9]], check))
      const hx = x + (side ? 7 : 6), hy = y + 13 - s
      before(q, r => { limb(r, side ? [[x, y + 8], [x + 1, y + 12], [hx, hy]] : [[x + 6, y + 8], [x + 7, y + 11], [hx, hy]], 3.2, red); r.rect(hx - 1, hy - 1, 3, 3, black); r.rect(side ? x : x + 5, y + 10, 4, 1, brass) })
      before(q, r => flask(r, hx - 1, hy + 4))
      before(q, r => head(r, x + (side ? 1 : 0), y - 5, away))
    }
    // The second is made of the same stuff, and very nearly the same color.
    const wrong = (c: RGB): RGB => (c[0] > 180 && c[1] > 150 && c[2] > 130 && c[0] > c[2] + 15 ? mix(c, hex('#5fb4e6'), 0.62) : c)
    if (view === 'side') {
      const q = new Pixels(p.w, p.h), r = new Pixels(p.w, p.h); one(q, 34, false, true); one(r, 22, false, true)
      lay(p, q, 0, false, c => lit(wrong(c), 0.86)); before(p, t => lay(t, r, 0)); return
    }
    const q = new Pixels(p.w, p.h); one(q, 15, view === 'back', false); q.outline()
    const l = view === 'back'
    lay(p, q, 0, false, l ? wrong : undefined); lay(p, q, 0, true, l ? undefined : wrong)
    for (let x = 0; x < p.w; x++) for (const y of [0, p.h - 1]) if (p.solid(x, y)) p.data[(y * p.w + x) * 4 + 3] = 0
  } },

  /** A purple thing of spines and claws that scuttles on its knuckles under two leathery wings, grinning round far too many teeth. */
  skitteringSkirge: { w: 68, h: 52, body: 35, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 50, dim = lit(PURPLE, 0.62), hi = hex('#b56aa8'), web = hex('#4c2a55'), rib = hex('#8f5590'), bone = hex('#f0e6c4'), eye = hex('#ffe23c'), tongue = hex('#a9c25a'), gum = hex('#3a1230'), up = [0, 4, 1, -4][step % 4]
    const claws = (q: Pixels, x: number, y: number, dir: number, k = 1) => { q.rect(x - 2, y - 2, 5, 3, lit(PURPLE, k)); for (let i = 0; i < 3; i++) { const u = dir ? x + dir * (1 + i * 1.6) - 0.5 : x - 3 + i * 3; q.rect(u, y - (dir ? 2 - i : 0), 1, 3, bone); if (dir) q.set(u + dir, y + 1, bone) } }
    const sinew = (q: Pixels, at: Pt[], wide: number, k: number) => { limb(q, at, wide, lit(PURPLE, k)); for (let i = 1; i < at.length; i++) q.line(at[i - 1][0] - 1, at[i - 1][1] - 1, at[i][0] - 1, at[i][1] - 1, lit(hi, k)); for (const a of at.slice(1, -1)) q.ellipse(a[0], a[1], wide / 2 + 1, wide / 2 + 1, lit(PURPLE, k * 1.15)) }
    if (view === 'side') {
      membrane(p, 41, 22 + d, -1, 23, up * 0.6 + 4, lit(web, 0.72), dim)
      for (let i = 0; i < 12; i++) { const t = i / 11, x = 20 - t * 14, y = 32 + d + Math.sin(t * 3 + s * 0.6) * 5 - t * t * 10, r = 3 - t * 1.8; p.ellipse(x, y, r, r, i % 3 ? PURPLE : dim) } p.poly([[8, 22 + d + Math.round(Math.sin(3 + s * 0.6) * 5)], [4, 18 + d + s], [5, 26 + d + s]], bone)
      sinew(p, [[22, 32 + d], [29 - s * 2, 38 + d], [23 - s * 4, 43], [25 - s * 4, foot - 1 - (s < 0 ? 0 : 1)]], 3.6, 0.66); claws(p, 26 - s * 4, foot - 1 - (s < 0 ? 0 : 1), 1, 0.66)
      sinew(p, [[40, 28 + d], [45 + s * 3, 36], [43 + s * 4, foot - 2 - (s < 0 ? 1 : 0)]], 3.4, 0.66); claws(p, 45 + s * 4, foot - 1 - (s < 0 ? 1 : 0), 1, 0.66)
      before(p, q => { q.ellipse(24, 30 + d, 7, 5.5, ball(PURPLE, 24, 30 + d, 7, 5.5)); q.ellipse(34, 27 + d, 9, 6.5, ball(PURPLE, 34, 27 + d, 9, 6.5)) }); for (let i = 0; i < 4; i++) p.line(28 + i * 3, 25 + d, 26 + i * 3, 31 + d, dim)
      for (let i = 0; i < 5; i++) p.poly([[18 + i * 4, 27 - i + d], [18 + i * 4, 22 - i + d], [21 + i * 4, 26 - i + d]], bone)
      before(p, q => { sinew(q, [[21, 32 + d], [29 + s * 2, 37 + d], [21 + s * 4, 43], [24 + s * 4, foot - 1 - (s > 0 ? 0 : 0)]], 4.2, 1); claws(q, 25 + s * 4, foot - 1, 1) })
      // The head hangs low in front.
      const hx = 49, hy = 27 + d
      before(p, q => { limb(q, [[39, 25 + d], [45, 25 + d]], 6, PURPLE); q.poly([[hx - 7, hy - 4], [hx - 2, hy - 8], [hx + 4, hy - 6], [hx + 10, hy], [hx + 11, hy + 3], [hx - 2, hy + 3], [hx - 7, hy + 2]], ball(PURPLE, hx, hy - 2, 9, 6)); q.poly([[hx - 5, hy + 2], [hx - 1, hy + 4], [hx + 9, hy + 6], [hx + 7, hy + 9], [hx - 2, hy + 8], [hx - 6, hy + 4]], dim) })
      p.poly([[hx - 1, hy + 2], [hx + 10, hy + 3], [hx + 8, hy + 7], [hx - 1, hy + 5]], gum); for (let i = 0; i < 5; i++) { p.rect(hx + i * 2, hy + 2, 1, 2, bone); p.rect(hx + 1 + i * 2, hy + 5, 1, 2, bone) }
      p.line(hx + 6, hy + 5, hx + 11, hy + 7 + s, tongue, 2); p.line(hx + 12, hy + 6 + s, hx + 14, hy + 3 + s, tongue)
      p.rect(hx - 1, hy - 5, 5, 5, dim); p.rect(hx, hy - 5, 4, 4, eye); p.rect(hx + 2, hy - 5, 1, 4, INK)
      for (let i = 0; i < 4; i++) p.poly([[hx - 7 + i * 3, hy - 3 - i], [hx - 9 + i * 2, hy - 10 - i], [hx - 5 + i * 3, hy - 4 - i]], i % 2 ? bone : hi)
      before(p, q => { sinew(q, [[37, 28 + d], [41 - s * 3, 37], [38 - s * 4, foot - 2 - (s > 0 ? 1 : 0)]], 4, 1); claws(q, 40 - s * 4, foot - 1 - (s > 0 ? 1 : 0), 1) })
      before(p, q => membrane(q, 33, 24 + d, -1, 28, up * 0.7, web, rib))
      return
    }
    const cx = 34, back = view === 'back', y = 30 + d
    const wings = () => { membrane(p, cx + 6, 24 + d, 1, 26, up, lit(web, 0.86), rib); membrane(p, cx - 7, 24 + d, -1, 26, up, web, rib) }
    if (!back) wings()
    // Knees out like a spider's.
    for (const [e, a] of [[-1, s], [1, -s]]) { const l = a > 0 ? 2 : 0, k = e < 0 ? 0.8 : 0.62; sinew(p, [[cx + e * 5, y + 5], [cx + e * 14, y + 5 - l], [cx + e * 12, foot - 2 - l]], 3.6, k); claws(p, cx + e * 12, foot - 1 - l, 0, k) }
    before(p, q => { q.ellipse(cx, y + 2, 8, 8.5, ball(PURPLE, cx, y + 2, 8, 8.5)); q.ellipse(cx, y - 3, 9.5, 5.5, ball(PURPLE, cx, y - 3, 9.5, 5.5)) })
    const arms = () => { for (const [e, a] of [[-1, -s], [1, s]]) before(p, q => { const l = a > 0 ? 3 : 0, k = e < 0 ? 1 : 0.8; sinew(q, [[cx + e * 9, y - 3], [cx + e * 12, y + 6 - l], [cx + e * 6, foot - 2 - l]], 4, k); claws(q, cx + e * 6, foot - 1 - l, 0, k) }) }
    if (back) {
      for (let i = 0; i < 4; i++) { p.line(cx - 6, y - 2 + i * 3, cx - 2, y - 1 + i * 3, dim); p.line(cx + 5, y - 2 + i * 3, cx + 1, y - 1 + i * 3, dim) }
      before(p, q => { q.ellipse(cx, y - 9, 6.5, 5.5, ball(PURPLE, cx, y - 9, 6.5, 5.5)) }); for (const [u, l] of [[-6, 5], [-3, 7], [0, 9], [3, 7], [6, 5]]) p.poly([[cx + u - 1, y - 11], [cx + u * 1.4, y - 11 - l], [cx + u + 1.5, y - 11]], u % 2 ? bone : hi)
      arms(); wings()
      for (let i = 0; i < 5; i++) { p.rect(cx - 1, y - 5 + i * 3, 2, 1, bone); p.rect(cx - 1, y - 4 + i * 3, 2, 1, lit(bone, 0.7)) }
      before(p, q => { for (let i = 0; i < 12; i++) { const t = i / 11, r = 2.8 - t * 1.6; q.ellipse(cx + Math.sin(t * 4) * 5 * (s || 1), y + 9 + t * 9, r, r, i % 3 ? PURPLE : dim) } }); return
    }
    arms()
    const hy = y - 5
    for (const [u, l] of [[-7, 5], [-4, 8], [0, 10], [4, 8], [7, 5]]) p.poly([[cx + u - 1.5, hy - 5], [cx + u * 1.4, hy - 6 - l], [cx + u + 1.5, hy - 5]], Math.abs(u) === 4 ? bone : hi)
    before(p, q => { q.poly([[cx - 9, hy - 3], [cx - 5, hy - 8], [cx + 5, hy - 8], [cx + 9, hy - 3], [cx + 9, hy + 4], [cx + 5, hy + 11], [cx - 5, hy + 11], [cx - 9, hy + 4]], ball(PURPLE, cx, hy, 10, 9)) })
    const open = step % 2; p.poly([[cx - 8, hy + 2], [cx + 8, hy + 2], [cx + 5, hy + 8 + open], [cx - 5, hy + 8 + open]], gum); for (let i = 0; i < 6; i++) p.rect(cx - 7 + i * 2.6, hy + 2, 1, i % 2 ? 2 : 3, bone); for (let i = 0; i < 4; i++) p.rect(cx - 5 + i * 2.8, hy + 6 + open, 1, 2, bone)
    p.line(cx + 1, hy + 6, cx + 3, hy + 12 + open, tongue, 2); p.set(cx + 5, hy + 12 + open, tongue)
    for (const x of [cx - 7, cx + 3]) { p.rect(x, hy - 5, 4, 5, dim); p.rect(x, hy - 4, 4, 4, eye); p.rect(x + (x < cx ? 2 : 1), hy - 4, 1, 4, INK) } p.line(cx - 8, hy - 6, cx - 3, hy - 4, dim, 1); p.line(cx + 7, hy - 6, cx + 2, hy - 4, dim, 1)
  } },

  /** All ears and gums: a small bald goblin who has run the whole way, is delighted to be of use, and would like you to say so to his boss. */
  goblinLackey: { w: 48, h: 42, body: 30, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 40, green = hex('#4fb04c'), dim = hex('#2b7a5c'), hi = hex('#8be05c'), hide = hex('#8a4f2e'), pink = hex('#d98a78'), gum = hex('#7a2038'), tooth = hex('#fff3c8'), ring = GOLD, cord = hex('#3a2430')
    const skin = (cx: number, cy: number, rx: number, ry: number): Fill => (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8; return t < -0.4 ? hi : t > 0.4 ? dim : green }
    const foot5 = (q: Pixels, x: number, y: number, dir: number, f: RGB) => { q.rect(x - 2, y - 1, dir ? 6 : 5, 2, f); q.set(x + (dir ? 4 : 0), y, lit(f, 0.7)) }
    if (view === 'side') {
      const cx = 21, far = lit(dim, 0.85)
      limb(p, [[cx + 2, 24 + d], [cx + 5 + s * 3, 28], [cx + 10 + s * 3, 25]], 2.6, far); p.rect(cx + 9 + s * 3, 23, 4, 4, far)
      limb(p, [[cx - 2, 31 + d], [cx + 2 - s * 4, 34], [cx - 1 - s * 6, foot - 1 - (s > 0 ? 2 : 0)]], 3, far); foot5(p, cx - 1 - s * 6, foot - (s > 0 ? 2 : 0), 1, far)
      before(p, q => { limb(q, [[cx - 3, 31 + d], [cx + 2 + s * 4, 34], [cx - 1 + s * 6, foot - 1 - (s < 0 ? 2 : 0)]], 3.4, green); foot5(q, cx - 1 + s * 6, foot - (s < 0 ? 2 : 0), 1, green) })
      before(p, q => limb(q, [[cx - 3, 29 + d], [cx + 2, 22 + d]], 8, skin(cx, 25 + d, 6, 7)))
      before(p, q => { q.poly([[cx - 8, 28 + d], [cx + 2, 30 + d], [cx + 3, 35 + d], [cx - 1, 34 + d], [cx - 3, 36 + d], [cx - 6, 34 + d], [cx - 9, 35 + d - s]], slab(hide, cx - 8, 11)); q.rect(cx - 7, 28 + d, 9, 1, lit(hide, 0.6)) })
      before(p, q => { q.line(cx - 2, 29 + d, cx - 5, 36 + d, STEEL, 2); q.rect(cx - 3, 27 + d, 4, 1, GOLD); q.rect(cx - 1, 23 + d, 2, 4, hex('#d9b26a')) })
      const hx = cx + 7, hy = 14 + d
      p.line(cx - 1, 20 + d, hx + 1, 22 + d, cord); p.set(cx + 5, 23 + d, tooth); p.set(cx + 2, 22 + d, tooth)
      before(p, q => { q.ellipse(hx, hy, 7.5, 7, skin(hx, hy, 7.5, 7)); q.poly([[hx + 1, hy + 2], [hx + 8, hy + 1], [hx + 9, hy + 5], [hx + 6, hy + 9], [hx, hy + 8]], skin(hx + 2, hy + 3, 8, 8)) ; q.rect(hx + 7, hy - 2, 4, 3, green); q.rect(hx + 10, hy - 1, 2, 2, hi) })
      p.poly([[hx + 1, hy + 3], [hx + 9, hy + 2], [hx + 7, hy + 7], [hx + 3, hy + 6]], gum); for (const u of [2, 5, 7]) p.rect(hx + u, hy + 3, 2, 2, tooth); p.rect(hx + 4, hy + 6, 2, 1, tooth)
      p.rect(hx + 3, hy - 4, 4, 5, WHITE); p.rect(hx + 5, hy - 2, 2, 2, INK); p.rect(hx + 3, hy - 5, 4, 1, dim); p.rect(hx + 1, hy + 1, 1, 2, dim)
      before(p, q => { q.poly([[hx - 1, hy - 2], [hx - 8, hy - 8 - s], [hx - 16, hy - 9 - s * 2], [hx - 10, hy - 1], [hx - 3, hy + 3]], green) }); p.poly([[hx - 3, hy - 1], [hx - 8, hy - 6 - s], [hx - 13, hy - 7 - s * 2], [hx - 9, hy - 2]], pink); p.rect(hx - 6, hy + 2, 2, 3, ring); p.set(hx - 5, hy + 3, INK)
      before(p, q => { limb(q, [[cx, 23 + d], [cx - 3 - s * 3, 28 + d], [cx + 3 - s * 4, 29 + d]], 3, green); q.rect(cx + 2 - s * 4, 27 + d, 4, 4, hi); q.rect(cx - s * 4, 27 + d, 1, 4, ring) })
      return
    }
    const cx = 24, back = view === 'back', e = back ? 1 : -1, hy = 14 + d, bow = back ? 0 : 1
    for (const [u, a] of [[-1, s], [1, -s]]) { const l = a > 0 ? 3 : 0; limb(p, [[cx + u * 3, 31 + d], [cx + u * 6, 34 - l * 0.5], [cx + u * 4, foot - 1 - l]], 3.2, u < 0 ? green : dim); foot5(p, cx + u * 5 - (u > 0 ? 1 : 0), foot - l, 0, u < 0 ? green : dim) }
    const ears = (q: Pixels) => { for (const u of [-1, 1]) { const f = u < 0 ? green : lit(green, 0.85), lift = u * s; q.poly([[cx + u * 5, hy - 4], [cx + u * 13, hy - 10 - lift], [cx + u * 20, hy - 9 - lift * 2], [cx + u * 14, hy], [cx + u * 6, hy + 3]], f); if (!back) q.poly([[cx + u * 7, hy - 3], [cx + u * 13, hy - 7 - lift], [cx + u * 17, hy - 7 - lift * 2], [cx + u * 12, hy - 1], [cx + u * 7, hy + 1]], pink); q.rect(cx + u * 11 - 1, hy + 2 - (s ? 0 : 0), 2, 3, ring) } }
    if (!back) before(p, ears)
    before(p, q => limb(q, [[cx, 23 + d], [cx, 29 + d]], 9, skin(cx, 26 + d, 6, 7)))
    if (back) { p.rect(cx, 23 + d, 1, 6, dim) } else { p.line(cx - 4, 23 + d, cx, 27 + d, cord); p.line(cx + 4, 23 + d, cx, 27 + d, cord); for (const u of [-3, 0, 3]) p.rect(cx + u, 28 + d - Math.abs(u), 1, 2, tooth) }
    before(p, q => { q.poly([[cx - 6, 30 + d], [cx + 6, 30 + d], [cx + 6, 34 + d], [cx + 3, 36 + d], [cx, 34 + d], [cx - 3, 36 + d], [cx - 6, 34 + d]], slab(hide, cx - 6, 12)); q.rect(cx - 6, 30 + d, 12, 1, lit(hide, 0.6)) })
    before(p, q => { const x = cx + e * 8; q.line(x, 31 + d, x + e * 2, 37 + d, STEEL, 2); q.rect(x - 1, 30 + d, 4, 1, GOLD); q.rect(x, 26 + d, 2, 4, hex('#d9b26a')) })
    // Hands wrung in front, or elbows out behind.
    for (const u of [-1, 1]) before(p, q => { const f = u < 0 ? green : lit(green, 0.85), w = u * s; if (back) limb(q, [[cx + u * 5, 24 + d], [cx + u * 10, 27 + w], [cx + u * 7, 30 + w]], 3, f); else { limb(q, [[cx + u * 5, 24 + d], [cx + u * 9, 27 + w], [cx + u * 3, 29 + d + w]], 3, f); q.rect(cx + u * 4 - 1, 27 + d + w, 1, 4, ring); q.rect(cx + u * 2 - 2, 27 + d + w, 4, 4, lit(f, 1.25)) } })
    const y = hy + bow
    before(p, q => { q.ellipse(cx, y, 9, 7.5, skin(cx, y, 9, 7.5)); if (!back) q.ellipse(cx, y + 4, 6.5, 5.5, skin(cx, y + 1, 7, 8)) })
    if (back) { p.rect(cx - 3, y + 4, 6, 1, dim); before(p, ears); before(p, q => q.ellipse(cx, y, 7.5, 7.2, skin(cx, y, 9, 7.5))); return }
    // One eye always wider than the other.
    p.rect(cx - 7, y - 4, 5, 5, WHITE); p.rect(cx + 2, y - 3, 4, 4, WHITE); p.rect(cx - 5, y - 2, 2, 2, INK); p.rect(cx + 3, y - 2, 2, 2, INK); p.line(cx - 8, y - 6, cx - 3, y - 6, dim); p.line(cx + 2, y - 5, cx + 7, y - 5, dim)
    p.rect(cx - 1, y - 1, 3, 3, hi); p.rect(cx + 1, y, 1, 2, dim)
    p.poly([[cx - 6, y + 2], [cx + 6, y + 2], [cx + 5, y + 6], [cx + 2, y + 8 + (step % 2)], [cx - 2, y + 8 + (step % 2)], [cx - 5, y + 6]], gum); p.rect(cx - 2, y + 2, 4, 1, green); for (const u of [-5, -2, 1, 4]) p.rect(cx + u, y + 3, 2, u === 1 ? 1 : 2, tooth); for (const u of [-3, 1]) p.rect(cx + u, y + 6, 2, 1, tooth)
  } },

  /** A hippo fresh from the river with its mouth as wide as a door and a water lily on its head, which nobody has dared to mention. */
  bullHippo: { w: 74, h: 52, body: 38, paint(p, view, step) {
    const s = legs(step), d = sink(step), foot = 50, hide = hex('#a58d74'), dim = hex('#6d5a50'), pink = hex('#f29aa0'), deep = hex('#b04a62'), tusk = hex('#fff0c4'), pad = hex('#4fa24a'), petal = hex('#ffc4e0'), belly = hex('#d8a890')
    const wet = (cx: number, cy: number, rx: number, ry: number): Fill => (x, y) => { const u = (x - cx) / rx, v = (y - cy) / ry, t = u * 0.16 + v + ((x + y) % 2 ? 0.05 : -0.05); return t < -0.66 ? lit(hide, 1.3) : t < 0.05 ? hide : t < 0.52 ? mix(hide, dim, 0.4) : belly }
    const stump = (q: Pixels, x: number, lift: number, k: number) => { q.rect(x - 4, 38, 8, foot - 38 - lift, slab(lit(hide, k), x - 4, 8)); q.rect(x - 4, foot - 2 - lift, 9, 2, lit(hide, k)); for (const u of [-4, -1, 2]) q.rect(x + u, foot - 1 - lift, 2, 1, tusk) }
    const lily = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 7, 2, pad); q.rect(x - 5, y + 1, 9, 1, lit(pad, 0.7)); q.poly([[x - 4, y - 1], [x - 5, y - 5], [x - 2, y - 3], [x, y - 7], [x + 2, y - 3], [x + 5, y - 5], [x + 4, y - 1]], petal); q.poly([[x - 1.5, y - 1], [x, y - 5], [x + 1.5, y - 1]], WHITE); q.set(x, y - 1, GOLD) }
    const gape = [4, 7, 6, 2][step % 4]
    if (view === 'side') {
      const cx = 28, y = 29 + d
      stump(p, cx - 11 - s * 3, s < 0 ? 2 : 0, 0.66); stump(p, cx + 12 + s * 3, s > 0 ? 2 : 0, 0.66)
      p.line(cx - 19, y - 4, cx - 23, y + 2 + s, dim, 2); p.rect(cx - 24, y + 3 + s, 3, 2, INK)
      before(p, q => { q.ellipse(cx, y, 20, 14, wet(cx, y, 20, 14)) }); p.line(cx - 12, y + 9, cx + 10, y + 11, lit(belly, 1.2))
      before(p, q => stump(q, cx - 14 + s * 3, s > 0 ? 2 : 0, 1)); before(p, q => stump(q, cx + 9 - s * 3, s < 0 ? 2 : 0, 1))
      // Jaws hinged below the ear: the lower drops, the upper goes up.
      const hx = cx + 18, hy = y - 5, up = gape + 1, dn = gape
      before(p, q => {
        q.poly([[hx - 2, hy + 4], [hx + 6, hy + 5], [hx + 20, hy + 4 + dn], [hx + 22, hy + 7 + dn], [hx + 20, hy + 11 + dn], [hx + 8, hy + 13 + dn * 0.6], [hx - 4, hy + 11]], wet(hx + 8, hy + 6, 14, 12))
        q.poly([[hx, hy + 1], [hx + 21, hy + 2 - up], [hx + 20, hy + 6 + dn], [hx, hy + 8]], deep)
        q.poly([[hx + 7, hy + 5], [hx + 20, hy + 4 + dn], [hx + 20, hy + 7 + dn], [hx + 6, hy + 8]], pink)
        q.poly([[hx - 7, hy - 6], [hx + 1, hy - 10], [hx + 8, hy - 8 - up * 0.3], [hx + 18, hy - 7 - up], [hx + 23, hy - 5 - up], [hx + 23, hy + 1 - up], [hx + 18, hy + 3 - up], [hx + 6, hy + 3], [hx + 1, hy + 7], [hx - 8, hy + 8]], wet(hx + 6, hy - 1, 16, 10))
      })
      p.line(hx + 6, hy + 4, hx + 21, hy + 3 - up, pink, 1); p.rect(hx + 19, hy + 3 - up, 2, 4, tusk); p.rect(hx + 12, hy + 4 - Math.round(up * 0.6), 2, 2, tusk); p.poly([[hx + 15, hy + 5 + dn], [hx + 17, hy - 1 + dn], [hx + 19, hy + 5 + dn]], tusk); p.rect(hx + 10, hy + 3 + Math.round(dn * 0.5), 2, 2, tusk)
      p.rect(hx + 19, hy - 7 - up, 3, 1, dim); p.set(hx + 21, hy - 5 - up, INK); for (const u of [13, 15, 17]) p.set(hx + u, hy - 1 - up, dim)
      before(p, q => { q.ellipse(hx + 3, hy - 8, 3, 3, lit(hide, 1.15)); }); p.rect(hx + 3, hy - 9, 2, 3, WHITE); p.rect(hx + 4, hy - 9, 1, 3, INK)
      before(p, q => { q.ellipse(hx - 6, hy - 9 + (step === 1 ? 1 : 0), 2.4, 2.8, hide); q.rect(hx - 6, hy - 9 + (step === 1 ? 1 : 0), 1, 2, pink) })
      before(p, q => lily(q, hx - 3, hy - 13)); return
    }
    const cx = 37, back = view === 'back', y = 29 + d
    stump(p, cx - 9, s > 0 ? 2 : 0, 1); stump(p, cx + 9, s < 0 ? 2 : 0, 0.8)
    before(p, q => q.ellipse(cx, y, 17, 15, wet(cx, y, 17, 15)))
    if (back) {
      before(p, q => { for (const u of [-1, 1]) q.ellipse(cx + u * 7, y + 6, 8, 9, wet(cx + u * 6, y + 3, 10, 13)) })
      before(p, q => { q.rect(cx - 1, y - 6, 2, 4, dim); q.line(cx - 1, y - 2, cx - 1 + s * 2, y + 4, dim, 2); q.rect(cx - 2 + s * 2, y + 4, 4, 3, INK) })
      before(p, q => { for (const u of [-1, 1]) q.ellipse(cx + u * 8, y - 16, 2.6, 3, u < 0 ? hide : lit(hide, 0.8)) ; q.ellipse(cx, y - 13, 9, 4.5, wet(cx, y - 11, 9, 6)) }); before(p, q => lily(q, cx, y - 17)); return
    }
    const hy = y - 7, top = hy - Math.round(gape * 0.5), low = hy + 11 + gape
    before(p, q => { for (const u of [-1, 1]) { q.ellipse(cx + u * 9, top - 9, 2.6, 3, u < 0 ? hide : lit(hide, 0.85)); q.rect(cx + u * 9 - 0.5, top - 9, 1, 2, pink) } q.ellipse(cx, top - 3, 10, 7, wet(cx, top - 3, 10, 7)) })
    before(p, q => {
      q.ellipse(cx, low - 2, 13, 7.5, wet(cx, low - 3, 13, 8)); q.rect(cx - 11, top + 2, 22, low - top - 3, deep); q.ellipse(cx, low - 3, 10.5, 4.5, pink); q.ellipse(cx, low - 3, 5, 3, lit(pink, 1.4)); q.rect(cx - 4, top + 3, 8, 3, hex('#6e2440'))
    })
    before(p, q => { q.poly([[cx - 8, top - 4], [cx + 8, top - 4], [cx + 13, top], [cx + 13, top + 4], [cx + 10, top + 6], [cx - 10, top + 6], [cx - 13, top + 4], [cx - 13, top]], wet(cx, top + 1, 14, 8)) })
    p.rect(cx - 10, top + 6, 20, 1, pink); for (const u of [-1, 1]) { p.rect(cx + u * 9 - 1, top + 6, 3, 4, tusk); p.rect(cx + u * 4 - 1, top + 6, 2, 2, tusk); p.poly([[cx + u * 8 - 2, low - 1], [cx + u * 9, low - 9], [cx + u * 8 + 2, low - 1]], tusk); p.rect(cx + u * 3 - 1, low - 4, 2, 3, tusk); p.rect(cx + u * 6 - 1, top, 3, 2, dim); p.set(cx + u * 6, top + 1, INK); p.set(cx + u * 9, top + 4, dim); p.set(cx + u * 3, top + 4, dim) }
    for (const u of [-1, 1]) { before(p, q => q.ellipse(cx + u * 6, top - 6, 3, 3, lit(hide, 1.15))); p.rect(cx + u * 6 - 1, top - 7, 3, 3, WHITE); p.rect(cx + u * 6 - (u < 0 ? 0 : 1), top - 7, 2, 3, INK) }
    before(p, q => lily(q, cx, top - 10))
  }, spark(p, view, step) {
    // Still dripping.
    const drop = hex('#bfe6ff'), at: Pt[] = view === 'side' ? [[10, 20], [24, 14], [36, 18], [18, 44], [32, 45], [60, 42]] : [[18, 22], [56, 24], [21, 40], [53, 42], [37, 46]]
    at.forEach(([x, y], i) => { const v = (y + step * 2 + i * 3) % 6; p.set(x, y + v, drop); p.set(x, y + v - 1, WHITE) })
  } },
} satisfies Record<string, Beast>
