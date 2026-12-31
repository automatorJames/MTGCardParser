import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, GOLD, INK, IRON, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

// Those who lodge in the keeps, one to each (world/guardians/lodgers.ts). Each is as large as the lord of the house, and has something of theirs.
// Besides the four steps there is a fifth picture of each, for when they have been beaten.

/** The step of that picture (Actor.pose). */
export const BEATEN = 4

type At = [number, number]

/** Something long and round through all of these points, as thick as is said for each part of the way. Lit from above and the left. */
function tube(p: Pixels, pts: At[], thick: (t: number) => number, f: RGB, each?: (x: number, y: number, r: number, i: number, n: number) => void) {
  const last = pts.length - 1, n = Math.ceil(pts.slice(1).reduce((s, [x, y], i) => s + Math.hypot(x - pts[i][0], y - pts[i][1]), 0) * 1.1), lo = lit(f, 0.68), hi = lit(f, 1.2)
  const at = (i: number): [number, number, number] => {
    const u = (i / n) * last, k = Math.min(last - 1, Math.floor(u)), t = u - k, [a, b, c, d] = [pts[Math.max(0, k - 1)], pts[k], pts[k + 1], pts[Math.min(last, k + 2)]]
    const way = (j: 0 | 1) => 0.5 * (2 * b[j] + (c[j] - a[j]) * t + (2 * a[j] - 5 * b[j] + 4 * c[j] - d[j]) * t * t + (3 * b[j] - a[j] - 3 * c[j] + d[j]) * t * t * t)
    return [way(0), way(1), thick(i / n)]
  }
  for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); p.ellipse(x, y, r, r, lo) }
  for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); p.ellipse(x - r * 0.18, y - r * 0.2, r * 0.78, r * 0.78, f) }
  for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); if (r > 1.8) p.ellipse(x - r * 0.38, y - r * 0.4, r * 0.34, r * 0.34, hi) }
  if (each) for (let i = 0; i <= n; i++) { const [x, y, r] = at(i); each(x, y, r, i, n) }
}
/** Light about something, only where nothing is painted. */
const shine = (p: Pixels, x: number, y: number, f: RGB) => { if (x > 0 && y > 0 && x < p.w - 1 && y < p.h - 1 && !p.solid(x, y)) p.set(x, y, f) }

const TAWNY = hex('#a67c54'), DUSK = hex('#6d4f3f'), CREAM = hex('#f3e6c8'), NIGHT = hex('#36407f'), AMBER = hex('#f2a02c'), PINK = hex('#e58aa0'), BRASS = hex('#d9a43c'), SUN = hex('#ffd65a')
const SEA = hex('#5a63c4'), PALE = hex('#c9b8ee'), COMB = hex('#e23b3b'), CRIMSON = hex('#c2323a'), ROYAL = hex('#3a5fae'), LEAF = hex('#6fb244'), COPPER = hex('#b3643a'), VERDIGRIS = hex('#5fa58c'), MAW = hex('#6e1626')
const COAT = hex('#363349'), SKIN = hex('#dc9a90'), HORN = hex('#e2d3a4'), QUILL = hex('#2b2530'), DOWN = hex('#f1ebdf'), LENS = hex('#cfe9ec'), LEATHER = hex('#8f5634'), CORK = hex('#d0a06a')
const FUR = hex('#8a5a34'), OAK = hex('#a8703c'), CHIP = hex('#f0d29a'), TOOTH = hex('#f3a94a')

export const LODGERS_ART = {
  /** A stout owl in a nightcap and slippers. She has the sun in her lantern, asleep, and put it out with the thing on the long pole. */
  vesper: { w: 114, h: 98, body: 34, glow: 0.08, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 40 : back ? 54 : 59, foot = 95, swing = [0, 1, 0, -1, 0][step], lost = step === BEATEN, d = step === 2 || lost ? 1 : 0, yawn = step === 2, m = back ? -1 : 1
    const bars = (x: number, y: number): RGB => ((x + Math.floor(y / 5) * 3) % 9 < 3 && y % 5 < 2 ? DUSK : TAWNY)
    const flecks = (x: number, y: number): RGB => { const r = Math.floor(y / 6), u = (x + (r % 2) * 4 + 80) % 8, v = y - r * 6; return (v === 2 && (u === 2 || u === 4)) || (v === 3 && u === 3) ? DUSK : x > cx + (side ? 16 : 11) ? lit(CREAM, 0.82) : CREAM }
    const slipper = (x: number, up: number, out: number) => { p.ellipse(x, foot - 3 - up, 9, 4.6, lit(PINK, 0.8)); p.ellipse(x - 0.5, foot - 4 - up, 8, 3.6, PINK); if (back) return; for (const u of [-4, 0, 4]) { p.rect(x + u + out - 1, foot - 3 - up, 3, 3, AMBER); p.rect(x + u + out, foot - 1 - up, 1, 2, INK) } p.ellipse(x - out * 0.4, foot - 7 - up, 3, 2.6, WHITE) }
    const lantern = (x: number, y: number) => {
      x += swing; p.line(x - swing, y - 1, x, y + 3, INK, 1); p.ellipse(x + 0.5, y + 4, 3.4, 3, BRASS); p.ellipse(x + 0.5, y + 4, 1.8, 1.6, INK)
      p.poly([[x - 2, y + 6], [x + 3, y + 6], [x + 10, y + 12], [x - 9, y + 12]], slab(BRASS, x - 9, 19)); p.rect(x - 9, y + 12, 19, 18, hex('#ffe9a2')); p.rect(x - 9, y + 12, 19, 3, hex('#fff6d6'))
      // It has been a long day for it, but it wakes when she gives up.
      for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4 + 0.2; p.line(x + 0.5 + Math.cos(a) * 5, y + 21 + Math.sin(a) * 5, x + 0.5 + Math.cos(a) * 7.4, y + 21 + Math.sin(a) * 7.4, AMBER, 1) }
      p.ellipse(x + 0.5, y + 21, 6, 6, ball(hex('#ffc23a'), x, y + 21, 6, 6)); if (lost) { for (const u of [-3, 2]) p.rect(x + u, y + 19, 2, 3, INK); p.rect(x - 1, y + 23, 4, 1, INK); p.set(x - 2, y + 22, INK); p.set(x + 3, y + 22, INK) } else for (const u of [-3, 2]) { p.set(x + u - 1, y + 20, INK); p.set(x + u, y + 21, INK); p.set(x + u + 1, y + 21, INK); p.set(x + u + 2, y + 20, INK) } if (!lost) p.rect(x, y + 23, 2, yawn ? 2 : 1, hex('#a8481c'))
      for (const u of [-9, 8]) p.rect(x + u, y + 12, 2, 18, slab(BRASS, x + u, 2)); p.rect(x - 10, y + 30, 21, 3, slab(BRASS, x - 10, 21)); p.rect(x - 8, y + 33, 17, 1, lit(BRASS, 0.6))
    }
    const snuffer = (x: number, g: number) => {
      p.rect(x, 9, 3, foot - 8, slab(WOOD, x, 3)); for (const y of [16, 44, 80]) p.rect(x - 1, y, 5, 3, slab(BRASS, x - 1, 5)); p.poly([[x - 1, 10], [x + 1.5, 1], [x + 4, 10]], STEEL); p.rect(x + 2, 5, 1, 5, lit(STEEL, 0.7))
      const u = x + 1 + g * 10; p.line(x + 1, 17, x + 1 + g * 5, 12, BRASS, 2); p.line(x + 1 + g * 5, 12, u, 14, BRASS, 2); p.poly([[u - 1, 15], [u + 2, 15], [u + 8, 31], [u - 7, 31]], slab(lit(BRASS, 0.95), u - 7, 15)); p.rect(u - 8, 30, 17, 3, slab(lit(BRASS, 1.12), u - 8, 17)); p.rect(u - 6, 33, 13, 1, INK)
    }
    const cap = (x: number, y: number, g: number) => {
      tube(p, [[x - g * 5, y - 1], [x + g * 5, y - 4], [x + g * 19, y - 6 + d], [x + g * 27, y + 3 + swing], [x + g * 29, y + 15 + swing]], t => 11.4 * (1 - t) * (1 - t * 0.1) + 3 * t, NIGHT)
      for (const [u, v] of [[-10, -2], [-1, -9], [7, -3], [17, -9], [24, -1]]) { const a = x + g * u, b = y + v; p.rect(a - 1, b, 3, 1, FLAME); p.rect(a, b - 1, 1, 3, FLAME) }
      p.ellipse(x + g * 29, y + 18 + swing, 5, 5, lit(WHITE, 0.82)); p.ellipse(x + g * 29 - 0.8, y + 17.2 + swing, 3.8, 3.8, WHITE)
      const w = side ? 18 : 21; for (let u = -w; u <= w; u += 5) { const v = y + 7 - Math.sqrt(1 - (u / (w + 4)) ** 2) * 2 + 1; p.ellipse(x + u, v, 4, 4, lit(WHITE, u > 6 ? 0.76 : 0.86)); p.ellipse(x + u - 0.7, v - 0.8, 3, 3, lit(WHITE, u > 6 ? 0.9 : 1)) }
    }
    if (side) {
      lantern(cx + 51, 47); tube(p, [[cx + 8, 52 + d], [cx + 30, 57 + d], [cx + 49, 48 + d]], t => 6 - t * 2.6, lit(TAWNY, 0.78))
      p.poly([[cx - 20, 66], [cx - 34, 87], [cx - 22, 91], [cx - 8, 82]], (x, y) => ((x * 2 + y) % 9 < 3 ? DUSK : TAWNY)); slipper(cx + 9, step === 3 ? 2 : 0, 3); slipper(cx - 5, 0, 3)
      p.ellipse(cx, 66, 25, 26, ball(TAWNY, cx, 66, 25, 26)); p.poly([[cx + 6, 42], [cx + 20, 50], [cx + 25, 64], [cx + 22, 80], [cx + 10, 91], [cx + 4, 80]], flecks)
      snuffer(cx + 33, 1); tube(p, [[cx - 6, 52 + d], [cx + 2, 66], [cx + 16, 67], [cx + 32, 60 + d]], t => 8 - t * 4, TAWNY); for (const v of [0, 3, 6]) p.rect(cx + 31, 57 + v + d, 6, 2, AMBER)
      for (let i = 0; i < 6; i++) p.line(cx - 12 - i, 52 + i * 3, cx - 4 - i * 3, 70 + i * 2.6 + (step % 2), i % 2 ? DUSK : lit(TAWNY, 1.12), 4); orb(p, cx - 5, 53 + d, 11, 9, TAWNY)
      const hx = cx + 5, hy = 32 + d; orb(p, hx - 2, hy, 21, 18, TAWNY); for (let i = 0; i < 5; i++) p.line(hx - 18 + i * 2, hy + 6 + i * 2, hx - 12 + i * 3, hy + 9 + i * 2, DUSK)
      p.ellipse(hx + 9, hy + 2, 12.5, 14, DUSK); p.ellipse(hx + 10, hy + 2, 11.5, 13, CREAM)
      if (yawn) { p.poly([[hx + 17, hy + 1], [hx + 28, hy - 3], [hx + 20, hy + 5]], AMBER); p.poly([[hx + 17, hy + 4], [hx + 25, hy + 14], [hx + 15, hy + 12]], lit(AMBER, 0.8)); p.poly([[hx + 18, hy + 4], [hx + 23, hy + 9], [hx + 17, hy + 10]], hex('#8c1f2e')) } else { p.poly([[hx + 16, hy], [hx + 23, hy + 2], [hx + 25, hy + 11], [hx + 18, hy + 8]], ball(AMBER, hx + 20, hy + 4, 5, 6)) }
      p.ellipse(hx + 10, hy, 7, 7, DUSK); if (yawn || step === 1 || lost) { p.ellipse(hx + 10, hy, 6, 6, lit(TAWNY, 1.1)); p.line(hx + 5, hy + 2, hx + 15, hy + 2, INK, 1) } else { p.ellipse(hx + 10, hy, 6, 6, AMBER); p.ellipse(hx + 12, hy + 1, 3, 3.6, INK); p.rect(hx + 12, hy - 1, 2, 2, WHITE); if (step !== 3) p.poly([[hx + 3, hy - 7], [hx + 17, hy - 7], [hx + 17, hy], [hx + 4, hy - 1]], lit(TAWNY, 1.1)) }
      cap(hx - 3, 16 + d, -1); return
    }
    if (back) { lantern(cx - 41, 47); tube(p, [[cx - 20, 52 + d], [cx - 33, 58 + d], [cx - 41, 49 + d]], t => 6.4 - t * 3, TAWNY); snuffer(cx + 38, 1); tube(p, [[cx + 20, 52 + d], [cx + 32, 66], [cx + 39, 60 + d]], t => 7 - t * 3, lit(TAWNY, 0.8)) }
    slipper(cx - 11, step === 1 ? 2 : 0, 0); slipper(cx + 11, step === 3 ? 2 : 0, 0)
    if (back) p.poly([[cx - 10, 78], [cx + 10, 78], [cx + 13, 93], [cx - 13, 93]], (x, y) => ((y - 78) % 6 < 2 ? DUSK : x % 5 === 0 ? lit(TAWNY, 0.8) : TAWNY))
    p.ellipse(cx, 66, 29, 26, ball(TAWNY, cx, 66, 29, 26))
    if (back) { p.ellipse(cx, 64, 25, 23, (x, y) => (Math.abs(x - cx) < 1 ? DUSK : bars(x, y))) }
    else p.ellipse(cx, 69, 21, 22, flecks)
    // The wings at her sides, and what they hold.
    for (const g of [-1, 1]) for (let i = 0; i < 6; i++) p.line(cx + g * (22 + i * 0.8), 52 + i * 3, cx + g * (28 - i * 2.4), 70 + i * 3 + (step % 2), i % 2 ? DUSK : lit(TAWNY, g < 0 ? 1.1 : 0.85), 4)
    if (!back) {
      snuffer(cx - 40, -1); tube(p, [[cx - 20, 50 + d], [cx - 31, 66], [cx - 37, 62 + d]], t => 7.5 - t * 3, TAWNY); for (const v of [0, 3, 6]) p.rect(cx - 42, 57 + v + d, 6, 2, AMBER)
      lantern(cx + 41, 47); tube(p, [[cx + 20, 50 + d], [cx + 33, 58 + d], [cx + 41, 49 + d]], t => 7 - t * 3.4, lit(TAWNY, 0.88)); for (const v of [0, 3]) p.rect(cx + 38, 45 + v + d, 6, 2, AMBER)
    } else { for (const v of [0, 3, 6]) p.rect(cx + 37, 57 + v + d, 6, 2, AMBER) }
    const hy = 32 + d; orb(p, cx, hy, 25, 18, TAWNY)
    if (back) { p.ellipse(cx, hy + 1, 22, 16, bars); cap(cx, 16 + d, m); return }
    for (const g of [-1, 1]) p.ellipse(cx + g * 9.5, hy + 3, 13.5, 14, DUSK); for (const g of [-1, 1]) p.ellipse(cx + g * 9.5, hy + 3, 12.4, 12.8, g > 0 ? lit(CREAM, 0.92) : CREAM)
    for (const g of [-1, 1]) {
      const x = cx + g * 9.5, shut = yawn || lost || (step === 1 && g < 0), wide = step === 3; p.ellipse(x, hy + 1, 8.4, 8.4, DUSK)
      if (shut) { p.ellipse(x, hy + 1, 7.4, 7.4, lit(TAWNY, 1.12)); p.line(x - 6, hy + 2, x + 5, hy + 2, INK, 1); for (const u of [-6, -2, 2, 5]) p.set(x + u, hy + 3, INK) }
      else { p.ellipse(x, hy + 1, 7.4, 7.4, ball(AMBER, x, hy + 1, 8, 8)); p.ellipse(x - g * 0.6, hy + 2, wide ? 2.4 : 4, wide ? 2.4 : 4.4, INK); p.rect(x - 2, hy - (wide ? 0 : 1), 2, 2, WHITE); if (!wide) { p.poly([[x - 8, hy - 8], [x + 8, hy - 8], [x + 8, hy + (g > 0 ? 0 : -1)], [x - 8, hy + (g > 0 ? 0 : -1)]], (u, v) => (Math.hypot(u + 0.5 - x, v + 0.5 - hy - 1) < 7.6 ? lit(TAWNY, 1.12) : null)); p.rect(x - 7, hy - (g > 0 ? 0 : 1), 14, 1, INK) } }
      p.line(x - 4, hy + 11, x + 3, hy + 11, lit(CREAM, 0.72), 1)
    }
    if (yawn) { p.poly([[cx - 4, hy + 4], [cx, hy + 1], [cx + 5, hy + 4]], AMBER); p.ellipse(cx + 0.5, hy + 9, 4.6, 6, hex('#8c1f2e')); p.ellipse(cx + 0.5, hy + 12, 2.8, 2, PINK); p.poly([[cx - 4, hy + 13], [cx + 5, hy + 13], [cx + 0.5, hy + 18]], lit(AMBER, 0.85)) } else p.poly([[cx - 3, hy + 3], [cx + 0.5, hy], [cx + 4, hy + 3], [cx + 0.5, hy + 13]], ball(AMBER, cx, hy + 6, 4, 6))
    cap(cx, 16 + d, m)
  }, spark(p, view, step) {
    const x = (view === 'side' ? 91 : view === 'back' ? 13 : 100) + [0, 1, 0, -1, 0][step], y = 68; for (let i = 0; i < 12; i++) { const a = i * Math.PI / 6 + step * 0.13, r = i % 2 ? 14 : 16; for (let k = 0; k < (i % 2 ? 2 : 3); k++) shine(p, Math.round(x + Math.cos(a) * (r + k)), Math.round(y + Math.sin(a) * (r + k)), k ? FLAME : SUN) }
  } },

  /** One enormous arm, standing on its own, in a wig it has no right to. Two of its suckers are looking at you. */
  ninth: { w: 104, h: 98, body: 33, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 42 : back ? 46 : 57, foot = 95, s = [0, 1, 0, -1, 0][step], bang = step === 1, lost = step === BEATEN, m = side ? -1 : back ? -1 : 1, X = (x: number) => cx - m * x, hy = 33 + (bang ? 1 : 0), dark = lit(SEA, 0.68), low = bang ? 14 : lost ? 20 : step === 2 ? -5 : 0
    // The puddle it never quite leaves.
    p.ellipse(cx, foot - 2, 35, 4, hex('#6fa6d8')); p.ellipse(cx - 3, foot - 3, 30, 2.4, hex('#a9d4f0'))
    const cup = (x: number, y: number, r: number) => { p.ellipse(x, y, r, r * 0.9, lit(PALE, 0.78)); p.ellipse(x - 0.4, y - 0.4, r * 0.8, r * 0.72, PALE); if (r > 2.2) p.ellipse(x, y, r * 0.36, r * 0.32, lit(SEA, 0.55)) }
    // From under the wig out one way, down and round, as far as it will go.
    const reach = () => {
      tube(p, [[X(4), 24], [X(18), 20], [X(28), 30 + low * 0.3], [X(31), 46 + low * 0.8], [X(35), 60 + low], [X(44), 60 + low], [X(45), 51 + low]], t => 9.4 - t * 6, SEA, (u, v, r, i) => { if (!back && i % 9 === 4 && i > 20) cup(u + (side ? -1 : 1) * r * 0.45, v + r * 0.35, Math.max(1.1, r * 0.42)) })
      const y = 40 + low, h = X(41); p.line(X(41) - 1, 63 + low, X(41) - 1, y - 8, WOOD, 2); p.line(X(41) + 1, 63 + low, X(41) + 1, y - 8, lit(WOOD, 0.7)); p.rect(h - 9, y - 16, 19, 11, slab(lit(WOOD, 1.2), h - 9, 19)); p.rect(h - 9, y - 6, 19, 1, lit(WOOD, 0.6)); for (const u of [-10, 8]) p.rect(h + u, y - 17, 3, 13, slab(GOLD, h + u, 3)); p.rect(h - 1, y - 16, 3, 11, GOLD)
      tube(p, [[X(45), 54 + low], [X(43), 48 + low], [X(37), 49 + low]], t => 3.2 - t * 1.2, SEA)
    }
    const lean = side ? 3 : 0, body: At[] = [[cx - lean, 96], [cx - lean, 84], [cx + s - (side ? 6 : -3), 70], [cx + s * 2 - (side ? 1 : 3), 54], [cx + s + lean, hy + 6], [cx + lean, hy - 6]]
    if (!back) reach()
    const pairs: [number, number, number][] = []
    tube(p, body, t => 21 - t * 7, SEA, (x, y, r, i) => { if (i % 10 === 6 && y > hy + 22 && y < foot - 5) pairs.push([x, y, r]) })
    // Its broad end spreads over the floor.
    for (let y = 76; y < foot; y++) { const t = (y - 76) / (foot - 76), w = 20 + t * t * 13, c = cx - lean; for (let x = Math.round(c - w); x <= c + w; x++) { const u = (x - c) / w; if (y > 84 || Math.abs(u) > 0.75) p.set(x, y, u < -0.94 || u > 0.58 ? dark : u > -0.72 && u < -0.06 ? lit(SEA, 1.2) : SEA) } }
    p.ellipse(cx, foot - 1, 36, 3.4, (x, y) => (y < foot - 1 ? null : x < cx ? hex('#a9d4f0') : hex('#6fa6d8')))
    for (const [x, y, r] of [[-12, 62, 1.6], [13, 74, 2], [-14, 80, 2.2], [12, 56, 1.4], [-10, 47, 1.3]]) p.ellipse(cx + x, y, r, r * 0.8, back || !side ? lit(SEA, 1.32) : lit(SEA, 1.3))
    if (back) { reach(); for (const [x, y, r] of [[2, 60, 2.4], [-3, 72, 3], [6, 82, 2.2], [3, 50, 1.6]]) p.ellipse(cx + x, y, r, r * 0.8, lit(SEA, 1.28)) }
    else if (side) { for (const [x, y, r] of pairs) { p.ellipse(x + r * 0.92, y, 3.6, 3.4, lit(PALE, 0.78)); p.ellipse(x + r * 0.92, y - 0.5, 2.8, 2.6, PALE); p.rect(x + r * 0.92 + 2, y - 1, 2, 2, lit(SEA, 0.55)) } }
    else { pairs.forEach(([x, y, r]) => { cup(x - r * 0.36, y + 1, r * 0.23); cup(x + r * 0.4, y - 3, r * 0.23) }) }
    // A ticket, pinned on by itself: nobody else would give it one. From the side one can't read it, as that picture is turned about for the other side.
    if (side) { p.poly([[cx + 9, 60], [cx + 19, 62], [cx + 20, 73], [cx + 11, 72]], lit(CREAM, 0.94)); p.line(cx + 11, 71, cx + 19, 72, lit(CREAM, 0.7)); p.rect(cx + 12, 59, 2, 2, COMB) } else if (!back) { const tx = cx + 7, ty = 61, ink = hex('#8c2436'); p.poly([[tx - 5, ty], [tx + 7, ty - 2], [tx + 8, ty + 10], [tx - 4, ty + 12]], CREAM); p.line(tx - 4, ty + 11, tx + 7, ty + 9, lit(CREAM, 0.7)); for (const [u, v] of [[0, 2], [1, 1], [2, 1], [3, 2], [3, 3], [3, 4], [2, 5], [1, 5], [0, 4], [0, 3], [3, 5], [3, 6], [2, 8], [1, 8], [3, 7]]) p.set(tx + u, ty + v, ink); p.rect(tx + 1, ty - 2, 2, 2, COMB) }
    // The two that look, one behind an eyeglass, and the one below that would like to speak.
    const eye = (x: number, r: number, look: number, lid: number) => { p.ellipse(x, hy + 4, r + 1, r + 0.6, lit(PALE, 0.7)); p.ellipse(x, hy + 4, r, r - 0.4, WHITE); p.ellipse(x + look, hy + 5, r * 0.42, r * 0.5, INK); p.set(x + look - 1, hy + 3, WHITE); if (lid) p.rect(x - r - 1, hy - 3, r * 2 + 2, lid, (u, v) => (Math.hypot(u + 0.5 - x, v + 0.5 - hy - 4) < r + 1.3 ? dark : null)) }
    const mouth = (x: number, y: number) => { const wide = bang ? 3 : 1.8; p.ellipse(x, y, wide + 1.4, wide + 1, PALE); p.ellipse(x, y, wide, bang ? 2.6 : 1.2, hex('#3a1f4a')) }
    const roll = (x: number, y: number, f = 1) => { p.ellipse(x, y, 5, 3.6, lit(WHITE, 0.72 * f)); p.ellipse(x - 0.5, y - 0.6, 4, 2.6, lit(WHITE, 0.98 * f)); p.ellipse(x, y, 1.4, 1, lit(WHITE, 0.62 * f)) }
    const frizz = (x: number, y: number): RGB => { const t = (x + Math.floor(y / 3) * 2) % 5; return t === 0 && y % 3 < 2 ? lit(WHITE, 0.76) : x > cx + lean + 9 ? lit(WHITE, 0.86) : lit(WHITE, 0.98) }
    const wx = cx + lean, tilt = step === 3 ? 1 : lost ? 2 : 0
    if (side) {
      eye(wx + 9, 5.4, step === 3 ? 0 : 2, step === 2 ? 9 : lost ? 7 : 4); mouth(wx + 14, hy + 14)
      p.ellipse(wx - 1, hy - 10 + tilt, 18, 13.5, frizz); p.rect(wx - 17, hy - 9 + tilt, 21, 14, frizz); for (let j = 0; j < 4; j++) for (let i = 0; i < 2; i++) roll(wx - 13 + i * 9.5, hy - 3 + j * 6 + tilt, 1 - i * 0.02)
      p.line(wx - 16, hy + 19 + tilt, wx - 19 - s, hy + 31, lit(WHITE, 0.9), 4); p.rect(wx - 18, hy + 18 + tilt, 7, 3, INK); return
    }
    if (back) {
      p.ellipse(wx, hy - 9 + tilt, 20, 14.5, frizz); p.rect(wx - 19, hy - 9 + tilt, 39, 15, frizz); for (let j = 0; j < 3; j++) for (const x of [-15, -5, 5, 15]) roll(wx + x, hy + 1 + j * 6 + tilt, x > 0 ? 0.92 : 1)
      for (const g of [-1, 1]) { p.line(wx + g * 3 - 1, hy + 18, wx + g * 5 - 1 + s, hy + 31, lit(WHITE, g < 0 ? 0.98 : 0.86), 4); p.poly([[wx, hy + 19], [wx + g * 8, hy + 15], [wx + g * 8, hy + 23]], INK) } p.rect(wx - 2, hy + 17, 4, 4, hex('#3a3350')); return
    }
    const look = lost ? 0 : step === 3 ? -2 : step === 1 ? -1 : 1; eye(wx - 6.5, 5.6, look, step === 2 ? 9 : lost ? 7 : 3); eye(wx + 7, 5.6, look, step === 2 ? 9 : lost ? 7 : 4); mouth(wx, hy + 14)
    for (let a = 0; a < 26; a++) p.set(wx + 7 + Math.cos(a * 0.2417) * 7.2, hy + 4.5 + Math.sin(a * 0.2417) * 7, GOLD); p.line(wx + 13, hy + 8, wx + 15, hy + 22, GOLD)
    p.poly([[wx - 20, hy + 1 + tilt], [wx - 20, hy - 10 + tilt], [wx - 13, hy - 20 + tilt], [wx, hy - 24 + tilt], [wx + 13, hy - 20 + tilt], [wx + 20, hy - 10], [wx + 20, hy + 1], [wx + 13, hy - 3], [wx, hy - 6], [wx - 13, hy - 3 + tilt]], frizz)
    for (const g of [-1, 1]) for (let j = 0; j < 4; j++) roll(wx + g * 18, hy - 1 + j * 6 + (g < 0 ? tilt : 0), g < 0 ? 1 : 0.9)
  } },

  /** A vulture, all neck, in a black coat that has been to a good many bedsides. The spoon is for you. */
  lint: { w: 92, h: 100, body: 30, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', cx = side ? 38 : 46, foot = 97, s = [0, 1, 0, -1, 0][step], nod = [0, 2, 0, 1, 5][step], blink = step === 2, m = back ? -1 : 1, X = (x: number) => cx + m * x, hi = lit(COAT, 1.32), lo = lit(COAT, 0.62)
    const cloth = (x: number, y: number): RGB => { const u = x - cx + y * 0.12; return u < -11 ? hi : u > 13 ? lo : (x + 80) % 7 === 0 && y > 62 ? lo : COAT }
    const claw = (x: number, up: number, d = 0) => { p.rect(x - 1, 78, 3, 15 - up, slab(SKIN, x - 1, 3)); p.ellipse(x + 0.5, 85 - up, 2.6, 2.4, lit(SKIN, 0.85)); for (const t of d ? [-5, 4, 9] : [-6, 0, 6]) { p.line(x, foot - 5 - up, x + t, foot - 2 - up, SKIN, 3); p.rect(x + t + 1, foot - up, 1, 1, INK) } }
    const jar = (x: number, y: number, f: RGB, looks = false) => { p.rect(x, y, 8, 12, f); p.rect(x, y, 8, 3, hex('#e4f2f2')); p.rect(x, y, 2, 11, lit(f, 1.5)); p.rect(x + 6, y + 3, 2, 9, lit(f, 0.72)); p.rect(x + 1, y - 3, 6, 3, CORK); p.rect(x + 1, y - 1, 6, 1, lit(CORK, 0.7)); if (looks) { p.ellipse(x + 4, y + 6, 2.8, 2.8, WHITE); p.rect(x + 3 + (step === 3 ? 1 : 0), y + 5, 2, 2, INK) } }
    const satchel = (x: number, y: number) => {
      jar(x - 11, y - 9 - (s > 0 ? 2 : 0), hex('#b0508e')); jar(x + 4, y - 8 - (s < 0 ? 2 : 0), hex('#d98a34')); jar(x - 4, y - 11 - (s ? 1 : 0), hex('#62c24a'), !back)
      p.poly([[x - 13, y], [x + 13, y], [x + 15, y + 19], [x - 15, y + 19]], slab(LEATHER, x - 15, 30)); p.poly([[x - 14, y], [x + 14, y], [x + 13, y + 9], [x, y + 12], [x - 13, y + 9]], slab(lit(LEATHER, 1.18), x - 14, 28)); p.rect(x - 2, y + 8, 5, 6, BRASS); p.rect(x, y + 10, 1, 2, INK); p.rect(x - 14, y + 18, 28, 1, lit(LEATHER, 0.55))
      if (!back) { p.rect(x + 6, y + 2, 5, 5, WHITE); p.rect(x + 8, y + 2, 1, 5, CRIMSON); p.rect(x + 6, y + 4, 5, 1, CRIMSON) }
    }
    const spoon = (x: number, y: number) => { p.line(x, y + 8, x, y - 14, STEEL, 2); p.rect(x + 1, y - 13, 1, 20, lit(STEEL, 0.7)); p.ellipse(x + 1, y - 18, 6.6, 5, STEEL); p.ellipse(x + 1, y - 19, 5.2, 3.2, hex('#62c24a')); p.rect(x - 2, y - 21, 3, 1, hex('#b6f09a')); const k = [0, 3, 6, 1, 0][step]; p.rect(x + 6, y - 15, 1, 2 + (k > 2 ? 1 : k), hex('#62c24a')); if (k > 2) p.rect(x + 5, y - 11 + k, 2, 3, hex('#62c24a')) }
    const sleeve = (pts: At[], f: number) => { tube(p, pts, t => 6 - t * 1.2, lit(COAT, f)); const [x, y] = pts[pts.length - 1]; p.ellipse(x, y, 4.8, 3.6, WHITE); p.ellipse(x, y + 0.6, 3.6, 2.4, lit(WHITE, 0.8)) }
    const hand = (x: number, y: number) => { for (const v of [-3, 0, 3]) p.rect(x - 3, y + v, 7, 2, v ? QUILL : lit(QUILL, 1.4)) }
    const ruff = (x: number, y: number, wide: number) => { for (const [k, f] of [[2, 0.72], [0, 1]] as const) for (let i = 0; i <= 8; i++) { const u = (i / 4 - 1) * wide; const v = y + k + (i % 2) * 2 - (u * u) / (wide * 3.4), c = lit(DOWN, f * (u > wide * 0.5 ? 0.86 : 1)); p.ellipse(x + u, v, 4, 4, c); if (i % 2 === 0) p.poly([[x + u - 3, v + 2], [x + u + 3, v + 2], [x + u + u * 0.1, v + 8]], c); if (!k && i) p.line(x + u - wide / 8, v - 1, x + u - wide / 8, v + 3, lit(DOWN, 0.78)) } }
    const wisps = (x: number, y: number) => { for (const [u, v] of [[-4, -5], [0, -7], [3, -5]]) p.line(x + u * 0.5, y, x + u + s, y + v, lit(QUILL, 1.5)) }
    if (side) {
      satchel(cx - 21, 58); claw(cx + 6, 0, 1); claw(cx - 4, step === 3 ? 2 : 0, 1)
      // The coat, with a hump in it and two tails.
      p.poly([[cx - 6, 32], [cx + 6, 34], [cx + 13, 44], [cx + 10, 60], [cx + 13, 80], [cx + 3, 82], [cx - 1, 78], [cx - 9, 91], [cx - 18, 88], [cx - 12, 64], [cx - 16, 48], [cx - 14, 38]], cloth); p.line(cx + 12, 46, cx + 9, 60, hi); for (const y of [50, 56, 62, 68]) p.rect(cx + 7, y, 2, 2, BRASS); p.line(cx - 8, 36, cx + 6, 62, LEATHER, 3)
      tube(p, [[cx + 2, 40], [cx + 12, 40 + nod * 0.4], [cx + 19, 31 + nod], [cx + 17, 20 + nod]], t => 6 - t * 1.6, SKIN, (x, y, r, i) => { if (i % 6 === 0) p.line(x - r * 0.4, y - r * 0.5, x + r * 0.5, y + r * 0.6, lit(SKIN, 0.72)) }); ruff(cx + 2, 37, 10)
      p.line(cx + 5, 41, cx + 14, 50, INK, 2); p.line(cx + 14, 50, cx + 13, 58, INK, 2); p.ellipse(cx + 14, 60, 3.2, 3.2, STEEL); p.ellipse(cx + 14, 60, 1.6, 1.6, lit(STEEL, 0.7))
      const hx = cx + 20, hy = 16 + nod; orb(p, hx, hy, 9, 8.5, SKIN); wisps(hx - 3, hy - 8)
      p.poly([[hx + 5, hy - 4], [hx + 15, hy - 2], [hx + 21, hy + 4], [hx + 21, hy + 14], [hx + 17, hy + 8], [hx + 6, hy + 8]], ball(HORN, hx + 12, hy + 2, 9, 8)); p.poly([[hx + 18, hy + 3], [hx + 21, hy + 4], [hx + 21, hy + 14], [hx + 17, hy + 8]], lit(QUILL, 1.3)); p.line(hx + 5, hy + 5, hx + 16, hy + 6, lit(HORN, 0.6)); p.rect(hx + 11, hy, 2, 1, INK)
      p.line(hx - 6, hy - 1, hx + 2, hy - 1, BRASS); p.ellipse(hx + 6, hy, 6, 6, BRASS); p.ellipse(hx + 6, hy, 4.8, 4.8, LENS); if (step === 3) { p.ellipse(hx + 6, hy, 4.8, 4.8, WHITE); p.line(hx + 4, hy + 3, hx + 8, hy - 3, LENS, 2) } else { if (blink) p.rect(hx + 3, hy, 6, 1, INK); else { p.rect(hx + 7, hy, 2, 3, INK); p.rect(hx + 3, hy - 3, 7, 2, lit(SKIN, 0.75)) } } p.line(hx, hy - 7, hx + 9, hy - 5, lit(SKIN, 0.55), 2)
      spoon(cx + 34, 58); sleeve([[cx - 3, 44], [cx + 4, 58], [cx + 16, 62], [cx + 28, 59]], 1.18); hand(cx + 34, 59); return
    }
    const bag = () => satchel(X(20), 66)
    if (back) { spoon(X(-31), 46); bag() }
    claw(cx - 7, step === 1 ? 2 : 0); claw(cx + 7, step === 3 ? 2 : 0)
    p.poly([[cx - 11, 60], [cx + 11, 60], [cx + 13, 82], [cx + 6, 86], [cx, 80], [cx - 6, 86], [cx - 13, 82]], (x, y) => ((x + (y % 6 < 3 ? 2 : 0)) % 5 === 0 ? lit(QUILL, 1.6) : QUILL))
    if (back) p.poly([[cx - 17, 38], [cx - 8, 33], [cx + 8, 33], [cx + 17, 38], [cx + 13, 58], [cx + 21, 86], [cx + 6, 92], [cx + 1, 66], [cx - 1, 66], [cx - 6, 92], [cx - 21, 86], [cx - 13, 58]], cloth)
    else {
      p.poly([[cx - 17, 38], [cx + 17, 38], [cx + 13, 58], [cx + 21, 86], [cx + 9, 91], [cx + 2, 64], [cx - 2, 64], [cx - 9, 91], [cx - 21, 86], [cx - 13, 58]], cloth); p.line(cx, 46, cx, 64, lo)
      for (const g of [-1, 1]) { p.poly([[cx + g * 4, 38], [cx + g * 13, 40], [cx + g * 11, 52], [cx, 58]], g < 0 ? hi : lit(COAT, 1.12)); for (const y of [56, 62]) p.rect(cx + g * 6 - 1, y, 2, 2, BRASS) }
    }
    for (const g of [-1, 1]) orb(p, cx + g * 14, 41, 8, 7.5, lit(COAT, g < 0 ? 1.12 : 0.9))
    // The strap goes from the one shoulder to the other hip.
    p.line(X(-12), 38, X(12), 67, LEATHER, 3); if (back) { for (const y of [48, 54]) p.rect(cx - 1, y, 2, 2, BRASS) }
    if (!back) { p.line(cx - 7, 40, cx - 4, 53, INK, 2); p.line(cx + 7, 40, cx + 1, 53, INK, 2); p.rect(cx - 4, 53, 7, 2, INK); p.rect(cx - 1, 54, 2, 4, INK); p.ellipse(cx, 60, 3.6, 3.6, STEEL); p.ellipse(cx, 60, 1.8, 1.8, lit(STEEL, 0.68)); bag() }
    sleeve([[X(16), 42], [X(31), 51], [X(35), 67]], m > 0 ? 0.95 : 1.15); hand(X(35), 73)
    if (!back) spoon(X(-31), 46); sleeve([[X(-16), 42], [X(-27), 58], [X(-31), 52]], m > 0 ? 1.18 : 0.95); hand(X(-31), 46)
    if (back) { ruff(cx, 36, 14); tube(p, [[cx, 34], [cx + 2, 29 + nod], [cx, 24 + nod]], () => 5, SKIN); const hy = 17 + nod; orb(p, cx, hy, 9.5, 9.5, SKIN); wisps(cx, hy - 8); for (const y of [4, 8]) p.line(cx - 5, hy + y, cx + 5, hy + y, lit(SKIN, 0.72)); for (const g of [-1, 1]) p.rect(cx + g * 9 - 1, hy - 1, 2, 5, BRASS); return }
    tube(p, [[cx, 38], [cx + 3, 30 + nod], [cx, 22 + nod]], t => 6 - t, SKIN, (x, y, r, i) => { if (i % 5 === 0) p.line(x - r * 0.7, y, x + r * 0.7, y, lit(SKIN, 0.75)) }); ruff(cx, 39, 14)
    const hy = 16 + nod; orb(p, cx, hy, 9.5, 9.5, SKIN); wisps(cx, hy - 8)
    p.poly([[cx - 4, hy + 2], [cx + 5, hy + 2], [cx + 4, hy + 13], [cx + 2, hy + 21], [cx - 1, hy + 21], [cx - 3, hy + 13]], ball(HORN, cx, hy + 10, 5, 11)); p.poly([[cx - 3, hy + 13], [cx + 4, hy + 13], [cx + 2, hy + 22], [cx - 1, hy + 22]], lit(QUILL, 1.3)); for (const g of [-2, 2]) p.rect(cx + g, hy + 6, 1, 3, INK)
    for (const g of [-1, 1]) {
      const x = cx + g * 6.5; p.ellipse(x, hy + 1, 6, 6, BRASS); p.ellipse(x, hy + 1, 4.8, 4.8, step === 3 ? WHITE : LENS)
      if (step === 3) p.line(x - 2, hy + 4, x + 2, hy - 2, LENS, 2); else if (blink) p.rect(x - 3, hy + 1, 6, 1, INK); else { p.rect(x - 1, hy + 1, 2, 3, INK); p.rect(x - 4, hy - 3, 8, 3, lit(SKIN, 0.75)) } p.line(cx + g * 3, hy - 4, cx + g * 11, hy - 7, lit(SKIN, 0.55), 2)
    }
    p.rect(cx - 1, hy, 2, 2, BRASS)
  } },

  /** All that the Duchess won't admit to, about as large as a barrel. It still has one of her cups on a horn. */
  temper: { w: 82, h: 78, body: 41, flies: true, glow: 0.4, paint(p, view, step) {
    const calm = step === BEATEN, side = view === 'side', back = view === 'back', cx = 41, roar = step === 2, rx = roar ? 23 : 21 + (step % 2), ry = roar ? 22 : 21 - (step % 2), cy = 47 + (step % 2) - (roar ? 1 : 0) + (calm ? 2 : 0), shake = step === 1 ? 1 : step === 3 ? -1 : 0
    const heat = (x: number, y: number): RGB => { const d = Math.hypot((x - cx + 4) / rx, (y - cy + 5) / ry) + ((x + y) & 1) * 0.045; if (calm) return d < 0.55 ? hex('#ffe9b8') : d < 0.85 ? hex('#fbcf92') : d < 1.08 ? hex('#eeac74') : hex('#cf8560'); return d < 0.5 ? hex('#fffdf0') : d < 0.78 ? hex('#fff3ae') : d < 0.98 ? FLAME : d < 1.13 ? EMBER : hex('#e2501e') }
    const tongue = (x: number, y: number, tall: number, lean: number) => { p.poly([[x - 5, y + 4], [x + lean * 0.4 - 3, y - tall * 0.5], [x + lean, y - tall], [x + lean * 0.3 + 4, y - tall * 0.45], [x + 6, y + 4]], hex('#e2501e')); p.poly([[x - 3, y + 4], [x + lean * 0.3 - 2, y - tall * 0.35], [x + lean * 0.7, y - tall * 0.72], [x + 3, y - tall * 0.25], [x + 4, y + 4]], EMBER); p.poly([[x - 1, y + 4], [x + lean * 0.3, y - tall * 0.4], [x + 3, y + 4]], FLAME) }
    const tall = (i: number) => (roar ? 21 : 15) * (0.72 + 0.28 * Math.sin(i * 2.4 + step * 1.6))
    if (!calm) for (let i = 0; i < 9; i++) { const a = Math.PI * (1.02 + i * 0.12), u = Math.cos(a), v = Math.sin(a); tongue(cx + u * rx * 0.88 - (side ? 3 : 0), cy + v * ry * 0.84, tall(i), side ? -7 : u * 7) }
    const foot = (x: number, up: number) => { orb(p, x, 72 - up, side ? 7.5 : 7, 4.6, EMBER); p.ellipse(x + (side ? 2 : 0), 74 - up, 5, 2, hex('#a8321e')) }
    foot(cx - (side ? 5 : 9), step === 1 ? 5 : 0); foot(cx + (side ? 7 : 9), step === 3 ? 5 : 0)
    const horn = (x: number, y: number, g: number) => { tube(p, [[x, y + 4], [x + g * 3, y - 3], [x + g * 1.5, y - 9]], t => 5 - t * 3.4, hex('#6a3a44')); p.line(x - 4 + g, y + 1, x + 4 + g, y + 1, hex('#3c2030')) }
    const cup = (x: number, y: number) => { p.poly([[x - 5, y - 5], [x + 6, y - 5], [x + 4, y + 3], [x - 3, y + 3]], slab(WHITE, x - 5, 11)); p.rect(x - 4, y - 3, 9, 1, PINK); p.rect(x + 5, y - 3, 3, 1, WHITE); p.rect(x + 7, y - 2, 1, 3, WHITE); p.rect(x + 5, y + 1, 2, 1, WHITE); p.line(x - 1, y - 5, x, y - 1, INK); p.rect(x - 2, y - 5, 2, 2, hex('#8c5a34')) }
    const fist = (pts: At[], f = 1) => { tube(p, pts, () => 4, lit(EMBER, f)); const [x, y] = pts[pts.length - 1]; orb(p, x, y, 6.4, 6, lit(hex('#ffb03a'), f)); for (const v of [-2, 1]) p.rect(x - 4, y + v, 8, 1, hex('#c2481e')) }
    if (side && calm) { fist([[cx + 10, cy + 7], [cx + 24, cy + 11], [cx + 29, cy + 5]], 0.86); cup(cx + 29, cy - 3) } else if (side) fist([[cx + 6, cy + 4], [cx + 20, cy - 2], [cx + 27, cy - 10 - shake * 5]], 0.8)
    if (side) { horn(cx + 13, cy - ry + 3, 0.6) } else for (const g of [-1, 1]) horn(cx + g * 13, cy - ry + 3, g)
    p.ellipse(cx, cy, rx, ry, heat)
    if (side) horn(cx + 1, cy - ry + 1, -0.4)
    const teeth = (x: number, y: number, w: number, h: number) => { p.rect(x - 1, y - 1, w + 2, h + 2, MAW); p.rect(x, y, w, h, WHITE); for (let u = 3; u < w - 1; u += 4) p.rect(x + u, y, 1, h, hex('#b8605a')); p.rect(x, y + (h >> 1), w, 1, hex('#b8605a')) }
    const throb = (x: number, y: number) => { for (const a of [-1, 1]) for (const b of [-1, 1]) for (const [u, v] of [[2, 1], [2, 2], [1, 2], [3, 1], [4, 1], [1, 3], [1, 4], [3, 2], [2, 3], [5, 2], [2, 5]]) p.set(x + a * u - (a < 0 ? 1 : 0), y + b * v - (b < 0 ? 1 : 0), CRIMSON) }
    // It has all gone out of it, and there is still a little tea.
    if (calm) {
      const lid = (x: number) => { p.line(x - 4, cy - 2, x - 2, cy - 3, INK); p.line(x - 2, cy - 3, x + 2, cy - 3, INK); p.line(x + 2, cy - 3, x + 4, cy - 2, INK) }, smile = (x: number) => { p.rect(x - 3, cy + 7, 7, 1, INK); p.set(x - 4, cy + 6, INK); p.set(x + 4, cy + 6, INK) }
      if (side) { fist([[cx - 9, cy + 3], [cx - 11, cy + 11], [cx - 6, cy + 16]], 0.94); lid(cx + 12); smile(cx + 14); p.ellipse(cx + 5, cy + 4, 3, 2, PINK); return }
      const g = back ? -1 : 1; fist([[cx - g * 19, cy + 4], [cx - g * 25, cy + 10], [cx - g * 22, cy + 17]], 0.94); fist([[cx + g * 19, cy + 4], [cx + g * 27, cy + 10], [cx + g * 27, cy + 3]], 0.9); cup(cx + g * 27, cy - 5); if (back) return
      for (const u of [-1, 1]) { lid(cx + u * 9); p.ellipse(cx + u * 14, cy + 4, 3.4, 2.2, PINK) } smile(cx); return
    }
    const eye = (x: number, look: number) => { p.ellipse(x, cy - 3, 6.2, 6.2, hex('#d8431e')); p.ellipse(x, cy - 3, 5, 5, WHITE); p.ellipse(x + look, cy - 2, roar ? 1.2 : 2, roar ? 1.2 : 2, INK) }
    if (side) {
      eye(cx + 11, 2); p.poly([[cx + 1, cy - 13], [cx + 21, cy - 5], [cx + 21, cy - 1], [cx + 1, cy - 8]], INK)
      if (step === 0) teeth(cx + 6, cy + 7, 14, 7); else { const h = roar ? 13 : 9; p.poly([[cx + 5, cy + 6], [cx + 25, cy + 3], [cx + 22, cy + 5 + h], [cx + 9, cy + 5 + h]], MAW); p.poly([[cx + 8, cy + 6], [cx + 23, cy + 4], [cx + 22, cy + 7], [cx + 8, cy + 9]], WHITE); p.ellipse(cx + 15, cy + 3 + h, 5, 2, COMB) }
      throb(cx - 8, cy - 9); fist([[cx - 9, cy + 1], [cx - 13, cy + 11], [cx - 4, cy + 15 + shake * 4]]); cup(cx, cy - ry - 7); return
    }
    fist([[cx - 19, cy + 2], [cx - 28, cy + 2], [cx - 31, cy - 9 - shake * 5]]); fist([[cx + 19, cy + 2], [cx + 28, cy + 2], [cx + 31, cy - 9 + shake * 5]], 0.92)
    cup(cx + (back ? -15 : 15), cy - ry - 7)
    if (back) { for (const pts of [[[-13, -10], [-7, -5], [-9, 1], [-2, 6], [-5, 12]], [[13, -12], [9, -5], [13, 1], [6, 7]], [[-7, -5], [0, -9]]]) for (let i = 1; i < pts.length; i++) p.line(cx + pts[i - 1][0], cy + pts[i - 1][1], cx + pts[i][0], cy + pts[i][1], EMBER, 2); return }
    for (const g of [-1, 1]) eye(cx + g * 8.5, -g * 1.6)
    for (const g of [-1, 1]) p.poly([[cx + g * 1.5, cy - 7], [cx + g * 18, cy - 15], [cx + g * 18, cy - 10], [cx + g * 1.5, cy - 1]], INK)
    if (step === 0) teeth(cx - 11, cy + 7, 22, 8); else if (roar) { p.ellipse(cx, cy + 11, 13, 9.5, MAW); p.rect(cx - 9, cy + 2, 18, 4, WHITE); for (const u of [-5, -1, 3]) p.rect(cx + u, cy + 2, 1, 4, hex('#b8605a')); p.rect(cx - 6, cy + 17, 12, 3, WHITE); p.ellipse(cx, cy + 14, 6, 3.4, COMB) } else { p.poly([[cx - 13, cy + 5], [cx + 13, cy + 5], [cx + 9, cy + 16], [cx - 9, cy + 16]], MAW); p.rect(cx - 11, cy + 5, 22, 3, WHITE); for (const u of [-7, -3, 1, 5]) p.rect(cx + u, cy + 5, 1, 3, hex('#b8605a')); p.ellipse(cx + shake * 2, cy + 14, 5, 2.4, COMB) }
    throb(cx + shake, cy - 14)
  }, spark(p, view, step) {
    if (step === BEATEN) return
    // Steam out of both ears, and what flies off.
    for (const g of view === 'side' ? [-1] : [-1, 1]) for (let k = 0; k < 3; k++) { const t = (step + k * 1.3) % 4, x = Math.round(41 + g * (27 + t * 3)), y = Math.round(27 - t * 4), r = 1 + (t >> 1); for (let j = -r; j <= r; j++) for (let i = -r; i <= r; i++) if (i * i + j * j <= r * r + 0.5) shine(p, x + i, y + j, j < 0 ? WHITE : hex('#d9d2dc')) }
    for (const [u, v] of [[-34, 58], [33, 55], [-20, 8], [22, 6], [2, 4], [-36, 40], [37, 36]]) { const x = 41 + u + ((step * 3 + v) % 5) - 2, y = v - ((step * 2 + Math.abs(u)) % 6); shine(p, x, y, FLAME); shine(p, x + 1, y, EMBER) }
  } },

  /** A beaver nearly as broad as the throne, of which this is a leg. The crown is made of what was left. */
  gnaw: { w: 114, h: 90, body: 33, paint(p, view, step) {
    const lost = step === BEATEN; if (lost) step = 2
    const side = view === 'side', back = view === 'back', cx = side ? 52 : back ? 57 : 55, foot = 87, d = sink(step), chew = step % 2, m = back ? -1 : 1, X = (x: number) => cx + m * x, hair = lit(FUR, 0.72), pale = hex('#c99a68')
    const fur = (rx: number, ry: number, x0: number, y0: number) => { const b = ball(FUR, x0, y0, rx, ry) as (x: number, y: number) => RGB; return (x: number, y: number): RGB => ((x * 3 + y * 5) % 17 === 0 ? hair : b(x, y)) }
    const scales = (x: number, y: number): RGB => ((x + y) % 5 === 0 || (x - y + 200) % 5 === 0 ? hex('#4a3a3a') : hex('#75605c'))
    const webbed = (x: number, up: number) => { p.poly([[x - 6, foot - 5 - up], [x + 5, foot - 5 - up], [x + 10, foot - up], [x - 10, foot - up]], slab(hex('#6b5450'), x - 10, 20)); for (const u of [-5, 0, 5]) p.line(x + u * 0.6, foot - 4 - up, x + u, foot - 1 - up, hex('#463634')) }
    // A turned leg of oak with a gilded foot, and some of it missing.
    const leg = (x: number, y: number) => {
      const w = (v: number) => (v < 5 ? 5 : v < 8 ? 3 : v < 17 ? 5 - Math.abs(v - 12) * 0.35 : v < 20 ? 3 : v < 32 ? 4 : v < 35 ? 6 : v < 50 ? 3.4 : 4.5)
      for (let v = 0; v < 56; v++) { const k = w(v), bite = v > 20 && v < 31 ? Math.round(Math.sin((v - 20) / 11 * Math.PI) * 5) + (v % 3 === 0 ? 1 : 0) : 0; p.rect(x - k, y + v, k * 2 + 1 - bite, 1, slab(OAK, x - k, k * 2 + 1)); if (bite > 1) p.rect(x + k + 1 - bite - 2, y + v, 3, 1, v % 4 === 1 ? lit(CHIP, 0.8) : CHIP) }
      p.rect(x - 6, y - 3, 13, 4, slab(GOLD, x - 6, 13)); p.ellipse(x + 0.5, y - 6, 5.6, 5, ball(GOLD, x, y - 6, 5, 5)); for (const u of [-3, 0, 3]) p.rect(x + u, y - 5, 1, 4, lit(GOLD, 0.6)); p.rect(x - 5, y + 18, 9, 1, lit(OAK, 0.6)); p.rect(x - 6, y + 34, 13, 1, lit(OAK, 0.6))
    }
    const crown = (x: number, y: number, w: number) => {
      const n = 9; for (let i = 0; i < n; i++) { const u = (i / (n - 1) - 0.5) * 2, h = [9, 14, 8, 13, 17, 10, 15, 8, 12][i], a = x + u * w, f = [CHIP, lit(OAK, 1.3), lit(CHIP, 0.86)][i % 3]; p.poly([[a - 3, y], [a - 3 + u * 3, y - h + 2], [a + u * 4 + (i % 2 ? 2 : -2), y - h - 1], [a + 3 + u * 3, y - h + 3], [a + 3, y]], u > 0.4 ? lit(f, 0.85) : f); p.line(a + u, y - 2, a + u * 3, y - h + 3, lit(f, 0.76)) }
      for (let u = -w - 2; u <= w + 2; u++) { const v = y - 1 - Math.abs(u) * 0.12; p.rect(x + u, v - 1, 1, 5, (u + 60) % 6 < 3 ? hex('#efe0b0') : hex('#b89a5c')) } p.ellipse(x + 0.5, y, 3.6, 3.6, hex('#8a3a2a')); p.ellipse(x, y - 0.6, 2, 2, hex('#e08a5a'))
      p.poly([[x + w - 2, y - 7], [x + w + 5, y - 13], [x + w + 10, y - 10 - chew], [x + w + 4, y - 6]], LEAF); p.line(x + w, y - 7, x + w + 8, y - 10 - chew, lit(LEAF, 0.7))
    }
    const medal = (x: number, y: number) => { for (const g of [-1, 1]) p.poly([[x, y], [x + g * 7, y - 4], [x + g * 7, y + 4]], g < 0 ? ROYAL : lit(ROYAL, 0.75)); for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4; p.line(x, y + 4, x + Math.cos(a) * 6, y + 4 + Math.sin(a) * 6, GOLD, 2) } p.ellipse(x + 0.5, y + 4.5, 4, 4, lit(GOLD, 1.2)); p.ellipse(x + 0.5, y + 4.5, 2.2, 2.2, CRIMSON) }
    const sash = (a: At, b: At, c: At) => { for (const [k, w, f] of [[0, 5.4, lit(GOLD, 0.95)], [0, 3.8, ROYAL], [-1, 1.4, lit(ROYAL, 1.3)]] as const) for (let i = 0; i <= 60; i++) { const t = i / 60, u = 1 - t; p.ellipse(u * u * a[0] + 2 * u * t * b[0] + t * t * c[0] + k, u * u * a[1] + 2 * u * t * b[1] + t * t * c[1] + k, w, w, f) } }
    const paw = (x: number, y: number) => { orb(p, x, y, 6, 5.6, FUR); for (const v of [-3, 0, 3]) p.rect(x - 4, y + v, 7, 1, hair) }
    const buck = (x: number, y: number, w: number) => { p.rect(x, y, w, 13, slab(TOOTH, x, w)); p.rect(x, y + 11, w, 2, lit(TOOTH, 1.35)) }
    if (side) {
      const up = step === 3 ? 9 : step === 1 ? 3 : 0; p.poly([[cx - 20, 72], [cx - 22, 80], [cx - 36, 83 - up * 0.5], [cx - 48, 78 - up], [cx - 50, 70 - up], [cx - 42, 65 - up], [cx - 32, 67 - up * 0.5]], scales); p.line(cx - 32, 67 - up * 0.5, cx - 42, 65 - up, hex('#9a827c'), 2)
      webbed(cx + 14, 0); webbed(cx - 4, step === 1 ? 2 : 0); p.ellipse(cx, 60 + d, 31, 25, fur(31, 25, cx, 60)); p.ellipse(cx + 17, 64 + d, 14, 18, (x, y) => (x > cx + 26 ? lit(pale, 0.84) : (x * 3 + y * 5) % 19 === 0 ? lit(pale, 0.8) : pale)); orb(p, cx - 6, 74, 15, 11, FUR)
      sash([cx + 10, 44 + d], [cx + 14, 62], [cx - 12, 74]); medal(cx - 12, 76)
      leg(cx + 45, 23 - d); tube(p, [[cx + 6, 52 + d], [cx + 16, 62 + d], [cx + 40, 56 + d]], t => 7 - t * 1.6, FUR); paw(cx + 45, 56 + d)
      const hx = cx + 15, hy = 33 + d; p.ellipse(hx - 13, hy - 12, 5.4, 5.4, hair); p.ellipse(hx - 13, hy - 12, 3, 3, PINK); p.ellipse(hx, hy, 20, 16, fur(20, 16, hx, hy)); buck(hx + 14, hy + 9, 7); p.ellipse(hx + 14, hy + 5, 12, 8.5, ball(pale, hx + 14, hy + 5, 12, 8)); p.ellipse(hx + 2, hy + 9, 11 + chew, 8 + chew, ball(lit(FUR, 1.16), hx + 2, hy + 9, 11, 8)); p.line(hx + 13, hy + 10, hx + 23, hy + 9, hair)
      p.ellipse(hx + 23, hy - 1, 5, 4.4, INK); p.rect(hx + 21, hy - 4, 2, 1, WHITE); for (const v of [3, 6]) p.set(hx + 13, hy + v, hair); if (step === 2) p.rect(hx + 7, hy - 4, 7, 1, INK); else { p.ellipse(hx + 10, hy - 5, 4, 4, WHITE); p.rect(hx + 10 + (step === 3 ? -3 : 1), hy - 6, 3, 4, INK); p.rect(hx + 6, hy - 9, 9, 3, lit(FUR, 0.85)) } p.line(hx + 4, hy - 11, hx + 14, hy - 9 - (step === 3 ? 2 : 0), INK, 2)
      crown(hx - 2 - (lost ? 5 : 0), hy - 14 + (lost ? 2 : 0), 13); return
    }
    const tail = () => {
      const up = step === 3 ? 7 : step === 1 ? 2 : 0; if (back) { const u = [0, 2, 0, -2][step], v = step === 2 ? 4 : 0; p.poly([[cx - 6, 62], [cx + 6, 62], [cx + 13 + u, 72 - v], [cx + 14 + u, 82 - v], [cx + 8 + u, 88 - v], [cx - 8 + u, 88 - v], [cx - 14 + u, 82 - v], [cx - 13 + u, 72 - v]], scales); p.line(cx - 6, 63, cx - 12 + u, 72 - v, hex('#9a827c'), 2) }
      else { p.poly([[cx + 26, 66], [cx + 40, 56 - up], [cx + 52, 52 - up], [cx + 57, 60 - up], [cx + 53, 72 - up], [cx + 40, 78 - up * 0.5], [cx + 28, 80]], scales); p.line(cx + 40, 56 - up, cx + 52, 52 - up, hex('#9a827c'), 2) }
    }
    if (!back) tail(); else { leg(X(-40), 23 - d) }
    webbed(cx - 16, step === 1 ? 2 : 0); webbed(cx + 16, 0)
    p.ellipse(cx, 60 + d, 36, 25, fur(36, 25, cx, 60)); if (!back) p.ellipse(cx, 66 + d, 24, 19, (x, y) => (x > cx + 13 ? lit(pale, 0.84) : (x * 3 + y * 5) % 19 === 0 ? lit(pale, 0.8) : pale))
    for (const g of [-1, 1]) orb(p, cx + g * 23, 76, 11, 9, g < 0 ? FUR : lit(FUR, 0.86))
    sash([X(19), 47 + d], [X(8), 60 + d], [X(-27), 72 + d]); if (!back) medal(X(-25), 73)
    if (back) tail()
    // One paw for the scepter, and one for the belly.
    if (!back) leg(X(-40), 23 - d); tube(p, [[X(-26), 50 + d], [X(-36), 62 + d], [X(-40), 58 + d]], t => 7.5 - t * 1.5, m > 0 ? FUR : lit(FUR, 0.86)); if (!back) paw(X(-40), 56 + d); else for (const v of [-3, 0, 3]) p.rect(X(-40) - 4, 56 + v + d, 8, 2, hair)
    if (!back) { tube(p, [[X(27), 50 + d], [X(34), 62 + d], [X(19), 65 + d]], t => 7.5 - t * 2, lit(FUR, 0.88)); paw(X(17), 65 + d) } else tube(p, [[X(27), 50 + d], [X(35), 60 + d], [X(30), 68 + d]], t => 7.5 - t * 2, FUR)
    const hy = 33 + d; for (const g of [-1, 1]) { p.ellipse(cx + g * 21, hy - 12, 6, 6, hair); if (!back) p.ellipse(cx + g * 21, hy - 11.5, 3.4, 3.4, PINK) }
    p.ellipse(cx, hy, 26, 17, fur(26, 17, cx, hy)); if (back) { for (let i = 0; i < 5; i++) p.line(cx - 12 + i * 6, hy + 6, cx - 12 + i * 6, hy + 11, hair); crown(cx + (lost ? 7 * m : 0), hy - 14 + (lost ? 2 : 0), 15); return }
    for (const g of [-1, 1]) p.ellipse(cx + g * 15, hy + 7, 12.5 + chew * 1.5, 9.5 + chew * 1.5, ball(lit(FUR, g < 0 ? 1.18 : 1.05), cx + g * 15, hy + 7, 13, 10))
    buck(cx - 7, hy + 10 + chew * 2, 7); buck(cx + 1, hy + 10 + chew * 2, 7); for (const g of [-1, 1]) p.ellipse(cx + g * 6 + 0.5, hy + 6, 8.5, 7, ball(pale, cx, hy + 4, 13, 8)); for (const [u, v] of [[-10, 6], [-8, 9], [10, 6], [8, 9]]) p.set(cx + u, hy + v, hair)
    p.line(cx - 9, hy + 11, cx - 19, hy + 14 - chew * 4, CHIP, 2); p.line(cx - 9, hy + 12, cx - 18, hy + 15 - chew * 4, lit(CHIP, 0.7))
    p.ellipse(cx + 0.5, hy - 1, 7, 4.8, INK); p.rect(cx - 4, hy - 4, 4, 1, WHITE); p.rect(cx, hy + 4, 1, 6, hair)
    for (const g of [-1, 1]) { const x = cx + g * 12; if (step === 2) { p.rect(x - 4, hy - 5, 8, 1, INK); p.set(x - 4, hy - 4, INK); p.set(x + 3, hy - 4, INK) } else { p.ellipse(x, hy - 6, 4.6, 4.6, WHITE); p.rect(x - 1 + (step === 3 ? 2 : 0), hy - 7, 3, 4, INK); p.rect(x - 5, hy - 11, 10, step === 3 ? 2 : 4, lit(FUR, 0.85)) } p.line(cx + g * 7, hy - 11, cx + g * 17, hy - 11 - (step === 3 && g > 0 ? 3 : 0), INK, 2) }
    crown(cx + (lost ? 7 * m : 0), hy - 14 + (lost ? 2 : 0), 15)
  }, spark(p, view, step) {
    if (view === 'back' || !(step % 2)) return
    const x = view === 'side' ? 85 : 55; for (const [u, v] of step === 1 ? [[-13, 52], [12, 56], [3, 60], [-6, 63]] : [[-16, 60], [15, 65], [7, 70], [-9, 74]]) { p.rect(x + u, v, 3, 2, CHIP); p.set(x + u + 2, v + 1, lit(CHIP, 0.7)) }
  } },

  /** A brass bird on the end of a spring, a good deal too large for the door it comes out of. It has been holding this in all day. */
  cuckoo: { w: 118, h: 112, body: 37, glow: 0.12, paint(p, view, step) {
    if (step === BEATEN) step = 3
    const side = view === 'side', back = view === 'back', cx = side ? 38 : 59, foot = 109, out = [5, 13, 15, 0][step], by = 59 - out, bx = side ? cx + 25 + out * 0.4 : cx + [0, -1, 1, 0][step], loud = step === 1 || step === 2, red = hex('#c93a34'), wood = hex('#8a5230'), dark = lit(wood, 0.66)
    // Where it lives.
    const cone = (x: number, y: number) => { p.line(x, 80, x, y, GOLD); p.ellipse(x + 0.5, y + 5, 3.6, 5.4, (a, b) => ((a + b) % 3 === 0 ? hex('#5a3a26') : hex('#9a6a42'))) }
    const house = () => {
      const w = side ? 11 : 20, x = side ? cx - 12 : cx; if (!side) { cone(x - 25, 92 + (step % 2)); cone(x + 25, 95 - (step % 2)) }
      p.rect(x - w, 78, w * 2, foot - 80, (a, b) => ((b - 78) % 6 === 5 ? dark : a < x - w * 0.6 ? lit(wood, 1.2) : a > x + w * 0.5 ? lit(wood, 0.8) : wood)); p.rect(x - w - 2, foot - 4, w * 2 + 4, 4, slab(dark, x - w - 2, w * 2 + 4))
      if (side) { p.poly([[x - w - 4, 62], [x + w + 5, 62], [x + w + 7, 81], [x - w - 6, 81]], (a, b) => ((b - 62) % 5 === 4 ? hex('#33553a') : (a + Math.floor(b / 5) * 3) % 7 === 0 ? hex('#33553a') : hex('#4f8050'))); p.rect(x - w - 5, 60, w * 2 + 12, 3, dark); p.rect(x - 3, 90, 7, 8, hex('#ffe08a')); p.rect(x, 90, 1, 8, dark); p.rect(x - 3, 94, 7, 1, dark); return }
      p.poly([[x, 58], [x + 28, 82], [x - 28, 82]], (_, b) => (b > 79 ? hex('#33553a') : wood)); for (const g of [-1, 1]) { p.line(x, 57, x + g * 28, 81, hex('#33553a'), 4); p.line(x, 56, x + g * 28, 80, LEAF, 2); for (let i = 0; i < 4; i++) p.ellipse(x + g * (6 + i * 7), 65 + i * 6, 3.2, 2.6, i % 2 ? LEAF : lit(LEAF, 0.8)) }
      if (back) { p.rect(x - 10, 84, 20, 14, dark); p.rect(x - 9, 85, 18, 12, lit(wood, 0.9)); p.ellipse(x, 91, 2, 2, INK); p.rect(x - 1, 91, 2, 4, INK); p.line(x + 13, 84, x + 13, 92, GOLD); p.ellipse(x + 13.5, 94, 2.4, 2.4, GOLD); return }
      for (const g of [-1, 1]) { p.poly([[x + g * 9, 75], [x + g * 18, 72], [x + g * 18, 91], [x + g * 9, 88]], g < 0 ? lit(red, 1.05) : lit(red, 0.8)); p.rect(x + g * 13.5 - 1, 80, 2, 3, GOLD) } p.rect(x - 9, 74, 18, 15, hex('#1c1420')); p.rect(x - 9, 74, 18, 1, dark)
      p.ellipse(x, 98, 8, 7.6, GOLD); p.ellipse(x, 98, 6.6, 6.2, hex('#fbf3dc')); for (const [a, b] of [[0, -5], [5, 0], [0, 5], [-5, 0]]) p.set(x + a, 98 + b, INK); p.line(x, 98, x, 94, INK); p.line(x, 98, x + 2, 95, CRIMSON)
    }
    const spring = () => { const a: At = side ? [cx + 1, 82] : [cx, 82], b: At = [bx, by + 17], n = side ? 9 : 6; const at = (t: number): At => (side ? [a[0] + (b[0] - a[0]) * Math.sin(t * Math.PI / 2), a[1] + (b[1] - a[1]) * (1 - Math.cos(t * Math.PI / 2))] : [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t]); for (let i = 0; i < n; i++) { const [x0, y0] = at(i / n), [x1, y1] = at((i + 0.5) / n), [x2, y2] = at((i + 1) / n), flat = side ? 1 - i / n : 0, u = 7 * (1 - flat * 0.6), v = 6 * flat; p.line(x1 + u, y1 + v, x2 - u, y2 - v, lit(STEEL, 0.6), 2); p.line(x0 - u, y0 - v + 1, x1 + u, y1 + v + 1, IRON, 2); p.line(x0 - u, y0 - v, x1 + u, y1 + v, WHITE, 2) } }
    // A wing of plates, folded, flung up, held out, or let hang.
    const wing = (x: number, y: number, g: number, f: number) => { const a0 = [0.5, -0.75, -0.25, 1.05][step], long = [22, 29, 31, 21][step]; for (let i = 4; i >= 0; i--) { const a = a0 + i * 0.26 * (loud ? 1 : 0.7), l = long - i * 3.4, ex = x + g * Math.cos(a) * l, ey = y + Math.sin(a) * l, nx = -Math.sin(a) * 4, ny = Math.cos(a) * 4, c = lit([BRASS, COPPER, BRASS, VERDIGRIS, COPPER][i], f); p.poly([[x, y - 3], [ex + g * nx * -0.9, ey - ny * 0.9], [ex + g * Math.cos(a) * 4, ey + Math.sin(a) * 4], [ex + g * nx * 0.9, ey + ny * 0.9], [x, y + 4]], c); p.line(x, y, ex, ey, lit(c, 1.35)); p.set(ex, ey, WHITE) } orb(p, x, y, 6, 6, lit(BRASS, f)); p.rect(x - 1, y - 1, 2, 2, INK) }
    const plates = (x: number, y: number, r0: number) => { for (const [u, v] of [[-0.7, -0.3], [0.62, -0.42], [-0.5, 0.62], [0.55, 0.6]]) { p.set(x + u * r0, y + v * r0 * 0.75, lit(BRASS, 1.5)); p.set(x + u * r0 + 1, y + v * r0 * 0.75 + 1, lit(BRASS, 0.5)) } }
    const crest = (x: number, y: number, lean: number) => { for (const [i, u] of [[0, -6], [2, 6], [1, 0]]) { const h = i === 1 ? 10 : 7, tx = x + u * (loud ? 2.1 : 1.5) + lean * (loud ? 8 : 5), ty = y - h + (loud || step === 3 ? 2 : 0); p.line(x + u * 0.6, y + 2, tx, ty, i === 1 ? red : VERDIGRIS, 3); orb(p, tx + 1, ty - 1, 2.8, 2.8, GOLD) } }
    const heart = (x: number, y: number) => { p.ellipse(x - 2.4, y - 1.4, 2.9, 2.7, WHITE); p.ellipse(x + 2.4, y - 1.4, 2.9, 2.7, WHITE); p.poly([[x - 5, y], [x + 5, y], [x, y + 5]], WHITE) }
    const eye = (x: number, y: number, r: number, look: At, k: number) => { p.ellipse(x, y, r + 2, r + 2, COPPER); p.ellipse(x, y, r + 1, r + 1, lit(BRASS, 1.35)); p.ellipse(x, y, r, r, WHITE); if (step === 3) { p.ellipse(x, y, r * 0.66, r * 0.66, INK); p.ellipse(x, y, r * 0.44, r * 0.44, WHITE); p.rect(x - 1, y - 1, 2, 2, INK) } else { p.ellipse(x + look[0], y + look[1], k, k, INK); p.set(x + look[0] - 1, y + look[1] - 1, WHITE) } }
    // It is wound every day, and the key goes round as it unwinds.
    const key = (x: number, y: number, flat: boolean) => { const a = step * 0.9 + 0.3; for (const g of [-1, 1]) { const u = x + g * (flat ? 0 : Math.cos(a) * 7), v = y + g * (flat ? 3 + Math.abs(Math.cos(a)) * 3 : Math.sin(a) * 7); p.ellipse(u, v, flat ? 2.6 : 5.8, 5.4, ball(COPPER, u, v, 5, 5)); p.ellipse(u, v, flat ? 0.8 : 2.4, 2.2, hex('#4a2618')) } p.ellipse(x, y, 3, 3, IRON); p.ellipse(x - 0.4, y - 0.4, 1.6, 1.6, WHITE) }
    if (side) {
      p.line(bx - 12, by - 8, bx - 21, by - 16, IRON, 3); key(bx - 22, by - 17, true)
      for (let i = 3; i >= 0; i--) { const y = by + 4 + i * 4.4 - (loud ? 7 : 0); p.poly([[bx - 14, by - 1 + i * 2], [bx - 38 + i * 2, y - 5], [bx - 41 + i * 2, y], [bx - 36 + i * 2, y + 4], [bx - 12, by + 7 + i * 2]], [red, BRASS, VERDIGRIS, COPPER][i]); p.line(bx - 16, by + 2 + i * 2, bx - 38 + i * 2, y, lit(BRASS, 1.3)) }
      house(); p.rect(cx - 1, 74, 3, 16, hex('#1c1420')); p.poly([[cx + 1, 90], [cx + 9, 92], [cx + 9, 76], [cx + 1, 74]], red); p.rect(cx + 5, 82, 2, 3, GOLD); spring()
      p.ellipse(bx, by + 3, 22, 16, ball(BRASS, bx, by + 3, 22, 16)); p.poly([[bx + 6, by - 4], [bx + 19, by - 2], [bx + 21, by + 6], [bx + 13, by + 17], [bx, by + 18]], ball(red, bx + 10, by + 7, 12, 12)); heart(bx + 12, by + 7); plates(bx - 4, by + 3, 18)
      const hx = bx + 13, hy = by - 16; crest(hx - 3, hy - 13, -0.8); orb(p, hx, hy, 15.5, 14.5, BRASS); p.line(hx - 12, hy + 8, hx + 8, hy + 13, lit(BRASS, 0.6), 2)
      if (loud) { p.poly([[hx + 10, hy - 3], [hx + 32, hy - 13], [hx + 13, hy + 4]], ball(lit(COPPER, 1.2), hx + 18, hy - 4, 10, 6)); p.poly([[hx + 9, hy + 4], [hx + 28, hy + 13], [hx + 8, hy + 10]], COPPER); p.poly([[hx + 9, hy], [hx + 22, hy + 2], [hx + 19, hy + 8], [hx + 8, hy + 7]], MAW); p.line(hx + 10, hy + 5, hx + 20, hy + 5, COMB, 2) } else { p.poly([[hx + 12, hy - 1], [hx + 29, hy + 4], [hx + 12, hy + 9]], ball(lit(COPPER, 1.15), hx + 17, hy + 3, 9, 6)); p.line(hx + 13, hy + 5, hx + 26, hy + 4, lit(COPPER, 0.55)); if (!step) p.ellipse(hx + 8, hy + 7, 4.4, 3.6, COMB) }
      eye(hx + 5, hy - 3, 6.6, [2, loud ? -1 : 0], 2.4); wing(bx - 5, by, -1, 1); return
    }
    if (back) { wing(bx - 18, by, -1, 1); wing(bx + 18, by, 1, 0.8) } else { house(); wing(bx - 18, by, -1, 1); wing(bx + 18, by, 1, 0.84) }
    if (!back) spring(); p.ellipse(bx, by + 3, 25, 17, ball(BRASS, bx, by + 3, 25, 17)); if (!back) { p.ellipse(bx, by + 6, 16, 12.5, ball(red, bx, by + 6, 17, 13)); heart(bx, by + 8); for (const g of [-1, 1]) { p.ellipse(bx + g * 9, by + 8, 1.6, 1.6, GOLD); p.rect(bx + g * 9 - 3, by + 11, 6, 1, LEAF) } } plates(bx, by + 3, 24)
    const hy = by - 16; crest(bx, hy - 13, 0); orb(p, bx, hy, 18.5, 14.5, BRASS); if (!back) p.rect(bx - 1, hy - 14, 2, 8, lit(BRASS, 0.65)); plates(bx, hy - 5, 13)
    if (back) {
      p.rect(bx - 1, hy - 13, 2, 26, lit(BRASS, 0.65)); p.line(bx - 13, hy + 10, bx + 13, hy + 10, lit(BRASS, 0.65))
      for (let i = 0; i < 5; i++) { const u = [-2, 2, -1, 1, 0][i], y = by + 22 - Math.abs(u) * 3; p.poly([[bx + u * 3 - 3, by + 2], [bx + u * 3 + 3, by + 2], [bx + u * 9 + 5, y], [bx + u * 9, y + 5], [bx + u * 9 - 5, y]], [VERDIGRIS, VERDIGRIS, COPPER, COPPER, red][i]); p.line(bx + u * 3, by + 3, bx + u * 9, y, lit(BRASS, 1.3)) }
      key(bx, by - 4, false); spring(); house(); return
    }
    eye(bx - 9, hy - 4, 7.4, [loud ? 0 : 2, loud ? -1 : 2], 2); eye(bx + 9, hy - 5, 7.4, [loud ? 1 : -3, loud ? -2 : 1], 3)
    // Its cheeks are full of it, or it is out, or it is over.
    if (loud) { p.poly([[bx - 8, hy + 4], [bx, hy - 7], [bx + 9, hy + 4]], ball(lit(COPPER, 1.25), bx, hy, 9, 6)); p.ellipse(bx + 0.5, hy + 8, 9, step === 2 ? 9 : 7.5, MAW); p.ellipse(bx + 0.5, hy + 12, 5, 3, COMB); p.poly([[bx - 8, hy + 12], [bx + 9, hy + 12], [bx + 0.5, hy + 21]], COPPER) } else { if (!step) for (const g of [-1, 1]) p.ellipse(bx + g * 12, hy + 7, 5.4, 4.6, COMB); p.poly([[bx - 6, hy + 3], [bx + 0.5, hy - 2], [bx + 7, hy + 3], [bx + 0.5, hy + 13]], ball(lit(COPPER, 1.2), bx, hy + 4, 6, 7)); p.line(bx - 4, hy + 5, bx + 4, hy + 5, lit(COPPER, 0.5)) }
  }, spark(p, view, step) {
    if (step === BEATEN) step = 3
    if (view === 'back' || step === 0) return
    const side = view === 'side', x = side ? 101 : 59 + [0, -1, 1, 0][step], y = [0, 38, 36, 43][step], f = hex('#fff0b0'); if (step === 3) { for (const [u, v] of [[-22, -8], [21, -12], [-9, -22], [12, -24]]) { const a = (side ? 76 : x) + u, b = y + v; shine(p, a, b, f); for (const [i, j] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) shine(p, a + i, b + j, FLAME) } return }
    for (const a of side ? [-0.45, -0.1, 0.25] : [-0.55, -0.15, 0.25]) for (const g of side ? [1] : [-1, 1]) for (let k = 0; k < 6; k++) { const r = (side ? 8 : 33) + k + (step - 1) * 2; for (const w of [0, 1]) shine(p, Math.round(x + g * Math.cos(a) * r), Math.round(y + Math.sin(a) * r) + w, f) }
  } },
} satisfies Record<string, Beast>
