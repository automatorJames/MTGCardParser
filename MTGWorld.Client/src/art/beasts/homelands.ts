import { hex, type Fill, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, man, orb, sink, slab, WHITE } from './tools.ts'

/** Shaggy fur on something round: tufts hanging all over it, and ragged at the edge. */
function shag(p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB, dark: RGB, sway: number) {
  p.ellipse(cx, cy, rx, ry, ball(f, cx, cy, rx, ry))
  for (let i = 0; i < rx * 2.6; i++) {
    const u = (((i * 37) % 100) / 50 - 1) * 0.9, v = (((i * 61) % 100) / 50 - 1) * 0.85
    if (u * u + v * v > 0.85) continue
    const x = cx + u * rx, y = cy + v * ry; p.line(x, y, x - 1 + sway, y + 3, i % 3 ? lit(f, 1.5) : dark)
  }
  for (let i = 0; i <= rx; i++) { const a = 0.15 + (i / rx) * 2.85, x = cx + Math.cos(a) * rx * 0.92, y = cy + Math.sin(a) * ry * 0.86; p.line(x, y, x + sway, y + 2 + (i % 3), i % 2 ? dark : f, 2) }
}

const SHELL = hex('#3f9a80'), PALE = hex('#b5e6c4'), DEEP = hex('#1f5f5c')
/** A scalloped fan of shell, ribs out from its foot, up (-1) or down (1). */
function fan(p: Pixels, x: number, y: number, r: number, up: number, f = SHELL) {
  const ink: Fill = (u, v) => {
    const a = Math.atan2((v + 0.5 - y) * up, u + 0.5 - x), d = Math.hypot(u + 0.5 - x, v + 0.5 - y)
    if ((v + 0.5 - y) * up < -1) return null
    if (d > r - 1.3) return PALE
    return Math.floor((a / Math.PI) * 9 + 20) % 2 ? f : d > r - 3.2 ? lit(f, 1.3) : lit(f, 0.7)
  }
  p.ellipse(x, y, r, r, ink)
}
const lightning = (p: Pixels, pts: [number, number][], f: RGB) => { for (let i = 1; i < pts.length; i++) p.line(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1], f) }

export const HOMELANDS = {
  /** A cream-colored shaggy beast as big as a cart, bridled in red, with a trunk, bedrolls and a pennant on its back and a trader up behind its ears. */
  tradeCaravan: { w: 64, h: 56, body: 38, paint(p, view, step) {
    const foot = 54, coat = hex('#ecd9b0'), tan = hex('#c79a68'), peach = hex('#eeb18c'), red = hex('#c43a34'), blue = hex('#3f6fae'), trunk = hex('#8a4f2c'), lilac = hex('#8d6cc4'), s = legs(step), dip = sink(step), side = view === 'side', back = view === 'back'
    const cx = side ? 27 : 32, y = foot - 16 + dip
    const legsOf = (list: [number, number, RGB][], w: number) => { for (const [x, d, c] of list) { const up = d > 0 ? 2 : 0; p.rect(x + (side ? d * 2 : 0), y + 4, w, foot - y - 4 - up, c); p.rect(x + (side ? d * 2 : 0), foot - 1 - up, w + (side ? 1 : 0), 2, hex('#6a4a3a')) } }
    const pennant = (x: number, top: number, d: number) => { p.line(x, top, x, y - 8, hex('#4a3428')); const w = [0, 1, 0, -1][step]; p.poly([[x + d, top], [x + d * 8, top + 1 + w], [x + d * 13, top + 3 - w], [x + d * 8, top + 5 + w], [x + d, top + 7]], lilac); p.line(x + d * 2, top + 3, x + d * 8, top + 3 + w, lit(lilac, 1.5)); p.rect(x, top - 1, 1, 1, GOLD) }
    const chest = (x: number, top: number, w: number, h: number) => {
      p.rect(x, top, w, h, slab(trunk, x, w)); for (let i = 3; i < h; i += 3) p.rect(x, top + i, w, 1, lit(trunk, 0.7))
      for (const u of [x + 2, x + w - 4]) p.rect(u, top, 2, h, hex('#3a2a2c')); p.rect(x, top, w, 1, GOLD); p.rect(x, top + h - 1, w, 1, GOLD); if (!back) { p.rect(x + w / 2 - 2, top + 3, 4, 4, GOLD); p.rect(x + w / 2 - 1, top + 4, 2, 2, INK) }
      for (let i = 0; i < w - 1; i += 5) { orb(p, x + 2.5 + i, top - 2, 2.9, 2.6, i % 2 ? blue : hex('#c9588c')); p.set(x + 2 + i, top - 2, WHITE) }
    }
    const rider = (x: number, seat: number) => {
      const skin = hex('#d09468'), black = hex('#2c2028')
      p.rect(x - 4, seat - 7, 8, 7, slab(red, x - 4, 8)); p.rect(x - 4, seat - 1, 8, 1, GOLD)
      if (side) { p.line(x, seat, x + 3, seat + 4, blue, 3); p.rect(x + 3, seat + 5, 4, 2, black); p.line(x + 1, seat - 5, x + 6, seat - 2, skin, 2) }
      else if (!back) { p.rect(x - 6, seat, 3, 5, blue); p.rect(x + 3, seat, 3, 5, lit(blue, 0.8)); p.rect(x - 6, seat - 5, 2, 5, skin); p.rect(x + 4, seat - 5, 2, 5, lit(skin, 0.8)) }
      p.rect(x - 3, seat - 14, 7, 7, skin); p.rect(x - 4, seat - 15, 8, 3, black); p.rect(x - 5 + (side ? 0 : 0), seat - 14, back ? 10 : side ? 4 : 2, 9 + (s > 0 ? 1 : 0), black); if (!side && !back) p.rect(x + 3, seat - 14, 2, 9 + (s < 0 ? 1 : 0), black)
      if (!back) { if (side) p.rect(x + 2, seat - 11, 1, 2, INK); else { p.rect(x - 2, seat - 11, 1, 2, INK); p.rect(x + 1, seat - 11, 1, 2, INK) } p.rect(x - 4, seat - 13, 8, 1, GOLD) }
    }
    const rug = (x: number, top: number, w: number, h: number) => { p.rect(x, top, w, h, slab(blue, x, w)); for (let i = 1; i < w - 1; i += 4) { p.rect(x + i, top + 2, 2, 2, hex('#e9c5da')); p.set(x + i + 1, top + 5, GOLD) } p.rect(x, top + h - 3, w, 1, hex('#f0d9a0')); for (let i = 0; i < w; i += 2) p.rect(x + i, top + h - 2, 2, 3 + ((i / 2 + step) % 2), i % 4 ? red : hex('#e8764a')) }
    if (side) {
      legsOf([[cx - 9, -s, tan], [cx + 13, s, tan]], 6)
      pennant(cx - 13, 3, -1)
      shag(p, cx, y, 20, 11.5, coat, tan, s * 0.6)
      legsOf([[cx - 15, s, coat], [cx + 7, -s, coat]], 7)
      for (let i = 0; i < 9; i++) p.line(cx - 14 + i * 3.4, y + 9, cx - 15 + i * 3.4 + s, y + 12 + (i % 3), i % 2 ? tan : coat, 2)
      p.line(cx - 19, y - 3, cx - 23 - s, y + 3, tan, 3)
      rug(cx - 14, y - 11, 21, 13); chest(cx - 14, y - 25, 18, 14)
      p.line(cx - 12, y - 11, cx - 5, y + 9, hex('#3a2a2c')); p.line(cx + 4, y - 24, cx + 16, y - 3, hex('#3a2a2c'))
      // The mane stands on end behind the head.
      const hx = cx + 20, hy = y - 4 + dip
      for (let i = 0; i < 7; i++) p.line(cx + 12 + i, hy - 5 + i * 0.3, cx + 7 + i * 1.6, hy - 11 - (i % 2) * 2, i % 2 ? WHITE : coat, 2)
      rider(cx + 11, y - 10)
      shag(p, hx, hy, 9.5, 8.6, coat, tan, 0); p.ellipse(hx + 8, hy + 3, 6, 5.4, ball(peach, hx + 8, hy + 3, 6, 5.4)); p.rect(hx + 12, hy, 2, 2, hex('#7a4238')); p.line(hx + 8, hy + 6, hx + 13, hy + 5, hex('#8a5040'))
      for (let i = 0; i < 9; i++) p.rect(hx + 3 - (i > 5 ? 1 : 0), hy - 5 + i * 1.4, 2, 2, i % 3 === 1 ? GOLD : red); p.line(hx + 2, hy + 3, hx - 7, hy + 1, red); p.line(hx + 2, hy + 4, hx - 7, hy + 2, lit(red, 0.7))
      p.rect(hx - 2, hy - 3, 2, 3, INK); p.set(hx - 2, hy - 3, WHITE); orb(p, hx - 6, hy - 6, 2.6, 3, tan); p.line(cx + 17, y - 12, hx + 3, hy - 6, hex('#3a2a2c'))
      return
    }
    legsOf([[cx - 12, s, coat], [cx + 5, -s, tan]], 7)
    if (back) {
      shag(p, cx, y, 15.5, 12, coat, tan, s * 0.6); rider(cx, y - 11); rug(cx - 13, y - 11, 26, 10); pennant(cx + 15, 3, -1); chest(cx - 11, y - 25, 22, 14)
      p.line(cx, y + 1, cx + s * 2, y + 8, tan, 3); p.line(cx + s * 2, y + 7, cx + s * 2, y + 10, WHITE, 3)
      p.line(cx - 10, y - 12, cx - 13, y + 2, hex('#3a2a2c')); p.line(cx + 9, y - 12, cx + 12, y + 2, hex('#3a2a2c'))
      return
    }
    pennant(cx - 15, 3, 1); chest(cx - 12, y - 25, 24, 14); shag(p, cx, y, 15.5, 12, coat, tan, s * 0.6); rug(cx - 15, y - 9, 6, 12); rug(cx + 9, y - 9, 6, 12)
    for (let i = 0; i < 9; i++) p.line(cx - 8 + i * 2, y - 7, cx - 10 + i * 2.5, y - 10 - (i % 2), i % 2 ? tan : coat, 2)
    rider(cx, y - 9)
    const hy = y + dip
    orb(p, cx - 9, hy - 6, 3, 3, tan); orb(p, cx + 9, hy - 6, 3, 3, lit(tan, 0.85))
    shag(p, cx, hy, 10.5, 9, coat, tan, 0); p.ellipse(cx, hy + 5, 6.5, 5.4, ball(peach, cx, hy + 5, 6.5, 5.4)); p.rect(cx - 3, hy + 3, 2, 2, hex('#7a4238')); p.rect(cx + 1, hy + 3, 2, 2, hex('#7a4238')); p.rect(cx - 2, hy + 7, 4, 1, hex('#8a5040'))
    for (let i = 0; i < 8; i++) p.rect(cx - 8 + i * 2, hy - (i > 1 && i < 6 ? 1 : 0), 2, 2, i % 3 === 1 ? GOLD : red)
    for (const u of [-7, 5]) { p.rect(cx + u, hy - 5, 2, 3, INK); p.set(cx + u, hy - 5, WHITE) }
  } },

  /** Two frilled green shells on a ribbed brown foot, coral on top and a red fish for company; somebody looks out from beside the pearl. */
  giantOyster: { w: 52, h: 50, body: 31, spark(p, view, step) {
    if (view === 'back' || step === 3) return
    const x = view === 'side' ? 34 : 26; p.set(x, 28, WHITE); if (step === 1) for (const [u, v] of [[4, 0], [4, 2], [3, 1], [5, 1]]) p.set(x + u, 24 + v, WHITE)
  }, paint(p, view, step) {
    const cx = 26, foot = 48, side = view === 'side', back = view === 'back', gap = (back ? [2, 4, 2, 1] : [6, 9, 6, 1])[step], my = 30, brown = hex('#a87a52'), coral = hex('#b8543c'), dark = hex('#152a34')
    // The foot it goes on, drawn in and let out again.
    const reach = [0, 2, 0, -2][step] * (side ? 1.5 : 0.6)
    for (let i = 0; i < 6; i++) { const t = i / 5; p.ellipse(cx + reach * t, foot - 9 + i * 1.8, 4 + t * t * 5, 2.2, i % 2 ? brown : lit(brown, 0.72)) } p.rect(cx + reach - 8, foot, 16, 1, lit(brown, 0.6))
    const twig = (x: number, y: number, d: number) => { p.line(x, y, x + d * 4, y - 9, coral, 2); p.line(x + d * 2, y - 5, x + d * 8, y - 8, coral); p.line(x + d * 4, y - 8, x + d * 2, y - 13, coral); p.line(x + d * 4, y - 8, x + d * 9, y - 13, lit(coral, 1.2)); p.line(x + d * 7, y - 7, x + d * 11, y - 9, lit(coral, 1.2)) }
    const lift = my - gap
    twig(side ? cx - 7 : back ? cx + 9 : cx - 9, side ? my - 9 : lift - 7, side ? -1 : back ? 1 : -1)
    if (side) {
      const hinge = cx - 14, rim = (y0: number, up: number): Fill => (x, y) => { const d = Math.hypot(x - hinge, y - y0); if ((y - y0) * up < ((x - hinge) / 28) * (up < 0 ? gap + 1 : 2)) return null; const e = Math.hypot((x + 0.5 - cx) / 17, (y + 0.5 - y0) / 11); return e > 0.86 ? PALE : Math.floor(Math.atan2(y - y0, x - hinge) * 7 + 30) % 2 ? SHELL : d > 20 ? lit(SHELL, 1.3) : DEEP }
      p.poly([[hinge + 2, my], [cx + 13, my - gap - 1], [cx + 14, my + 3], [hinge + 4, my + 3]], dark)
      if (gap > 2) { p.ellipse(cx + 9, my, 3.2, 3, ball(hex('#f3eee6'), cx + 9, my, 3.2, 3)); p.rect(cx, my - 4, 4, 5, WHITE); p.rect(cx + 2, my - 3, 2, 3, INK) }
      p.ellipse(cx, my, 17, 11, rim(my, 1)); p.ellipse(cx, my, 17, 11.5, rim(my, -1))
      for (const [x, y] of [[cx + 15, my + 3], [cx + 10, my + 8], [cx + 3, my + 10]]) p.ellipse(x, y, 2.6, 2.2, PALE)
      for (const [x, y] of [[cx + 15, my - gap - 1], [cx + 11, my - 8], [cx + 3, my - 11], [cx - 6, my - 10]]) p.ellipse(x, y, 2.6, 2.2, PALE)
      orb(p, hinge + 1, my, 3, 3.6, brown)
    } else {
      p.ellipse(cx, my - gap / 2 + 1, 17, 5 + gap / 2, dark)
      for (const u of [-14, 14, -5, 5]) fan(p, cx + u, my + 1, Math.abs(u) > 9 ? 7 : 9, 1, u > 0 ? lit(SHELL, 0.86) : SHELL)
      if (!back && gap > 2) {
        for (const u of [-10, 6]) { p.rect(cx + u, my - 4, 4, 5, WHITE); p.rect(cx + u + (u < 0 ? 2 : 0), my - 3, 2, 3, INK) }
        p.ellipse(cx, my, 3.4, 3.2, ball(hex('#f3eee6'), cx, my, 3.4, 3.2))
      }
      for (const u of [-14, 14, 0]) fan(p, cx + u, lift + 1, u ? 8 : 11, -1, u > 0 ? lit(SHELL, 0.86) : SHELL)
      if (back) { p.rect(cx - 9, my - gap / 2 - 1, 18, 4, slab(brown, cx - 9, 18)); for (let i = 0; i < 6; i++) p.rect(cx - 8 + i * 3, my - gap / 2 - 1, 1, 4, lit(brown, 0.65)) }
    }
    // The fish goes round and round it.
    const d = side || !back ? 1 : -1, fx = cx + d * (side ? 10 : 15) + [0, 2, 3, 1][step], fy = 9 + [0, 1, 2, 1][step], red = hex('#e2474a')
    p.ellipse(fx, fy, 4, 2.4, (_, y) => (y % 2 ? red : hex('#ffb0a0'))); p.poly([[fx - d * 3, fy], [fx - d * 6, fy - 3 + (step % 2)], [fx - d * 6, fy + 2 + (step % 2)]], red); p.rect(fx - 1, fy - 3, 3, 1, red); p.set(fx + d * 2, fy - 1, INK)
  } },

  /** Bald and white but for one long black lock, in robes that stream away to nothing, with a bronze horn across the chest and the moon held up in his claws. */
  baronSengir: { w: 52, h: 54, body: 33, flies: true, spark(p, view, step) {
    const x = view === 'side' ? 41 : view === 'back' ? 41 : 11, y = 9 + sink(step), f = hex('#fff6c8')
    p.set(x - 2, y - 2, WHITE); p.set(x - 1, y - 3, WHITE); p.set(x - 2, y - 3, WHITE)
    for (const [u, v] of step % 2 ? [[-7, 0], [7, 0], [0, -7]] : [[-6, -4], [6, -4], [6, 4]]) p.set(x + u, y + v, f)
  }, paint(p, view, step) {
    const cx = 26, side = view === 'side', back = view === 'back', skin = hex('#dcd8e6'), robe = hex('#6a3a3c'), dim = lit(robe, 0.66), teal = hex('#3b6a62'), bronze = hex('#c2935a'), black = hex('#221a26'), dip = sink(step), top = 22 + dip, w = [0, 1.6, 0, -1.6][step], d = back ? 1 : -1
    const lash = (pts: [number, number][], f: RGB, wide: number) => { for (let i = 1; i < pts.length; i++) p.line(pts[i - 1][0], pts[i - 1][1], pts[i][0], pts[i][1], f, i > pts.length / 2 ? Math.max(1, wide - 1) : wide) }
    const braid = () => { const o = side || back ? -1 : 1, hx = cx + (side ? 2 : 0); if (back) lash([[cx - 1, 9 + dip], [cx - 2, 16], [cx + w, 23], [cx - 2 + w, 30], [cx + 1 - w, 36], [cx + 3 - w, 39]], black, 2); else lash([[hx, 8 + dip], [hx + o * 6, 11 + dip], [hx + o * 9, 18], [hx + o * (13 + w), 21], [hx + o * 15, 26 + w], [hx + o * 12, 29 + w], [hx + o * 15, 32 + w]], black, 2) }
    if (!back) braid()
    // The robe has no feet in it, only streamers.
    const tip = side ? -15 : back ? 6 : -6, l = cx - (side ? 5 : 7), r = cx + (side ? 5 : 7), waist = top + 13
    p.poly([[l + 1, waist], [r - 1, waist], [r + 3 + w, top + 21], [cx + 7 + tip * 0.3 + w, 45], [cx + 4 + tip + w * 2, 51]], dim)
    p.poly([[l, waist - 1], [r - 1, waist - 1], [r - 2 + w, top + 21], [cx + 1 + tip * 0.6, 46], [cx + tip - 4 - w * 2, 52], [cx + tip * 0.9 - 4, 43], [l - 3 - w, top + 21]], slab(robe, l - 6, 20))
    for (const u of [1, 5, 9]) p.line(l + u, waist, cx + tip * 0.8 - 4 + u * 0.7 + w, 47, u === 5 ? lit(robe, 1.25) : dim)
    const arm = (sx: number, ex: number, ey: number, hx: number, hy: number, f: RGB) => { p.line(sx, top + 2, ex, ey, f, 5); p.poly([[sx, top + 3], [ex + 4, ey - 1], [ex + 1, ey + 6 + w * 0.5]], lit(f, 0.75)); p.line(ex + 1, ey, hx, hy, bronze, 3); p.line(ex + 1, ey + 1, hx, hy + 2, lit(bronze, 0.7), 1) }
    // The hand on its way down, claws out.
    const far = side ? l - 3 : back ? l - 6 : r + 3
    arm(side ? cx - 3 : back ? l - 1 : r - 3, side ? cx - 6 : far + (back ? 2 : -1), top + 8, side ? cx - 8 : far + (back ? -1 : 2), top + 14 + w * 0.5, dim)
    const cx2 = side ? cx - 9 : far + (back ? -2 : 2); p.rect(cx2, top + 15, 4, 2, skin); for (const u of [0, 2]) p.rect(cx2 + u, top + 17, 1, 2, black)
    p.poly([[l, top], [r, top], [r - 1, waist + 1], [l + 1, waist + 1]], slab(robe, l, r - l)); p.rect(l + 1, waist - 1, r - l - 2, 2, teal)
    p.poly([[l - 2, top - 1], [cx, top - 3], [r + 2, top - 1], [r, top + 4], [cx, top + (back ? 6 : 2)], [l, top + 4]], (x, y) => ((x + y * 2) % 4 < 2 ? teal : lit(teal, 0.72)))
    if (!back) {
      const gx = side ? cx + 1 : cx; p.poly([[gx - 6, top - 2], [gx - 3, top + 2], [gx + 5, top + 3], [gx + 4, top + 9], [gx - 1, top + 12], [gx - 5, top + 9]], ball(bronze, gx, top + 6, 6, 7))
      p.ellipse(gx + 1, top + 7, 2.6, 2.6, hex('#5a2450')); p.set(gx, top + 6, hex('#d9a0d0')); for (const u of [-1, 1, 3]) p.set(gx + u, top + 3, hex('#5a2450'))
    }
    // The moon, or something as round.
    const ox = side ? cx + 15 : cx + d * 15, oy = 9 + dip, sx = side ? cx : d < 0 ? l - 1 : r - 3
    arm(sx, side ? cx + 9 : d < 0 ? cx - 15 : cx + 11, top + 4, side ? cx + 13 : ox - 1, oy + 7, lit(robe, 1.1))
    p.rect(ox - 2, oy + 4, 4, 4, skin); orb(p, ox, oy, 5, 5, hex('#f6d97a'))
    for (const u of [-3, 0, 3]) { p.line(ox + u * 0.6, oy + 5, ox + u, oy + 2, skin); p.rect(ox + u - (u < 0 ? 0 : 0), oy, 1, 2, black) }
    const hx = cx + (side ? 1 : 0), hy = 14 + dip
    p.rect(hx - 2, hy + 5, 4, 4, lit(skin, 0.75))
    if (side) p.line(hx - 1, hy + 1, hx - 6, hy - 3, skin, 2); else { p.line(hx - 4, hy + 1, hx - 7, hy - 3, skin, 2); p.line(hx + 3, hy + 1, hx + 6, hy - 3, lit(skin, 0.8), 2) }
    p.ellipse(hx, hy, 4.6, 6.4, ball(skin, hx, hy, 4.6, 6.4)); p.rect(hx - 1, hy - 7, 3, 3, black)
    if (back) { braid(); return }
    if (side) { p.rect(hx + 4, hy, 2, 2, skin); p.rect(hx + 2, hy - 1, 2, 1, INK); p.rect(hx + 2, hy, 1, 1, hex('#c22030')); p.rect(hx + 2, hy + 3, 3, 1, hex('#8a4a62')); p.rect(hx + 3, hy + 5, 1, 2, black); p.set(hx - 1, hy + 1, lit(skin, 0.6)) }
    else { p.rect(hx - 3, hy - 1, 2, 1, INK); p.rect(hx + 1, hy - 1, 2, 1, INK); p.set(hx - 2, hy, hex('#c22030')); p.set(hx + 1, hy, hex('#c22030')); p.rect(hx - 1, hy + 1, 1, 2, lit(skin, 0.7)); p.rect(hx - 1, hy + 3, 3, 1, hex('#8a4a62')); p.rect(hx, hy + 5, 1, 2, black) }
  } },

  /** A long bony goat's face with tears drawn under the eyes, tall horns through a red hood, and violet lightning run up from one hand. */
  anabaShaman: { w: 54, h: 50, body: 33, spark(p, view, step) {
    const d = view === 'front' ? -1 : 1, x = (view === 'side' ? 26 : 27) + d * (view === 'side' ? 18 : 16), y = 17 - (step === 1 ? 1 : 0), a = hex('#f4e6ff'), b = hex('#b48cf0')
    const bolts: [number, number][][] = [
      [[0, -2], [2, -6], [-1, -9], [2, -14]], [[1, -2], [5, -4], [4, -8], [7, -11]], [[0, -2], [-3, -5], [0, -8], [-3, -13]], [[1, -2], [4, -6], [2, -9], [6, -14]],
    ]
    const at = (i: number) => bolts[i % 4].map(([u, v]) => [x + u * d, y + v] as [number, number])
    lightning(p, at(step + 1).map(([u, v]) => [u + d, v]), b); lightning(p, at(step), a); lightning(p, [[x, y + 1], [x + d * 4, y + 3 + (step % 2)], [x + d * 6, y + 1], [x + d * 7, y + 6]], b); p.set(x + d * 2, y - 1, WHITE)
  }, paint(p, view, step) {
    const side = view === 'side', cx = side ? 25 : 26, foot = 48, back = view === 'back', red = hex('#cf3326'), dim = lit(red, 0.68), bone = hex('#e6dcc0'), grey = hex('#a99f88'), horn = hex('#d9b4a0'), s = legs(step), dip = sink(step), top = 26 + dip
    // Hooves under the hem.
    for (const [x, u] of side ? [[cx - 3 - s * 4, s], [cx + 1 + s * 4, -s]] : [[cx - 6, s], [cx + 2, -s]]) p.rect(x, foot - 3 - (u > 0 ? 1 : 0), 4, 4, hex('#4a3a34'))
    const w = side ? 6 : 8, hem = side ? 9 : 11
    p.poly([[cx - w, top], [cx + w, top], [cx + hem + s, foot - 2], [cx - hem + s, foot - 2]], slab(red, cx - hem, hem * 2))
    for (const u of [-6, -1, 5]) p.line(cx + u * 0.6, top + 8, cx + u + s * 2, foot - 3, dim); p.rect(cx - hem + 1 + s, foot - 3, hem * 2 - 2, 1, hex('#8a1f28'))
    if (!back) { p.rect(cx - w + 1, top + 11, w * 2 - 2, 2, hex('#5a2c52')); p.rect(cx + (side ? 2 : -1), top + 11, 3, 3, GOLD) }
    // One arm hangs in its sleeve, the other holds the storm up.
    if (!side) { const x = back ? cx - w - 2 : cx + w - 2; p.poly([[x, top + 1], [x + 4, top + 1], [x + 5 + (back ? -2 : 0), top + 12 - s], [x - 1, top + 12 - s]], dim); p.rect(x + 1, top + 12 - s, 3, 2, grey) }
    const d = view === 'front' ? -1 : 1, hx0 = cx + 1 + d * (side ? 18 : 16), hy0 = 17 - (step === 1 ? 1 : 0), sx = side ? cx + 1 : cx + d * (w - 2)
    p.poly([[sx, top], [hx0 + d * 2, hy0 + 9], [hx0 + d * 2, hy0 + 14], [sx, top + 7]], lit(red, 0.9)); p.poly([[hx0 - 4, hy0 + 14], [hx0 + 3, hy0 + 13], [hx0 + 2, hy0 + 4], [hx0 - 2, hy0 + 4]], slab(red, hx0 - 4, 7)); p.rect(hx0 - 2, hy0 + 4, 5, 1, hex('#8a1f28'))
    const hand = hex('#b79ad8'); p.rect(hx0 - 2, hy0 + 1, 4, 3, hand); for (const u of [-2, 0, 2]) p.rect(hx0 + u, hy0 - 2 + (u === 2 ? 2 : 0), 1, 3, hand)
    const hx = cx + (side ? -1 : 0), hy = 19 + dip
    const other = hex('#6f7a60')
    const spike = (x: number, f: RGB, bend: [number, number][]) => { bend.forEach(([u, v], i) => { const n = 5 - i * 0.7; p.rect(x + u - n / 2, hy - 4 - v, n, 3, i % 3 === 2 ? lit(f, 0.66) : i > 3 ? lit(f, 1.3) : f) }) }
    if (side) { spike(hx + 1, other, [[0, 0], [0, 3], [-1, 5], [-2, 7], [-4, 9], [-6, 11], [-7, 13]]); spike(hx - 3, horn, [[0, 0], [-2, 2], [-4, 4], [-6, 6], [-9, 8], [-11, 9], [-13, 10]]) }
    else for (const u of [-1, 1]) spike(hx + u * 4, (u < 0) !== back ? horn : other, [[0, 0], [u * 2, 2], [u * 4, 4], [u * 5, 7], [u * 5, 9], [u * 4, 11], [u * 3, 13]])
    // The hood, and a cape of it over the shoulders.
    p.poly([[hx - 6, hy + 2], [hx + 6, hy + 2], [cx + w + 2, top + 4], [cx, top + 7], [cx - w - 2, top + 4]], lit(red, 0.86))
    orb(p, hx, hy, 7.6, 7.8, red)
    if (back) { p.poly([[hx - 3, hy - 4], [hx + 3, hy - 4], [hx + 1, hy + 9], [hx - 1, hy + 9]], dim); for (const u of [-8, 7]) p.line(hx + u, hy, hx + u + Math.sign(u), hy + 7, grey, 2); return }
    const eye = hex('#e59a2c'), mark = hex('#7a5a78')
    if (side) {
      p.poly([[hx + 1, hy - 6], [hx + 6, hy - 6], [hx + 15, hy + 3], [hx + 15, hy + 7], [hx + 10, hy + 8], [hx + 2, hy + 6]], (x, y) => (y > hy + 4 || x < hx + 3 ? grey : bone)); p.rect(hx + 13, hy + 3, 2, 1, INK); p.line(hx + 10, hy + 6, hx + 14, hy + 6, hex('#6a5a50'))
      p.rect(hx + 5, hy - 2, 3, 2, eye); p.rect(hx + 6, hy - 2, 1, 2, INK); p.rect(hx + 5, hy - 3, 3, 1, grey); p.line(hx + 6, hy + 1, hx + 7, hy + 4, mark); p.line(hx + 9, hy - 1, hx + 11, hy + 1, mark)
      p.poly([[hx, hy - 3], [hx + 3, hy - 2], [hx + 3, hy + 9 + dip], [hx, hy + 6]], bone); p.line(hx + 1, hy - 1, hx + 1, hy + 6, hex('#c9a894'))
    } else {
      p.poly([[hx - 5, hy - 5], [hx + 5, hy - 5], [hx + 4, hy + 3], [hx + 3, hy + 10], [hx - 3, hy + 10], [hx - 4, hy + 3]], slab(bone, hx - 5, 10)); p.rect(hx - 3, hy + 8, 1, 1, INK); p.rect(hx + 2, hy + 8, 1, 1, INK); p.rect(hx - 2, hy + 10, 4, 1, grey)
      for (const u of [-5, 3]) { p.rect(hx + u, hy - 1, 2, 2, eye); p.rect(hx + u + (u < 0 ? 1 : 0), hy - 1, 1, 2, INK) } p.rect(hx - 4, hy + 2, 1, 4, mark); p.rect(hx + 3, hy + 2, 1, 4, mark); p.rect(hx - 1, hy - 4, 2, 4, mark); p.rect(hx - 2, hy - 3, 4, 1, mark)
      for (const u of [-1, 1]) p.poly([[hx + u * 5, hy - 2], [hx + u * 8, hy], [hx + u * 10, hy + 7 + (s === u ? 1 : 0)], [hx + u * 7, hy + 9 + (s === u ? 1 : 0)]], u < 0 ? bone : grey)
    }
  } },

  /** A calm lady in white ruffles and blue beads, auburn hair to the waist, under a willow bough she carries as others carry a parasol. */
  autumnWillow: { w: 48, h: 50, body: 30, paint(p, view, step) {
    const cx = 23, foot = 48, side = view === 'side', back = view === 'back', skin = hex('#f0c5a4'), auburn = hex('#a4552e'), white = hex('#f3eff5'), shade = hex('#c9c0dc'), leaf = hex('#8fbf52'), pale = hex('#c4dc7c'), moss = hex('#5d8f42'), bark = hex('#7a5638'), bead = hex('#3f4fb8'), t = legs(step), dip = sink(step)
    const d = back ? -1 : 1, gx = side ? cx + 11 : cx + d * 13
    // The strands hang from the bough and swing behind each step.
    const strand = (x: number, y: number, long: number, i: number) => { for (let k = 0; k < long; k++) { const u = x + Math.sin(k * 0.22 + step * 1.57 + i) * (k / long) * 1.8; p.rect(u, y + k, 1 + (k % 3 ? 0 : 1), 1, (k + i) % 3 === 0 ? pale : i % 2 ? leaf : moss) } }
    const a: [number, number][] = [[gx, 13], [gx - d * 3, 7], [gx - d * 9, 4], [gx - d * 17, 4], [gx - d * 24, 7]]
    const bough = (behind: boolean) => {
      if (behind) { for (let i = 0; i < 9; i++) { const k = i / 8, u = gx + d * 5 - d * k * 31, v = 4 + Math.abs(k - 0.42) ** 2 * 16; strand(u, v + 2, (k < 0.2 || k > 0.8 ? 20 : 6) + ((i * 5) % 7), i) } return }
      p.line(gx, 14, gx - d, foot - 1, bark, 2); for (let i = 1; i < a.length; i++) p.line(a[i - 1][0], a[i - 1][1], a[i][0], a[i][1], i % 2 ? bark : lit(bark, 1.2), i < 3 ? 2 : 1); p.line(gx, 12, gx + d * 4, 7, bark, 2)
      for (let i = 0; i < 13; i++) { const k = i / 12, u = gx + d * 6 - d * k * 32, v = 3 + Math.abs(k - 0.42) ** 2 * 16; p.ellipse(u, v + 1, 2.8, 2.2, i % 3 ? leaf : moss); p.set(u, v, pale) }
      for (const i of [0, 1, 11, 12]) { const k = i / 12; strand(gx + d * 6 - d * k * 32, 5 + Math.abs(k - 0.42) ** 2 * 16, 14 + (i % 3) * 4, i + 3) }
    }
    bough(true)
    const m = man(p, { cx, foot, view, step, skin, body: white, legs: white, trim: shade, robe: white, bw: 10, torso: 8, leg: 13, bare: 'both', eye: hex('#3a4a6a') }), { hx, hy, top, hip } = m
    // Flounces, one over another, that swing by turns.
    p.poly([[cx - 5, hip - 1], [cx + 5, hip - 1], [cx + (side ? 8 : 10) + t, foot], [cx - (side ? 8 : 10) + t, foot]], slab(white, cx - 9, 19))
    for (const [y, w, o] of [[hip + 4, 6, t], [hip + 8, 8, -t], [foot - 1, 10, t]]) { const n = side ? w - 1 : w; for (let x = -n; x < n; x += 2) { p.rect(cx + x + (o + t) * 0.5, y + (((x + n) / 2 + (o > 0 ? 1 : 0)) % 2), 2, 1, shade); p.set(cx + x + (o + t) * 0.5, y - 1, WHITE) } }
    p.rect(cx - (side ? 3 : 5), hip - 1 + dip * 0, side ? 6 : 10, 1, hex('#8c7ab8'))
    // Hair, parted in the middle.
    const long = 12 + (step === 1 ? 1 : 0), dim = lit(auburn, 0.72)
    p.ellipse(hx + 4, hy, 5, 2.9, ball(auburn, hx + 4, hy, 5, 2.9))
    if (back) { p.poly([[hx - 1, hy + 1], [hx + 9, hy + 1], [hx + 10 + t, hy + 6 + long], [hx - 2 + t, hy + 6 + long]], slab(auburn, hx - 2, 12)); for (const u of [2, 5, 7]) p.line(hx + u, hy + 2, hx + u + t, hy + 4 + long, u === 5 ? lit(auburn, 1.25) : dim) }
    else if (side) { p.poly([[hx - 1, hy + 1], [hx + 4, hy + 1], [hx + 3, hy + 8], [hx + 1 - t, hy + 6 + long], [hx - 4 - t, hy + 5 + long]], (x, y) => ((x * 2 + y) % 7 < 2 ? dim : auburn)); p.rect(hx + 2, hy + 1, 5, 2, auburn) }
    else { for (const [x, u] of [[hx - 1, -1], [hx + 7, 1]]) { p.poly([[x - (u < 0 ? 1 : 0), hy + 1], [x + 2 + (u > 0 ? 1 : 0), hy + 1], [x + 2 + (u > 0 ? 2 : 0), hy + 6 + long + (t === u ? 1 : 0)], [x - (u < 0 ? 2 : 0), hy + 5 + long]], u < 0 ? auburn : dim); p.line(x + 0.5, hy + 3, x + 0.5 + u, hy + 3 + long, lit(auburn, u < 0 ? 1.25 : 0.95)) } p.rect(hx + 1, hy + 1, 1, 3, auburn); p.rect(hx + 6, hy + 1, 1, 3, dim); p.rect(hx + 2, hy + 3, 2, 1, dim); p.rect(hx + 5, hy + 3, 1, 1, dim); p.set(hx + 4, hy + 6, hex('#c4705e')); p.set(hx + 3, hy + 6, hex('#c4705e')); p.set(hx + 1, hy + 6, hex('#eaa58c')); p.set(hx + 6, hy + 6, hex('#dc937c')) }
    // Puffed sleeves; one hand on the stem, the other at her beads.
    bough(false)
    const puff = (x: number, y: number, f: RGB) => { orb(p, x, y, 3.2, 3.4, f); p.rect(x - 3, y + 2, 6, 1, shade) }
    if (side) { p.line(cx + 1, top + 5, gx - 1, top + 6, skin, 2); puff(cx, top + 3, white); p.rect(gx - 1, top + 5, 3, 3, skin) }
    else {
      const rx = d > 0 ? m.r : m.l; p.line(rx - (d > 0 ? 0 : 1), top + 6, gx - d, top + 7, skin, 2); puff(rx + d * 1.5, top + 3, lit(white, 0.92)); p.rect(gx - 1, top + 6, 3, 3, skin)
      const lx = d > 0 ? m.l : m.r; puff(lx - d * 1.5, top + 3, white); if (!back) { p.line(lx - 2, top + 6, lx + 2, top + 9 + (t > 0 ? 1 : 0), skin, 2) } else p.rect(lx - 1, top + 6, 2, 4, skin)
    }
    if (!back) { const x = side ? cx + 1 : cx; for (const [u, v] of side ? [[2, 1], [3, 3], [3, 5], [2, 7]] : [[-4, 1], [-3, 3], [-2, 5], [-1, 7], [1, 7], [2, 5], [3, 3], [4, 1]]) { p.rect(x + u - 0.5, top + v, 1, 2, bead); p.set(x + u - 0.5, top + v, hex('#8d9cf0')) } }
  } },
} satisfies Record<string, Beast>
