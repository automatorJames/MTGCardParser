import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, GOLD, INK, legs, orb, sink, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, thinner toward its end if told to. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })

/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
const mod = (a: number, n: number) => ((a % n) + n) % n

/** Mirage. */
export const MIRAGE = {
  /** A zebra with a twisted horn, a dark goatee and a red eye, who goes with the knees high and the chin higher. */
  zebraUnicorn: { w: 56, h: 54, body: 34, paint(p, view, step) {
    const cream = hex('#f6efdc'), navy = hex('#26304f'), hoof = hex('#39466b'), snout = hex('#3a4263'), eye = hex('#d8432f'), ear = hex('#e6a48e'), horn = hex('#c9a27c'), foot = 51, s = legs(step), d = sink(step)
    /** Stripes along whatever is counted, on cream that is grayer below. */
    const stripes = (at: (x: number, y: number) => number, low: number, n = 4, dark = 1.7): Fill => (x, y) => (mod(at(x, y), n) < dark ? navy : y > low ? lit(cream, 0.82) : cream)
    const spiral = (p: Pixels, a: Pt, b: Pt) => { bar(p, a, b, 3, horn, 1); const n = 5; for (let i = 0; i < n; i++) p.set(a[0] + ((b[0] - a[0]) * i) / n + (i % 2 ? 0 : -1), a[1] + ((b[1] - a[1]) * i) / n, lit(horn, i % 2 ? 1.4 : 0.6)) }
    if (view === 'side') {
      const cx = 23, y = foot - 16 + d
      const leg = (at: Pt[], far: boolean) => {
        const f = stripes((_x, v) => v + (far ? 1 : 0), 99, 3, 1.2)
        limb(p, at, 3.2, far ? (u, v) => lit((f as (x: number, y: number) => RGB)(u, v), 0.72) : f); const e = at[at.length - 1]; p.rect(e[0] - 1, e[1] - 1, 4, 3, far ? lit(hoof, 0.7) : hoof)
      }
      const front = (k: number): Pt[] => (k > 0 ? [[cx + 8, y + 2], [cx + 15, y + 3], [cx + 13, y + 9]] : [[cx + 8, y + 2], [cx + 8 + k, y + 9], [cx + 7 + k * 4, foot - 1]])
      const hind = (k: number): Pt[] => (k > 0 ? [[cx - 8, y + 2], [cx - 6, y + 8], [cx - 5, foot - 2]] : [[cx - 8, y + 2], [cx - 10 + k, y + 8], [cx - 9 + k * 5, foot - 1 + k]])
      // The tail, switching.
      limb(p, [[cx - 11, y - 3], [cx - 15, y - 1 - d], [cx - 17 - s, y + 5]], 2, cream); before(p, q => q.poly([[cx - 18 - s, y + 4], [cx - 15 - s, y + 4], [cx - 15 - s * 2, y + 11], [cx - 18 - s * 2, y + 12]], navy))
      leg(front(s), true); leg(hind(-s), true)
      limb(p, [[cx + 7, y - 1], [cx + 11, y - 8], [cx + 13, y - 14]], 8, stripes((u, v) => v * 0.9 - (u - cx) * 0.55, 99))
      p.ellipse(cx, y, 12, 6.6, stripes((u, v) => u + ((v - y) * (v - y) * 0.05 + (v - y) * 0.3) * (u < cx - 2 ? 1 : -0.7), y + 2))
      p.ellipse(cx - 7, y, 5.4, 6, stripes((u, v) => v * 0.9 + (u - cx) * 0.75, y + 3))
      leg(hind(s), false); leg(front(-s), false)
      // The mane stands up like a brush.
      for (let i = 0; i < 9; i++) { const u = cx + 2 + i * 1, v = y - 7 - i * 1.5; p.line(u + 1, v + 2, u - 3 - (i + step) % 2, v - 2, i % 3 ? navy : cream, 2) }
      const hx = cx + 14, hy = y - 16
      p.poly([[hx - 5, hy - 3], [hx - 1, hy - 5], [hx + 4, hy - 4], [hx + 12, hy - 2], [hx + 13, hy + 1], [hx + 11, hy + 3], [hx + 4, hy + 4], [hx - 1, hy + 6], [hx - 5, hy + 3]], stripes((u, v) => u * 0.9 + v * 0.7, hy + 3, 4, 1.4))
      p.poly([[hx + 8, hy - 3], [hx + 12, hy - 2], [hx + 14, hy + 1], [hx + 11, hy + 4], [hx + 8, hy + 3]], snout); p.set(hx + 11, hy - 1, INK); p.line(hx + 9, hy + 2, hx + 12, hy + 2, lit(snout, 1.4))
      p.line(hx + 9, hy + 4, hx + 8 - d, hy + 8, INK, 2); p.set(hx + 7 - d, hy + 9, INK)
      p.rect(hx + 1, hy - 2, 4, 3, cream); p.rect(hx + 2, hy - 2, 3, 2, eye); p.rect(hx + 3, hy - 2, 1, 2, INK); p.rect(hx + 1, hy - 3, 4, 1, navy)
      p.poly([[hx - 4, hy - 3], [hx - 7, hy - 9], [hx - 1, hy - 5]], cream); p.line(hx - 4, hy - 4, hx - 5, hy - 7, ear)
      spiral(p, [hx + 1, hy - 4], [hx + 6, hy - 15])
      return
    }
    const cx = 28, y = foot - 16 + d, back = view === 'back'
    for (const e of [-1, 1]) {
      const up = s * e > 0, x = cx + e * 4, f = stripes((_x, v) => v, 99, 3, 1.2), low = up ? (back ? 3 : 6) : 0
      if (up && !back) { limb(p, [[x, y + 3], [x + e, y + 6], [x, y + 11]], 3.6, f); p.rect(x - 2, y + 10, 4, 3, hoof) }
      else { p.rect(x - 2, y + 2, 4, 14 - low, f); p.rect(x - 2, foot - 2 - low, 4, 3, hoof) }
    }
    if (!back) p.ellipse(cx, y, 7.6, 7.4, stripes((u, v) => v + Math.abs(u - cx) * 0.6, y + 3))
    else p.ellipse(cx, y, 7.8, 7.8, stripes((u, v) => v * 0.9 - Math.abs(u - cx) * 0.8, y + 3))
    p.rect(cx - 4, y - 15, 8, 13, stripes((u, v) => v - Math.abs(u - cx) * 0.4, 99))
    const hy = y - 17
    before(p, q => {
      for (const e of [-1, 1]) { q.poly([[cx + e * 3, hy - 4], [cx + e * 8, hy - 9], [cx + e * 5.5, hy - 1]], e < 0 ? cream : lit(cream, 0.85)); if (!back) q.line(cx + e * 5 - 0.5, hy - 4, cx + e * 6 - 0.5, hy - 6, ear) }
      q.ellipse(cx, hy, 5.4, 5.4, stripes((u, v) => (back ? v : Math.abs(u - cx) + v * 0.6), 99, 4, 1.4))
      if (back) { for (let i = 0; i < 13; i++) q.rect(cx - 1 - ((i + step) % 2), hy - 6 + i * 1.6, 3, 2, i % 3 ? navy : cream); return }
      q.poly([[cx - 4.5, hy], [cx + 4.5, hy], [cx + 3.6, hy + 8], [cx - 3.6, hy + 8]], stripes((u, v) => Math.abs(u - cx) * 1.1 + v * 0.8, 99, 4, 1.4))
      q.ellipse(cx, hy + 9, 4, 3, snout); q.set(cx - 3, hy + 8, INK); q.set(cx + 2, hy + 8, INK); q.rect(cx - 2, hy + 10, 4, 1, lit(snout, 1.4))
      q.rect(cx - 1, hy + 12, 2, 3, INK); q.set(cx - 1 + (d ? s : 0), hy + 15, INK)
      for (const e of [-1, 1]) { const x = e < 0 ? cx - 5 : cx + 3; q.rect(x, hy + 1, 2, 3, eye); q.set(e < 0 ? x + 1 : x, hy + 2, INK); q.rect(e < 0 ? x : x - 1, hy, 3, 1, navy) }
      q.rect(cx - 1, hy - 8, 2, 4, navy)
    })
    if (back) { spiral(p, [cx, hy - 6], [cx, hy - 14]); before(p, q => { limb(q, [[cx, y - 5], [cx + s, y + 2]], 2.4, cream); q.poly([[cx - 2 + s, y + 1], [cx + 2 + s, y + 1], [cx + 2 + s * 2, y + 10], [cx + s * 2, y + 12], [cx - 2 + s * 2, y + 9]], navy) }) }
    else before(p, q => spiral(q, [cx, hy - 3], [cx, hy - 15]))
  } },

  /** Red-furred, ash-legged, black-winged, with its tongue out: some wizard's errand imp, and the scroll in its tail is not for you. */
  teferisImp: { w: 58, h: 50, body: 32, paint(p, view, step) {
    const fur = hex('#c8483a'), pale = hex('#ef8f68'), chest = hex('#f3c98a'), mask = hex('#3b2a36'), ash = hex('#9488a4'), claw = hex('#ece4d2'), quill = hex('#3c4353'), sheen = hex('#6b7788'), rat = hex('#6f6a86'), paper = hex('#f7e7b8'), ink = hex('#b4894c'), eye = hex('#ffd23c'), tongue = hex('#f27a8e'), foot = 47, s = legs(step), d = sink(step), lick = step === 3
    const scroll = (p: Pixels, x: number, y: number, dir: number) => before(p, q => {
      bar(q, [x - dir * 3, y - 6], [x + dir * 3, y + 6], 6, paper); bar(q, [x - dir * 3 + 1, y - 5], [x + dir * 3 + 1, y + 7], 2, lit(paper, 0.82))
      q.ellipse(x - dir * 3, y - 6, 3.2, 1.8, lit(paper, 1.4)); q.ellipse(x - dir * 3, y - 6, 1.4, 0.8, ink); for (let i = 0; i < 3; i++) q.line(x - dir * 2 - 1 + i * dir, y - 2 + i * 2, x - dir * 2 + 1 + i * dir, y - 2 + i * 2, ink)
      bar(q, [x - 4, y + 2], [x + 4, y - 1], 2.4, rat); bar(q, [x - 3, y + 5], [x + 5, y + 2], 2, lit(rat, 0.8))
    })
    const paw = (p: Pixels, x: number, y: number, f: RGB, side: boolean) => { p.rect(x - 2, y - 1, side ? 6 : 5, 2, f); for (let i = 0; i < 3; i++) p.rect(x - 2 + (side ? 2 : 0) + i * 2, y + 1, 1, 1, claw) }
    const wing = (p: Pixels, x: number, y: number, tip: Pt, k: number) => {
      const [u, v] = tip, n = Math.hypot(u, v), a = -v / n, b = u / n, low = b < 0 ? -1 : 1
      for (let i = 4; i >= 0; i--) { const t = 1 - i * 0.15; bar(p, [x + a * low * i * 1.6, y + b * low * i * 1.6], [x + u * t + a * low * i * 2.2, y + v * t + b * low * i * 2.2], 3.4, lit(i % 2 ? quill : lit(quill, 1.18), k), 1) }
      limb(p, [[x, y], [x + u * 0.45, y + v * 0.45]], 4, lit(sheen, k))
    }
    if (view === 'side') {
      const cx = 25, y = foot - 15 + d, flap = step === 1 ? -9 : step === 3 ? 3 : -3
      // The rat's tail out of a fox's brush, and what it carries.
      limb(p, [[cx - 11, y - 1], [cx - 16, y - 3], [cx - 18 + d, y - 10], [cx - 15 + d, y - 16]], 2.6, rat); scroll(p, cx - 15 + d, y - 20 + d, 1)
      p.poly([[cx - 8, y - 5], [cx - 15, y], [cx - 18, y + 4 + s], [cx - 13, y + 4], [cx - 8, y + 4]], fur); p.line(cx - 12, y + 1, cx - 16, y + 3 + s, pale)
      wing(p, cx + 5, y - 5, [-15, flap - 7], 0.72)
      const leg = (x: number, k: number, far: boolean, hind: boolean) => {
        const t = far ? 0.72 : 1, lift = k > 0 ? 2 : 0, kx = x + k * 2 + (hind ? 2 : -1), fx = x + k * 4
        limb(p, [[x, y + 1], [kx, y + 6]], hind ? 6 : 5, lit(fur, t)); limb(p, [[kx, y + 7], [hind ? fx - 2 : fx, y + 11 - lift], [fx, foot - 2 - lift]], 2.8, lit(ash, t)); paw(p, fx, foot - 1 - lift, lit(ash, t), true)
      }
      leg(cx + 8, s, true, false); leg(cx - 5, -s, true, true)
      p.poly([[cx - 12, y - 1], [cx - 8, y - 6], [cx + 4, y - 6], [cx + 12, y - 6], [cx + 13, y + 3], [cx + 7, y + 7], [cx + 2, y + 4], [cx - 5, y + 4], [cx - 11, y + 4]], ball(fur, cx, y - 1, 13, 8))
      for (let i = 0; i < 5; i++) p.line(cx - 6 + i * 3, y + 3, cx - 7 + i * 3, y + 6 - (i + step) % 2, i % 2 ? pale : fur, 2)
      leg(cx - 8, s, false, true); leg(cx + 6, -s, false, false)
      const hx = cx + 16, hy = y - 12
      before(p, q => {
        q.poly([[hx - 5, hy + 1], [hx + 4, hy + 3], [hx + 3, hy + 9], [hx, hy + 14], [hx - 3, hy + 11], [hx - 8, hy + 10]], fur); q.poly([[hx, hy + 5], [hx + 4, hy + 5], [hx + 2, hy + 12], [hx, hy + 15], [hx - 1, hy + 9]], chest)
        q.poly([[hx - 5, hy - 2], [hx - 9, hy - 11], [hx - 7, hy - 13], [hx, hy - 5]], fur); q.poly([[hx - 5, hy - 3], [hx - 7, hy - 10], [hx - 2, hy - 5]], tongue); q.line(hx - 9, hy - 11, hx - 11, hy - 15, INK)
        orb(q, hx, hy, 6.6, 6, fur); q.poly([[hx - 6, hy + 2], [hx - 1, hy + 4], [hx - 3, hy + 8], [hx - 5, hy + 6], [hx - 8, hy + 7]], pale)
        q.poly([[hx + 1, hy - 3], [hx + 5, hy - 2], [hx + 9, hy + 1], [hx + 9, hy + 3], [hx + 5, hy + 5], [hx + 1, hy + 3]], mask); q.rect(hx + 8, hy, 2, 2, INK)
        q.rect(hx + 1, hy - 3, 4, 4, eye); q.rect(hx + 3, hy - 2, 1, 2, INK); q.line(hx, hy - 4, hx + 4, hy - 4, mask)
        q.rect(hx + 5, hy + 4, 1, 2, WHITE); q.poly([[hx + 6, hy + 4], [hx + 9, hy + 4], [hx + (lick ? 11 : 9), hy + (lick ? 3 : 8)], [hx + (lick ? 9 : 7), hy + (lick ? 6 : 8)]], tongue)
      })
      before(p, q => wing(q, cx + 7, y - 4, [-19, flap], 1))
      return
    }
    const cx = 29, back = view === 'back', y = foot - 15 + d, flap = step === 1 ? 8 : step === 3 ? -3 : 2
    const tail = () => { limb(p, [[cx + 2, y + 1], [cx + 9, y + 2], [cx + 14, y - 3], [cx + 14 + s, y - 11]], 2.6, rat); scroll(p, cx + 15 + s, y - 15, -1) }
    if (!back) { tail(); for (const e of [-1, 1]) wing(p, cx + e * 5, y - 4, [e * 17, -5 - flap], e < 0 ? 1 : 0.8) }
    for (const e of [-1, 1]) { const lift = s * e > 0 ? 3 : 0; limb(p, [[cx + e * 5, y + 1], [cx + e * 6, y + 6]], 6, lit(fur, e < 0 ? 1 : 0.8)); limb(p, [[cx + e * 6, y + 7], [cx + e * 5.5, foot - 2 - lift]], 3, lit(ash, e < 0 ? 1 : 0.8)); paw(p, cx + e * 6, foot - 1 - lift, lit(ash, e < 0 ? 1 : 0.8), false) }
    orb(p, cx, y, 8, 7, fur)
    if (!back) { p.poly([[cx - 5, y - 5], [cx + 5, y - 5], [cx + 3, y + 3], [cx, y + 8], [cx - 3, y + 3]], chest); for (const e of [-1, 1]) p.line(cx + e * 2, y, cx + e * 1, y + 4, lit(chest, 0.8)) }
    const hx = back ? cx : cx - 1, hy = y - 12
    before(p, q => {
      for (const e of [-1, 1]) { const f = e < 0 ? fur : lit(fur, 0.8); q.poly([[hx + e * 2, hy - 4], [hx + e * 10, hy - 13], [hx + e * 11, hy - 11], [hx + e * 7, hy + 1]], f); if (!back) q.poly([[hx + e * 4, hy - 4], [hx + e * 9, hy - 10], [hx + e * 6, hy - 1]], tongue); q.line(hx + e * 10 - 0.5, hy - 12, hx + e * 12 - 0.5, hy - 15, INK) }
      orb(q, hx, hy, 7.6, 6.4, fur)
      if (back) { for (let i = 0; i < 4; i++) q.line(hx - 4 + i * 2.6, hy - 3, hx - 4 + i * 2.6, hy + 2 + (i % 2), lit(fur, i % 2 ? 1.25 : 0.75)); return }
      for (const e of [-1, 1]) q.poly([[hx + e * 5, hy], [hx + e * 10, hy + 4], [hx + e * 7, hy + 5], [hx + e * 7, hy + 8], [hx + e * 3, hy + 7]], pale)
      q.poly([[hx - 6, hy - 3], [hx - 1, hy - 1], [hx + 1, hy - 1], [hx + 6, hy - 3], [hx + 6, hy + 2], [hx + 3, hy + 6], [hx - 3, hy + 6], [hx - 6, hy + 2]], mask)
      for (const e of [-1, 1]) { q.rect(e < 0 ? hx - 6 : hx + 2, hy - 2, 4, 4, eye); q.rect(e < 0 ? hx - 4 : hx + 3, hy - 1, 1, 2, INK) }
      q.rect(hx - 1, hy + 1, 2, 2, lit(mask, 1.5)); q.rect(hx - 3, hy + 4, 1, 2, WHITE); q.rect(hx + 2, hy + 4, 1, 2, WHITE)
      const t = lick ? 3 : step === 1 ? -1 : 0; q.poly([[hx - 1.5, hy + 4], [hx + 1.5, hy + 4], [hx + 2 + t, hy + 8], [hx + t, hy + 10], [hx - 2 + t, hy + 8]], tongue); q.set(hx + t * 0.5, hy + 6, lit(tongue, 0.75))
    })
    if (back) { for (const e of [-1, 1]) before(p, q => wing(q, cx + e * 3, y - 4, [e * 18, -3 - flap], e < 0 ? 0.85 : 1)); before(p, q => { q.poly([[cx - 3, y - 1], [cx + 3, y - 1], [cx + 3 + s, y + 8], [cx + s, y + 11], [cx - 3 + s, y + 8]], fur); q.line(cx, y + 2, cx + s, y + 9, pale) }); tail() }
  } },

  /** Shaved but for a topknot, in lilac breeches and a flying sash: he never stands, he tumbles over a little whirlwind and finds it all very funny. */
  freneticEfreet: { w: 54, h: 58, body: 36, flies: true, glow: 0.06, spark(p, _view, step) {
    // Where he was a moment ago, and may be in another.
    const at: Pt[][] = [[[6, 12], [46, 30]], [[47, 10], [8, 34]], [[5, 26], [44, 8]], [[48, 26], [10, 8]]]
    at[step].forEach(([x, y], i) => { const c = i ? hex('#c9b6ff') : hex('#8ff0e0'), n = i ? 1 : 2; p.rect(x - n, y, n * 2 + 1, 1, c); p.rect(x, y - n, 1, n * 2 + 1, c); p.set(x, y, WHITE) })
  }, paint(p, view, step) {
    const skin = hex('#eaa55c'), glint = hex('#ffd08a'), dusk = hex('#b9713a'), lilac = hex('#b7a2e6'), crease = hex('#8a74c4'), hair = hex('#3a2f3c'), air = hex('#dff3ee'), teal = hex('#8fd6cc'), side = view === 'side', back = view === 'back', cx = 27
    const a = side ? [0.75, 0.25, -0.5, 0.1][step] : [-0.8, -0.12, 0.8, 0.12][step], ox = cx - Math.sin(a) * 5, oy = side ? 27 : 26, cos = Math.cos(a), sin = Math.sin(a)
    const at = (u: number, v: number): Pt => [ox + u * cos - v * sin, oy + u * sin + v * cos]
    // The whirl he rides on.
    for (let i = 0; i < 4; i++) { const rx = [11, 8.5, 6, 3.5][i], y = 43 + i * 3.6, x = cx + [1, -1, 1, 0][(i + step) % 4]; for (let t = 0; t < 40; t++) { const w = (t / 40) * Math.PI * 2; if (mod(t + step * 10 + i * 9, 40) < 29) p.rect(x + Math.cos(w) * rx - 1, y + Math.sin(w) * rx * 0.24, 2, 2, Math.sin(w) > 0 ? air : teal) } }
    const arm = (shoulder: Pt, elbow: Pt, hand: Pt, far: boolean) => { const f = far ? dusk : skin; limb(p, [at(...shoulder), at(...elbow), at(...hand)], 3.4, f); const h = at(...hand), k = at((elbow[0] + hand[0] * 2) / 3, (elbow[1] + hand[1] * 2) / 3); p.ellipse(k[0], k[1], 1.9, 1.9, GOLD); p.ellipse(h[0], h[1], 2.1, 2.1, far ? skin : glint) }
    const leg = (hip: Pt, knee: Pt, foot: Pt, far: boolean) => {
      const f = far ? crease : lilac, k = at(...knee), t = at(...foot), h = at(...hip); limb(p, [h, k], 7.4, f); bar(p, k, t, 7.4, f, 4.6)
      p.line((h[0] + k[0]) / 2, (h[1] + k[1]) / 2, k[0], k[1], far ? lilac : crease); const n = Math.hypot(t[0] - k[0], t[1] - k[1]) || 1; limb(p, [t, [t[0] + (t[0] - k[0]) / n * 2, t[1] + (t[1] - k[1]) / n * 2]], 3.2, far ? dusk : skin); const e = at(foot[0] + (side ? 3 : foot[0] < 0 ? -2 : 2), foot[1] + 2.5); p.ellipse(e[0], e[1], 2, 1.6, far ? dusk : skin)
    }
    const sash = () => { const w = [3, -2, -3, 2][step], g: Pt[] = side ? [[-3, 2], [-9, 0 + w], [-14, -4 + w], [-18, -3 - w]] : back ? [[2, 2], [8, 5 + w], [14, 2], [19, -2 - w]] : [[-3, 2], [-9, 5 + w], [-14, 2], [-19, -2 - w]]; limb(p, g.map(q => at(...q)), 3.2, GOLD); const e = at(...g[2]), t = at(...g[3]); p.line(e[0], e[1], t[0], t[1], lit(GOLD, 1.4)) }
    const head = () => before(p, q => {
      const h = at(side ? 1 : 0, -14), lock = [2, -3, -2, 3][step], line = (us: Pt[], w: number, f: RGB) => limb(q, us.map(u => at(...u)), w, f)
      line([[side ? -2 : 0, -19], [side ? -5 : lock, -22], [side ? -10 : lock * 2.4, -21 + Math.abs(lock)], [side ? -13 : lock * 3.2, -17 + lock]], 2.6, hair)
      if (!side) for (const e of [-1, 1]) { const c = at(e * 5.6, -13); q.ellipse(c[0], c[1], 1.5, 2, dusk) }
      orb(q, h[0], h[1], 5.8, 6, skin); const shine = at(-2, -17.5); q.rect(shine[0] - 1, shine[1], 2, 1, lit(glint, 1.5)); const knot = at(side ? -2 : 0, -19.5); q.ellipse(knot[0], knot[1], 2.4, 1.8, hair); const tie = at(side ? -1.5 : 0, -18); q.rect(tie[0] - 1, tie[1], 2, 1, GOLD)
      if (back) { const n = at(0, -10); q.rect(n[0] - 2, n[1], 4, 1, dusk); return }
      const dot = (u: number, v: number, f: RGB, w = 1, t = 1) => { const c = at(u, v); q.rect(c[0] - w / 2, c[1] - t / 2, w, t, f) }
      if (side) { const n = at(6.6, -12.5); q.ellipse(n[0], n[1], 1.6, 1.6, skin); dot(4, -14, INK, 1, 2); dot(3.4, -16, hair, 3, 1); dot(4.6, -10, WHITE, 3, 1); dot(4.4, -9, hair, 2, 1); const ear = at(-1, -13); q.ellipse(ear[0], ear[1], 1.4, 1.8, dusk); const ring = at(-1, -11); q.set(ring[0], ring[1], GOLD); return }
      for (const e of [-1, 1]) { dot(e * 2.6, -13.5, INK, 2, 2); dot(e * 3, -16, hair, 3, 1) }
      for (let u = -2.5; u <= 2.5; u += 0.5) { dot(u, -10.6, WHITE); if (Math.abs(u) < 2) dot(u, -9.6, hex('#a03a3a')) } const chin = at(0, -7.6); q.rect(chin[0] - 1, chin[1], 2, 2, hair)
    })
    if (side) {
      const pose: Pt[][] = [[[10, -9], [13, -15], [3, 10], [-1, 16]], [[7, -6], [12, -3], [8, 7], [4, 14]], [[7, -5], [13, -8], [8, 8], [12, 13]], [[-5, -4], [-9, -9], [1, 9], [-5, 13]]]
      const [e, h, k, f] = pose[step], [e2, h2, k2, f2] = pose[(step + 2) % 4]
      arm([0, -7], [e2[0] - 2, e2[1]], [h2[0] - 3, h2[1]], true); leg([0, 4], k2, f2, true); sash(); leg([0, 4], k, f, false)
      p.poly([at(-4, -8), at(2, -9), at(4.4, -5), at(3, 3), at(-3.4, 3)], ball(skin, ox, oy - 4, 6, 8)); bar(p, at(-4, 2.5), at(4, 2.5), 3.4, GOLD); head(); before(p, q => { const at2 = [at(0, -7), at(...e), at(...h)]; limb(q, at2, 3.4, skin); q.ellipse(at2[2][0], at2[2][1], 2.1, 2.1, glint); const w = at((e[0] + h[0] * 2) / 3, (e[1] + h[1] * 2) / 3); q.ellipse(w[0], w[1], 1.9, 1.9, GOLD) })
      return
    }
    // One hand behind his head and the other flung up, as painted; then the other way about.
    const m = step === 2 ? -1 : 1, o = back ? -1 : 1, wide = step % 2, k = legs(step)
    const L = (u: number, v: number): Pt => [u * m, v]
    if (!wide) { arm(L(6, -7), L(11, -12), L(12, -18), false); arm(L(-6, -7), L(-11, -11), L(-5, -16), true); if (!back) sash(); leg(L(3, 5), L(9, 7), L(12, 13), true); leg(L(-3, 5), L(-5, 11), L(1, 15), false) }
    else { arm([6, -7], [12, -7 - k * 2], [16, -10 - k * 4], false); arm([-6, -7], [-12, -7 + k * 2], [-16, -10 + k * 4], false); if (!back) sash(); leg([3, 5], [7, k > 0 ? 8 : 10], [k > 0 ? 3 : 8, k > 0 ? 13 : 16], k * o > 0); leg([-3, 5], [-7, k > 0 ? 10 : 8], [k > 0 ? -8 : -3, k > 0 ? 16 : 13], k * o < 0) }
    p.poly([at(-6.5, -8.5), at(6.5, -8.5), at(4.4, 3), at(-4.4, 3)], ball(skin, ox, oy - 4, 8, 8)); bar(p, at(-5, 2.8), at(5, 2.8), 3.6, GOLD)
    if (back) { p.line(...at(0, -6), ...at(0, 0), dusk); sash() } else { p.line(...at(-3.5, -4), ...at(-1, -3.5), dusk); p.line(...at(1, -3.5), ...at(3.5, -4), dusk); const n = at(0, 0); p.set(n[0], n[1], dusk) }
    head()
  } },

  /** Night with a face: a horned skull too wide for its mantle, long pale teeth, and for one eye an ammonite that never stops turning. */
  spiritOfTheNight: { w: 80, h: 68, body: 43, flies: true, glow: 0.14, spark(p, view, step) {
    const y = sink(step), side = view === 'side'
    for (let i = 0; i < 7; i++) { const x = [5, 72, 12, 66, 3, 76, 60][i] + (step % 2), v = [58, 60, 50, 46, 30, 34, 64][i] - mod(step + i, 4) * 3, c = i % 2 ? hex('#b7c85a') : hex('#c58fb4'); if (!p.solid(x, v)) { p.set(x, v, c); if (i % 3 === 0) p.set(x + 1, v, c) } }
    if (view === 'back') return
    if (!side) { p.poly([[43, 17 + y], [52, 13 + y], [51, 17 + y], [46, 19 + y]], hex('#e8f06a')); p.rect(47, 15 + y, 1, 3, INK) }
  }, paint(p, view, step) {
    const night = hex('#2a2138'), deep = hex('#191322'), plum = hex('#4b3557'), vein = hex('#a86f92'), rose = hex('#d79cb4'), pine = hex('#2f3b30'), moss = hex('#71893f'), bone = hex('#e9ddd3'), shell = hex('#e3b9ae'), groove = hex('#8a5a5e'), d = sink(step), up = step === 1 ? 4 : step === 3 ? -4 : 0, back = view === 'back', cx = 40
    /** Folds that run together at the foot of it, with moss grown over some. */
    const mossy = (f: RGB, much: number, ox = cx): Fill => (x, y) => { const w = Math.atan2(Math.abs(x - ox), 66 - y) * 9, k = Math.floor(w), grown = Math.sin(x * 1.3 + k * 2) + Math.sin(y * 0.9 + x * 0.4) + Math.sin(k * 1.7); return grown > 2.2 - much ? lit(moss, k % 2 ? 1 : 0.78) : lit(f, w - k < 0.22 ? 0.6 : k % 2 ? 1.16 : 0.9) }
    const ammonite = (p: Pixels, x: number, y: number, k: number, turn: number, t = 1) => {
      p.ellipse(x, y, k, k, lit(shell, t)); p.ellipse(x - k * 0.2, y - k * 0.25, k * 0.65, k * 0.6, lit(shell, 1.3 * t))
      for (let i = 0; i < 46; i++) { const w = i * 0.28 + turn * Math.PI / 2, q = k * 0.96 * (1 - i / 50); p.set(x + Math.cos(w) * q, y + Math.sin(w) * q, lit(i % 5 === 0 ? bone : groove, t)) }
      p.set(x, y, INK)
    }
    /** One great fold of the mantle, from the foot of it out to a clawed tip, with others lying in it. */
    const fold = (dir: number, tip: Pt, f: Fill, rib: RGB, t = 1) => {
      const [u, v] = tip, at = (a: number, b: number): Pt => [cx + dir * a, b]
      p.poly([at(-2, 60), at(9, 56), at(u * 0.52, 53 + (v - 20) * 0.3), at(u * 0.66, 47 + (v - 20) * 0.4), at(u * 0.82, 45 + (v - 20) * 0.6), at(u * 0.9, 36 + (v - 20) * 0.8), at(u, v), at(u * 0.72, v + 5), at(12, 20 + d), at(0, 24)], f)
      for (let i = 0; i < 4; i++) { const g = 0.3 + i * 0.2, a = at(3 + i, 57 - i * 3), m = at(u * g * 0.62 + 4, 43 - i * 3 + (v - 20) * 0.3), e = at(u * (0.5 + i * 0.14), 45 - i * 8 + (v - 20) * (0.4 + i * 0.15)); p.line(...a, ...m, lit(rib, (i % 2 ? 0.75 : 1) * t), 2); p.line(...m, ...e, lit(rib, (i % 2 ? 0.6 : 0.85) * t)) }
      bar(p, at(u, v + 1), at(u + 3, v - 5), 3, lit(bone, t * 0.85), 1)
    }
    const wisps = (w: number, x0 = cx) => { for (let i = -3; i <= 3; i++) { const x = x0 + i * w, l = 67 - Math.abs(i) * 2.6 - ((i + step + 4) % 2) * 2; p.poly([[x - w * 0.7, 52], [x + w * 0.7, 52], [x + [0, 2, 0, -2][(step + i + 8) % 4], l]], i % 2 ? night : deep) } }
    if (view === 'side') {
      const hx = 48, hy = 19 + d, wing = (k: number, t: number) => {
        const tip: Pt = [12 + (1 - k) * 8, 17 - up * k - (1 - k) * 5]; p.poly([[hx - 2, 24], tip, [tip[0] + 1, 34 - up * 0.5], [tip[0] + 6, 32 - up * 0.4], [tip[0] + 8, 45], [tip[0] + 14, 43], [32, 57], [48, 52]], mossy(lit(k < 1 ? pine : plum, t), k < 1 ? 0.8 : 0, 52)); for (let i = 0; i < 4; i++) p.line(hx - 4, 27 + i * 5, tip[0] + 5 + i * 5, tip[1] + 6 + i * 9, lit(i % 2 ? rose : vein, t * 0.8), i % 2 ? 1 : 2); bar(p, [tip[0] + 1, tip[1] + 2], [tip[0] - 3, tip[1] - 4], 3, lit(bone, t * 0.85), 1)
      }
      wing(0.5, 0.75); wisps(3.6, 43)
      p.poly([[hx - 12, 22 + d], [hx + 6, 24 + d], [hx + 8, 38], [hx + 3, 54], [hx - 18, 56], [hx - 18, 38]], (x, y) => (mod(x + y * 0.4, 7) < 2 ? night : deep)); wing(1, 1)
      before(p, q => {
        // Horns, one behind and one before; the long jaw hangs.
        const j = step === 1 ? 3 : step === 3 ? 1 : 0
        q.poly([[hx - 6, hy - 8], [hx - 20, hy - 11], [hx - 28, hy - 6], [hx - 19, hy - 6], [hx - 8, hy + 1]], night); q.line(hx - 20, hy - 10, hx - 8, hy - 6, vein)
        q.poly([[hx + 4, hy - 9], [hx + 14, hy - 11], [hx + 22, hy - 16], [hx + 17, hy - 7], [hx + 8, hy - 2]], lit(night, 1.12)); q.line(hx + 8, hy - 8, hx + 17, hy - 11, moss)
        q.poly([[hx - 4, hy + 10], [hx + 9, hy + 14 + j], [hx + 12, hy + 21 + j], [hx + 5, hy + 24 + j], [hx - 4, hy + 17]], night); for (let i = 0; i < 4; i++) q.rect(hx + 4 + i * 2, hy + 15 + j + (i % 2), 1, 4, bone)
        q.poly([[hx - 9, hy - 7], [hx - 2, hy - 12], [hx + 7, hy - 11], [hx + 12, hy - 4], [hx + 13, hy + 5], [hx + 11, hy + 11], [hx + 2, hy + 12], [hx - 5, hy + 12], [hx - 10, hy + 3]], ball(plum, hx, hy, 14, 14)); q.line(hx - 6, hy - 6, hx - 2, hy - 9, vein); q.line(hx - 7, hy + 4, hx - 3, hy + 9, vein); q.rect(hx + 11, hy + 3, 2, 3, INK)
        for (let i = 0; i < 5; i++) q.rect(hx + 2 + i * 2, hy + 8 + (i % 2), 1, 7 - (i % 3), i % 2 ? bone : rose)
        q.ellipse(hx + 4, hy - 2, 6.6, 6.6, deep); ammonite(q, hx + 4, hy - 2, 5.6, step)
      })
      return
    }
    const e = back ? -1 : 1
    fold(-1, [33, 20 - up], back ? mossy(pine, 0.8) : mossy(plum, 0), back ? moss : vein); fold(1, [33, 20 - up], back ? mossy(plum, 0) : mossy(pine, 0.8), back ? vein : moss, 0.9)
    wisps(4.6)
    p.poly([[cx - 13, 20 + d], [cx + 13, 20 + d], [cx + 11, 40], [cx + 6, 55], [cx - 6, 55], [cx - 11, 40]], (x, y) => (mod(Math.abs(x - cx) - y * 0.35, 6) < 2 ? night : deep))
    if (back) for (let i = 0; i < 5; i++) { p.poly([[cx - 3, 32 + i * 5], [cx, 28 + i * 5], [cx + 3, 32 + i * 5]], lit(vein, 0.8)) }
    const hy = 18 + d, j = step === 1 ? 3 : step === 3 ? 1 : 0
    before(p, q => {
      for (const g of [-1, 1]) { const f = g * e < 0 ? night : lit(pine, 0.8); q.poly([[cx + g * 6, hy - 11], [cx + g * 17, hy - 9], [cx + g * 25, hy - 11], [cx + g * 32, hy - 17], [cx + g * 28, hy - 6], [cx + g * 19, hy - 2], [cx + g * 9, hy - 1]], f); q.line(cx + g * 12, hy - 8, cx + g * 25, hy - 9, g * e < 0 ? vein : moss) }
      if (!back) { q.poly([[cx - 7, hy + 12 + j], [cx + 7, hy + 12 + j], [cx + 5, hy + 22 + j], [cx, hy + 25 + j], [cx - 5, hy + 22 + j]], night); for (let i = -2; i <= 2; i++) q.rect(cx + i * 2.4 - 0.5, hy + 15 + j + Math.abs(i % 2), 1, 5, i > 0 ? lit(bone, 0.82) : bone) }
      const half = (x: number, y: number): RGB => { const g = (x - cx) * e, f = g < -1 + mod(y * 3, 3) ? plum : hex('#3f4d38'); return y < hy - 6 ? lit(f, 1.2) : y > hy + 5 ? lit(f, 0.78) : mod(x * 5 + y * 7, 13) < 2 ? (g < 0 ? vein : moss) : f }
      q.poly([[cx - 12, hy - 9], [cx - 6, hy - 12], [cx, hy - 10], [cx + 6, hy - 12], [cx + 12, hy - 9], [cx + 14, hy], [cx + 10, hy + 9], [cx + 6, hy + 14], [cx - 6, hy + 14], [cx - 10, hy + 9], [cx - 14, hy]], half)
      if (back) { q.line(cx, hy - 9, cx, hy + 12, deep, 1); ammonite(q, cx + 6, hy + 3, 3.4, 1, 0.7); ammonite(q, cx - 7, hy - 3, 2.4, 2, 0.7); return }
      q.poly([[cx - 2, hy + 6], [cx - 1, hy + 1], [cx, hy + 6]], INK); q.poly([[cx + 1, hy + 6], [cx + 2, hy + 1], [cx + 3, hy + 6]], INK)
      // The teeth: too many, too long.
      q.rect(cx - 7, hy + 8, 14, 2, deep); for (let i = 0; i < 7; i++) { const l = [5, 8, 9, 7, 9, 7, 5][i]; q.rect(cx - 7 + i * 2, hy + 8, 1, l, i === 4 ? rose : i > 4 ? lit(bone, 0.82) : bone) }
      q.ellipse(cx - 7.5, hy - 2, 6.8, 6.6, deep); ammonite(q, cx - 7.5, hy - 2, 5.8, step)
      q.poly([[cx + 1, hy], [cx + 13, hy - 7], [cx + 12, hy], [cx + 6, hy + 3]], deep)
    })
  } },

  /** A great ball of twigs and bristles that scuttles on two little fists, with a small worried face at the bottom of it. */
  brushwagg: { w: 50, h: 44, body: 31, paint(p, view, step) {
    const bark = hex('#4a3420'), dark = hex('#2e2016'), twig = hex('#7d5a2c'), straw = hex('#b69640'), green = hex('#7c8a34'), hide = hex('#d2ad42'), muzzle = hex('#e08e55'), claw = hex('#f6eccb'), blue = hex('#7fb4d8'), foot = 41, s = legs(step), d = sink(step), side = view === 'side', cx = side ? 23 : 25, y = foot - 18 + d, rx = 18, ry = 17
    const turn = side ? step * Math.PI / 12 : 0
    // Quills all about, which rustle; from the side the whole thicket rolls as it goes.
    for (let i = 0; i < 48; i++) { const w = (i / 48) * Math.PI * 2 + turn, l = 1 + mod(i * 5 + (side ? 0 : step % 2) * 3, 4) * 0.8, a = w + (i % 2 ? 0.1 : -0.08); if (Math.sin(w) > 0.86) continue; p.line(cx + Math.cos(w) * (rx - 2), y + Math.sin(w) * (ry - 2), cx + Math.cos(a) * (rx + l), y + Math.sin(a) * (ry + l), i % 3 ? twig : i % 2 ? straw : dark) }
    p.ellipse(cx, y, rx, ry, ball(bark, cx, y, rx, ry))
    for (let i = 0; i < 84; i++) {
      // Six wedges alike, so that a twelfth of a turn, twice, brings it round to where it was.
      const wedge = Math.floor(i / 14), k = i % 14, q = Math.pow((k + 0.2) / 14.2, 0.62), w = (wedge + mod(k * 0.618, 1)) * Math.PI / 3 + turn, x0 = Math.cos(w) * q * (rx - 1), y0 = Math.sin(w) * q * (ry - 1), g = w + [0.5, 1.5, 2.3, -1.2, 1.9][k % 5] + (side ? 0 : (step % 2) * 0.12), l = 5 + (k % 3), x1 = x0 + Math.cos(g) * l, y1 = y0 + Math.sin(g) * l * 0.9
      if (Math.hypot(x1 / rx, y1 / ry) > 1.02) continue
      const shade = (x0 / rx) * 0.5 + (y0 / ry) * 0.8, f = k % 5 === 0 ? green : k % 3 === 0 ? straw : k % 2 ? twig : dark
      p.line(cx + x0, y + y0, cx + x1, y + y1, lit(f, shade < -0.35 ? 1.2 : shade > 0.4 ? 0.7 : 1))
    }
    const fist = (p: Pixels, x: number, lift: number, t = 1) => { orb(p, x, foot - 2 - lift, 3.6, 3, lit(hide, t)); for (let i = 0; i < 3; i++) p.rect(x - 3 + i * 2 + (side ? 1 : 0), foot - lift, 1, 2, claw) }
    if (view === 'back') { for (const e of [-1, 1]) before(p, q => fist(q, cx + e * 7, s * e > 0 ? 2 : 0, 0.8)); before(p, q => { q.poly([[cx - 11, y - 7], [cx - 6, y - 10], [cx - 4, y - 6], [cx - 8, y - 4]], hex('#9cc048')); q.line(cx - 10, y - 6, cx - 5, y - 7, green) }); return }
    if (side) {
      before(p, q => fist(q, cx - 7 - s * 2, s > 0 ? 0 : 1, 0.8))
      const hx = cx + 13, hy = y + 6
      before(p, q => {
        q.poly([[hx - 6, hy - 3], [hx - 5, hy - 9], [hx - 1, hy - 5]], hide); q.set(hx - 4, hy - 6, muzzle); orb(q, hx, hy, 6.4, 5.6, hide); q.poly([[hx + 2, hy - 2], [hx + 7, hy], [hx + 8, hy + 3], [hx + 5, hy + 5], [hx, hy + 5]], muzzle); q.rect(hx + 6, hy - 1, 2, 2, INK)
        q.ellipse(hx + 1.5, hy - 2, 2.6, 2.6, WHITE); q.rect(hx + 2, hy - 3, 2, 2, blue); q.rect(hx + (d ? 1 : 2) + 0.5, hy - 3 + (d ? 1 : 0), 1, 2, INK); q.line(hx + 2, hy + 4, hx + 6, hy + 4, INK); q.rect(hx + 5, hy + 4, 2, 3, WHITE)
      })
      before(p, q => fist(q, cx + 7 + s * 3, s < 0 ? 2 : 0))
      return
    }
    const hy = y + 6, look = step === 1 ? 1 : step === 3 ? -1 : 0
    before(p, q => {
      for (const e of [-1, 1]) { q.poly([[cx + e * 3, hy - 5], [cx + e * 9, hy - 10], [cx + e * 9, hy - 6], [cx + e * 7, hy - 2]], e < 0 ? hide : lit(hide, 0.8)); q.line(cx + e * 6 - 0.5, hy - 6, cx + e * 8 - 0.5, hy - 8, muzzle) }
      orb(q, cx, hy, 8, 6.6, hide); q.ellipse(cx, hy + 4, 4.6, 3.4, muzzle); q.rect(cx - 1.5, hy + 1, 3, 2, INK); q.line(cx - 3, hy + 5, cx + 2, hy + 5, INK); q.rect(cx - 2, hy + 5, 2, 3, WHITE); q.rect(cx, hy + 5, 2, 3, lit(WHITE, 0.86)); q.rect(cx - 0.5, hy + 5, 1, 3, hex('#c9b9a0'))
      for (const e of [-1, 1]) { const x = cx + e * 4; q.ellipse(x, hy - 1, 2.9, 2.9, WHITE); q.rect(x - 1 + look, hy - 2, 2, 2, blue); q.rect(x - (e < 0 ? 0 : 1) + look, hy - 2, 1, 2, INK) }
      q.line(cx - 6, hy - 4, cx - 3, hy - 6, bark); q.line(cx + 2, hy - 6, cx + 5, hy - 4, bark)
    })
    for (const e of [-1, 1]) before(p, q => fist(q, cx + e * 11, s * e > 0 ? 3 : 0, e < 0 ? 1 : 0.85))
  } },
} satisfies Record<string, Beast>
