import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, legs, man, orb, sink, slab, WHITE, WOOD } from './tools.ts'

type Pt = [number, number]

/** A straight piece, so wide at the one end and so wide at the other. */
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
/** So far from a point, at an angle: 0 is to the right, a quarter is down. */
const away = ([x, y]: Pt, turn: number, far: number): Pt => [x + Math.cos(turn * Math.PI * 2) * far, y + Math.sin(turn * Math.PI * 2) * far]
/** A point of the curve that leaves a for c by way of b. */
const curve = (a: Pt, b: Pt, c: Pt, t: number): Pt => [(1 - t) * (1 - t) * a[0] + 2 * t * (1 - t) * b[0] + t * t * c[0], (1 - t) * (1 - t) * a[1] + 2 * t * (1 - t) * b[1] + t * t * c[1]]
/** A thing along a curve, from so thick to so thick. */
const along = (p: Pixels, a: Pt, b: Pt, c: Pt, r0: number, r1: number, f: (i: number, x: number, y: number, r: number) => Fill, n = 24) => {
  for (let i = 0; i <= n; i++) { const t = i / n, [x, y] = curve(a, b, c, t), r = r0 + (r1 - r0) * t; p.ellipse(x, y, r, r, f(i, x, y, r)) }
}

const HOOD = hex('#3b3148'), ROBE = hex('#322a40'), AMBER = hex('#a85a26'), GLEAM = hex('#ffce6a'), CHILL = hex('#7cc4ff')
const PLUME = hex('#5e3d34'), QUILL = hex('#38232a'), DOWN = hex('#8f7094'), MAUVE = hex('#d8b2bd'), TALON = hex('#e6b432')
const HIDE = hex('#b5432a'), BELLY = hex('#d4714a'), MANE = hex('#8c2420'), CLAWS = hex('#4a1a1c')
const ROOT = hex('#76804a'), BARK = hex('#54532f'), TWIG = hex('#8a7a48'), FACE = hex('#c3c684'), SPROUT = hex('#8fd24c')
const PLATE = hex('#8b8a7c'), BRASS = hex('#a98f4c'), SKULL = hex('#cbbd84'), SAIL = hex('#454c68'), SOCKET = hex('#1c1a26'), RUST = hex('#8a5a34')

/** A harpy's wing: quills that turn from hanging near the shoulder to pointing on past the wrist, and short ones over their roots. */
const wing = (p: Pixels, at: Pt, wrist: Pt, from: number, to: number, long: number, f: RGB, rim: RGB) => {
  const n = 7
  for (let i = 0; i <= n; i++) { const t = i / n, r: Pt = [at[0] + (wrist[0] - at[0]) * t, at[1] + (wrist[1] - at[1]) * t]; bar(p, r, away(r, from + (to - from) * t, long * (0.55 + 0.45 * t)), 4, i % 2 ? f : lit(f, 0.72), 1.4) }
  for (let i = 0; i <= n; i++) { const t = i / n, r: Pt = [at[0] + (wrist[0] - at[0]) * t, at[1] + (wrist[1] - at[1]) * t]; bar(p, r, away(r, from + (to - from) * t, long * 0.34), 3, i % 2 ? lit(f, 1.18) : f, 1.5) }
  limb(p, [at, wrist], 2.6, rim)
}

/** Planeshift. */
export const PLANESHIFT = {
  // A smiling man in a dark hood with both hands raised, one lit gold and one blue: whatever you were going to say, he has said no to it.
  meddlingMage: {
    w: 50, h: 44, body: 28,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 20 : 24, foot = 41
      const hand = (q: Pixels, x: number, y: number, f: RGB, dir: number) => {
        q.rect(x - 2, y - 2, 5, 4, f); q.rect(x - 2, y - 5, 1, 3, f); q.rect(x, y - 6, 1, 4, lit(f, 1.4)); q.rect(x + 2, y - 5, 1, 3, f); q.rect(x + (dir > 0 ? -4 : 3), y - 2, 2, 1, f); q.rect(x - 1, y - 1, 3, 2, lit(f, 1.6))
      }
      const arm = (q: Pixels, sh: Pt, h: Pt, f: RGB, dir: number, lining: RGB) => {
        q.poly([[sh[0], sh[1] - 2], [h[0] - 3, h[1] + 3], [h[0] + 3, h[1] + 2], [h[0] + dir * 1, Math.min(h[1] + 13, 39)], [sh[0], sh[1] + 5]], ROBE)
        q.poly([[h[0] - 3, h[1] + 3], [h[0] + 3, h[1] + 2], [h[0] + dir * 1, h[1] + 9]], lining)
        q.rect(h[0] - 1, h[1] + 1, 3, 3, lit(f, 0.7)); hand(q, h[0], h[1], f, dir)
      }
      if (side) arm(p, [cx + 1, 25], [cx + 16, 13 + s * 2], CHILL, 1, hex('#35568f'))
      const m = man(p, { cx, foot, view, step, skin: hex('#e2a77f'), body: ROBE, legs: ROBE, robe: ROBE, trim: GOLD, bw: 10, torso: 8, leg: 8, bare: 'both' })
      const { hx, hy } = m
      if (!back) { // The lining shows where the robe falls open, and its edges are embroidered.
        const x = side ? cx + 3 : cx - 1; p.rect(x, m.top + 2, side ? 2 : 3, foot - m.top - 2, AMBER)
        for (let y = m.top + 1; y < foot; y += 2) { p.set(x - 1, y, GOLD); if (!side) p.set(x + 3, y, GOLD) }
      }
      p.poly([[hx - 2, hy + 8], [hx + 9, hy + 8], [cx + (side ? 5 : 8), m.top + 5], [cx - 8, m.top + 5]], slab(HOOD, cx - 8, 16))
      if (!back) p.poly([[hx + 1 + (side ? 3 : 0), hy + 8], [hx + 7, hy + 8], [hx + 4 + (side ? 2 : 0), hy + 13]], AMBER)
      if (back) { p.ellipse(hx + 4, hy + 3, 6, 7, ball(HOOD, hx + 4, hy + 3, 6, 7)); p.poly([[hx + 1, hy - 3], [hx + 4, hy - 6], [hx + 7, hy - 3]], HOOD); p.rect(hx + 3, hy + 1, 1, 9, lit(HOOD, 0.7)) }
      else if (side) {
        p.poly([[hx - 4, hy - 2], [hx + 1, hy - 5], [hx + 7, hy - 3], [hx + 8, hy + 1], [hx + 4, hy + 2], [hx + 3, hy + 9], [hx - 3, hy + 9], [hx - 4, hy + 4]], slab(HOOD, hx - 5, 15))
        p.line(hx + 7, hy - 1, hx + 4, hy + 2, AMBER); p.rect(hx + 3, hy + 2, 1, 6, AMBER)
        p.rect(hx + 6, hy + 2, 2, 1, INK); p.rect(hx + 5, hy + 7, 3, 1, WHITE); p.set(hx + 4, hy + 6, hex('#8a4a34')); p.set(hx + 8, hy + 5, hex('#e2a77f'))
      } else {
        p.ellipse(hx + 4, hy + 3, 7, 7.5, (x, y) => (x >= hx && x < hx + 8 && y >= hy + 1 && y < hy + 9 ? null : x < hx + 1 ? lit(HOOD, 1.2) : x > hx + 7 ? lit(HOOD, 0.75) : HOOD))
        p.poly([[hx + 1, hy - 3], [hx + 4, hy - 6], [hx + 7, hy - 3]], HOOD); p.rect(hx, hy + 1, 8, 1, AMBER); p.rect(hx - 1, hy + 2, 1, 6, AMBER); p.rect(hx + 8, hy + 2, 1, 6, lit(AMBER, 0.75))
        p.rect(hx + 1, hy + 3, 2, 1, INK); p.rect(hx + 5, hy + (step === 2 ? 2 : 3), 2, 1, INK) // One eyebrow goes up.
        p.rect(hx + 2, hy + 7, 4, 1, WHITE); p.set(hx + 1, hy + 6, hex('#8a4a34')); p.set(hx + 6, hy + 6, hex('#8a4a34'))
      }
      if (side) before(p, q => arm(q, [cx - 2, 29], [cx + 14, 29 - s], GLEAM, 1, AMBER))
      else {
        const [l, r] = back ? [CHILL, GLEAM] : [GLEAM, CHILL], [li, ri] = back ? [ROBE, ROBE] : [AMBER, hex('#35568f')]
        arm(p, [cx - 5, 25], [cx - 14, 14 - s * 2], l, -1, li); arm(p, [cx + 5, 25], [cx + 14, 14 + s * 2], r, 1, ri)
      }
    },
    spark(p, view, step) {
      const s = legs(step), at: [number, number, RGB][] = view === 'side' ? [[34, 29 - s, GLEAM], [36, 13 + s * 2, CHILL]] : view === 'back' ? [[10, 14 - s * 2, CHILL], [38, 14 + s * 2, GLEAM]] : [[10, 14 - s * 2, GLEAM], [38, 14 + s * 2, CHILL]]
      for (const [x, y, f] of at) for (const [i, [u, v]] of ([[-5, -4], [4, -7], [-2, -9], [5, -1], [1, -8]] as Pt[]).entries()) if ((i + step) % 3) p.set(x + u, Math.max(1, y + v - (step + i) % 2), i % 2 ? WHITE : f)
    },
  },
  // A mauve face with its nose in the air, in a ruff of black quills, between enormous brown wings; from one yellow talon hangs the boot of the last man she met.
  cavernHarpy: {
    w: 62, h: 60, body: 31, flies: true,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = side ? 34 : 31, y = 30 + sink(step), up = [0, 0.9, 0.3, -0.8][step]
      const leg = (x: number, d: number) => {
        limb(p, [[x, y + 9], [x + d, y + 13]], 5, PLUME); if (!back) p.rect(x + d - 1, y + 15, 2, 4, TALON); const fy = y + 18
        p.rect(x + d - 3, fy, 6, 2, TALON); for (const u of [-3, 0, 2]) p.rect(x + d + u, fy + 2, 1, 2, lit(TALON, 0.75))
      }
      const boot = (x: number) => { p.rect(x - 2, y + 20, 5, 1, GOLD); p.rect(x - 2, y + 21, 4, 3, WOOD); p.rect(x - 2, y + 24, 7, 2, lit(WOOD, 0.85)); p.rect(x - 2, y + 26, 7, 1, INK); p.set(x - 1, y + 22, lit(WOOD, 1.3)) }
      if (side) {
        wing(p, [cx - 1, y - 2], [cx - 4, y - 12 - up * 3], 0.47 + up * 0.03, 0.7 + up * 0.03, 15, lit(PLUME, 0.8), DOWN)
        for (let i = 0; i < 4; i++) bar(p, [cx - 4, y + 7], [cx - 15 + i * 2, y + 9 + i * 3], 4, i % 2 ? QUILL : PLUME, 1.5)
        leg(cx + 2, 4 + s); orb(p, cx - 1, y + 3, 6, 8, DOWN)
        for (const [u, v] of [[-3, 0], [1, 2], [-2, 5], [2, 7], [-1, 9]]) p.line(cx + u, y + v, cx + u - 1, y + v + 2, QUILL)
        boot(cx + 1 - s); leg(cx - 2, 2 - s)
        limb(p, [[cx + 1, y - 3], [cx + 4, y - 8]], 5, DOWN)
        for (let i = 0; i < 6; i++) bar(p, [cx + 4, y - 11], away([cx + 4, y - 11], 0.4 + i * 0.075, 7 + (i % 2) * 2), 3, i % 2 ? QUILL : PLUME, 1)
        p.rect(cx + 3, y - 14, 6, 8, MAUVE); p.rect(cx + 4, y - 15, 4, 1, lit(MAUVE, 1.2)); p.rect(cx + 9, y - 11, 1, 3, MAUVE); p.set(cx + 10, y - 9, lit(MAUVE, 0.85)); p.rect(cx + 3, y - 14, 2, 7, QUILL); p.set(cx + 5, y - 12, QUILL)
        p.rect(cx + 6, y - 13, 3, 1, QUILL); p.rect(cx + 7, y - 12, 1, 2, FLAME); p.rect(cx + 7, y - 7, 2, 1, hex('#8c4a5c'))
        before(p, q => wing(q, [cx - 1, y - 1], [cx - 11, y - 3 - up * 6], 0.36 + up * 0.05, 0.52 + up * 0.04, 18, PLUME, lit(DOWN, 1.1)))
        return
      }
      for (const d of [-1, 1]) { const f = (t: number) => (d > 0 ? t : 0.5 - t); wing(p, [cx + d * 4, y - 2], [cx + d * 14, y - 9 - up * 5], f(0.22), f(-0.1 - up * 0.03), 17, d > 0 ? lit(PLUME, 0.88) : PLUME, DOWN) }
      if (!back) for (let i = 0; i < 3; i++) bar(p, [cx, y + 6], [cx - 6 + i * 6, y + 15], 5, QUILL, 2)
      boot(back ? cx + 4 : cx - 5); leg(cx - 3, -1); leg(cx + 3, 1)
      orb(p, cx, y + 3, 6, 8, back ? PLUME : DOWN)
      if (back) { for (let i = 0; i < 5; i++) bar(p, [cx, y + 5], [cx - 8 + i * 4, y + 17 + (i % 2)], 4, i % 2 ? PLUME : QUILL, 2) }
      for (const [u, v] of [[-3, -1], [2, 0], [-1, 3], [3, 4], [-4, 5], [0, 8]]) p.line(cx + u, y + v, cx + u, y + v + 2, back ? lit(PLUME, 1.25) : QUILL)
      p.rect(cx - 2, y - 7, 4, 4, DOWN)
      for (let i = 0; i < 9; i++) bar(p, [cx, y - 9], away([cx, y - 9], 0.46 + i * 0.0725, 10 + (i % 2) * 2.5), 3.4, i % 2 ? QUILL : PLUME, 1)
      if (back) p.ellipse(cx, y - 9, 5, 5, ball(QUILL, cx, y - 9, 5, 5))
      else {
        p.rect(cx - 3, y - 14, 6, 9, MAUVE); p.rect(cx - 4, y - 13, 8, 6, MAUVE); p.rect(cx + 2, y - 13, 2, 6, lit(MAUVE, 0.82))
        p.rect(cx - 1, y - 15, 2, 3, QUILL); p.set(cx - 4, y - 13, QUILL); p.set(cx + 3, y - 13, QUILL); p.rect(cx - 3, y - 11, 2, 1, QUILL); p.rect(cx + 1, y - 11, 2, 1, QUILL)
        p.rect(cx - 3, y - 10, 2, 1, FLAME); p.rect(cx + 1, y - 10, 2, 1, FLAME); p.rect(cx - 1, y - 10, 2, 3, lit(MAUVE, 1.25)); p.rect(cx - 1, y - 6, 2, 1, hex('#8c4a5c'))
      }
    },
  },
  // A red lizard all neck and shoulders, with a mane of spines and a mouth that is never quite out.
  flametongueKavu: {
    w: 68, h: 46, body: 29, glow: 0.08,
    paint(p, view, step) {
      const s = legs(step), d = sink(step), back = view === 'back', dim = lit(HIDE, 0.7), foot = 43
      const paw = (x: number, y: number, f: RGB) => { p.rect(x - 2, y - 2, 6, 3, f); for (const u of [-2, 1, 3]) p.rect(x + u, y, 1, 1, CLAWS) }
      if (view === 'side') {
        const hip: Pt = [16, 28 + d], sh: Pt = [31, 24 + d], head: Pt = [40, 12 + d]
        along(p, [14, 28 + d], [6, 32], [3, 24 - s * 2], 4, 1, (i, x, y, r) => (i % 4 ? ball(HIDE, x, y, r, r) : MANE))
        limb(p, [[20, 31 + d], [17 + s * 2, 36], [21 - s * 4, foot - 2]], 5, dim); paw(22 - s * 4, foot, dim)
        limb(p, [[34, 27 + d], [40 - s * 2, 32], [42 + s * 4, foot - 2 - (s > 0 ? 2 : 0)]], 4, dim); paw(43 + s * 4, foot - (s > 0 ? 2 : 0), dim)
        orb(p, 23, 27 + d, 11, 6.5, HIDE); orb(p, hip[0], hip[1] + 1, 6.5, 6.5, HIDE); orb(p, sh[0], sh[1], 8, 8, HIDE)
        along(p, [30, 21 + d], [32, 14 + d], head, 7.5, 6, (_, x, y, r) => ball(HIDE, x, y, r, r)); along(p, [36, 26 + d], [38, 21 + d], [42, 17 + d], 3, 2, () => BELLY)
        for (let i = 0; i < 7; i++) { const [x, y] = curve([20, 23 + d], [25, 10 + d], [38, 6 + d], i / 6); bar(p, [x + 2, y + 2], [x - 7 - (i % 2) * 2, y - 2 - i * 0.3], 5, i % 2 ? MANE : lit(MANE, 1.25), 1) }
        p.poly([[36, 7 + d], [44, 5 + d], [52, 7 + d], [53, 11 + d], [44, 13 + d]], ball(HIDE, 45, 9 + d, 9, 6)); p.poly([[38, 14 + d], [44, 14 + d], [50, 19 + d], [47, 22 + d], [39, 19 + d]], lit(HIDE, 0.85))
        p.poly([[43, 13 + d], [52, 11 + d], [50, 19 + d]], EMBER); p.rect(45, 12 + d, 5, 4, FLAME)
        for (const x of [47, 49, 51]) p.set(x, 11 + d, WHITE); p.rect(45, 7 + d, 3, 2, FLAME); p.set(47, 8 + d, INK); p.line(43, 6 + d, 48, 6 + d, MANE); p.set(51, 8 + d, CLAWS)
        before(p, q => { limb(q, [[hip[0] + 1, 31 + d], [hip[0] - 2 - s * 2, 36], [hip[0] + 1 + s * 4, foot - 2 - (s < 0 ? 2 : 0)]], 6, HIDE); const x = hip[0] + 2 + s * 4, y = foot - (s < 0 ? 2 : 0); q.rect(x - 2, y - 2, 7, 3, HIDE); for (const u of [-1, 2, 4]) q.rect(x + u, y, 1, 1, CLAWS) })
        before(p, q => { const x = 34 - s * 4; limb(q, [[31, 26 + d], [28 + s, 33], [x, foot - 2]], 5, lit(HIDE, 1.12)); q.rect(x - 2, foot - 2, 7, 3, lit(HIDE, 1.12)); for (const u of [-1, 2, 4]) q.rect(x + u, foot, 1, 1, CLAWS) })
        return
      }
      const cx = 34
      if (!back) along(p, [cx + 6, 34], [cx + 20, 36], [cx + 19, 24 - s * 2], 3.5, 1, i => (i % 4 ? dim : MANE))
      for (const e of [-1, 1]) { const up = s * e > 0 ? 2 : 0; limb(p, [[cx + e * 5, 31], [cx + e * 11, 35], [cx + e * 9, foot - 2 - up]], 6, e > 0 ? dim : HIDE); paw(cx + e * 9 - 1, foot - up, e > 0 ? dim : HIDE) }
      orb(p, cx, 29 + d, 9.5, 9, HIDE); if (!back) p.ellipse(cx, 32 + d, 5, 6, (_, y) => (y % 3 ? BELLY : lit(BELLY, 0.88)))
      for (const e of [-1, 1]) { const up = s * e < 0 ? 3 : 0; limb(p, [[cx + e * 9, 24 + d], [cx + e * 16, 30 - up / 2], [cx + e * 15, foot - 3 - up]], 5, e > 0 ? lit(HIDE, 0.82) : lit(HIDE, 1.1)); paw(cx + e * 15 - 1, foot - 1 - up, e > 0 ? lit(HIDE, 0.82) : HIDE) }
      const hy = 15 + d
      for (let i = 0; i < 9; i++) bar(p, [cx, hy], away([cx, hy], 0.42 + i * 0.0825, 11.5 + (i % 2) * 1.5), 5, i % 2 ? MANE : lit(MANE, 1.25), 1)
      if (back) {
        orb(p, cx, hy + 2, 8, 8, HIDE)
        for (let j = 0; j < 5; j++) before(p, q => { for (const e of j < 4 ? [-1, 0, 1] : [0]) { const x = cx + e * (5.5 + j * 0.7), y = hy - 7 + j * 5 + (e ? 0 : 2); bar(q, [x, y], [x + e * 2.5, y + 8], 5, e ? MANE : lit(MANE, 1.25), 1) } })
        before(p, q => along(q, [cx, 34 + d], [cx + 3, 42], [cx + 13 + s, 40], 4, 1, (i, x, y, r) => (i % 5 ? ball(HIDE, x, y, r, r) : MANE))); return
      }
      orb(p, cx, hy, 8.5, 8, HIDE); p.ellipse(cx, hy + 4, 7, 6.5, lit(HIDE, 0.8)); p.ellipse(cx, hy + 4, 5.5, 5, CLAWS); p.ellipse(cx, hy + 5, 4.2, 3.6, EMBER); p.ellipse(cx, hy + 5.5, 2.4, 2.2, FLAME)
      for (const u of [-4, -2, 1, 3]) p.rect(cx + u, hy, 1, 2, WHITE); for (const u of [-3, 2]) p.set(cx + u, hy + 8, WHITE)
      for (const e of [-1, 1]) { p.rect(cx + (e < 0 ? -6 : 3), hy - 4, 3, 2, FLAME); p.set(cx + (e < 0 ? -4 : 3), hy - 3, INK); p.line(cx + e * 7 - (e > 0 ? 1 : 0), hy - 6, cx + e * 2 - (e > 0 ? 1 : 0), hy - 4, MANE); p.set(cx + (e < 0 ? -2 : 1), hy - 2, CLAWS) }
    },
    spark(p, view, step) {
      const d = sink(step), t = [0, 2, 1, 3][step]
      if (view === 'side') {
        const y = 15 + d, u = 60 + t; p.poly([[49, y - 2], [56, y - 5], [u + 2, y - 4 + (t % 2) * 2], [u - 2, y - 1], [u + 3, y + 1], [u - 3, y + 2], [u - 1, y + 5], [54, y + 4], [49, y + 2]], EMBER)
        p.poly([[48, y - 1], [55, y - 3], [u - 4, y - 1], [55, y + 2], [49, y + 1]], FLAME); p.rect(50, y - 1, 4, 1, WHITE)
        for (const [u, v] of [[52, 22], [56, 23 + t], [62, 19 - t], [54, 27 + t]]) p.set(u, v + d, (u + step) % 2 ? FLAME : EMBER)
      } else if (view === 'front') {
        const y = 20 + d; p.poly([[30, y], [38, y], [36, y + 5], [37 - (t % 2) * 4, y + 9 + t], [32 + (t % 2), y + 5], [31, y + 6]], EMBER); p.poly([[32, y - 1], [36, y - 1], [35, y + 4], [33, y + 5 + (t % 2)]], FLAME)
        for (const [u, v] of [[28, 8 - t], [40, 6 + t], [31, 12 + t]]) p.set(u, y + v, (u + step) % 3 ? EMBER : FLAME)
      }
    },
  },
  // A tall quiet lady of root and moss, crowned with twigs, with a long spear and a hem that feels its way along; one of her saplings has come too.
  nemata: {
    w: 48, h: 62, body: 31,
    paint(p, view, step) {
      const s = legs(step), side = view === 'side', back = view === 'back', cx = 23, foot = 58, top = 24 + sink(step), dim = lit(ROOT, 0.7), moss = lit(ROOT, 1.25)
      const spear = (q: Pixels, a: Pt, b: Pt) => { bar(q, a, b, 2.4, WOOD); const n = Math.hypot(b[0] - a[0], b[1] - a[1]), u = (b[0] - a[0]) / n, v = (b[1] - a[1]) / n; q.poly([[b[0] - v * 2.6, b[1] + u * 2.6], [b[0] + u * 8, b[1] + v * 8], [b[0] + v * 2.6, b[1] - u * 2.6], [b[0] - u * 2, b[1] - v * 2]], hex('#dfe0b0')) }
      // The rootlets of the hem, each with a mind of its own.
      for (let i = 0; i < 8; i++) { const e = i < 4 ? -1 : 1, k = i < 4 ? 3 - i : i - 4, u = Math.sin(i * 2.1 + step * 1.57) * 2, x = cx + e * (6 + k * 3.6), y = foot - (k % 2 ? 3 : 0); along(p, [cx + e * (2 + k), foot - 12], [cx + e * (6 + k * 1.5), y], [x, y - 1], 2, 1.2, () => (i % 2 ? BARK : TWIG), 14); along(p, [x, y - 1], [x + e * 3, y - 1], [x + e * 2 + u * 0.5, y - 4 - Math.abs(u)], 1.2, 0.8, () => (i % 2 ? BARK : TWIG), 8) }
      const wide = side ? 6 : 8
      p.poly([[cx - wide + 1, top + 2], [cx + wide - 1, top + 2], [cx + wide - 1, top + 14], [cx + wide + 2, foot - 5], [cx + wide - 2, foot - 1], [cx + 3, foot - 4], [cx, foot], [cx - 4, foot - 4], [cx - wide + 2, foot - 1], [cx - wide - 2, foot - 5], [cx - wide + 1, top + 14]], (x, y) => { const k = Math.floor(x + Math.sin(y * 0.35 + x * 0.2) * 1.6 - cx + 60) % 5; return k === 0 ? BARK : k === 2 ? moss : x > cx + wide * 0.4 ? dim : ROOT })
      orb(p, cx, top + 3, side ? 6 : 9, 4, ROOT)
      for (let i = 0; i < 4; i++) { const x = cx - 9 + i * 5; p.line(x, top + 16 + i * 4 % 9, x + 3, top + 19 + i * 4 % 9, i % 2 ? SPROUT : moss, 2) }
      const hx = cx + (side ? 2 : 0), hy = top - 5
      // The crown: twigs that curl out and up all around.
      for (const e of [-1, 1]) for (let k = 0; k < 3; k++) { // Each bends out, then up, and curls in at the end.
        const x = hx + e * (3.5 + k * 6.5) + (step === 1 ? 0.5 : step === 3 ? -0.5 : 0), y = hy - 14 + k * k * 1.8, f = k % 2 ? TWIG : BARK
        along(p, [hx + e * (1 + k * 1.5), hy - 4], [hx + e * (3 + k * 6.5), hy - 5 + k * 0.5], [x, y], 0.9, 0.7, () => f, 24); p.rect(x - e, y - 1, 1, 1, f); p.rect(x - e * 2, y, 1, 1, f)
        if (k) { p.rect(x + (e > 0 ? 1 : -2), y - 2, 2, 2, SPROUT); p.line(hx + e * (k * 5), hy - 5, hx + e * (k * 5 - 1), hy - 9 + k, f) }
      }
      p.ellipse(hx, hy - 4, 5.5, 2, BARK)
      if (back) { orb(p, hx, hy, 5, 5.5, BARK); for (let i = 0; i < 5; i++) along(p, [hx - 4 + i * 2, hy], [hx - 5 + i * 2.6, hy + 7], [hx - 6 + i * 3, hy + 13 + (i % 2) * 2], 1.2, 0.8, () => (i % 2 ? TWIG : BARK), 12) }
      else {
        orb(p, hx, hy, side ? 4.5 : 4.8, 5.5, FACE)
        if (side) { p.rect(hx - 5, hy - 4, 4, 9, BARK); p.rect(hx + 4, hy - 1, 2, 2, FACE); p.rect(hx + 1, hy - 2, 3, 2, INK); p.set(hx + 2, hy - 1, WHITE) }
        else { p.line(hx - 5, hy - 4, hx - 2, hy - 3, BARK); p.line(hx + 4, hy - 4, hx + 1, hy - 3, BARK); p.rect(hx - 4, hy - 2, 3, 2, INK); p.rect(hx + 1, hy - 2, 3, 2, INK); if (step !== 2) { p.set(hx - 2, hy - 1, WHITE); p.set(hx + 1, hy - 1, WHITE) } p.rect(hx - 1, hy, 2, 2, lit(FACE, 0.78)) }
        for (let i = 0; i < 5; i++) along(p, [hx - 3 + i * 1.5 + (side ? 1 : 0), hy + 4], [hx - 4 + i * 2, hy + 8], [hx - 5 + i * 2.6 + s * 0.6, hy + 11 + (i % 2) * 2], 1.1, 0.7, () => (i % 2 ? TWIG : BARK), 10)
      }
      const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, f: RGB) => { limb(q, [a, b, c], 3.6, f); p.set(b[0], b[1], SPROUT); q.rect(c[0] - 1, c[1] - 2, 4, 4, FACE) }
      if (side) before(p, q => { spear(q, [cx + 1 + s, foot - 2], [cx + 14 + s, top - 4]); arm(q, [cx - 1, top + 3], [cx + 1, top + 11], [cx + 8 + s, top + 11], lit(ROOT, 1.1)) })
      else {
        const e = back ? -1 : 1
        before(p, q => { spear(q, [cx - e * 13, foot - 3], [cx + e * 14, top - 3 + s]); arm(q, [cx + e * 8, top + 3], [cx + e * 12, top + 10], [cx + e * 6, top + 11], back ? ROOT : dim); arm(q, [cx - e * 8, top + 3], [cx - e * 11, top + 12], [cx - e * 4, top + 21], back ? dim : lit(ROOT, 1.1)) })
      }
      // The sapling, at her heel.
      const bx = back ? 6 : side ? 6 : 40, by = foot - 1 - sink(step + 1) * 2
      before(p, q => {
        q.rect(bx - 2, by, 2, 2 + (foot - 1 - by), BARK); q.rect(bx + 2, by, 2, 2 + (foot - 1 - by), BARK); orb(q, bx + 0.5, by - 3, 4, 4, SPROUT); q.line(bx, by - 7, bx, by - 9, BARK); q.rect(bx - 3, by - 11, 3, 2, SPROUT); q.rect(bx + 1, by - 10, 3, 2, lit(SPROUT, 0.8))
        if (side) q.rect(bx + 2, by - 4, 1, 2, INK); else if (!back) { q.rect(bx - 2, by - 4, 1, 2, INK); q.rect(bx + 2, by - 4, 1, 2, INK) }
      })
    },
  },
  // What is left of a dragon after an engine has been put in it: brass, rivets and tattered sails about a great grinning skull that it carries low.
  draco: {
    w: 72, h: 56, body: 29,
    paint(p, view, step) {
      const s = legs(step), d = sink(step), back = view === 'back', foot = 53, dim = lit(PLATE, 0.62)
      const joint = (q: Pixels, x: number, y: number, r: number) => { q.ellipse(x, y, r, r, BRASS); q.ellipse(x, y, r - 1.4, r - 1.4, SOCKET); q.rect(x - 0.5, y - 0.5, 1, 1, lit(BRASS, 1.4)) }
      const claw = (q: Pixels, x: number, y: number, f: RGB) => { q.rect(x - 3, y - 2, 8, 3, f); for (const u of [-3, 0, 3]) q.rect(x + u, y, 2, 1, SKULL) }
      // A sail between iron ribs, in rags along the bottom.
      const sail = (q: Pixels, at: Pt, wrist: Pt, ends: Pt[], f: RGB) => {
        const rim: Pt[] = [at, wrist]; ends.forEach((e, i) => { rim.push(e); const n = ends[i + 1]; if (n) rim.push([(e[0] + n[0]) / 2 * 0.72 + wrist[0] * 0.28, (e[1] + n[1]) / 2 * 0.72 + wrist[1] * 0.28]) })
        q.poly(rim, (x, y) => (((x * 3 + y * 7) % 41) < 2 ? lit(f, 0.55) : (x + y * 2) % 11 < 4 ? lit(f, 0.82) : f)); for (const e of ends) bar(q, wrist, e, 1.6, dim); bar(q, at, wrist, 3, PLATE); q.ellipse(wrist[0], wrist[1], 1.8, 1.8, BRASS); q.rect(wrist[0] - 1, wrist[1] - 4, 2, 3, SKULL)
      }
      if (view === 'side') {
        const flap = [0, 1, 0, -1][step]
        sail(p, [32, 21 + d], [30, 8 - flap], [[48, 4 - flap], [50, 14], [40, 22]], lit(SAIL, 0.75))
        along(p, [18, 31 + d], [6, 34], [3, 20 - s * 2], 4, 1.2, i => (i % 3 ? PLATE : SOCKET), 21); bar(p, [3, 20 - s * 2], [5, 14 - s * 2], 3, SKULL, 1)
        limb(p, [[24, 33 + d], [22 + s * 2, 41], [27 - s * 4, foot - 2]], 4.5, dim); claw(p, 28 - s * 4, foot, dim)
        limb(p, [[42, 30 + d], [46 - s * 2, 38], [44 + s * 4, foot - 2 - (s > 0 ? 2 : 0)]], 4, dim); claw(p, 45 + s * 4, foot - (s > 0 ? 2 : 0), dim)
        p.ellipse(31, 29 + d, 14, 8.5, SOCKET); p.rect(25, 27 + d, 12, 6, RUST)
        for (let i = 0; i < 6; i++) along(p, [21 + i * 4.2, 21 + d], [24 + i * 4.2, 28 + d], [20 + i * 4.2, 36 + d], 1.3, 1, () => (i % 2 ? PLATE : lit(PLATE, 1.25)), 14)
        along(p, [14, 28 + d], [28, 15 + d], [44, 24 + d], 3.4, 3.4, (i, x, y, r) => (i % 4 ? ball(PLATE, x, y, r, r) : BRASS), 28); for (let i = 0; i < 6; i++) { const [x, y] = curve([14, 26 + d], [28, 12 + d], [44, 21 + d], i / 5); bar(p, [x, y], [x - 2, y - 5], 3, SKULL, 1) }
        along(p, [42, 24 + d], [54, 14 + d], [58, 27 + d], 4.6, 3.2, (i, x, y, r) => (i % 4 ? ball(PLATE, x, y, r, r) : SOCKET), 22)
        for (const i of [3, 9, 15]) { const [x, y] = curve([42, 20 + d], [55, 10 + d], [61, 24 + d], i / 20); bar(p, [x, y], [x + 1, y - 4], 2.6, SKULL, 1) }
        before(p, q => {
          const x = 57, y = 31 + d, jaw = step % 2
          q.poly([[x - 3, y + 3], [x + 9, y + 6 + jaw], [x + 8, y + 9 + jaw], [x - 1, y + 9 + jaw]], lit(SKULL, 0.78)); orb(q, x, y, 6.5, 6, SKULL); q.poly([[x + 2, y - 4], [x + 11, y + 1], [x + 12, y + 5], [x + 1, y + 5]], SKULL)
          q.ellipse(x + 2, y - 0.5, 2.6, 2.6, SOCKET); q.rect(x + 9, y + 1, 2, 1, SOCKET); q.rect(x + 1, y + 5, 11, 1, SOCKET); for (let i = 0; i < 5; i++) q.rect(x + 2 + i * 2, y + 4, 1, 2, WHITE); for (let i = 0; i < 3; i++) q.rect(x + 3 + i * 2, y + 6 + jaw, 1, 1, WHITE)
          bar(q, [x - 3, y - 3], [x - 7, y - 9], 3, RUST, 1); bar(q, [x, y - 4], [x - 2, y - 11], 3, SKULL, 1); joint(q, x - 4, y + 3, 2.6)
        })
        before(p, q => { limb(q, [[20, 32 + d], [14 - s * 2, 40], [18 + s * 4, foot - 2 - (s < 0 ? 2 : 0)]], 5.5, PLATE); bar(q, [18, 36 + d], [15 - s, 45], 2.4, RUST); claw(q, 19 + s * 4, foot - (s < 0 ? 2 : 0), PLATE); joint(q, 20, 32 + d, 4.2) })
        before(p, q => { limb(q, [[40, 27 + d], [37 + s, 37], [40 - s * 4, foot - 2]], 4.6, lit(PLATE, 1.12)); bar(q, [40, 31 + d], [38 + s, 38], 2, BRASS); claw(q, 41 - s * 4, foot, lit(PLATE, 1.12)); joint(q, 40, 27 + d, 3.8) })
        before(p, q => sail(q, [33, 19 + d], [22, 7 - flap], [[6, 6 - flap], [7, 17 - flap], [16, 24]], SAIL))
        return
      }
      const cx = 36, flap = [0, 1, 0, -1][step]
      for (const e of [-1, 1]) sail(p, [cx + e * 6, 20 + d], [cx + e * 17, 7 - flap], [[cx + e * 32, 7 - flap], [cx + e * 33, 21 - flap], [cx + e * 24, 32 - flap], [cx + e * 13, 30]], e > 0 ? lit(SAIL, 0.85) : SAIL)
      if (!back) along(p, [cx - 5, 40], [cx - 22, 46], [cx - 25, 36 - s * 2], 3, 1, i => (i % 3 ? dim : SOCKET), 18)
      for (const e of [-1, 1]) { const u = s * e > 0 ? 2 : 0, f = e > 0 ? lit(PLATE, 0.8) : PLATE; limb(p, [[cx + e * 7, 34 + d], [cx + e * 14, 42 - u], [cx + e * 11, foot - 2 - u]], 5, f); bar(p, [cx + e * 9, 37 + d], [cx + e * 13, 43 - u], 2, RUST); claw(p, cx + e * 11 - 1, foot - u, f); joint(p, cx + e * 9, 35 + d, 3.6) }
      p.ellipse(cx, 30 + d, 11, 11, back ? PLATE : SOCKET); if (!back) p.rect(cx - 4, 31 + d, 8, 9, RUST)
      for (let i = 0; i < 5; i++) for (const e of [-1, 1]) along(p, [cx + e * 2, 22 + d + i * 4], [cx + e * (9 - i * 0.4), 21 + d + i * 4], [cx + e * (9 - i), 26 + d + i * 4], 1.3, 1, () => (e > 0 ? dim : back ? lit(PLATE, 1.25) : PLATE), 12)
      for (const e of [-1, 1]) joint(p, cx + e * 10, 23 + d, 4)
      if (back) {
        along(p, [cx, 14 + d], [cx, 30], [cx, 40 + d], 4, 4, (i, x, y, r) => (i % 4 ? ball(PLATE, x, y, r, r) : BRASS), 24); for (let i = 0; i < 5; i++) bar(p, [cx, 20 + d + i * 6], [cx, 13 + d + i * 6], 4, SKULL, 1)
        orb(p, cx, 13 + d, 5, 5, SKULL); bar(p, [cx - 3, 11 + d], [cx - 7, 4 + d], 3, RUST, 1); bar(p, [cx + 3, 11 + d], [cx + 7, 4 + d], 3, RUST, 1)
        before(p, q => along(q, [cx, 38 + d], [cx + 2, 50], [cx + 20 + s, 49 - s], 4, 1.2, i => (i % 3 ? PLATE : SOCKET), 21)); return
      }
      before(p, q => along(q, [cx, 20 + d], [cx, 14 + d], [cx, 26 + d], 5, 4, (i, x, y, r) => (i % 3 ? ball(PLATE, x, y, r, r) : BRASS), 14))
      before(p, q => {
        const y = 29 + d, jaw = step % 2
        bar(q, [cx - 5, y - 4], [cx - 11, y - 12], 4, RUST, 1); bar(q, [cx + 4, y - 4], [cx + 11, y - 12], 4, RUST, 1); bar(q, [cx, y - 5], [cx, y - 12], 4, SKULL, 1)
        for (const e of [-1, 1]) { bar(q, [cx + e * 7, y + 2], [cx + e * 13, y + 3], 3, RUST, 1); bar(q, [cx + e * 6, y + 6], [cx + e * 11, y + 9], 3, RUST, 1) }
        q.poly([[cx - 6, y + 8], [cx + 6, y + 8], [cx + 4, y + 15 + jaw], [cx - 4, y + 15 + jaw]], lit(SKULL, 0.75))
        q.poly([[cx - 6, y - 7], [cx + 6, y - 7], [cx + 10, y - 2], [cx + 8, y + 4], [cx + 6, y + 11], [cx - 6, y + 11], [cx - 8, y + 4], [cx - 10, y - 2]], ball(SKULL, cx, y, 10, 10)); q.poly([[cx - 2, y - 7], [cx + 2, y - 7], [cx + 3, y + 5], [cx + 5, y + 9], [cx - 5, y + 9], [cx - 3, y + 5]], lit(SKULL, 1.2))
        for (const e of [-1, 1]) { q.ellipse(cx + e * 5.5, y, 3, 2.8, SOCKET); bar(q, [cx + e * 2, y - 1], [cx + e * 9, y - 4], 2.4, lit(SKULL, 0.8), 1.4); q.rect(cx + (e < 0 ? -4 : 2), y + 7, 2, 1, SOCKET) }
        q.rect(cx - 6, y + 11, 12, 1 + jaw, SOCKET); for (let i = 0; i < 6; i++) { q.rect(cx - 6 + i * 2, y + 10, 1, 2, WHITE); if (i && i < 5) q.rect(cx - 5 + i * 2, y + 11 + jaw, 1, 1, WHITE) }
      })
    },
    spark(p, view, step) {
      const d = sink(step), f = hex(step === 2 ? '#7fae4a' : '#c8ff6a')
      if (view === 'side') p.rect(58, 30 + d, 2, 2, f); else if (view === 'front') for (const x of [30, 41]) p.rect(x, 29 + d, 2, 1, f)
    },
  },
} satisfies Record<string, Beast>
