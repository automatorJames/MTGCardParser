import { type Beast, type BeastView, ball, GOLD, INK, legs, man, orb, slab, WHITE } from '../beasts/tools.ts'
import { hex, lit, type Pixels, type RGB } from '../pixels.ts'
import type { LookArt } from './index.ts'

// Those who keep the stalls of the night market (world/market/cast.ts): a badger, a fox, a coat with nobody in it, a moth and a cook.

const GREY = hex('#8b8794'), CREAM = hex('#f3ecdc'), PLUM = hex('#8a3f5c'), FOX = hex('#d9702c'), MOTH = hex('#d9cfe6'), DUSK = hex('#6a5a9c'), BONE = hex('#ece4d0'), CLOTH = hex('#f6f2e8')

/** The head of somebody with a muzzle, twelve across, over a person's shoulders: the ears are the caller's. */
function muzzle(p: Pixels, x: number, y: number, view: BeastView, f: RGB, chin: RGB, long: number) {
  orb(p, x, y, 6.2, 5.2, f)
  if (view === 'side') { p.poly([[x + 1, y - 2], [x + 5 + long, y + 1], [x + 5 + long, y + 3], [x, y + 5]], chin); p.rect(x + 4 + long, y, 2, 2, INK) }
  else if (view === 'front') { p.ellipse(x, y + 2.6, 3.4, 2.8, chin); p.rect(x - 1, y + 1, 2, 2, INK) }
}
const front = (step: number) => legs(step)

const threepence: Beast = {
  w: 34, h: 40, body: 25,
  paint(p, view, step) {
    const cx = 17, m = man(p, { cx, foot: 37, view, step, skin: GREY, body: PLUM, legs: PLUM, trim: GOLD, robe: lit(PLUM, 0.8), bw: 12, torso: 8, leg: 7, eye: null }), y = m.hy + 2, side = m.side
    // A shawl with a fringe, and a brooch somebody never came back for.
    p.poly([[cx - 7, m.top], [cx + 7, m.top], [cx + 5, m.top + 6], [cx, m.top + 8], [cx - 5, m.top + 6]], slab(hex('#e8c98a'), cx - 7, 14)); if (!m.back) p.ellipse(cx, m.top + 2, 1.6, 1.6, hex('#7fe0d0'))
    for (const e of side ? [-3] : [-5, 5]) { p.ellipse(cx + e, y - 4, 2.2, 2, GREY); p.ellipse(cx + e, y - 4, 1, 1, CREAM) }
    muzzle(p, cx, y, view, CREAM, CREAM, 3)
    if (m.back) { p.rect(cx - 5, y - 4, 10, 8, GREY); p.rect(cx - 1, y - 5, 2, 9, CREAM) }
    else if (side) { p.poly([[cx - 4, y - 3], [cx + 4, y - 2], [cx + 7, y + 1], [cx - 3, y + 1]], INK); p.rect(cx + 2, y - 1, 1, 1, WHITE) }
    else for (const d of [-1, 1]) { p.poly([[cx + d * 1.6, y - 5], [cx + d * 4.6, y - 4], [cx + d * 4.4, y + 2], [cx + d * 2.2, y + 1.4]], INK); p.set(cx + (d < 0 ? -4 : 3), y - 1, WHITE) }
    // The glass for looking at whoever brings things.
    if (!m.back) { const u = side ? cx + 3 : cx + 3.4; p.ellipse(u, y - 0.5, 2.8, 2.8, GOLD); p.ellipse(u, y - 0.5, 1.8, 1.8, hex('#cfeaf4')); p.rect(u - 0.5, y - 1, 1, 1, INK); p.line(u + 1, y + 2, u + 1, m.top + 3, GOLD) }
    p.rect(cx - 4, y - 7, 8, 2, lit(PLUM, 1.2)); p.ellipse(cx, y - 8, 2.4, 2, lit(PLUM, 1.35))
  },
}

const abel: Beast = {
  w: 34, h: 42, body: 25,
  paint(p, view, step) {
    const cx = 17, foot = 39, s = front(step), side = view === 'side'
    // The tail, which has the honest end.
    if (side) { p.ellipse(cx - 8, foot - 7 + s, 4.5, 3, ball(FOX, cx - 8, foot - 7, 4.5, 3)); p.ellipse(cx - 12, foot - 9 + s, 2.6, 2.2, CREAM) }
    else { p.ellipse(cx + 8, foot - 8 + s, 3.2, 5, ball(FOX, cx + 8, foot - 8, 3.2, 5)); p.ellipse(cx + 9, foot - 13 + s, 2.2, 2.4, CREAM) }
    const m = man(p, { cx, foot, view, step, skin: FOX, body: hex('#4f7a5c'), legs: hex('#4a3a34'), trim: hex('#e8c86a'), bw: 9, torso: 8, leg: 7, eye: null }), y = m.hy + 3
    p.rect(cx - 5, m.top - 1, 10, 3, hex('#c23b4a')); if (!m.back) { p.rect(cx + 1, m.top + 1, 3, 6, hex('#c23b4a')); p.rect(cx + 1, m.top + 5, 3, 1, CREAM) }
    for (const e of side ? [-2, 2] : [-5, 5]) { p.poly([[cx + e - 2.4, y - 3], [cx + e * 1.15, y - 11], [cx + e + 2.4, y - 3]], FOX); p.poly([[cx + e - 1, y - 4], [cx + e * 1.12, y - 8], [cx + e + 1, y - 4]], INK) }
    muzzle(p, cx, y, view, FOX, CREAM, 4)
    if (!m.back && !side) { for (const d of [-1, 1]) { p.ellipse(cx + d * 4, y + 2, 2, 2, CREAM) } p.rect(cx - 4, y - 1, 2, 1, INK); p.rect(cx + 2, y - 2, 2, 2, INK); p.line(cx, y + 5, cx + 3, y + 4, INK) }
    if (side) p.rect(cx + 2, y - 1, 2, 1, INK)
    // A straw hat, with holes for the ears and a ticket in the band.
    p.rect(cx - 8, y - 5, 16, 2, hex('#e3c57c')); p.rect(cx - 4, y - 9, 8, 4, slab(hex('#e3c57c'), cx - 4, 8)); p.rect(cx - 4, y - 6, 8, 1, hex('#c23b4a')); if (!m.back) p.rect(cx - 3, y - 9, 3, 4, WHITE)
  },
}

const nobody: Beast = {
  w: 34, h: 44, body: 25, glow: 0.12,
  paint(p, view, step) {
    const cx = 17, foot = 41, coat = hex('#4c5478'), dim = lit(coat, 0.66), s = front(step), side = view === 'side', w = side ? 6 : 8
    p.poly([[cx - w + 1, 17], [cx + w - 1, 17], [cx + w + 2, foot], [cx - w - 2, foot]], slab(coat, cx - w - 2, w * 2 + 4)); p.rect(cx - w - 1, foot - 1, w * 2 + 2, 2, lit(coat, 0.5))
    p.rect(cx - 3 + s, foot + 1, 3, 1, INK); p.rect(cx + 1 - s, foot + 1, 3, 1, INK)
    if (view === 'front') {
      p.line(cx, 20, cx, foot - 2, dim); for (const v of [23, 28, 33]) { p.rect(cx - 3, v, 2, 2, GOLD); p.rect(cx + 2, v, 2, 2, GOLD) }
      // What is for sale is inside the coat, and one sees a corner of it.
      p.poly([[cx + 1, 24], [cx + 6, 26], [cx + 5, 35], [cx + 1, 36]], INK); p.rect(cx + 2, 27, 3, 4, CREAM); p.rect(cx + 3, 31, 2, 3, hex('#e88a5a'))
    }
    for (const d of side ? [1] : [-1, 1]) { p.poly([[cx + d * (w - 2), 18], [cx + d * (w + 2), 20], [cx + d * (w + 1), 31], [cx + d * (w - 2), 31]], lit(coat, d < 0 ? 1.15 : 0.78)); p.rect(cx + d * w - 1, 31, 3, 2, INK) }
    // Nothing between the collar and the hat but dark.
    p.rect(cx - 5, 10, 10, 8, INK); p.poly([[cx - 7, 19], [cx - 6, 12], [cx - 3, 15], [cx, 19]], lit(coat, 1.25)); p.poly([[cx + 7, 19], [cx + 6, 12], [cx + 3, 15], [cx, 19]], coat)
    if (view === 'back') p.rect(cx - 6, 12, 12, 7, slab(coat, cx - 6, 12))
    p.rect(cx - 10, 9, 20, 2, lit(coat, 0.55)); p.rect(cx - 6, 3, 12, 6, slab(lit(coat, 0.7), cx - 6, 12)); p.rect(cx - 6, 7, 12, 2, hex('#a83a48')); p.rect(cx - 1, 3, 2, 1, dim)
  },
  spark(p, view) {
    const y = 13, f = hex('#ffe86a')
    if (view === 'front') for (const u of [13, 19]) { p.rect(u, y, 2, 2, f); p.set(u, y, WHITE) } else if (view === 'side') p.rect(20, y, 2, 2, f)
  },
}

const lumen: Beast = {
  w: 48, h: 44, body: 25, glow: 0.18,
  paint(p, view, step) {
    const cx = 24, foot = 41, side = view === 'side', beat = [0, 1, 2, 1][step % 4]
    const wing = (d: number, k: number) => {
      const tip = cx + d * (17 - beat) * k
      p.poly([[cx + d * 2, 19], [tip - d * 4, 9 + beat], [tip, 15 + beat], [tip - d, 27], [cx + d * 4, 30]], (x, y) => (Math.hypot(x - (tip - d * 6), y - 19) < 3 ? INK : Math.hypot(x - (tip - d * 6), y - 19) < 4.6 ? hex('#ffd27a') : (x + y) % 9 < 2 ? lit(MOTH, 0.84) : MOTH))
      p.poly([[cx + d * 3, 27], [tip - d * 3, 27], [tip - d * 4, 36], [cx + d * 5, 36]], (_, y) => (y > 33 ? DUSK : lit(MOTH, 0.88)))
    }
    if (side) wing(-1, 0.9); else { wing(-1, 1); wing(1, 1) }
    const m = man(p, { cx, foot, view, step, skin: CREAM, body: DUSK, legs: DUSK, trim: hex('#ffd27a'), robe: DUSK, bw: 8, torso: 8, leg: 9, eye: null }), y = m.hy + 3
    orb(p, cx, m.top + 1, side ? 5 : 7, 3.4, CREAM)
    orb(p, cx, y, 5.6, 5, MOTH)
    // Two feathers for a nose, and eyes that are mostly lamp.
    for (const d of side ? [1] : [-1, 1]) { p.line(cx + d * 2, y - 4, cx + d * 7, y - 11, hex('#b89ad0')); for (let i = 1; i < 5; i++) p.line(cx + d * (2 + i * 1.1), y - 4 - i * 1.5, cx + d * (4.4 + i * 1.1), y - 3.6 - i * 1.5, hex('#b89ad0')) }
    if (side) { p.ellipse(cx + 3, y, 2.4, 2.8, INK); p.rect(cx + 3, y - 1, 1, 1, hex('#ffd27a')) }
    else if (!m.back) for (const d of [-1, 1]) { p.ellipse(cx + d * 3, y, 2.4, 2.9, INK); p.rect(cx + d * 3 - 1, y - 2, 1, 2, hex('#ffd27a')) }
  },
}

const ladle: Beast = {
  w: 36, h: 44, body: 25,
  paint(p, view, step) {
    const cx = 17, foot = 41, m = man(p, { cx, foot, view, step, skin: BONE, body: BONE, legs: lit(BONE, 0.85), trim: lit(BONE, 0.6), bw: 9, torso: 8, leg: 7, eye: null, bare: view === 'side' ? 'both' : 'far' }), { hx, hy, top, side, back } = m
    if (!back) { for (const v of [2, 4]) p.rect(m.l + 1, top + v, 7, 1, INK); p.rect(side ? cx - 1 : cx - 4, top + 3, side ? 4 : 8, 12, CLOTH); p.rect(cx - 2, top + 9, 4, 3, hex('#cfd8c0')); p.set(cx + 2, top + 5, hex('#7a9a4a')); p.set(cx - 3, top + 12, hex('#7a9a4a')) } else p.rect(cx - 4, top + 6, 8, 1, CLOTH)
    if (!back) { if (side) { p.rect(hx + 4, hy + 3, 3, 3, INK); p.rect(hx + 5, hy + 7, 3, 1, INK) } else { p.rect(hx + 1, hy + 3, 2, 3, INK); p.rect(hx + 5, hy + 3, 2, 3, INK); p.set(hx + 4, hy + 6, INK); for (const u of [2, 4, 6]) p.set(hx + u, hy + 7, INK) } }
    // The cap, risen better than any of his bread.
    p.rect(hx, hy - 2, 8, 3, CLOTH); for (const [u, v, r] of [[1, -5, 3], [5, -6, 3.4], [8, -4, 2.6]]) p.ellipse(hx + u, hy + v, r, r * 0.85, ball(CLOTH, hx + u, hy + v, r, r))
    // The ladle, held up like a scepter.
    const x = back ? cx - 8 : cx + 8, y = top + 3 + legs(step)
    p.line(cx + (back ? -4 : 4), top + 2, x, y, BONE, 2); p.line(x, y + 3, x, y - 9, hex('#9aa3b4')); p.ellipse(x + 2, y - 10, 3, 2.4, hex('#c6cedb')); p.ellipse(x + 2, y - 11, 2, 1, hex('#b8c26a'))
  },
}

export const MARKET: LookArt[] = Object.entries({ threepence, abel, nobody, lumen, ladle }).map(([look, beast]) => ({ look, beast }))
