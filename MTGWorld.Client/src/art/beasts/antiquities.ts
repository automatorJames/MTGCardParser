import { type Fill, hex, lit, mix, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, INK, legs, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Spot = [number, number]
/** A pipe from here to there, as thick any way it runs, lit from above. */
const tube = (p: Pixels, pts: Spot[], w: number, f: RGB, edge = false) => {
  const r = w / 2, go = (d: number, n: number, c: RGB) => { for (let i = 0; i + 1 < pts.length; i++) { const [a, b] = pts[i], [u, v] = pts[i + 1], k = Math.max(1, Math.ceil(Math.max(Math.abs(u - a), Math.abs(v - b)))); for (let j = 0; j <= k; j++) p.rect(Math.round(a + (u - a) * j / k - r) + d, Math.round(b + (v - b) * j / k - r) + d, n, n, c) } }
  if (edge) go(-1, w + 2, lit(f, 0.42))
  go(0, w, lit(f, 0.66)); go(0, w - 1, f); if (w > 3) go(1, 1, lit(f, 1.35))
}

/** Su-Chi's crown, seen from anywhere: P and B are its branches, r and R the brain in it. */
const CAGE = [
  '......PP.......PP......',
  '.....PP.PP...PP.PP.....',
  '.PP..B...PPPPP...B..PP.',
  '.BP.BB....B.B....BB.PB.',
  '..B..B...BB.BB...B..B..',
  '..BB.BBBBB...BBBBB.BB..',
  '...BBB..rBrrrBr..BBB...',
  '...BB.rrrrBrRBrrr.BB...',
  '....BrrRrrrBrrrRrrB....',
  '....BrrrRrrBrrRrrrB....',
  '....BBrrrrRBrrrrrBB....',
  '.....BBBBBBBBBBBBB.....',
]

/** Antiquities. */
export const ANTIQUITIES = {
  /** A riveted copper boiler with two nuts for eyes, a jaw like a crown, a smoking chimney, and three arms: a claw, a star and a pincer. */
  triskelion: { w: 62, h: 54, body: 38, spark(p, view, step) {
    const x = view === 'back' ? 42 : 19
    for (let i = 0; i < 3; i++) { const t = ((step + i * 1.4) % 4) / 4; p.ellipse(x + 1 + Math.sin(i * 2 + step) * 1.4 + t * 3, 9 - t * 5, 1.4 + t * 1.6, 1.2 + t, lit(hex('#8a5a4c'), 1 - t * 0.3)) }
  }, paint(p, view, step) {
    const cx = 31, foot = 52, copper = hex('#c67d42'), dark = lit(copper, 0.55), rivet = hex('#f3c890'), black = hex('#2a2024'), s = legs(step), j = sink(step), side = view === 'side', back = view === 'back', d = back ? -1 : 1, top = 23 + j, hem = 46 + j
    const star = (x: number, y: number) => { const pts: Spot[] = []; for (let i = 0; i < 10; i++) { const a = i * 0.628 + 0.3 + step * 0.2, r = i % 2 ? 3.6 : 8; pts.push([x + Math.cos(a) * r, y + Math.sin(a) * r]) } p.poly(pts.map(([a, b]): Spot => [x + (a - x) * 1.25, y + (b - y) * 1.25]), dark); p.poly(pts, ball(lit(copper, 1.15), x, y, 6, 6)); p.ellipse(x, y, 2, 2, dark) }
    // Two jaws, open the way the arm points.
    const claw = (x: number, y: number, u: number, v: number, r: number) => { for (const k of [-1, 1]) tube(p, [[x, y], [x + (u * 0.3 + v * k * 1.1) * r, y + (v * 0.3 - u * k * 1.1) * r], [x + (u * 1.6 + v * k) * r, y + (v * 1.6 - u * k) * r]], r > 3 ? 3 : 2, lit(copper, 1.1)) }
    const ring = (x: number, y: number) => p.rect(x - 3, y - 1, 6, 3, black)
    const clawArm = () => { const sx = cx + (side ? 0 : -9 * d), ex = sx + (side ? 12 : -9 * d), hx = ex + (side ? 6 : -1 * d), y = top + 5; tube(p, [[sx, y], [ex, y + 3 + s], [hx, y - (side ? 4 : 7) + s * 2]], 5, copper, side); orb(p, sx, y, 4, 4, lit(copper, 1.1)); orb(p, ex, y + 3 + s, 3.4, 3.4, copper); ring(hx, y - (side ? 3 : 5) + s * 2); claw(hx, y - (side ? 7 : 9) + s * 2, side ? 0.2 : -0.2 * d, -1, 4) }
    const starArm = () => { const sx = cx + (side ? 5 : 7 * d), hx = sx + (side ? 14 : 12 * d), y = top + 6; orb(p, sx, y, 5.2, 5.2, dark); tube(p, [[sx, y], [hx, y + 9 - s]], 6, copper, true); orb(p, sx, y, 4.2, 4.2, lit(copper, 1.1)); ring((sx + hx) / 2, y + 5 - s * 0.5); star(hx + 1 * d, y + 11 - s) }
    const third = () => { const sx = cx + (side ? -5 : 7 * d), hx = sx + (side ? -9 : 12 * d), y = top + 3; tube(p, [[sx, y], [hx, y + 1 + s]], 4, lit(copper, 0.85)); p.rect(hx - 2 * (side ? -1 : d), y - 1 + s, 2, 5, black); claw(hx, y + 1 + s, side ? -1 : d, 0.1, 3) }
    const chimney = () => { const x = cx + (side ? -11 : -11 * d); p.rect(x - 1, 9 + j, 4, 22, slab(lit(copper, 0.85), x - 1, 4)); p.rect(x - 2, 9 + j, 6, 2, copper); p.rect(x - 1, 15 + j, 4, 1, dark) }
    third(); if (!back) chimney(); if (side || back) starArm(); if (back) clawArm()
    // Two stumps to go on, under the skirt of the boiler.
    for (const k of [-1, 1]) { const up = k === s ? 2 : 0, x = side ? cx - 3 + k * s * 3 : cx + k * 6 - 3; p.rect(x, hem - 1, 7, foot - hem - up + 2, slab(k < 0 ? copper : lit(copper, 0.75), x, 7)); p.rect(x - 1, foot - 1 - up, 9, 2, black) }
    const a = side ? 7 : 8, b = side ? 11 : 13
    p.poly([[cx - a, top], [cx + a, top], [cx + b, hem], [cx - b, hem]], slab(copper, cx - b + 2, b * 2 - 4))
    p.rect(cx - b + 1, top + 16, b * 2 - 2, 2, black); p.rect(cx - b, hem - 1, b * 2, 1, dark); p.rect(cx - a - 1, top + 9, a * 2 + 3, 1, dark); p.rect(cx + 1, top + 1, 1, 8, dark); p.rect(cx - 5, top + 10, 1, 6, dark)
    for (const [u, v] of [[-6, 2], [-6, 6], [3, 2], [3, 7], [-8, 11], [-8, 14], [-3, 11], [6, 11], [6, 14], [-9, 20], [-3, 20], [3, 20], [9, 20]]) if (Math.abs(u) < b - 1) p.set(cx + u, top + v, rivet)
    if (back) { p.rect(cx - 5, top + 3, 9, 8, dark); p.rect(cx - 4, top + 4, 7, 6, copper); p.set(cx + 1, top + 7, rivet); chimney() }
    const hy = 7 + j; p.rect(cx - a, top - 2, a * 2, 2, black)
    p.poly([[cx - 6, hy + 14], [cx - 6, hy + 3], [cx - 4, hy], [cx + 4, hy], [cx + 6, hy + 3], [cx + 6, hy + 14]], slab(copper, cx - 6, 12)); for (const u of [-4, 0, 4]) p.set(cx + u, hy + 1, rivet)
    // The jaw stands up in points all around.
    for (const [v, f] of [[0, lit(copper, 0.42)], [2, slab(lit(copper, 1.2), cx - 9, 18)]] as [number, Fill][]) for (let u = -9; u < 9; u += 6) p.poly([[cx + u - (v ? 0 : 1), hy + 10 + v], [cx + u + 3, hy + 6 + v], [cx + u + 6 + (v ? 0 : 1), hy + 10 + v]], f)
    p.rect(cx - 9, hy + 10, 18, 4, slab(lit(copper, 1.2), cx - 9, 18)); p.rect(cx - 9, hy + 13, 18, 1, dark); for (const u of [-6, -2, 2, 6]) p.set(cx + u, hy + 11, rivet)
    const nut = (x: number) => { p.ellipse(x, hy + 3.5, 2.6, 2.6, hex('#ffe3b8')); p.rect(x - 1, hy + 3, 2, 2, INK) }
    if (side) { nut(cx + 5) } else if (!back) { nut(cx - 3.5); nut(cx + 2.5) }
    if (side) clawArm(); else if (!back) { clawArm(); starArm() }
  } },

  /** A hulk of blue-black metal with its brain on show under a cage of branches, a heavy brow, fangs, and a long white plate down one side. */
  suChi: { w: 52, h: 54, body: 38, paint(p, view, step) {
    const cx = 26, foot = 52, deep = hex('#1f3060'), blue = hex('#2f63ad'), pale = hex('#78bdf0'), brain = hex('#f2a59a'), bone = hex('#f4f6fa'), s = legs(step), side = view === 'side', back = view === 'back', y = foot - 21 + sink(step), hip = foot - 10
    const arm = (x: number, a: number, f: number, dir: number) => { const c = lit(deep, f); orb(p, x, y - 3, 6, 6, lit(blue, f * 0.8)); tube(p, [[x, y], [x + dir * 2 + (side ? a * 2 : 0), y + 8]], 7, c); tube(p, [[x + dir * 2 + (side ? a * 2 : 0), y + 8], [x + dir + (side ? a * 4 : 0), y + 14 - (side ? 0 : a)]], 6, lit(blue, f * 0.85)); for (const u of [-3, 0, 2]) p.rect(x + dir + (side ? a * 4 : 0) + u, y + 17 - (side ? 0 : a), 1, 2, pale) }
    if (side) { arm(cx + 2, -s, 0.7, 1); p.rect(cx - 5 - s * 3, hip, 8, 11 - (s > 0 ? 1 : 0), lit(deep, 0.7)); p.rect(cx - 4 + s * 3, hip, 9, 11 - (s < 0 ? 1 : 0), slab(deep, cx - 4 + s * 3, 9)) }
    else for (const k of [-1, 1]) p.rect(cx + k * 6 - 4, hip, 8, 11 - (k === s ? 2 : 0), slab(k < 0 ? deep : lit(deep, 0.75), cx + k * 6 - 4, 8))
    if (side) { orb(p, cx - 1, y + 4, 9, 10, deep); orb(p, cx - 1, y - 2, 11, 9, deep) } else { orb(p, cx, y + 5, 11, 9, deep); orb(p, cx, y - 2, 16, 9, deep) }
    const hx = cx + (side ? 8 : 0), hy = y - 11
    // The plate, and the hooks that hold it.
    const plate = () => { if (side) { p.poly([[cx + 5, y - 5], [cx + 10, y - 5], [cx + 9, y + 11], [cx + 6, y + 11]], bone); for (const v of [1, 6]) p.poly([[cx + 3, y + v + 3], [cx + 8, y + v + 2], [cx + 4, y + v - 1]], pale) } else { p.poly([[cx - 10, hy + 1], [cx - 4, hy + 8], [cx - 3, y + 13], [cx - 9, y + 13], [cx - 10, y - 2]], bone); p.rect(cx - 6, y + 5, 1, 8, deep); for (const [u, k] of [[-12, 1], [0, -1]]) for (const v of [1, 7]) p.poly([[cx + u - k, y + v + 3], [cx + u + k * 4, y + v + 1], [cx + u, y + v - 3]], pale) } }
    if (!back) plate(); else { for (let v = -6; v < 12; v += 4) p.poly([[cx - 2, y + v + 3], [cx, y + v - 1], [cx + 2, y + v + 3]], blue) }
    if (!side) { arm(cx - 16, s, 1.1, -1); arm(cx + 16, -s, 0.8, 1) }
    // The brain, which beats, and the branches over it.
    const from = side ? 3 : 0, tint: Record<string, RGB> = { P: pale, B: blue, r: step % 2 ? lit(brain, 1.3) : brain, R: hex('#c9605c') }
    CAGE.forEach((row, v) => [...row.slice(from, row.length - from)].forEach((c, u) => { if (tint[c]) p.set(hx - 11 + from + u, hy - 14 + v, tint[c]) }))
    if (back) { orb(p, hx, hy + 1, 8.6, 5.4, blue); p.poly([[hx - 7, hy], [hx - 13, hy - 9], [hx - 9, hy + 4]], blue); p.poly([[hx + 7, hy], [hx + 13, hy - 9], [hx + 9, hy + 4]], lit(blue, 0.8)); return }
    const eye = hex('#f4f3a0')
    if (side) {
      p.poly([[hx - 8, hy - 2], [hx - 13, hy - 10], [hx - 4, hy - 4]], blue)
      p.poly([[hx - 8, hy - 3], [hx + 5, hy - 2], [hx + 11, hy + 3], [hx + 10, hy + 7], [hx - 2, hy + 8], [hx - 8, hy + 4]], blue); p.poly([[hx - 7, hy - 3], [hx + 4, hy - 5], [hx + 10, hy + 1], [hx + 4, hy + 1]], pale); p.poly([[hx - 8, hy + 1], [hx - 2, hy + 3], [hx - 1, hy + 10], [hx - 5, hy + 8]], bone)
      p.rect(hx + 3, hy + 1, 4, 2, INK); p.rect(hx + 4, hy + 1, 3, 2, eye); p.set(hx + 5, hy + 2, INK); p.rect(hx + 1, hy + 6, 9, 1, INK); p.rect(hx + 8, hy + 6, 1, 4, bone); p.rect(hx + 4, hy + 6, 1, 3, bone); arm(cx - 3, s, 1.15, 0); return
    }
    p.poly([[hx - 8, hy], [hx - 14, hy - 9], [hx - 5, hy - 3]], blue); p.poly([[hx + 8, hy], [hx + 13, hy - 8], [hx + 5, hy - 3]], lit(blue, 0.8))
    p.poly([[hx - 9, hy - 2], [hx + 9, hy - 2], [hx + 8, hy + 4], [hx + 4, hy + 9], [hx - 4, hy + 9], [hx - 8, hy + 4]], slab(blue, hx - 9, 18)); p.poly([[hx - 10, hy], [hx - 7, hy + 3], [hx - 5, hy + 10], [hx - 9, hy + 9]], bone); p.line(hx - 8, hy + 3, hx - 5, hy + 9, deep)
    p.rect(hx - 7, hy + 1, 5, 3, INK); p.rect(hx + 3, hy + 1, 5, 3, INK); p.rect(hx - 6, hy + 2, 3, 2, eye); p.rect(hx + 4, hy + 2, 3, 2, eye); p.set(hx - 5, hy + 2, INK); p.set(hx + 5, hy + 2, INK)
    p.poly([[hx - 11, hy - 5], [hx, hy - 1], [hx + 11, hy - 5], [hx + 8, hy + 1], [hx + 2, hy + 3], [hx - 2, hy + 3], [hx - 8, hy + 1]], pale); p.poly([[hx - 2, hy + 3], [hx + 2, hy + 3], [hx + 3, hy + 6], [hx - 3, hy + 6]], lit(blue, 1.2)); p.poly([[hx - 4, hy + 7], [hx + 4, hy + 7], [hx + 3, hy + 10], [hx - 3, hy + 10]], INK); p.rect(hx - 4, hy + 6, 2, 3, bone); p.rect(hx - 3, hy + 9, 1, 2, bone); p.rect(hx + 2, hy + 6, 2, 3, bone); p.rect(hx + 2, hy + 9, 1, 2, bone)
  } },

  /** A giant of dark stone with fire in its cracks, arms thrown wide over the little flames about its feet. */
  colossusOfSardia: { w: 72, h: 68, body: 44, glow: 0.12, spark(p, view, step) {
    const row = view === 'side' ? [-18, -11, -3, 6, 13, 19] : [-25, -17, -9, 0, 9, 17, 25]
    row.forEach((u, i) => { const t = 5 + 4 * Math.abs(Math.sin(i * 2.3 + step * 1.6)) + (i % 2) * 2, x = 36 + u, l = Math.sin(i + step * 1.6) * 1.5, y = 67 - (i % 2); p.poly([[x - 3, y], [x + l, y - t], [x + 3, y]], hex('#e2501e')); p.poly([[x - 2, y], [x + l * 0.6, y - t * 0.7], [x + 2, y]], EMBER); p.poly([[x - 1, y], [x + l * 0.3, y - t * 0.45], [x + 1.5, y]], hex('#fff0a0')) })
    for (let i = 0; i < 7; i++) p.set(36 + Math.sin(i * 2.4) * 30, 52 - ((i * 9 + step * 3) % 44), i % 2 ? EMBER : hex('#e2501e'))
  }, paint(p, view, step) {
    const cx = 36, foot = 66, stone = hex('#4a3a48'), ember = hex('#e2501e'), cap = hex('#2f3a62'), s = legs(step), side = view === 'side', back = view === 'back', j = sink(step), top = 22 + j, hip = 47 + j
    // It reddens downward, where the fires are.
    const hot = (f: number, l: number, w: number): Fill => (x, y) => { const c = mix(stone, hex('#a83c22'), Math.max(0, Math.min(0.85, (Math.floor(y / 3) * 3 - 34) / 30))); return lit(c, f * (x < l + w * 0.25 ? 1.18 : x > l + w * 0.7 ? 0.72 : 1)) }
    const crack = (...pts: Spot[]) => { for (let i = 0; i + 1 < pts.length; i++) p.line(pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1], i % 2 ? EMBER : ember) }
    const leg = (x: number, w: number, up: number, f: number) => { p.rect(x, hip - 2, w, foot - hip + 3 - up, hot(f, x, w)); p.rect(x - 1, foot - 3 - up, w + 2, 4, hot(f * 1.1, x, w)); crack([x + 3, hip + 5], [x + 5, hip + 9], [x + 3, hip + 13]) }
    const arm = (x: number, y: number, k: number, lift: number, f: number) => {
      const c = lit(stone, f), e: Spot = [x + k * 9, y + 7 - lift * 0.5], h: Spot = [x + k * (side ? 17 : 15), y - 7 - lift]; orb(p, x, y, 5.5, 5, c); tube(p, [[x, y], e], 7, c); tube(p, [e, h], 6, c); orb(p, h[0], h[1], 3.6, 3.6, c)
      for (const [u, v] of [[-3, -5], [0, -7], [3, -6], [5, -3]]) tube(p, [h, [h[0] + k * u, h[1] + v]], 2, lit(c, 1.15)); crack([x + k * 3, y + 4], [e[0], e[1] + 3], [h[0] + k * 2, h[1] + 3]); if (!back) crack([e[0] - k * 2, e[1]], [h[0] - k, h[1] + 4])
    }
    if (side) {
      arm(cx + 3, top + 5, 1, -s * 3 - 1, 0.7); leg(cx - 5 - s * 4, 9, s > 0 ? 2 : 0, 0.7); leg(cx - 5 + s * 4, 11, s < 0 ? 2 : 0, 1)
      p.poly([[cx - 8, top], [cx + 5, top - 1], [cx + 9, top + 6], [cx + 7, top + 13], [cx + 6, hip + 2], [cx - 7, hip + 2], [cx - 9, top + 9]], hot(1, cx - 9, 18)); crack([cx + 8, top + 9], [cx + 3, top + 11]); crack([cx + 1, top + 14], [cx + 4, top + 19], [cx + 1, top + 24]); crack([cx - 6, top + 8], [cx - 4, top + 14], [cx - 6, top + 19]); arm(cx - 2, top + 7, 1, s * 3 - 7, 1.1)
    } else {
      leg(cx - 12, 11, s > 0 ? 3 : 0, 1.05); leg(cx + 1, 11, s < 0 ? 3 : 0, 0.8)
      arm(cx - 12, top + 4, -1, s * 3, 1.08); arm(cx + 12, top + 4, 1, -s * 3, 0.85)
      p.poly([[cx - 15, top + 1], [cx - 6, top - 2], [cx + 6, top - 2], [cx + 15, top + 1], [cx + 13, top + 11], [cx + 10, top + 18], [cx + 11, hip + 2], [cx - 11, hip + 2], [cx - 10, top + 18], [cx - 13, top + 11]], hot(1, cx - 13, 26))
      if (back) { p.rect(cx, top + 2, 1, 22, lit(stone, 0.6)); crack([cx - 8, top + 4], [cx - 4, top + 10], [cx - 7, top + 17]); crack([cx + 7, top + 6], [cx + 3, top + 12], [cx + 6, top + 20]) }
      else { p.rect(cx - 10, top + 10, 8, 1, ember); p.rect(cx + 2, top + 10, 8, 1, ember); p.rect(cx - 8, top + 11, 5, 1, EMBER); p.rect(cx + 3, top + 11, 5, 1, EMBER); p.rect(cx, top + 4, 1, 14, lit(stone, 0.6)); crack([cx - 6, top + 1], [cx - 8, top + 5], [cx - 5, top + 8]); crack([cx + 6, top + 1], [cx + 8, top + 6]); crack([cx - 5, top + 16], [cx, top + 19], [cx + 5, top + 16]); crack([cx - 6, top + 20], [cx - 3, top + 25]); crack([cx + 7, top + 19], [cx + 4, top + 25]) }
    }
    const hx = cx + (side ? 2 : 0), hy = top - 9; p.rect(hx - 4, top - 4, 7, 5, lit(stone, 0.7))
    orb(p, hx, hy, 7, 8.4, stone); p.poly([[hx - 7, hy - 1], [hx - 6, hy - 6], [hx - 2, hy - 9], [hx + 3, hy - 9], [hx + 6, hy - 6], [hx + 7, hy - 2]], slab(cap, hx - 7, 14)); crack([hx - 3, hy - 8], [hx - 1, hy - 5], [hx - 4, hy - 3])
    if (back) return
    const gaze = hex('#ffd070')
    if (side) { p.rect(hx + 2, hy - 1, 6, 2, lit(stone, 0.5)); p.rect(hx + 4, hy, 3, 1, gaze); p.rect(hx + 6, hy + 1, 3, 3, stone); p.rect(hx + 3, hy + 5, 5, 1, EMBER); p.set(hx + 2, hy + 6, ember); p.set(hx + 1, hy + 2, ember); return }
    p.rect(hx - 6, hy - 1, 12, 2, lit(stone, 0.5)); p.rect(hx - 5, hy, 3, 1, gaze); p.rect(hx + 2, hy, 3, 1, gaze); p.rect(hx - 1, hy + 1, 2, 3, lit(stone, 1.25)); p.rect(hx - 3, hy + 5, 6, 1, EMBER); p.set(hx - 4, hy + 6, ember); p.set(hx + 3, hy + 6, ember); p.set(hx - 5, hy + 3, ember); p.set(hx + 4, hy + 3, ember)
  } },

  /** A drawing that got off the page: a kite of sticks on two webbed yellow wings, with the joints for a pair of worried eyes. */
  ornithopter: { w: 64, h: 44, body: 35, flies: true, paint(p, view, step) {
    const cx = 32, stick = hex('#7a5a34'), pole = hex('#a37c48'), sail = hex('#fff6dc'), gold = hex('#f0ae34'), up = [0, 6, 2, -5][step % 4], side = view === 'side', back = view === 'back', j = sink(step)
    // Ribs like a fan from the joint, and the cloth hung between them.
    const wing = (x: number, y: number, k: number, long: number, f: number) => {
      const tip: Spot = [x + k * long, y - 1 - up], ends: Spot[] = [tip, [x + k * long * 0.86, y + 8 - up * 0.9], [x + k * long * 0.6, y + 12 - up * 0.6], [x + k * long * 0.32, y + 13 - up * 0.2], [x + k * long * 0.04, y + 14]], rim: Spot[] = [[x, y]]
      ends.forEach((e, i) => { rim.push(e); const n = ends[i + 1]; if (n) rim.push([(e[0] + n[0]) / 2 * 0.84 + x * 0.16, (e[1] + n[1]) / 2 * 0.84 + y * 0.16]) })
      p.poly(rim, (a, b) => { const t = Math.hypot(a - x, b - y) / long; return lit(t < 0.42 || (t < 0.6 && (a + b) % 2 === 0) ? gold : sail, f) }); for (const e of ends) p.line(x, y, e[0], e[1], lit(stick, f)); p.line(x, y - 1, tip[0], tip[1] - 1, lit(pole, f), 1)
    }
    const ball = (x: number, y: number, u: number) => { orb(p, x, y, 3.3, 3.3, WHITE); if (!back) p.rect(x + u - 1, y - 1, 2, 2, INK) }
    if (side) {
      const n: Spot = [cx + 14, 7 + j], t: Spot = [cx - 8, 41], m: Spot = [cx + 2, 22 + j]
      wing(cx + 2, 20 + j, -1, 20, 0.78); tube(p, [n, [cx + 8, 21 + j], t], 2, stick); tube(p, [n, [cx - 1, 16 + j], [cx - 14, 39 - j]], 2, pole); p.line(cx - 1, 16 + j, cx + 8, 21 + j, pole, 1)
      p.poly([[n[0] - 6, n[1] - 2], [n[0] + 1, n[1] - 4], [n[0] + 6, n[1]], [n[0], n[1] + 3]], gold); p.rect(n[0] - 3, n[1] - 1, 7, 1, sail); wing(m[0] - 2, m[1], -1, 25, 1); ball(m[0] + 2, m[1] - 1, 2); return
    }
    wing(cx - 9, 23 + j, -1, 20, 1); wing(cx + 9, 23 + j, 1, 20, 0.92)
    for (const k of [-1, 1]) { tube(p, [[cx + k - 1, 7 + j], [cx + k * 10, 22 + j]], 2, stick); p.line(cx + k * 3, 24 + j, cx + k * 10, 22 + j, pole, 2); tube(p, [[cx, 6 + j], [cx + k * 4, 13 + j], [cx + k * 3, 24 + j], [cx + k * (5 + step % 2), 41]], 2, pole) }
    p.rect(cx - 4, 24 + j, 8, 1, stick); p.rect(cx - 4, 33, 8, 1, STEEL); p.poly([[cx - 7, 4 + j], [cx, 2 + j], [cx + 7, 4 + j], [cx, 8 + j]], gold); p.rect(cx - 4, 4 + j, 8, 1, sail)
    ball(cx - 10, 22 + j, 1); ball(cx + 10, 22 + j, -1)
  } },

  /** Nearly all grin: two rows of teeth from ear to ear, amber eyes, veins, and a cog with a bite out of it. */
  atog: { w: 48, h: 44, body: 32, paint(p, view, step) {
    const cx = 24, foot = 42, skin = hex('#625ca8'), vein = hex('#4a4488'), pale = hex('#8f8ad0'), tooth = hex('#f4ecd2'), gum = hex('#1e1428'), amber = hex('#f08020'), s = legs(step), j = sink(step), side = view === 'side', back = view === 'back', hip = foot - 5
    // The cog, bitten.
    const cog = (x: number, y: number, k: number) => { for (let i = 0; i < 8; i++) { const a = i * 0.785 + 0.39; p.rect(x + Math.cos(a) * 6 - 1, y + Math.sin(a) * 6 - 1, 3, 3, hex('#b98d3e')) } p.ellipse(x, y, 5.4, 5.4, ball(hex('#c9a04a'), x, y, 5, 5)); p.ellipse(x, y, 2, 2, INK); for (let v = -8; v < 0; v++) for (let u = 0; u < 9; u++) if ((u - 6) ** 2 + (v + 6) ** 2 < 27) p.set(x + u * k - (k < 0 ? 1 : 0), y + v, INK, 0) }
    const limb = (pts: Spot[], f: number) => { tube(p, pts, 3, lit(skin, f)); const [x, y] = pts[pts.length - 1]; for (const u of [-2, 0, 2]) p.rect(x + u - 0.5, y + 1, 1, 2, tooth) }
    if (side) { limb([[cx + 1, hip - 8], [cx + 6, hip - 4 + s], [cx + 9 - s, hip - 5]], 0.7); tube(p, [[cx - 1, hip - 2], [cx + 1 - s * 3, foot - 1]], 3, lit(skin, 0.7)); p.rect(cx - 1 - s * 3, foot - 1, 6, 2, lit(skin, 0.7)) }
    else for (const k of [-1, 1]) { const up = k === s ? 2 : 0; tube(p, [[cx + k * 2, hip - 2], [cx + k * 6, hip + 1 - up], [cx + k * 5, foot - 1 - up]], 3, lit(skin, k < 0 ? 1 : 0.8)); p.rect(cx + k * 6 - 3, foot - 1 - up, 6, 2, lit(skin, k < 0 ? 1.1 : 0.85)) }
    orb(p, cx - (side ? 2 : 0), hip - 4, side ? 5 : 6, 6, skin)
    if (side) { tube(p, [[cx - 3, hip - 2], [cx - 3 + s * 3, foot - 1]], 4, skin); p.rect(cx - 5 + s * 3, foot - 1, 7, 2, lit(skin, 1.1)) }
    if (!side) { const k = back ? 1 : -1; limb([[cx - k * 5, hip - 7], [cx - k * 10, hip - 3], [cx - k * 11, hip + 1 - s]], back ? 1 : 0.8); cog(cx + k * 14, hip - 1 + s, k); limb([[cx + k * 5, hip - 7], [cx + k * 9, hip - 3], [cx + k * 11, hip + 1 + s]], back ? 0.8 : 1) }
    const y = 2 + j
    if (side) {
      const x = cx + 1
      p.poly([[x - 9, y + 5], [x - 3, y], [x + 3, y + 1], [x + 7, y + 7], [x + 13, y + 11], [x + 15, y + 15], [x - 8, y + 15], [x - 15, y + 11], [x - 10, y + 10]], ball(skin, x, y + 9, 13, 11)); p.poly([[x - 9, y + 15], [x + 14, y + 16], [x + 12, y + 23], [x + 5, y + 27], [x - 4, y + 25]], ball(lit(skin, 0.9), x, y + 20, 12, 8))
      for (let u = -9; u <= 11; u++) { const m = y + 19 - Math.round(((13 - u) / 22) ** 2 * 6), t = u < -6 ? 1 : 3; p.rect(x + u, m - t, 1, t * 2 + j, gum); if ((u + 9) % 3) { p.rect(x + u, m - t, 1, t - 1, tooth); p.rect(x + u, m + 1 + j, 1, t - 1, tooth) } }
      p.poly([[x - 2, y + 10], [x - 2, y + 6], [x + 1, y + 3], [x + 5, y + 4], [x + 9, y + 11]], ball(amber, x + 2, y + 7, 5, 4)); p.rect(x, y + 5, 2, 2, hex('#ffe9a0')); p.rect(x + 4, y + 7, 2, 3, INK); p.set(x + 12, y + 12, INK)
      for (const [a, b, c, e] of [[-6, 4, -3, 8], [-3, 8, -5, 11], [-3, 2, -4, 4], [2, 23, 4, 26]]) p.line(x + a, y + b, x + c, y + e, vein)
      cog(cx + 13, hip - 4 + s, 1); limb([[cx - 1, hip - 7], [cx + 4, hip - 2 + s], [cx + 9, hip - 3 + s]], 1.1); return
    }
    p.poly([[cx - 6, y + 1], [cx - 3, y], [cx + 3, y], [cx + 6, y + 1], [cx + 9, y + 6], [cx + 10, y + 11], [cx + 18, y + 11], [cx + 15, y + 16], [cx - 15, y + 16], [cx - 18, y + 11], [cx - 10, y + 11], [cx - 9, y + 6]], ball(skin, cx, y + 9, 15, 11)); p.poly([[cx - 14, y + 15], [cx + 14, y + 15], [cx + 12, y + 22], [cx + 6, y + 27 + j], [cx - 6, y + 27 + j], [cx - 12, y + 22]], ball(lit(skin, 0.92), cx, y + 20, 13, 8))
    for (const [a, b, c, e] of [[-4, 1, -5, 5], [-5, 5, -2, 8], [3, 1, 5, 4], [5, 4, 2, 8], [-13, 13, -9, 14], [13, 13, 9, 14], [-5, 24, -3, 27], [4, 23, 5, 26]]) p.line(cx + a, y + b, cx + c, y + e, vein)
    if (back) { for (const [a, b, c, e] of [[0, 4, 1, 12], [1, 12, -2, 18], [-7, 10, -4, 16], [7, 9, 5, 17]]) p.line(cx + a, y + b, cx + c, y + e, vein); return }
    p.rect(cx - 4, y + 2, 2, 1, pale)
    for (let u = -14; u < 14; u++) { const q = (u + 0.5) / 14, m = y + 20 - Math.round(q * q * 6), t = Math.abs(q) > 0.86 ? 1 : 3; p.rect(cx + u, m - t, 1, t * 2 + j, gum); if ((u + 15) % 3) { p.rect(cx + u, m - t, 1, t - 1, tooth); p.rect(cx + u, m + 1 + j, 1, t - 1, tooth) } }
    for (const k of [-1, 1]) { p.poly([[cx + k * 2.5, y + 11], [cx + k * 7, y + 4], [cx + k * 11, y + 4], [cx + k * 13, y + 8], [cx + k * 11, y + 11]], ball(amber, cx + k * 8, y + 8, 5, 4)); p.rect(cx + k * 9 - 1, y + 5, 2, 2, hex('#ffe9a0')); p.rect(cx + k * 7 - 1, y + 7, 2, 3, INK) }
    p.rect(cx - 2, y + 11, 1, 2, INK); p.rect(cx + 1, y + 11, 1, 2, INK)
  } },
} satisfies Record<string, Beast>
