import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, orb, sink, STEEL, WHITE } from './tools.ts'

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

/** A pale color in the shade, which goes gold and not gray. */
const shady = ([a, b, c]: RGB, k: number): RGB => [a * (1 - (1 - k) * 0.6), b * k, c * (1 - (1 - k) * 1.7)]
/** A wing of pale skin from the shoulder out one way, each panel shaded along its rib in a warm tone. */
const sail = (p: Pixels, x: number, y: number, dir: number, len: number, lift: number, k: number) => {
  const skin = hex('#fdf4d6'), warm = hex('#ecd49a'), rib = lit(hex('#cf9a45'), k), wrist: Pt = [x + dir * len * 0.42, y - len * 0.64 - lift], ends: Pt[] = [[x + dir * len, y - len * 0.34 - lift], [x + dir * len * 0.95, y + len * 0.1 - lift * 0.5], [x + dir * len * 0.64, y + len * 0.36], [x + dir * len * 0.27, y + len * 0.4], [x, y + 3]]
  p.poly([[x, y], wrist, ends[0], [x, y + 3]], shady(skin, k))
  ends.slice(0, -1).forEach((e, i) => { const n = ends[i + 1], m: Pt = [(e[0] + n[0]) / 2 * 0.84 + wrist[0] * 0.16, (e[1] + n[1]) / 2 * 0.84 + wrist[1] * 0.16]; p.poly([wrist, e, m], shady(skin, k)); p.poly([wrist, m, n], shady(warm, k)) })
  for (const e of ends.slice(0, -1)) p.line(wrist[0], wrist[1], e[0], e[1], rib)
  p.line(x, y, wrist[0], wrist[1], rib, 2); p.line(wrist[0], wrist[1], ends[0][0], ends[0][1], rib, 2); p.rect(wrist[0], wrist[1] - 3, 1, 3, lit(rib, 1.3))
}

const SQUIRREL = hex('#c4683a')
/** A squirrel sitting up with its tail over its back, looking the way it faces. */
const squirrel = (p: Pixels, x: number, y: number, dir: number, flick: number) => {
  const q = (u: number, v: number, w: number, h: number, f: RGB) => p.rect(dir > 0 ? x + u : x - u - w + 1, y + v, w, h, f), dim = lit(SQUIRREL, 0.72)
  q(-4, -4, 3, 4, dim); q(-5, -8, 3, 5, SQUIRREL); q(-4 - flick, -10, 3, 3, lit(SQUIRREL, 1.3)); q(-1, -4, 4, 5, SQUIRREL); q(1, -3, 2, 3, hex('#f3dcb0')); q(0, -7, 4, 3, SQUIRREL); q(0, -8, 1, 1, dim); q(2, -8, 1, 1, dim); q(2, -6, 1, 1, INK); q(4, -5, 1, 1, dim)
}

/** Weatherlight. */
export const WEATHERLIGHT = {
  /** A cream and gold dragon with a swan's neck, a great fan of purple spines behind the head, and a high opinion of itself. */
  alabasterDragon: { w: 84, h: 66, body: 43, flies: true, paint(p, view, step) {
    const cream = hex('#f4e6bb'), shade = hex('#d3a95e'), tan = hex('#e2c384'), web = hex('#a04a78'), spine = hex('#e0743f'), claw = hex('#7d5230'), up = [0, 6, 2, -4][step % 4], s = legs(step), foot = 64
    const skin = (cx: number, cy: number, rx: number, ry: number): Fill => { const f = ball(cream, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const c = f(x, y); return (x * 3 + y * 5) % 11 === 0 ? tan : c[0] < 200 ? tan : c } }
    const fan = (q: Pixels, x: number, y: number, from: number, to: number, n: number, len: number, k = 1) => {
      const tip = (i: number): Pt => { const a = from + ((to - from) * i) / (n - 1), l = len * (0.78 + 0.22 * Math.sin((i / (n - 1)) * Math.PI)); return [x + Math.cos(a) * l, y - Math.sin(a) * l] }
      const rim: Pt[] = [[x, y]]; for (let i = 0; i < n; i++) { const t = tip(i), m = tip(i + 1); rim.push(t); if (i < n - 1) rim.push([x + ((t[0] + m[0]) / 2 - x) * 0.66, y + ((t[1] + m[1]) / 2 - y) * 0.66]) }
      q.poly(rim, (u, v) => lit(web, k * (Math.hypot(u - x, v - y) < len * 0.5 ? 0.8 : 1.12))); for (let i = 0; i < n; i++) { const t = tip(i); q.line(x, y, t[0], t[1], lit(spine, k)); q.set(t[0], t[1], cream) }
    }
    const paw = (x: number, y: number, wide = 6) => { p.rect(x, y, wide, 3, cream); for (let i = 0; i < 3; i++) p.rect(x + i * Math.floor(wide / 2.5), y + 2, 1, 2, claw) }
    if (view === 'side') {
      const cx = 36, y = 45
      sail(p, cx + 6, y - 7, 1, 19, up * 0.8, 0.8)
      const tail = curve([cx - 9, y], [cx - 18, y + 8], [cx - 22, y + 12 + s], [cx - 29, y + 3 + s * 2], 14); fan(p, tail[14][0] + 1, tail[14][1], 1.6, 3.9, 5, 6); tail.forEach(([a, b], i) => { const r = 4.6 - i * 0.24; p.ellipse(a, b, r, r, skin(a, b, r, r)) })
      limb(p, [[cx - 6, y + 3], [cx - 11 - s, y + 10], [cx - 7 - s * 2, foot - 5]], 4.5, shade); paw(cx - 9 - s * 2, foot - 5); limb(p, [[cx + 9, y + 3], [cx + 8 + s, y + 10], [cx + 11 + s * 2, foot - 6]], 4, shade); paw(cx + 9 + s * 2, foot - 6, 5)
      fan(p, cx + 8, y - 5, 1.3, 2.9, 5, 9)
      p.ellipse(cx, y, 13, 8.4, skin(cx, y, 13, 8.4)); p.ellipse(cx + 3, y + 5, 9, 3, shade)
      before(p, q => { q.ellipse(cx - 6, y + 3, 5.5, 5.5, skin(cx - 6, y + 3, 5.5, 5.5)); limb(q, [[cx - 6, y + 6], [cx - 10 + s * 1.5, y + 11], [cx - 5 + s * 2, foot - 5]], 4.5, cream) }); paw(cx - 7 + s * 2, foot - 4)
      limb(p, [[cx + 7, y + 4], [cx + 6 - s, y + 11], [cx + 9 - s * 2, foot - 5]], 4.2, cream); paw(cx + 7 - s * 2, foot - 5, 5)
      const neck = curve([cx + 9, y - 2], [cx + 26, y - 8], [cx + 5, y - 20], [cx + 17, 18], 22), [hx, hy] = neck[22]
      fan(p, hx - 1, hy - 1, 1.2, 3.75, 7, 16)
      neck.forEach(([a, b], i) => { const r = 6 - i * 0.12; p.ellipse(a, b, r, r, skin(a, b, r, r)) }); neck.forEach(([a, b], i) => { if (i % 2 === 0 && i > 2 && i < 20) p.rect(a + 1, b, 4, 1, lit(shade, i % 4 ? 1.1 : 0.9)) })
      p.poly([[hx - 5, hy - 4], [hx + 2, hy - 6], [hx + 14, hy - 1], [hx + 15, hy + 2], [hx + 12, hy + 4], [hx + 2, hy + 6], [hx - 5, hy + 4]], cream); p.poly([[hx + 1, hy + 4], [hx + 12, hy + 4], [hx + 9, hy + 6], [hx + 1, hy + 7]], shade); p.line(hx + 4, hy + 3, hx + 14, hy + 3, claw)
      p.rect(hx + 1, hy - 3, 6, 1, claw); p.rect(hx + 3, hy - 2, 3, 2, EMBER); p.rect(hx + 4, hy - 2, 1, 2, INK); p.set(hx + 13, hy, INK); p.line(hx + 7, hy - 3, hx + 13, hy - 1, lit(cream, 1.3)); p.poly([[hx - 2, hy - 5], [hx - 7, hy - 11], [hx + 2, hy - 6]], spine)
      sail(p, cx + 1, y - 6, -1, 29, up, 1)
      return
    }
    const cx = 42, back = view === 'back', y = 44
    const wings = () => { sail(p, cx + 6, 37, 1, 33, up, 0.88); sail(p, cx - 7, 37, -1, 33, up, 1) }
    const tail = () => { const e = back ? -1 : 1, t = curve([cx, y + 5], [cx + e * 2, y + 14], [cx + e * 12, y + 19], [cx + e * (18 + s), y + 11 - s], 12); fan(p, t[12][0], t[12][1], e > 0 ? -0.6 : 1.4, e > 0 ? 1.7 : 3.7, 5, 6); t.forEach(([a, b], i) => { const r = 4.2 - i * 0.22; p.ellipse(a, b, r, r, skin(a, b, r, r)) }) }
    if (!back) { wings(); tail() }
    for (const [e, a] of [[-1, s], [1, -s]]) { const up = a > 0 ? 2 : 0; limb(p, [[cx + e * 7, y + 4], [cx + e * 10, y + 11 - up], [cx + e * 8, foot - 4 - up]], 5, e < 0 ? cream : shade); paw(cx + e * 8 - 3, foot - 4 - up) }
    p.ellipse(cx, y + 5, 9, 7, skin(cx, y, 11, 10.5)); p.ellipse(cx, y, 11, 10.5, skin(cx, y, 11, 10.5))
    if (!back) { p.ellipse(cx, y + 1, 6.5, 8.5, lit(cream, 1.3)); for (let v = -5; v < 9; v += 3) p.rect(cx - 6, y + v, 12, 1, shade); for (const e of [-1, 1]) before(p, q => { limb(q, [[cx + e * 8, y - 3], [cx + e * 10, y + 3 + s * e], [cx + e * 6, y + 7 + s * e]], 3.4, e < 0 ? cream : tan); for (let i = 0; i < 3; i++) q.rect(cx + e * 6 - 2 + i * 2, y + 8 + s * e, 1, 2, claw) }) }
    if (back) { wings(); fan(p, cx, y - 2, 0.7, 2.44, 5, 11); p.ellipse(cx, y + 2, 7, 8, skin(cx, y + 2, 7, 8)); tail() }
    const hy = 19, neck = curve([cx, y - 6], [cx + 7, y - 12], [cx - 6, y - 16], [cx, hy], 16), head = (q: Pixels) => fan(q, cx, hy, -0.1, 3.24, 9, 16)
    if (!back) head(p)
    neck.forEach(([a, b], i) => { const r = 5.6 - i * 0.06; p.ellipse(a, b, r, r, skin(a, b, r, r)); if (!back && i % 3 === 0 && i < 13) p.rect(a - 3, b, 6, 1, shade) })
    if (back) { p.ellipse(cx, hy, 5.5, 5.5, skin(cx, hy, 5.5, 5.5)); before(p, head); before(p, q => { q.ellipse(cx, hy + 4, 4.6, 5, skin(cx, hy + 2, 5, 7)); for (const [a, b] of neck.slice(3, 11)) q.ellipse(a, b, 5, 5, skin(a, b, 5.4, 5.4)) }); for (const i of [2, 6, 10]) { const [a, b] = [Math.round(neck[i][0]), Math.round(neck[i][1])]; p.rect(a - 1, b - 1, 2, 2, spine); p.rect(a - 2, b + 1, 4, 1, spine) } for (const v of [1, 6]) { p.rect(cx - 1, y + v - 1, 2, 2, spine); p.rect(cx - 2, y + v + 1, 4, 1, spine) } return }
    before(p, q => {
      q.ellipse(cx, hy, 6, 5.5, skin(cx, hy, 6, 5.5)); q.poly([[cx - 5, hy], [cx + 5, hy], [cx + 3, hy + 5], [cx + 4, hy + 8], [cx + 2, hy + 10], [cx - 2, hy + 10], [cx - 4, hy + 8], [cx - 3, hy + 5]], cream); for (const e of [-1, 1]) q.line(cx + e * 2 - (e < 0 ? 1 : 0), hy - 2, cx + e * 7 - (e < 0 ? 1 : 0), hy - 6, spine, 2); q.rect(cx - 1, hy - 4, 2, 9, lit(cream, 1.4)); q.rect(cx + 2, hy + 2, 2, 6, shade)
      for (const e of [-1, 1]) { const x = e < 0 ? cx - 5 : cx + 2; q.rect(x, hy - 2, 3, 1, claw); q.rect(x, hy - 1, 3, 2, EMBER); q.rect(x + 1, hy - 1, 1, 2, INK); q.set(cx + (e < 0 ? -2 : 1), hy + 6, INK) } q.rect(cx - 3, hy + 8, 6, 1, claw)
    })
  } },

  /** An amber snake reared out of her coils, who has got into someone's black lace shawl and means to keep it. */
  ophidian: { w: 52, h: 46, body: 31, paint(p, view, step) {
    const amber = hex('#c47a32'), brown = hex('#7a431f'), belly = hex('#f2cf8c'), gold = hex('#c9b348'), lace = hex('#33253f'), thread = hex('#8d739f'), tongue = hex('#ff6f86'), foot = 44, t = step * Math.PI / 2, s = legs(step)
    const ring = (x: number, y: number, r: number, i: number, face = 0) => { orb(p, x, y, r, r, i % 4 === 0 ? brown : i % 4 === 2 ? lit(amber, 1.25) : amber); if (face !== 9 && r > 2.4) p.ellipse(x + face * r * 0.45, y + r * 0.35, r * 0.62, r * 0.55, i % 2 ? belly : lit(belly, 0.8)) }
    const net: Fill = (x, y) => ((x + y) % 6 === 0 || (x - y + 60) % 6 === 0 || ((x + y) % 6 === 3 && (x - y + 60) % 6 === 3) ? thread : lace)
    const hem = (q: Pixels, pts: Pt[]) => pts.forEach(([x, y]) => { q.rect(x - 1, y - 1, 3, 3, lace); q.set(x, y, thread) })
    if (view === 'side') {
      for (let i = 0; i < 22; i++) { const k = i / 21; ring(5 + k * 23, foot - 2.5 - k * 2.4 - Math.max(0, Math.sin(k * 8 - t)) * 6 * (0.3 + k * 0.7), 1.4 + k * 3.6, i, 9) }
      const neck = curve([28, foot - 5], [44, foot - 4], [18, 24], [31, 13 + sink(step)], 18), [hx, hy] = neck[18]
      neck.forEach(([x, y], i) => ring(x, y, 5.2 - i * 0.07, i, 0.9))
      // The shawl goes over the crown and hangs down behind.
      before(p, q => { q.poly([[hx + 3, hy - 6], [hx - 3, hy - 7], [hx - 7, hy - 3], [hx - 9, hy + 6], [hx - 13 - s, hy + 17], [hx - 5, hy + 20], [hx - 2, hy + 12], [hx + 1, hy + 5], [hx + 2, hy]], net); hem(q, [[hx - 13 - s, hy + 17], [hx - 10, hy + 19], [hx - 6, hy + 20], [hx - 3, hy + 16], [hx - 1, hy + 12], [hx, hy + 8], [hx + 2, hy + 4]]) })
      before(p, q => { q.poly([[hx - 3, hy - 4], [hx + 3, hy - 6], [hx + 11, hy - 2], [hx + 13, hy + 1], [hx + 11, hy + 3], [hx, hy + 5], [hx - 3, hy + 3]], ball(gold, hx + 4, hy - 1, 10, 6)); q.poly([[hx, hy + 3], [hx + 11, hy + 3], [hx + 8, hy + 6], [hx, hy + 6]], belly) })
      p.line(hx + 1, hy + 3, hx + 11, hy + 3, brown); before(p, q => { q.poly([[hx - 5, hy - 5], [hx - 1, hy - 8], [hx + 3, hy - 8], [hx + 1, hy - 4], [hx - 2, hy + 1], [hx - 5, hy + 2]], net); hem(q, [[hx + 3, hy - 7], [hx, hy - 4], [hx - 2, hy], [hx - 3, hy + 3]]) })
      p.rect(hx + 3, hy - 4, 5, 5, brown); p.rect(hx + 4, hy - 4, 3, 4, FLAME); p.rect(hx + 5, hy - 4, 1, 4, INK); p.set(hx + 4, hy - 4, WHITE); p.set(hx + 12, hy, INK)
      const l = step % 2 ? 4 : 1; p.line(hx + 12, hy + 3, hx + 12 + l, hy + 4, tongue); p.set(hx + 13 + l, hy + 3, tongue); p.set(hx + 13 + l, hy + 5, tongue)
      return
    }
    const cx = 27, back = view === 'back', sway = Math.round(Math.sin(t) * 2)
    const coil = () => { for (const lap of [0, 1]) for (let i = 0; i < 21; i++) { const a = -Math.PI / 2 - (i % 2 ? 1 : -1) * Math.ceil(i / 2) * Math.PI / 20 * (1 - 1e-6) * 1; ring(cx + Math.cos(a - (i % 2 ? 0 : 0)) * (16 - lap * 5), foot - 5 - lap * 4 + Math.sin(a) * 1, 4.4, Math.ceil(i / 2) + lap, 9) } limb(p, [[cx - 15, foot - 4], [cx - 20, foot - 9], [cx - 20 + s, foot - 15]], 3, amber); p.line(cx - 21, foot - 9, cx - 19, foot - 9, brown); p.rect(cx - 21 + s, foot - 17, 2, 3, brown) }
    if (!back) coil()
    const hx = cx + sway, hy = 14 + sink(step), neck = curve([cx, foot - 9], [cx + 9, foot - 16], [cx - 8 + sway, foot - 22], [hx, hy], 14)
    if (back) coil()
    const drape = (q: Pixels) => { q.poly([[hx - 5, hy - 6], [hx + 5, hy - 6], [hx + 9, hy], [hx + 12, hy + 15 - s], [hx + 5, hy + 18], [hx - 5, hy + 18], [hx - 12, hy + 15 + s], [hx - 9, hy]], net); hem(q, [[hx - 12, hy + 15 + s], [hx - 8, hy + 17], [hx - 4, hy + 18], [hx, hy + 19], [hx + 4, hy + 18], [hx + 8, hy + 17], [hx + 12, hy + 15 - s]]) }
    if (!back) before(p, drape)
    neck.forEach(([x, y], i) => ring(x, y, 5 - i * 0.03, i, back ? 9 : 0)); if (!back) neck.forEach(([x, y], i) => { p.ellipse(x, y, 3.2, 2, i % 2 ? belly : lit(belly, 0.8)) })
    if (back) { before(p, drape); p.line(hx, hy - 5, hx, hy + 16, lit(lace, 0.7)); return }
    before(p, q => {
      q.poly([[hx - 7, hy - 2], [hx - 5, hy - 5], [hx + 5, hy - 5], [hx + 7, hy - 2], [hx + 5, hy + 4], [hx + 3, hy + 6], [hx - 3, hy + 6], [hx - 5, hy + 4]], ball(gold, hx, hy, 8, 6)); q.rect(hx - 3, hy + 4, 6, 2, belly)
      for (const x of [hx - 6, hx + 2]) { q.rect(x, hy - 3, 4, 5, brown); q.rect(x + (x < hx ? 1 : 0), hy - 3, 3, 4, FLAME); q.rect(x + (x < hx ? 2 : 1), hy - 3, 1, 4, INK); q.set(x + (x < hx ? 1 : 0), hy - 3, WHITE) } q.set(hx - 1, hy + 2, INK); q.set(hx + 1, hy + 2, INK); q.rect(hx - 3, hy + 4, 6, 1, brown)
    })
    before(p, q => { q.poly([[hx - 9, hy + 1], [hx - 7, hy - 6], [hx, hy - 10], [hx + 7, hy - 6], [hx + 9, hy + 1], [hx + 7, hy - 3], [hx, hy - 6], [hx - 7, hy - 3]], net); hem(q, [[hx - 5, hy - 6], [hx - 2, hy - 7], [hx + 2, hy - 7], [hx + 5, hy - 6]]) })
    const l = step % 2 ? 5 : 2; p.line(hx, hy + 5, hx, hy + 5 + l, tongue); p.set(hx - 1, hy + 6 + l, tongue); p.set(hx + 1, hy + 6 + l, tongue)
  } },

  /** A gray thing all elbows, folded nearly double, with a fanged skull hung low between its arms and the nicest rosy hair. */
  gallowbraid: { w: 66, h: 52, body: 36, paint(p, view, step) {
    const gray = hex('#7f8468'), dim = lit(gray, 0.68), hi = lit(gray, 1.22), bone = hex('#c9d3b8'), rose = hex('#e58f86'), red = hex('#ff3a3a'), foot = 50, s = legs(step), d = sink(step)
    const lank = (q: Pixels, at: Pt[], wide: number, f: RGB) => { limb(q, at, wide, f); for (let i = 1; i < at.length; i++) q.line(at[i - 1][0] - 1, at[i - 1][1] - 1, at[i][0] - 1, at[i][1] - 1, lit(f, 1.2)); for (const a of at.slice(1, -1)) q.ellipse(a[0], a[1], wide / 2 + 0.8, wide / 2 + 0.8, lit(f, 1.1)) }
    const hand = (q: Pixels, x: number, y: number, f: RGB) => { q.rect(x - 3, y - 2, 6, 2, f); for (const u of [-4, -1, 2]) q.rect(x + u, y, 2, 2, f); for (const u of [-4, -1, 2]) q.set(x + u, y + 1, bone) }
    if (view === 'side') {
      const sh: Pt = [39, 17 + d]
      // The far limbs.
      lank(p, [[21, 31 + d], [32 - s, 37], [24 - s * 3, foot - 4]], 4.5, dim); p.rect(22 - s * 3, foot - 3, 8, 3, dim)
      lank(p, [sh, [48, 28 + s], [43 + s * 3, foot - 3 - (s > 0 ? 2 : 0)]], 4, dim); hand(p, 44 + s * 3, foot - 2 - (s > 0 ? 2 : 0), dim)
      const spineAt = curve([20, 32 + d], [18, 14 + d], [30, 11 + d], [42, 18 + d], 14); spineAt.forEach(([x, y], i) => { const r = 4.4 + Math.sin(i / 14 * Math.PI * 1.1) * 2.6; p.ellipse(x, y, r, r, ball(gray, x, y, r, r)) })
      spineAt.forEach(([x, y], i) => { if (i % 2 && i < 13) { const r = 4.4 + Math.sin(i / 14 * Math.PI * 1.1) * 2.6, a = -2.7 + i * 0.09; p.rect(x + Math.cos(a) * r - 1, y + Math.sin(a) * r - 1, 2, 2, hi) } }); for (let i = 0; i < 4; i++) p.line(27 + i * 3, 17 + d, 28 + i * 3, 23 + d - i, dim)
      before(p, q => { lank(q, [[21, 32 + d], [35 + s, 35 + d], [26 + s * 3, foot - 4 - (s > 0 ? 1 : 0)]], 5.5, gray); q.rect(24 + s * 3, foot - 3 - (s > 0 ? 1 : 0), 9, 3, gray); for (const u of [0, 3, 6]) q.rect(27 + u + s * 3, foot - 1 - (s > 0 ? 1 : 0), 1, 1, bone) })
      // The head on its long neck, and the arm that goes the wrong way, up over the back and down behind.
      limb(p, [[41, 18 + d], [46, 20 + d]], 4.5, gray)
      const hx = 50, hy = 24 + d
      before(p, q => { q.ellipse(hx - 1, hy - 2, 6.6, 6, rose); q.poly([[hx - 7, hy - 3], [hx + 1, hy - 5], [hx - 1, hy + 8], [hx - 5, hy + 13 + d], [hx - 6, hy + 9], [hx - 9 - s, hy + 11]], (x, y) => ((x * 2 + y) % 5 < 2 ? lit(rose, 0.74) : rose)); q.line(hx - 4, hy - 7, hx + 2, hy - 7, lit(rose, 1.4)) })
      before(p, q => { q.poly([[hx - 1, hy - 4], [hx + 4, hy - 5], [hx + 7, hy - 2], [hx + 7, hy + 1], [hx + 9, hy + 3], [hx + 7, hy + 5], [hx + 1, hy + 4], [hx - 2, hy + 1]], bone); q.poly([[hx, hy + 5], [hx + 6, hy + 8], [hx + 5, hy + 10], [hx, hy + 8]], lit(bone, 0.76)) })
      p.rect(hx + 3, hy - 2, 4, 3, INK); p.rect(hx + 4, hy - 1, 2, 1, red); for (const u of [2, 5, 7]) p.rect(hx + u, hy + 5, 1, 3, WHITE); p.set(hx + 8, hy + 2, INK)
      before(p, q => { lank(q, [[38, 16 + d], [14 - s, 5 + d], [8 - s * 2, 23], [12 - s * 3, foot - 4 - (s < 0 ? 2 : 0)]], 4.6, gray); hand(q, 12 - s * 3, foot - 2 - (s < 0 ? 2 : 0), gray) }); return
    }
    const cx = 33, back = view === 'back', e = back ? -1 : 1
    const arm = (dir: number, up: number, lift: number, f: RGB) => { const at: Pt[] = [[cx + dir * 8, 17 + d], [cx + dir * 22, 5 + up + d], [cx + dir * 28, 24], [cx + dir * 24, foot - 4 - lift]]; lank(p, at, 4.4, f); hand(p, cx + dir * 24, foot - 2 - lift, f) }
    const thighs = () => { for (const [dir, a] of [[-1, s], [1, -s]]) { const up = a > 0 ? 2 : 0; lank(p, [[cx + dir * 4, 33 + d], [cx + dir * 14, 32 + d - up], [cx + dir * 9, foot - 4 - up]], 5, dir * e < 0 ? gray : dim); p.rect(cx + dir * 9 - 4, foot - 3 - up, 8, 3, dir * e < 0 ? gray : dim); for (const u of [-3, 0, 3]) p.set(cx + dir * 9 + u, foot - 1 - up, bone) } }
    if (!back) thighs()
    arm(e, 6, s > 0 ? 2 : 0, dim); arm(-e, 0, s < 0 ? 2 : 0, gray)
    p.poly([[cx - 11, 17 + d], [cx - 6, 11 + d], [cx + 6, 11 + d], [cx + 11, 17 + d], [cx + 8, 26 + d], [cx + 6, 36 + d], [cx - 6, 36 + d], [cx - 8, 26 + d]], ball(gray, cx, 22 + d, 12, 14))
    const hx = cx + (back ? -3 : 0), hy = back ? 11 + d : 25 + d
    if (back) {
      for (let i = 0; i < 4; i++) { p.line(cx - 7, 20 + i * 3 + d, cx - 2, 19 + i * 3 + d, dim); p.line(cx + 2, 19 + i * 3 + d, cx + 7, 20 + i * 3 + d, lit(dim, 0.85)) } for (let y = 13; y < 36; y += 3) p.rect(cx - 1, y + d, 2, 2, hi)
      thighs(); const q = new Pixels(p.w, p.h); q.ellipse(hx, hy, 6, 5, rose); for (let x = -5; x < 6; x += 3) q.line(hx + x * 0.5, hy - 4, hx + x, hy + 4, lit(rose, 0.76)); q.rect(hx - 3, hy - 4, 4, 1, lit(rose, 1.4)); q.outline()
      for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (q.solid(x, y) && !p.solid(x, y)) { const k = (y * p.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
      return
    }
    for (const u of [-1, 1]) p.line(cx + u * 2, 13 + d, cx + u * 8, 15 + d, dim)
    before(p, q => { q.ellipse(hx, hy - 3, 8, 7, rose); for (const u of [-1, 1]) q.poly([[hx + u * 4, hy - 6], [hx + u * 8, hy - 3], [hx + u * 9 + s, hy + 12], [hx + u * 6 + s, hy + 9], [hx + u * 4, hy + 14]], (x, y) => ((x * 2 + y) % 5 < 2 ? lit(rose, 0.74) : rose)); q.rect(hx - 4, hy - 9, 6, 1, lit(rose, 1.4)) })
    before(p, q => { q.ellipse(hx, hy, 5.6, 5.6, bone); q.poly([[hx - 4, hy + 3], [hx + 4, hy + 3], [hx + 3, hy + 11], [hx - 3, hy + 11]], lit(bone, 0.8)) })
    p.rect(hx - 1, hy - 5, 2, 3, rose); for (const x of [hx - 5, hx + 1]) { p.rect(x, hy - 2, 4, 4, INK); p.rect(x + 1, hy - 1, 2, 2, red); p.set(x + 1, hy - 1, hex('#ffc0a0')) } p.rect(hx - 1, hy + 3, 2, 1, INK)
    p.rect(hx - 4, hy + 5, 8, 4, INK); for (const x of [-4, -1, 2]) p.rect(hx + x, hy + 5, 1, 3, WHITE); for (const x of [-3, 0, 3]) p.rect(hx + x, hy + 7, 1, 2, WHITE)
  } },

  /** The Keldon warlord: a wall of red muscle under a small masked head, with a hooked blade in a ring of gold. */
  maraxusOfKeld: { w: 64, h: 54, body: 35, paint(p, view, step) {
    const cx = 32, foot = 52, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', skin = hex('#db6842'), dim = lit(skin, 0.72), hi = lit(skin, 1.28), mask = hex('#2c2836'), plate = hex('#7d8496'), scar = hex('#dfe0e4'), sash = hex('#c42a34'), fur = hex('#a99a86'), cloth = hex('#4a3f5c'), top = 21 + d, hip = 38
    const hook = (q: Pixels, x: number, y: number, dir: number) => {
      const out = curve([x, y - 5], [x + dir * 14, y - 7], [x + dir * 17, y + 9], [x + dir * 7, y + 22], 14), inn = curve([x + dir * 7, y + 22], [x + dir * 10, y + 11], [x + dir * 8, y + 3], [x, y - 1], 14)
      q.poly([...out, ...inn], STEEL); inn.forEach(([a, b], i) => { const n = inn[i + 1]; if (n) q.line(a, b, n[0], n[1], lit(STEEL, 0.66)) })
      for (let a = 0; a < 6.3; a += 0.2) q.rect(x + Math.cos(a) * 5 - 1, y + Math.sin(a) * 5 - 1, 2, 2, Math.sin(a) > 0.3 ? lit(GOLD, 0.76) : GOLD); for (const a of [-2.4, -1.6, -0.8]) q.rect(x + Math.cos(a) * 7 - 0.5, y + Math.sin(a) * 7 - 0.5, 1, 1, GOLD)
      q.rect(x - dir * 5 - 1, y - 6, 3, 3, hex('#8a5f38')); q.rect(x - 2, y - 2, 5, 5, hi); q.rect(x - 2, y, 5, 1, dim)
    }
    const boot = (x: number, lift: number, f: number) => { p.rect(x, hip, 7, 14 - lift, lit(cloth, f)); p.rect(x - 1, foot - 7 - lift, side ? 8 : 9, 2, lit(fur, f)); p.rect(x, foot - 5 - lift, 7, 5, lit(mask, f)); if (side) p.rect(x + 7, foot - 2 - lift, 2, 2, lit(mask, f)) }
    const belt = (l: number, w: number) => { p.rect(l, hip - 3, w, 2, mask); for (let i = 0; i < w; i += 3) p.poly([[l + i - 1, hip - 1], [l + i + 3, hip - 1], [l + i + 1 + s, hip + 5]], i % 2 ? fur : lit(fur, 0.8)) }
    const head = (q: Pixels, x: number, y: number) => {
      q.ellipse(x, y, 5, 5.6, ball(skin, x, y, 5, 5.6)); q.rect(x - (side ? 3 : 1), y - 6, side ? 5 : 2, 1, mask); q.rect(x - 1, y - 5, 2, back ? 9 : 3, mask)
      if (back) { q.rect(x - 5, y, 10, 2, mask); return }
      if (side) { q.poly([[x, y - 2], [x + 5, y - 2], [x + 6, y + 1], [x + 5, y + 5], [x + 1, y + 6]], mask); q.line(x - 5, y, x, y - 1, mask); q.rect(x + 3, y - 1, 2, 1, WHITE); q.line(x + 2, y + 3, x + 4, y + 1, plate); return }
      q.rect(x - 5, y - 2, 10, 3, mask); q.poly([[x - 5, y], [x + 5, y], [x + 3, y + 6], [x - 3, y + 6]], mask); q.rect(x - 4, y - 1, 3, 1, WHITE); q.rect(x + 1, y - 1, 3, 1, WHITE); q.set(x - 2, y - 1, INK); q.set(x + 1, y - 1, INK); q.line(x - 4, y - 3, x - 2, y - 2, mask); q.line(x + 3, y - 3, x + 1, y - 2, mask); q.rect(x - 1, y, 2, 3, plate); q.line(x - 3, y + 2, x - 2, y + 4, plate); q.line(x + 2, y + 2, x + 1, y + 4, plate)
    }
    if (side) {
      boot(cx - 5 - s * 4, s < 0 ? 2 : 0, 0.72)
      limb(p, [[cx + 2, top + 4], [cx + 7, top + 11], [cx + 12, top + 9 + s]], 5, dim); p.rect(cx + 10, top + 6 + s, 4, 5, mask)
      boot(cx - 4 + s * 4, s > 0 ? 2 : 0, 1)
      p.poly([[cx - 8, top + 2], [cx - 3, top - 2], [cx + 5, top - 1], [cx + 10, top + 6], [cx + 7, top + 12], [cx + 6, hip], [cx - 5, hip], [cx - 7, top + 10]], ball(skin, cx, top + 7, 11, 11)); p.line(cx + 5, top + 9, cx + 8, top + 8, dim)
      p.line(cx - 1, top - 1, cx + 6, hip - 3, sash, 3); belt(cx - 6, 13)
      head(p, cx + 4, top - 6)
      before(p, q => { q.ellipse(cx - 1, top + 5, 6, 5.6, ball(skin, cx - 1, top + 5, 6, 5.6)); limb(q, [[cx - 1, top + 8], [cx + 5, top + 14 + s], [cx + 14, top + 10 + s]], 6, skin); limb(q, [[cx + 14, top + 10 + s], [cx + 16, top + 5 + s]], 5, skin) }); p.poly([[cx + 9, top + 10 + s], [cx + 15, top + 6 + s], [cx + 19, top + 10 + s], [cx + 13, top + 15 + s]], mask); p.line(cx + 12, top + 11 + s, cx + 15, top + 9 + s, plate); p.line(cx + 13, top + 13 + s, cx + 17, top + 11 + s, plate)
      p.line(cx - 4, top + 5, cx - 1, top + 3, scar); p.line(cx - 1, top + 3, cx + 1, top + 5, scar); p.line(cx + 1, top + 5, cx - 1, top + 8, scar)
      before(p, q => hook(q, cx + 16, top + 2 + s, 1)); return
    }
    const e = back ? -1 : 1
    boot(cx - 9, s > 0 ? 2 : 0, back ? 0.85 : 1); boot(cx + 2, s < 0 ? 2 : 0, back ? 1 : 0.8)
    // The arm that hangs, with its fist closed.
    limb(p, [[cx + e * 13, top + 4], [cx + e * 18, top + 11], [cx + e * 16, top + 18 + s * e]], 6.4, dim); p.rect(cx + e * 16 - 3, top + 13 + s * e, 7, 4, mask); p.rect(cx + e * 16 - 3, top + 15 + s * e, 7, 1, plate); p.rect(cx + e * 16 - 3, top + 17 + s * e, 6, 5, skin)
    p.poly([[cx - 14, top + 2], [cx - 5, top - 4], [cx + 5, top - 4], [cx + 14, top + 2], [cx + 13, top + 9], [cx + 8, hip], [cx - 8, hip], [cx - 13, top + 9]], ball(skin, cx, top + 7, 15, 12))
    if (back) { for (const u of [-1, 1]) { p.line(cx + u * 3, top + 5, cx + u * 9, top + 9, dim); p.line(cx + u * 9, top + 9, cx + u * 4, top + 11, dim) } p.rect(cx, top + 1, 1, 14, dim); p.line(cx - 8, hip - 4, cx + 9, top, sash, 3) } else {
      p.ellipse(cx - 6, top + 5, 6, 4.4, ball(lit(skin, 1.08), cx - 6, top + 5, 6, 4.4)); p.ellipse(cx + 6, top + 5, 6, 4.4, ball(skin, cx + 6, top + 5, 6, 4.4)); p.rect(cx - 1, top + 2, 1, 14, dim); for (const y of [10, 13]) p.rect(cx - 5, top + y, 10, 1, dim)
      p.line(cx - 10, top, cx + 7, hip - 4, sash, 3); p.line(cx + 5, top + 3, cx + 9, top + 3, scar); p.line(cx + 9, top + 3, cx + 10, top + 6, scar); p.line(cx + 10, top + 6, cx + 6, top + 8, scar); p.line(cx + 6, top + 8, cx + 8, top + 11, scar)
    }
    belt(cx - 9, 18); if (!back) { p.rect(cx - 3, hip - 4, 6, 4, GOLD); p.rect(cx - 1, hip - 3, 2, 2, mask) }
    before(p, q => head(q, cx, top - 7))
    before(p, q => { q.ellipse(cx - e * 14, top + 4, 5, 5, ball(skin, cx - e * 14, top + 4, 5, 5)); limb(q, [[cx - e * 14, top + 6], [cx - e * 18, top + 13], [cx - e * 16, top + 3]], 6, back ? dim : skin); q.rect(cx - e * 16 - 4, top + 2, 7, 5, mask); q.rect(cx - e * 16 - 4, top + 4, 7, 1, plate); q.rect(cx - e * 16 - 2, top - 2, 5, 4, skin); hook(q, cx - e * 16, top - 5 + s, -e) })
  } },

  /** A glowing lady of the wood in a gown of leaf light, her hair every which way, with squirrels who won't leave her. */
  liegeOfTheHollows: { w: 56, h: 50, body: 32, glow: 0.35, paint(p, view, step) {
    const cx = 28, foot = 48, s = legs(step), d = sink(step), back = view === 'back', side = view === 'side', skin = hex('#c9d692'), dim = hex('#9ab06a'), gown = hex('#e9fbb9'), fold = hex('#aed873'), deep = hex('#76ac4e'), hair = hex('#fdffe0'), lock = hex('#d9ee9a'), top = 23 + d, waist = 32 + d
    const mane = (q: Pixels, x: number, y: number, behind: boolean) => {
      if (behind) {
        const n = side ? 9 : 13, from = side ? 1.2 : -0.75, to = side ? 4.6 : 3.9, rim: Pt[] = side ? [[x + 2, y + 2]] : []
        for (let i = 0; i < n * 2 - 1; i++) { const a = from + ((to - from) * i) / (n * 2 - 2), tip = i % 2 === 0, long = tip ? (Math.sin(a) > 0.72 ? 9.6 : 11.5 + (i % 4 ? 1.5 + sink(step) : 0)) : 8.4, u = Math.cos(a) * long; rim.push([x + u, y - Math.sin(a) * long * 0.8 + (tip ? Math.abs(u) * 0.16 : 0)]) }
        q.poly(rim, (u, v) => (Math.hypot(u - x, (v - y) * 1.2) > 8.6 ? hair : (u * 2 + v + 60) % 5 < 2 ? hair : lock)); return
      }
      q.rect(x - 4, y - 7, 8, 2, hair); q.rect(x - 6, y - 5, 2, 9, hair); if (!side) { q.rect(x + 4, y - 5, 2, 9, lock); q.poly([[x - 5, y - 6], [x + 5, y - 6], [x + 6, y - 2], [x + 3, y - 4], [x - 1, y - 4], [x - 4, y - 1], [x - 6, y - 2]], hair) } else { q.rect(x - 5, y - 5, 6, 3, hair); q.rect(x - 5, y - 3, 3, 9, lock); q.rect(x - 6, y - 1, 2, 9, hair) }
    }
    const skirt = (l: number, r: number, wide: number) => {
      p.poly([[l, waist - 1], [r, waist - 1], [r + wide, foot], [r + wide - 3, foot + 1], [l - wide + 2, foot + 1], [l - wide, foot]], (x, y) => { const u = (x - (l + r) / 2) / (1 + (y - waist) * 0.12); return Math.floor(u + 30 + s * (y - waist) * 0.09) % 4 === 0 ? fold : u > 3.4 ? lit(fold, 1.12) : gown })
      for (let x = l - wide + 1; x < r + wide - 1; x += 3) p.poly([[x, foot - 2], [x + 3, foot - 2], [x + 1.5, foot + 2]], x % 2 ? fold : deep)
    }
    if (side) {
      mane(p, cx + 1, top - 6, true); skirt(cx - 3, cx + 3, 5 + d); p.rect(cx + 6 + s, foot, 3, 1, skin)
      p.poly([[cx - 3, top], [cx + 3, top], [cx + 4, top + 4], [cx + 3, waist], [cx - 3, waist]], gown); p.rect(cx - 3, waist - 1, 6, 1, deep); p.rect(cx - 1, top - 2, 3, 3, dim)
      p.ellipse(cx + 1.5, top - 5.5, 4.4, 5, skin); p.rect(cx + 6, top - 5, 1, 2, skin); p.rect(cx + 3, top - 6, 2, 2, lit(deep, 0.5)); p.set(cx + 4, top - 6, WHITE); p.rect(cx + 4, top - 3, 2, 1, dim); mane(p, cx + 1, top - 6, false)
      before(p, q => { limb(q, [[cx, top + 2], [cx + 4, top + 7], [cx + 13, top + 8 + s * 0.6]], 2.6, skin); q.poly([[cx - 2, top], [cx + 2, top], [cx + 6, top + 6], [cx + 4, top + 12], [cx, top + 7]], fold) }); before(p, q => squirrel(q, cx + 14, top + 6 + Math.round(s * 0.6), 1, step % 2))
      before(p, q => squirrel(q, cx - 14 + s, foot - (d ? 2 : 0), 1, step === 2 ? 1 : 0)); return
    }
    const e = back ? -1 : 1
    if (!back) mane(p, cx, top - 6, true)
    skirt(cx - 4, cx + 4, 7 + d)
    limb(p, [[cx + e * 5, top + 2], [cx + e * 8, top + 7], [cx + e * 9, top + 13 + s * e]], 2.6, dim); p.poly([[cx + e * 4, top], [cx + e * 7, top + 1], [cx + e * 11, top + 9], [cx + e * 6, top + 8]], fold)
    p.rect(cx - 3, top - 1, 6, 3, skin); p.poly([[cx - 6, top + 1], [cx + 6, top + 1], [cx + 4, top + 6], [cx + 4, waist], [cx - 4, waist], [cx - 4, top + 6]], gown); p.rect(cx - 4, waist - 1, 8, 1, deep); p.rect(cx + 2, top + 2, 2, 6, fold); if (!back) { p.poly([[cx - 2, top + 1], [cx + 2, top + 1], [cx, top + 3]], skin); p.rect(cx - 1, waist - 1, 2, 2, FLAME) }
    if (back) mane(p, cx, top - 6, true); else {
      before(p, q => { q.ellipse(cx, top - 5.5, 4.6, 5.2, skin); q.rect(cx + 2, top - 6, 2, 5, dim) }); p.rect(cx - 3, top - 7, 2, 1, lit(deep, 0.7)); p.rect(cx + 1, top - 7, 2, 1, lit(deep, 0.7)); p.rect(cx - 3, top - 6, 2, 2, lit(deep, 0.5)); p.rect(cx + 1, top - 6, 2, 2, lit(deep, 0.5)); p.set(cx - 2, top - 6, WHITE); p.set(cx + 2, top - 6, WHITE); p.rect(cx - 1, top - 3, 2, 1, hex('#e08a7a')); mane(p, cx, top - 6, false)
    }
    if (back) for (let i = 0; i < 5; i++) p.line(cx - 4 + i * 2, top - 6, cx - 5 + i * 2.5 + (i % 2) * s, top + 6 + (i % 2) * 3, i % 2 ? hair : lock, 2)
    before(p, q => { limb(q, [[cx - e * 5, top + 2], [cx - e * 9, top + 8], [cx - e * 14, top + 4 + s * 0.6]], 2.6, skin); q.poly([[cx - e * 4, top], [cx - e * 7, top], [cx - e * 11, top + 8], [cx - e * 8, top + 13], [cx - e * 5, top + 6]], gown); q.line(cx - e * 8, top + 7, cx - e * 8, top + 12, fold) }); before(p, q => squirrel(q, cx - e * 15, top + 2 + Math.round(s * 0.6), e, step % 2))
    before(p, q => squirrel(q, cx + e * (15 + s), foot - (d ? 2 : 0), -e, step === 2 ? 1 : 0))
  }, spark(p, _view, step) {
    for (let i = 0; i < 11; i++) { const x = (i * i * 11 + i * 5 + 3) % 52 + 2, y = 45 - ((i * 19 + step * 3 + 4) % 43); if (!p.solid(x, y)) p.set(x, y, i % 2 ? hex('#fff9a8') : hex('#c8f56a')) }
  } },
} satisfies Record<string, Beast>
