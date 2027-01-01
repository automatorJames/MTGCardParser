import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, orb, sink, WHITE } from './tools.ts'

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
const before = (p: Pixels, draw: (q: Pixels) => void, dark = 0.32) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline(dark)
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}

const DOWN = hex('#fbcb3c'), PALE = hex('#ffe98c'), AMBER = hex('#f5a326'), RUST = hex('#ec7419')
/** Something round, with a shadow of its own color and not merely a darker one. */
const plump = (p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB, low: RGB) => p.ellipse(cx, cy, rx, ry, (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8; return t < -0.42 ? lit(f, 1.22) : t > 0.45 ? low : f })

const SHADE = hex('#eeb02c')
/** One long feather from its root, at an angle (0 is right, a quarter turn is up): yellow, then amber, then orange at the tip. */
const quill = (p: Pixels, x: number, y: number, turn: number, len: number, wide: number, tip = true) => before(p, q => {
  const c = Math.cos(turn), s = -Math.sin(turn), at = (a: number, b: number): Pt => [x + c * a * len - s * b * wide, y + s * a * len + c * b * wide]
  q.poly([at(0, -0.2), at(0.45, -0.45), at(0.75, -0.5), at(0.93, -0.3), at(1, 0), at(0.93, 0.3), at(0.75, 0.5), at(0.45, 0.45), at(0, 0.2)], (u, v) => {
    const a = ((u - x) * c + (v - y) * s) / len, b = (v - y) * c - (u - x) * s
    return tip && a > 0.84 ? RUST : tip && a > 0.64 ? AMBER : b < -wide * 0.12 ? PALE : DOWN
  })
}, 0.62)

const PAPER = hex('#f3f1fb'), WAX = hex('#d02c4c')
/** A letter with its flap and a red seal. */
const letter = (p: Pixels, pts: [Pt, Pt, Pt, Pt]) => {
  const [a, b, c, d] = pts, m: Pt = [(a[0] + b[0] + c[0] + d[0]) / 4, (a[1] + b[1] + c[1] + d[1]) / 4]
  p.poly(pts, PAPER); p.poly([a, b, m], WHITE); p.poly([d, c, m], lit(PAPER, 0.88)); p.line(a[0], a[1], m[0], m[1], hex('#a9a5cc')); p.line(b[0], b[1], m[0], m[1], hex('#a9a5cc'))
  p.rect(Math.round(m[0]) - 1, Math.round(m[1]) - 1, 3, 3, WAX); p.set(m[0] - 1, m[1] - 1, hex('#f06a80'))
}

/** Final Fantasy, by its ordinary folk and beasts. */
export const FINALFANTASY = {
  /** A great yellow running bird: a hooked orange beak, a crest swept back in curls, a tail like a fan that turns to orange, and long brown legs with gray claws. */
  travelingChocobo: { w: 88, h: 74, body: 36, paint(page, view, step) {
    const s = legs(step), d = sink(step), foot = 72, hide = hex('#7c4c36'), p = view === 'side' ? new Pixels(page.w, page.h) : page, claw = hex('#c3c3cc'), beak = hex('#f39a2b'), flap = step % 2 ? 1 : 0
    const shin = (q: Pixels, hip: Pt, knee: Pt, heel: Pt, t: number, toes: number) => {
      const c = lit(hide, t); limb(q, [hip, [(hip[0] + knee[0]) / 2, (hip[1] + knee[1]) / 2]], 8, lit(DOWN, t * 0.94), 6); limb(q, [[(hip[0] + knee[0]) / 2, (hip[1] + knee[1]) / 2], knee, heel], 4.4, c, 4)
      for (let i = 1; i < 4; i++) { const k = i / 4; q.rect(knee[0] + (heel[0] - knee[0]) * k - 1, knee[1] + (heel[1] - knee[1]) * k, 2, 1, lit(c, 0.7)) }
      if (toes) { const [x, y] = heel; q.rect(x - 2, y, 9, 3, c); q.rect(x + 6, y + 1, 3, 2, lit(claw, t)); q.rect(x - 4, y + 1, 2, 2, lit(claw, t)); q.rect(x + 2, y + 2, 2, 1, lit(c, 0.65)) }
      else { const [x, y] = heel; for (const k of [-4, -1, 2]) { q.rect(x + k, y, 3, 2, k ? c : lit(c, 0.85)); q.rect(x + k, y + 2, 2, 1, lit(claw, t)) } }
    }
    if (view === 'side') {
      const y = d
      // The far leg, the fan, the near leg, and then the bird in front of them.
      before(p, q => shin(q, [40, 48 + y], [43 + (s ? -s * 5 : 1), 57 + y], [s > 0 ? 29 : s < 0 ? 53 : 41, foot - 2 - (s > 0 ? 4 : s < 0 ? 1 : 0)], 0.72, 1))
      const fan = [2.86, 2.64, 2.42, 2.2, 1.98, 1.76, 1.54]; fan.forEach((a, i) => quill(p, 25, 39 + y, a + (flap ? 0.07 : 0) + s * 0.03, 30 + (i % 2) * 2 - (i === 6 ? 5 : 0), 9))
      before(p, q => shin(q, [34, 49 + y], [37 + (s ? s * 5 : 2), 58 + y], [s > 0 ? 47 : s < 0 ? 23 : 35, foot - 2 - (s < 0 ? 4 : s > 0 ? 1 : 0)], 1, 1))
      before(p, q => {
        plump(q, 35, 42 + y, 16, 10.5, DOWN, SHADE); q.poly([[38, 36 + y], [50, 17 + y], [60, 19 + y], [57, 30 + y], [54, 42 + y], [47, 50 + y], [38, 50 + y]], (u, v) => (u - v * 0.5 > 42 - y * 0.5 ? SHADE : u + v < 78 + y ? PALE : DOWN))
        for (const [u, v] of [[40, 50], [44, 50], [48, 48], [52, 43], [21, 48], [25, 51], [30, 52]] as Pt[]) q.poly([[u - 2, v - 2 + y], [u + 3, v - 2 + y], [u + 1, v + 3 + y]], AMBER)
        for (const [u, v] of [[50, 30], [53, 35], [49, 38], [52, 27], [47, 43]] as Pt[]) { q.rect(u, v + y, 2, 1, AMBER); q.set(u + 2, v - 1 + y, AMBER) }
      })
      // The crest: three long wisps and a curl at the end of each.
      for (const [dx, dy, l] of [[-15, 2, 0], [-17, -4, 1], [-14, -10, 2]]) { const e: Pt = [54 + dx, 14 + y + dy - (flap ? l - 1 : 0)]; before(p, q => { bar(q, [55, 13 + y], e, 5, l === 1 ? DOWN : PALE, 2); q.rect(e[0] - 1, e[1] - 2, 2, 2, PALE); q.set(e[0] - 2, e[1] - 3, PALE) }, 0.55) }
      before(p, q => {
        plump(q, 57, 16 + y, 8, 7.5, DOWN, SHADE); q.rect(53, 9 + y, 5, 2, PALE)
        q.poly([[62, 18 + y], [71, 19 + y], [69, 23 + y], [62, 23 + y]], lit(beak, 0.72)); q.rect(63, 18 + y, 7, 2, hex('#a63a2a'))
        q.poly([[61, 11 + y], [66, 9 + y], [72, 11 + y], [76, 15 + y], [76, 21 + y], [73, 18 + y], [62, 18 + y]], (_u, v) => (v < 12 + y ? lit(beak, 1.35) : v > 15 + y ? lit(beak, 0.9) : beak)); q.rect(67, 12 + y, 2, 1, lit(beak, 0.6))
        q.rect(58, 12 + y, 3, 4, INK); q.set(58, 12 + y, WHITE); q.rect(56, 18 + y, 3, 1, AMBER)
      }, 0.5)
      before(p, q => {
        const t = flap * 2; q.poly([[43, 36 + y], [37, 33 + y], [29, 35 + y], [19, 38 + y - t], [12, 37 + y - t * 2], [17, 43 + y - t], [16, 45 + y - t], [23, 47 + y - t], [30, 49 + y], [39, 47 + y], [44, 42 + y]], (_u, v) => (v < 38 + y ? PALE : v > 44 + y - t ? AMBER : DOWN))
        q.line(38, 41 + y, 20, 41 + y - t, AMBER); q.line(38, 44 + y, 24, 45 + y - t, lit(AMBER, 0.8)); q.line(41, 38 + y, 41, 43 + y, AMBER)
      }, 0.5)
      // Painted from the edge, and set down seven further in, for the tail.
      for (let v = 0; v < p.h; v++) for (let u = 0; u + 7 < p.w; u++) if (p.solid(u, v)) { const k = (v * p.w + u) * 4; page.set(u + 7, v, [p.data[k], p.data[k + 1], p.data[k + 2]]) }
      return
    }
    const back = view === 'back', cx = 44, y = d
    const leg = (x: number, lift: number, t: number) => before(p, q => shin(q, [x, 50 + y], [x, 59 + y - lift * 0.4], [x, foot - 2 - lift], t, 0))
    const fan = () => { for (const a of [0.42, 2.72, 0.72, 2.42, 1.02, 2.12, 1.32, 1.82, 1.57]) quill(p, cx, 42 + y, a + (a > 1.57 ? -flap : flap) * 0.07 + s * 0.03, 33 - Math.abs(a - 1.57) * 4, 9) }
    const wings = () => { for (const e of [-1, 1]) before(p, q => { const t = flap * 2; q.poly([[cx + e * 9, 33 + y], [cx + e * 14, 35 + y], [cx + e * (18 + t), 45 + y], [cx + e * (17 + t), 52 + y - t], [cx + e * 13, 50 + y], [cx + e * 9, 46 + y]], (_u, v) => (v < 38 + y ? PALE : v > 46 + y ? AMBER : DOWN)); q.line(cx + e * 12, 39 + y, cx + e * (14 + t), 48 + y, AMBER) }, 0.5) }
    const crest = (v: number) => { for (const [u, w, l] of [[-14, -4, 1], [14, -4, 1], [-9, -10, 1], [9, -9, 1], [-2, -12, 0]]) before(p, q => { const a: Pt = [cx + u, v + w - flap * l]; limb(q, [[cx + u * 0.25, v], [cx + u * 0.6, v + w * 0.8], a], 4.4, PALE, 2); q.set(a[0] + Math.sign(u) * 2, a[1] + 1, PALE); q.set(a[0] + Math.sign(u), a[1], PALE) }, 0.55) }
    if (back) {
      leg(cx - 6, s < 0 ? 4 : 0, 0.95); leg(cx + 6, s > 0 ? 4 : 0, 0.95)
      before(p, q => { plump(q, cx, 42 + y, 14, 12, DOWN, SHADE); q.rect(cx - 5, 20 + y, 10, 16, DOWN) }); crest(15 + y); before(p, q => plump(q, cx, 17 + y, 7.5, 7, DOWN, SHADE), 0.5); wings(); fan()
      before(p, q => { plump(q, cx, 44 + y, 9, 7, DOWN, SHADE); for (const u of [-7, -2, 3]) q.poly([[cx + u, 48 + y], [cx + u + 5, 48 + y], [cx + u + 2, 54 + y]], AMBER) }, 0.5); return
    }
    fan(); leg(cx - 6, s > 0 ? 4 : 0, 1); leg(cx + 6, s < 0 ? 4 : 0, 0.9)
    before(p, q => {
      plump(q, cx, 42 + y, 14, 12, DOWN, SHADE); q.poly([[cx - 6, 20 + y], [cx + 6, 20 + y], [cx + 9, 32 + y], [cx + 13, 41 + y], [cx - 13, 41 + y], [cx - 9, 32 + y]], (u, v) => (u < cx - 1 - (v - 20 - y) * 0.42 ? PALE : u > cx + 3 + (v - 20 - y) * 0.34 ? SHADE : DOWN))
      for (const [u, v] of [[-6, 34], [2, 36], [-2, 40], [6, 32], [-4, 29], [4, 43], [-8, 42]] as Pt[]) { q.rect(cx + u, v + y, 2, 1, AMBER); q.set(cx + u + 1, v + 1 + y, AMBER) }
      for (const u of [-10, -5, 0, 5]) q.poly([[cx + u, 51 + y], [cx + u + 5, 51 + y], [cx + u + 2, 56 + y]], AMBER)
    }); wings(); crest(14 + y)
    before(p, q => {
      plump(q, cx, 17 + y, 9, 8, DOWN, SHADE); for (const e of [-8, 5]) { q.rect(cx + e, 14 + y, 3, 4, INK); q.set(cx + e, 14 + y, WHITE) }
      q.rect(cx - 3, 23 + y, 6, 4, hex('#a63a2a')); q.rect(cx - 2, 26 + y, 4, 2, lit(beak, 0.75)); q.poly([[cx - 2, 13 + y], [cx + 2, 13 + y], [cx + 5, 18 + y], [cx + 4, 23 + y], [cx + 1, 26 + y], [cx - 1, 26 + y], [cx - 4, 23 + y], [cx - 5, 18 + y]], ball(beak, cx, 19 + y, 6, 7)); q.rect(cx - 2, 17 + y, 1, 1, lit(beak, 0.6)); q.rect(cx + 1, 17 + y, 1, 1, lit(beak, 0.6))
    }, 0.5)
  } },

  /** A small green thing with a round head and two round yellow lamps for eyes, in a brown habit with the hood down, a tail behind it: an iron lantern in one hand and a cook's knife in the other. */
  tonberry: { w: 60, h: 50, body: 34, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), cx = 30, foot = 48, e = back ? -1 : 1
    const skin = hex('#4b8a48'), cloth = hex('#b98a5a'), fold = hex('#8d6240'), shoe = hex('#7c3226'), iron = hex('#4a4a50'), eye = hex('#ffd23c')
    const robe = (x0: number, w: number): Fill => (x, y) => { const t = (x - x0) / w; return t > 0.74 ? fold : (x * 5 + y * 3) % 17 === 0 ? fold : t < 0.22 ? lit(cloth, 1.2) : cloth }
    const lantern = (q: Pixels, x: number, y: number) => {
      q.rect(x - 2, y - 1, 4, 1, iron); q.rect(x - 2, y, 1, 2, iron); q.rect(x + 1, y, 1, 2, iron); q.poly([[x - 2, y + 2], [x + 2, y + 2], [x + 6, y + 6], [x - 6, y + 6]], lit(iron, 1.25)); q.rect(x - 6, y + 6, 12, 1, lit(iron, 0.7))
      q.rect(x - 5, y + 7, 10, 9, hex('#fff0a8')); for (const k of [-5, -1, 0, 4]) q.rect(x + k, y + 7, 1, 9, iron); q.rect(x - 5, y + 11, 10, 1, iron); q.rect(x - 6, y + 16, 12, 2, iron)
    }
    // A broad kitchen blade, its edge bright and its tip cut aslant.
    const knife = (q: Pixels, x: number, y: number, k: number) => { q.rect(x - 1, y - 2, 3, 5, hex('#5b3424')); q.poly([[x - 2, y - 2], [x + 3, y - 2], [x + 3 + k, y - 12], [x + 1 + k * 2, y - 17], [x - 3 + k, y - 11]], hex('#8f95a6')); q.line(x - 2, y - 3, x - 3 + k, y - 11, hex('#eef2fa')); q.line(x - 3 + k, y - 11, x + 1 + k * 2, y - 17, hex('#eef2fa')) }
    const arm = (q: Pixels, a: Pt, b: Pt, t: number) => { bar(q, a, b, 7, lit(cloth, t), 9); q.ellipse(b[0], b[1], 3.6, 3.6, lit(skin, t)); q.rect(b[0] - 2, b[1] - 3, 2, 1, lit(skin, t * 1.25)) }
    const tail = (q: Pixels, pts: Pt[]) => { limb(q, pts, 7, lit(skin, 0.85), 3.4); const [x, y] = pts[pts.length - 1]; q.poly([[x - 1, y + 2], [x - 6, y - 4], [x - 1, y - 3], [x + 3, y - 7], [x + 3, y + 1]], skin) }
    const lamp = (q: Pixels, x: number, y: number, r = 3) => { q.ellipse(x, y, r + 1, r + 1, hex('#1f3d28')); q.ellipse(x, y, r, r, eye); q.rect(x - 1, y - 2, 2, 2, hex('#fff6b8')) }
    if (side) {
      const y = d; before(p, q => tail(q, [[cx - 7, 41 + y], [cx - 14, 41 + y], [cx - 18, 36 + y - s], [cx - 17, 30 + y - s * 2]]))
      before(p, q => { arm(q, [cx + 3, 29 + y], [cx + 13, 30 + y - s], 0.75); knife(q, cx + 14, 29 + y - s, 2) })
      before(p, q => { q.rect(cx - 4 - s * 3, foot - 3, 8, 3, lit(shoe, 0.7)) }); before(p, q => { q.rect(cx - 2 + s * 3, foot - 3 - (s ? 1 : 0), 9, 3, shoe) })
      before(p, q => { q.poly([[cx - 6, 24 + y], [cx + 6, 24 + y], [cx + 9, 38 + y], [cx + 10, 45], [cx - 10, 45], [cx - 9, 36 + y]], robe(cx - 10, 20)); q.rect(cx - 9, 44, 18, 1, fold) })
      before(p, q => { q.ellipse(cx - 5, 23 + y, 9, 4.5, ball(cloth, cx - 5, 23 + y, 9, 4.5)); q.poly([[cx - 13, 20 + y], [cx - 4, 18 + y], [cx - 6, 28 + y], [cx - 12, 27 + y]], cloth) })
      before(p, q => { orb(q, cx + 2, 13 + y, 11, 10.5, skin); q.ellipse(cx + 12, 16 + y, 3, 3, skin); q.ellipse(cx - 2, 7 + y, 3, 1.6, hex('#8fc77a')); lamp(q, cx + 8, 12 + y); q.rect(cx + 9, 19 + y, 4, 1, hex('#1f3d28')) })
      before(p, q => lantern(q, cx + 8 + s * 2, 25 + y)); before(p, q => arm(q, [cx - 2, 27 + y], [cx + 7 + s * 2, 25 + y], 1)); return
    }
    const y = d, sway = s
    if (!back) before(p, q => tail(q, [[cx + 7, 41 + y], [cx + 16, 42 + y], [cx + 20, 37 + y + s], [cx + 21, 31 + y + s]]))
    before(p, q => q.rect(cx - 9, foot - 3 - (s * e > 0 ? 2 : 0), 8, 3, shoe)); before(p, q => q.rect(cx + 1, foot - 3 - (s * e < 0 ? 2 : 0), 8, 3, lit(shoe, 0.85)))
    if (back) before(p, q => { arm(q, [cx - 7, 28 + y], [cx - 15, 28 + y + s], 1); knife(q, cx - 16, 27 + y + s, -1) })
    before(p, q => { q.poly([[cx - 8, 23 + y], [cx + 8, 23 + y], [cx + 11, 37 + y], [cx + 12, 45], [cx - 12, 45], [cx - 11, 36 + y]], robe(cx - 12, 24)); q.line(cx - 3, 33 + y, cx - 5 + sway, 43, fold); q.line(cx + 4, 35 + y, cx + 5 + sway, 43, fold); q.rect(cx - 11, 44, 22, 1, fold) })
    if (back) {
      before(p, q => tail(q, [[cx, 39 + y], [cx - 2, 43 + y], [cx - 9 - s, 44 + y], [cx - 16 - s * 2, 41 + y]])); before(p, q => orb(q, cx, 13 + y, 12, 10.5, skin))
      before(p, q => { q.ellipse(cx, 24 + y, 11, 5, ball(cloth, cx, 24 + y, 11, 5)); q.poly([[cx - 8, 24 + y], [cx + 8, 24 + y], [cx + 3, 33 + y], [cx - 3, 33 + y]], lit(cloth, 0.9)); q.line(cx - 7, 23 + y, cx + 7, 23 + y, fold) })
      before(p, q => lantern(q, cx + 17, 27 + y - s)); before(p, q => arm(q, [cx + 8, 28 + y], [cx + 16, 27 + y - s], 0.85)); return
    }
    before(p, q => q.ellipse(cx, 23 + y, 12, 5, ball(cloth, cx, 23 + y, 12, 5)))
    before(p, q => { orb(q, cx, 13 + y, 12, 10.5, skin); q.ellipse(cx - 4, 6 + y, 3.4, 1.7, hex('#8fc77a')); lamp(q, cx - 6, 14 + y); lamp(q, cx + 6, 14 + y); q.rect(cx - 2, 20 + y, 4, 1, hex('#1f3d28')) })
    before(p, q => lantern(q, cx - 17, 27 + y + s)); before(p, q => arm(q, [cx - 7, 28 + y], [cx - 15, 27 + y + s], 1.05))
    before(p, q => knife(q, cx + 15, 30 + y - s, -1)); before(p, q => arm(q, [cx + 8, 28 + y], [cx + 15, 31 + y - s], 0.9))
  }, spark(p, view, step) {
    const s = legs(step), d = sink(step), [x, y] = view === 'side' ? [38 + s * 2, 25 + d] : view === 'back' ? [47, 27 + d - s] : [13, 27 + d + s]
    p.rect(x - 3, y + 8 + (step % 2), 1, 2, WHITE); p.rect(x + 2, y + 13 - (step % 2), 1, 2, WHITE)
  } },

  /** A plump cream-colored moogle in a blue postman's cap with a gold leaf on it: eyes shut with joy, a red nose, an orange pompom on a wire, little magenta bat's wings, a bag of letters on a red strap, and one letter held out. */
  deliveryMoogle: { w: 72, h: 70, body: 37, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), cx = 36, e = back ? -1 : 1, bob = [0, 1, 2, 1][step], beat = [0, 4, 8, 4][step], X = (u: number) => cx + e * u
    const fur = hex('#f2d8d2'), blue = hex('#3b55ad'), pink = hex('#ea7f8e'), strap = hex('#b92c48'), wing = hex('#c23a80'), gold = hex('#f0c070'), pom = hex('#ff7a26')
    const flap = (q: Pixels, x: number, y: number, k: number) => { q.poly([[x, y], [x + k * 9, y - 9 + beat], [x + k * 20, y - 9 + beat * 1.4], [x + k * 16, y - 1 + beat * 0.8], [x + k * 11, y + 4 + beat * 0.5], [x + k * 7, y + 2], [x + k * 3, y + 6]], wing); q.line(x, y, x + k * 9, y - 9 + beat, lit(wing, 1.35)); q.line(x + k * 9, y - 9 + beat, x + k * 19, y - 9 + beat * 1.4, lit(wing, 1.35)); q.line(x + k * 9, y - 8 + beat, x + k * 11, y + 3 + beat * 0.5, lit(wing, 0.66)) }
    const ball3 = (q: Pixels, x: number, y: number) => { orb(q, x, y, 5, 5, pom); q.rect(x - 3, y - 3, 2, 2, hex('#ffd0a0')) }
    const ear = (q: Pixels, x: number, y: number, k: number) => { q.poly([[x, y], [x + k * 8, y - 7 + (step % 2)], [x + k * 5, y + 5]], fur); if (!back) q.poly([[x + k * 2, y], [x + k * 6, y - 4 + (step % 2)], [x + k * 4, y + 3]], pink) }
    const bag = (q: Pixels, x: number, y: number) => { for (const [u, v, k] of [[-5, -4, -2], [-1, -6, 0], [3, -4, 2]]) { q.poly([[x + u, y + 2], [x + u + k, y + v], [x + u + k + 5, y + v + 1], [x + u + 4, y + 3]], k ? PAPER : WHITE); q.line(x + u + k, y + v, x + u + k + 4, y + v + 1, hex('#a9a5cc')) } q.poly([[x - 7, y + 1], [x + 8, y + 1], [x + 7, y + 11], [x + 4, y + 13], [x - 4, y + 13], [x - 7, y + 10]], ball(strap, x, y + 6, 9, 8)); q.rect(x - 7, y + 1, 15, 2, lit(strap, 1.25)); q.rect(x - 1, y + 4, 3, 3, hex('#cfd4e2')) }
    const foot = (q: Pixels, x: number, y: number, t = 1) => { q.ellipse(x, y, 4, 3.2, lit(fur, t)); q.rect(x - 2, y + 2, 4, 1, lit(fur, t * 0.75)) }
    // The letters that get away from it.
    const loose = (q: Pixels, x: number, y: number, k: number) => { const t = k % 2 ? -2 : 2; q.poly([[x, y - t / 2], [x + 8, y + t / 2], [x + 8 - t / 2, y + 6 + t / 2], [x - t / 2, y + 6 - t / 2]], PAPER); q.line(x + 1, y + 1 - t / 2, x + 4, y + 3, hex('#a9a5cc')); q.line(x + 7, y + 1 + t / 2, x + 4, y + 3, hex('#a9a5cc')); q.rect(x + 3, y + 3, 2, 2, WAX) }
    const stray: Pt[] = side ? [[4, 54], [3, 30]] : back ? [[3, 54], [3, 22]] : [[60, 55], [61, 23]]
    stray.forEach(([x, y], i) => { const v = y + [0, 2, 3, 1][(step + i * 2) % 4]; before(p, q => loose(q, x, v, step + i)) })
    const y = bob + 6
    if (side) {
      before(p, q => { q.poly([[cx + 5, 41 + y], [cx + 11, 37 + y], [cx + 12, 41 + y], [cx + 6, 45 + y]], lit(fur, 0.8)) })
      before(p, q => foot(q, cx + 3 - s * 2, 65 - (s > 0 ? 1 : 0), 0.8)); before(p, q => foot(q, cx - 2 + s * 2, 66 - (s < 0 ? 1 : 0)))
      before(p, q => plump(q, cx, 47 + y, 9.5, 10.5, fur, hex('#d3a5a6'))); before(p, q => { q.line(cx - 8, 41 + y, cx + 6, 52 + y, strap, 3) }); before(p, q => flap(q, cx - 7, 43 + y, -1)); before(p, q => bag(q, cx - 4, 48 + y))
      p.line(cx - 4, 10 + y, cx - 9, 2 + y, INK); p.line(cx - 9, 2 + y, cx - 16, 1 + y, INK); p.line(cx - 16, 1 + y, cx - 20, 4 + y, INK); before(p, q => ball3(q, cx - 23, 8 + y + (step % 2)))
      before(p, q => { plump(q, cx + 1, 26 + y, 14, 12, fur, hex('#d3a5a6')); q.ellipse(cx + 12, 30 + y, 5, 4.4, fur); q.ellipse(cx + 17, 28 + y, 2.2, 2.2, hex('#e03c4c')); q.set(cx + 16, 27 + y, WHITE); q.line(cx + 9, 33 + y, cx + 13, 32 + y, INK); q.line(cx + 5, 26 + y, cx + 7, 25 + y, INK); q.line(cx + 7, 25 + y, cx + 10, 27 + y, INK); q.ellipse(cx + 5, 31 + y, 2.4, 1.6, hex('#f5b3b0')); q.line(cx + 3, 33 + y, cx - 1, 34 + y, lit(fur, 0.5)); q.line(cx + 3, 35 + y, cx, 37 + y, lit(fur, 0.5)) })
      before(p, q => ear(q, cx - 7, 20 + y, -1))
      before(p, q => { q.poly([[cx - 9, 18 + y], [cx - 12, 11 + y], [cx - 6, 7 + y], [cx + 8, 6 + y], [cx + 14, 9 + y], [cx + 12, 17 + y]], ball(blue, cx, 12 + y, 14, 8)); q.rect(cx - 9, 16 + y, 21, 3, lit(blue, 0.7)); q.poly([[cx + 7, 17 + y], [cx + 13, 16 + y], [cx + 20, 20 + y], [cx + 9, 20 + y]], hex('#242a4c')); q.rect(cx + 9, 11 + y, 3, 4, gold) })
      before(p, q => letter(q, [[cx + 15, 35 + y], [cx + 30, 32 + y], [cx + 31, 43 + y], [cx + 16, 46 + y]])); before(p, q => limb(q, [[cx + 3, 43 + y], [cx + 10, 43 + y], [cx + 15, 41 + y]], 5, fur, 4.4)); return
    }
    if (!back) { before(p, q => { flap(q, cx - 9, 40 + y, -1); flap(q, cx + 9, 40 + y, 1) }) }
    before(p, q => foot(q, cx - 5, 66 - (s > 0 ? 2 : 0))); before(p, q => foot(q, cx + 5, 66 - (s < 0 ? 2 : 0), 0.9))
    before(p, q => plump(q, cx, 47 + y, 11, 10.5, fur, hex('#d3a5a6'))); before(p, q => q.line(X(-8), 39 + y, X(8), 50 + y, strap, 3))
    const wire = () => { p.line(X(-7), 9 + y, X(-12), 2 + y, INK); p.line(X(-12), 2 + y, X(-19), 1 + y, INK); p.line(X(-19), 1 + y, X(-23), 4 + y, INK); before(p, q => ball3(q, X(-26), 8 + y + (step % 2))) }
    const cap = (q: Pixels) => { q.poly([[cx - 12, 18 + y], [cx - 15, 10 + y], [cx - 8, 6 + y], [cx + 8, 6 + y], [cx + 15, 10 + y], [cx + 12, 18 + y]], ball(blue, cx, 12 + y, 15, 8)); q.rect(cx - 12, 16 + y, 24, 3, lit(blue, 0.7)) }
    const hold = () => { before(p, q => letter(q, back ? [[X(-27), 35 + y], [X(-13), 37 + y], [X(-14), 47 + y], [X(-28), 45 + y]] : [[cx - 29, 34 + y], [cx - 13, 37 + y], [cx - 14, 48 + y], [cx - 30, 45 + y]])); before(p, q => limb(q, [[X(-8), 42 + y], [X(-15), 42 + y]], 5, fur, 4.4)) }
    if (back) {
      hold(); before(p, q => limb(q, [[X(8), 42 + y], [X(14), 38 + y - s]], 5, fur, 4.4)); before(p, q => bag(q, X(11), 48 + y)); before(p, q => { flap(q, cx - 3, 43 + y, -1); flap(q, cx + 3, 43 + y, 1) }); wire()
      before(p, q => plump(q, cx, 26 + y, 16, 12, fur, hex('#d3a5a6'))); before(p, q => { ear(q, cx - 12, 20 + y, -1); ear(q, cx + 12, 20 + y, 1) }); before(p, cap); return
    }
    before(p, q => bag(q, cx + 11, 48 + y)); wire()
    before(p, q => { ear(q, cx - 12, 20 + y, -1); ear(q, cx + 12, 20 + y, 1) })
    before(p, q => {
      plump(q, cx, 26 + y, 16, 12, fur, hex('#d3a5a6')); q.ellipse(cx, 31 + y, 7, 4.5, lit(fur, 1.15)); q.ellipse(cx, 27 + y, 2.6, 2.2, hex('#e03c4c')); q.set(cx - 1, 26 + y, WHITE)
      for (const k of [-1, 1]) { const u = k < 0 ? cx - 11 : cx + 5; q.rect(u + 1, 24 + y, 4, 1, INK); q.rect(u, 25 + y, 1, 2, INK); q.rect(u + 5, 25 + y, 1, 2, INK); q.ellipse(cx + k * 10, 30 + y, 2.6, 1.7, hex('#f5a9a8')); q.line(cx + k * 11, 33 + y, cx + k * 14, 33 + y, lit(fur, 0.5)); q.line(cx + k, 32 + y, cx + k * 4, 33 + y, INK); q.set(cx + k * 5, 32 + y, INK) }
      q.rect(cx - 1, 30 + y, 2, 2, INK)
    })
    before(p, q => { cap(q); q.poly([[cx - 11, 18 + y], [cx + 11, 18 + y], [cx + 8, 21 + y], [cx - 8, 21 + y]], hex('#242a4c')); q.rect(cx - 7, 19 + y, 5, 1, hex('#8a94c8')); q.rect(cx - 1, 10 + y, 2, 5, gold); q.poly([[cx - 5, 9 + y], [cx - 1, 12 + y], [cx - 1, 14 + y], [cx - 4, 13 + y]], gold); q.poly([[cx + 5, 9 + y], [cx + 1, 12 + y], [cx + 1, 14 + y], [cx + 4, 13 + y]], gold) })
    hold(); before(p, q => limb(q, [[cx + 8, 42 + y], [cx + 14, 37 + y - s]], 5, fur, 4.4))
  } },

  /** A tower of cold blue pudding, violet down one side: an enormous roaring mouth with icicles for teeth, two pink eyes, sides that run down like arms, pale lumps afloat in its belly, and ice breaking up round its foot. */
  iceFlan: { w: 76, h: 74, body: 38, glow: 0.12, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = 38, foot = 72, d = [0, 1, 2, 1][step], w = [0, 1, 0, -1][step]
    const sea = hex('#3fa9cf'), vio = hex('#6f5fb8'), ice = hex('#a6f0f5'), deep = hex('#1a3152'), lump = hex('#8fe6f2'), e = back ? -1 : 1
    // Violet on its right hand, sea blue on its left, with a wet edge where the light falls.
    const jelly = (x0: number, wide: number, t = 1): Fill => (x, y) => { let k = (x - x0) / wide; if (back) k = 1 - k; const c = side ? mix(vio, sea, Math.min(1, Math.floor(k * 6 + (y % 2) * 0.3) / 4)) : mix(vio, sea, Math.min(1, Math.max(0, Math.floor(k * 5 + (y % 2) * 0.3) / 4))); return lit(c, t * (k > 0.9 ? 1.2 : k < 0.1 ? 0.8 : 1)) }
    const shard = (q: Pixels, x: number, h: number, k: number) => { q.poly([[x - 4, foot], [x + k, foot - h], [x + 4, foot]], ice); q.poly([[x + 1, foot], [x + k, foot - h], [x + 4, foot]], hex('#58bcd8')) }
    const tooth = (q: Pixels, x: number, y: number, h: number) => q.poly([[x - 2, y], [x + 2, y], [x + 0.5, y + h], [x - 0.5, y + h]], hex('#d8fbff'))
    for (const [u, h, k] of [[-31, 15, -3], [-23, 9, -1], [24, 11, 1], [31, 19, 3]]) before(p, q => shard(q, cx + e * u, h + ((step + u) & 1), e * k))
    const base = (q: Pixels, r: number) => { q.ellipse(cx, foot - 6, r, 7, jelly(cx - r, r * 2, 0.85)); for (let i = -2; i <= 2; i++) q.ellipse(cx + i * r * 0.42 + w, foot - 3, r * 0.27, 4, jelly(cx - r, r * 2, i % 2 ? 1 : 0.9)) }
    if (side) {
      before(p, q => base(q, 24))
      before(p, q => { q.poly([[cx - 20, foot - 6], [cx - 17, 46 + d], [cx - 15, 24 + d], [cx - 10, 11 + d], [cx, 5 + d], [cx + 10, 8 + d], [cx + 12, 20 + d], [cx + 9, 42 + d], [cx + 16, 52 + d], [cx + 20, foot - 6]], jelly(cx - 20, 40)) })
      // The mouth in profile: the upper jaw over the dark, and the lip of the lower one.
      before(p, q => { q.poly([[cx - 2, 20 + d], [cx + 16, 17 + d], [cx + 17, 41 + d], [cx, 41 + d], [cx - 4, 31 + d]], deep); q.ellipse(cx + 8, 40 + d, 7, 4, hex('#3d7fa6')) })
      before(p, q => { q.poly([[cx - 6, 16 + d], [cx - 2, 8 + d], [cx + 8, 7 + d], [cx + 18, 12 + d], [cx + 21, 18 + d], [cx + 18, 21 + d], [cx + 6, 20 + d], [cx - 3, 25 + d]], jelly(cx - 10, 34, 1.15)); q.line(cx + 6, 9 + d, cx + 17, 13 + d, ice) })
      tooth(p, cx + 17, 21 + d, 9); tooth(p, cx + 10, 21 + d, 6); tooth(p, cx + 4, 22 + d, 4)
      before(p, q => { q.poly([[cx - 5, 36 + d], [cx + 4, 42 + d], [cx + 18, 39 + d], [cx + 21, 42 + d], [cx + 18, 47 + d], [cx + 4, 49 + d], [cx - 6, 46 + d]], jelly(cx - 10, 32, 1.12)); q.line(cx + 6, 43 + d, cx + 18, 41 + d, ice) })
      tooth(p, cx + 17, 40 + d, -8); tooth(p, cx + 10, 42 + d, -5)
      before(p, q => { q.poly([[cx - 7, 24 + d], [cx - 2, 22 + d], [cx, 40 + d], [cx - 1 + w, 56 + d], [cx - 5 + w, 64], [cx - 12 + w, 64], [cx - 9, 46 + d]], jelly(cx - 16, 22, 1.05)); q.line(cx - 5, 26 + d, cx - 5, 44 + d, ice); q.line(cx - 6 + w, 50 + d, cx - 8 + w, 60, ice) })
      for (const [x, y, r] of [[cx + 10, 55 - w, 3], [cx + 14, 62 + w, 3.4], [cx + 6, 63, 2.4]]) { p.ellipse(x, y, r, r * 0.8, lump); p.rect(x - 1, y - 1, 2, 1, WHITE) }
      before(p, q => { q.ellipse(cx + 5, 11 + d, 4, 3.4, hex('#f2a8ee')); q.rect(cx + 6, 10 + d, 2, 3, WHITE) }); before(p, q => q.poly([[cx - 1, 6 + d], [cx + 2, 5 + d], [cx + 12, 11 + d], [cx + 10, 11 + d]], lit(sea, 0.75))); return
    }
    before(p, q => base(q, 30))
    before(p, q => { q.poly([[cx - 26, foot - 6], [cx - 21, 48 + d], [cx - 19, 28 + d], [cx - 17, 14 + d], [cx - 10, 7 + d], [cx, 4 + d], [cx + 10, 7 + d], [cx + 17, 14 + d], [cx + 19, 28 + d], [cx + 21, 48 + d], [cx + 26, foot - 6]], jelly(cx - 24, 48)) })
    const arm = (k: number) => before(p, q => { const u = (n: number) => cx + k * n; q.poly([[u(16), 16 + d], [u(20), 22 + d], [u(21), 40 + d], [u(25) + w, 54 + d], [u(30) + w, 64], [u(28) + w, 67], [u(21) + w, 63], [u(17), 50 + d], [u(15), 34 + d]], jelly(cx - 24, 48, 1.1)); q.line(u(18), 24 + d, u(18), 40 + d, k * e > 0 ? ice : lit(vio, 1.35)); q.line(u(20), 46 + d, u(24) + w, 58, k * e > 0 ? ice : lit(vio, 1.35)) })
    arm(-1); arm(1)
    if (back) { for (const [x, y, r] of [[-7, 24, 3], [6, 18, 2.2], [2, 36, 4], [-9, 48, 3], [9, 50, 3.4]]) { p.ellipse(cx + x + w, y + d, r, r * 0.85, lit(sea, 1.25)); p.rect(cx + x + w - 1, y + d - 1, 2, 1, ice) } p.line(cx - 9, 9 + d, cx - 2, 6 + d, ice); return }
    for (const [x, y, r] of [[-13, 59, 3.6], [13, 58, 3.8], [0, 60, 4.2], [-6, 65, 3], [7, 65, 2.8]]) { before(p, q => q.ellipse(cx + x, y + (x & 1 ? w : -w), r, r * 0.8, lump), 0.6); p.rect(cx + x - 2, y - 1 + (x & 1 ? w : -w), 2, 1, WHITE) }
    before(p, q => { q.poly([[cx - 12, 15 + d], [cx, 13 + d], [cx + 12, 15 + d], [cx + 18, 23 + d], [cx + 19, 44 + d], [cx + 11, 50 + d], [cx, 51 + d], [cx - 11, 50 + d], [cx - 19, 44 + d], [cx - 18, 23 + d]], jelly(cx - 20, 40, 1.15)); q.line(cx - 9, 15 + d, cx + 9, 15 + d, ice); q.line(cx - 10, 48 + d, cx + 10, 48 + d, ice) })
    p.poly([[cx - 11, 20 + d], [cx + 11, 20 + d], [cx + 15, 26 + d], [cx + 15, 41 + d], [cx + 9, 45 + d], [cx - 9, 45 + d], [cx - 15, 41 + d], [cx - 15, 26 + d]], (_x, y) => (y < 25 + d ? hex('#101c38') : deep)); p.ellipse(cx, 43 + d, 7, 4, hex('#3d7fa6')); p.rect(cx - 3, 40 + d, 4, 1, ice)
    for (const [u, h] of [[-10, 10], [-4, 5], [4, 5], [10, 10]]) tooth(p, cx + u, 20 + d, h); for (const [u, h] of [[-12, -7], [-7, -9], [7, -9], [12, -7]]) tooth(p, cx + u, 45 + d, h)
    for (const k of [-1, 1]) { before(p, q => { q.ellipse(cx + k * 11, 12 + d, 5, 4.4, hex('#f2a8ee')); q.ellipse(cx + k * 10, 12 + d, 2.4, 2.4, WHITE) }); before(p, q => q.poly([[cx + k * 17, 6 + d], [cx + k * 12, 5 + d], [cx + k * 3, 12 + d], [cx + k * 6, 13 + d]], jelly(cx - 24, 48, 0.8))) }
  }, spark(p, view, step) {
    for (const [x, y] of [[6, 30], [70, 22], [12, 50], [66, 44]] as Pt[]) { const v = y - step * 3, c = (x + step) % 2 ? WHITE : hex('#a6f0f5'); p.set(x, v, c); if ((x + step) % 3 === 0) { p.set(x - 1, v, c); p.set(x + 1, v, c); p.set(x, v - 1, c); p.set(x, v + 1, c) } }
    if (view !== 'back') p.set(view === 'side' ? 45 : 27, 11 + [0, 1, 2, 1][step], WHITE)
  } },

  /** A huge tan worm reared up out of a burst of sand: ring on ring of hide with thorns down its back, a round mouth full of teeth in circles with a purple lip, and a crown of teal feelers. */
  sandworm: { w: 92, h: 104, body: 37, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', e = back ? -1 : 1, foot = 102, w = [0, 1.5, 0, -1.5][step], d = sink(step)
    const hide = hex('#b08a4c'), moss = hex('#8a8a4a'), sand = hex('#ecd79a'), teal = hex('#2fc4a4'), lip = hex('#8a3a78'), cx = 46, X = (u: number) => cx + e * u
    // Where each ring of it is, from the ground up, and how wide.
    const spine: [number, number, number][] = side ? [[-6, 84, 17], [-11, 74, 16.5], [-14, 64, 16], [-15, 54, 15.5], [-13, 44, 15], [-8, 34, 14.5], [0, 26, 14.5]] : [[11, 84, 18], [9, 75, 17.5], [5, 66, 17], [0, 57, 16.5], [-5, 48, 16], [-8, 39, 15.5], [-9, 30, 15.5]]
    const at = spine.map(([u, v, r], i): [number, number, number] => [X(u + w * Math.sin(i * 0.9 + 0.4)), v + 8 + d * (i / 6), r])
    const skin = (x: number, y: number, r: number, c: RGB): Fill => (a, b) => { const t = (a - x) / r; return t < -0.62 ? lit(c, 1.05) : t < -0.1 ? lit(c, 1.28) : t > 0.55 ? lit(c, 0.62) : b > y + 4 ? lit(c, 0.82) : c }
    const mound = (q: Pixels, front: boolean) => {
      // Sheets of sand thrown out to either side, and the heap it came up through.
      if (!front) for (const [k, far, tall, near] of [[-1, 41, 24, 14], [1, 41, 21, 16], [-1, 32, 34, 12], [1, 33, 32, 15]]) { const t = tall + 3 * Math.sin(step * 1.57 + far); q.poly([[cx + k * near, foot], [cx + k * (near + 8), foot - t * 0.5], [cx + k * far, foot - t], [cx + k * (far - 3), foot - t * 0.45], [cx + k * (far - 1), foot]], (_a, b) => (b < foot - t * 0.6 ? lit(sand, 1.35) : far < 40 ? sand : lit(sand, 0.86))) }
      const n = step * 1.6; for (let i = 0; i < 9; i++) { const u = i * 9 + 10, h = (front ? 7 : 10) + 3 * Math.sin(i * 2.1 + n) - Math.abs(i - 4) * (front ? 0.9 : 1.2); q.ellipse(u, foot - 1, 8, h, (a, b) => (b < foot - h + 2 ? lit(sand, 1.3) : a > u + 2 ? lit(sand, 0.8) : sand)) } }
    const feelers = (q: Pixels, x: number, y: number, rx: number, ry: number, from: number, to: number, n: number) => { for (let i = 0; i < n; i++) { const a = from + ((to - from) * i) / (n - 1), long = [6, 9, 5, 10, 7][i % 5], k = a + 0.25 * Math.sin(i * 2 + step * 1.57), b: Pt = [x + Math.cos(a) * rx, y - Math.sin(a) * ry], t: Pt = [b[0] + Math.cos(k) * long, b[1] - Math.sin(k) * long]; bar(q, b, t, 2.4, i % 2 ? teal : lit(teal, 0.78)); q.ellipse(t[0], t[1], 2, 2, lit(teal, 1.3)) } }
    before(p, q => mound(q, false), 0.6)
    at.forEach(([x, y, r], i) => {
      before(p, q => { const k = side ? -1 : -e; if (i > 0) for (const m of side || back ? [k] : [k, -k]) q.poly([[x + m * (r - 2), y - 3], [x + m * (r + 4), y + 1], [x + m * (r - 2), y + 3]], hex('#5f4526')) })
      before(p, q => { q.ellipse(x, y, r, 9, skin(x, y, r, mix(hide, moss, i % 3 === 1 ? 0.6 : 0.1))); for (const u of [-0.4, 0.1, 0.5]) q.line(x + u * r, y + 4, x + u * r + 2, y + 6, lit(hide, 0.6)) })
    })
    const [hx, hy] = at[6]
    if (side) {
      // The head turned to the right: the rim of the mouth edge-on, with the teeth standing out of it.
      const mx = hx + 15, my = hy - 2; before(p, q => feelers(q, hx + 6, my, 11, 15, 0.9, 2.5, 6))
      before(p, q => q.poly([[hx - 13, hy + 4], [hx - 9, hy - 9], [hx, hy - 15], [mx + 1, my - 16], [mx + 4, my], [mx + 1, my + 16], [hx, hy + 13], [hx - 8, hy + 11]], skin(hx + 4, hy + 2, 20, hide))); p.line(hx + 4, hy - 13, hx + 7, hy, lit(hide, 0.65)); p.line(hx + 7, hy, hx + 4, hy + 12, lit(hide, 0.65))
      before(p, q => { q.ellipse(mx + 1, my, 7, 16, lip); q.ellipse(mx + 2.5, my, 5, 13.5, hex('#2a1220')) })
      for (let i = 0; i < 9; i++) { const a = (i / 8 - 0.5) * 2.7, u = mx + 2 + Math.cos(a) * 4.5, v = my + Math.sin(a) * 13; p.poly([[u - 1, v - 2], [u - 1, v + 2], [u + 6, v - Math.sin(a) * 4]], i % 2 ? WHITE : hex('#e9dfc4')) }
      for (const k of [-7, -2, 3, 8]) p.rect(mx - 1, my + k, 3, 2, hex('#cbbf9e'))
      before(p, q => feelers(q, mx - 1, my, 3, 14, 1.3, 2.1, 2))
    } else if (back) {
      before(p, q => feelers(q, hx, hy - 6, 14, 15, 0.1, 3.04, 11)); before(p, q => { orb(q, hx, hy - 6, 17, 17, hide); q.line(hx - 9, hy - 10, hx - 5, hy - 2, lit(hide, 0.7)); q.line(hx + 4, hy - 13, hx + 4, hy - 5, lit(hide, 0.6)) }); before(p, q => feelers(q, hx, hy - 9, 11, 9, 0.6, 2.5, 4))
    } else {
      const my = hy - 6; before(p, q => feelers(q, hx, my, 15, 15, -0.1, 3.24, 12)); before(p, q => orb(q, hx, my, 18, 17.5, hide))
      p.ellipse(hx, my, 15, 15, lip); p.ellipse(hx, my, 13.4, 13.4, hex('#4a1a34')); p.ellipse(hx, my, 7, 7, hex('#1c0c18'))
      const ring = (n: number, r: number, long: number, c: RGB, turn: number) => { for (let i = 0; i < n; i++) { const a = (i / n) * Math.PI * 2 + turn, u = Math.cos(a), v = Math.sin(a); p.poly([[hx + u * r - v * 1.9, my + v * r + u * 1.9], [hx + u * r + v * 1.9, my + v * r - u * 1.9], [hx + u * (r - long), my + v * (r - long)]], c) } }
      ring(12, 9, 4, hex('#b9a98c'), 0.26 + step * 0.13); ring(16, 13.6, 5, hex('#fbf4de'), 0)
    }
    before(p, q => mound(q, true), 0.6)
  }, spark(p, _view, step) {
    for (let i = 0; i < 9; i++) { const k = (step + i) % 4; p.rect(8 + ((i * 29) % 74), 88 - k * 6 - (i % 3) * 4, 2 - (k >> 1), 1, hex('#f6e7b4')) }
  } },
} satisfies Record<string, Beast>
