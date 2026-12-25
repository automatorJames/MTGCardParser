import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, type BeastView, EMBER, feathers, FLAME, fire, GOLD, INK, IRON, legs, man, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

// Those met by the way who are no card's creature: whoever guards a dungeon or a ring of stones, one to a land; whatever lies in wait
// beside its roads; and the four couriers, the better the post the faster. What they are like is in world/waylayers.ts.

type Pt = [number, number]
const sided = (view: BeastView) => ({ side: view === 'side', back: view === 'back', front: view === 'front' })
/** A color with a grain to it: straw, leaves, hair. Out of so many pixels one is lighter and one darker. */
const rough = (f: RGB, n = 5, up = 1.25, down = 0.76): Fill => { const hi = lit(f, up), lo = lit(f, down); return (x, y) => { const k = ((x * 7) ^ (y * 13 + x * 3)) % n; return k === 0 ? hi : k === 1 ? lo : f } }
/** The same, but shaded as something round. */
const mound = (f: RGB, cx: number, cy: number, rx: number, ry: number, n = 5): Fill => { const round = ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const c = round(x, y), k = ((x * 7) ^ (y * 13 + x * 3)) % n; return k === 0 ? lit(c, 1.22) : k === 1 ? lit(c, 0.8) : c } }
const dot = (p: Pixels, at: Pt[], f: RGB) => { for (const [x, y] of at) p.set(x, y, f) }
/** Two eyes, or one where only one is seen: white with a pupil that looks where it goes. */
const eyes = (p: Pixels, at: Pt[], w = 3, h = 3, white = WHITE, look = 1) => { for (const [x, y] of at) { p.rect(x, y, w, h, white); p.rect(x + look, y + 1, Math.max(1, w - 2), Math.max(1, h - 1), INK) } }
/** Two feet or four of so many pixels across, that take turns. */
const feet = (p: Pixels, xs: number[], top: number, foot: number, step: number, w: number, f: RGB, toe = lit(f, 0.6)) => xs.forEach((x, i) => { const up = legs(step) * (i % 2 ? -1 : 1) > 0 ? 2 : 0; p.rect(x, top, w, foot - top - up, i % 2 ? lit(f, 0.8) : f); p.rect(x - 1, foot - 1 - up, w + 2, 1, toe) })

export const GUARDS = {
  /** A goose in a morion, with a halberd. It has never let anyone through, and nobody has asked twice. */
  honkingWarden: { w: 48, h: 56, body: 33, paint(p, view, step) {
    const { side, back } = sided(view), cx = side ? 21 : 23, foot = 54, d = sink(step), white = hex('#f4f1ea'), bill = hex('#f0922c'), red = hex('#c63a34'), blue = hex('#3f6fb5'), pike = side ? cx + 15 : cx + 14
    p.rect(pike, 6 + d, 2, foot - 6 - d, slab(WOOD, pike, 2)); p.poly([[pike - 7, 8 + d], [pike, 11 + d], [pike, 18 + d], [pike - 7, 20 + d], [pike - 5, 14 + d]], (x, y) => (y < 13 + d ? WHITE : x < pike - 4 ? STEEL : IRON)); p.poly([[pike, 1 + d], [pike + 2, 1 + d], [pike + 2, 8 + d], [pike, 8 + d]], STEEL); p.poly([[pike + 2, 11 + d], [pike + 6, 13 + d], [pike + 2, 15 + d]], IRON)
    const s = legs(step)
    for (const [x, k] of [[cx - 5, s], [cx + 3, -s]]) { const u = k > 0 ? 2 : 0, v = side ? k * 2 : 0; p.rect(x + v, foot - 8, 2, 7 - u, bill); p.rect(x + v - (side ? 0 : 1), foot - 1 - u, 5, 2, lit(bill, 0.85)) }
    if (side) p.poly([[cx - 10, foot - 20 + d], [cx - 19, foot - 24 + d], [cx - 13, foot - 13 + d]], lit(white, 0.88))
    orb(p, cx, foot - 15 + d, side ? 13 : 10.5, 9.5, white)
    if (!side) { orb(p, cx - 9, foot - 15 + d, 3, 7, lit(white, 0.92)); orb(p, cx + 9, foot - 15 + d, 3, 7, lit(white, 0.82)) } else p.poly([[cx - 8, foot - 19 + d], [cx + 4, foot - 19 + d], [cx + 1, foot - 11 + d], [cx - 12, foot - 13 + d]], lit(white, 0.84))
    const nx = side ? cx + 8 : cx, top = foot - 40 + d
    p.poly([[nx - 3, top + 4], [nx + 3, top + 4], [nx + (side ? 4 : 5), foot - 17 + d], [nx - (side ? 7 : 5), foot - 19 + d]], slab(white, nx - 4, 8))
    // A gorget in the colors of the gate.
    p.rect(nx - 4, top + 15, 9, 3, slab(blue, nx - 4, 9)); p.rect(nx - 4, top + 18, 9, 1, GOLD)
    orb(p, nx, top + 3, 5, 4.5, white)
    if (side) { p.poly([[nx + 3, top + 2], [nx + 12, top + 4], [nx + 11, top + 6], [nx + 3, top + 7]], bill); p.rect(nx + 4, top + 5, 7, 1, lit(bill, 0.6)); p.rect(nx + 1, top + 2, 2, 2, INK) }
    else if (!back) { p.rect(nx - 3, top + 2, 2, 2, INK); p.rect(nx + 2, top + 2, 2, 2, INK); p.rect(nx - 4, top + 1, 3, 1, lit(white, 0.7)); p.rect(nx + 2, top + 1, 3, 1, lit(white, 0.7)); orb(p, nx, top + 6, 3, 2.4, bill); p.rect(nx - 2, top + 6, 5, 1, lit(bill, 0.55)) }
    // The morion, turned up before and behind.
    p.poly([[nx - 5, top], [nx - 3, top - 5], [nx + 1, top - 6], [nx + 4, top - 4], [nx + 6, top]], slab(STEEL, nx - 5, 11)); p.rect(nx - 6, top, 13, 2, IRON); if (side) { p.rect(nx + 6, top - 1, 3, 1, STEEL); p.rect(nx - 8, top - 1, 3, 1, STEEL) }
    p.poly([[nx - 1, top - 6], [nx + 2, top - 9 + (step === 2 ? 1 : 0)], [nx - 6, top - 10], [nx - 9, top - 5]], red); p.rect(nx - 5, top - 9, 4, 1, lit(red, 1.3))
  } },
  /** A hermit crab that has moved into a lighthouse, and keeps it. */
  lampkeeper: { w: 58, h: 66, body: 33, glow: 0.2, paint(p, view, step) {
    const { side, back } = sided(view), cx = 28, foot = 64, d = sink(step), s = legs(step), red = hex('#d9553a'), dark = lit(red, 0.68), white = hex('#f3ead8'), band = hex('#b8332e'), tx = side ? cx - 4 : cx
    for (let i = 0; i < 3; i++) for (const k of [-1, 1]) { const u = (i + (k > 0 ? 1 : 0)) % 2 ? s : -s, x = cx + k * (8 + i * 4); p.line(cx + k * 7, foot - 9 + d, x + k, foot - 11 + d, i % 2 ? dark : red, 2); p.line(x + k, foot - 11 + d, x + k * 3, foot - 1 - (u > 0 ? 2 : 0), i % 2 ? dark : red, 2) }
    // The house on its back.
    p.poly([[tx - 7, 24 + d], [tx + 7, 24 + d], [tx + 11, foot - 8 + d], [tx - 11, foot - 8 + d]], (x, y) => { const f = Math.floor((y - 24 - d + (x - tx) * 0.16) / 7) % 2 ? band : white; return lit(f, x < tx - 4 ? 1.1 : x > tx + 4 ? 0.74 : 1) })
    p.rect(tx - 9, 21 + d, 18, 3, slab(IRON, tx - 9, 18)); for (let i = -8; i <= 7; i += 3) p.rect(tx + i, 18 + d, 1, 3, IRON)
    p.rect(tx - 5, 12 + d, 10, 9, (x, y) => (x === tx - 5 || x === tx + 4 ? IRON : y < 14 + d ? hex('#fff6c8') : FLAME)); p.rect(tx - 1, 12 + d, 1, 9, IRON)
    p.poly([[tx - 7, 12 + d], [tx, 5 + d], [tx + 7, 12 + d]], slab(band, tx - 7, 14)); p.rect(tx - 1, 2 + d, 2, 4, GOLD)
    if (!back) { p.rect(tx - 2, foot - 24 + d, 5, 5, hex('#3a2c3a')); p.rect(tx - 1, foot - 23 + d, 3, 3, FLAME) } else { p.rect(tx - 3, foot - 21 + d, 6, 9, WOOD); p.rect(tx + 1, foot - 16 + d, 1, 1, GOLD) }
    if (back) { orb(p, cx, foot - 7 + d, 12, 4, dark); return }
    orb(p, cx + (side ? 7 : 0), foot - 8 + d, side ? 9 : 13, 5.5, red)
    for (const x of side ? [cx + 11, cx + 15] : [cx - 5, cx + 4]) { p.rect(x, foot - 17 + d, 2, 6, red); orb(p, x + 1, foot - 18 + d, 2.4, 2.4, WHITE); p.rect(x + 1, foot - 18 + d, 1, 2, INK) }
    if (!side) p.rect(cx - 3, foot - 6 + d, 7, 1, hex('#5a1c18'))
    // Claws: a small one, and the one it means.
    const big = side ? cx + 20 : cx + 18, up = step === 2 ? 1 : 0
    p.line(cx + (side ? 13 : 10), foot - 8 + d, big, foot - 13 + d, dark, 3); orb(p, big + 2, foot - 18 + d - up, 5, 6, red); p.poly([[big + 1, foot - 26 + d - up], [big + 4, foot - 26 + d - up], [big + 2, foot - 18 + d - up]], INK)
    if (!side) { p.line(cx - 11, foot - 8 + d, cx - 17, foot - 12 + d, dark, 3); orb(p, cx - 18, foot - 15 + d, 3.6, 4, red); p.poly([[cx - 20, foot - 20 + d], [cx - 17, foot - 20 + d], [cx - 18, foot - 14 + d]], INK) }
  }, spark(p, view, step) { if (view !== 'back') { const x = view === 'side' ? 24 : 28, d = sink(step); dot(p, [[x - 2, 15 + d], [x + 1, 16 + d]], WHITE); if (step % 2 === 0) for (const k of [-1, 1]) for (let i = 0; i < 3; i++) p.set(x + k * (9 + i * 3), 16 + d + (i % 2), hex('#fff0a0')) } } },
  /** The night porter: a skeleton in livery, with every key but the one you need. */
  nightPorter: { w: 40, h: 46, body: 32, glow: 0.12, paint(p, view, step) {
    const wine = hex('#6a2440'), bone = hex('#e6dfc8'), m = man(p, { cx: 19, foot: 44, view, step, skin: bone, body: wine, legs: hex('#2c2436'), trim: GOLD, torso: 10, leg: 9, bw: 9, eye: null }), { hx, hy, side, back } = m
    if (!back) {
      // A face with holes for eyes, and all of its teeth.
      if (side) { p.rect(hx + 5, hy + 3, 3, 3, INK); p.rect(hx + 5, hy + 7, 3, 1, INK); dot(p, [[hx + 6, hy + 4]], hex('#ffcf5a')) } else { p.rect(hx + 1, hy + 3, 3, 3, INK); p.rect(hx + 5, hy + 3, 2, 3, INK); dot(p, [[hx + 2, hy + 4], [hx + 5, hy + 4]], hex('#ffcf5a')); p.rect(hx + 2, hy + 7, 5, 1, INK); dot(p, [[hx + 3, hy + 7], [hx + 5, hy + 7]], WHITE) }
      for (let i = 0; i < 4; i++) { p.set(side ? m.r - 2 : 17, m.top + 1 + i * 2, GOLD); if (!side) p.set(21, m.top + 1 + i * 2, GOLD) }
    }
    // Pillbox and strap.
    p.rect(hx, hy - 3, 8, 4, slab(wine, hx, 8)); p.rect(hx, hy, 8, 1, GOLD); p.rect(hx + 3, hy - 4, 2, 1, GOLD)
    p.rect(m.l - 2, m.top, 3, 2, GOLD); if (!side) p.rect(m.r - 1, m.top, 3, 2, lit(GOLD, 0.8))
    // The ring of keys, and a candle in the other hand.
    const [kx, ky] = m.off, sw = step === 1 ? 1 : 0
    if (!side || back) { p.ellipse(kx, ky + 5, 3.4, 3.4, GOLD); p.ellipse(kx, ky + 5, 2, 2, hex('#2c2436')); for (const [i, l] of [[-3, 5], [-1, 7], [2, 6]]) { p.rect(kx + i + sw, ky + 7, 1, l, i === -1 ? STEEL : GOLD); p.rect(kx + i + sw, ky + 5 + l, 2, 2, i === -1 ? STEEL : GOLD) } }
    const [cx, cy] = m.hand
    p.rect(cx - 1, cy + 1, 6, 1, GOLD); p.rect(cx + 1, cy - 5, 2, 6, hex('#f6efd8')); p.rect(cx + 1, cy - 8, 2, 3, EMBER); p.set(cx + 1, cy - 9, FLAME)
  }, spark(p, view, step) { if (view !== 'back') p.set(view === 'side' ? 23 : 25, 23 + (step % 2), WHITE) } },
  /** A furnace that keeps the door: shades, a bow tie, and folded arms. */
  furnaceBouncer: { w: 60, h: 60, body: 38, glow: 0.25, paint(p, view, step) {
    const { side, back } = sided(view), cx = 30, foot = 58, d = sink(step), iron = hex('#4d4a58'), hot = hex('#ff7a2a'), dark = lit(iron, 0.62)
    feet(p, side ? [cx - 6, cx + 1] : [cx - 11, cx + 5], foot - 10, foot, step, side ? 6 : 7, dark, lit(iron, 0.4))
    // Two chimneys where the shoulders are.
    for (const x of side ? [cx - 6] : [cx - 15, cx + 10]) { p.rect(x, 16 + d, 6, 14, slab(iron, x, 6)); p.rect(x - 1, 15 + d, 8, 2, lit(iron, 1.3)); fire(p, [[x + 1, 15 + d], [x + 3, 15 + d]], 8, 0.2, step) }
    p.poly([[cx - (side ? 12 : 17), 26 + d], [cx + (side ? 12 : 17), 26 + d], [cx + (side ? 13 : 16), foot - 12 + d], [cx + 8, foot - 7 + d], [cx - 8, foot - 7 + d], [cx - (side ? 13 : 16), foot - 12 + d]], (x, y) => { const f = (x - cx) / 17 + (y - 38) / 40; return f < -0.55 ? lit(iron, 1.35) : f > 0.45 ? dark : iron })
    p.rect(cx - (side ? 12 : 17), 28 + d, side ? 24 : 34, 1, lit(iron, 1.5)); for (let i = -14; i <= 14; i += 4) if (Math.abs(i) < (side ? 11 : 16)) p.set(cx + i, 30 + d, lit(iron, 1.6))
    if (!back) { const w = side ? 7 : 15, x = side ? cx + 5 : cx - 7; p.rect(x, 41 + d, w, 8, (u, v) => ((v - d) % 3 === 0 ? dark : (u + v + step) % 5 === 0 ? FLAME : hot)); p.rect(x - 1, 40 + d, w + 2, 1, lit(iron, 0.5)); p.rect(x - 1, 49 + d, w + 2, 1, lit(iron, 0.5)) }
    else { p.rect(cx - 6, 34 + d, 12, 12, lit(iron, 0.8)); for (let i = 0; i < 3; i++) p.rect(cx - 5, 36 + d + i * 3, 10, 1, dark) }
    // The arms, folded; it has been standing like this for forty years.
    if (!back && !side) { p.line(cx - 17, 29 + d, cx - 19, 37 + d, iron, 5); p.line(cx + 14, 29 + d, cx + 16, 37 + d, dark, 5); p.rect(cx - 17, 34 + d, 28, 5, slab(lit(iron, 1.12), cx - 17, 28)); p.rect(cx - 8, 37 + d, 24, 4, slab(iron, cx - 8, 24)); p.rect(cx + 9, 33 + d, 5, 5, lit(iron, 1.4)); p.rect(cx - 13, 38 + d, 5, 4, lit(iron, 1.3)) }
    else if (side) { p.line(cx - 2, 29 + d, cx - 1, 38 + d, lit(iron, 1.15), 6); p.rect(cx, 35 + d, 14, 5, slab(iron, cx, 14)) } else { p.line(cx - 18, 29 + d, cx - 19, 40 + d, iron, 5); p.line(cx + 14, 29 + d, cx + 15, 40 + d, dark, 5) }
    const hx = cx + (side ? 2 : 0)
    p.rect(hx - 5, 15 + d, 10, 11, slab(lit(iron, 1.2), hx - 5, 10)); p.rect(hx - 4, 14 + d, 8, 1, lit(iron, 1.5))
    if (back) return
    if (side) { p.rect(hx - 1, 18 + d, 7, 3, INK); p.set(hx + 4, 18 + d, WHITE); p.rect(hx + 1, 23 + d, 4, 1, hot) }
    else { p.rect(hx - 5, 18 + d, 10, 1, INK); p.rect(hx - 4, 18 + d, 4, 3, INK); p.rect(hx + 1, 18 + d, 4, 3, INK); dot(p, [[hx - 3, 18 + d], [hx + 2, 18 + d]], WHITE); p.rect(hx - 2, 23 + d, 5, 1, hot); const t = 27 + d; p.poly([[hx - 5, t - 1], [hx, t + 1], [hx - 5, t + 4]], hex('#c8313c')); p.poly([[hx + 5, t - 1], [hx, t + 1], [hx + 5, t + 4]], hex('#9c2430')); p.rect(hx - 1, t, 2, 3, hex('#e85a60')) }
  } },
  /** A hedge that was clipped into the shape of a sergeant, and took it to heart. */
  hedgeSergeant: { w: 46, h: 58, body: 34, paint(p, view, step) {
    const { side, back } = sided(view), cx = 22, foot = 56, d = sink(step), leaf = hex('#4f9a45'), dim = hex('#377238'), wood = hex('#6b4c30'), s = legs(step)
    for (const [x, k] of side ? [[cx - 4 - s * 2, s], [cx + 1 + s * 2, -s]] : [[cx - 7, s], [cx + 3, -s]]) { p.rect(x, foot - 13, 5, 7, rough(dim, 5)); p.rect(x + 1, foot - 7, 3, 6 - (k > 0 ? 2 : 0), wood); p.rect(x, foot - 1 - (k > 0 ? 2 : 0), 5, 1, lit(wood, 0.6)) }
    // The shears, held as a sabre is.
    const hx = side ? cx + 10 : cx + 14
    p.line(hx + 1, 32 + d, hx + 3, 11 + d, STEEL, 2); p.line(hx + 2, 32 + d, hx - 1, 12 + d, IRON, 2); p.rect(hx, 32 + d, 3, 2, GOLD); p.line(hx, 34 + d, hx - 2, 39 + d, hex('#b8402c'), 2); p.line(hx + 2, 34 + d, hx + 4, 39 + d, hex('#b8402c'), 2)
    p.poly([[cx - (side ? 7 : 11), 26 + d], [cx + (side ? 7 : 11), 26 + d], [cx + (side ? 6 : 8), foot - 12 + d], [cx - (side ? 6 : 8), foot - 12 + d]], mound(leaf, cx, 35, 11, 11))
    p.rect(cx - (side ? 6 : 8), 39 + d, side ? 12 : 16, 2, lit(wood, 0.9)); p.rect(cx - 1, 39 + d, 3, 2, GOLD)
    if (!side) { orb(p, cx - 11, 28 + d, 4, 3.6, leaf); orb(p, cx + 11, 28 + d, 4, 3.6, dim); p.line(cx - 13, 30 + d, cx - 13, 40 + d, rough(leaf), 4); p.line(cx + 11, 30 + d, cx + 13, 35 + d, rough(dim), 4) } else { orb(p, cx, 28 + d, 4, 3.6, leaf); p.line(cx, 30 + d, cx + 8, 34 + d, rough(leaf, 5, 1.35), 4) }
    const fx = cx + (side ? 1 : 0)
    orb(p, fx, 18 + d, 7, 6.5, leaf); p.rect(fx - 6, 15 + d, 12, 8, mound(leaf, fx, 18, 7, 7))
    // A cap, a peak, and a mustache of which it is proud.
    p.poly([[fx - 9, 9 + d], [fx + 9, 9 + d], [fx + 7, 14 + d], [fx - 7, 14 + d]], mound(dim, fx, 11, 9, 4)); p.rect(fx - 7, 13 + d, 14, 1, GOLD)
    if (back) p.rect(fx - 6, 14 + d, 12, 2, lit(dim, 0.7)); else if (side) { p.rect(fx + 2, 14 + d, 8, 2, lit(dim, 0.55)); p.rect(fx + 4, 17 + d, 2, 2, INK); p.rect(fx + 3, 21 + d, 6, 2, lit(dim, 0.5)); p.set(fx + 9, 20 + d, lit(dim, 0.5)) }
    else { p.rect(fx - 7, 14 + d, 14, 2, lit(dim, 0.55)); p.rect(fx - 4, 17 + d, 2, 2, INK); p.rect(fx + 3, 17 + d, 2, 2, INK); p.rect(fx - 6, 21 + d, 13, 2, lit(dim, 0.5)); dot(p, [[fx - 7, 20 + d], [fx + 7, 20 + d]], lit(dim, 0.5)) }
    // Medals: they flower in May.
    if (!back) for (const [x, y, f] of [[-7, 31, '#ff9db0'], [-4, 31, '#fff0a0'], [-7, 34, '#c8a0ff']] as [number, number, string][]) if (!side || x > -6) p.rect(cx + x + (side ? 7 : 0), y + d, 2, 2, hex(f))
    // And the robin, whom nobody has dared to mention.
    const b = back ? fx + 3 : fx - 5, hop = step === 2 ? 1 : 0
    orb(p, b, 6 + d - hop, 2.6, 2.6, hex('#8a6248')); if (!back) { p.rect(b - 1, 6 + d - hop, 3, 2, hex('#e2603a')); p.set(b + 1, 4 + d - hop, INK); p.set(b + 3, 5 + d - hop, GOLD) }
  } },
  /** A cow of the heath, all fringe, who takes the toll in grass. */
  tollCow: { w: 64, h: 50, body: 32, paint(p, view, step) {
    const { side, back } = sided(view), foot = 48, d = sink(step), coat = hex('#c4702e'), dim = lit(coat, 0.7), horn = hex('#efe2c0'), cx = side ? 27 : 32
    const hairs = (x: number, y: number, w: number, long: number, f = coat) => { for (let i = 0; i < w; i++) p.rect(x + i, y, 1, long + ((i * 5) % 4) - 1, i % 3 === 0 ? lit(f, 1.2) : i % 3 === 1 ? f : lit(f, 0.8)) }
    if (side) {
      feet(p, [cx - 14, cx - 9, cx + 7, cx + 12], foot - 13, foot, step, 5, dim, hex('#3a2a2a'))
      orb(p, cx, foot - 21 + d, 19, 10, coat); hairs(cx - 17, foot - 18 + d, 33, 10); p.line(cx - 19, foot - 26 + d, cx - 21, foot - 12 + d, dim, 2); hairs(cx - 23, foot - 13 + d, 4, 5, dim)
      const hx = cx + 22, hy = foot - 27 + d
      p.line(hx - 2, hy - 4, hx - 6, hy - 12, horn, 2); p.line(hx + 1, hy - 4, hx + 8, hy - 11, horn, 3); p.rect(hx + 8, hy - 13, 2, 3, lit(horn, 0.6))
      orb(p, hx, hy + 1, 8, 7, coat); orb(p, hx + 6, hy + 6, 4.5, 3.6, hex('#e0a088')); p.rect(hx + 8, hy + 5, 1, 2, INK); hairs(hx - 4, hy - 6, 11, 10, lit(coat, 1.08))
      p.rect(hx - 6, hy + 10, 6, 1, WOOD); p.rect(hx - 5, hy + 11, 5, 5, slab(GOLD, hx - 5, 5)); p.set(hx - 3, hy + 16, INK)
      return
    }
    feet(p, [cx - 10, cx + 5], foot - 13, foot, step, 5, dim, hex('#3a2a2a'))
    orb(p, cx, foot - 20 + d, 14, 11, coat); hairs(cx - 13, foot - 17 + d, 26, 10)
    if (back) { p.line(cx, foot - 28 + d, cx + 1, foot - 14 + d, dim, 2); hairs(cx - 1, foot - 14 + d, 4, 6, dim); for (const k of [-1, 1]) { p.line(cx + k * 6, foot - 31 + d, cx + k * 18, foot - 35 + d, horn, 3) } orb(p, cx, foot - 31 + d, 7, 4, dim); return }
    const hy = foot - 27 + d
    for (const k of [-1, 1]) { p.line(cx + k * 6, hy - 4, cx + k * 17, hy - 3, horn, 3); p.line(cx + k * 17, hy - 3, cx + k * 22, hy - 11, horn, 3); p.rect(cx + k * 22, hy - 13, 2, 3, lit(horn, 0.6)); orb(p, cx + k * 11, hy + 1, 4, 2.4, dim) }
    orb(p, cx, hy + 1, 9, 9, coat); orb(p, cx, hy + 9, 6, 4.2, hex('#e0a088')); dot(p, [[cx - 3, hy + 9], [cx - 3, hy + 10], [cx + 2, hy + 9], [cx + 2, hy + 10]], INK)
    hairs(cx - 8, hy - 7, 17, 12, lit(coat, 1.08))
    p.rect(cx - 8, hy + 13, 16, 1, WOOD); p.rect(cx - 8, hy + 14, 17, 7, slab(hex('#d9b98a'), cx - 8, 17))
    // TOLL, as well as a cow writes.
    for (const [x, y, w, h] of [[-7, 16, 3, 1], [-6, 16, 1, 4], [-3, 16, 3, 4], [1, 16, 1, 4], [1, 19, 3, 1], [5, 16, 1, 4], [5, 19, 3, 1]]) p.rect(cx + x, hy + y, w, h, INK)
    p.rect(cx - 2, hy + 17, 1, 2, hex('#d9b98a'))
  } },
  /** A sphinx of salt. It has forgotten the riddle and won't admit it. */
  saltSphinx: { w: 60, h: 56, body: 34, paint(p, view, step) {
    const { side, back } = sided(view), foot = 54, d = step === 2 ? 1 : 0, salt = hex('#e6dcd0'), dim = lit(salt, 0.76), teal = hex('#4fa8a0'), cx = side ? 26 : 30
    const crack = (at: Pt[]) => { for (let i = 1; i < at.length; i++) p.line(...at[i - 1], ...at[i], lit(salt, 0.62)) }
    const face = (x: number, y: number) => {
      // The cloth over its head falls to the shoulders on either side.
      p.poly([[x - 7, y - 7], [x + 7, y - 7], [x + 11, y + 12], [x + 5, y + 12], [x - 5, y + 12], [x - 11, y + 12]], (u, v) => (Math.floor((v + Math.abs(u - x) * 0.4) / 2) % 2 ? teal : hex('#efe7d7'))); p.rect(x - 7, y - 8, 14, 2, GOLD)
      if (back) return
      const fx = side ? x + 2 : x
      p.rect(fx - 5, y - 5, 10, 12, slab(salt, fx - 5, 10)); p.rect(fx - 4, y + 7, 8, 1, dim)
      if (side) { p.rect(fx + 1, y - 1, 3, 2, INK); p.rect(fx + 5, y, 1, 3, salt); p.rect(fx + 1, y + 5, 4, 1, lit(salt, 0.5)); p.rect(fx, y - 3, 5, 1, lit(salt, 0.55)) }
      else { p.rect(fx - 4, y - 1, 3, 2, INK); p.rect(fx + 1, y - 1, 3, 2, INK); p.rect(fx - 4, y - 3, 3, 1, lit(salt, 0.55)); p.rect(fx + 1, y - 4, 3, 1, lit(salt, 0.55)); p.rect(fx - 1, y + 1, 2, 2, dim); p.rect(fx - 2, y + 5, 4, 1, lit(salt, 0.5)) }
      p.rect(fx - 1 + (side ? 2 : 0), y + 8, 3, 5, teal)
    }
    if (side) {
      p.line(cx - 18, foot - 9, cx - 23, foot - 18 - d, dim, 3); orb(p, cx - 23, foot - 21 - d, 3, 3, salt)
      orb(p, cx - 6, foot - 13, 16, 10, salt); orb(p, cx - 13, foot - 8, 8, 8, salt); p.rect(cx - 16, foot - 3, 13, 4, slab(salt, cx - 16, 13)); p.poly([[cx + 1, foot - 26], [cx + 13, foot - 24], [cx + 13, foot - 4], [cx + 2, foot - 4]], slab(salt, cx + 1, 13))
      p.rect(cx + 3, foot - 4, 22 + legs(step), 5, slab(salt, cx + 3, 24)); for (const x of [22, 19]) p.rect(cx + x, foot - 2, 1, 3, dim)
      crack([[cx - 14, foot - 20], [cx - 10, foot - 14], [cx - 12, foot - 9]]); face(cx + 8, foot - 35 + d); return
    }
    orb(p, cx, foot - 12, 15, 12, salt); orb(p, cx - 13, foot - 7, 6, 7, salt); orb(p, cx + 13, foot - 7, 6, 7, dim)
    if (back) { p.line(cx + 2, foot - 5, cx + 14, foot - 3, dim, 3); orb(p, cx + 16, foot - 5 - d, 3, 3, salt) }
    else { for (const x of [cx - 10, cx + 3]) { p.rect(x, foot - 16, 7, 16, slab(salt, x, 7)); p.rect(x - 1, foot - 3, 9, 4, slab(salt, x - 1, 9)); p.rect(x + 1, foot - 1, 1, 2, dim); p.rect(x + 4, foot - 1, 1, 2, dim) } crack([[cx + 5, foot - 15], [cx + 7, foot - 10], [cx + 5, foot - 6]]) }
    face(cx, foot - 33 + d)
  } },
  /** A turnstile that has come to believe in itself. Exact change only. */
  turnstile: { w: 56, h: 52, body: 33, glow: 0.1, paint(p, view, step) {
    const { side, back } = sided(view), foot = 50, d = sink(step), brass = hex('#c9954a'), rust = hex('#9c5a34'), cx = side ? 24 : 24, half = side ? 8 : 12
    feet(p, side ? [cx - 5, cx + 2] : [cx - 9, cx + 5], foot - 7, foot, step, 4, rust, hex('#4a3428'))
    p.rect(cx - half, 14 + d, half * 2, foot - 20, slab(brass, cx - half, half * 2)); p.rect(cx - half - 1, 12 + d, half * 2 + 2, 3, lit(brass, 1.25)); p.rect(cx - half - 1, foot - 8 + d, half * 2 + 2, 2, rust)
    for (const y of [17, foot - 11]) for (const x of [-half + 1, half - 2]) p.set(cx + x, y + d, lit(brass, 1.5))
    // Its lamp: green for go, which it has never been.
    p.rect(cx - 2, 7 + d, 4, 5, slab(hex('#e2465c'), cx - 2, 4)); p.rect(cx - 3, 11 + d, 6, 1, IRON)
    // The arms go round: three bars about a hub.
    const hx = cx + half + 1, hy = 27 + d
    for (let i = 0; i < 3; i++) { const a = (i / 3) * Math.PI * 2 + step * 0.52, x = hx + 1 + Math.cos(a) * (side ? 5 : 14), y = hy + Math.sin(a) * 13; p.line(hx + 1, hy, x, y, i ? IRON : STEEL, 3); orb(p, x + 1, y, 2, 2, STEEL) }
    orb(p, hx + 1, hy, 4, 4, rust); p.rect(hx, hy - 1, 2, 2, GOLD)
    if (back) { for (let i = 0; i < 4; i++) p.rect(cx - 7, 22 + d + i * 3, 14, 1, rust); return }
    if (side) { orb(p, cx + 3, 21 + d, 3.4, 3.4, hex('#f4ead2')); p.rect(cx + 4, 20 + d, 2, 2, INK); p.rect(cx + 2, 30 + d, 5, 2, INK) }
    else {
      for (const x of [cx - 6, cx + 6]) { orb(p, x, 21 + d, 4, 4, rust); orb(p, x, 21 + d, 3, 3, hex('#f4ead2')) }
      p.line(cx - 6, 21 + d, cx - 5 + (step === 1 ? -2 : 0), 19 + d, INK, 1); p.rect(cx - 6, 20 + d, 2, 2, INK); p.rect(cx + 5, 20 + d, 2, 2, INK)
      p.rect(cx - 5, 28 + d, 11, 5, rust); p.rect(cx - 4, 30 + d, 9, 1, INK); p.rect(cx + 6, 29 + d, 2, 1, GOLD); p.rect(cx - 5, 36 + d, 11, 3, hex('#f4ead2')); p.rect(cx - 4, 37 + d, 2, 1, INK); p.rect(cx - 1, 37 + d, 3, 1, INK); p.rect(cx + 3, 37 + d, 2, 1, INK)
    }
  } },
  /** A silver door on its feet, with the knocker for a face. It opens for those who knock right, and nobody does. */
  standingDoor: { w: 46, h: 62, body: 34, glow: 0.08, paint(p, view, step) {
    const { side, back } = sided(view), foot = 60, d = sink(step), silver = hex('#c3ccd8'), dim = lit(silver, 0.7), cx = 22, half = side ? 4 : 13
    feet(p, side ? [cx - 3, cx + 1] : [cx - 9, cx + 5], foot - 8, foot, step, 4, hex('#6d7688'), hex('#3c4252'))
    if (side) { p.rect(cx - half, 9 + d, half * 2, foot - 16, slab(silver, cx - half, half * 2)); p.poly([[cx - half, 9 + d], [cx, 6 + d], [cx + half, 9 + d]], silver); for (const y of [16, 40]) p.rect(cx - half - 2, y + d, 3, 5, GOLD) }
    else {
      p.ellipse(cx, 17 + d, half, 12, (x, y) => (x > cx + 6 ? dim : y < 12 + d ? lit(silver, 1.2) : silver)); p.rect(cx - half, 17 + d, half * 2, foot - 25, slab(silver, cx - half, half * 2))
      // Panels, sunk in.
      for (const x of [cx - 10, cx + 2]) { p.rect(x, 38 + d, 8, 11, dim); p.rect(x + 1, 39 + d, 7, 10, lit(silver, 0.92)) }
      for (const y of [16, 44]) { p.rect(back ? cx + half - 6 : cx - half, y + d, 6, 2, GOLD); p.rect(back ? cx + half - 1 : cx - half, y - 1 + d, 1, 4, lit(GOLD, 0.7)) }
      p.rect(back ? cx - 11 : cx + 10, 33 + d, 2, 3, GOLD)
    }
    const swing = step === 1 ? -1 : step === 3 ? 1 : 0
    if (back) { p.rect(cx - 2, 14 + d, 5, 2, dim); return }
    if (side) { orb(p, cx + 6, 23 + d, 4, 5, GOLD); p.set(cx + 8, 22 + d, INK); p.line(cx + 8, 26 + d, cx + 9, 32 + d + swing, lit(GOLD, 0.75), 2); return }
    // A lion's face in brass, and the ring it can't put down.
    orb(p, cx, 22 + d, 8, 7.5, lit(GOLD, 0.82)); orb(p, cx, 22 + d, 6, 6, GOLD); dot(p, [[cx - 7, 16 + d], [cx + 7, 16 + d], [cx - 8, 21 + d], [cx + 8, 21 + d]], lit(GOLD, 1.3))
    p.rect(cx - 4, 19 + d, 3, 1, lit(GOLD, 0.5)); p.rect(cx + 2, 19 + d, 3, 1, lit(GOLD, 0.5)); p.rect(cx - 3, 20 + d, 2, 2, INK); p.rect(cx + 2, 20 + d, 2, 2, INK); p.rect(cx - 1, 23 + d, 3, 2, lit(GOLD, 0.55))
    p.ellipse(cx + swing, 30 + d, 5, 5, lit(GOLD, 0.7)); p.ellipse(cx + swing, 30 + d, 3.2, 3.2, silver); p.rect(cx - 2, 25 + d, 5, 2, lit(GOLD, 1.1))
  } },
} satisfies Record<string, Beast>

export const AMBUSHERS = {
  /** A picnic with nobody at it. It looks perfect. */
  perfectPicnic: { w: 50, h: 34, body: 24, paint(p, view, step) {
    const { side, back } = sided(view), cx = 24, foot = 32, d = step === 1 ? 2 : step === 3 ? 1 : 0, wicker = hex('#c8924e'), dark = lit(wicker, 0.66), red = hex('#d8424a'), half = side ? 11 : 14
    // The cloth creeps along on its corners.
    const w = side ? 18 : 22, cloth: Fill = (x, y) => ((Math.floor((x + 40) / 3) + Math.floor(y / 2)) % 2 ? red : WHITE)
    p.poly([[cx - w + 4, foot - 6], [cx + w - 4, foot - 6], [cx + w + (step === 1 ? 1 : 0), foot + 1], [cx - w - (step === 3 ? 1 : 0), foot + 1]], cloth)
    p.rect(cx - half, foot - 14, half * 2, 12, (x, y) => ((x + (Math.floor(y / 2) % 2) * 2) % 4 < 2 ? wicker : dark)); p.rect(cx - half - 1, foot - 3, half * 2 + 2, 2, dark)
    if (back) { p.rect(cx - half - 1, foot - 17 - d, half * 2 + 2, 4, lit(wicker, 1.1)); p.line(cx - 8, foot - 17 - d, cx, foot - 25 - d, wicker, 2); p.line(cx + 8, foot - 17 - d, cx, foot - 25 - d, dark, 2); return }
    // Between basket and lid: dark, two eyes and a good many teeth.
    const top = foot - 20 - d
    p.rect(cx - half + 1, top + 2, half * 2 - 2, 5 + d, INK)
    for (const x of side ? [cx + 5] : [cx - 6, cx + 4]) { p.rect(x, top + 2, 3, 2, FLAME); p.set(x + 1, top + 3, INK) }
    for (let x = cx - half + 1; x < cx + half - 1; x += 3) { p.rect(x, foot - 15, 2, 2, WHITE); p.set(x, foot - 16, WHITE) }
    p.poly([[cx - half - 1, top + 1], [cx - half + 1, top - 4], [cx + half - 1, top - 4], [cx + half + 1, top + 1]], (x, y) => ((x + y) % 4 < 2 ? lit(wicker, 1.15) : wicker)); p.rect(cx - half - 1, top + 1, half * 2 + 2, 1, dark)
    p.line(cx - 7, top - 4, cx - 3, top - 9, wicker, 2); p.line(cx + 6, top - 4, cx + 3, top - 9, dark, 2); p.rect(cx - 3, top - 10, 7, 2, wicker)
    // The bait: a sausage hangs out like a tongue, and there is a sandwich.
    if (side) { p.line(cx + half - 3, foot - 13, cx + half + 2, foot - 5, hex('#c65a52'), 3) } else { p.rect(cx - 2, foot - 14, 4, 6 + (step % 2), hex('#c65a52')); p.rect(cx - 1, foot - 13, 1, 5, hex('#e88f80')) }
    p.poly([[cx - w + 3, foot - 2], [cx - w + 9, foot - 2], [cx - w + 9, foot - 7]], hex('#f2dca4')); p.line(cx - w + 4, foot - 2, cx - w + 9, foot - 5, hex('#6db04a'), 1)
  } },
  /** It is only a puddle. It has a periscope. */
  deeperPuddle: { w: 54, h: 40, body: 26, glow: 0.05, paint(p, view, step) {
    const { side, back } = sided(view), cx = 26, foot = 38, sea = hex('#3f86c2'), deep = hex('#2a5a94'), foam = hex('#b9e4f2'), skin = hex('#8a63b8'), d = sink(step), w = 23 + (step % 2)
    p.ellipse(cx, foot - 6, w, 6.4, deep); p.ellipse(cx, foot - 7, w - 2, 5, sea); p.ellipse(cx - 8, foot - 8, 7, 1.6, foam); p.ellipse(cx + 12, foot - 5, 4, 1, foam)
    // What lives in it: a head to the eyes, and an arm with suckers at either end.
    const arm = (x: number, k: number, tall: number) => { for (let i = 0; i < tall; i++) { const s = Math.round(Math.sin((i + step * 1.6) / 3) * 1.6) * k; p.rect(x + s + (i > tall - 4 ? k * (i - tall + 4) : 0), foot - 8 - i, Math.max(2, 5 - Math.floor(i / 5)), 1, i % 2 ? skin : lit(skin, 1.12)); if (i % 3 === 0 && !back) p.set(x + s + 1, foot - 8 - i, hex('#e3c8f0')) } }
    arm(cx - 19, -1, 17); arm(cx + 14, 1, 13)
    p.ellipse(cx + (side ? 3 : 0), foot - 13 + d, 8.5, 8.5, ball(skin, cx + (side ? 3 : 0), foot - 13 + d, 8.5, 8.5)); p.rect(cx - 9, foot - 8, 20, 4, sea); p.ellipse(cx + 1, foot - 7, 10, 1.4, foam)
    if (!back) { if (side) eyes(p, [[cx + 6, foot - 16 + d]], 4, 4, FLAME, 2); else { eyes(p, [[cx - 6, foot - 16 + d], [cx + 3, foot - 16 + d]], 4, 4, FLAME); p.line(cx - 7, foot - 18 + d, cx - 3, foot - 17 + d, INK); p.line(cx + 7, foot - 18 + d, cx + 3, foot - 17 + d, INK) } }
    const px = cx + (side ? -7 : 9), brass = hex('#c9954a')
    p.rect(px, foot - 31, 3, 22, slab(brass, px, 3)); p.rect(px - (back ? 0 : 1), foot - 34, back ? 3 : side ? 7 : 5, 5, slab(brass, px - 1, 6)); if (!back) p.rect(side ? px + 5 : px, foot - 33, side ? 1 : 3, 3, foam)
  } },
  /** Three rats in one coat, who would like to ask you the way. */
  kindStranger: { w: 40, h: 58, body: 36, paint(p, view, step) {
    const { side, back } = sided(view), cx = 19, foot = 56, d = sink(step), coat = hex('#7d6a4e'), dim = lit(coat, 0.68), fur = hex('#8b8793'), pink = hex('#e6a0a8'), s = legs(step), sway = step === 1 ? 1 : step === 3 ? -1 : 0
    // The lowest one's feet, and a tail that shouldn't be there.
    for (const [x, k] of side ? [[cx - 4 - s * 2, s], [cx + 2 + s * 2, -s]] : [[cx - 6, s], [cx + 3, -s]]) p.rect(x, foot - 3 - (k > 0 ? 1 : 0), 5, 3, pink)
    p.line(cx - 7, foot - 5, cx - 15, foot - 2 - sway, pink, 2); p.line(cx - 15, foot - 2 - sway, cx - 18, foot - 6 - sway, pink, 1)
    const hem = side ? 9 : 12, sh = side ? 6 : 10
    p.poly([[cx - sh + sway, 24 + d], [cx + sh + sway, 24 + d], [cx + hem, foot - 3], [cx - hem, foot - 3]], (x, y) => (x < cx - 5 ? lit(coat, 1.14) : x > cx + 5 ? dim : y % 9 === 8 ? lit(coat, 0.86) : coat))
    if (!back) {
      const bx = side ? cx + 4 : cx
      p.line(bx + sway, 26 + d, bx + (side ? 4 : 0), foot - 4, dim)
      // The one in the middle looks out between two buttons.
      p.rect(bx - 3 + sway, 35 + d, 7, 5, INK); p.rect(bx - 2 + sway, 36 + d, 2, 2, FLAME); p.rect(bx + 2 + sway, 36 + d, 2, 2, FLAME); p.rect(bx + sway, 38 + d, 2, 2, pink)
      for (const y of [30, 44, 49]) p.rect(bx + 1 + sway, y + d, 2, 2, GOLD)
    } else p.rect(cx - 6, 39, 12, 2, dim)
    // Sleeves, with nothing in one of them.
    if (!side) { p.line(cx - sh + sway, 26 + d, cx - 13, 40 + d, lit(coat, 1.1), 5); p.rect(cx - 15, 40 + d, 5, 3, pink); p.line(cx + sh - 3 + sway, 26 + d, cx + 10, 41 + d + s, dim, 5) } else { p.line(cx + sway - 1, 27 + d, cx + 6 + s, 39 + d, lit(coat, 1.14), 5); p.rect(cx + 6 + s, 40 + d, 4, 3, pink) }
    // The top one's face under a hat, and spectacles, and a mustache that is whiskers.
    const hx = cx + sway * 2 + (side ? 1 : 0)
    if (!side) for (const k of [-1, 1]) { orb(p, hx + k * 6, 14 + d, 3, 3, fur); if (!back) orb(p, hx + k * 6, 14 + d, 1.8, 1.8, pink) } else orb(p, hx - 4, 14 + d, 3, 3.4, fur)
    orb(p, hx, 18 + d, 6, 5.6, fur); p.rect(hx - 7, 24 + d, 14, 3, slab(lit(coat, 1.2), hx - 7, 14))
    if (side) { p.poly([[hx + 3, 16 + d], [hx + 11, 20 + d], [hx + 3, 23 + d]], fur); p.rect(hx + 10, 19 + d, 2, 2, pink); p.rect(hx + 2, 16 + d, 3, 3, GOLD); p.set(hx + 3, 17 + d, INK); p.line(hx + 7, 21 + d, hx + 5, 24 + d, WHITE) }
    else if (!back) { for (const k of [-4, 1]) { p.rect(hx + k, 16 + d, 4, 4, GOLD); p.rect(hx + k + 1, 17 + d, 2, 2, INK) } orb(p, hx, 21 + d, 2.6, 2, lit(fur, 1.2)); p.rect(hx - 1, 20 + d, 2, 1, pink); for (const k of [-1, 1]) p.line(hx + k * 3, 21 + d, hx + k * 7, 20 + d + (step % 2), WHITE) }
    p.rect(hx - 8, 12 + d, 16, 2, lit(dim, 0.75)); p.rect(hx - 5, 6 + d, 10, 6, slab(lit(dim, 0.95), hx - 5, 10)); p.rect(hx - 5, 10 + d, 10, 2, hex('#a03a3a'))
  } },
  /** A boulder, painted, with two goblins' feet under it. */
  looseBoulder: { w: 48, h: 44, body: 30, paint(p, view, step) {
    const { side, back } = sided(view), cx = 23, foot = 42, d = sink(step), rock = hex('#a08a7a'), green = hex('#6fa03c'), s = legs(step)
    for (const [x, k] of side ? [[cx - 8, s], [cx - 1, -s], [cx + 5, s]] : [[cx - 12, s], [cx - 5, -s], [cx + 2, s], [cx + 9, -s]]) { const u = k > 0 ? 2 : 0; p.rect(x + (side ? k * 2 : 0), foot - 8, 3, 7 - u, green); p.rect(x + (side ? k * 2 : 0) - 1, foot - 2 - u, 5, 2, lit(green, 0.75)) }
    p.poly([[cx - 18, foot - 7 + d], [cx - 20, foot - 17 + d], [cx - 13, foot - 30 + d], [cx - 1, foot - 35 + d], [cx + 11, foot - 31 + d], [cx + 18, foot - 20 + d], [cx + 18, foot - 7 + d]], (x, y) => { const f = (x - cx) / 20 + (y - 22) / 26; return f < -0.6 ? lit(rock, 1.25) : f > 0.55 ? lit(rock, 0.68) : (x * 5 + y * 11) % 17 === 0 ? lit(rock, 0.8) : rock })
    p.line(cx - 6, foot - 32 + d, cx - 9, foot - 24 + d, lit(rock, 0.6)); p.line(cx - 9, foot - 24 + d, cx - 5, foot - 19 + d, lit(rock, 0.6)); p.line(cx + 12, foot - 16 + d, cx + 15, foot - 11 + d, lit(rock, 0.6))
    orb(p, cx - 11, foot - 29 + d, 5, 2, hex('#7f9a4a')); orb(p, cx + 7, foot - 32 + d, 4, 1.6, hex('#7f9a4a'))
    // The back is only canvas on hoops.
    if (back) { for (const x of [-10, -2, 6]) p.line(cx + x, foot - 30 + d, cx + x, foot - 8 + d, WOOD, 2); p.rect(cx - 15, foot - 18 + d, 30, 2, WOOD); return }
    // A hole to see out by.
    const hx = side ? cx + 5 : cx - 7, w = side ? 11 : 15
    p.rect(hx, foot - 20 + d, w, 6, INK); for (const x of side ? [hx + 6] : [hx + 2, hx + 10]) { p.rect(x, foot - 19 + d, 3, 4, FLAME); p.set(x + 1, foot - 18 + d, INK); p.set(x + 1, foot - 17 + d, INK) }
    if (!side) { p.poly([[cx - 1, foot - 17 + d], [cx + 2, foot - 17 + d], [cx, foot - 11 + d]], green) } else p.poly([[hx + w - 1, foot - 18 + d], [hx + w + 5, foot - 15 + d], [hx + w - 1, foot - 14 + d]], green)
    p.rect(cx - 17, foot - 14 + d, 1, 1, INK)
    // A sign, for those who might wonder.
    const bx = side ? cx - 12 : cx + 6; p.rect(bx, foot - 13 + d, 11, 6, hex('#e6cf9c')); p.rect(bx + 1, foot - 11 + d, 2, 1, INK); p.rect(bx + 4, foot - 11 + d, 1, 1, INK); p.rect(bx + 6, foot - 11 + d, 3, 1, INK); p.rect(bx + 1, foot - 9 + d, 6, 1, INK)
  } },
  /** A bush. Nothing to see. Do have a berry. */
  innocentBush: { w: 50, h: 40, body: 28, paint(p, view, step) {
    const { side, back } = sided(view), cx = 24, foot = 38, d = sink(step), leaf = hex('#4c9a3f'), dim = hex('#33702f'), claw = hex('#e9dcc0'), s = legs(step)
    for (const [x, k] of side ? [[cx - 9 + s * 2, s], [cx + 5 - s * 2, -s]] : [[cx - 13, s], [cx + 7, -s]]) { const u = k > 0 ? 2 : 0; p.rect(x, foot - 7 - u, 7, 6, hex('#6d5236')); for (let i = 0; i < 3; i++) p.rect(x + i * 3 - 1, foot - 1 - u, 2, 2, claw) }
    for (const [x, y, r, f] of [[-12, -13, 9, dim], [12, -13, 9, dim], [-6, -22, 9, leaf], [8, -21, 8, leaf], [0, -14, 13, leaf]] as [number, number, number, RGB][]) p.ellipse(cx + x * (side ? 0.8 : 1), foot + y + d, r, r * 0.86, mound(f, cx + x, foot + y + d, r, r * 0.86))
    for (const [x, y] of [[-14, -15], [-9, -26], [3, -28], [13, -20], [15, -10], [-4, -7], [8, -8]] as Pt[]) { const u = cx + Math.round(x * (side ? 0.75 : 1)); p.rect(u, foot + y + d, 3, 3, hex('#d43a4c')); p.set(u, foot + y + d, hex('#ffb0b0')) }
    if (back) { p.line(cx + 3, foot - 8 + d, cx + 13, foot - 3 - (step % 2) * 2, hex('#6d5236'), 3); return }
    const hx = side ? cx + 3 : cx - 7
    p.ellipse(hx + (side ? 5 : 7), foot - 17 + d, side ? 7 : 10, 4, INK); for (const x of side ? [hx + 5] : [hx + 1, hx + 9]) { p.ellipse(x + 1, foot - 17 + d, 2.4, 2.4, hex('#e8f06a')); p.rect(x + 1, foot - 18 + d, 1, 3, INK) }
    // One claw holds out a berry on a leaf.
    const ax = side ? cx + 13 : cx + 15; p.line(ax - 4, foot - 12 + d, ax + 4, foot - 14 + d, hex('#6d5236'), 3); p.rect(ax + 4, foot - 16 + d, 5, 2, leaf); p.rect(ax + 5, foot - 19 + d - (step === 2 ? 1 : 0), 3, 3, hex('#d43a4c')); dot(p, [[ax + 3, foot - 12 + d], [ax + 6, foot - 13 + d]], claw)
  } },
  /** A sheep of the heath, with a zip. */
  wrongSheep: { w: 58, h: 42, body: 28, paint(p, view, step) {
    const { side, back } = sided(view), foot = 40, d = sink(step), wool = hex('#efe9dc'), grey = hex('#6c6a78'), dark = lit(grey, 0.66), cx = side ? 24 : 28
    const fleece = (x: number, y: number, rx: number, ry: number) => { p.ellipse(x, y, rx, ry, mound(wool, x, y, rx, ry, 7)); for (let a = 0; a < 7; a++) { const t = (a / 7) * Math.PI * 2; p.ellipse(x + Math.cos(t) * rx * 0.86, y + Math.sin(t) * ry * 0.84, 3.4, 3.2, lit(wool, Math.sin(t) > 0.3 ? 0.82 : Math.cos(t) < 0 ? 1.04 : 0.94)) } }
    feet(p, side ? [cx - 11, cx - 6, cx + 6, cx + 11] : [cx - 8, cx + 4], foot - 11, foot, step, 4, grey, dark)
    // A wolf's tail, out of the wrong end of it.
    if (side) p.poly([[cx - 14, foot - 20 + d], [cx - 23, foot - 24 + d - (step % 2) * 2], [cx - 21, foot - 14 + d], [cx - 14, foot - 14 + d]], slab(grey, cx - 23, 10)); else if (back) p.poly([[cx - 2, foot - 16 + d], [cx + 3, foot - 16 + d], [cx + 6 + (step % 2) * 2, foot - 4 + d], [cx + 1, foot - 5 + d]], grey)
    fleece(cx, foot - 18 + d, side ? 16 : 13, 9.5)
    if (side) { p.line(cx - 9, foot - 26 + d, cx + 5, foot - 27 + d, STEEL); p.rect(cx + 5, foot - 28 + d, 2, 4, GOLD) }
    if (back) { p.line(cx, foot - 26 + d, cx, foot - 17 + d, STEEL); p.rect(cx - 1, foot - 17 + d, 2, 3, GOLD); return }
    // Under a hood of fleece with sheep's ears, a wolf smiles.
    const hx = side ? cx + 18 : cx, hy = foot - 24 + d
    if (!side) for (const k of [-1, 1]) p.poly([[hx + k * 7, hy - 3], [hx + k * 13, hy], [hx + k * 8, hy + 3]], hex('#e0c8b8')); else p.poly([[hx - 4, hy - 4], [hx - 9, hy + 2], [hx - 3, hy + 2]], hex('#e0c8b8'))
    p.ellipse(hx, hy - 3, 8, 6, mound(wool, hx, hy - 3, 8, 6, 7)); orb(p, hx + (side ? 1 : 0), hy + 1, 6, 5.6, grey)
    if (side) { p.poly([[hx + 4, hy - 1], [hx + 13, hy + 2], [hx + 12, hy + 5], [hx + 3, hy + 6]], grey); p.rect(hx + 12, hy + 1, 2, 2, INK); p.rect(hx + 5, hy + 5, 7, 1, INK); dot(p, [[hx + 6, hy + 6], [hx + 9, hy + 6], [hx + 11, hy + 6]], WHITE); p.rect(hx + 3, hy - 1, 2, 2, FLAME) }
    else { p.rect(hx - 4, hy - 1, 3, 2, FLAME); p.rect(hx + 2, hy - 1, 3, 2, FLAME); p.set(hx - 3, hy, INK); p.set(hx + 3, hy, INK); orb(p, hx, hy + 5, 4.6, 3.4, lit(grey, 1.25)); p.rect(hx - 1, hy + 3, 3, 2, INK); p.rect(hx - 4, hy + 7, 9, 1, INK); dot(p, [[hx - 3, hy + 8], [hx, hy + 8], [hx + 3, hy + 8]], WHITE) }
  } },
  /** A well, in the middle of the salt. How convenient. */
  convenientWell: { w: 48, h: 58, body: 32, paint(p, view, step) {
    const { side, back } = sided(view), cx = 23, foot = 56, d = step % 2, stone = hex('#b6aa9c'), dark = lit(stone, 0.66), half = side ? 13 : 16, lid = step === 1 ? 2 : 0
    for (const x of side ? [cx - 8, cx + 4] : [cx - 12, cx - 3, cx + 7]) p.rect(x + (x > cx ? d : -d), foot - 4, 6, 5, dark)
    p.rect(cx - half + 1, 20 - lid, 3, 22, slab(WOOD, cx - half, 3)); p.rect(cx + half - 4, 20 - lid, 3, 22, slab(WOOD, cx + half - 4, 3))
    p.poly([[cx - half - 4, 21 - lid], [cx - 4, 7 - lid], [cx + 4, 7 - lid], [cx + half + 4, 21 - lid]], (x, y) => { const row = Math.floor((y + lid) / 4); return (x + row * 3) % 7 === 0 || (y + lid) % 4 === 0 ? hex('#8a3f2c') : x < cx - 4 ? hex('#c8694a') : hex('#b0563c') })
    p.rect(cx - half + 2, 25 - lid, half * 2 - 4, 2, WOOD); p.rect(cx - 3, 24 - lid, 6, 4, hex('#d8c08a'))
    p.rect(cx - half, foot - 17, half * 2, 14, (x, y) => { const row = Math.floor((y - foot + 17) / 5); return (y - foot + 17) % 5 === 4 || (x + row * 4) % 8 === 0 ? dark : x < cx - 5 ? lit(stone, 1.16) : x > cx + 6 ? lit(stone, 0.82) : stone })
    if (back) { p.rect(cx - half - 1, foot - 19, half * 2 + 2, 3, lit(stone, 1.2)); p.rect(cx, 28 - lid, 1, 9, hex('#d8c08a')); return }
    // The rim is a lip, and there are teeth to it; the bucket hangs in its throat.
    p.rect(cx - half + 1, foot - 26, half * 2 - 2, 9, INK); p.rect(cx - half - 1, foot - 19, half * 2 + 2, 3, lit(stone, 1.2))
    for (let x = cx - half + 2; x < cx + half - 2; x += 5) p.poly([[x, foot - 19], [x + 3, foot - 19], [x + 1, foot - 24]], WHITE)
    for (const x of side ? [cx + 3] : [cx - 10, cx + 6]) { p.ellipse(x + 2, foot - 27 - d, 3.4, 3.4, hex('#e9f2a0')); p.rect(x + 2, foot - 28 - d, 2, 3, INK) }
    p.rect(cx, 28 - lid, 1, 5, hex('#d8c08a')); p.rect(cx - 3, 33 - lid, 7, 6, slab(hex('#5fa8c8'), cx - 3, 7)); p.rect(cx - 3, 33 - lid, 7, 1, IRON)
    // A tongue, for whoever is thirsty.
    p.rect(cx - (side ? -4 : 3), foot - 18, 6, 9 + d * 2, slab(hex('#d8607a'), cx - 3, 6))
  } },
  /** A crate nobody has signed for. It has a boxing glove. */
  unattendedCrate: { w: 58, h: 42, body: 26, paint(p, view, step) {
    const { side, back } = sided(view), cx = 21, foot = 40, d = sink(step), wood = hex('#b98a52'), dark = lit(wood, 0.62), brass = hex('#c9954a'), half = side ? 12 : 14
    feet(p, side ? [cx - 8, cx + 5] : [cx - 11, cx + 8], foot - 7, foot, step, 3, brass, IRON)
    p.rect(cx - half, 12 + d, half * 2, foot - 18, (x, y) => ((y - d) % 6 === 0 ? dark : x < cx - 5 ? lit(wood, 1.14) : x > cx + 7 ? lit(wood, 0.82) : wood))
    for (const x of [cx - half, cx + half - 3]) p.rect(x, 12 + d, 3, foot - 18, slab(lit(wood, 1.1), x, 3)); p.rect(cx - half, 12 + d, half * 2, 2, lit(wood, 1.2)); p.rect(cx - half, foot - 8 + d, half * 2, 2, dark)
    // The lid stands open by a hand.
    const up = step === 2 ? 5 : 3
    if (!back) p.rect(cx - half + 1, 12 + d - up, half * 2 - 2, up, INK)
    p.rect(cx - half - 1, 9 + d - up, half * 2 + 2, 3, lit(wood, 1.25))
    if (back) { p.rect(cx - 6, 18 + d, 13, 9, hex('#efe4c8')); p.rect(cx - 4, 20 + d, 8, 1, INK); p.rect(cx - 4, 23 + d, 5, 1, INK); return }
    for (const x of side ? [cx + 5] : [cx - 7, cx + 4]) p.rect(x, 12 + d - up, 3, 2, FLAME)
    // THIS WAY UP: it is not.
    const ax = side ? cx - 3 : cx - 6; p.rect(ax, 19 + d, 2, 7, hex('#c03a34')); p.poly([[ax - 2, 26 + d], [ax + 4, 26 + d], [ax + 1, 30 + d]], hex('#c03a34')); if (!side) { p.rect(ax + 9, 19 + d, 2, 7, hex('#c03a34')); p.poly([[ax + 7, 26 + d], [ax + 13, 26 + d], [ax + 10, 30 + d]], hex('#c03a34')) }
    // The spring, and what is on the end of it.
    const long = step === 1 ? 13 : step === 3 ? 10 : 11, sx = cx + half, sy = 21 + d
    for (let i = 0; i < long; i += 2) p.rect(sx + i, sy + (i % 4 ? 1 : -2), 2, 4, i % 4 ? IRON : STEEL)
    orb(p, sx + long + 4, sy, 5.4, 5.4, hex('#d8363e')); p.rect(sx + long - 1, sy - 3, 2, 7, WHITE); orb(p, sx + long + 3, sy - 4, 2.4, 2, hex('#e85a60'))
  } },
  /** It will tell you the way to wherever it is standing. */
  helpfulSignpost: { w: 52, h: 56, body: 34, paint(p, view, step) {
    const { side, back } = sided(view), cx = 25, foot = 54, d = sink(step), post = hex('#a7aebb'), pale = hex('#dfe3ec'), dark = lit(post, 0.62), tilt = step === 1 ? 1 : step === 3 ? -1 : 0
    // It walks on its roots.
    for (const [x, k] of [[-7, 1], [0, -1], [6, 1]] as Pt[]) p.line(cx + x * 0.3, foot - 9, cx + x + legs(step) * k, foot - 1, dark, 3)
    p.rect(cx - 3, 8 + d, 6, foot - 16, slab(post, cx - 3, 6)); p.rect(cx - 4, 6 + d, 8, 3, pale)
    // Four boards, and every one of them comes round to point at itself.
    const board = (y: number, dir: number, len: number, lift: number) => {
      const x0 = cx + dir * len, tip = cx + dir * 5
      p.poly([[x0, y + lift], [tip, y], [cx + dir * 1, y + 4], [tip, y + 8], [x0, y + 8 + lift]], slab(pale, Math.min(x0, cx), len)); if (!back) for (let i = 0; i < 3; i++) p.rect(Math.min(x0, tip) + 3 + i * 4, y + 3 + Math.round(lift / 2), 3 - (i % 2), 1, INK)
    }
    if (side) { p.rect(cx - 1, 11 + d, 4, 7, pale); p.rect(cx - 1, 31 + d, 4, 7, pale) } else { board(11 + d, 1, 21, tilt); board(20 + d, -1, 22, -tilt); board(32 + d, 1, 17, -tilt); board(35 + d, -1, 14, tilt) }
    if (back) return
    // An eye in the knot where they meet, and a hand to hold you by.
    const ex = side ? cx + 1 : cx; orb(p, ex, 24 + d, 5, 5, dark); orb(p, ex, 24 + d, 3.6, 3.6, WHITE); p.rect(ex + tilt, 23 + d, 2, 3, INK); p.rect(ex - 4, 20 + d, 8, 1, dark)
    p.rect(ex - 2, 30 + d, 5, 1, INK)
  } },
} satisfies Record<string, Beast>

/** A satchel with a letter sticking out of it, wherever it hangs. */
const satchel = (p: Pixels, x: number, y: number, f: RGB, w = 8) => { p.rect(x + 1, y - 2, w - 4, 3, WHITE); p.rect(x, y, w, 6, slab(f, x, w)); p.rect(x, y, w, 2, lit(f, 0.75)); p.rect(x + Math.floor(w / 2) - 1, y + 2, 2, 1, GOLD) }

export const COURIERS = {
  /** A mouse under a parcel twice its size. */
  scurryingCourier: { w: 36, h: 38, body: 27, paint(p, view, step) {
    const { side, back } = sided(view), foot = 36, d = sink(step), fur = hex('#a5866a'), pink = hex('#eaa9a4'), box = hex('#cfa468'), cx = side ? 17 : 17
    feet(p, side ? [cx - 6, cx + 3] : [cx - 6, cx + 3], foot - 5, foot, step, 3, pink, lit(pink, 0.8))
    p.line(cx - (side ? 8 : 6), foot - 6 + d, cx - 14, foot - 10 - (step % 2) * 3, pink, 1)
    const parcel = (x: number, y: number, w: number) => { p.rect(x, y, w, 14, slab(box, x, w)); p.rect(x + Math.floor(w / 2) - 1, y, 2, 14, hex('#c8423c')); p.rect(x, y + 5, w, 2, hex('#c8423c')); p.rect(x + 1, y + 9, 4, 3, WHITE); p.rect(x + 2, y + 10, 1, 1, hex('#3f6fb5')) }
    if (side) {
      orb(p, cx, foot - 9 + d, 9, 6.5, fur); parcel(cx - 10, foot - 29 + d, 15); p.line(cx - 1, foot - 15 + d, cx + 3, foot - 7 + d, lit(fur, 0.6))
      orb(p, cx + 9, foot - 14 + d, 6, 5, fur); p.poly([[cx + 13, foot - 16 + d], [cx + 18, foot - 12 + d], [cx + 13, foot - 10 + d]], fur); p.rect(cx + 17, foot - 13 + d, 2, 2, pink); orb(p, cx + 6, foot - 19 + d, 3.4, 3.4, fur); orb(p, cx + 6, foot - 19 + d, 2, 2, pink); p.rect(cx + 11, foot - 16 + d, 2, 2, INK)
      return
    }
    orb(p, cx, foot - 9 + d, 8, 6.5, fur)
    if (!back) { parcel(cx - 8, foot - 33 + d, 17); orb(p, cx, foot - 14 + d, 7, 5.6, fur) } else { orb(p, cx, foot - 15 + d, 6, 5, fur); parcel(cx - 8, foot - 29 + d, 17) }
    for (const k of [-1, 1]) { orb(p, cx + k * 7, foot - 19 + d, 3.6, 3.6, fur); if (!back) orb(p, cx + k * 7, foot - 19 + d, 2.2, 2.2, pink) }
    if (back) return
    p.rect(cx - 4, foot - 16 + d, 2, 3, INK); p.rect(cx + 3, foot - 16 + d, 2, 3, INK); p.set(cx - 4, foot - 16 + d, WHITE); p.set(cx + 3, foot - 16 + d, WHITE); orb(p, cx, foot - 11 + d, 2.6, 2, lit(fur, 1.3)); p.rect(cx - 1, foot - 12 + d, 2, 1, pink)
    for (const k of [-1, 1]) p.line(cx + k * 3, foot - 11 + d, cx + k * 7, foot - 12 + d, WHITE)
  } },
  /** A hare in a cap, late for something. */
  nimbleCourier: { w: 38, h: 50, body: 34, paint(p, view, step) {
    const { side, back } = sided(view), foot = 48, d = sink(step), fur = hex('#c3a98a'), pale = hex('#f0e6d4'), cap = hex('#3a6cb0'), s = legs(step), cx = 18
    if (side) { p.line(cx - 4, foot - 12 + d, cx - 7 - s * 4, foot - 5, fur, 4); p.rect(cx - 9 - s * 4, foot - 4 - (s > 0 ? 2 : 0), 8, 3, lit(fur, 0.86)); p.line(cx, foot - 12 + d, cx + 2 + s * 4, foot - 5, lit(fur, 0.8), 4); p.rect(cx + 1 + s * 4, foot - 4 - (s < 0 ? 2 : 0), 8, 3, lit(fur, 0.7)) }
    else for (const [x, k] of [[cx - 7, s], [cx + 2, -s]]) { p.rect(x, foot - 11, 5, 9 - (k > 0 ? 2 : 0), fur); p.rect(x - 1, foot - 3 - (k > 0 ? 2 : 0), 7, 3, lit(fur, 0.84)) }
    if (side || back) orb(p, side ? cx - 8 : cx, foot - 14 + d, 3, 3, WHITE)
    orb(p, cx, foot - 17 + d, side ? 6.5 : 7.5, 8.5, fur); if (!back) orb(p, cx + (side ? 3 : 0), foot - 16 + d, side ? 3.4 : 4.4, 6, pale); if (back) orb(p, cx, foot - 13 + d, 3, 3, WHITE)
    p.line(cx - 6, foot - 24 + d, cx + 6, foot - 13 + d, hex('#7a4c2c'), 2); satchel(p, side ? cx - 3 : back ? cx - 11 : cx + 4, foot - 15 + d, hex('#8a5a34'))
    const hx = cx + (side ? 3 : 0), hy = foot - 28 + d
    // Ears: one up, one that never would.
    for (const k of side ? [-1, 1] : [-1, 1]) { const x = hx + k * 3 - (side ? 3 : 0), lean = side ? -3 - s * 2 : k * 2; p.line(x, hy - 5, x + lean, hy - 17, k > 0 ? lit(fur, 0.86) : fur, 4); if (!back) p.line(x + 1, hy - 7, x + lean + 1, hy - 15, hex('#e8b0a4'), 1) }
    orb(p, hx, hy, 6.4, 5.6, fur)
    if (side) { orb(p, hx + 5, hy + 2, 3, 2.6, pale); p.rect(hx + 7, hy + 1, 2, 2, hex('#d8808a')); p.rect(hx + 2, hy - 2, 2, 3, INK) } else if (!back) { p.rect(hx - 4, hy - 2, 2, 3, INK); p.rect(hx + 3, hy - 2, 2, 3, INK); orb(p, hx, hy + 2, 3.4, 2.4, pale); p.rect(hx - 1, hy + 1, 2, 1, hex('#d8808a')); p.rect(hx - 1, hy + 4, 1, 2, WHITE); p.rect(hx + 1, hy + 4, 1, 2, WHITE) }
    p.rect(hx - 5, hy - 7, 10, 3, slab(cap, hx - 5, 10)); p.rect(hx - 5, hy - 4, back ? 10 : side ? 14 : 11, 1, lit(cap, 0.55)); p.rect(hx - 1 + (side ? 3 : 0), hy - 7, 2, 2, GOLD)
  } },
  /** A snail with a golden shell. Nobody can account for how fast it is. */
  gildedCourier: { w: 48, h: 40, body: 28, paint(p, view, step) {
    const { side, back } = sided(view), foot = 38, d = sink(step), skin = hex('#c9b08a'), dim = lit(skin, 0.74), gold = hex('#efc04a'), s = step === 1 ? 2 : 0
    const shell = (x: number, y: number, r: number) => { orb(p, x, y, r, r, gold); for (let i = 0; i < 40; i++) { const t = i / 4.4, q = r * (0.12 + i / 46); p.set(Math.round(x + Math.cos(t) * q), Math.round(y + Math.sin(t) * q), lit(gold, 0.55)) } p.rect(x - r * 0.55, y - r * 0.6, 3, 2, hex('#fff6cc')) }
    if (side) {
      p.poly([[3 - s, foot], [10, foot - 7], [34, foot - 7], [40 + s, foot - 3], [40 + s, foot]], slab(skin, 4, 38)); p.rect(4 - s, foot, 37 + s * 2, 1, dim)
      p.poly([[31, foot - 5], [33, foot - 17 + d], [40, foot - 18 + d], [41, foot - 2]], slab(skin, 31, 10)); shell(18, foot - 16 + d, 12)
      p.line(35, foot - 17 + d, 34 - s, foot - 25 + d, skin, 2); p.line(39, foot - 17 + d, 41 - s, foot - 26 + d, skin, 2); for (const x of [34 - s, 41 - s]) { orb(p, x + 1, foot - 26 + d, 2.4, 2.4, WHITE); p.rect(x + 1, foot - 27 + d, 2, 2, INK) }
      p.rect(38, foot - 11 + d, 4, 1, INK); satchel(p, 24, foot - 10 + d, hex('#a03a4a'), 9); return
    }
    const cx = 23
    p.poly([[cx - 9 - s, foot], [cx - 6, foot - 8], [cx + 6, foot - 8], [cx + 9 + s, foot]], slab(skin, cx - 9, 18))
    if (back) { p.poly([[cx - 4, foot - 25 + d], [cx + 4, foot - 25 + d], [cx + 4, foot - 14], [cx - 4, foot - 14]], dim) } else shell(cx, foot - 17 + d, 12)
    for (const k of [-1, 1]) { const x = cx + k * 5, y = foot - (back ? 32 : 24) + d; p.line(cx + k * 2, y + 9, x + (step % 2) * k, y, back ? dim : skin, 2); if (!back) { orb(p, x + 1 + (step % 2) * k, y - 1, 3, 3, WHITE); p.rect(x + 1 + (step % 2) * k, y - 1, 2, 2, INK) } else orb(p, x + 1, y - 1, 2.4, 2.4, dim) }
    if (back) { shell(cx, foot - 15 + d, 12); satchel(p, cx - 4, foot - 7, hex('#a03a4a'), 9) } else { orb(p, cx, foot - 11 + d, 5.4, 6, skin); p.rect(cx - 2, foot - 9 + d, 5, 1, INK); satchel(p, cx + 7, foot - 9 + d, hex('#a03a4a'), 9) }
  }, spark(p, view, step) { const [x, y] = [[10, 12], [28, 9], [16, 5], [32, 17]][step]; p.rect(x - 1, y, 3, 1, WHITE); p.rect(x, y - 1, 1, 3, WHITE); void view } },
  /** A pair of winged boots with a letter, and nobody in them. */
  fabledCourier: { w: 44, h: 42, body: 28, paint(p, view, step) {
    const { side, back } = sided(view), foot = 40, s = legs(step), boot = hex('#7a3fa0'), trim = GOLD, wing = hex('#f6f2ff'), edge = hex('#c9b6ee')
    const one = (x: number, lift: number, f: RGB) => {
      const y = foot - lift
      if (side) { p.rect(x, y - 15, 8, 13, slab(f, x, 8)); p.poly([[x, y - 6], [x + 13, y - 5], [x + 14, y - 1], [x, y - 1]], slab(f, x, 14)) } else { p.rect(x, y - 15, 9, 14, slab(f, x, 9)); if (!back) p.rect(x - 1, y - 6, 11, 5, slab(lit(f, 1.1), x - 1, 11)) }
      p.rect(x - 1, y - 17, side ? 10 : 11, 3, trim); p.rect(x - (side ? 0 : 1), y - 1, side ? 14 : 11, 1, lit(f, 0.45)); p.rect(x + 3, y - 10, 3, 2, trim)
      p.rect(x + 1, y - 18, side ? 6 : 7, 1, INK)
    }
    const flap = [0, 5, 2, -3][step]
    if (side) {
      one(12 - s * 3, s > 0 ? 3 : 0, lit(boot, 0.76)); one(15 + s * 3, s < 0 ? 3 : 0, boot)
      const x = 17 + s * 3, y = foot - 13 - (s < 0 ? 3 : 0); feathers(p, x, y, -1, 15, 9 + flap, wing, edge)
    } else {
      const l = s > 0 ? 3 : 0, r = s < 0 ? 3 : 0
      feathers(p, 14, foot - 12 - l, -1, 13, 9 + flap, wing, edge); feathers(p, 30, foot - 12 - r, 1, 13, 9 + flap, wing, edge)
      one(11, l, boot); one(23, r, lit(boot, 0.88))
    }
    // The letter flies along between them, sealed.
    const y = 9 + (step % 2 ? 1 : 0), x = side ? 14 : 15
    p.rect(x, y, 14, 9, back ? hex('#ece4d0') : WHITE); if (!back) { p.line(x, y, x + 7, y + 5, hex('#b9ad98')); p.line(x + 13, y, x + 7, y + 5, hex('#b9ad98')); p.rect(x + 5, y + 4, 4, 3, hex('#d0313c')) }
  }, spark(p, view, step) { const at: Pt[] = [[8, 8], [34, 13], [12, 20], [33, 5]]; const [x, y] = at[step]; p.set(x, y, FLAME); p.set(at[(step + 2) % 4][0], at[(step + 2) % 4][1], hex('#e8c8ff')); void view } },
} satisfies Record<string, Beast>
