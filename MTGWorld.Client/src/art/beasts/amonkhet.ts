import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which may taper. */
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
const at = ([ax, ay]: Pt, [bx, by]: Pt, t: number): Pt => [ax + (bx - ax) * t, ay + (by - ay) * t]
/** A flat ring of beaten gold in many little plates; `has` says where there is any, by how far it is from the middle, -1 to 1 each way. */
const collar = (p: Pixels, cx: number, cy: number, rx: number, ry: number, band: number, inlay: RGB, has: (u: number, v: number) => boolean) => {
  const pale = hex('#ffe9a0'), dim = hex('#a8782a')
  for (let y = Math.floor(cy - ry); y <= cy + ry; y++) for (let x = Math.floor(cx - rx); x <= cx + rx; x++) {
    const u = (x + 0.5 - cx) / rx, v = (y + 0.5 - cy) / ry, r = Math.hypot(u, v), a = Math.atan2(v, u) + Math.PI
    if (r > 1 || r < 1 - band || !has(u, v)) continue
    const k = (r - 1 + band) / band
    p.set(x, y, k > 0.72 ? (u + v < 0.2 ? pale : GOLD) : k < 0.22 ? dim : Math.floor(a * 5.1) % 2 ? inlay : GOLD)
  }
}

/** Amonkhet. */
export const AMONKHET = {
  /** A goddess as tall as a gate with the golden head of a jackal in a great golden ring: black veils that blow behind her, a breastplate of gold, one hand held out to her children and a two-pronged spear in the other. */
  hazoretTheFervent: { w: 78, h: 84, body: 46, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 34 : back ? 39 : 39, foot = 82, s = legs(step), d = sink(step), top = 35 + d, hip = top + 17, X = (u: number) => cx + e * u
    const skin = hex('#7a4634'), veil = hex('#3a3044'), dark = hex('#251e30'), gown = hex('#8d7f8e'), fold = hex('#5f5266'), wine = hex('#8c2f3c'), deep = hex('#a06c1e'), pale = hex('#ffe9a0'), wind = [0, 2, 3, 1][step % 4]
    const spear = (q: Pixels, x: number, y: number) => {
      const a: Pt = [x - e * 2, y - 19], b: Pt = [x + e * 3, y + 25]; bar(q, a, b, 2.4, (_, v) => (v > y - 5 && v < y + 6 ? hex('#5a3320') : v % 7 < 1 ? deep : GOLD))
      q.ellipse(b[0], b[1], 3.4, 2.4, GOLD); q.rect(b[0] - 1, b[1] - 1, 2, 1, dark)
      for (const u of [-1, 1]) { q.line(a[0], a[1], a[0] + u * 4, a[1] - 2, GOLD, 2); q.line(a[0] + u * 4, a[1] - 2, a[0] + u * 5, a[1] - 7, hex('#4a4250'), 2); q.set(a[0] + u * 5 + (u > 0 ? 1 : 0), a[1] - 8, hex('#8a8296')) }
      q.rect(a[0] - 1, a[1], 4, 2, pale)
    }
    const arm = (q: Pixels, j: Pt[], t: number) => { limb(q, j, 5, lit(veil, t * 1.25), 4); bar(q, at(j[1], j[2], 0.05), at(j[1], j[2], 0.86), 5, (x, y) => lit((x + y) % 4 < 1 ? deep : GOLD, t), 4); q.ellipse(j[2][0], j[2][1], 2.5, 2.5, lit(skin, t)) }
    const open = (q: Pixels, [x, y]: Pt, dir: number, t: number) => { for (const [u, v] of [[1, -5], [4, -4], [5, -1], [4, 2]]) q.line(x, y, x + dir * u, y + v, lit(skin, t), 1); q.ellipse(x, y, 2.6, 2.6, lit(skin, t)); q.rect(x - 1, y - 1, 2, 1, EMBER) }
    const ear = (q: Pixels, x: number, y: number, tip: number, t: number) => { q.poly([[x - 2.5, y], [x + tip - 1.5, y - 9], [x + tip * 1.5 - 0.5, y - 15], [x + tip * 1.5 + 0.5, y - 15], [x + tip + 1.5, y - 9], [x + 2.5, y]], lit(pale, t)); q.line(x, y - 1, x + tip, y - 10, lit(hex('#c9923a'), t)) }
    const halo = (q: Pixels, x: number, y: number, rx: number) => collar(q, x, y, rx, 15, 0.27, deep, (_, v) => v < 0.62)
    const hy = 23 + d
    if (side) {
      before(p, q => halo(q, cx - 3, hy - 1, 6.5))
      before(p, q => { const h: Pt = [cx - 17, top + 9 + s]; spear(q, h[0], h[1]); arm(q, [[cx - 2, top + 4], [cx - 8, top + 13], h], 0.8) })
      // The veil, from the crown to the ground and away.
      before(p, q => q.poly([[cx - 1, hy - 7], [cx - 7, hy], [cx - 9, top + 6], [cx - 15 - wind, foot - 22], [cx - 25 - wind, foot - 7], [cx - 17, foot - 8 + d], [cx - 13, foot - 1], [cx - 4, foot - 4], [cx + 2, top + 2]], x => ((x + 90 + wind) % 6 < 2 ? dark : veil)))
      before(p, q => { q.poly([[cx - 5, hip - 3], [cx + 5, hip - 3], [cx + 9 + s, foot - 6], [cx + 11 + s * 2, foot], [cx - 7 - s * 2, foot], [cx - 7, foot - 12]], (x, y) => ((x + 90 - Math.floor((y - hip) / 9) + s) % 5 < 2 ? fold : gown)); q.poly([[cx + 2, hip - 2], [cx + 5, hip - 2], [cx + 11 + s, foot - 4], [cx + 7 + s, foot - 2]], wine); q.rect(cx + 8 + s * 2, foot - 2, 5, 2, GOLD) })
      before(p, q => { q.poly([[cx - 5, top], [cx + 4, top], [cx + 8, top + 6], [cx + 5, top + 11], [cx + 6, hip - 1], [cx - 5, hip - 1], [cx - 4, top + 10]], (x, y) => (y > top + 10 ? (y % 3 < 1 ? deep : wine) : x > cx + 4 ? pale : x < cx - 2 ? deep : GOLD)); q.rect(cx - 5, hip - 2, 12, 3, GOLD); q.rect(cx - 5, hip, 12, 1, deep) })
      before(p, q => { const h: Pt = [cx + 23, top - 6 - s * 1.5]; arm(q, [[cx - 1, top + 4], [cx + 10, top + 4], h], 1); open(q, h, 1, 1) })
      before(p, q => {
        q.poly([[cx + 2, hy - 8], [cx - 5, hy - 4], [cx - 6, top + 5], [cx - 2, top + 5], [cx + 3, hy + 5]], veil); q.line(cx - 4, hy, cx - 5, top + 4, dark)
        ear(q, cx + 1, hy - 6, -3, 1)
        q.ellipse(cx + 1, hy, 6, 7.5, (x, y) => (Math.hypot((x + 0.5 - cx - 1) / 6, (y + 0.5 - hy) / 7.5) > 0.74 ? GOLD : deep))
        q.poly([[cx + 1, hy - 5], [cx + 6, hy - 4], [cx + 9, hy - 1], [cx + 16, hy + 1], [cx + 16, hy + 4], [cx + 9, hy + 6], [cx + 3, hy + 6]], (_, y) => (y < hy - 1 ? pale : y > hy + 3 ? lit(GOLD, 0.82) : GOLD)); q.rect(cx + 14, hy, 3, 2, INK); q.line(cx + 8, hy + 4, cx + 15, hy + 3, hex('#6b3c18')); q.rect(cx + 5, hy - 2, 3, 1, INK); q.rect(cx + 4, hy - 1, 3, 1, INK); q.set(cx + 6, hy - 1, WHITE)
      }); return
    }
    const sway = e * wind
    const cloak = (q: Pixels) => q.poly([[cx - 7, hy - 5], [cx + 7, hy - 5], [X(11), top + 6], [X(15) + sway * 0.5, foot - 24], [X(27) + sway, foot - 8 - d], [X(17) + sway * 0.5, foot - 9], [X(12), foot - 2], [X(-13), foot - 3], [X(-12), foot - 24], [X(-10), top + 6]], x => ((x + 90 + wind) % 7 < 2 ? dark : veil))
    const reach = (q: Pixels) => { const h: Pt = [X(-25), top - 7 - s * 1.5]; arm(q, [[X(-7), top + 4], [X(-15), top + 3], h], back ? 0.86 : 1); open(q, h, -e, back ? 0.86 : 1) }
    const hold = (q: Pixels) => { const h: Pt = [X(24), top + 10 + s]; spear(q, h[0], h[1]); arm(q, [[X(7), top + 4], [X(13), top + 13], h], back ? 1 : 0.88) }
    const skirt = (q: Pixels) => { q.poly([[cx - 6, hip - 3], [cx + 6, hip - 3], [cx + 9, foot - 20], [cx + 13 - s, foot], [cx - 13 - s, foot], [cx - 9, foot - 20]], (x, y) => ((Math.floor(x + 90 - (x - cx) * ((y - hip) / 60)) + s) % 5 < 2 ? fold : gown)); for (const u of [-1, 1]) q.poly([[cx + u * 4, hip - 2], [cx + u * 6, hip - 2], [cx + u * 12 - s, foot - 2], [cx + u * 9 - s, foot - 1]], wine); q.rect(cx - 6, foot - (s > 0 ? 3 : 1), 4, 2, GOLD); q.rect(cx + 3, foot - (s < 0 ? 3 : 1), 4, 2, GOLD) }
    if (back) {
      before(p, reach); before(p, hold); before(p, skirt)
      before(p, q => { ear(q, cx - 5, hy - 5, -3, 1); ear(q, cx + 5, hy - 5, 3, 0.86) })
      before(p, q => halo(q, cx, hy - 1, 15)); before(p, cloak); before(p, q => { q.ellipse(cx, hy, 8, 8, veil); q.poly([[cx - 8, hy], [cx + 8, hy], [cx + 10, top + 8], [cx, top + 12], [cx - 10, top + 8]], x => ((x + 90) % 5 < 1 ? dark : lit(veil, 1.12))); q.rect(cx - 6, hy - 4, 12, 2, GOLD) }); return
    }
    before(p, q => halo(q, cx, hy - 1, 15)); before(p, cloak); before(p, skirt)
    before(p, q => {
      q.poly([[cx - 9, top + 1], [cx - 4, top], [cx + 4, top], [cx + 9, top + 1], [cx + 7, top + 10], [cx + 5, top + 13], [cx + 7, hip], [cx - 7, hip], [cx - 5, top + 13], [cx - 7, top + 10]], (x, y) => (y > top + 10 ? (y % 3 < 1 ? deep : wine) : x < cx - 3 ? pale : x > cx + 3 ? deep : GOLD))
      q.rect(cx - 4, top, 8, 2, skin); q.line(cx - 6, top + 8, cx - 1, top + 9, deep); q.line(cx, top + 9, cx + 6, top + 8, hex('#7a4c14')); q.rect(cx - 7, hip - 2, 14, 3, GOLD); q.rect(cx - 7, hip, 14, 1, deep); q.rect(cx - 1, hip - 2, 3, 3, hex('#e8503a'))
    })
    before(p, reach); before(p, hold)
    before(p, q => { q.poly([[cx - 8, hy - 2], [cx - 5, hy - 2], [cx - 5, top + 6], [cx - 10, top + 9]], veil); q.poly([[cx + 5, hy - 2], [cx + 8, hy - 2], [cx + 10, top + 9], [cx + 5, top + 6]], dark) })
    before(p, q => {
      ear(q, cx - 5, hy - 5, -3, 1); ear(q, cx + 5, hy - 5, 3, 0.9); q.ellipse(cx, hy, 8.5, 8, (x, y) => (Math.hypot((x + 0.5 - cx) / 8.5, (y + 0.5 - hy) / 8) > 0.78 ? GOLD : deep))
    })
    // A long muzzle, a little to one side as she looks over at you.
    before(p, q => { q.poly([[cx - 6, hy - 5], [cx + 5, hy - 5], [cx + 5, hy], [cx + 2, hy + 4], [cx + 1, hy + 9], [cx - 4, hy + 9], [cx - 5, hy + 4], [cx - 7, hy]], x => (x < cx - 3 ? pale : x > cx + 1 ? lit(GOLD, 0.84) : GOLD)) })
    p.rect(cx - 4, hy + 6, 4, 2, INK); p.rect(cx - 3, hy + 9, 3, 1, hex('#6b3c18')); for (const u of [-6, 1]) { p.rect(cx + u, hy - 1, 4, 2, INK); p.set(cx + u + (u < 0 ? 2 : 1), hy - 1, WHITE) } p.rect(cx - 2, hy - 5, 2, 4, hex('#e8503a'))
  } },

  /** A dragon as dark as burnt bread with the jaws of a crocodile, a great open ring of gold plates about its neck, wings like lamp-lit parchment, and embers running down its throat. */
  glorybringer: { w: 96, h: 70, body: 42, flies: true, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', foot = 68, s = legs(step), up = [0, 7, 2, -5][step % 4], hide = hex('#5a4034'), dark = hex('#33241f'), light = hex('#8a6448'), belly = hex('#b98a5c'), skin = hex('#e79a3c'), glow = hex('#ffc766'), claw = hex('#bfe6ee'), red = hex('#b5382a'), blue = hex('#7cc4d4'), eye = hex('#6fe0ff')
    const wing = (q: Pixels, x: number, y: number, dir: number, len: number, t: number) => {
      const elbow: Pt = [x + dir * len * 0.24, y - len * 0.3 - up * 0.4], wrist: Pt = [x + dir * len * 0.52, Math.max(5, y - len * 0.68 - up)], ends: Pt[] = [[x + dir * len, y - len * 0.3 - up * 0.9], [x + dir * len * 0.96, y + len * 0.1 - up * 0.6], [x + dir * len * 0.7, y + len * 0.3 - up * 0.3], [x + dir * len * 0.36, y + len * 0.34]]
      const rim: Pt[] = [[x, y + 4], elbow, wrist]; ends.forEach((n, i) => { rim.push(n); const m = ends[i + 1]; if (m) rim.push(at(at(n, m, 0.5), wrist, 0.22)) })
      q.poly(rim, (a, b) => { const k = Math.hypot(a - wrist[0], b - wrist[1]) / len; return lit(k < 0.3 ? mix(skin, hide, 0.35) : k < 0.55 ? skin : k < 0.82 ? glow : skin, t) })
      for (const n of ends) bar(q, wrist, n, 2, lit(hide, t), 1); bar(q, [x, y], elbow, 6, lit(hide, t), 4); bar(q, elbow, wrist, 4, lit(light, t), 3); q.rect(wrist[0] - 1, wrist[1] - 2, 2, 3, claw)
    }
    const ribbon = (q: Pixels, x: number, y: number, dir: number, long: number) => { for (let i = 0; i <= long; i++) { const t = i / long; q.rect(x + dir * i, y + Math.sin(t * 5 + step * 1.57) * 2.4 * t + t * 5, 2, t > 0.8 ? 2 : 3, i % 6 < 1 ? WHITE : t > 0.5 ? lit(blue, 0.85) : blue) } }
    const foreleg = (q: Pixels, j: Pt[], t: number, flat: boolean) => { limb(q, j, 8, lit(hide, t), 5); const [x, y] = j[j.length - 1]; q.rect(x - 3, y - 4, 7, 2, lit(GOLD, t)); q.rect(x - 4, y, flat ? 10 : 9, 3, lit(hide, t)); for (const u of flat ? [1, 3, 5] : [-4, -1, 2, 4]) q.rect(x + u, y + 1, 1, 3, claw) }
    const spikes = (q: Pixels, from: Pt, to: Pt, n: number, tall: number, lean: number) => { for (let i = 0; i < n; i++) { const [x, y] = at(from, to, i / (n - 1)); q.poly([[x - 2, y + 1], [x - lean, y - tall], [x + 2, y + 1]], i % 2 ? dark : light) } }
    const scaly: Fill = (x, y) => ((x + (Math.floor(y / 3) % 2) * 2) % 4 === 0 && y % 3 === 0 ? light : hide)
    if (side) {
      const cx = 38, by = 45
      before(p, q => wing(q, cx - 1, by - 9, 1, 30, 0.72))
      before(p, q => { const t: Pt[] = [[cx - 10, by + 1], [cx - 20, by + 5], [cx - 27, by + 4 + s], [cx - 33, by - 2 + s * 2]]; limb(q, t, 9, hide, 2); spikes(q, [cx - 14, by - 1], [cx - 28, by + 2 + s], 5, 4, 2) })
      before(p, q => { foreleg(q, [[cx - 6, by + 4], [cx - 3 + s * 3, by + 11], [cx - 6 + s * 4, foot - 3]], 0.72, true); foreleg(q, [[cx + 12, by + 3], [cx + 15 - s * 2, by + 11], [cx + 13 - s * 4, foot - 3]], 0.72, true) })
      before(p, q => { q.ellipse(cx + 2, by, 17, 10, ball(hide, cx + 2, by, 17, 10)); q.ellipse(cx + 4, by + 5, 13, 4.6, (_, y) => (y % 2 ? belly : lit(belly, 0.78))); spikes(q, [cx - 10, by - 7], [cx + 12, by - 8], 6, 4, 2) })
      before(p, q => { q.poly([[cx + 6, by - 9], [cx + 20, by - 18], [cx + 24, by], [cx + 10, by + 6]], scaly); spikes(q, [cx + 5, by - 8], [cx + 13, by - 14], 4, 5, 3) })
      before(p, q => { foreleg(q, [[cx - 8, by + 4], [cx - 6 - s * 3, by + 12], [cx - 10 - s * 4, foot - 3]], 1, true); foreleg(q, [[cx + 9, by + 4], [cx + 11 + s * 2, by + 12], [cx + 8 + s * 4, foot - 3]], 1, true) })
      before(p, q => wing(q, cx, by - 7, -1, 35, 1)); before(p, q => ribbon(q, cx - 7, by - 17 - up * 0.4, -1, 26))
      const hx = cx + 30, hy = by - 11, j = s ? 1 : 0
      // The gold stands about the neck like a shield with a hole in it, and the neck comes out through it.
      before(p, q => collar(q, cx + 20, by - 10, 10, 20, 0.44, red, (u, v) => v > -0.5 || Math.abs(u) > 0.5))
      before(p, q => { q.ellipse(cx + 20, by - 9, 5.5, 9, scaly); q.poly([[cx + 20, by - 18], [cx + 30, by - 18], [cx + 32, by - 5], [cx + 20, by]], scaly); spikes(q, [cx + 18, by - 17], [cx + 26, by - 17], 3, 5, 3); for (let i = 0; i < 4; i++) q.line(cx + 17 + i * 3, by - 3 - i, cx + 20 + i * 3, by - 7 - i, i % 2 ? EMBER : FLAME, 2) })
      before(p, q => { q.poly([[hx - 2, hy + 4], [hx + 8, hy + 4], [hx + 21, hy + 11 + j], [hx + 19, hy + 14 + j], [hx + 6, hy + 10 + j]], dark); q.poly([[hx + 5, hy + 4], [hx + 21, hy + 7], [hx + 20, hy + 11 + j], [hx + 6, hy + 8]], hex('#d8502a')); for (const u of [9, 12, 15, 18]) q.rect(hx + u, hy + 7 + Math.floor((u - 6) / 4) + j, 1, 2, WHITE) })
      before(p, q => {
        spikes(q, [hx - 4, hy - 6], [hx + 7, hy - 4], 5, 5, 4)
        q.poly([[hx - 5, hy - 6], [hx + 3, hy - 7], [hx + 9, hy - 3], [hx + 18, hy], [hx + 21, hy - 1], [hx + 24, hy + 2], [hx + 23, hy + 7], [hx + 10, hy + 4], [hx + 4, hy + 5], [hx - 4, hy + 4]], (x, y) => (y < hy - 3 || (x > hx + 9 && y < hy + 2) ? light : hide)); for (const u of [8, 11, 14, 17, 20, 22]) q.rect(hx + u, hy + 4 + Math.floor((u - 7) / 5), 1, 2, WHITE)
        q.rect(hx + 21, hy + 1, 2, 1, INK); q.rect(hx + 3, hy - 3, 4, 3, dark); q.rect(hx + 4, hy - 2, 2, 2, eye); q.line(hx + 1, hy - 5, hx + 8, hy - 3, dark); q.line(hx - 4, hy + 2, hx + 5, hy + 3, EMBER); q.line(hx - 2, hy + 1, hx + 2, hy + 1, FLAME)
      }); return
    }
    const cx = 48, by = 44
    const wings = (q: Pixels) => { wing(q, cx + 7, by - 8, 1, 39, 0.9); wing(q, cx - 7, by - 8, -1, 39, 1) }
    const tail = (q: Pixels) => { limb(q, [[cx, by + 4], [cx + 3 * (back ? 1 : -1), by + 13], [cx + s * 3, by + 18], [cx + 6 + s * 4, by + 22]], 8, hide, 2); if (back) spikes(q, [cx, by + 6], [cx + 1 + s * 2, by + 17], 4, 4, 0) }
    const feet = (q: Pixels) => { foreleg(q, [[cx - 9, by + 3], [cx - 13, by + 12], [cx - 13, foot - 3 - (s > 0 ? 3 : 0)]], 1, false); foreleg(q, [[cx + 9, by + 3], [cx + 13, by + 12], [cx + 13, foot - 3 - (s < 0 ? 3 : 0)]], 0.85, false) }
    const ring = (q: Pixels, y: number) => collar(q, cx, y, 18, 18, 0.34, red, (u, v) => v > 0 || Math.abs(u) > 0.42)
    if (back) {
      before(p, q => { spikes(q, [cx - 5, by - 21], [cx + 5, by - 21], 3, 6, 0); q.ellipse(cx, by - 16, 7, 7, hide) })
      before(p, q => ring(q, by - 11)); before(p, feet); before(p, q => { q.ellipse(cx, by, 13, 12, ball(hide, cx, by, 13, 12)); q.ellipse(cx, by - 11, 8, 8, scaly) }); before(p, wings); before(p, q => { ribbon(q, cx - 13, by - 19 - up * 0.4, -1, 18); ribbon(q, cx + 13, by - 19 - up * 0.4, 1, 18) })
      before(p, tail); before(p, q => spikes(q, [cx, by - 17], [cx, by + 3], 5, 6, 0)); return
    }
    before(p, tail); before(p, wings); before(p, q => { ribbon(q, cx - 13, by - 19 - up * 0.4, -1, 18); ribbon(q, cx + 13, by - 19 - up * 0.4, 1, 18) })
    before(p, q => q.ellipse(cx, by + 2, 13, 11, ball(hide, cx, by + 2, 13, 11))); before(p, feet)
    before(p, q => ring(q, by - 8)); before(p, q => { q.ellipse(cx, by - 7, 11, 12, scaly); for (const u of [-1, 1]) for (let i = 0; i < 3; i++) q.line(cx + u * (7 + (i % 2)) - 1, by - 6 + i * 3, cx + u * (9 - i) - 1, by - 3 + i * 3, i % 2 ? FLAME : EMBER, 2) })
    const hy = by - 12 + sink(step)
    before(p, q => { q.poly([[cx - 6, hy + 14], [cx + 6, hy + 14], [cx + 5, hy + 24], [cx - 5, hy + 24]], dark); q.rect(cx - 4, hy + 16, 8, 5, hex('#d8502a')); q.rect(cx - 2, hy + 18, 4, 3, FLAME); for (const u of [-4, -1, 1, 3]) q.rect(cx + u, hy + 20, 1, 2, WHITE) })
    before(p, q => {
      spikes(q, [cx - 7, hy - 4], [cx + 7, hy - 4], 5, 6, 0); for (const u of [-1, 1]) for (const v of [0, 4]) q.poly([[cx + u * 7, hy + v - 2], [cx + u * 13, hy + v - 4], [cx + u * 7, hy + v + 3]], v ? dark : light)
      q.poly([[cx - 8, hy - 5], [cx + 8, hy - 5], [cx + 9, hy + 2], [cx + 6, hy + 6], [cx + 5, hy + 11], [cx + 7, hy + 14], [cx + 6, hy + 18], [cx - 6, hy + 18], [cx - 7, hy + 14], [cx - 5, hy + 11], [cx - 6, hy + 6], [cx - 9, hy + 2]], (x, y) => (Math.abs(x + 0.5 - cx) < 3 && y < hy + 13 ? light : x > cx + 4 ? lit(hide, 0.8) : hide))
      for (const u of [-6, -4, 3, 5]) q.rect(cx + u, hy + 17, 1, 3, WHITE); q.rect(cx - 2, hy + 18, 1, 2, WHITE); q.rect(cx + 1, hy + 18, 1, 2, WHITE)
      for (const u of [-1, 1]) { q.rect(cx + u * 4 - 1, hy + 14, 2, 2, INK); q.line(cx + u * 8 - 0.5, hy - 2, cx + u * 3 - 0.5, hy + 1, dark, 1); const x = u < 0 ? cx - 7 : cx + 4; q.rect(x, hy, 3, 3, dark); q.rect(x + (u < 0 ? 1 : 0), hy, 2, 2, eye) }
    })
  }, spark(p, view, step) {
    if (view === 'back') return
    const dots: Pt[] = view === 'side' ? [[88, 47], [93, 43], [84, 50], [91, 51]] : [[38, 60], [57, 62], [44, 65], [53, 58]]
    dots.forEach(([x, y], i) => { const k = (i + step) % 4; p.rect(x, y - k * 1.5, k < 2 ? 2 : 1, k < 2 ? 2 : 1, k < 1 ? FLAME : EMBER) })
  } },

  /** A girl of the trials in a ribbed cap of green bronze, shouting, with both arms thrown out to one side and a crooked band of blue light between her gold-ringed hands. */
  channelerInitiate: { w: 68, h: 60, body: 41, glow: 0.12, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = side ? -1 : back ? -1 : 1, cx = side ? 26 : back ? 28 : 40, foot = 58, s = legs(step), d = sink(step), top = 29 + d, hip = 43, X = (u: number) => cx + e * u
    const skin = hex('#a5643f'), teal = hex('#1f7f86'), deep = hex('#14505c'), bronze = hex('#7fa083'), rib = hex('#d8d9a4'), dim = hex('#4b6a58'), hair = hex('#2c1d22'), pale = hex('#a9d6d6'), coat = hex('#2b3a3c')
    const arm = (q: Pixels, j: Pt[], t: number) => {
      limb(q, j, 4.4, lit(skin, t), 3.4); const a = at(j[0], j[1], 0.62); q.ellipse(a[0], a[1], 2.9, 2.6, lit(deep, t)); q.rect(a[0] - 2, a[1] + 1, 5, 1, lit(GOLD, t))
      for (const k of [0.55, 0.85]) { const b = at(j[1], j[2], k); q.ellipse(b[0], b[1], 3, 3, lit(k > 0.7 ? rib : GOLD, t)) } const h = j[2]; q.ellipse(h[0] - e * 1.5, h[1], 2.3, 2.3, lit(skin, t * 1.1))
    }
    const high: Pt[] = [[X(-8), top + 3], [X(-13), top - 7 - s], [X(-20), top - 12 - s]], low: Pt[] = [[X(-7), top + 4], [X(-13), top + 11 + s], [X(-21), top + 8 + s]]
    const shoe = (q: Pixels, x: number, f: number, t: number) => { limb(q, [[x, hip + 5], [x, f - 3]], 4, lit(skin, t)); q.rect(x - 2, f - 4, 4, 1, lit(GOLD, t)); q.rect(x - 2, f - 2, side ? 6 : 4, 2, lit(hex('#6b4a30'), t)) }
    // The skirt: green-blue and white cloth in strips, with gold coins on the belt.
    const skirt = (q: Pixels, a: number) => {
      q.poly([[cx - a, hip - 2], [cx + a, hip - 2], [cx + a + 3 + s, foot - 5], [cx + a - 1, foot - 7], [cx + 1, foot - 4], [cx - a + 1, foot - 6], [cx - a - 3 + s, foot - 5]], (x, y) => { const k = Math.floor((x - cx - ((x - cx) * (y - hip)) / 34 + 90) % 6); return k < 1 ? GOLD : k < 3 ? pale : k < 5 ? teal : deep })
      q.rect(cx - a, hip - 3, a * 2, 3, coat); for (let u = -a + 1; u < a; u += 3) q.rect(cx + u, hip - 2 + (Math.abs(u) < 3 ? 1 : 0), 2, 2, GOLD)
    }
    const braids = (q: Pixels, xs: number[], y: number, long: number) => xs.forEach((u, i) => { for (let k = 0; k < long - (i % 2) * 2; k++) q.rect(cx + u + Math.round(s * k * 0.12), y + k, 2, 1, k > long - 4 ? GOLD : k % 3 < 1 ? lit(hair, 1.5) : hair) })
    const hx = cx, hy = top - 8
    if (side) {
      before(p, q => arm(q, [[cx + 2, top + 4], [cx + 11, top + 10 + s], [cx + 20, top + 8 + s]], 0.78))
      before(p, q => shoe(q, cx - 1 - s * 4, foot - (s < 0 ? 2 : 0), 0.72)); before(p, q => shoe(q, cx + 1 + s * 4, foot - (s > 0 ? 2 : 0), 1)); before(p, q => skirt(q, 5))
      before(p, q => { q.poly([[cx - 5, top], [cx + 3, top], [cx + 7, top + 5], [cx + 4, top + 10], [cx + 4, hip - 2], [cx - 5, hip - 2]], (x, y) => (y > top + 9 ? skin : x > cx + 2 ? teal : coat)); q.line(cx + 3, top + 2, cx + 6, top + 8, GOLD); q.line(cx + 1, top + 9, cx + 6, top + 9, GOLD); q.poly([[cx - 5, top + 1], [cx - 1, top + 1], [cx - 5, hip + 1], [cx - 9 - d, hip + 6]], coat) })
      before(p, q => arm(q, [[cx, top + 4], [cx + 9, top - 3 - s], [cx + 18, top - 9 - s]], 1))
      before(p, q => braids(q, [-8, -5], hy, 17))
      before(p, q => { q.ellipse(hx, hy, 7, 7.5, skin); q.rect(hx + 6, hy + 1, 2, 2, skin); q.rect(hx - 6, hy - 1, 5, 8, hair); q.rect(hx - 1, hy + 1, 2, 3, lit(skin, 0.8)); q.rect(hx - 1, hy + 4, 2, 2, GOLD) })
      p.rect(hx + 3, hy, 2, 3, WHITE); p.rect(hx + 4, hy, 1, 3, INK); p.rect(hx + 4, hy + 4, 3, 3, hex('#5a1c24')); p.rect(hx + 4, hy + 4, 3, 1, WHITE); p.line(hx + 2, hy - 2, hx + 6, hy - 1, hair)
      before(p, q => { q.poly([[hx - 8, hy + 1], [hx - 7, hy - 6], [hx - 2, hy - 10], [hx + 4, hy - 9], [hx + 8, hy - 3], [hx + 8, hy - 1], [hx, hy - 2], [hx - 3, hy + 3]], (x, y) => ((x - y * 0.5 + 90) % 5 < 1 ? rib : y < hy - 6 ? bronze : dim)); q.line(hx - 3, hy - 1, hx + 8, hy - 2, GOLD) }); return
    }
    if (back) { before(p, q => arm(q, low, 0.8)); before(p, q => arm(q, high, 1)) }
    before(p, q => { shoe(q, cx - 4, foot - (s > 0 ? 2 : 0), back ? 0.85 : 1); shoe(q, cx + 4, foot - (s < 0 ? 2 : 0), back ? 1 : 0.85) }); before(p, q => skirt(q, 7))
    if (back) {
      before(p, q => { q.poly([[cx - 7, top], [cx + 7, top], [cx + 6, hip - 2], [cx - 6, hip - 2]], slab(coat, cx - 7, 14)); q.poly([[cx - 7, top + 2], [cx + 7, top + 2], [cx + 8 + s, hip + 6], [cx, hip + 9], [cx - 8 + s, hip + 6]], (x, y) => (y > hip + 5 - Math.abs(x - cx) * 0.3 ? GOLD : (x + 90) % 5 < 1 ? deep : coat)) })
      before(p, q => { q.ellipse(hx, hy, 8, 8, hair); braids(q, [-7, -4, -1, 2, 5], hy + 3, 14) })
    } else {
      before(p, q => braids(q, [-10, -8, 7, 9], hy + 2, 14))
      before(p, q => { q.poly([[cx - 7, top], [cx + 7, top], [cx + 6, hip - 2], [cx - 6, hip - 2]], slab(skin, cx - 7, 14)); q.poly([[cx - 7, top], [cx - 3, top], [cx, top + 3], [cx + 3, top], [cx + 7, top], [cx + 7, top + 8], [cx, top + 9], [cx - 7, top + 8]], (x, y) => (Math.abs(x + 0.5 - cx) > 5.5 ? coat : y < top + 2 ? GOLD : x < cx ? lit(teal, 1.25) : teal)); q.line(cx - 6, top + 8, cx + 5, top + 8, GOLD); q.poly([[cx - 2, top + 4], [cx + 2, top + 4], [cx + 3, top + 8], [cx, top + 13], [cx - 3, top + 8]], GOLD); q.rect(cx - 1, top + 6, 2, 4, hex('#3fd0d8')) })
      before(p, q => arm(q, low, 1)); before(p, q => arm(q, high, 0.95))
      before(p, q => { q.ellipse(hx, hy, 8, 8, slab(skin, hx - 8, 16)) })
      for (const u of [-5, 2]) { p.rect(hx + u, hy, 3, 3, WHITE); p.rect(hx + u, hy, 2, 3, INK) } p.line(hx - 6, hy - 3, hx - 2, hy - 1, hair); p.line(hx + 5, hy - 3, hx + 1, hy - 1, hair); p.rect(hx - 2, hy + 4, 4, 3, hex('#5a1c24')); p.rect(hx - 2, hy + 4, 4, 1, WHITE); p.rect(hx - 1, hy + 6, 2, 1, hex('#d0605a'))
    }
    before(p, q => {
      q.poly([[hx - 9, hy + (back ? 3 : 1)], [hx - 8, hy - 6], [hx - 3, hy - 11], [hx + 3, hy - 11], [hx + 8, hy - 6], [hx + 9, hy + (back ? 3 : 1)], [hx + 7, hy + (back ? 3 : 0)], [hx + 5, hy + (back ? 2 : -3)], [hx, hy + (back ? 3 : -2)], [hx - 5, hy + (back ? 2 : -3)], [hx - 7, hy + (back ? 3 : 0)]], (x, y) => (Math.floor(Math.abs(x + 0.5 - hx) * 1.1 + (y - hy) * 0.5 + 40) % 4 === 0 ? rib : x > hx + 4 ? dim : bronze))
      if (!back) { q.poly([[hx - 2, hy - 9], [hx + 2, hy - 9], [hx + 2, hy - 4], [hx, hy - 1], [hx - 2, hy - 4]], GOLD); q.rect(hx - 1, hy - 7, 2, 3, teal) }
    })
  }, spark(p, view, step) {
    const side = view === 'side', s = legs(step), d = sink(step), top = 29 + d, e = view === 'front' ? 1 : -1, cx = side ? 26 : view === 'back' ? 28 : 40, j = (i: number) => Math.round(Math.sin(step * 1.57 + i * 2.1) * 1.4), X = (u: number) => cx + e * u
    const a: Pt = side ? [X(-21), top - 10 - s] : [X(-23), top - 12 - s], b: Pt = side ? [X(-23), top + 8 + s] : [X(-24), top + 8 + s]
    const way: Pt[] = [a, [X(-27) + j(1), top - 17 + j(2)], [X(-36) + j(0), top - 12 + j(3)], [X(-30) + j(2), top - 5 + j(1)], [X(-36) + j(3), top + 3 + j(0)], [X(-30) + j(1), top + 11 + j(2)], b]
    for (const [w, c] of [[4, hex('#1687c0')], [2.6, hex('#35d0f4')], [1.2, hex('#e6ffff')]] as [number, RGB][]) for (let i = 1; i < way.length; i++) { bar(p, way[i - 1], way[i], w, c); if (w > 2) p.ellipse(way[i][0], way[i][1], w / 2, w / 2, c) }
    for (let i = 0; i < 4; i++) p.set(X(-26 - ((i * 5 + step * 2) % 11)), top - 20 + ((i * 11 + step * 3) % 34), hex('#8ff0ff'))
  } },

  /** The vizier at her ease on a golden throne that a great snake carries about: a tall blue crown, a white gown, a collar of gold over black feathers, and black asps wound about both arms. */
  hapatraVizierOfPoisons: { w: 72, h: 76, body: 41, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, foot = 74, s = legs(step), seat = 52, cx = side ? 32 : 36, X = (u: number) => cx + e * u
    const skin = hex('#a8703f'), shade = hex('#7e4e2c'), crown = hex('#23538e'), navy = hex('#173560'), gown = hex('#f0f2dd'), fold = hex('#b6cdb8'), hair = hex('#1f1a26'), asp = hex('#2d2a3a'), sheen = hex('#6b6a88'), gold = hex('#e0a63a'), dim = hex('#a06c22'), green = hex('#1f6f66'), scale = hex('#c08a34'), olive = hex('#7d5a24'), sash = hex('#4d9aa0')
    // One thick coil of the snake below, with its scales going round as it goes along.
    const coil = (q: Pixels, x: number, y: number, rx: number, ry: number, go: number) => q.ellipse(x, y, rx, ry, (a, b) => { const v = (b + 0.5 - y) / ry; return v > 0.55 ? hex('#e8cf8a') : (((a + go + Math.floor((b - y) / 2) * 2) % 8) + 8) % 8 < 3 ? olive : v < -0.4 ? lit(scale, 1.2) : scale })
    const snake = (q: Pixels, j: Pt[], head: Pt, dir: number) => { limb(q, [...j, head], 2.6, asp, 2); j.forEach((a, i) => { if (i % 2) q.set(a[0], a[1] - 1, sheen) }); q.ellipse(head[0], head[1], 2.4, 1.8, asp); q.set(head[0] + dir, head[1] - 1, FLAME); q.rect(head[0] + dir * 3 - (dir < 0 ? 1 : 0), head[1] + (step % 2), 2, 1, hex('#e8503a')) }
    const wound = (q: Pixels, a: Pt, b: Pt, n: number) => { for (let i = 0; i < n; i++) { const c = at(a, b, (i + 0.5) / n), g = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / g, v = (b[1] - a[1]) / g; q.line(c[0] - v * 2.6 - u, c[1] + u * 2.6 - v, c[0] + v * 2.6 + u, c[1] - u * 2.6 + v, asp, 2); q.set(c[0] + u, c[1] - 1, sheen) } }
    const bob = sink(step), top = 31 + bob, hy = top - 8
    if (side) {
      before(p, q => { limb(q, [[cx - 12, foot - 5], [cx - 20, foot - 4], [cx - 26, foot - 7 - s], [cx - 29, foot - 13 - s * 2]], 7, scale, 2); q.rect(cx - 25, foot - 9 - s, 2, 3, olive) })
      before(p, q => coil(q, cx - 1, foot - 5, 21, 5.5, step * 2)); before(p, q => coil(q, cx - 3, foot - 12, 17, 5.5, -step * 2))
      // The back of the throne, with its green fans, and her seat.
      before(p, q => { q.poly([[cx - 7, seat + 8], [cx - 13, seat], [cx - 19, top + 6], [cx - 15, top + 1], [cx - 8, top + 7], [cx - 4, seat - 2], [cx + 7, seat], [cx + 6, seat + 8]], slab(gold, cx - 18, 24)); q.poly([[cx - 16, top + 7], [cx - 14, top + 4], [cx - 10, top + 9], [cx - 9, seat - 5]], green); q.line(cx - 15, top + 6, cx - 9, seat - 6, gold); q.line(cx - 14, seat - 1, cx + 6, seat + 5, dim); q.line(cx - 11, seat + 3, cx + 5, seat + 7, dim) })
      for (const u of [0, 4]) before(p, q => bar(q, [cx - 8 - u, top + 3], [cx - 11 - u, top - 12], 2, u ? dim : gold))
      before(p, q => { const h: Pt = [cx + 13, top + 11]; limb(q, [[cx + 1, top + 4], [cx + 6, top + 10], h], 4, shade, 3); bar(q, h, [h[0] + 1, seat + 3], 2, navy); q.ellipse(h[0], h[1], 2.4, 2, skin) })
      // Her lap and legs in white, one knee over the other.
      before(p, q => { const kick = s; q.poly([[cx - 6, seat - 5], [cx + 4, seat - 7], [cx + 15, seat - 9], [cx + 19, seat - 5], [cx + 21 + kick, foot - 9], [cx + 15 + kick, foot - 6], [cx + 9, seat + 3], [cx - 5, seat + 4]], (x, y) => ((x * 2 + y + 90) % 9 < 2 ? fold : gown)); q.poly([[cx + 15 + kick, foot - 9], [cx + 21 + kick, foot - 9], [cx + 25 + kick, foot - 7], [cx + 24 + kick, foot - 5], [cx + 16 + kick, foot - 6]], skin); q.rect(cx + 16 + kick, foot - 9, 5, 1, gold); q.poly([[cx + 7, seat - 1], [cx + 10, seat - 2], [cx + 15 + kick, foot - 4], [cx + 11 + kick, foot - 3]], sash) })
      before(p, q => { q.poly([[cx - 6, top + 1], [cx + 3, top], [cx + 6, top + 6], [cx + 3, seat - 5], [cx - 5, seat - 3]], (_, y) => (y > top + 11 ? gold : gown)); q.poly([[cx - 7, top + 3], [cx - 3, top - 1], [cx + 3, top - 1], [cx + 5, top + 5], [cx - 2, top + 6]], (x, y) => ((x + y + 90) % 4 < 1 ? green : gold)); q.ellipse(cx - 4, top + 5, 3.6, 3.6, (x, y) => ((x + y) % 3 ? hair : sheen)) })
      before(p, q => { const a: Pt = [cx - 3, top + 7], b: Pt = [cx + 6, top + 13], c: Pt = [cx + 20, top + 6 + s]; limb(q, [a, b, c], 4.4, skin, 3); wound(q, at(b, c, 0.1), at(b, c, 0.8), 3); q.rect(c[0], c[1] - 1, 4, 2, skin); snake(q, [[c[0] - 2, c[1] - 2], [c[0] + 2, c[1] - 5], [c[0] + 6, c[1] - 5]], [c[0] + 9, c[1] - 3 + (step % 2)], 1) })
      const hx = cx + 1
      before(p, q => { q.ellipse(hx - 7, hy + 2, 4, 3.6, hair); q.rect(hx - 9, hy, 2, 4, gold) })
      before(p, q => { q.rect(hx - 2, hy + 5, 5, 4, shade); q.poly([[hx - 5, hy - 4], [hx + 5, hy - 4], [hx + 6, hy], [hx + 8, hy + 2], [hx + 6, hy + 3], [hx + 6, hy + 6], [hx + 3, hy + 8], [hx - 3, hy + 6]], skin); q.poly([[hx - 6, hy - 4], [hx, hy - 4], [hx - 1, hy + 1], [hx - 4, hy + 6], [hx - 6, hy + 3]], hair); q.rect(hx - 1, hy + 2, 2, 2, shade); q.rect(hx - 1, hy + 4, 2, 4, gold) })
      p.rect(hx + 3, hy - 1, 3, 2, INK); p.line(hx, hy, hx + 3, hy, INK); p.set(hx + 4, hy, WHITE); p.line(hx + 2, hy - 3, hx + 5, hy - 3, hair); p.rect(hx + 5, hy + 4, 2, 1, hex('#8a2f3a'))
      before(p, q => { q.poly([[hx - 7, hy - 3], [hx - 12, hy - 16], [hx - 9, hy - 19], [hx + 2, hy - 19], [hx + 6, hy - 5]], x => (x < hx - 6 ? navy : x > hx - 1 ? lit(crown, 1.25) : crown)); q.poly([[hx - 7, hy - 2], [hx - 8, hy - 5], [hx + 6, hy - 7], [hx + 7, hy - 4]], gold); q.line(hx - 11, hy - 17, hx + 2, hy - 18, gold); q.rect(hx + 5, hy - 9, 2, 3, gold) }); return
    }
    const coils = (q: Pixels) => coil(q, cx, foot - 5, 22, 5.5, e * step * 2)
    before(p, q => { limb(q, [[X(16), foot - 5], [X(25), foot - 5], [X(30), foot - 10 - s], [X(29), foot - 16 - s * 2]], 7, scale, 2); q.rect(X(25), foot - 8 - s, 2, 3, olive) })
    before(p, coils); before(p, q => coil(q, cx, foot - 12, 18, 5.5, -e * step * 2))
    const throne = (q: Pixels) => {
      for (const u of [-1, 1]) { q.poly([[cx + u * 7, top + 2], [cx + u * 14, top - 2], [cx + u * 17, top + 4], [cx + u * 14, seat], [cx + u * 7, seat]], gold); q.poly([[cx + u * 10, top + 3], [cx + u * 13.5, top + 1], [cx + u * 15, top + 5], [cx + u * 12, top + 11]], back ? dim : green); q.line(cx + u * 9, top + 9, cx + u * 14, top + 2, dim) }
      q.poly([[cx - 14, seat - 4], [cx + 14, seat - 4], [cx + 12, seat + 9], [cx - 12, seat + 9]], slab(gold, cx - 14, 28)); q.line(cx - 13, seat + 1, cx + 12, seat + 1, dim); q.line(cx - 12, seat + 5, cx + 11, seat + 5, dim)
    }
    const hat = (q: Pixels) => { q.poly([[cx - 7, hy - 3], [cx - 10, hy - 18], [cx - 6, hy - 20], [cx + 6, hy - 20], [cx + 10, hy - 18], [cx + 7, hy - 3]], x => (x < cx - 4 ? lit(crown, 1.25) : x > cx + 3 ? navy : crown)); q.rect(cx - 7, hy - 6, 14, 3, gold); q.rect(cx - 7, hy - 4, 14, 1, dim); q.line(cx - 9, hy - 18, cx + 8, hy - 18, gold) }
    const reach = (q: Pixels) => { const a: Pt = [X(-7), top + 5], b: Pt = [X(-14), top + 12], c: Pt = [X(-24), top + 7 + s]; limb(q, [a, b, c], 4.4, back ? shade : skin, 3); wound(q, at(b, c, 0.1), at(b, c, 0.85), 2); q.ellipse(c[0], c[1], 2.4, 2, skin); snake(q, [[c[0] + e, c[1] - 2], [c[0] - e * 2, c[1] - 5], [c[0] - e, c[1] - 9]], [c[0] - e * 4, c[1] - 11 + (step % 2)], -e) }
    const rest = (q: Pixels) => { const a: Pt = [X(7), top + 5], b: Pt = [X(13), top + 12], c: Pt = [X(17), top + 15]; bar(q, [X(18), top + 15], [X(18), seat + 7], 2, navy); limb(q, [a, b, c], 4.4, back ? skin : shade, 3); wound(q, a, b, 2); q.ellipse(c[0], c[1], 2.4, 2, skin); snake(q, [[X(12), top + 10], [X(15), top + 7]], [X(18), top + 6 - (step % 2)], e) }
    if (back) {
      before(p, reach); before(p, rest); before(p, q => { q.rect(cx - 5, hy + 4, 10, 8, shade); q.poly([[cx - 8, top + 1], [cx + 8, top + 1], [cx + 7, seat], [cx - 7, seat]], gown); q.ellipse(cx - 7, top + 4, 3.6, 3.6, hair); q.ellipse(cx + 7, top + 4, 3.6, 3.6, hair); q.poly([[cx - 7, top], [cx + 7, top], [cx + 4, top + 6], [cx - 4, top + 6]], gold) })
      before(p, throne); before(p, q => { q.poly([[cx - 9, top + 8], [cx, top + 4], [cx + 9, top + 8], [cx + 10, seat + 4], [cx - 10, seat + 4]], slab(gold, cx - 10, 20)); q.ellipse(cx, seat - 4, 5, 5, green); q.ellipse(cx, seat - 4, 3, 3, gold) })
      for (const u of [-4, 3]) before(p, q => q.rect(cx + u, top - 6, 2, 13, u < 0 ? gold : dim))
      before(p, q => { q.ellipse(cx, hy, 7, 7, hair); q.ellipse(cx, hy + 4, 4.5, 4, hex('#352d40')); q.rect(cx - 3, hy + 1, 6, 1, gold) }); before(p, hat); return
    }
    before(p, throne)
    before(p, q => { q.poly([[cx - 7, top + 2], [cx + 7, top + 2], [cx + 6, seat - 2], [cx - 6, seat - 2]], (x, y) => (y > top + 12 ? gold : (x + 90) % 5 < 1 ? fold : gown)) })
    before(p, rest)
    // Both knees under white cloth, and bare feet on the coil.
    before(p, q => { q.poly([[cx - 8, seat - 5], [cx + 8, seat - 5], [cx + 10, seat + 1], [cx + 7, foot - 7], [cx - 8, foot - 7], [cx - 11, seat + 1]], (x, y) => (y < seat - 1 ? gown : (x + 92 - s) % 5 < 1 || Math.abs(x - cx) < 1 ? fold : x > cx + 4 ? fold : gown)); q.poly([[cx - 2, seat - 6], [cx + 2, seat - 6], [cx + 3 + s, foot - 5], [cx - 1 + s, foot - 4]], sash); q.line(cx - 2, seat - 6, cx - 1 + s, foot - 5, gold) })
    before(p, q => { q.rect(cx - 7, foot - 7 - (s > 0 ? 1 : 0), 5, 3, skin); q.rect(cx + 3, foot - 7 - (s < 0 ? 1 : 0), 5, 3, skin) })
    before(p, q => { q.ellipse(cx - 7, top + 4, 3.8, 3.6, (x, y) => ((x + y) % 3 ? hair : sheen)); q.ellipse(cx + 7, top + 4, 3.8, 3.6, (x, y) => ((x + y) % 3 ? hair : sheen)) }); before(p, q => q.poly([[cx - 7, top + 1], [cx - 3, top - 1], [cx + 3, top - 1], [cx + 7, top + 1], [cx + 4, top + 6], [cx, top + 8], [cx - 4, top + 6]], (x, y) => ((y - top + Math.floor(Math.abs(x + 0.5 - cx) / 2) + 90) % 4 < 1 ? green : gold)))
    before(p, reach)
    before(p, q => { q.rect(cx - 8, hy - 3, 16, 9, hair); q.rect(cx - 8, hy + 5, 2, 4, gold); q.rect(cx + 6, hy + 5, 2, 4, gold) })
    before(p, q => q.poly([[cx - 6, hy - 4], [cx + 6, hy - 4], [cx + 6, hy + 4], [cx + 3, hy + 8], [cx - 3, hy + 8], [cx - 6, hy + 4]], slab(skin, cx - 6, 12)))
    for (const u of [-1, 1]) { const x = u < 0 ? cx - 5 : cx + 2; p.rect(x, hy, 3, 2, INK); p.set(x + 1, hy, WHITE); p.set(u < 0 ? cx - 6 : cx + 5, hy + 1, INK); p.rect(x, hy - 2, 3, 1, hair) } p.rect(cx - 1, hy + 3, 2, 1, shade); p.rect(cx - 2, hy + 5, 4, 1, hex('#8a2f3a'))
    before(p, hat); p.rect(cx - 1, hy - 9, 2, 5, gold); p.set(cx, hy - 9, hex('#e8503a'))
  } },

  /** An angel of black stone with fire in the cracks: a blue face with yellow eyes in a white headcloth, a green wrap with its long striped end, a gold-topped staff, and great wings from rose to violet. */
  angelOfSanctions: { w: 102, h: 74, body: 42, flies: true, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 60 : 51, foot = 71, s = legs(step), up = [0, 5, 1, -4][step % 4], top = 27, hip = 43, X = (u: number) => cx + e * u
    const stone = hex('#3a3344'), black = hex('#241f2e'), cloth = hex('#f4ece4'), fold = hex('#c9b9c4'), green = hex('#2f6a48'), deep = hex('#1d4532'), stripe = hex('#5cc07a'), face = hex('#6f9fd0'), tips = [hex('#8a78b4'), hex('#a58bb8'), hex('#7a6ca6')], mid = [hex('#c79a98'), hex('#b98aa0')], near = [hex('#ecc9a8'), hex('#dcae98')]
    const wing = (q: Pixels, x: number, y: number, dir: number, len: number, t: number) => {
      const bow = (k: number): Pt => [x + dir * len * k * 0.84, y - Math.sin(Math.min(1, k * 1.25) * 1.75) * len * 0.6 - up * k + k * k * 6]
      const row = (n: number, long: (k: number) => number, hues: RGB[], wide: number, from: number) => { for (let i = n; i >= 0; i--) { const k = from + (1 - from) * (i / n), a = bow(k), g = long(k), lean = 0.1 + k * k * 0.62, b: Pt = [a[0] + dir * Math.sin(lean) * g, a[1] + Math.cos(lean) * g], f = lit(hues[i % hues.length], t); bar(q, a, b, wide, f, wide * 0.8); q.ellipse(b[0], b[1], wide * 0.44, wide * 0.44, f); q.line(a[0] - dir * wide * 0.45, a[1], b[0] - dir * wide * 0.45, b[1], lit(f, 0.72)) } }
      row(9, k => len * (0.5 + 0.22 * Math.sin(k * 3)), tips, 5.4, 0.08); row(7, k => len * (0.34 + 0.1 * Math.sin(k * 3)), mid, 5, 0.04); row(6, () => len * 0.18, near, 4.6, 0)
      for (let i = 0; i < 24; i++) { const a = bow(i / 23); q.ellipse(a[0], a[1], 2.4, 2, lit(i % 4 < 2 ? hex('#fae3c4') : near[0], t)) }
    }
    const crack = (q: Pixels, ...j: Pt[]) => j.forEach((a, i) => { if (i) { q.line(j[i - 1][0], j[i - 1][1] + 1, a[0], a[1] + 1, hex('#c2401c')); q.line(j[i - 1][0], j[i - 1][1], a[0], a[1], i % 2 ? EMBER : FLAME) } })
    const arm = (q: Pixels, j: Pt[], t: number) => { limb(q, j, 4.8, lit(stone, t), 3.6); const a = at(j[1], j[2], 0.3), b = at(j[1], j[2], 0.9); bar(q, a, b, 4.8, (_, y) => (y % 2 ? lit(green, t) : lit(deep, t)), 4.4); q.ellipse(j[2][0], j[2][1], 2.4, 2.4, lit(stone, t)); const m = at(j[0], j[1], 0.5); q.line(m[0] - 1, m[1] - 2, m[0] + 1, m[1] + 1, EMBER); q.set(m[0], m[1], FLAME) }
    const staff = (q: Pixels, x: number, y: number) => { const a: Pt = [x + e * 4, y - 23], b: Pt = [x - e * 5, y + 27]; bar(q, a, b, 2, hex('#6d5a66')); q.ellipse(a[0], a[1] - 2, 3.2, 4.6, GOLD); q.ellipse(a[0], a[1] - 2, 1.4, 2.8, hex('#8a5c1c')); q.rect(a[0] - 0.5, a[1] - 6, 1, 8, hex('#ffe9a0')); q.rect(a[0] - 2, a[1] + 3, 4, 1, GOLD) }
    const leg = (q: Pixels, x: number, x1: number, f: number, t: number) => { limb(q, [[x, hip + 4], [(x + x1) / 2 + (side ? 1 : 0), hip + 14], [x1, f - 3]], 5.4, lit(stone, t), 3.4); q.poly([[x1 - 2, f - 4], [x1 + 2, f - 4], [x1 + (side ? 5 : 2), f], [x1 - (side ? 0 : 2), f]], lit(black, t)); crack(q, [(x + x1) / 2 - 1, hip + 12], [(x + x1) / 2 + 1, hip + 15], [(x + x1) / 2, hip + 17]) }
    // The end of her wrap, which hangs to her feet and stirs.
    const sash = (q: Pixels, x: number, y: number) => { for (let i = 0; i < foot - 1 - y; i++) { const t = i / (foot - y), u = x + Math.sin(t * 4 + step * 1.57) * 2 * t; q.rect(u - 2, y + i, 4, 1, i % 4 < 2 ? stripe : green); q.set(u - 2, y + i, deep) } }
    const bob = sink(step), hy = top - 8
    if (side) {
      before(p, q => wing(q, cx - 2, top + 5, -1, 32, 0.72))
      before(p, q => leg(q, cx - 1, cx - 4 - s * 2, foot - 3, 0.72)); before(p, q => { const h: Pt = [cx + 13, top + 13 + bob]; staff(q, h[0], h[1]); arm(q, [[cx + 2, top + 4], [cx + 6, top + 12], h], 0.8) })
      before(p, q => leg(q, cx + 1, cx + s * 2, foot, 1))
      before(p, q => { q.poly([[cx - 4, top], [cx + 4, top], [cx + 7, top + 5], [cx + 4, top + 12], [cx + 5, hip], [cx - 5, hip], [cx - 4, top + 10]], slab(stone, cx - 5, 12)); crack(q, [cx + 1, top + 4], [cx + 4, top + 6], [cx + 3, top + 9]); q.poly([[cx - 4, top + 11], [cx + 5, top + 10], [cx + 7, hip + 4], [cx + 5, foot - 13], [cx - 7 - s, foot - 11], [cx - 6, hip + 2]], (x, y) => ((x + y + 90) % 6 < 1 ? deep : green)) })
      before(p, q => sash(q, cx + 6, top + 12)); before(p, q => wing(q, cx - 3, top + 5, -1, 36, 1)); before(p, q => arm(q, [[cx - 1, top + 4], [cx - 4, top + 12], [cx + 3, top + 16 + bob]], 1))
      const hx = cx + 1
      before(p, q => { q.poly([[hx - 2, hy - 1], [hx + 6, hy - 1], [hx + 7, hy + 2], [hx + 8, hy + 3], [hx + 7, hy + 7], [hx + 4, hy + 9], [hx, hy + 7]], face); q.rect(hx + 6, hy + 5, 1, 3, GOLD) }); p.rect(hx + 4, hy + 1, 3, 2, FLAME); p.set(hx + 6, hy + 1, WHITE); p.line(hx + 3, hy, hx + 6, hy, black)
      before(p, q => { q.poly([[hx + 6, hy - 1], [hx + 4, hy - 6], [hx - 2, hy - 7], [hx - 6, hy - 3], [hx - 8, hy + 6], [hx - 7, top + 5], [hx - 2, top + 4], [hx + 1, hy + 7], [hx + 1, hy + 1]], (x, y) => ((y - Math.floor((x - hx) / 2) + 90) % 4 < 1 ? fold : cloth)); q.line(hx, hy, hx + 6, hy - 1, GOLD) }); return
    }
    const wings = () => { before(p, q => { wing(q, cx + (back ? 5 : 4), top + 5, 1, 35, back ? 1 : 0.9) }); before(p, q => { wing(q, cx - (back ? 5 : 4), top + 5, -1, 35, back ? 0.9 : 1) }) }
    const hold = (q: Pixels) => { const h: Pt = [X(15), top + 15 + bob]; staff(q, h[0], h[1]); arm(q, [[X(7), top + 4], [X(11), top + 12], h], back ? 1 : 0.86) }, hipped = (q: Pixels) => arm(q, [[X(-7), top + 4], [X(-13), top + 11], [X(-7), top + 17 + bob]], back ? 0.86 : 1)
    if (!back) wings(); else before(p, hipped)
    before(p, q => { leg(q, X(4), X(5 - s * 0.6), foot - 3, back ? 1 : 0.84) }); before(p, q => leg(q, X(-3), X(-2 + s * 0.6), foot, 1))
    before(p, q => {
      q.poly([[cx - 8, top], [cx + 8, top], [cx + 7, top + 7], [cx + 5, top + 13], [cx + 6, hip], [cx - 6, hip], [cx - 5, top + 13], [cx - 7, top + 7]], slab(stone, cx - 8, 16))
      if (!back) { crack(q, [cx - 6, top + 3], [cx - 3, top + 6], [cx, top + 5], [cx + 3, top + 8], [cx + 6, top + 4]); crack(q, [cx - 3, top + 6], [cx - 4, top + 9]); q.line(cx - 5, top + 9, cx - 1, top + 9, black); q.line(cx + 1, top + 10, cx + 5, top + 9, black) }
      q.poly([[cx - 5, top + 11], [cx + 5, top + 11], [cx + 8, hip + 3], [cx + 7, foot - 15], [X(1), foot - 10 - bob], [cx - 6, foot - 17], [cx - 8, hip + 3]], (x, y) => ((x * e + y * 2 + 180) % 9 < 1 ? deep : x > cx + 4 ? lit(green, 0.8) : green))
    })
    if (back) { wings(); before(p, hold); before(p, q => { q.ellipse(cx, hy, 7, 7, cloth); q.poly([[cx - 7, hy], [cx + 7, hy], [cx + 6, top + 2], [cx + 2, top + 6], [cx - 2, top + 6], [cx - 6, top + 2]], (_, y) => (y % 4 < 1 ? fold : cloth)); q.rect(cx - 1, top, 2, 7, fold) }); return }
    before(p, q => sash(q, cx + 1, top + 12)); before(p, hipped); before(p, hold)
    before(p, q => { q.poly([[cx - 4, hy - 7], [cx + 4, hy - 7], [cx + 8, hy - 1], [cx + 9, top + 7], [cx + 5, top + 8], [cx + 4, top - 1], [cx - 4, top - 1], [cx - 5, top + 8], [cx - 9, top + 7], [cx - 8, hy - 1]], (x, y) => ((y + Math.floor(Math.abs(x + 0.5 - cx) / 2) + 90) % 4 < 1 ? fold : cloth)) })
    before(p, q => q.poly([[cx - 5, hy - 2], [cx + 5, hy - 2], [cx + 5, hy + 4], [cx + 2, hy + 9], [cx - 2, hy + 9], [cx - 5, hy + 4]], slab(face, cx - 5, 10)))
    p.rect(cx - 5, hy - 3, 10, 1, GOLD); for (const u of [-4, 1]) { p.rect(cx + u, hy, 3, 1, black); p.rect(cx + u, hy + 1, 3, 2, FLAME); p.set(cx + u + 1, hy + 1, WHITE) } p.rect(cx - 2, hy + 5, 4, 1, black); p.rect(cx - 1, hy + 6, 2, 3, GOLD)
  } },
} satisfies Record<string, Beast>
