import { hex, type Fill, lit, Pixels, type RGB } from '../pixels.ts'

// What the painters of creatures share: shading, and the parts that many are made of.

export type BeastView = 'front' | 'side' | 'back'
export interface Beast {
  w: number
  h: number
  /** How many pixels of it stand as tall as a person does, for one of size 1: the fewer, the larger it is drawn. */
  body: number
  /** Off the ground, and beating its wings even where it stays. */
  flies?: boolean
  /** How much it shines by itself. */
  glow?: number
  paint(p: Pixels, view: BeastView, step: number): void
  /** Light and sparks, which go on last and have no outline. */
  spark?(p: Pixels, view: BeastView, step: number): void
}

export const INK = hex('#20182a'), WHITE = hex('#ffffff'), STEEL = hex('#dfe6f0'), IRON = hex('#8d94a3'), WOOD = hex('#8a5f38'), GOLD = hex('#e5b83f'), EMBER = hex('#ff8a2c'), FLAME = hex('#ffd84a')
/** Which leg is forward, and how far the body has sunk: what the four steps come to. */
export const legs = (step: number) => (step === 1 ? 1 : step === 3 ? -1 : 0)
export const sink = (step: number) => (step % 2 ? 1 : 0)

/** Three tones on something round, lit from above and the left. */
export const ball = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => {
  const hi = lit(f, 1.22), lo = lit(f, 0.7)
  return (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8; return t < -0.42 ? hi : t > 0.42 ? lo : f }
}
export const orb = (p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB) => p.ellipse(cx, cy, rx, ry, ball(f, cx, cy, rx, ry))
/** Flat color, darker to the right. */
export const slab = (f: RGB, x: number, w: number): Fill => { const hi = lit(f, 1.12), lo = lit(f, 0.76); return u => (u < x + w * 0.25 ? hi : u >= x + w * 0.68 ? lo : f) }

export interface Man {
  cx: number; foot: number; view: BeastView; step: number
  skin: RGB; body: RGB; legs: RGB; trim: RGB
  bw?: number; torso?: number; leg?: number
  /** A skirt down to the ground, in place of legs. */
  robe?: RGB
  sleeve?: RGB
  eye?: RGB | null
  /** Arms the caller draws. */
  bare?: 'both' | 'near' | 'far'
  noLegs?: boolean
}
/** A person as the rest of the world's are built: a head eight across on a small body. Says where the parts are, for what goes on top. */
export function man(p: Pixels, o: Man) {
  const { cx, foot, view, step, skin, body } = o, s = legs(step), side = view === 'side', back = view === 'back'
  const bw = side ? Math.max(6, (o.bw ?? 8) - 2) : o.bw ?? 8, torso = o.torso ?? 7, leg = o.leg ?? 6, hip = foot - leg, top = hip - torso + sink(step)
  const l = Math.round(cx - bw / 2), hx = cx - 4 + (side ? 1 : 0), hy = top - 7, sleeve = o.sleeve ?? body
  if (o.noLegs) { /* something else carries it */ } else if (o.robe) {
    const spread = Math.round(bw / 2) + 1
    p.poly([[cx - bw / 2, hip - 1], [cx + bw / 2, hip - 1], [cx + spread, foot + 1], [cx - spread, foot + 1]], slab(o.robe, cx - spread, spread * 2))
    p.rect(cx - spread + 1, foot, spread * 2 - 2, 1, lit(o.robe, 0.6))
    p.rect(cx - 2 + s * 2, hip + 1, 1, leg, lit(o.robe, 0.8))
  } else if (side) {
    p.rect(cx - 2 - s * 2, hip, 3, leg - (s > 0 ? 1 : 0), lit(o.legs, 0.7))
    p.rect(cx - 1 + s * 2, hip, 3, leg - (s < 0 ? 1 : 0), o.legs)
  } else {
    const wide = Math.max(3, Math.round(bw / 2) - 1)
    p.rect(cx - wide, hip, wide, leg - (s > 0 ? 2 : 0), o.legs)
    p.rect(cx, hip, wide, leg - (s < 0 ? 2 : 0), lit(o.legs, 0.78))
  }
  p.rect(l, top, bw, torso, slab(body, l, bw))
  p.rect(l, hip - 2 + sink(step), bw, 1, o.trim)
  const arm = (x: number, y: number, f: number) => { p.rect(x, y, 2, torso - 2, lit(sleeve, f)); p.rect(x, y + torso - 2, 2, 2, lit(skin, f)) }
  const right: [number, number] = side ? [cx - 1 + s * 2, top + 1] : [l + bw - 1, top + 1 - s], left: [number, number] = [l - 1, top + 1 + s]
  if (side) { if (!o.bare) arm(right[0], right[1], 1.1) }
  else { if (!o.bare || o.bare === 'far') arm(back ? left[0] : right[0], back ? left[1] : right[1], back ? 1.05 : 0.8); if (!o.bare || o.bare === 'near') arm(back ? right[0] : left[0], back ? right[1] : left[1], back ? 0.8 : 1.05) }
  p.rect(hx + 1, hy, 6, 8, skin); p.rect(hx, hy + 1, 8, 6, skin); p.rect(hx + 6, hy + 1, 2, 6, lit(skin, 0.8))
  if (!back && o.eye !== null) { const eye = o.eye ?? INK; if (side) p.rect(hx + 6, hy + 4, 1, 2, eye); else { p.rect(hx + 2, hy + 4, 1, 2, eye); p.rect(hx + 5, hy + 4, 1, 2, eye) } }
  return { hx, hy, top, hip, l, r: l + bw, side, back, s, hand: [right[0], right[1] + torso - 2] as [number, number], off: [left[0], left[1] + torso - 2] as [number, number] }
}

/** Hair over the crown and down the back of the head. */
export function hair(p: Pixels, m: { hx: number; hy: number; side: boolean; back: boolean }, f: RGB, long = 0) {
  const { hx, hy, side, back } = m, dim = lit(f, 0.76)
  p.rect(hx + 1, hy - 1, 6, 1, lit(f, 1.2)); p.rect(hx, hy, 8, 2, f); p.rect(hx + 6, hy, 2, 2, dim)
  if (back) { p.rect(hx, hy, 8, 6 + long, f); p.rect(hx + 6, hy, 2, 6 + long, dim) }
  else if (side) { p.rect(hx - 1, hy + 1, 4, 5 + long, f); p.rect(hx - 1, hy + 4 + long, 2, 3, dim) }
  else { p.rect(hx - 1, hy + 1, 2, 4 + long, f); p.rect(hx + 7, hy + 1, 2, 4 + long, dim) }
}

/** A feathered wing from the shoulder, out one way and up: long quills below a paler edge. */
export function feathers(p: Pixels, x: number, y: number, dir: number, len: number, lift: number, f: RGB, edge: RGB) {
  const n = 8, dark = lit(f, 0.66)
  for (let i = n; i >= 0; i--) {
    const t = i / n, u = x + dir * len * t * 0.9, v = y - (Math.sin(t * 1.9) * len * 0.42 + lift * t), long = len * (0.34 + 0.3 * Math.sin(t * 2.6))
    p.line(u, v, u + dir * long * 0.42 * t, v + long, i % 2 ? f : dark, 2)
  }
  for (let i = 0; i <= n * 2; i++) { const t = i / (n * 2), u = x + dir * len * t * 0.9, v = y - (Math.sin(t * 1.9) * len * 0.42 + lift * t); p.rect(u, v, 2, 2, edge); p.set(u, v + 2, lit(edge, 0.8)) }
}

/** A wing of skin between ribs, from the shoulder out one way. */
export function membrane(p: Pixels, x: number, y: number, dir: number, len: number, lift: number, skin: RGB, rib: RGB) {
  const wrist: [number, number] = [x + dir * len * 0.45, y - len * 0.62 - lift], ends: [number, number][] = [[x + dir * len, y - len * 0.3 - lift], [x + dir * len * 0.92, y + len * 0.12 - lift * 0.5], [x + dir * len * 0.62, y + len * 0.36], [x + dir * len * 0.26, y + len * 0.42]]
  const rim: [number, number][] = [[x, y], wrist]
  ends.forEach((e, i) => { rim.push(e); const n = ends[i + 1]; if (n) rim.push([(e[0] + n[0]) / 2 * 0.86 + wrist[0] * 0.14, (e[1] + n[1]) / 2 * 0.86 + wrist[1] * 0.14]) })
  const dark = lit(skin, 0.74)
  p.poly(rim, (a, b) => ((a * dir * 0.7 + b) % 9 < 3 ? dark : skin))
  p.line(x, y, wrist[0], wrist[1], rib, 2)
  for (const e of ends) p.line(wrist[0], wrist[1], e[0], e[1], rib)
  p.rect(wrist[0] - 0.5, wrist[1] - 2, 1, 2, lit(rib, 1.3))
}

/** Tongues of fire along a line, licking up and one way. */
export function fire(p: Pixels, pts: [number, number][], tall: number, lean: number, step: number) {
  pts.forEach(([x, y], i) => {
    const t = tall * (0.65 + 0.35 * Math.sin(i * 2.4 + step * 1.6))
    p.line(x, y, x + lean * t, y - t, hex('#e2501e'), 3); p.line(x + 1, y, x + 1 + lean * t * 0.7, y - t * 0.7, EMBER, 2); p.line(x + 1, y, x + 1 + lean * t * 0.4, y - t * 0.4, FLAME, 1)
  })
}

export interface Horse { cx: number; foot: number; coat: RGB; mane: RGB; tail?: RGB; hoof?: RGB; cloth?: RGB; hem?: RGB; eye?: RGB; muzzle?: RGB }
/** A horse in stride. Says where the head and the back are. */
export function horse(p: Pixels, view: BeastView, step: number, o: Horse) {
  const { cx, foot, coat } = o, s = legs(step), dip = sink(step), dim = lit(coat, 0.72), hoof = o.hoof ?? lit(coat, 0.35), tail = o.tail ?? o.mane, eye = o.eye ?? INK
  if (view === 'side') {
    const y = foot - 13 + dip
    p.line(cx - 10, y - 3, cx - 14 - dip, y + 5, tail, 3); p.line(cx - 14 - dip, y + 4, cx - 15, y + 9, lit(tail, 0.75), 2)
    for (const [x, d, c] of [[cx - 7, -s, dim], [cx + 6, s, dim], [cx - 9, s, coat], [cx + 4, -s, coat]] as [number, number, RGB][]) { p.line(x, y + 2, x + d * 2, foot - 5, c, 3); p.line(x + d * 2, foot - 5, x + d * 4, foot - 1 - (d > 0 ? 1 : 0), c, 2); p.rect(x + d * 4, foot - 1 - (d > 0 ? 1 : 0), 3, 2, hoof) }
    orb(p, cx - 1, y, 10.5, 5.2, coat)
    p.poly([[cx + 3, y - 1], [cx + 9, y + 1], [cx + 14, y - 9], [cx + 9, y - 12]], coat); p.poly([[cx + 7, y + 1], [cx + 9, y + 1], [cx + 14, y - 9], [cx + 12, y - 9]], dim)
    p.poly([[cx + 8, y - 12], [cx + 13, y - 13], [cx + 19, y - 7], [cx + 18, y - 5], [cx + 11, y - 7]], coat); p.rect(cx + 16, y - 8, 3, 3, o.muzzle ?? dim)
    p.rect(cx + 9, y - 15, 2, 3, coat); p.set(cx + 13, y - 10, eye); p.set(cx + 13, y - 11, eye)
    if (o.cloth) {
      p.poly([[cx - 10, y - 4], [cx + 8, y - 4], [cx + 9, foot - 5], [cx - 11, foot - 5]], slab(o.cloth, cx - 11, 26)); p.poly([[cx + 5, y - 3], [cx + 8, y - 13], [cx + 13, y - 12], [cx + 14, y - 8], [cx + 10, y + 3]], o.cloth)
      p.rect(cx - 11, foot - 6, 20, 1, o.hem!); p.line(cx + 6, y - 3, cx + 12, y - 1, o.hem!, 1)
    } else for (let i = 0; i < 6; i++) p.line(cx + 9 - i * 1.3, y - 13 + i * 2.1, cx + 5 - i * 1.3 - (i + step) % 2, y - 11 + i * 2.3, i % 2 ? o.mane : lit(o.mane, 1.25), 2)
    return { hx: cx + 13, hy: y - 13, saddle: [cx - 2, y - 4] as [number, number], y }
  }
  const back = view === 'back', y = foot - 13 + dip, body = o.cloth ?? coat
  for (const [x, d] of [[cx - 5, s], [cx + 2, -s]]) { p.rect(x, y + 2, 3, 11 - (d > 0 ? 2 : 0), d > 0 ? dim : coat); p.rect(x, foot - 1 - (d > 0 ? 2 : 0), 3, 2, hoof) }
  orb(p, cx, y, 6.5, 6.5, body)
  if (o.cloth) { p.poly([[cx - 6, y], [cx + 6, y], [cx + 7, foot - 5], [cx - 7, foot - 5]], slab(o.cloth, cx - 7, 14)); p.rect(cx - 7, foot - 6, 14, 1, o.hem!) }
  if (back) {
    orb(p, cx, y - 9, 3, 5, o.cloth ?? coat); p.rect(cx - 3, y - 15, 2, 3, coat); p.rect(cx + 1, y - 15, 2, 3, coat); p.rect(cx - 1, y - 13, 2, 8, o.cloth ? o.hem! : o.mane)
    p.line(cx - 1, y - 2, cx - 1 + s, y + 9, tail, 3); p.rect(cx + 1, y, 1, 8, lit(tail, 0.7))
  } else {
    p.rect(cx - 3, y - 9, 6, 8, body); p.rect(cx - 3, y - 14, 6, 8, o.cloth ?? coat); p.rect(cx - 2, y - 7, 5, 5, coat); p.rect(cx + 1, y - 12, 2, 9, lit(o.cloth ?? coat, 0.78)); p.rect(cx - 2, y - 4, 5, 2, o.muzzle ?? dim)
    p.rect(cx - 4, y - 17, 2, 4, coat); p.rect(cx + 2, y - 17, 2, 4, dim); p.set(cx - 3, y - 10, eye); p.set(cx + 2, y - 10, eye); p.set(cx - 3, y - 9, eye); p.set(cx + 2, y - 9, eye)
    if (!o.cloth) { p.rect(cx - 1, y - 16, 2, 6, o.mane); p.rect(cx - 5, y - 13, 2, 8, o.mane) }
  }
  return { hx: cx, hy: y - 14, saddle: [cx, y - 6] as [number, number], y }
}

export interface Paws { cx: number; foot: number; coat: RGB; long: number; deep: number; leg: number; thick: number; claw?: RGB; under?: RGB }
/** The body of something on four thick legs. Says where the head goes. */
export function paws(p: Pixels, view: BeastView, step: number, o: Paws) {
  const { cx, foot, coat, long, deep, leg, thick } = o, s = legs(step), dim = lit(coat, 0.7), y = foot - leg - deep * 0.55 + sink(step), claw = o.claw ?? lit(coat, 0.5)
  if (view === 'side') {
    for (const [x, d, c] of [[cx - long * 0.55, -s, dim], [cx + long * 0.62, s, dim], [cx - long * 0.8, s, coat], [cx + long * 0.36, -s, coat]] as [number, number, RGB][]) { p.line(x, y, x + d * 2.5, foot - 1 - (d > 0 ? 1 : 0), c, thick); p.rect(x + d * 2.5, foot - (d > 0 ? 1 : 0), thick + 1, 1, claw) }
    orb(p, cx, y, long, deep, coat)
    if (o.under) p.ellipse(cx, y + deep * 0.62, long * 0.62, deep * 0.3, o.under)
    return { x: cx + long * 0.92, y: y - deep * 0.55 }
  }
  for (const [x, d] of [[cx - deep * 0.9, s], [cx + deep * 0.9 - thick, -s]]) { p.rect(x, y, thick, foot - y - (d > 0 ? 2 : 0), d > 0 ? dim : coat); p.rect(x, foot - (d > 0 ? 2 : 0), thick, 1, claw) }
  orb(p, cx, y, deep * 1.12, deep, coat)
  return { x: cx, y: view === 'front' ? y - deep * 0.45 : y - deep * 0.8 }
}

/** A blade held upright, or any way: from the hand, so far along x and y. */
export const blade = (p: Pixels, [x, y]: [number, number], dx: number, dy: number, f = STEEL, guard = GOLD) => { p.line(x, y, x + dx, y + dy, f, Math.abs(dx) > Math.abs(dy) ? 1 : 2); p.line(x, y + (Math.abs(dx) > Math.abs(dy) ? 1 : 0), x + dx * 0.9, y + dy * 0.9 + (Math.abs(dx) > Math.abs(dy) ? 1 : 0), lit(f, 0.78)); if (Math.abs(dx) > Math.abs(dy)) p.rect(x, y - 1, 1, 4, guard); else p.rect(x - 1, y, 4, 1, guard) }
