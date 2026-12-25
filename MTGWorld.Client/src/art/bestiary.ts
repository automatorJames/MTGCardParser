import { hex, type Fill, lit, Pixels, type RGB } from './pixels.ts'

// The mobs that are cards: each drawn after its painting in Alpha and Beta, from the front, the side (facing right) and
// the back, in the four steps of a walk. They come in all shapes, so each has a canvas of its own.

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

/** How many pixels tall a person's picture is (characters.ts). */
const PERSON = 27

const INK = hex('#20182a'), WHITE = hex('#ffffff'), STEEL = hex('#dfe6f0'), IRON = hex('#8d94a3'), WOOD = hex('#8a5f38'), GOLD = hex('#e5b83f'), EMBER = hex('#ff8a2c'), FLAME = hex('#ffd84a')
/** Which leg is forward, and how far the body has sunk: what the four steps come to. */
const legs = (step: number) => (step === 1 ? 1 : step === 3 ? -1 : 0)
const sink = (step: number) => (step % 2 ? 1 : 0)

/** Three tones on something round, lit from above and the left. */
const ball = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => {
  const hi = lit(f, 1.22), lo = lit(f, 0.7)
  return (x, y) => { const t = ((x - cx) / rx) * 0.55 + ((y - cy) / ry) * 0.8; return t < -0.42 ? hi : t > 0.42 ? lo : f }
}
const orb = (p: Pixels, cx: number, cy: number, rx: number, ry: number, f: RGB) => p.ellipse(cx, cy, rx, ry, ball(f, cx, cy, rx, ry))
/** Flat color, darker to the right. */
const slab = (f: RGB, x: number, w: number): Fill => { const hi = lit(f, 1.12), lo = lit(f, 0.76); return u => (u < x + w * 0.25 ? hi : u >= x + w * 0.68 ? lo : f) }

interface Man {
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
function man(p: Pixels, o: Man) {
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
function hair(p: Pixels, m: { hx: number; hy: number; side: boolean; back: boolean }, f: RGB, long = 0) {
  const { hx, hy, side, back } = m, dim = lit(f, 0.76)
  p.rect(hx + 1, hy - 1, 6, 1, lit(f, 1.2)); p.rect(hx, hy, 8, 2, f); p.rect(hx + 6, hy, 2, 2, dim)
  if (back) { p.rect(hx, hy, 8, 6 + long, f); p.rect(hx + 6, hy, 2, 6 + long, dim) }
  else if (side) { p.rect(hx - 1, hy + 1, 4, 5 + long, f); p.rect(hx - 1, hy + 4 + long, 2, 3, dim) }
  else { p.rect(hx - 1, hy + 1, 2, 4 + long, f); p.rect(hx + 7, hy + 1, 2, 4 + long, dim) }
}

/** A feathered wing from the shoulder, out one way and up: long quills below a paler edge. */
function feathers(p: Pixels, x: number, y: number, dir: number, len: number, lift: number, f: RGB, edge: RGB) {
  const n = 8, dark = lit(f, 0.66)
  for (let i = n; i >= 0; i--) {
    const t = i / n, u = x + dir * len * t * 0.9, v = y - (Math.sin(t * 1.9) * len * 0.42 + lift * t), long = len * (0.34 + 0.3 * Math.sin(t * 2.6))
    p.line(u, v, u + dir * long * 0.42 * t, v + long, i % 2 ? f : dark, 2)
  }
  for (let i = 0; i <= n * 2; i++) { const t = i / (n * 2), u = x + dir * len * t * 0.9, v = y - (Math.sin(t * 1.9) * len * 0.42 + lift * t); p.rect(u, v, 2, 2, edge); p.set(u, v + 2, lit(edge, 0.8)) }
}

/** A wing of skin between ribs, from the shoulder out one way. */
function membrane(p: Pixels, x: number, y: number, dir: number, len: number, lift: number, skin: RGB, rib: RGB) {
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
function fire(p: Pixels, pts: [number, number][], tall: number, lean: number, step: number) {
  pts.forEach(([x, y], i) => {
    const t = tall * (0.65 + 0.35 * Math.sin(i * 2.4 + step * 1.6))
    p.line(x, y, x + lean * t, y - t, hex('#e2501e'), 3); p.line(x + 1, y, x + 1 + lean * t * 0.7, y - t * 0.7, EMBER, 2); p.line(x + 1, y, x + 1 + lean * t * 0.4, y - t * 0.4, FLAME, 1)
  })
}

interface Horse { cx: number; foot: number; coat: RGB; mane: RGB; tail?: RGB; hoof?: RGB; cloth?: RGB; hem?: RGB; eye?: RGB; muzzle?: RGB }
/** A horse in stride. Says where the head and the back are. */
function horse(p: Pixels, view: BeastView, step: number, o: Horse) {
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

interface Paws { cx: number; foot: number; coat: RGB; long: number; deep: number; leg: number; thick: number; claw?: RGB; under?: RGB }
/** The body of something on four thick legs. Says where the head goes. */
function paws(p: Pixels, view: BeastView, step: number, o: Paws) {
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
const blade = (p: Pixels, [x, y]: [number, number], dx: number, dy: number, f = STEEL, guard = GOLD) => { p.line(x, y, x + dx, y + dy, f, Math.abs(dx) > Math.abs(dy) ? 1 : 2); p.line(x, y + (Math.abs(dx) > Math.abs(dy) ? 1 : 0), x + dx * 0.9, y + dy * 0.9 + (Math.abs(dx) > Math.abs(dy) ? 1 : 0), lit(f, 0.78)); if (Math.abs(dx) > Math.abs(dy)) p.rect(x, y - 1, 1, 4, guard); else p.rect(x - 1, y, 4, 1, guard) }

export const BEASTS = {
  // ---- White ----

  /** Bronze hair and a white gown, wings of dusky rose, and the sword held up level over her head. */
  serraAngel: { w: 50, h: 42, body: 31, flies: true, paint(p, view, step) {
    const cx = 25, foot = 36, up = [0, 5, 2, -3][step % 4], quill = hex('#b58a96'), edge = hex('#e6cdc9'), gown = hex('#f1ead9')
    const wings = () => { if (view === 'side') { feathers(p, cx - 1, foot - 11, -1, 19, up, quill, edge) } else { feathers(p, cx + 3, foot - 11, 1, 19, up, quill, edge); feathers(p, cx - 4, foot - 11, -1, 19, up, quill, edge) } }
    if (view !== 'back') wings()
    const m = man(p, { cx, foot, view, step: 0, skin: hex('#e2a77e'), body: gown, legs: gown, trim: hex('#cdb27a'), robe: gown, sleeve: hex('#e2a77e'), bare: view === 'back' ? 'near' : 'far' })
    p.rect(cx - 1 + (step % 2), foot, 2, 2, hex('#e2a77e'))
    if (view === 'back') wings()
    hair(p, m, hex('#a5633a'), 5)
    // Her arm goes up beside her head.
    const x = view === 'side' ? cx + 6 : view === 'back' ? m.r - 1 : m.l - 1
    if (view === 'side') p.line(cx + 1, m.top + 1, x, m.top, hex('#e2a77e'), 2)
    p.rect(x, m.hy + 1, 2, m.top - m.hy + 1, hex('#e2a77e')); p.rect(x, m.hy - 2, 2, 3, lit(hex('#e2a77e'), 1.15))
    const d = view === 'front' ? 1 : -1
    blade(p, [x + (d > 0 ? -1 : 2), m.hy - 3], d * 18, -1, STEEL, hex('#8a6a3a')); p.rect(x + (d > 0 ? -4 : 3), m.hy - 3, 3, 1, hex('#6a4a2a'))
  } },

  /** In a great helm with a blue plume, on a charger all in white cloth with a blue star. */
  whiteKnight: { w: 44, h: 54, body: 40, paint(p, view, step) {
    const cx = 20, foot = 52, cloth = hex('#f4f5f8'), blue = hex('#3b62b8')
    if (view === 'side') p.poly([[cx - 3, foot - 25], [cx - 7, foot - 26], [cx - 14, foot - 11], [cx - 3, foot - 12]], hex('#c6cbd8'))
    const front = view === 'front', b = horse(p, view, step, { cx: view === 'side' ? cx : 22, foot, coat: hex('#d9d4cc'), mane: hex('#d9d4cc'), tail: hex('#a09a92'), cloth, hem: blue }), [x, y] = b.saddle
    if (view === 'side') { p.rect(cx - 6, y + 6, 1, 5, blue); p.rect(cx - 8, y + 8, 5, 1, blue); p.set(cx - 7, y + 7, blue); p.set(cx - 5, y + 9, blue); p.set(cx - 5, y + 7, blue); p.set(cx - 7, y + 9, blue) }
    const top = front ? b.hy - 8 : y - 8, steel = hex('#b9c0cd')
    if (!front) { p.rect(x - 3, top, 6, 9, slab(steel, x - 3, 6)); if (view === 'side') { p.line(x, y, x + 3, y + 6, IRON, 3); p.rect(x + 3, y + 6, 4, 2, hex('#6d7484')) } }
    else { p.rect(x - 4, top + 1, 8, 7, slab(steel, x - 4, 8)); p.rect(x - 6, top + 2, 2, 6, IRON); p.rect(x - 1, top + 3, 2, 3, blue) }
    if (view === 'back') p.poly([[x - 4, top], [x + 4, top], [x + 6, y + 7], [x - 6, y + 7]], slab(hex('#e3e6ee'), x - 5, 11))
    // The great helm, flat on top, with its slit.
    p.rect(x - 3, top - 8, 7, 8, slab(hex('#cdd3de'), x - 3, 7)); p.rect(x - 2, top - 9, 5, 1, hex('#e9edf4'))
    if (view !== 'back') { p.rect(view === 'side' ? x : x - 2, top - 5, view === 'side' ? 4 : 5, 1, INK); p.rect(view === 'side' ? x + 2 : x, top - 7, 1, 6, hex('#9aa2b2')) }
    p.line(x, top - 10, x - 4, top - 12, blue, 2); p.line(x + 1, top - 10, x - 3, top - 10, lit(blue, 1.4), 2)
    const hand: [number, number] = [view === 'side' ? x + 5 : view === 'front' ? x + 6 : x + 5, top + 2]
    p.line(x + 2, top + 1, hand[0], hand[1], steel, 2); p.rect(hand[0], hand[1] - 1, 2, 2, hex('#6d7484')); blade(p, [hand[0], hand[1] - 2], view === 'side' ? 4 : 1, -11, STEEL, blue)
  } },

  /** Heavy tawny lions with a great dark mane. */
  savannahLions: { w: 40, h: 28, body: 25, paint(p, view, step) {
    const cx = view === 'side' ? 17 : 20, foot = 26, coat = hex('#d5a458'), mane = hex('#8a5426'), pale = hex('#f1d9a4'), t = legs(step)
    if (view === 'side') { p.line(cx - 11, foot - 13, cx - 16, foot - 9 + t, coat, 2); p.rect(cx - 17, foot - 9 + t, 3, 3, mane) }
    const b = paws(p, view, step, { cx, foot, coat, long: 11.5, deep: 5.6, leg: 7, thick: 4, claw: pale, under: pale })
    const x = b.x + (view === 'side' ? 1 : 0), y = b.y - 2, shag = lit(mane, 0.72)
    orb(p, x, y, 8.2, 8.4, mane); for (let i = 0; i < 12; i++) { const a = (i / 12) * 6.28; p.rect(x + Math.cos(a) * 7.6 - 1, y + Math.sin(a) * 7.8 - 1, 2, 3, i % 2 ? shag : mane) }
    if (view === 'back') { p.line(cx, foot - 12, cx + 2 + t, foot - 4, coat, 2); p.rect(cx + 1 + t, foot - 4, 3, 3, mane); p.rect(x - 6, y - 7, 3, 3, coat); p.rect(x + 3, y - 7, 3, 3, coat); return }
    const fx = view === 'side' ? x + 2 : x
    p.rect(x - 6, y - 7, 3, 3, coat); p.rect(x + 3, y - 7, 3, 3, coat)
    orb(p, fx, y, 5, 5, coat); p.rect(fx - (view === 'side' ? -1 : 3), y + 1, view === 'side' ? 6 : 6, 4, pale); p.rect(fx - (view === 'side' ? -4 : 1), y, view === 'side' ? 3 : 2, 2, hex('#6b3a30'))
    if (view === 'side') { p.set(fx + 2, y - 2, INK); p.rect(fx + 2, y + 3, 5, 1, INK); p.set(fx + 5, y + 4, WHITE) } else { p.set(fx - 3, y - 2, INK); p.set(fx + 2, y - 2, INK); p.rect(fx - 2, y + 3, 4, 1, INK); p.set(fx - 2, y + 4, WHITE); p.set(fx + 1, y + 4, WHITE) }
  } },

  /** Dappled silver, with a dark mane, a dark tail, and the long horn. */
  pearledUnicorn: { w: 46, h: 36, body: 29, paint(p, view, step) {
    const cx = view === 'side' ? 19 : 23, foot = 34, coat = hex('#d3d1da'), b = horse(p, view, step, { cx, foot, coat, mane: hex('#4b3a3c'), muzzle: hex('#a79ca6') }), dapple = hex('#b2aebd')
    if (view === 'side') { for (const [x, y] of [[-8, -1], [-5, -3], [-6, 2], [-1, 1], [-3, 0], [2, -2], [9, -6]]) p.set(cx + x, b.y + y, dapple); p.line(cx + 13, b.hy - 1, cx + 20, b.hy - 7, hex('#efe0b4'), 1); p.line(cx + 13, b.hy, cx + 17, b.hy - 3, hex('#c7ab6e'), 1) }
    else if (view === 'front') p.line(cx, b.hy + 1, cx, b.hy - 8, hex('#efe0b4'), 1)
    else p.line(cx, b.hy - 1, cx, b.hy - 7, hex('#c7ab6e'), 1)
  } },

  /** A body of living gold with lightning running off it. */
  personalIncarnation: { w: 40, h: 40, body: 31, glow: 0.12, spark(p, _view, step) {
    for (let i = 0; i < 6; i++) {
      const a = i * 1.05 + step * 0.8, x = 20 + Math.cos(a) * 10, y = 19 + Math.sin(a) * 13, u = Math.cos(a), v = Math.sin(a)
      p.line(x, y, x + u * 3 - v * 2, y + v * 3 + u * 2, WHITE); p.line(x + u * 3 - v * 2, y + v * 3 + u * 2, x + u * 4 + v * 2, y + v * 4 - u * 2, hex('#fff3a8')); p.line(x + u * 4 + v * 2, y + v * 4 - u * 2, x + u * 8, y + v * 7, WHITE)
    }
  }, paint(p, view, step) {
    const cx = 20, foot = 37, gold = hex('#f7c936'), hot = hex('#fff3a8')
    const m = man(p, { cx, foot, view, step, skin: hot, body: gold, legs: hex('#eeb42c'), trim: hot, bw: 12, torso: 9, leg: 8, eye: hex('#b8640c') })
    if (view !== 'back') { p.rect(cx - 3, m.top + 2, 2, 2, hot); p.rect(cx + 1, m.top + 2, 2, 2, hot); p.rect(cx - 1, m.top + 5, 2, 1, hex('#c98a18')) }
    // The shield on one arm and the sword of light in the other hand.
    const sx = view === 'side' ? cx + 1 : view === 'front' ? m.r + 1 : m.l - 1
    orb(p, sx, m.top + 6, 4.4, 5, hex('#ffdf62')); p.ellipse(sx, m.top + 6, 1.6, 1.8, hot)
    const h: [number, number] = view === 'side' ? [cx + 5, m.top + 1] : view === 'front' ? [m.l - 2, m.top + 4] : [m.r + 1, m.top + 4]
    blade(p, h, view === 'side' ? 7 : view === 'front' ? -3 : 3, -13, hot, gold)
  } },

  // ---- Blue ----

  /** Bald but for the topknot, arms folded, a green waistcoat, and below that only smoke. */
  mahamotiDjinn: { w: 44, h: 48, body: 36, flies: true, paint(p, view, step) {
    const cx = 22, skin = hex('#d9a27c'), vest = hex('#3c8a5c'), foot = 46, dim = lit(skin, 0.75), smoke = hex('#b9cbd8'), t = step % 4
    // Smoke, curling up from one point on the ground.
    for (let i = 0; i < 17; i++) { const k = i / 16, w = 1.5 + k * 7.5, x = cx + Math.sin(k * 5 + t * 1.57) * (3.6 - k * 2.6); p.ellipse(x, foot - i * 1.15, w, 1.8, i % 4 === 0 ? lit(smoke, 1.2) : i % 4 === 2 ? lit(smoke, 0.78) : smoke) }
    for (const [u, v] of [[-8, 8], [7, 12], [-6, 3], [8, 5]]) p.ellipse(cx + u + Math.sin(t * 1.57 + u), foot - v, 2.4, 1.6, lit(smoke, u > 0 ? 0.82 : 1.1))
    const side = view === 'side', back = view === 'back', w = side ? 10 : 18, top = 14
    p.poly([[cx - w / 2, top], [cx + w / 2, top], [cx + w / 2 - 2, top + 14], [cx - w / 2 + 2, top + 14]], slab(back ? vest : skin, cx - w / 2, w))
    if (!back) { p.poly([[cx - w / 2, top], [cx - w / 2 + (side ? 5 : 5), top], [cx - w / 2 + 3, top + 14], [cx - w / 2 + 2, top + 14]], vest); if (!side) p.poly([[cx + w / 2 - 5, top], [cx + w / 2, top], [cx + w / 2 - 2, top + 14], [cx + w / 2 - 4, top + 14]], lit(vest, 0.75)); p.line(cx - w / 2 + 5, top, cx - w / 2 + 3, top + 13, GOLD) }
    p.rect(cx - w / 2 + 2, top + 13, w - 4, 2, GOLD)
    if (back) { p.rect(cx - w / 2 - 2, top + 1, 4, 9, skin); p.rect(cx + w / 2 - 2, top + 1, 4, 9, dim) }
    else if (side) { p.rect(cx - 2, top + 2, 5, 6, skin); p.rect(cx - 1, top + 6, 9, 4, lit(skin, 1.12)); p.rect(cx + 1, top + 3, 2, 3, GOLD) }
    else { p.rect(cx - 11, top + 1, 5, 8, lit(skin, 1.1)); p.rect(cx + 6, top + 1, 5, 8, dim); p.rect(cx - 10, top + 6, 20, 4, lit(skin, 1.12)); p.rect(cx - 6, top + 9, 12, 2, dim); p.rect(cx - 11, top + 4, 5, 1, GOLD); p.rect(cx + 6, top + 4, 5, 1, lit(GOLD, 0.8)); p.rect(cx + 3, top + 6, 3, 3, skin) }
    const hx = cx + (side ? 2 : 0), hy = top - 5
    orb(p, hx, hy, 5, 5.6, skin); p.line(hx - 1, hy - 5, hx - 1, hy - 8, INK, 2); p.line(hx - 1, hy - 8, hx - 6, hy - 6 + (t % 2), hex('#2b2130'), 2)
    if (!back) { if (side) { p.rect(hx + 2, hy - 1, 2, 1, INK); p.rect(hx + 3, hy + 4, 2, 4, INK); p.rect(hx - 2, hy + 1, 1, 2, GOLD) } else { p.rect(hx - 3, hy - 1, 2, 1, INK); p.rect(hx + 1, hy - 1, 2, 1, INK); p.rect(hx - 1, hy + 4, 2, 4, INK); p.rect(hx - 6, hy + 1, 1, 2, GOLD); p.rect(hx + 5, hy + 1, 1, 2, GOLD) } }
  } },

  /** The purple beret, the white whiskers, the gold and black shoulders, and a spark at the end of his finger. */
  prodigalSorcerer: { w: 38, h: 32, body: 28, spark(p, view, step) {
    const x = view === 'side' ? 31 : view === 'back' ? 34 : 4, y = 17 + sink(step), f = step % 2 ? hex('#bfe9ff') : WHITE
    p.rect(x, y - 2, 1, 5, f); p.rect(x - 2, y, 5, 1, f); if (step % 2) for (const u of [-2, 2]) { p.set(x + u, y - 2, f); p.set(x + u, y + 2, f) }
  }, paint(p, view, step) {
    const cx = 19, foot = 30, gold = hex('#c99a35'), black = hex('#2b2530')
    const m = man(p, { cx, foot, view, step, skin: hex('#b9855f'), body: gold, legs: black, trim: black, robe: hex('#4b3a2c'), sleeve: gold, bw: 10, bare: view === 'back' ? 'far' : 'near' })
    for (let x = m.l + 1; x < m.r; x += 3) p.rect(x, m.top, 1, m.hip - m.top, black)
    const { hx, hy, side, back } = m, cap = hex('#a8307e')
    if (!back) { const w = hex('#e6e8f2'); if (side) { p.rect(hx + 2, hy + 3, 2, 5, w); p.rect(hx + 3, hy + 7, 3, 2, w); p.rect(hx + 8, hy + 4, 1, 2, hex('#b9855f')) } else { p.rect(hx, hy + 4, 1, 4, w); p.rect(hx + 7, hy + 4, 1, 4, w); p.rect(hx - 1, hy + 7, 3, 2, w); p.rect(hx + 6, hy + 7, 3, 2, w); p.rect(hx + 3, hy + 5, 2, 2, hex('#9a6a48')) } }
    else p.rect(hx, hy + 1, 8, 5, hex('#cfd0da'))
    p.ellipse(cx + (side ? 0 : 0), hy - 1, 7.5, 3.6, ball(cap, cx, hy - 1, 7.5, 3.6)); p.rect(hx, hy + 1, 8, 1, hex('#6d1c54')); p.rect(cx, hy - 5, 1, 2, hex('#6d1c54')); p.line(cx - 4, hy - 1, cx, hy - 3, lit(cap, 0.7)); p.line(cx + 4, hy - 1, cx, hy - 3, lit(cap, 0.7))
    // One finger out: it will only hurt a little.
    const d = view === 'back' ? 1 : view === 'side' ? 1 : -1, x = side ? cx + 1 : back ? m.r - 1 : m.l
    p.rect(d > 0 ? x : x - 4, m.top + 1, 6, 2, lit(gold, 1.1)); p.rect(d > 0 ? x + 6 : x - 6, m.top + 1, 2, 2, hex('#b9855f'))
  } },

  /** Violet skin, a breastplate of yellow scales, fins like a crown, and a red tail for legs. */
  lordOfAtlantis: { w: 40, h: 40, body: 32, paint(p, view, step) {
    const cx = 19, foot = 38, skin = hex('#5b57a6'), fin = hex('#c9d94a'), red = hex('#c2363a'), plum = hex('#5a2c66'), t = legs(step), side = view === 'side', back = view === 'back'
    // The tail stands it up in a coil, and trails off behind.
    const ink: Fill = (x, y) => ((x * 2 + y * 3) % 11 < 4 ? plum : red)
    p.ellipse(cx - (side ? 1 : 0), foot - 3, side ? 9 : 10, 3.6, ink); p.ellipse(cx, foot - 7, 6.5, 3.4, ink); p.rect(cx - 8, foot - 1, 16, 1, plum)
    p.line(cx - 7, foot - 3, cx - 14, foot - 8 + t, red, 3); p.poly([[cx - 13, foot - 7 + t], [cx - 19, foot - 14 + t], [cx - 17, foot - 5 + t]], fin); p.line(cx - 13, foot - 7 + t, cx - 18, foot - 12 + t, lit(fin, 0.7))
    const w = side ? 7 : 10, top = foot - 20 + sink(step), l = cx - w / 2
    p.rect(l, top, w, 12, slab(back ? skin : fin, l, w)); if (!back) for (let y = top + 2; y < top + 11; y += 3) p.rect(l, y, w, 1, lit(fin, 0.66)); if (!back && !side) p.rect(cx, top, 1, 11, lit(fin, 0.8))
    p.poly([[l - 3, top - 3], [l + 3, top], [l, top + 4]], fin); if (!side) p.poly([[l + w + 3, top - 3], [l + w - 3, top], [l + w, top + 4]], lit(fin, 0.8))
    const hx = cx + (side ? 1 : 0), hy = top - 5
    for (const [u, v] of side ? [[-7, -6], [-9, -1], [-8, 4], [-3, -9]] : [[-8, -5], [-9, 0], [-4, -9], [0, -10], [4, -9], [8, -5], [9, 0]]) p.poly([[hx, hy - 3], [hx + u, hy + v], [hx, hy + 3]], u > 0 ? lit(fin, 0.8) : fin)
    orb(p, hx, hy, 4.2, 5, skin)
    if (!back) { const eye = hex('#ffd84a'); if (side) p.rect(hx + 2, hy, 1, 2, eye); else { p.rect(hx - 3, hy, 2, 1, eye); p.rect(hx + 1, hy, 2, 1, eye) } p.rect(hx - 1 + (side ? 2 : 0), hy + 3, 2, 1, INK) }
    // The spear.
    const gx = side ? cx + 6 : back ? l + w + 1 : l - 2, gy = top + 6 + t
    p.line(side ? cx : gx < cx ? l : l + w - 2, top + 1, gx, gy, skin, 2); if (!side) p.line(gx < cx ? l + w - 1 : l, top + 1, gx < cx ? l + w + 1 : l - 1, top + 8, lit(skin, 0.8), 2)
    p.rect(gx < cx ? gx - 1 : gx - 1, gy - 1, 3, 2, GOLD); p.line(gx, gy + 11, gx, gy - 15, WOOD, 1); p.poly([[gx - 1, gy - 15], [gx + 0.5, gy - 21], [gx + 2, gy - 15]], hex('#e8f0f4'))
  } },

  /** Two of her, alike as a glass: white hair, blue shawls, and a globe in each one's outer hand. */
  vesuvanDoppelganger: { w: 42, h: 34, body: 29, paint(p, view, step) {
    const one = (cx: number, st: number, flip: number, dim: number) => {
      const foot = 31, skin = lit(hex('#f0cdb4'), dim), dress = lit(hex('#e9edf5'), dim), shawl = lit(hex('#5b7cb4'), dim)
      const m = man(p, { cx, foot, view, step: st, skin, body: lit(hex('#8fa0bd'), dim), legs: dress, trim: GOLD, robe: dress, sleeve: dress, bare: view === 'side' ? undefined : flip > 0 ? 'near' : 'far' })
      if (view !== 'back') { p.rect(m.l - 1, m.top, m.r - m.l + 2, 3, shawl); p.rect(cx - 1, m.top + 2, 2, 2, GOLD) } else p.rect(m.l - 1, m.top, m.r - m.l + 2, 5, shawl)
      hair(p, m, lit(hex('#f6f6fb'), dim), 1); if (view === 'front') p.rect(m.hx, m.hy + 2, 8, 1, GOLD)
      const gx = view === 'side' ? cx + 7 : flip > 0 ? m.r + 3 : m.l - 4, gy = m.top - 2 - (st % 2)
      p.line(view === 'side' ? cx + 2 : flip > 0 ? m.r - 1 : m.l - 1, m.top + 2, gx, gy + 3, dress, 2)
      orb(p, gx + 0.5, gy, 3, 3, hex('#6cc4f0')); p.rect(gx - 1, gy - 2, 1, 1, WHITE); p.set(gx + 2, gy - 4, hex('#d7f3ff')); p.set(gx - 3, gy - 3 + (st % 2), hex('#d7f3ff'))
    }
    if (view === 'side') { one(12, (step + 2) % 4, 1, 0.8); one(25, step, 1, 1) } else { one(13, step, -1, 1); one(29, step, 1, 1) }
  } },

  /** A white face in a storm of blue curls that stream out behind her. */
  airElemental: { w: 48, h: 42, body: 31, flies: true, paint(p, view, step) {
    const deep = hex('#3a3f94'), blue = hex('#5f8fd6'), pale = hex('#dff0fb'), side = view === 'side', back = view === 'back', cx = side ? 32 : 24, t = step % 4, top = 14
    const curl = (x: number, y: number, r: number, turn: number) => { p.ellipse(x, y, r, r, deep); p.ellipse(x, y, r - 1, r - 1, blue); for (let i = 0; i < 14; i++) { const a = i * 0.62 + turn, q = (r - 0.6) * (1 - i / 15); p.set(x + Math.cos(a) * q, y + Math.sin(a) * q, pale) } }
    // The wind itself: ribbons, then curls at the ends of them.
    for (let i = 0; i < 6; i++) for (let k = 0; k < 30; k++) { const f = k / 29, wave = Math.sin(f * 6 + i + t * 1.57) * 2.2; const [x, y] = side ? [cx - f * 27, top + 5 + i * 2.6 + f * (i - 1) * 2.4 + wave] : [cx + (i - 2.5) * (1.6 + f * 4.4) + wave * 0.7, top + 5 + f * 19]; p.rect(x, y, 2, 2, [deep, blue, pale, blue, deep, blue][i]) }
    for (const [x, y, r, w] of side ? [[4, 14, 4, 0], [9, 29, 4.6, 1], [17, 34, 4, 2], [18, 13, 3.4, 3], [2, 24, 3, 4]] : [[8, 26, 4.6, 0], [40, 25, 4.6, 2], [15, 34, 4.4, 1], [32, 35, 4.4, 3], [24, 36, 3.4, 4], [10, 15, 3.4, 5], [39, 14, 3.4, 1]]) curl(x + Math.sin(t * 1.57 + w), y + Math.cos(t * 1.57 + w), r, w + t * 0.8)
    const skin = hex('#c3dcf2'), dim = hex('#93b9e0')
    p.poly([[cx - 5, top], [cx + 5, top], [cx + 3, top + 9], [cx - 3, top + 9]], slab(back ? blue : skin, cx - 5, 10))
    if (!back) { p.line(cx - 5, top + 1, cx - 6, top + 6, skin, 2); p.line(cx - 6, top + 6, cx + 1, top + 5, skin, 2); p.line(cx + 5, top + 1, cx + 6, top + 6, dim, 2) }
    const hx = cx + (side ? 1 : 0), hy = top - 5, white = hex('#ffffff')
    for (const [u, v, r] of side ? [[-4, -2, 4.4], [-6, 3, 3.6], [-1, -4, 4], [-7, 8, 2.8]] : [[-4, -2, 4], [4, -2, 4], [0, -4, 4.4], [-5, 4, 3], [5, 4, 3], [-6, 8, 2.4], [6, 8, 2.4]]) { p.ellipse(hx + u, hy + v, r, r, white); p.ellipse(hx + u + 0.8, hy + v + 1, r * 0.5, r * 0.5, dim) }
    if (back) { p.ellipse(hx, hy, 5, 5.6, white); return }
    p.ellipse(hx, hy + 1, 4, 4.8, skin); if (side) { p.rect(hx + 1, hy, 2, 1, deep); p.rect(hx + 2, hy + 3, 2, 2, deep) } else { p.rect(hx - 3, hy, 2, 1, deep); p.rect(hx + 1, hy, 2, 1, deep); p.rect(hx - 1, hy + 3, 2, 2, deep) }
  } },

  // ---- Black ----

  /** A bare yellow skull of a head, long ears, blood run back across the cheek, and a cloak with a red lining. */
  sengirVampire: { w: 34, h: 36, body: 29, paint(p, view, step) {
    const cx = 17, foot = 34, skin = hex('#efd28a'), cloak = hex('#3a2242'), red = hex('#b3202c'), t = legs(step), side = view === 'side', back = view === 'back'
    if (!back) p.poly([[cx - 6, foot - 15], [cx + (side ? 1 : 6), foot - 15], [cx + (side ? 1 : 11) + t, foot], [cx - 11 + t, foot]], slab(red, cx - 11, 22))
    const m = man(p, { cx, foot, view, step, skin, body: hex('#2a2432'), legs: hex('#1f1a28'), trim: red, bw: 8, eye: hex('#c22030') }), { hx, hy, top } = m
    if (back) p.poly([[cx - 6, top - 1], [cx + 6, top - 1], [cx + 11 + t, foot], [cx - 11 + t, foot]], slab(cloak, cx - 9, 18))
    else if (side) p.poly([[cx - 4, top - 1], [cx + 1, top], [cx - 3 + t, foot], [cx - 11 + t, foot]], cloak)
    else { p.poly([[cx - 6, top - 1], [cx - 2, top], [cx - 7 + t, foot], [cx - 12 + t, foot]], cloak); p.poly([[cx + 6, top - 1], [cx + 2, top], [cx + 7 + t, foot], [cx + 12 + t, foot]], lit(cloak, 0.75)) }
    // The collar stands up behind his ears.
    p.poly([[hx - 2, hy + 3], [hx + 1, top + 1], [hx - 1, top + 2]], back ? cloak : red); if (!side) p.poly([[hx + 10, hy + 3], [hx + 7, top + 1], [hx + 9, top + 2]], back ? cloak : lit(red, 0.7))
    p.rect(hx + 1, hy - 2, 6, 2, lit(skin, 1.2)); p.rect(hx, hy - 1, 8, 2, skin)
    if (side) { p.line(hx + 2, hy + 4, hx - 3, hy + 1, skin, 2); p.set(hx + 1, hy + 4, lit(skin, 0.6)); p.line(hx + 7, hy + 6, hx + 1, hy + 6, red); p.set(hx + 7, hy + 7, WHITE); p.set(hx + 4, hy + 1, EMBER) }
    else { p.line(hx, hy + 4, hx - 4, hy + 1, skin, 2); p.line(hx + 7, hy + 4, hx + 10, hy + 1, lit(skin, 0.8), 2); if (!back) { p.rect(hx + 2, hy + 6, 4, 1, red); p.set(hx + 2, hy + 7, WHITE); p.set(hx + 5, hy + 7, WHITE); p.set(hx + 6, hy + 5, red); p.set(hx + 5, hy + 1, EMBER) } }
  } },

  /** Empty black plate that drifts along: a grey plume, red eyes, a long spear and rags for feet. */
  hypnoticSpecter: { w: 40, h: 42, body: 32, flies: true, paint(p, view, step) {
    const cx = 19, top = 15, side = view === 'side', back = view === 'back', plate = hex('#5d6474'), shine = hex('#a9b4c8'), dark = hex('#2a2c38'), t = step % 4, w = side ? 8 : 12, l = cx - w / 2
    for (let i = 0; i < 7; i++) { const x = l + 1 + i * (w - 3) / 6, long = 10 + ((i * 5) % 4) + Math.sin(t * 1.57 + i) * 1.5; p.line(x, top + 9, x + Math.sin(t * 1.57 + i * 0.8) * 2 - (side ? 3 : 0), top + 9 + long, i % 2 ? dark : hex('#474353'), 2) }
    p.rect(cx - 2, top + 9, side ? 3 : 4, 9, hex('#77748a'))
    p.poly([[l, top], [l + w, top], [l + w - 2, top + 10], [l + 2, top + 10]], slab(plate, l, w)); p.rect(l + 1, top + 1, w - 3, 1, shine); if (!back) { p.rect(cx - (side ? 0 : 1), top + 1, 1, 6, dark); p.rect(l + 2, top + 7, w - 4, 1, dark) }
    if (side) orb(p, cx - 1, top + 1, 3.6, 3, plate); else { orb(p, l - 1, top + 1, 3.6, 3, plate); orb(p, l + w + 1, top + 1, 3.6, 3, lit(plate, 0.8)) }
    const hx = cx + (side ? 1 : 0), hy = top - 5
    orb(p, hx, hy, 4.2, 5, plate); p.rect(hx - 1, hy - 5, 2, 5, shine)
    if (!back) { const eye = hex('#ff3a30'); p.rect(side ? hx : hx - 3, hy, side ? 5 : 6, 2, INK); if (side) p.rect(hx + 2, hy, 2, 1, eye); else { p.rect(hx - 2, hy, 1, 1, eye); p.rect(hx + 1, hy, 1, 1, eye) } }
    const plume = hex('#c9ced6'); for (let i = 0; i < 5; i++) p.line(hx, hy - 6, hx - 3 - i * (side ? 1.6 : 0.8) + Math.sin(t + i), hy - 9 + i * 1.8, i % 2 ? plume : lit(plume, 0.7), 2)
    // The spear is held low, across.
    const [gx, gy] = side ? [cx + 4, top + 8] : back ? [l + w + 2, top + 9] : [l - 2, top + 9], d = back ? 1 : side ? 1 : -1
    p.line(side ? cx : gx, top + 3, gx, gy, plate, 2); if (!side) p.line(back ? l - 2 : l + w + 1, top + 3, back ? l - 2 : l + w + 1, top + 9, lit(plate, 0.75), 2)
    p.line(gx - d * 13, gy + 6, gx + d * 12, gy - 6, hex('#7a7f8c'), 1); p.line(gx + d * 12, gy - 6, gx + d * 16, gy - 8, STEEL, 2)
  } },

  /** Horned and black in the face, red sinew below, and wings that close over it round a flame. */
  lordOfThePit: { w: 60, h: 54, body: 40, flies: true, paint(p, view, step) {
    const cx = 30, foot = 52, meat = hex('#b3343a'), deep = hex('#5a1622'), wing = hex('#4a2030'), rib = hex('#c9595a'), up = [0, 3, 1, -2][step % 4], side = view === 'side', back = view === 'back', top = 24, s = legs(step)
    const wings = () => {
      for (const d of side ? [-1] : [-1, 1]) {
        const tip: [number, number] = [cx + d * (side ? 12 : 5), 6 - up * 0.4], bow: [number, number] = [cx + d * 22, 14 - up], low: [number, number] = [cx + d * 26, 44 - up * 2]
        p.poly([[cx + d * 3, top + 2], tip, [cx + d * 13, 5 - up], bow, low, [cx + d * 19, 34], [cx + d * 13, 40], [cx + d * 9, 33]], (x, y) => ((x * d + y * 0.4 + 60) % 7 < 2 ? deep : wing))
        for (const e of [low, [cx + d * 19, 34], [cx + d * 13, 40]] as [number, number][]) p.line(bow[0], bow[1], e[0], e[1], rib)
        p.line(cx + d * 4, top + 2, bow[0], bow[1], rib, 2); p.line(bow[0], bow[1], cx + d * 13, 5 - up, rib, 2); p.line(cx + d * 13, 5 - up, tip[0], tip[1], rib)
      }
    }
    if (!back) wings()
    // The flame hangs between the tips.
    p.poly([[cx - 3.5, 9], [cx + (step % 2 ? 1 : -0.5), 0], [cx + 4, 9], [cx + 0.5, 13]], EMBER); p.poly([[cx - 2, 9], [cx + 0.5, 4], [cx + 2.5, 9], [cx + 0.5, 12]], hex('#fff0a8'))
    for (const d of [-1, 1]) { p.line(cx + d * 3, top + 14, cx + d * 5 + (d === s ? 1 : 0), foot - 6, deep, 4); p.line(cx + d * 5, foot - 6, cx + d * 4, foot - (d === s ? 2 : 0), meat, 3); p.rect(cx + d * 5 - 2, foot - (d === s ? 2 : 0), 5, 1, INK) }
    const w = side ? 11 : 17; p.poly([[cx - w / 2, top], [cx + w / 2, top], [cx + w / 2 - 3, top + 16], [cx - w / 2 + 3, top + 16]], slab(meat, cx - w / 2, w))
    if (!back) for (let i = 0; i < 5; i++) { p.line(cx + (side ? 2 : 0), top + 2 + i * 3, cx - w / 2 + 2, top + 1 + i * 3, deep); p.line(cx + (side ? 2 : 0), top + 2 + i * 3, cx + w / 2 - 2, top + 1 + i * 3, deep) } else p.rect(cx, top, 1, 15, deep)
    for (const d of side ? [1] : [-1, 1]) { p.line(cx + d * (w / 2 - 1), top + 1, cx + d * (w / 2 + 3), top + 9, meat, 3); p.line(cx + d * (w / 2 + 3), top + 9, cx + d * (w / 2 + 2), top + 14, lit(meat, 0.8), 3); for (let i = 0; i < 3; i++) p.rect(cx + d * (w / 2 + 2) - 1 + i * 2, top + 15, 1, 3, hex('#e8dcc0')) }
    const hx = cx + (side ? 2 : 0), hy = top - 4, black = hex('#2c2430')
    p.poly([[hx - 5, hy - 5], [hx + 6, hy - 5], [hx + 4, hy + 4], [hx + 1, hy + 7], [hx - 3, hy + 4]], black); p.rect(hx - 5, hy - 6, 11, 1, lit(black, 1.4)); p.line(hx - 5, hy - 4, hx - 9, hy - 8, black, 2); p.line(hx + 5, hy - 4, hx + 9, hy - 8, black, 2)
    if (!back) { const eye = FLAME; if (side) p.rect(hx + 2, hy - 1, 2, 1, eye); else { p.rect(hx - 2, hy - 1, 2, 1, eye); p.rect(hx + 2, hy - 1, 2, 1, eye) } p.rect(hx - 1 + (side ? 2 : 0), hy + 3, 3, 1, hex('#e8dcc0')) }
    if (back) wings()
  } },

  /** A black horse on fire: mane, tail and every hoof. */
  nightmare: { w: 52, h: 42, body: 30, glow: 0.15, paint(p, view, step) {
    const cx = view === 'side' ? 24 : 26, foot = 38, coat = hex('#4d4650'), y = foot - 13 + sink(step), s = legs(step)
    if (view === 'side') { fire(p, [[cx - 12, y - 1], [cx - 14, y + 1], [cx - 16, y + 3]], 11, -0.9, step); fire(p, [[cx - 9 + s * 4, foot], [cx + 6 - s * 4, foot], [cx - 5 - s * 4, foot - 1], [cx + 9 + s * 4, foot - 1]], 6, -0.7, step) }
    else fire(p, [[cx - 7, foot], [cx + 4, foot]], 6, view === 'back' ? 0.2 : -0.2, step)
    if (view === 'front') fire(p, [[cx - 5, y - 10], [cx + 3, y - 10], [cx - 6, y - 6], [cx + 5, y - 6]], 10, 0, step)
    const b = horse(p, view, step, { cx, foot, coat, mane: view === 'front' ? lit(coat, 0.7) : hex('#e2501e'), tail: EMBER, hoof: FLAME, eye: FLAME, muzzle: hex('#8a2c22') })
    const crack = (list: number[][]) => { for (const [u, v] of list) { p.rect(cx + u, b.y + v, 2, 1, hex('#ff5a24')); p.set(cx + u, b.y + v + 1, FLAME) } }
    if (view === 'side') { fire(p, [[cx + 10, y - 13], [cx + 8, y - 10], [cx + 6, y - 7], [cx + 4, y - 4]], 10, -0.95, step); crack([[-7, -2], [-4, 1], [0, -2], [4, 2], [-8, 2]]); p.rect(cx + 14, y - 9, 3, 2, hex('#c23a22')) }
    else if (view === 'front') { crack([[-4, 1], [2, 2], [-1, 4]]); p.rect(cx - 1, y - 13, 2, 7, hex('#c23a22')); p.rect(cx - 3, y - 10, 2, 2, FLAME); p.rect(cx + 1, y - 10, 2, 2, FLAME) }
    else { fire(p, [[cx - 1, y - 8], [cx - 1, y - 12]], 9, 0, step); fire(p, [[cx - 2, y + 7], [cx, y + 4], [cx - 1, y + 1]], 8, 0.1, step); crack([[-5, 0], [3, 1]]) }
  } },

  /** A turban, a patch over one eye, and a long grey cloak that shows very little else. */
  royalAssassin: { w: 28, h: 32, body: 29, paint(p, view, step) {
    const cx = 14, foot = 30, sage = hex('#8fa893'), cloak = hex('#77717e'), t = legs(step), side = view === 'side', back = view === 'back'
    const m = man(p, { cx, foot, view, step, skin: hex('#b99a7c'), body: sage, legs: sage, trim: hex('#c9b48a'), robe: hex('#6f8f7c'), sleeve: cloak, bare: 'both' }), { hx, hy, top } = m
    if (!back) { p.line(m.l, top + 1, m.r - 1, top + 5, hex('#b6c7b4'), 2); p.line(m.r - 1, top + 1, m.l, top + 5, hex('#728c78'), 1) }
    if (back) p.poly([[cx - 6, top - 1], [cx + 6, top - 1], [cx + 8 + t, foot + 1], [cx - 8 + t, foot + 1]], slab(cloak, cx - 8, 16))
    else if (side) p.poly([[cx - 5, top - 1], [cx + 2, top - 1], [cx + t, foot + 1], [cx - 8 + t, foot + 1]], slab(cloak, cx - 8, 11))
    else { p.poly([[cx - 6, top - 1], [cx - 2, top - 1], [cx - 4 + t, foot + 1], [cx - 9 + t, foot + 1]], cloak); p.poly([[cx + 6, top - 1], [cx + 2, top - 1], [cx + 4 + t, foot + 1], [cx + 9 + t, foot + 1]], lit(cloak, 0.72)) }
    p.rect(hx - 1, hy - 1, 10, 3, sage); p.ellipse(hx + 4, hy - 1, 5, 2.6, ball(sage, hx + 4, hy - 1, 5, 2.6)); p.line(hx, hy, hx + 7, hy - 2, lit(sage, 0.7))
    if (back) { p.rect(hx, hy + 1, 8, 4, sage); return }
    if (side) { p.rect(hx + 4, hy + 3, 3, 3, INK); p.rect(hx + 1, hy + 2, 7, 1, INK) } else { p.rect(hx + 4, hy + 3, 3, 3, INK); p.line(hx, hy + 5, hx + 7, hy + 2, INK) }
    p.rect(side ? hx + 5 : hx + 2, hy + 7, 3, 1, hex('#7d5f48'))
    // It is only when the hand comes out that the knife is seen.
    const g: [number, number] = side ? [cx + 6, top + 4] : [m.l + 1, top + 5]; p.rect(g[0] - 1, g[1], 3, 2, hex('#b99a7c')); p.line(g[0] + (side ? 2 : 0), g[1] - 1, g[0] + (side ? 6 : 0), g[1] - (side ? 3 : 6), STEEL, 1); p.rect(g[0], g[1] - 1, 2, 1, GOLD)
  } },

  // ---- Red ----

  /** Green above and all orange rings beneath, on a neck as long as the rest of it, with red wings. */
  shivanDragon: { w: 76, h: 58, body: 42, flies: true, paint(p, view, step) {
    const green = hex('#3f8f4a'), belly = hex('#f0a03a'), wing = hex('#c23c2e'), rib = hex('#4aa457'), up = [0, 6, 2, -4][step % 4], foot = 56, s = legs(step), gold = hex('#ffe07a')
    const ring = (x: number, y: number, r: number, side: number) => { orb(p, x, y, r, r, green); p.ellipse(x + side * r * 0.3, y + r * 0.34, r * 0.72, r * 0.62, belly); p.rect(x + side * r * 0.3 - r * 0.6, y + r * 0.3, r * 1.2, 1, lit(belly, 0.72)) }
    if (view === 'side') {
      const cx = 32
      membrane(p, cx + 3, 30, 1, 21, up * 0.8, lit(wing, 0.72), lit(rib, 0.75))
      for (let i = 0; i < 11; i++) { const t = i / 10; ring(cx - 9 - t * 20, 42 + Math.sin(t * 3 + step) * 2 + t * 5, 4.6 * (1 - t * 0.72), 0) } p.poly([[4, 47], [0, 41], [8, 45]], wing)
      p.line(cx - 6, 42, cx - 9 - s * 2, foot - 5, green, 5); p.rect(cx - 11 - s * 2, foot - 5, 8, 4, green); for (let i = 0; i < 3; i++) p.rect(cx - 6 - s * 2 + i * 2, foot - 2, 1, 2, gold)
      for (let i = 0; i < 7; i++) ring(cx - 10 + i * 3.1, 40 - i * 0.9, 7.6 - Math.abs(i - 3) * 0.4, 0.6)
      p.line(cx + 3, 42, cx + 6 + s * 2, foot - 5, lit(green, 1.1), 5); p.rect(cx + 4 + s * 2, foot - 5, 9, 4, green); for (let i = 0; i < 3; i++) p.rect(cx + 9 + s * 2 + i * 2, foot - 2, 1, 2, gold)
      for (let i = 0; i < 12; i++) { const t = i / 11; ring(cx + 11 + Math.sin(t * 2.5) * 12 + t * 5, 34 - t * 18, 5.2 - t * 1.6, 0.7) }
      p.line(cx + 10, 36, cx + 17, 41 + s, green, 3); for (const u of [0, 2, 4]) p.line(cx + 17, 41 + s, cx + 19 + u, 44 + s, belly, 1)
      membrane(p, cx - 2, 31, -1, 27, up, wing, rib)
      const hx = cx + 24, hy = 14
      p.poly([[hx - 5, hy - 4], [hx + 3, hy - 5], [hx + 12, hy - 1], [hx + 12, hy + 1], [hx + 3, hy + 2], [hx - 4, hy + 4]], green); p.poly([[hx - 2, hy + 3], [hx + 3, hy + 2], [hx + 10, hy + 5], [hx + 2, hy + 7]], lit(green, 0.75)); p.poly([[hx + 2, hy + 2], [hx + 11, hy + 1], [hx + 9, hy + 5]], hex('#e4324a'))
      for (const u of [4, 7, 10]) p.rect(hx + u, hy + 1, 1, 2, WHITE); p.line(hx - 3, hy - 4, hx - 9, hy - 9, wing, 2); p.line(hx, hy - 5, hx - 4, hy - 11, wing, 2); p.poly([[hx - 4, hy], [hx - 11, hy + 1], [hx - 4, hy + 4]], wing); p.rect(hx + 3, hy - 3, 2, 2, FLAME); p.set(hx + 4, hy - 2, INK); p.set(hx + 11, hy - 1, INK)
      return
    }
    const cx = 38, back = view === 'back'
    const wings = () => { membrane(p, cx + 4, 31, 1, 31, up, lit(wing, 0.85), rib); membrane(p, cx - 5, 31, -1, 31, up, wing, rib) }
    const tail = () => { for (let i = 0; i < 9; i++) { const t = i / 8; ring(cx + Math.sin(t * 4 + step) * 5, 46 + t * 7, 4.4 * (1 - t * 0.6), 0) } }
    if (!back) { tail(); wings() }
    for (const [d, a] of [[-1, s], [1, -s]]) { p.line(cx + d * 6, 42, cx + d * 9, foot - 5 - (a > 0 ? 2 : 0), green, 5); p.rect(cx + d * 9 - 3, foot - 5 - (a > 0 ? 2 : 0), 8, 4, d < 0 ? green : lit(green, 0.8)); for (let i = 0; i < 3; i++) p.rect(cx + d * 9 - 2 + i * 3, foot - 2 - (a > 0 ? 2 : 0), 1, 2, gold) }
    orb(p, cx, 38, 9.5, 10, green)
    if (!back) { p.ellipse(cx, 39, 6.5, 9, belly); for (let y = 32; y < 48; y += 3) p.rect(cx - 6, y, 12, 1, lit(belly, 0.72)) } else for (let y = 30; y < 47; y += 4) p.poly([[cx - 2, y + 3], [cx + 0.5, y - 1], [cx + 3, y + 3]], wing)
    for (const d of [-1, 1]) if (!back) { p.line(cx + d * 8, 33, cx + d * 12, 40, green, 3); for (const u of [-2, 0, 2]) p.line(cx + d * 12, 40, cx + d * 12 + u, 43, belly) }
    if (back) wings()
    for (let i = 0; i < 9; i++) { const t = i / 8; ring(cx + Math.sin(t * 3) * 3, 30 - t * 13, 4.8 - t * 1, 0) } if (back) tail()
    const hy = 13
    p.line(cx - 4, hy - 3, cx - 9, hy - 9, wing, 2); p.line(cx + 4, hy - 3, cx + 8, hy - 9, wing, 2); p.poly([[cx - 5, hy], [cx - 12, hy + 1], [cx - 4, hy + 4]], wing); p.poly([[cx + 5, hy], [cx + 12, hy + 1], [cx + 4, hy + 4]], lit(wing, 0.8))
    orb(p, cx, hy, 5.6, 5, green)
    if (!back) { p.rect(cx - 3, hy + 2, 7, 5, green); p.rect(cx - 3, hy + 5, 7, 3, hex('#e4324a')); for (const u of [-3, 0, 3]) p.rect(cx + u, hy + 5, 1, 1, WHITE); p.rect(cx - 4, hy - 1, 2, 2, FLAME); p.rect(cx + 3, hy - 1, 2, 2, FLAME); p.set(cx - 3, hy, INK); p.set(cx + 3, hy, INK); p.set(cx - 1, hy + 3, INK); p.set(cx + 2, hy + 3, INK) }
  } },

  /** A crown of tall spikes, one patched eye, tusks, a fur about his shoulders and a bone to rule with. */
  goblinKing: { w: 38, h: 40, body: 28, paint(p, view, step) {
    const cx = 19, foot = 38, green = hex('#7c9a3e'), fur = hex('#8a7a5e'), side = view === 'side', back = view === 'back'
    const m = man(p, { cx, foot, view, step, skin: green, body: hex('#7a2f24'), legs: hex('#4a3a2c'), trim: GOLD, bw: 10, torso: 7, leg: 5, bare: view === 'back' ? 'far' : view === 'side' ? 'both' : 'far', eye: null }), { hy, top } = m
    const hx = m.hx - 1
    // One side of the face in the light of the fire.
    p.rect(hx, hy, 10, 8, (x: number) => (back ? green : x < hx + 4 ? hex('#d2703a') : x < hx + 7 ? green : lit(green, 0.75)))
    p.line(hx - 1, hy + 4, hx - 5, hy + 1, back ? green : hex('#d2703a'), 2); if (!side) p.line(hx + 9, hy + 4, hx + 13, hy + 1, lit(green, 0.75), 2)
    for (let i = 0; i < 9; i++) p.ellipse(m.l - 1 + i * (m.r - m.l + 2) / 8, top + 1 + (i % 2), 1.8, 2.2, i % 2 ? fur : lit(fur, 1.25))
    p.rect(hx, hy - 1, 10, 2, GOLD); p.rect(hx + 7, hy - 1, 3, 2, lit(GOLD, 0.75)); for (const [u, v, k] of [[0, 7, -1], [3, 10, 0], [6, 10, 0], [9, 7, 1]]) p.line(hx + u, hy - 1, hx + u + k * 2 + (u === 3 ? -1 : u === 6 ? 1 : 0), hy - 1 - v, u > 5 ? lit(GOLD, 0.8) : lit(GOLD, 1.2))
    if (!back) {
      if (side) { p.rect(hx + 6, hy + 1, 3, 3, INK); p.line(hx, hy + 1, hx + 6, hy + 1, INK); p.rect(hx + 5, hy + 5, 5, 3, hex('#6a1a1c')); p.rect(hx + 6, hy + 6, 1, 2, WHITE); p.rect(hx + 9, hy + 6, 1, 2, WHITE); p.set(hx + 8, hy + 5, WHITE) }
      else { p.rect(hx + 5, hy + 1, 3, 3, INK); p.line(hx, hy + 1, hx + 5, hy + 1, INK); p.rect(hx + 1, hy + 2, 3, 2, FLAME); p.rect(hx + 2, hy + 2, 1, 2, INK); p.rect(hx + 2, hy + 5, 6, 3, hex('#6a1a1c')); p.rect(hx + 2, hy + 6, 1, 2, WHITE); p.rect(hx + 7, hy + 6, 1, 2, WHITE); p.set(hx + 4, hy + 5, WHITE); p.set(hx + 6, hy + 5, WHITE) }
    }
    const right = !back, gx = side ? cx + 9 : right ? m.l - 6 : m.r + 5, gy = top + 4 + legs(step), bone = hex('#e9dfc4')
    p.line(side ? cx : right ? m.l - 1 : m.r - 1, top + 2, gx, gy, green, 2); p.line(gx, gy + 4, gx, gy - 9, bone, 2); p.rect(gx - 1, gy - 11, 2, 3, bone); p.rect(gx + 1, gy - 11, 2, 3, lit(bone, 0.85)); p.rect(gx - 1, gy, 3, 2, green)
  } },

  /** White and shaggy, with great bronze horns and knots cut into its brow. */
  hurloonMinotaur: { w: 40, h: 40, body: 31, paint(p, view, step) {
    const cx = 20, foot = 38, fur = hex('#ece9e2'), blue = hex('#b4bccb'), horn = hex('#c08a4a'), side = view === 'side', back = view === 'back', hide = hex('#8a4a30')
    const m = man(p, { cx, foot, view, step, skin: fur, body: fur, legs: hide, trim: hex('#3a2a26'), bw: 14, torso: 10, leg: 8, eye: null, sleeve: hex('#cfd3dc') }), { top } = m
    p.rect(cx - 5, foot, 4, 1, INK); p.rect(cx + 1, foot, 4, 1, INK)
    for (let i = 0; i < 16; i++) p.rect(m.l + ((i * 5) % (m.r - m.l)), top + 1 + ((i * 3) % 7), 1, 2, i % 2 ? blue : WHITE)
    for (let x = m.l - 1; x < m.r + 1; x += 2) p.rect(x, top - 1, 2, 2 + (x % 3), x % 4 < 2 ? fur : blue)
    const hx = cx + (side ? 4 : 0), hy = top - 4
    const curve = (d: number, f: RGB) => { p.line(hx + d * 4, hy - 3, hx + d * 9, hy - 3, f, 2); p.line(hx + d * 9, hy - 3, hx + d * 12, hy - 7, f, 2); p.line(hx + d * 12, hy - 7, hx + d * 12, hy - 10, lit(f, 1.3), 1); p.rect(hx + d * 7 - 0.5, hy - 3, 1, 2, lit(f, 0.6)) }
    if (side) { p.line(hx - 2, hy - 4, hx - 4, hy - 9, lit(horn, 0.75), 2); p.line(hx + 1, hy - 4, hx + 5, hy - 7, horn, 3); p.line(hx + 5, hy - 7, hx + 8, hy - 12, lit(horn, 1.2), 2) } else { curve(-1, horn); curve(1, lit(horn, 0.82)) }
    orb(p, hx, hy, 5.6, 5.4, fur); p.rect(hx - (side ? 7 : 7), hy - 1, 3, 2, blue); if (!side) p.rect(hx + 5, hy - 1, 3, 2, blue)
    if (back) { for (let i = 0; i < 5; i++) p.rect(hx - 4 + i * 2, hy - 2 + (i % 2) * 2, 1, 4, blue); return }
    const mx = side ? hx + 3 : hx
    p.rect(mx - 3, hy + 1, 7, 5, fur); p.rect(mx + 1, hy + 1, 3, 5, blue); p.rect(mx - 2, hy + 3, 1, 1, INK); p.rect(mx + 2, hy + 3, 1, 1, INK); p.rect(mx - 2, hy + 5, 5, 1, hex('#7a5a50')); p.rect(mx - 2, hy + 6, 4, 2, blue)
    // The knots.
    const cut = hex('#c2a27a'); p.rect(hx - 1, hy - 5, 2, 5, cut); p.rect(hx - 3, hy - 3, 6, 1, cut); p.set(hx - 3, hy - 5, cut); p.set(hx + 3, hy - 5, cut)
    if (side) p.rect(hx + 2, hy - 1, 2, 1, hex('#c22030')); else { p.rect(hx - 4, hy - 1, 2, 1, hex('#c22030')); p.rect(hx + 2, hy - 1, 2, 1, hex('#c22030')) }
  } },

  /** Two bald heads that look different ways, a red tunic, and a boulder up on the shoulder. */
  twoHeadedGiant: { w: 44, h: 46, body: 36, paint(p, view, step) {
    const cx = 22, foot = 44, skin = hex('#b9764e'), dim = lit(skin, 0.75), red = hex('#c8303c'), side = view === 'side', back = view === 'back', s = legs(step), leg = 9, hip = foot - leg, top = hip - 13 + sink(step), w = side ? 14 : 20, l = cx - w / 2, pants = hex('#c2a578')
    if (side) { p.rect(cx - 4 - s * 3, hip, 6, leg - (s > 0 ? 1 : 0), lit(pants, 0.72)); p.rect(cx - 2 + s * 3, hip, 6, leg - (s < 0 ? 1 : 0), pants) } else { p.rect(cx - 8, hip, 7, leg - (s > 0 ? 2 : 0), pants); p.rect(cx + 1, hip, 7, leg - (s < 0 ? 2 : 0), lit(pants, 0.78)) }
    p.poly([[l, top], [l + w, top], [l + w - 2, hip + 1], [l + 2, hip + 1]], slab(red, l, w)); p.rect(l + 2, hip - 2, w - 4, 2, hex('#6a4a30'))
    if (!back) { const x = cx - (side ? 0 : 2); p.poly([[x, top + 5], [x + 2.5, top + 2], [x + 5, top + 5], [x + 2.5, top + 9]], hex('#4a1420')) }
    const head = (hx: number, hy: number, turn: number, f: RGB) => {
      orb(p, hx, hy, 4.6, 5.4, f); p.rect(hx - 4, hy + 4, 7, 3, lit(f, 0.8))
      if (back) return
      const e = hx + turn * 2; p.rect(e - 2, hy - 1, 2, 1, INK); p.rect(e + 1, hy - 1, 2, 1, INK); p.rect(e - 2, hy - 2, 5, 1, lit(f, 0.65)); p.rect(e, hy + 1, 1, 2, lit(f, 0.7)); p.rect(e - 1, hy + 4, 3, 1, hex('#5a2c24')); p.rect(hx - turn * 4.4 - 0.5, hy + 2, 1, 2, hex('#4a9ae0'))
    }
    // The boulder behind the farther head.
    const right = !back, bx = side ? cx - 7 : right ? cx + 12 : cx - 12; orb(p, bx, top - 7, 7, 6.4, hex('#7d7a86')); p.line(bx - 3, top - 9, bx + 1, top - 6, hex('#57545f')); p.line(bx + 1, top - 6, bx, top - 3, hex('#57545f')); p.rect(bx - 4, top - 11, 3, 1, hex('#aaa7b2'))
    p.line(bx < cx ? l + 1 : l + w - 3, top + 3, bx - 1, top - 1, dim, 4)
    head(cx + (side ? 5 : 5), top - 5 + 1, 1, dim); head(cx - (side ? 2 : 5), top - 5, side ? 1 : 0, skin)
    // The other hand reaches out for whoever it is.
    const gx = side ? cx + 11 : right ? l - 4 : l + w + 1, gy = top + 5 - s
    p.line(side ? cx + 2 : right ? l : l + w - 3, top + 1, gx, gy, skin, 4); p.rect(gx - 1, gy - 1, 6, 5, lit(skin, 1.12)); for (let i = 0; i < 3; i++) p.rect(gx - 1 + i * 2, gy - 3, 1, 2, lit(skin, 1.12))
  } },

  /** A patched balloon, a basket too small for the four of them, and a mace on a chain to drop on people. */
  goblinBalloonBrigade: { w: 38, h: 58, body: 34, flies: true, paint(p, view, step) {
    const cx = 19, t = step % 4, sway = [0, 1, 0, -1][t], green = hex('#86a84c'), hide = hex('#d8c39a'), patch = [hex('#b9603c'), hex('#8a9a5a'), hex('#c99a4a')], bx = cx + sway
    orb(p, cx, 15, 15, 14, hide); for (const u of [-10, -4, 4, 10]) p.line(cx + u * 0.4, 2, cx + u, 16, lit(hide, 0.72)); for (const u of [-10, -4, 4, 10]) p.line(cx + u, 16, cx + u * 0.5, 28, lit(hide, 0.72))
    p.rect(cx - 11, 10, 5, 5, patch[0]); p.rect(cx + 4, 17, 5, 5, patch[1]); p.rect(cx + 3, 5, 4, 4, patch[2]); p.rect(cx - 5, 20, 4, 3, patch[2]); for (const [x, y] of [[-12, 9], [-6, 15], [3, 16], [9, 22]]) p.set(cx + x, y, INK)
    p.poly([[cx - 6, 27], [cx + 6, 27], [cx + 3, 31], [cx - 3, 31]], lit(hide, 0.7))
    for (const u of [-10, -4, 4, 10]) p.line(cx + u * 0.6, 29, bx + u, 43, hex('#5a4632'))
    fire(p, [[cx - 1, 35]], 4, 0, step)
    const gob = (x: number, y: number, face: number, arm: number) => {
      p.rect(x - 2, y + 4, 5, 5, hex('#6a4a34')); p.rect(x - 3, y - 1, 7, 6, green); p.rect(x + 2, y - 1, 2, 6, lit(green, 0.78)); p.rect(x - 5, y, 2, 2, green); p.rect(x + 4, y, 2, 2, lit(green, 0.78)); p.rect(x - 2, y - 2, 5, 1, hex('#8a5f38'))
      if (view !== 'back') { p.set(x - 1 + face, y + 1, INK); p.set(x + 2 + face, y + 1, INK); p.rect(x - 1 + face, y + 3, 3, 1, hex('#fff0c0')) }
      if (arm) p.line(x + arm * 3, y + 4, x + arm * 6, y + 1 - (t % 2) * 2, green, 2)
    }
    gob(bx, 36, 0, 0); gob(bx - 7, 38 + (t % 2), view === 'side' ? 1 : -1, -1); gob(bx + 7, 38 + ((t + 1) % 2), 1, 1)
    p.poly([[bx - 12, 44], [bx + 12, 44], [bx + 9, 53], [bx - 9, 53]], (x, y) => ((x + (y >> 1)) % 3 === 0 ? hex('#6b4526') : y % 3 === 0 ? hex('#a87442') : hex('#8f5f36'))); p.rect(bx - 13, 43, 26, 2, hex('#5a3a22'))
    p.line(bx - 4, 53, bx - 5 - sway, 55, IRON); orb(p, bx - 5 - sway, 56, 2, 1.8, hex('#5d6474'))
  } },

  // ---- Green ----

  /** White as bone, a pink painted cap, copper goggles, long ears, and a red plume like a horse's tail. */
  llanowarElves: { w: 34, h: 34, body: 28, paint(p, view, step) {
    const cx = 18, foot = 32, skin = hex('#dcd8e6'), side = view === 'side', back = view === 'back', plume = hex('#d8344a'), t = legs(step)
    const tail = (x: number, y: number) => { for (let i = 0; i < 5; i++) { const c = [plume, hex('#f29aa6'), plume, hex('#fbdfe0'), hex('#a01e34')][i]; p.line(x, y + i * 0.6, x - (side ? 7 + i * 0.7 : 1 - i), y + 4 + i, c, 2); p.line(x - (side ? 7 + i * 0.7 : 1 - i), y + 4 + i, x - (side ? 8 - i : 2 - i) + t, y + 12, c, 2) } }
    if (!back) tail(cx - (side ? 3 : 0), 5)
    const m = man(p, { cx, foot, view, step, skin, body: hex('#4d7a3a'), legs: hex('#5a4630'), trim: hex('#e8c23a'), sleeve: hex('#3f6a34'), eye: null }), { hx, hy, top } = m
    p.rect(m.l, top, m.r - m.l, 2, hex('#e8c23a')); if (!back) p.poly([[cx - 3, top + 2], [cx + 3, top + 2], [cx, top + 5]], hex('#e8c23a'))
    p.rect(hx, hy - 2, 8, 4, hex('#f3dfe2')); p.rect(hx + 1, hy - 3, 6, 1, hex('#fdf3f3')); p.rect(hx, hy + 1, 8, 1, hex('#c9803a')); p.rect(hx + 2, hy - 2, 3, 1, hex('#d8547a')); p.rect(hx + 2, hy - 1, 1, 2, hex('#d8547a')); p.rect(hx + 5, hy - 1, 1, 1, hex('#d8547a')); p.rect(hx + 6, hy - 2, 2, 4, lit(hex('#f3dfe2'), 0.8))
    if (side) p.poly([[hx + 1, hy + 4], [hx - 5, hy + 1], [hx + 1, hy + 7]], skin); else { p.poly([[hx + 1, hy + 3], [hx - 5, hy], [hx + 1, hy + 6]], skin); p.poly([[hx + 7, hy + 3], [hx + 13, hy], [hx + 7, hy + 6]], lit(skin, 0.8)) }
    if (back) { p.rect(hx, hy + 1, 8, 4, skin); tail(cx, hy - 2); return }
    const copper = hex('#c9803a'), lens = hex('#7a2a24')
    if (side) { p.rect(hx + 5, hy + 2, 3, 3, copper); p.rect(hx + 6, hy + 3, 2, 1, lens); p.rect(hx + 5, hy + 6, 3, 1, INK); p.set(hx + 6, hy + 6, WHITE); p.set(hx + 8, hy + 4, skin) } else { p.rect(hx + 1, hy + 2, 3, 3, copper); p.rect(hx + 5, hy + 2, 2, 3, copper); p.rect(hx + 2, hy + 3, 1, 1, lens); p.rect(hx + 5, hy + 3, 1, 1, lens); p.rect(hx + 2, hy + 6, 4, 1, INK); p.set(hx + 2, hy + 6, WHITE); p.set(hx + 5, hy + 6, WHITE) }
    const [gx, gy] = side ? [m.hand[0] + 1, m.hand[1]] : [m.off[0], m.off[1]]; blade(p, [gx, gy], side ? 4 : -1, -7, STEEL, copper)
  } },

  /** Black-green and heavy as a hill, on its knuckles, with small red eyes. */
  forceOfNature: { w: 54, h: 48, body: 35, paint(p, view, step) {
    const cx = 27, foot = 46, hide = hex('#3f5440'), moss = hex('#86a05a'), dark = hex('#222e2a'), side = view === 'side', back = view === 'back', s = legs(step), y = foot - 22 + sink(step), eye = hex('#ff3a2a')
    const arm = (x0: number, y0: number, x1: number, lift: number, f: RGB) => { p.line(x0, y0, x1, y0 + 11, f, 7); p.line(x1, y0 + 10, x1 + 1, foot - 5 - lift, f, 8); orb(p, x1 + 4.5, foot - 3 - lift, 5.4, 3.4, f) }
    if (side) {
      arm(cx + 9, y - 2, cx + 13 - s * 3, s > 0 ? 2 : 0, dark); p.line(cx - 10, y + 6, cx - 10 - s * 3, foot - 4, dark, 7)
      orb(p, cx - 6, y + 6, 11, 10, hide); orb(p, cx + 2, y, 14.5, 12, hide)
      p.line(cx - 12, y + 10, cx - 12 + s * 3, foot - 3, hide, 7); p.rect(cx - 13 + s * 3, foot - 2, 10, 3, dark)
    } else { for (const d of [-1, 1]) p.rect(cx + d * 6 - 4, y + 10, 8, foot - y - 10 - (d === s ? 2 : 0), d < 0 ? hide : dark); orb(p, cx, y + 5, 12, 11, hide); orb(p, cx, y - 1, 16.5, 11, hide) }
    for (const [u, v, w] of side ? [[-8, -4, 6], [-2, -9, 9], [5, -9, 5], [-12, 2, 4]] : [[-11, -7, 6], [-3, -10, 8], [7, -7, 5], [-13, -2, 3]]) { p.rect(cx + u, y + v, w, 2, moss); p.rect(cx + u + 1, y + v + 2, w - 3, 1, lit(moss, 0.75)) }
    if (side) arm(cx + 3, y - 1, cx + 6 + s * 3, s < 0 ? 2 : 0, lit(hide, 1.08)); else { arm(cx - 17, y - 3, cx - 21, s > 0 ? 2 : 0, lit(hide, 1.08)); arm(cx + 10, y - 3, cx + 13, s < 0 ? 2 : 0, lit(hide, 0.8)) }
    // Roots that have come up with it.
    for (const [u, d] of [[-14, -1], [12, 1]]) p.line(cx + u, foot - 1, cx + u + d * 5, foot - 5, hex('#5a4030'), 1)
    const hx = cx + (side ? 13 : 0), hy = y - (back ? 9 : 6)
    orb(p, hx, hy, 7, 7.6, hide); p.rect(hx - 4, hy - 7, 7, 1, moss)
    if (back) return
    p.rect(side ? hx : hx - 5, hy - 2, side ? 7 : 11, 2, dark); if (side) p.rect(hx + 3, hy - 1, 3, 1, eye); else { p.rect(hx - 4, hy - 1, 3, 1, eye); p.rect(hx + 2, hy - 1, 3, 1, eye) }
    p.rect(side ? hx + 1 : hx - 3, hy + 3, side ? 6 : 7, 3, lit(hide, 0.75)); p.rect(side ? hx + 2 : hx - 3, hy + 4, side ? 5 : 7, 1, INK)
  } },

  /** A great green serpent, banded beneath, with orange frills and a jaw full of teeth. */
  crawWurm: { w: 70, h: 42, body: 31, paint(p, view, step) {
    const scale = hex('#3f9a7c'), band = hex('#c9cf6a'), dark = hex('#25594e'), frill = hex('#e8743c'), foot = 40, t = step * 1.57
    const seg = (x: number, y: number, r: number, i: number, face = 0) => { orb(p, x, y, r, r, i % 3 === 0 ? lit(scale, 0.85) : scale); p.ellipse(x + face * r * 0.3, y + r * 0.45, r * 0.7, r * 0.45, i % 2 ? band : lit(band, 0.75)); p.rect(x - 0.5, y - r - 1, 1, 2, dark) }
    if (view === 'side') {
      for (let i = 0; i < 26; i++) { const k = i / 25, r = 2 + k * 5.6, x = 4 + k * 40, y = foot - r - Math.max(0, Math.sin(k * 9.5 - t)) * 8 * (0.35 + k * 0.65); seg(x, y, r, i) }
      for (let i = 0; i < 9; i++) { const k = i / 8; seg(44 + Math.sin(k * 2.2) * 8, foot - 8 - k * 15, 7.4 - k * 1.6, i, 0.8) }
      const hx = 52, hy = 14 + sink(step)
      for (let i = 0; i < 4; i++) p.line(hx - 3, hy - 3 + i * 2, hx - 12 + i, hy - 9 + i * 4, i % 2 ? frill : scale, 2); p.poly([[hx - 4, hy], [hx - 11, hy + 1], [hx - 3, hy + 6]], frill)
      p.poly([[hx - 5, hy - 6], [hx + 4, hy - 7], [hx + 15, hy - 1], [hx + 15, hy + 1], [hx + 4, hy + 3], [hx - 4, hy + 5]], scale); p.rect(hx - 3, hy - 6, 7, 1, lit(scale, 1.3)); p.poly([[hx + 1, hy + 3], [hx + 14, hy + 1], [hx + 10, hy + 6], [hx + 2, hy + 8]], hex('#9c2436')); p.poly([[hx - 3, hy + 6], [hx + 3, hy + 7], [hx + 12, hy + 8], [hx + 10, hy + 10], [hx - 2, hy + 10]], dark)
      for (const u of [4, 7, 10, 13]) p.rect(hx + u, hy + 2, 1, 2, WHITE); for (const u of [5, 8]) p.rect(hx + u, hy + 6, 1, 1, WHITE); p.line(hx + 8, hy + 5, hx + 16, hy + 7 + (step % 2), hex('#ff6a7a')); p.rect(hx + 3, hy - 4, 3, 2, FLAME); p.set(hx + 4, hy - 4, INK); p.set(hx + 13, hy - 1, INK)
      return
    }
    const cx = 35, back = view === 'back', sway = Math.sin(t) * 3
    const coil = () => { for (let i = 0; i < 20; i++) { const k = i / 19; seg(cx + Math.cos(k * 5.6 + 0.6) * (18 - k * 4) + sway * k, foot - 5 - Math.sin(k * 5.6 + 0.6) * 3 - k * 3, 2.6 + k * 3.8, i) } }
    if (!back) coil()
    for (let i = 0; i < 9; i++) { const k = i / 8; seg(cx + Math.sin(k * 3 + t * 0.5) * 3, foot - 9 - k * 14, 8 - k * 1.4, i) } if (back) coil()
    const hx = cx + Math.sin(3 + t * 0.5) * 3, hy = 13
    for (const d of [-1, 1]) { for (let i = 0; i < 3; i++) p.line(hx + d * 4, hy - 2 + i * 2, hx + d * (12 - i), hy - 7 + i * 5, i % 2 ? frill : scale, 2); p.poly([[hx + d * 4, hy - 1], [hx + d * 11, hy + 1], [hx + d * 4, hy + 5]], frill) }
    orb(p, hx, hy, 7, 6.4, scale); if (back) { for (const v of [-5, -1, 3]) p.rect(hx - 0.5, hy + v, 1, 3, dark); return }
    p.rect(hx - 5, hy + 2, 10, 4, scale); p.poly([[hx - 5, hy + 5], [hx + 5, hy + 5], [hx + 3, hy + 11], [hx - 3, hy + 11]], hex('#9c2436')); for (const u of [-5, -2, 1, 4]) p.rect(hx + u, hy + 5, 1, 2, WHITE); p.rect(hx - 5, hy - 2, 3, 2, FLAME); p.rect(hx + 2, hy - 2, 3, 2, FLAME); p.set(hx - 4, hy - 2, INK); p.set(hx + 3, hy - 2, INK); p.line(hx, hy + 9, hx + (step % 2), hy + 14, hex('#ff6a7a')); p.set(hx - 2, hy + 3, INK); p.set(hx + 1, hy + 3, INK)
  } },

  /** Brown, and mostly legs, each as tall as a gate. */
  giantSpider: { w: 58, h: 38, body: 29, paint(p, view, step) {
    const cx = 29, foot = 36, brown = hex('#7a5238'), dark = hex('#4a3024'), pale = hex('#a87a54'), side = view === 'side', back = view === 'back', s = legs(step), y = foot - 14 + sink(step)
    const leg = (i: number, d: number, near: boolean) => {
      const lift = (i + (d > 0 ? 1 : 0)) % 2 === (s > 0 ? 0 : 1) && s ? 3 : 0, out = [25, 20, 12, 23][i], knee = [17, 12, 7, 14][i], kh = [10, 15, 16, 6][i], f = near ? brown : dark
      const kx = cx + d * knee, ky = y - kh - lift; p.line(cx + d * 3, y, kx, ky, f, 2); p.line(kx, ky, cx + d * out + (lift ? d : 0), foot - lift, near ? pale : brown, 2); p.rect(kx, ky - 1, 2, 2, lit(f, 1.3))
    }
    for (let i = 0; i < 4; i++) for (const d of [-1, 1]) if (i > 1) leg(i, d, false)
    const abdomen = () => { orb(p, side ? cx - 9 : cx, side ? y - 4 : back ? y - 1 : y - 6, side ? 9.5 : 8.5, back ? 8 : 7, brown); for (const [u, v] of [[-3, -3], [2, -4], [-1, 0], [3, 1]]) p.rect((side ? cx - 9 : cx) + u, (side ? y - 4 : back ? y - 1 : y - 6) + v, 2, 1, dark) }
    if (!back) abdomen()
    orb(p, side ? cx + 3 : cx, y + (back ? -5 : 1), 6, 5, lit(brown, 0.9)); if (back) abdomen()
    for (let i = 0; i < 2; i++) for (const d of [-1, 1]) leg(i, d, true)
    if (back) return
    const hx = side ? cx + 9 : cx, hy = y + 2; orb(p, hx, hy, 4.2, 3.8, brown); const eye = hex('#ff5038')
    for (const u of side ? [1, 3] : [-3, -1, 1, 3]) { p.set(hx + u - (side ? 0 : 0.5), hy - 1, eye); if (Math.abs(u) === 1) p.set(hx + u - (side ? 0 : 0.5), hy - 3, eye) }
    for (const d of side ? [1] : [-1, 1]) { p.line(hx + d * 2, hy + 3, hx + d * (side ? 4 : 2), hy + 6, dark, 2); p.set(hx + d * (side ? 4 : 2), hy + 7, WHITE) }
  } },

  /** Brown, broad, high in the shoulder. */
  grizzlyBears: { w: 38, h: 30, body: 25, paint(p, view, step) {
    const cx = view === 'side' ? 16 : 19, foot = 28, coat = hex('#7a4f36'), tan = hex('#b58a62'), dark = hex('#4a2f24')
    const b = paws(p, view, step, { cx, foot, coat, long: 12, deep: 7.4, leg: 6, thick: 5, claw: dark })
    if (view === 'side') { orb(p, cx + 5, foot - 14 + sink(step), 7, 6, coat); p.rect(cx - 13, foot - 12, 2, 3, coat); for (let i = 0; i < 9; i++) p.rect(cx - 9 + i * 2, foot - 15 + ((i * 5) % 7), 1, 2, i % 2 ? dark : lit(coat, 1.25)) }
    const x = b.x + (view === 'side' ? 2 : 0), y = b.y - (view === 'side' ? 0 : 2)
    p.rect(x - 5, y - 7, 3, 3, coat); p.rect(x + 2, y - 7, 3, 3, lit(coat, 0.8)); p.set(x - 4, y - 6, tan); p.set(x + 3, y - 6, tan); orb(p, x, y, 5.8, 5.6, coat)
    if (view === 'back') { p.rect(cx - 1, foot - 9, 3, 3, dark); return }
    const mx = view === 'side' ? x + 4 : x; p.rect(mx - (view === 'side' ? 0 : 3), y, view === 'side' ? 5 : 6, 4, tan); p.rect(mx + (view === 'side' ? 3 : -1), y, 2, 2, INK); p.rect(mx - (view === 'side' ? -1 : 2), y + 3, view === 'side' ? 3 : 4, 1, dark)
    if (view === 'side') p.rect(x + 2, y - 2, 1, 2, INK); else { p.rect(x - 3, y - 2, 1, 2, INK); p.rect(x + 2, y - 2, 1, 2, INK) }
  } },

  // ---- Artifacts ----

  /** A siege wagon that nobody pulls: a roaring head at the prow, red banners, spikes, and wheels taller than people. */
  juggernaut: { w: 66, h: 54, body: 39, paint(p, view, step) {
    const wood = hex('#b58f5e'), dark = hex('#6b4c30'), red = hex('#c22c34'), skin = hex('#dcaa74'), foot = 52, j = sink(step), turn = step * 0.39
    const boards: Fill = (x, y) => (y % 5 === 0 ? dark : (x + (y / 5 | 0) * 7) % 17 === 0 ? dark : y % 5 === 1 ? lit(wood, 1.15) : wood)
    const wheel = (x: number, r: number, f = 1) => { p.ellipse(x, foot - r, r, r, lit(dark, f)); p.ellipse(x, foot - r, r - 1.5, r - 1.5, lit(wood, f * 0.95)); for (let i = 0; i < 4; i++) { const a = turn + i * 0.785; p.line(x - Math.cos(a) * (r - 2), foot - r - Math.sin(a) * (r - 2), x + Math.cos(a) * (r - 2), foot - r + Math.sin(a) * (r - 2), lit(dark, f)) } orb(p, x, foot - r, 2.6, 2.6, IRON) }
    const flag = (x: number, y: number) => { p.line(x, y, x, y - 9, dark); p.poly([[x + 1, y - 9], [x - 7, y - 7 + j], [x + 1, y - 4]], red) }
    const banner = (x: number, y: number, w: number) => { p.rect(x, y, w, 9, slab(red, x, w)); p.rect(x, y, w, 1, GOLD); p.line(x + 1, y + 2, x + w / 2, y + 7, INK, 1); p.line(x + w - 2, y + 2, x + w / 2, y + 7, INK, 1) }
    if (view === 'side') {
      wheel(20, 9, 0.75); wheel(46, 9, 0.75); p.rect(6, 19 + j, 40, 23, boards); p.rect(5, 17 + j, 42, 3, dark); for (let x = 7; x < 45; x += 6) p.rect(x, 14 + j, 3, 3, wood); banner(12, 21 + j, 9); banner(26, 21 + j, 9); flag(10, 14 + j); flag(26, 14 + j); flag(41, 14 + j)
      p.rect(4, 38 + j, 54, 4, dark); for (const y of [36, 40]) p.poly([[55, y - 2 + (y - 38) + j], [66, y + (y - 38) * 2 + j], [55, y + 2 + (y - 38) + j]], STEEL); wheel(14, 11); wheel(40, 11)
      const hx = 50, hy = 25 + j; orb(p, hx, hy, 9.5, 11, skin); p.poly([[hx - 9, hy - 5], [hx - 7, hy - 12], [hx + 3, hy - 13], [hx + 9, hy - 6]], red); p.line(hx - 8, hy - 6, hx + 9, hy - 6, lit(red, 0.7), 1); p.rect(hx + 3, hy - 4, 5, 2, INK); p.set(hx + 6, hy - 4, FLAME); p.rect(hx + 8, hy - 2, 3, 4, lit(skin, 0.85)); p.poly([[hx + 1, hy + 3], [hx + 10, hy + 2], [hx + 8, hy + 9], [hx + 2, hy + 8]], hex('#4a1420')); for (const u of [2, 5, 8]) { p.rect(hx + u, hy + 3, 2, 2, WHITE); p.rect(hx + u - 0.5, hy + 7, 1, 2, WHITE) }
      return
    }
    const cx = 33, back = view === 'back'
    for (const d of [-1, 1]) { p.rect(cx + d * 21 - 3, foot - 23, 6, 24, lit(dark, d < 0 ? 1.1 : 0.8)); for (let y = foot - 22 + (step % 4); y < foot; y += 5) p.rect(cx + d * 21 - 3, y, 6, 2, lit(wood, 0.8)); p.rect(cx + d * 24 - 1, foot - 13, 3, 3, IRON) }
    p.rect(cx - 17, 17 + j, 34, 27, boards); p.rect(cx - 18, 15 + j, 36, 3, dark); for (let x = cx - 16; x < cx + 14; x += 6) p.rect(x, 12 + j, 3, 3, wood); flag(cx - 14, 12 + j); flag(cx + 15, 12 + j)
    if (back) { banner(cx - 13, 21 + j, 10); banner(cx + 4, 21 + j, 10); p.rect(cx - 17, 38 + j, 34, 4, dark); return }
    const hy = 25 + j; orb(p, cx, hy, 11, 12, skin); p.poly([[cx - 11, hy - 5], [cx - 8, hy - 13], [cx + 8, hy - 13], [cx + 11, hy - 5]], red); p.rect(cx - 10, hy - 6, 20, 1, lit(red, 0.7)); p.rect(cx - 7, hy - 4, 5, 2, INK); p.rect(cx + 2, hy - 4, 5, 2, INK); p.set(cx - 5, hy - 4, FLAME); p.set(cx + 4, hy - 4, FLAME); p.rect(cx - 2, hy - 2, 4, 4, lit(skin, 0.82)); p.rect(cx - 7, hy + 3, 14, 7, hex('#4a1420')); for (let u = -7; u < 6; u += 3) { p.rect(cx + u, hy + 3, 2, 3, WHITE); p.rect(cx + u + 1, hy + 8, 2, 2, WHITE) }
    p.rect(cx - 19, 39 + j, 38, 4, dark); for (const u of [-15, -5, 5, 15]) p.poly([[cx + u - 2, 40 + j], [cx + u, 48 + j], [cx + u + 2, 40 + j]], STEEL)
  } },

  /** All plates and angles, wound up and running down. */
  clockworkBeast: { w: 48, h: 42, body: 30, paint(p, view, step) {
    const cx = view === 'side' ? 21 : 24, foot = 40, steel = hex('#a9adb0'), cream = hex('#d8cbb0'), rust = hex('#a8482c'), dark = hex('#4a3834'), s = legs(step), y = foot - 17 + sink(step), side = view === 'side', back = view === 'back'
    const cog = (x: number, yy: number, r: number) => { for (let i = 0; i < 8; i++) { const a = i * 0.785 + step * 0.39; p.rect(x + Math.cos(a) * r - 0.5, yy + Math.sin(a) * r - 0.5, 2, 2, hex('#c9963e')) } p.ellipse(x + 0.5, yy + 0.5, r, r, hex('#c9963e')); p.rect(x, yy, 2, 2, dark) }
    const limb = (x: number, d: number, f: number) => { const kx = x + d * 2, lift = d > 0 ? 2 : 0; p.line(x, y + 3, kx + 2, foot - 8 - lift, lit(rust, f), 3); p.line(kx + 2, foot - 8 - lift, kx, foot - 2 - lift, lit(steel, f), 3); p.poly([[kx - 2, foot + 1 - lift], [kx + 1, foot - 3 - lift], [kx + 6, foot + 1 - lift]], lit(dark, f * 1.2)); p.rect(kx + 1, foot - 9 - lift, 3, 3, lit(hex('#c9963e'), f)) }
    if (side) {
      p.line(cx - 13, y - 3, cx - 18, y - 8 + s, steel, 2); p.line(cx - 18, y - 8 + s, cx - 20, y - 4 + s, rust, 2)
      limb(cx - 8, -s, 0.7); limb(cx + 9, s, 0.7)
      p.poly([[cx - 14, y - 5], [cx - 3, y - 9], [cx - 1, y + 5], [cx - 12, y + 6]], steel); p.poly([[cx - 14, y - 5], [cx - 3, y - 9], [cx - 8, y]], cream); p.poly([[cx - 3, y - 9], [cx + 8, y - 8], [cx + 6, y + 5], [cx - 1, y + 5]], rust); p.poly([[cx + 1, y - 9], [cx + 14, y - 11], [cx + 15, y + 1], [cx + 6, y + 6]], cream); p.poly([[cx + 6, y + 6], [cx + 15, y + 1], [cx + 10, y - 3]], steel)
      cog(cx + 1, y - 1, 3.6); limb(cx - 12, s, 1); limb(cx + 5, -s, 1)
      const hx = cx + 18, hy = y - 9; p.poly([[hx - 7, hy - 5], [hx + 1, hy - 8], [hx + 8, hy - 1], [hx + 7, hy + 4], [hx - 4, hy + 6]], steel); p.poly([[hx - 7, hy - 5], [hx + 1, hy - 8], [hx - 1, hy]], cream); p.poly([[hx - 1, hy], [hx + 8, hy - 1], [hx + 7, hy + 4]], lit(steel, 0.7)); p.rect(hx + 1, hy + 4, 7, 2, dark); for (const u of [2, 4, 6]) p.rect(hx + u, hy + 4, 1, 1, WHITE); p.rect(hx + 1, hy - 3, 3, 2, hex('#ffb03a')); p.line(hx - 4, hy - 6, hx - 7, hy - 11, rust, 2)
      return
    }
    limb(cx - 9, s, 1); limb(cx + 6, -s, 0.75)
    p.poly([[cx - 11, y - 4], [cx, y - 11], [cx + 11, y - 4], [cx + 8, y + 7], [cx - 8, y + 7]], steel); p.poly([[cx - 11, y - 4], [cx, y - 11], [cx - 1, y + 1]], cream); p.poly([[cx + 11, y - 4], [cx, y - 11], [cx + 1, y + 1]], rust); p.poly([[cx - 8, y + 7], [cx, y + 1], [cx + 8, y + 7]], lit(steel, 0.7))
    if (back) { cog(cx, y - 1, 3.4); p.line(cx, y + 3, cx + 2 + s, y + 12, rust, 2); p.rect(cx - 1, y - 16, 3, 7, IRON); p.rect(cx - 4, y - 18, 9, 3, hex('#c9963e')); return }
    const hy = y - 7; p.poly([[cx - 7, hy - 5], [cx, hy - 9], [cx + 7, hy - 5], [cx + 5, hy + 6], [cx - 5, hy + 6]], steel); p.poly([[cx - 7, hy - 5], [cx, hy - 9], [cx - 1, hy + 2]], cream); p.poly([[cx + 7, hy - 5], [cx + 1, hy + 2], [cx + 5, hy + 6]], lit(steel, 0.7)); p.rect(cx - 5, hy - 2, 3, 2, hex('#ffb03a')); p.rect(cx + 3, hy - 2, 3, 2, hex('#ffb03a')); p.rect(cx - 4, hy + 4, 9, 3, dark); for (const u of [-4, -1, 2]) p.rect(cx + u, hy + 4, 1, 2, WHITE); p.line(cx - 6, hy - 6, cx - 9, hy - 11, rust, 2); p.line(cx + 6, hy - 6, cx + 8, hy - 11, rust, 2)
  } },

  /** Black glass, blue in the light: a crown of spikes, a mask of gold, and eyes like lamps. */
  obsianusGolem: { w: 46, h: 48, body: 35, paint(p, view, step) {
    const cx = 23, foot = 46, stone = hex('#4a4a6e'), gleam = hex('#8f94c4'), s = legs(step), side = view === 'side', back = view === 'back', hip = foot - 11, top = hip - 15 + sink(step), w = side ? 16 : 24, l = cx - w / 2, mask = hex('#d9b23a')
    if (side) { p.rect(cx - 6 - s * 3, hip, 7, 11 - (s > 0 ? 1 : 0), lit(stone, 0.65)); p.rect(cx - 3 + s * 3, hip, 8, 11 - (s < 0 ? 1 : 0), slab(stone, cx - 3 + s * 3, 8)) } else { p.rect(cx - 10, hip, 9, 11 - (s > 0 ? 2 : 0), stone); p.rect(cx + 1, hip, 9, 11 - (s < 0 ? 2 : 0), lit(stone, 0.7)) }
    p.poly([[l, top + 2], [l + 3, top], [l + w - 3, top], [l + w, top + 2], [l + w - 5, hip + 1], [l + 5, hip + 1]], slab(stone, l, w)); p.rect(l + 4, top + 1, w * 0.35, 2, gleam); if (!side) { p.rect(cx, top + 4, 1, 9, lit(stone, 0.6)); p.rect(l + 4, top + 8, w - 8, 1, lit(stone, 0.6)); p.rect(l + 5, top + 4, 4, 1, gleam) }
    const arm = (x: number, a: number, f: number) => { orb(p, x + 3, top + 3, 4.4, 4, lit(stone, f)); p.rect(x, top + 4 + a, 6, 10, slab(lit(stone, f), x, 6)); p.rect(x - 1, top + 13 + a, 8, 6, slab(lit(stone, f * 1.1), x - 1, 8)); p.rect(x + 1, top + 5 + a, 1, 6, gleam) }
    if (side) arm(cx - 3, s, 1.1); else { arm(l - 4, s, 1.05); arm(l + w - 2, -s, 0.75) }
    const hx = cx + (side ? 3 : 0), hy = top - 6
    for (const [u, v] of side ? [[-6, -8], [-9, -4], [-2, -10], [3, -9]] : [[-9, -8], [-11, -2], [-4, -11], [4, -11], [9, -8], [11, -2]]) { p.line(hx + u * 0.4, hy + v * 0.3, hx + u, hy + v, lit(stone, u > 0 ? 0.85 : 1.15), 2); p.set(hx + u, hy + v - 1, gleam) }
    orb(p, hx, hy, 6.4, 7, stone); p.rect(hx - 3, hy - 6, 3, 1, gleam)
    if (back) return
    const hot = hex('#fff0a0'); if (side) { p.rect(hx + 1, hy - 1, 6, 3, mask); p.rect(hx + 3, hy, 3, 1, hot); p.rect(hx + 5, hy + 2, 2, 2, mask); p.rect(hx + 2, hy + 4, 5, 2, mask); p.rect(hx + 3, hy + 4, 4, 1, hex('#e2501e')) } else { p.rect(hx - 6, hy - 1, 5, 3, mask); p.rect(hx + 1, hy - 1, 5, 3, mask); p.rect(hx - 5, hy, 3, 1, hot); p.rect(hx + 2, hy, 3, 1, hot); p.rect(hx - 1, hy, 2, 4, mask); p.rect(hx - 4, hy + 4, 8, 2, mask); p.rect(hx - 3, hy + 4, 6, 1, hex('#e2501e')); p.rect(hx - 1, hy - 5, 2, 1, hex('#e2501e')) }
  } },

  /** A wall, and alive: eyes that open anywhere, one like a glass bowl, and far too many teeth. */
  livingWall: { w: 48, h: 46, body: 34, paint(p, view, step) {
    const cx = 24, foot = 44, flesh = hex('#d98a8c'), raw = hex('#b0454e'), pale = hex('#f3c4b8'), stone = hex('#8f8a94'), side = view === 'side', back = view === 'back', w = side ? 18 : 40, l = cx - w / 2, j = sink(step), top = 7 - (step === 1 || step === 3 ? 1 : 0)
    for (let i = 0; i < (side ? 3 : 6); i++) { const x = l + 3 + i * (w - 6) / (side ? 2 : 5); orb(p, x, foot - 2 - ((i + step) % 2 ? 2 : 0), 3.6, 3, raw) }
    p.rect(l, top, w, foot - top - 3, (x, y) => { const n = Math.sin(x * 0.55 + Math.sin(y * 0.4) * 2) + Math.sin(y * 0.62 + x * 0.2); return n > 1.05 ? pale : n < -0.95 ? raw : x > l + w * 0.8 ? lit(flesh, 0.78) : flesh })
    // What is left of the stones it was built with.
    for (let i = 0; i < w; i += 8) { p.rect(l + i, top - 5, 5, 6, slab(stone, l + i, 5)); p.rect(l + i, top - 5, 5, 1, lit(stone, 1.3)) } for (const [u, v, a] of [[0, 9, 5], [0, 25, 4], [w - 6, 5, 6], [w - 5, 19, 5], [w - 7, 31, 7]]) { p.rect(l + u, top + v, a, 5, slab(stone, l + u, a)); p.rect(l + u, top + v + 5, a, 1, raw) }
    if (back) { for (const [u, v] of [[10, 10], [22, 16], [14, 26]]) { p.rect(l + u, top + v, 7, 4, stone); p.rect(l + u, top + v + 4, 7, 1, raw) } return }
    const eye = (x: number, y: number, r: number, f: RGB) => { p.ellipse(x, y, r + 1, r + 0.6, raw); p.ellipse(x, y, r, r - 0.4, hex('#f6ead8')); p.ellipse(x + 0.5, y, r * 0.55, r * 0.6, f); p.rect(x, y - r * 0.4, 1, Math.max(1, r), INK) }
    if (side) { eye(cx + 4, top + 7, 3, hex('#c9a83a')); orb(p, cx + 1, top + 16, 5, 5.6, hex('#8fa9b4')); p.rect(cx - 1, top + 12, 3, 2, WHITE); p.rect(cx - 1, top + 25, 10, 8, hex('#5a1622')); for (let u = -1; u < 8; u += 3) { p.rect(cx + u, top + 25, 2, 3, WHITE); p.rect(cx + u + 1, top + 31, 2, 2, WHITE) } return }
    orb(p, cx - 2, top + 11, 8, 8.4, hex('#7f9caa')); p.ellipse(cx, top + 12, 4.4, 5, hex('#c9b49a')); p.rect(cx - 6, top + 5, 4, 3, WHITE); p.rect(cx - 7, top + 8, 2, 2, WHITE); p.line(cx - 6, top + 14, cx + 4, top + 7, hex('#dfeaf0'))
    eye(cx + 11, top + 9, 3.6, hex('#c9a83a')); eye(cx + 9, top + 20, 2, hex('#7aa04a')); eye(cx - 13, top + 6, 2, hex('#c9a83a'))
    p.poly([[cx - 15, top + 22], [cx - 2, top + 21], [cx + 5, top + 24], [cx + 3, top + 33], [cx - 13, top + 34]], hex('#5a1622')); for (let u = -14; u < 3; u += 4) { p.poly([[cx + u, top + 21], [cx + u + 3.5, top + 21], [cx + u + 2, top + 26 + j]], WHITE); p.poly([[cx + u + 1, top + 34], [cx + u + 4, top + 34], [cx + u + 2.5, top + 30]], hex('#f3e6d2')) }
  } },

  /** Carved sitting down, and sitting still when it moves: it goes in short heavy hops. */
  jadeStatue: { w: 32, h: 42, body: 30, paint(p, view, step) {
    const cx = 16, jade = hex('#3fa583'), deep = hex('#1f6655'), gleam = hex('#93e0bd'), foot = 40 - (step % 2 ? 2 : 0), side = view === 'side', back = view === 'back'
    p.rect(cx - (side ? 9 : 11), foot - 2, side ? 19 : 22, 3, slab(deep, cx - 11, 22))
    if (side) { orb(p, cx - 1, foot - 11, 8, 9.5, jade); orb(p, cx + 4, foot - 5, 7, 4.6, jade); p.rect(cx + 7, foot - 4, 5, 3, deep); p.rect(cx - 2, foot - 13, 9, 4, lit(jade, 1.12)); p.rect(cx + 6, foot - 13, 3, 4, jade); p.rect(cx - 2, foot - 9, 9, 1, deep) }
    else {
      orb(p, cx, foot - 11, 10, 9, jade)
      if (!back) { orb(p, cx - 6, foot - 5, 5.6, 4.6, jade); orb(p, cx + 6, foot - 5, 5.6, 4.6, lit(jade, 0.85)); p.rect(cx - 9, foot - 14, 4, 7, lit(jade, 1.12)); p.rect(cx + 6, foot - 14, 4, 7, lit(jade, 0.8)); p.rect(cx - 6, foot - 11, 12, 4, lit(jade, 1.08)); p.rect(cx - 6, foot - 7, 12, 1, deep); p.rect(cx, foot - 11, 1, 4, deep); p.rect(cx - 10, foot - 2, 7, 2, deep); p.rect(cx + 4, foot - 2, 7, 2, deep) } else { p.rect(cx, foot - 17, 1, 12, deep); p.rect(cx - 7, foot - 8, 14, 1, deep) }
    }
    p.rect(cx - 7, foot - 20, side ? 12 : 14, 3, slab(deep, cx - 7, 14))
    const hx = cx + (side ? 1 : 0), hy = foot - 25; p.rect(hx - 6, hy - 6, 12, 12, slab(jade, hx - 6, 12)); p.rect(hx - 5, hy + 6, 10, 1, jade)
    // The band about the brow, carved like feathers.
    p.rect(hx - 7, hy - 9, 14, 5, slab(jade, hx - 7, 14)); for (let u = -7; u < 7; u += 2) p.rect(hx + u, hy - 9, 1, 4, deep); p.rect(hx - 7, hy - 5, 14, 1, deep); p.rect(hx - 7, hy - 10, 13, 1, gleam)
    p.rect(hx - 7, hy - 3, 2, 7, deep); if (!side) p.rect(hx + 5, hy - 3, 2, 7, deep)
    if (back) { p.rect(hx - 4, hy - 3, 9, 9, lit(jade, 0.8)); for (let u = -4; u < 5; u += 2) p.rect(hx + u, hy - 3, 1, 9, deep); return }
    if (side) { p.rect(hx + 2, hy - 2, 3, 2, deep); p.set(hx + 3, hy - 2, gleam); p.rect(hx + 6, hy - 1, 2, 3, jade); p.rect(hx + 2, hy + 3, 5, 2, deep); p.rect(hx + 3, hy + 3, 3, 1, gleam) } else { p.rect(hx - 5, hy - 2, 4, 2, deep); p.rect(hx + 1, hy - 2, 4, 2, deep); p.rect(hx - 4, hy - 2, 1, 1, gleam); p.rect(hx + 2, hy - 2, 1, 1, gleam); p.rect(hx - 1, hy - 1, 3, 3, lit(jade, 1.2)); p.rect(hx - 3, hy + 3, 7, 2, deep); p.rect(hx - 2, hy + 3, 5, 1, gleam) }
  } },
} satisfies Record<string, Beast>

export type BeastLook = keyof typeof BEASTS
/** The size of a mob's picture, and how much of the world one of its pixels takes up, for one of size 1: a person's is 1. */
export const frameOf = (look: string): { w: number; h: number; k: number } => { const b = beastOf(look); return b ? { w: b.w, h: b.h, k: PERSON / b.body } : { w: 20, h: PERSON, k: 1 } }
/** How high over its feet the top of its picture comes, for one of size 1. */
export const heightOf = (look: string): number => { const f = frameOf(look); return (f.h / 16) * 1.15 * f.k }
export const beastOf = (look: string): Beast | null => (BEASTS as Record<string, Beast>)[look] ?? null

/** One picture of one of them, with its outline. */
export function paintBeast(look: BeastLook, view: BeastView, step: number): Pixels {
  const b: Beast = BEASTS[look], p = new Pixels(b.w, b.h)
  b.paint(p, view, step)
  p.outline()
  b.spark?.(p, view, step)
  return p
}
