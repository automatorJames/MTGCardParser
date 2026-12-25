import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, type BeastView, EMBER, FLAME, GOLD, INK, IRON, legs, orb, sink, slab, STEEL, WHITE, WOOD } from './tools.ts'

// The robbers of the night, all our own. Besides the four steps of the walk each has poses for its one move, asked for as further steps:
// paint(p, view, POSE.windup), and so on. POSE.hidden is only the signpost's: what it looks like to someone who isn't near yet.
// The poses are single pictures; a shake, a slide or a leap is for whoever moves the sprite.

export const POSE = { windup: 4, strike: 5, dizzy: 6, hidden: 7 } as const

type Pt = [number, number]

/** What goes with this step: the walk's four, then winding up, striking, dizzy, hidden. */
const by = <T>(step: number, ...of: T[]): T => of[step] ?? of[0]
/** The left edges of two things so wide, as far to either side of a middle. */
const pair = (x: number, off: number, wide: number) => [x - off - wide, x + off]
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = (-(y1 - y0) / n) * wide / 2, v = ((x1 - x0) / n) * wide / 2
  p.poly([[x0 + u, y0 + v], [x1 + u, y1 + v], [x1 - u, y1 - v], [x0 - u, y0 - v]], f)
}
/** A limb through several joints, round at each. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill) => at.forEach((a, i) => { p.ellipse(a[0], a[1], wide / 2, wide / 2, f); if (i) bar(p, at[i - 1], a, wide, f) })
/** Something that bends from one end to the other and may thin: a tail, a wisp. */
const bend = (p: Pixels, [a, b, c]: [Pt, Pt, Pt], r0: number, r1: number, f: (i: number) => RGB) => {
  const n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1]) + Math.hypot(c[0] - b[0], c[1] - b[1]))
  for (let i = 0; i <= n; i++) { const t = i / n, u = 1 - t, r = r0 + (r1 - r0) * t; p.ellipse(u * u * a[0] + 2 * u * t * b[0] + t * t * c[0], u * u * a[1] + 2 * u * t * b[1] + t * t * c[1], r, r, f(i)) }
}
/** Something in front of what is painted already, with a dark edge where the two meet. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Small letters, three by five, a string of fifteen bits each. */
const LETTERS: Record<string, string> = { T: '111010010010010', O: '111101101101111', W: '101101111111101', N: '110101101101101', S: '111100111001111', A: '010101111101101', F: '111100110100100', E: '111100110100111', Y: '101101010010010', U: '101101101101111', H: '101101111101101', '!': '010010010000010' }
const letters = (p: Pixels, x: number, y: number, text: string, f: RGB) => [...text].forEach((c, i) => [...LETTERS[c]].forEach((b, k) => { if (b === '1') p.set(x + i * 4 + (k % 3), y + Math.floor(k / 3), f) }))
/** An eye that has given up. */
const cross = (p: Pixels, x: number, y: number, f: RGB) => { for (const [u, v] of [[0, 0], [2, 0], [1, 1], [0, 2], [2, 2]]) p.set(x + u, y + v, f) }
/** What goes round a head that has been hit. */
const stars = (p: Pixels, x: number, y: number, r: number) => { for (const [a, big] of [[0.4, 1], [2.3, 0], [3.6, 1], [5.4, 0]]) { const u = Math.round(x + Math.cos(a) * r), v = Math.round(y + Math.sin(a) * r * 0.35); p.set(u, v, WHITE); if (big) for (const [i, j] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) p.set(u + i, v + j, FLAME); else p.set(u + 1, v, FLAME) } }

const FUR = hex('#9a97a6'), MASK = hex('#34303f'), CHEEK = hex('#efeae0'), TAN = hex('#cda468'), DARK = hex('#241c2c'), SHINE = hex('#ffe86a')
const MIST = hex('#d9edf7'), SUIT = hex('#6474b4'), HAT = hex('#47426f'), ROSE = hex('#e0708e'), MUST = hex('#4f5f9a')
const POST = hex('#a87848'), BOARD = hex('#dcb97e'), GRASS = hex('#6fa04a'), LURK = hex('#c8f25a')
const SLUG = hex('#d9a5c4'), SAFE = hex('#7d92b8'), BRASS = hex('#d9a840')
const FLUFF = hex('#efe2c6'), WING = hex('#a884ba'), LEATHER = hex('#94603a'), LENS = hex('#8ff0ee')
const SHAG = hex('#7d64b8'), OAK = hex('#a8663c'), DRAPE = hex('#b8475a'), LINEN = hex('#f3eee2')
const MOON = hex('#f7e08e'), NIGHT = hex('#4a5aa0'), DIM = hex('#7f88c0')
const CAT = hex('#5b5a86'), MOUSE = hex('#c9b49c'), COAT = hex('#cf4545')
const OWL = hex('#a37c58'), DOWN = hex('#ecd9b4'), SHAWL = hex('#3f9488'), AMBER = hex('#ffb52e')
const WAX = hex('#f6ead0')

const edgeDust = hex('#cfa8da')
/** How far a scarf has blown. */
const s2 = (step: number) => by(step, 0, 1, 2, 1, -1, 2, 0)

type Mood = 'sly' | 'wide' | 'dizzy'
/** A raccoon's head, sixteen across. */
function raccoon(p: Pixels, x: number, y: number, view: BeastView, mood: Mood, ears = true) {
  const side = view === 'side'
  if (ears) for (const e of side ? [-3, 3] : [-6, 6]) { p.poly([[x + e - 3, y - 2], [x + e + (side ? -1 : e / 6), y - 10], [x + e + 3, y - 2]], FUR); if (view !== 'back') p.rect(x + e - 1, y - 6, 2, 3, CHEEK) }
  orb(p, x, y, 8, 6.4, FUR)
  if (view === 'back') { p.rect(x - 1, y - 5, 2, 9, lit(FUR, 0.72)); return }
  const eye = (u: number, v: number) => { if (mood === 'dizzy') cross(p, u - 0, v - 1, CHEEK); else if (mood === 'wide') { p.rect(u - 1, v - 1, 4, 4, SHINE); p.rect(u, v, 2, 2, INK) } else { p.rect(u, v, 2, 2, SHINE); p.set(u + 1, v + 1, INK) } }
  if (side) {
    p.ellipse(x + 2, y + 3, 5, 3, CHEEK); p.ellipse(x + 8, y + 2, 4.4, 2.8, CHEEK); p.rect(x + 10, y, 3, 2, INK); p.ellipse(x + 3.5, y - 0.5, 4.4, 2.6, MASK); p.rect(x + 1, y - 4, 5, 1, CHEEK); eye(x + 4, y - 1); p.line(x + 6, y + 4, x + 10, y + 4, MASK)
  } else {
    for (const u of pair(x, 2, 6)) { p.ellipse(u + 3, y + 2.5, 3.6, 2.8, CHEEK); p.ellipse(u + 2.6 + (u < x ? 0 : 0.8), y - 0.5, 3.4, 2.6, MASK) }
    for (const u of pair(x, 2, 4)) p.rect(u, y - 4, 4, 1, CHEEK)
    p.rect(x - 1, y - 5, 2, 5, lit(FUR, 0.72)); p.ellipse(x, y + 3, 3.4, 2.8, CHEEK); p.rect(x - 1.5, y + 1, 3, 2, INK); p.set(x - 1, y + 4, MASK); p.set(x, y + 4, MASK)
    if (mood === 'dizzy') { cross(p, x - 6, y - 2, CHEEK); cross(p, x + 3, y - 2, CHEEK) } else for (const u of pair(x, 3, 2)) eye(u, y - 1)
  }
}
const ringed = (p: Pixels, at: [Pt, Pt, Pt], r: number) => bend(p, at, r * 0.7, r, i => (Math.floor(i / 3) % 2 ? MASK : FUR))
const fedora = (p: Pixels, x: number, y: number) => { const f = hex('#7a5a4a'); p.poly([[x - 7, y], [x - 6, y - 7], [x - 2, y - 8], [x, y - 7], [x + 2, y - 8], [x + 6, y - 7], [x + 7, y]], slab(f, x - 7, 14)); p.rect(x - 7, y - 2, 14, 2, DARK); p.rect(x - 11, y, 22, 2, lit(f, 1.15)); p.rect(x - 10, y + 2, 20, 1, lit(f, 0.65)) }
const paw = (p: Pixels, x: number, y: number) => { p.ellipse(x, y, 2.6, 2.4, MASK) }

/** The bedside lantern most of them carry: a brass cage with light in it. */
const lantern = (p: Pixels, x: number, y: number) => { p.rect(x - 1, y, 2, 1, BRASS); p.rect(x - 2, y + 1, 4, 1, BRASS); p.rect(x - 3, y + 2, 6, 5, hex('#fff0a0')); p.rect(x - 1, y + 3, 2, 3, WHITE); p.rect(x - 3, y + 2, 1, 5, BRASS); p.rect(x + 2, y + 2, 1, 5, lit(BRASS, 0.7)); p.rect(x - 3, y + 7, 6, 1, lit(BRASS, 0.8)) }

export const ROBBERS = {
  /** Three raccoons on one another's shoulders in one trench coat, a fedora on top, eyes between the buttons, and tails where no man has any. */
  underwoods: { w: 92, h: 66, body: 31, glow: 0.08, paint(p, view, step) {
    const cx = 46, foot = 64, s = legs(step), d = sink(step), side = view === 'side', back = view === 'back', wind = step === POSE.windup, lo = lit(TAN, 0.66), hi = lit(TAN, 1.2)
    const shoe = (x: number, lift: number) => { p.rect(x + 1, foot - 7 - lift, 3, 5, FUR); p.rect(x, foot - 2 - lift, side ? 6 : 5, 3, MASK) }
    if (step === POSE.dizzy) {
      // A heap, with the hat on the wrong one.
      ringed(p, [[cx + 16, 58], [cx + 28, 60], [cx + 27, 46]], 3); ringed(p, [[cx - 17, 58], [cx - 29, 62], [cx - 30, 52]], 3)
      p.poly([[cx - 22, foot], [cx - 18, 50], [cx - 6, 40], [cx + 8, 40], [cx + 19, 50], [cx + 23, foot]], slab(TAN, cx - 22, 45)); p.line(cx - 8, 46, cx - 14, 63, lo); p.line(cx + 4, 47, cx + 8, 63, lo); p.rect(cx - 19, 55, 38, 2, hex('#8f6236'))
      before(p, q => raccoon(q, cx + 1, 38, view, 'dizzy')); before(p, q => raccoon(q, cx + 14, 55, view, 'dizzy')); before(p, q => { raccoon(q, cx - 13, 54, view, 'dizzy', false); fedora(q, cx - 14, 48) })
      before(p, q => { q.rect(cx - 2, 56, 3, 6, FUR); q.rect(cx - 3, 53, 5, 3, MASK); paw(q, cx + 26, 62) })
      return
    }
    if (step === POSE.strike) {
      if (side) {
        // Timber: they still have hold of one another's ankles.
        const b = cx - 18; shoe(b - 6, 0); shoe(b, 0); ringed(p, [[b - 6, 50], [b - 18, 50], [b - 20, 38]], 3)
        p.poly([[b - 9, 58], [b - 8, 42], [b + 4, 30], [b + 24, 25], [b + 38, 30], [b + 44, 44], [b + 30, 46], [b + 14, 50], [b + 4, 58]], (x, y) => ((x * 0.6 + y) % 11 < 2 ? lo : y < 34 ? hi : TAN)); p.poly([[b + 2, 34], [b - 12, 26], [b - 16, 34], [b - 6, 42]], lo)
        before(p, q => raccoon(q, b + 4, 50, view, 'wide')); before(p, q => raccoon(q, b + 22, 40, view, 'wide'))
        before(p, q => { limb(q, [[b + 36, 36], [b + 48, 48], [b + 56, 50]], 5, TAN); limb(q, [[b + 34, 40], [b + 44, 55], [b + 53, 57]], 5, lo); paw(q, b + 59, 50); paw(q, b + 56, 58) })
        before(p, q => raccoon(q, b + 45, 41, view, 'wide')); fedora(p, b + 34, 16)
        return
      }
      shoe(cx - 7, 0); shoe(cx + 2, 0)
      if (back) { ringed(p, [[cx + 8, 50], [cx + 20, 50], [cx + 20, 40]], 3); fedora(p, cx, 30); limb(p, [[cx - 9, 42], [cx - 19, 34]], 5, TAN); limb(p, [[cx + 9, 42], [cx + 19, 34]], 5, lo); paw(p, cx - 21, 32); paw(p, cx + 21, 32); p.poly([[cx - 10, 36], [cx + 10, 36], [cx + 17, 58], [cx - 17, 58]], slab(TAN, cx - 17, 34)); p.line(cx, 44, cx, 57, lo); p.rect(cx - 13, 46, 26, 2, hex('#8f6236')); before(p, q => ringed(q, [[cx, 50], [cx - 14, 48], [cx - 20, 54]], 3)); return }
      p.poly([[cx - 12, 58], [cx - 22, 32], [cx - 10, 24], [cx + 10, 24], [cx + 22, 32], [cx + 12, 58]], slab(TAN, cx - 22, 44)); p.poly([[cx - 9, 58], [cx - 11, 28], [cx + 11, 28], [cx + 9, 58]], DARK); fedora(p, cx + 3, 13)
      raccoon(p, cx - 4, 27, view, 'wide'); before(p, q => raccoon(q, cx + 3, 37, view, 'wide')); before(p, q => { limb(q, [[cx - 14, 40], [cx - 20, 54]], 6, TAN); limb(q, [[cx + 14, 40], [cx + 20, 54]], 6, lo); q.ellipse(cx - 21, 58, 4, 3.4, MASK); q.ellipse(cx + 21, 58, 4, 3.4, MASK); q.ellipse(cx, 51, 10, 8, FUR); raccoon(q, cx, 51, view, 'wide') })
      return
    }
    // How far each of the upper two has got from being over the one below.
    const t = wind ? (side ? -9 : 0) : [0, 2, 0, -2][step], m = wind ? (side ? -4 : 0) : [0, -1, 0, 1][step], mood: Mood = wind ? 'wide' : 'sly', up = wind && !side ? 2 : 0, top = 29 + d - up
    if (side) {
      ringed(p, [[cx - 8, 52], [cx - 19, 56 - s * 2], [cx - 21, 46 + s * 3]], 3); ringed(p, [[cx - 7 + m, 41], [cx - 15 + m, 42], [cx - 17 + m, 34 - s * 2]], 2.4)
      shoe(cx - 5 - s * 3, s > 0 ? 1 : 0); shoe(cx + 1 + s * 3, s < 0 ? 1 : 0)
      p.poly([[cx - 7 + t, top], [cx + 6 + t, top], [cx + 9 + m, 43 + d], [cx + 11, 58], [cx - 12 - s, 58], [cx - 9 + m, 43 + d]], slab(TAN, cx - 12, 23)); p.line(cx - 3 + t, top + 3, cx - 5 - s, 57, lo); p.rect(cx - 9 + m, 43 + d, 18, 2, hex('#8f6236'))
      // Noses where a man has buttons.
      before(p, q => { q.ellipse(cx + 7, 52, 5, 4.6, DARK); q.ellipse(cx + 8, 51.5, 3.4, 2.4, MASK); q.ellipse(cx + 12, 53, 3.6, 2.4, CHEEK); q.rect(cx + 14, 51, 2, 2, INK); q.rect(cx + 8, 50, 2, 2, SHINE); q.set(cx + 9, 51, INK) })
      before(p, q => { const x = cx + m + Math.round(t / 3); q.ellipse(x + 6, 37 + d, 3.6, 2.6, DARK); q.rect(x + 6, 36 + d, 2, 2, SHINE); q.rect(x + 9, 37 + d, 2, 2, INK) })
      p.poly([[cx - 8 + t, top + 3], [cx - 5 + t, top - 3], [cx + 5 + t, top - 3], [cx + 7 + t, top + 4], [cx + t, top + 2]], hi)
      before(p, q => { if (wind) { limb(q, [[cx - 4, top + 5], [cx + 6, top - 1], [cx + 15, top - 6]], 5, TAN); paw(q, cx + 17, top - 8) } else { limb(q, [[cx - 1 + t, top + 5], [cx + s * 3, top + 13], [cx + 2 + s * 6, top + 20]], 5, hi); paw(q, cx + 3 + s * 7, top + 23) } })
      before(p, q => raccoon(q, cx + 1 + t, 22 + d, view, mood, false)); if (!wind) { const f = hex('#a85a2c'); p.rect(cx + 6 + t, 25 + d, 5, 2, f); p.rect(cx + 10 + t, 24 + d, 2, 1, f) }
      fedora(p, cx + t - (wind ? 4 : 0), (wind ? 11 : 16) + d); return
    }
    if (!back) ringed(p, [[cx + 10, 52], [cx + 21, 58 - s * 2], [cx + 22, 46 + s * 2]], 3)
    shoe(cx - 7, s > 0 ? 2 : 0); shoe(cx + 2, s < 0 ? 2 : 0)
    // Sleeves: there is only one pair of arms to go round, and it isn't the top one's.
    if (wind) { limb(p, [[cx - 9, top + 3], [cx - 19, top - 4], [cx - 22, top - 12]], 5, TAN); limb(p, [[cx + 9, top + 3], [cx + 19, top - 4], [cx + 22, top - 12]], 5, lo); paw(p, cx - 22, top - 15); paw(p, cx + 22, top - 15) }
    p.poly([[cx - 9 + t, top], [cx + 9 + t, top], [cx + 12 + m, 43 + d], [cx + 15, 58 - (s > 0 ? 1 : 0)], [cx - 15, 58 - (s < 0 ? 1 : 0)], [cx - 12 + m, 43 + d]], slab(TAN, cx - 14, 28))
    if (back) {
      p.line(cx, 47, cx, 57, lo); p.poly([[cx - 9 + t, top], [cx + 9 + t, top], [cx + 10 + t, top + 6], [cx + t, top + 9], [cx - 10 + t, top + 6]], hi); p.rect(cx - 12 + m, 43 + d, 24, 2, hex('#8f6236'))
      before(p, q => ringed(q, [[cx + 3 + m, 40], [cx + 15 + m, 42], [cx + 17 + m, 30 + s * 2]], 2.6)); before(p, q => ringed(q, [[cx - 2, 53], [cx - 15, 60], [cx - 21, 49 + s * 3]], 3.2))
    } else {
      const open = wind ? 5 : 0
      p.poly([[cx, 46], [cx + 9 + open, 58], [cx - 9 - open, 58]], DARK); before(p, q => { q.ellipse(cx, 52, 8, 5.4, FUR); raccoon(q, cx, 52, view, mood, false) })
      p.rect(cx - 12 + m, 43 + d, 24, 2, hex('#8f6236')); p.rect(cx - 2 + m, 42 + d, 4, 4, GOLD); p.rect(cx - 1 + m, 43 + d, 2, 2, TAN)
      const y = 36 + d - Math.round(up / 2); p.ellipse(cx + m, y + 0.5, 6.4 + open / 3, 3.4 + open / 4, DARK); for (const u of pair(cx + m, 2, 3)) { p.rect(u, y - 1, 3, 3, SHINE); p.set(u + 1, y, INK); p.set(u + 1, y + 1, INK) } p.rect(cx - 1 + m, y + 2, 2, 1, FUR)
      for (const u of [-1, 1]) p.poly([[cx + t, top + 2], [cx + t + u * 4, top - 3], [cx + t + u * 10, top + 2], [cx + t + u * 6, top + 6]], u < 0 ? hi : TAN)
    }
    if (!wind) { limb(p, [[cx - 9 + t, top + 3], [cx - 14 + m, top + 11], [cx - 15, top + 18 + s]], 5, hi); limb(p, [[cx + 9 + t, top + 3], [cx + 14 + m, top + 11], [cx + 15, top + 18 - s]], 5, lo); paw(p, cx - 15, top + 21 + s); paw(p, cx + 15, top + 21 - s) }
    before(p, q => raccoon(q, cx + t, 22 + d - up, view, mood, false))
    // A mustache, to settle any doubt.
    if (!back) { const y = 25 + d - up, f = hex('#a85a2c'); for (const [u, v, w] of [[0, 0, 5], [1, 1, 4], [4, -1, 2], [6, -2, 1]]) for (const x of pair(cx + t, u, w)) p.rect(x, y + v, w, 1, f) }
    fedora(p, cx + t, (wind ? 10 : 16) + d)
  }, spark(p, view, step) { if (step === POSE.dizzy) stars(p, 46, 27, 13); if (step === POSE.strike && view === 'side') for (const [x, y] of [[70, 28], [75, 32], [80, 37]]) p.line(x, y, x + 5, y + 4, WHITE) } },

  /** A ghost in a tailcoat, with a monocle and a top hat that doesn't quite touch him; his gloves have no arms to them, and he holds out his card before he takes yours. */
  hush: { w: 72, h: 60, body: 31, flies: true, glow: 0.3, paint(p, view, step) {
    const cx = 36, side = view === 'side', back = view === 'back', sway = by(step, 0, 3, 0, -3, 1, -4, 0), bob = by(step, 0, 1, 2, 1, 0, 0, 0), shade = hex('#8db0d8'), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, low = wind || hit
    // What there is of him below the waist.
    bend(p, [[cx - (side ? 2 : 0), 40], [cx + sway - (side ? 6 : 0), 48], [cx - sway * 1.5 - (side ? 8 : 0), 56]], 7.4, 1, i => (i % 5 < 1 ? lit(MIST, 1.1) : i > 8 ? shade : lit(shade, 1.25)))
    const topper = (q: Pixels, x: number, y: number) => { q.poly([[x - 6, y], [x - 7, y - 11], [x + 7, y - 11], [x + 6, y]], slab(HAT, x - 7, 14)); q.rect(x - 7, y - 11, 14, 1, lit(HAT, 1.35)); q.rect(x - 6, y - 3, 12, 2, ROSE); q.rect(x - 10, y, 20, 2, HAT); q.rect(x - 10, y, 8, 1, lit(HAT, 1.35)) }
    // Seen into: he holds it by the crown.
    const bowl = (q: Pixels, x: number, y: number, u: number) => { q.poly([[x, y - 5], [x + u * 10, y - 6], [x + u * 10, y + 6], [x, y + 5]], HAT); q.rect(x + (u > 0 ? 2 : -4), y - 5, 2, 10, ROSE); q.ellipse(x, y, 2.6, 9, lit(HAT, 1.3)); q.ellipse(x - u * 0.6, y, 1.7, 6.5, DARK) }
    const glove = (q: Pixels, x: number, y: number, u: number) => { q.ellipse(x, y, 3.4, 3, WHITE); q.rect(x + (u > 0 ? 1 : -5), y - 1, 4, 2, WHITE); q.rect(x - 1, y - 4, 2, 3, WHITE); q.rect(x + (u > 0 ? -5 : 3), y - 1, 2, 4, shade) }
    const hx = side ? cx + (low ? 10 : 2) : cx, hy = low ? 30 : 23 + (bob > 1 ? 1 : 0)
    // The coat, a flower in it, and its two tails.
    if (side) {
      p.poly([[cx - 5, 40], [cx - 13 - sway, 53], [cx - 7 - sway, 53], [cx + 1, 42]], lit(SUIT, 0.75)); p.poly(low ? [[cx - 9, 42], [cx - 5, 31], [cx + 7, 27], [cx + 13, 34], [cx + 7, 42]] : [[cx - 6, 30], [cx + 6, 30], [cx + 7, 42], [cx - 8, 42]], slab(SUIT, cx - 8, 17)); if (!low) { p.poly([[cx + 4, 31], [cx + 8, 34], [cx + 7, 41], [cx + 4, 40]], WHITE); p.rect(cx + 5, 30, 4, 3, ROSE); p.rect(cx, 33, 2, 2, ROSE) }
    } else {
      for (const u of [-1, 1]) p.poly([[cx + u * 9, 40], [cx + u * (10 + (u * sway > 0 ? 2 : 0)), 52], [cx + u * 5, 53], [cx + u * 2, 42]], lit(SUIT, 0.78))
      p.poly([[cx - 8, 30], [cx + 8, 30], [cx + 11, 34], [cx + 9, 44], [cx - 9, 44], [cx - 11, 34]], slab(SUIT, cx - 11, 22))
      if (back) { p.line(cx, 32, cx, 44, lit(SUIT, 0.7)); p.rect(cx - 4, 40, 2, 2, GOLD); p.rect(cx + 2, 40, 2, 2, GOLD) }
      else { p.poly([[cx - 5, 30], [cx + 5, 30], [cx + 2, 44], [cx - 2, 44]], WHITE); p.set(cx - 1, 38, IRON); p.set(cx - 1, 41, IRON); p.poly([[cx, 33], [cx - 5, 30], [cx - 5, 36]], ROSE); p.poly([[cx, 33], [cx + 5, 30], [cx + 5, 36]], lit(ROSE, 0.8)); p.rect(cx - 9, 34, 2, 2, ROSE); p.set(cx - 8, 36, GRASS) }
    }
    before(p, q => {
      orb(q, hx, hy, 8.6, 8.4, MIST); if (low) { q.line(hx - 1, hy - 8, hx + 1, hy - 11, shade); q.set(hx + 2, hy - 11, shade); q.set(hx + 3, hy - 10, shade) }
      if (back) return
      const n = low ? 3 : 0, y = hy + n
      if (side) {
        q.rect(hx + 7, y, 3, 2, MIST); q.rect(hx + 3, y - 2, 2, dizzy ? 1 : 3, INK); q.rect(hx + 1, y - 5, 4, 1, shade); q.ellipse(hx + 4, y - 0.5, 3.2, 3.2, (a, b) => (Math.hypot(a + 0.5 - hx - 4, b + 0.5 - y + 0.5) > 2.2 ? GOLD : null)); q.line(hx + 2, y + 3, hx - 2, y + 7, GOLD)
        q.rect(hx + 1, y + 4, 6, 1, MUST); q.rect(hx + 3, y + 5, 4, 1, MUST); q.set(hx, y + 3, MUST); q.set(hx - 1, y + 1, ROSE); q.set(hx, y + 1, ROSE)
      } else {
        if (dizzy) { cross(q, hx - 5, y - 1, INK); cross(q, hx + 3, y - 1, INK) } else for (const u of pair(hx, 2, 2)) q.rect(u, y - (low ? 0 : 2), 2, low ? 1 : 3, INK)
        q.rect(hx - 5, y - (step === 2 ? 6 : 5), 4, 1, shade); q.rect(hx + 2, y - 6, 4, 1, shade)
        q.ellipse(dizzy ? hx + 6 : hx + 3, dizzy ? y + 7 : y - 0.5, 3.4, 3.4, (a, b) => (Math.hypot(a + 0.5 - (dizzy ? hx + 6 : hx + 3), b + 0.5 - (dizzy ? y + 7 : y - 0.5)) > 2.3 ? GOLD : null)); q.line(hx + 6, y + 1, hx + 7, y + 5, GOLD)
        for (const u of pair(hx, 0, 4)) q.rect(u, y + 3, 4, 1, MUST); for (const u of pair(hx, 1, 3)) q.rect(u, y + 4, 3, 1, MUST); for (const u of pair(hx, 4, 2)) q.rect(u, y + 2, 2, 1, MUST); for (const u of pair(hx, 6, 1)) q.rect(u, y + 1, 1, 1, MUST); for (const u of pair(hx, 5, 2)) q.set(u, y + 1, ROSE)
      }
    })
    if (dizzy) { before(p, q => topper(q, hx - 1, hy - 1)); glove(p, cx - 18, 44, -1); glove(p, cx + 18, 40, 1); return }
    if (!low) topper(p, hx, hy - 9 - bob)
    const u = back ? -1 : 1
    if (wind) { before(p, q => { bowl(q, side ? cx - 22 : cx - u * 20, 18, -u); glove(q, side ? cx - 28 : cx - u * 27, 20, -u) }); before(p, q => glove(q, side ? cx + 6 : cx + u * 5, 41, -u)) }
    else if (hit) { before(p, q => { bowl(q, side ? cx + 22 : cx + u * 22, 50, u); glove(q, side ? cx + 20 : cx + u * 16, 46, u) }); before(p, q => glove(q, side ? cx - 12 : cx - u * 14, 32, -u)) }
    else { before(p, q => { const x = side ? cx + 17 : cx - u * 17, y = 37 - bob; if (!back) { q.poly([[x - 1, y - 8], [x + 6, y - 9], [x + 7, y - 4], [x, y - 3]], WHITE); q.line(x + 1, y - 6, x + 5, y - 7, ROSE) } glove(q, x, y, side ? 1 : -u) }); before(p, q => glove(q, side ? cx - 7 : cx + u * 17, 40 + bob, side ? -1 : u)) }
  }, spark(p, view, step) {
    if (step === POSE.dizzy) stars(p, 36, 8, 12)
    if (step === POSE.strike) for (let i = 0; i < 40; i++) { const a = i / 40, x = view === 'side' ? 12 + a * 44 : view === 'back' ? 62 - a * 46 : 10 + a * 46; p.set(x, 54 + Math.sin(a * 3.1) * 3, i % 3 ? MIST : WHITE); if (i > 14) p.set(x, 56 + Math.sin(a * 3.1) * 2, WHITE) }
  } },

  /** A signpost, so long as nobody is near. Then its knots open and are eyes, its roots are feet, and every arrow points at whoever read it. */
  dennis: { w: 76, h: 62, body: 31, glow: 0.1, paint(p, view, step) {
    const cx = 38, foot = 60, hid = step === POSE.hidden, side = view === 'side', back = view === 'back', s = legs(step), d = sink(step), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, lo = lit(POST, 0.62), paint = hex('#6a4426')
    /** A board cut to an arrow, from its nailed end to its tip. */
    const arrow = (q: Pixels, a: Pt, b: Pt, wide: number, f: RGB) => { const n = Math.hypot(b[0] - a[0], b[1] - a[1]), ux = (b[0] - a[0]) / n, uy = (b[1] - a[1]) / n, k: Pt = [b[0] - ux * 6, b[1] - uy * 6], h = wide / 2; bar(q, a, k, wide, f); q.poly([[k[0] - uy * (h + 2.5), k[1] + ux * (h + 2.5)], b, [k[0] + uy * (h + 2.5), k[1] - ux * (h + 2.5)]], f); bar(q, [a[0] - uy * (h - 0.6), a[1] + ux * (h - 0.6)], [k[0] - uy * (h - 0.6), k[1] + ux * (h - 0.6)], 1.2, lit(f, ux < 0 ? 1.15 : 0.7)) }
    const low = hid ? foot : foot - 9 + d, wideP = side ? 11 : 12, l = cx - 6, bark: Fill = (x, y) => ((x * 7 + Math.floor(y / 5) * 3) % 11 === 0 ? lo : x < l + 3 ? lit(POST, 1.2) : x > l + wideP - 4 ? lit(POST, 0.74) : POST)
    if (!hid) for (const [x, u] of side ? [[cx - 3 - s * 3, 1], [cx + 2 + s * 3, 1]] : [[cx - 4, -1], [cx + 3, 1]]) { const up = (side ? (x < cx ? s > 0 : s < 0) : u * s < 0) ? 2 : 0; limb(p, [[x, low - 2], [x + (side ? 0 : u * 2), foot - 3 - up]], 4, side && x < cx ? lo : POST); p.line(x - 1, foot - 1 - up, x + u * 6, foot - up, POST, 2); p.line(x, foot - 1 - up, x - u * 4, foot - up, lo, 2) }
    const arms = (behind: boolean) => {
      if (hid) return
      const y = 34 + d, at: [Pt, Pt][] = side
        ? wind ? [[[cx - 2, y - 2], [cx + 23, y - 10]], [[cx, y + 4], [cx + 25, y + 4]]] : hit ? [[[cx - 5, y], [cx - 33, y - 3]], [[cx + 5, y + 2], [cx + 34, y + 2]]] : dizzy ? [[[cx - 3, y], [cx - 13, y + 19]], [[cx + 4, y + 2], [cx + 13, y + 20]]] : [[[cx, y], [cx - 3 - s * 10, y + 17]], [[cx, y + 1], [cx + 3 + s * 10, y + 18]]]
        : wind ? [[[cx - 5, y - 2], [cx - 27, y - 14]], [[cx - 5, y + 5], [cx - 30, y + 1]]] : hit ? [[[cx - 5, y + 2], [cx - 34, y + 4]], [[cx + 5, y], [cx + 34, y - 3]]] : dizzy ? [[[cx - 6, y], [cx - 15, y + 20]], [[cx + 6, y], [cx + 14, y + 21]]] : [[[cx - 5, y], [cx - 24, y + 3 - s * 7]], [[cx + 5, y], [cx + 24, y + 3 + s * 7]]]
      at.forEach(([a, b], i) => { if (side ? (i === 0) === behind : !behind) before(p, q => { arrow(q, back ? [cx * 2 - a[0], a[1]] : a, back ? [cx * 2 - b[0], b[1]] : b, 7, i ? lit(BOARD, 0.88) : BOARD); q.rect(back ? cx * 2 - a[0] : a[0], a[1] - 1, 2, 2, IRON) }) })
    }
    arms(true)
    p.poly([[l, low], [l, 12 + d], [l + 3, 8 + d], [l + 8, 7 + d], [l + wideP, 11 + d], [l + wideP, low]], bark)
    if (hid) { p.ellipse(cx, foot, 13, 4, hex('#7a5a3c')); for (let i = -6; i <= 6; i++) p.line(cx + i * 2, foot, cx + i * 2 + (i % 3), foot - 3 - ((i * i) % 4), i % 2 ? GRASS : lit(GRASS, 0.7)) }
    else for (const [u, v] of [[-5, 1], [4, 2], [0, 3]]) p.rect(cx + u, low - v, 2, v, hex('#7a5a3c'))
    // A daisy that has not been told.
    const fx = cx + (side ? -3 : 3), sag = dizzy ? 3 : 0; p.line(fx, 8 + d, fx + sag, 3 + d + sag, GRASS); p.rect(fx - 1 + sag, 1 + d + sag, 3, 3, WHITE); p.set(fx + sag, 2 + d + sag, FLAME)
    if (!back) {
      const y = 24 + d, ex = side ? [cx + 1] : pair(cx, 1, 4)
      if (hid) { for (const x of ex) { p.ellipse(x + 2, y + 1.5, 2.2, 2, lo); p.rect(x + 1, y + 1, 3, 1, DARK) } p.set(ex[ex.length - 1] + 2, y + 1, LURK) }
      else {
        for (const x of ex) if (dizzy) cross(p, x + 1, y, LURK); else { p.rect(x, y - 1, 4, 4, DARK); p.rect(x, y - (wind ? 1 : 0), 4, wind ? 4 : 3, LURK); p.rect(x + (side ? 2 : x < cx ? 2 : 0) + (step === 2 && !side ? (x < cx ? -1 : 1) : 0), y + 1, 2, 2, INK) }
        // A mouth full of nails.
        const w = side ? 7 : 10, mx = side ? cx - 1 : cx - 5; if (hit || wind) { p.rect(mx, 28 + d, w, 5, DARK); for (let i = 0; i < w; i += 2) { p.set(mx + i, 28 + d, STEEL); p.set(mx + i, 29 + d, STEEL); p.set(mx + i + 1, 32 + d, STEEL) } } else { p.rect(mx, 29 + d, w, 2, DARK); for (let i = 0; i < w; i += 2) p.set(mx + i, 29 + d + (i % 4 ? 1 : 0), STEEL); if (!side) { p.set(cx - 6, 28 + d, DARK); p.set(cx + 5, 28 + d, DARK) } }
      }
    }
    if (hid) { before(p, q => { arrow(q, side ? [cx - 7, 36] : [cx + 9, 36], side ? [cx + 12, 36] : [cx - 21, 36], 8, lit(BOARD, 0.92)); if (view === 'front') letters(q, cx - 12, 34, 'SAFE', paint); if (side) q.rect(cx - 4, 35, 8, 1, paint) }) }
    // The upper board is as good as a hat.
    before(p, q => { const y = 15 + d + (wind ? -1 : 0), u = back ? -1 : 1; arrow(q, side ? [cx - 9, y] : [cx - u * 11, y + (dizzy ? -2 : 0)], side ? [cx + 15, y] : [cx + u * 21, y + (dizzy ? 4 : 0)], 9, BOARD); q.rect(side ? cx - 7 : cx - u * 9, y - 1 - (dizzy ? 1 : 0), 2, 2, IRON); if (view === 'front') letters(q, cx - 5, y - 2, wind ? 'YOU!' : hit ? 'HA!' : dizzy ? '' : 'TOWN', paint); if (side) { q.rect(cx - 3, y - 1, 9, 1, paint); q.rect(cx - 3, y + 1, 6, 1, paint) } })
    arms(false)
  }, spark(p, _, step) {
    if (step === POSE.dizzy) stars(p, 38, 6, 14)
    if (step === POSE.strike) for (let i = 0; i < 26; i++) { const a = 0.35 + i * 0.05; p.set(38 + Math.cos(a) * 34, 36 + Math.sin(a) * 9, WHITE); p.set(38 - Math.cos(a) * 34, 32 - Math.sin(a) * 9, WHITE) }
  } },

  /** A snail with a safe for a shell, a flat cap, and a burglar's mask strung between two eyes on stalks. The slowest getaway in the business. */
  fingers: { w: 72, h: 46, body: 31, glow: 0.08, paint(p, view, step) {
    const cx = 36, foot = 44, side = view === 'side', back = view === 'back', s = legs(step), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, pale = lit(SLUG, 1.4), dim = lit(SLUG, 0.72)
    const iron = lit(SAFE, 1.3), deep = lit(SAFE, 0.62)
    const box = (q: Pixels, x: number, y: number, w: number, h: number) => { q.rect(x + 1, y, w - 2, h, slab(SAFE, x, w)); q.rect(x, y + 1, w, h - 2, slab(SAFE, x, w)); q.rect(x + 1, y, w - 2, 2, iron); q.rect(x + 1, y + h - 2, w - 2, 2, deep); for (const u of [x + 2, x + w - 3]) for (const v of [y + 3, y + h - 4]) q.set(u, v, WHITE) }
    const door = (q: Pixels, x: number, y: number, w: number, h: number, turn: number) => { q.rect(x, y, w, h, deep); q.rect(x + 1, y + 1, w - 2, h - 2, SAFE); q.rect(x + 1, y + 1, w - 2, 1, iron); const u = x + w * 0.4, v = y + h / 2; q.ellipse(u, v, 4.4, 4.4, DARK); q.ellipse(u, v, 3.5, 3.5, STEEL); q.line(u - 0.5, v - 0.5, u - 0.5 + Math.cos(turn) * 2.4, v - 0.5 + Math.sin(turn) * 2.4, COAT); q.rect(x + w - 4, y + h / 2 - 3, 2, 7, BRASS); q.rect(x + w - 5, y + h / 2 - 1, 4, 2, BRASS); for (const k of [2, h - 5]) q.rect(x - 1, y + k, 2, 3, IRON) }
    /** Two eyes looking out of the dark. */
    const peep = (q: Pixels, x: number, y: number) => { for (const u of pair(x, 1, 4)) { q.rect(u, y, 4, 4, SHINE); q.rect(u + 1, y + 1, 2, 2, INK) } }
    if (wind || hit) {
      // All of him inside, and the lid not quite shut.
      const w = side ? 28 : 30, x = cx - w / 2, y = foot - 24 - (hit ? 0 : 1); p.rect(x + 3, foot - 3, 4, 4, deep); p.rect(x + w - 7, foot - 3, 4, 4, deep); box(p, x, y, w, 22)
      if (side) { door(p, x + 3, y + 3, 15, 16, hit ? 2 : -1); p.rect(x + 20, y + 5, 8, 5, DARK); p.rect(x + 23, y + 6, 4, 3, SHINE); p.rect(x + 25, y + 7, 2, 2, INK) } else if (!back) { p.rect(cx - 8, y + 6, 16, 6, DARK); peep(p, cx, y + 7) ; p.rect(cx - 8, y + 12, 16, 1, iron) } else { p.rect(cx - 6, y + 6, 12, 8, LINEN); p.rect(cx - 4, y + 8, 8, 1, IRON); p.rect(cx - 4, y + 10, 6, 1, IRON) }
      p.ellipse(cx + (side ? 8 : 0), foot, 9, 1.6, SLUG); before(p, q => { q.poly([[cx - 6, y], [cx - 5, y - 4], [cx + 4, y - 5], [cx + 7, y - 1], [cx + 10, y]], slab(hex('#8d6f52'), cx - 6, 14)) })
      return
    }
    const stalk = (q: Pixels, a: Pt, b: Pt, look: number | null) => { limb(q, [a, b], 2.6, SLUG); q.ellipse(b[0], b[1] - 1, 3.4, 3.4, SHINE); if (dizzy) cross(q, b[0] - 2, b[1] - 3, INK); else if (look !== null) { q.rect(b[0] - 1 + look, b[1] - 2, 2, 3, INK); q.set(b[0] - 1 + look, b[1] - 2, WHITE) } }
    const cap = (q: Pixels, x: number, y: number) => { q.poly([[x - 6, y], [x - 6, y - 3], [x - 1, y - 5], [x + 5, y - 3], [x + 6, y]], (a, b) => ((a + b) % 4 < 2 ? hex('#a08060') : hex('#7e6046'))); q.rect(x - (side ? 1 : 5), y, side ? 10 : 10, 1, hex('#5e4632')) }
    const u = by(step, 0, 3, 1, -2, 0, 0, 0)
    if (dizzy) {
      // On its back, the door open, and the takings on the grass.
      if (side) { p.poly([[cx + 2, foot - 4], [cx + 20, foot - 5], [cx + 25, foot], [cx, foot]], SLUG); orb(p, cx + 23, foot - 6, 5.5, 5, SLUG); stalk(p, [cx + 22, foot - 9], [cx + 18, foot - 17], 0); stalk(p, [cx + 26, foot - 9], [cx + 31, foot - 14], 0); p.rect(cx + 25, foot - 5, 3, 1, INK) }
      box(p, cx - 18, foot - 24, side ? 26 : 34, 24); if (side) { p.rect(cx - 6, foot - 21, 13, 18, DARK); before(p, q => door(q, cx - 21, foot - 21, 14, 18, 1)); p.rect(cx - 3, foot - 6, 8, 3, GOLD); p.rect(cx - 1, foot - 9, 5, 3, lit(GOLD, 1.2)) } else if (!back) { p.rect(cx - 13, foot - 20, 24, 18, DARK); before(p, q => { orb(q, cx - 1, foot - 8, 7, 5.6, SLUG); q.rect(cx - 3, foot - 6, 4, 2, INK); stalk(q, [cx - 4, foot - 12], [cx - 9, foot - 17], 0); stalk(q, [cx + 2, foot - 12], [cx + 7, foot - 15], 0) }); before(p, q => door(q, cx + 14, foot - 22, 10, 20, 1)) }
      for (const [x, y] of [[-24, 1], [-21, 0], [19, 0], [22, 1], [12, 0]]) if (side ? x < 0 : true) { p.ellipse(cx + x, foot - y, 2.4, 1.8, GOLD); p.set(cx + x - 1, foot - y - 1, WHITE) }
      before(p, q => cap(q, cx - 5, foot - 24)); return
    }
    if (side) {
      const nose = cx + 21 + u, tail = cx - 27 + (s < 0 ? 3 : s > 0 ? -1 : 0)
      p.poly([[tail, foot], [tail + 9, foot - 7], [cx + 8, foot - 10], [nose - 3, foot - 6], [nose + 4, foot - 2], [nose + 4, foot]], slab(SLUG, tail, 52)); for (let x = tail + 2; x < nose + 3; x++) p.set(x, foot, (x + step * 3) % 6 < 3 ? pale : dim); p.rect(tail + 3, foot - 1, nose - tail - 1, 1, pale)
      limb(p, [[cx + 13, foot - 6], [nose - 3, foot - 11], [nose, foot - 17]], 9, SLUG); limb(p, [[cx + 17, foot - 4], [nose, foot - 11]], 4, pale)
      before(p, q => { orb(q, nose + 1, foot - 19, 6.4, 5.4, SLUG); q.line(nose + 3, foot - 17, nose + 6, foot - 18, INK); q.set(nose + 2, foot - 18, INK); q.ellipse(nose + 1, foot - 18, 1.6, 1.2, ROSE) })
      const a: Pt = [nose + 5, foot - 31 + (step === 2 ? 1 : 0)], b: Pt = [nose - 2, foot - 32 + (step ? 1 : 0)]
      stalk(p, [nose, foot - 23], b, 1); p.rect(b[0], b[1] - 2, a[0] - b[0], 3, DARK); before(p, q => stalk(q, [nose + 4, foot - 23], a, 1)); before(p, q => cap(q, nose + 1, foot - 23))
      before(p, q => { const x = cx - 18 + (s < 0 ? 1 : 0), y = foot - 32 + (step === 2 ? 1 : 0); box(q, x, y, 27, 25); door(q, x + 4, y + 4, 19, 17, step * 1.57); q.poly([[x + 6, y], [x + 9, y - 3], [x + 18, y - 3], [x + 21, y]], IRON); q.rect(x + 10, y - 2, 7, 2, DARK) })
      return
    }
    const y = foot - 32 + sink(step)
    const body = (q: Pixels) => { q.poly([[cx - 9, foot], [cx - 8 + s, foot - 5], [cx - 5, foot - 9], [cx + 5, foot - 9], [cx + 8 + s, foot - 5], [cx + 9, foot]], slab(SLUG, cx - 9, 18)); for (let x = cx - 9; x < cx + 9; x++) q.set(x, foot, (x + step * 2) % 4 < 2 ? pale : dim) }
    const shell = (q: Pixels) => { box(q, cx - 14, y, 28, 25); if (back) { q.rect(cx - 9, y + 6, 18, 11, LINEN); letters(q, cx - 7, y + 9, 'SAFE', COAT); q.rect(cx - 1, y + 5, 2, 2, COAT); for (const k of pair(cx, 11, 2)) q.rect(k, y + 9, 2, 6, deep) } else { q.rect(cx - 9, y + 4, 18, 2, deep); q.rect(cx - 9, y + 7, 18, 1, deep) } q.poly([[cx - 6, y], [cx - 4, y - 3], [cx + 4, y - 3], [cx + 6, y]], IRON) }
    if (back) { for (const k of [-1, 1]) stalk(p, [cx + k * 4, y + 4], [cx + k * 8 + s, y - 6 + (k * s > 0 ? 1 : 0)], null); body(p); before(p, shell); p.poly([[cx - 6, foot], [cx, foot - 6], [cx + 6, foot]], SLUG); return }
    shell(p); before(p, body)
    before(p, q => { orb(q, cx + s, foot - 14, 8.6, 6.8, SLUG); q.rect(cx - 3 + s, foot - 11, 6, 1, INK); q.set(cx + 3 + s, foot - 12, INK); q.set(cx + 2 + s, foot - 10, WHITE); for (const k of pair(cx + s, 4, 2)) q.rect(k, foot - 12, 2, 1, ROSE) })
    const ey = foot - 30 + (step % 2)
    before(p, q => { q.rect(cx - 7 + s, ey - 3, 14, 4, DARK); q.rect(cx - 14 + s, ey - 3, 3, 2, DARK); q.rect(cx + 11 + s, ey - 3, 3, 2, DARK); stalk(q, [cx - 4 + s, foot - 18], [cx - 7 + s, ey + (s > 0 ? 1 : 0)], by(step, 0, 1, 0, -1)); stalk(q, [cx + 4 + s, foot - 18], [cx + 7 + s, ey + (s < 0 ? 1 : 0)], by(step, 0, 1, 0, -1)) }); before(p, q => cap(q, cx + s, foot - 19))
  }, spark(p, view, step) {
    if (step === POSE.dizzy) stars(p, view === 'side' ? 60 : 35, 14, 11)
    if (step === POSE.strike) { for (const [y, w] of [[28, 9], [34, 13], [40, 10]]) if (view === 'side') p.rect(17 - w, y, w, 1, WHITE); else for (const u of pair(36, 17, 4)) p.rect(u, y, 4, 1, WHITE); for (const [x, y] of [[12, 44], [16, 42], [55, 44], [58, 42], [60, 44]]) p.set(x, y, FLAME) }
    if (step < 4 && view === 'side') for (const x of [3, 6]) p.set(x + step % 2, 44, WHITE)
  } },

  /** A small stout moth in flying cap, goggles and scarf, carrying a lantern it cannot stop looking at. */
  lapel: { w: 72, h: 54, body: 31, flies: true, glow: 0.15, paint(p, view, step) {
    const cx = 36, side = view === 'side', back = view === 'back', wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, lift = by(step, 7, 2, -6, 1, 11, -9, -9), y = dizzy ? 38 : 29, edge = lit(WING, 1.45), deep = lit(WING, 0.62), scarf = COAT
    const wing = (q: Pixels, x: number, v: number, u: number, k: number, f: RGB) => {
      const at = (a: number, b: number, c: number): Pt => [x + u * a * k, v + b - lift * c], hi = lit(f, 1.18), lo = lit(f, 0.72)
      q.poly([at(1, 3, 0), at(12, 5, 0.1), at(17, 11, 0.2), at(12, 16, 0.2), at(5, 14, 0)], lo); q.line(...at(16, 10, 0.2), ...at(12, 15, 0.2), edge)
      q.poly([at(0, -2, 0), at(7, -7, 0.5), at(19, -10, 1), at(25, -7, 1.1), at(24, 1, 0.9), at(16, 6, 0.5), at(3, 4, 0)], (a, b) => ((a * 3 + b * 2) % 13 < 2 ? hi : f))
      q.line(...at(19, -10, 1), ...at(25, -7, 1.1), edge, 2); q.line(...at(25, -7, 1.1), ...at(24, 1, 0.9), edge, 2); q.line(...at(24, 1, 0.9), ...at(16, 6, 0.5), edge); q.line(...at(0, -2, 0), ...at(19, -9, 1), hi)
      // Two false eyes, which fool nobody but are kept polished.
      const [a, b] = at(16, -2, 0.85); q.ellipse(a, b, 4.2 * Math.max(0.7, k), 4, deep); q.ellipse(a, b, 3 * Math.max(0.7, k), 2.8, SHINE); q.rect(a - 1, b - 1.5, 2, 3, INK)
    }
    const feeler = (x: number, v: number, u: number, tip: number) => { p.line(x, v, x + u * 4, v - 6 + tip, lit(FLUFF, 0.7)); p.line(x + u * 4, v - 6 + tip, x + u * 9, v - 8 + tip * 2, lit(FLUFF, 0.7)); for (let i = 0; i < 4; i++) p.line(x + u * (3 + i * 2), v - 4 - i + tip * (1 + i / 4), x + u * (4 + i * 2), v - 8 - i * 0.6 + tip * (1 + i / 4), FLUFF) }
    const tip = by(step, 0, 1, 0, -1, -1, 2, 4)
    // The lantern swings under it on a string.
    const swing = by(step, 0, 2, 0, -2, 0, 4, 0), lx = dizzy ? cx + 14 : cx + swing + (side ? 5 : 0), ly = dizzy ? 44 : 44 - (hit ? 2 : 0)
    if (!dizzy) { p.line(cx + (side ? 3 : 0), y + 8, lx, ly, lit(WOOD, 0.8)) }
    before(p, q => lantern(q, lx, ly))
    if (side) {
      before(p, q => wing(q, cx - 2, y - 1, -1, 0.62, deep))
      p.poly([[cx - 2, y - 2], [cx - 12, y + 1 - s2(step)], [cx - 19, y - 2 + s2(step) * 2], [cx - 18, y + 2 + s2(step) * 2], [cx - 11, y + 5 - s2(step)], [cx - 1, y + 2]], scarf)
      bend(p, [[cx, y + 1], [cx - 3, y + 7], [cx - 8, y + 11]], 5.6, 2.6, i => (i % 5 < 2 ? lit(FLUFF, 0.72) : FLUFF))
      feeler(cx + 4, y - 13, 1, tip)
      before(p, q => { orb(q, cx + 3, y - 7, 6.6, 6.4, FLUFF); q.ellipse(cx + 1.5, y - 9, 6.4, 5, ball(LEATHER, cx + 1, y - 9, 6, 5)); q.rect(cx - 1, y - 7, 3, 6, LEATHER); q.ellipse(cx + 7, y - 7, 3.2, 3.6, BRASS); q.ellipse(cx + 7.5, y - 7, 2.2, 2.6, dizzy ? DARK : LENS); q.set(cx + 7, y - 9, WHITE); q.rect(cx - 3, y - 8, 7, 1, DARK); q.set(cx + 7, y - 2, INK) })
      before(p, q => { q.ellipse(cx + 1, y, 5.6, 2.6, scarf); q.rect(cx + 2, y + 1, 4, 1, lit(scarf, 0.7)) })
      before(p, q => { q.line(cx + 2, y + 4, cx + 7, y + 6, lit(FLUFF, 0.72), 2); q.line(cx + 1, y + 7, cx + 5, y + 10, lit(FLUFF, 0.72), 2) })
      before(p, q => wing(q, cx - 1, y + 1, -1, 0.92, WING))
    } else {
      for (const u of [-1, 1]) wing(p, cx + u * 3, y, u, 1, WING)
      for (const u of [-1, 1]) feeler(cx + u * 3 - (u < 0 ? 1 : 0), y - 13, u, tip)
      before(p, q => { q.ellipse(cx, y + 5, 6, 8, (_, b) => ((b - y) % 4 === 0 ? lit(FLUFF, 0.7) : FLUFF)); q.ellipse(cx + 3, y + 6, 2.4, 6, lit(FLUFF, 0.8)); for (const u of pair(cx, 5, 3)) q.rect(u, y + 5, 3, 2, lit(FLUFF, 0.72)) })
      before(p, q => {
        orb(q, cx, y - 7, 7.6, 6.6, FLUFF); q.ellipse(cx, y - 9, 7.6, 5, ball(LEATHER, cx, y - 9, 7, 5)); for (const u of pair(cx, 5, 3)) q.rect(u, y - 8, 3, 6, u < cx ? LEATHER : lit(LEATHER, 0.75))
        if (back) { q.ellipse(cx, y - 7, 7.4, 6, ball(LEATHER, cx, y - 7, 7, 6)); q.rect(cx - 7, y - 8, 14, 2, DARK); return }
        // It looks down at the light, always.
        for (const u of [-1, 1]) { const x = cx + u * 3.5; q.ellipse(x, y - 6, 3.6, 3.6, BRASS); q.ellipse(x, y - 6, 2.6, 2.6, dizzy ? DARK : LENS); if (dizzy) cross(q, x - 1.5, y - 7, LENS); else { q.rect(x - 0.5 + by(step, 0, 0.6, 0, -0.6), wind ? y - 8 : y - 6, 1, 2, INK); q.set(x - 1.5, y - 8, WHITE) } }
        q.rect(cx - 1, y - 2, 2, 1, INK)
      })
      before(p, q => { q.ellipse(cx, y, 6.6, 2.8, scarf); q.rect(cx - 5, y + 1, 10, 1, lit(scarf, 0.7)); if (back) q.poly([[cx - 1, y], [cx + 3, y], [cx + 6 + s2(step), y + 11], [cx + 1 + s2(step), y + 12]], scarf); else q.poly([[cx + 2, y + 1], [cx + 5, y], [cx + 7 + s2(step), y + 8], [cx + 3 + s2(step), y + 8]], scarf) })
    }
  }, spark(p, view, step) {
    if (step === POSE.dizzy) { stars(p, view === 'side' ? 40 : 36, 18, 12); return }
    if (step === POSE.windup) for (const [x, y] of [[13, 9], [22, 16], [50, 15], [59, 8], [36, 9], [8, 20], [64, 21]]) { p.set(x, y, WHITE); p.set(x + 1, y + 1, edgeDust) }
    // Dust, off wings that have been in every wardrobe in the land.
    if (step === POSE.strike) for (let i = 0; i < 46; i++) { const a = i * 2.4, r = Math.sqrt(i / 46), x = view === 'side' ? 56 + Math.cos(a) * r * 14 : 36 + Math.cos(a) * r * 32, y = view === 'side' ? 37 + Math.sin(a) * r * 14 : 46 + Math.sin(a) * r * 6; p.rect(x, y, i % 3 ? 1 : 2, i % 3 ? 1 : 2, i % 2 ? edgeDust : hex('#f4e4f4')) }
  } },

  /** Mrs. Dimity's four-poster, with Mrs. Dimity asleep in it, out for the night on the arms of what lives underneath. */
  dimity: { w: 104, h: 92, body: 31, paint(p, view, step) {
    const cx = 52, foot = 89, side = view === 'side', back = view === 'back', s = legs(step), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy
    // How high the rails are off the ground.
    const r = foot - (wind ? 38 : hit ? 13 : dizzy ? 13 : 24) + sink(step) * (step < 4 ? 1 : 0), half = side ? 37 : 25, l = cx - half, w = half * 2, oak = lit(OAK, 1.25), deep = lit(OAK, 0.62), shag = lit(SHAG, 0.68), glee = lit(SHAG, 1.25), top = r - 36
    const fuzz = (q: Pixels, x: number, y: number, rx: number, ry: number, f: RGB) => { orb(q, x, y, rx, ry, f); for (let i = 0; i < 26; i++) { const a = i * 0.48; q.line(x + Math.cos(a) * (rx - 1), y + Math.sin(a) * (ry - 1), x + Math.cos(a) * (rx + 1), y + Math.sin(a) * (ry + 1.4) + 1, i % 2 ? f : lit(f, 0.8)) } }
    const claw = (q: Pixels, x: number, y: number, f: RGB) => { q.ellipse(x, y - 2, 6, 3.8, f); for (const u of [-4, 0, 4]) { q.rect(x + u - 1, y, 2, 2, LINEN) } }
    const arm = (q: Pixels, at: Pt[], f: RGB) => { limb(q, at, 8, f); at.forEach(([x, y], i) => { if (i) { const [a, b] = at[i - 1]; for (const t of [0.3, 0.7]) q.line(a + (x - a) * t - 2, b + (y - b) * t, a + (x - a) * t - 3, b + (y - b) * t + 3, lit(f, 0.72)) } }) }
    const eye = (q: Pixels, x: number, y: number, size: number) => { if (dizzy) { q.ellipse(x, y, 4, 4, lit(SHINE, 0.8)); cross(q, x - 1.5, y - 1.5, INK); return } q.ellipse(x, y, size, hit ? size * 0.55 : size, SHINE); q.ellipse(x + (side ? 1.4 : 0), y + (wind ? -1 : 0.5), size * 0.4, hit ? 1.4 : size * 0.62, INK); q.set(x - 1, y - size * 0.5, WHITE) }
    const grin = (q: Pixels, x: number, y: number, n: number) => { q.rect(x, y, n * 3, 4, DARK); q.rect(x - 1, y - 1, 1, 2, DARK); q.rect(x + n * 3, y - 1, 1, 2, DARK); for (let i = 0; i < n; i++) q.poly([[x + i * 3, y], [x + i * 3 + 3, y], [x + i * 3 + 1.5, y + 3.5]], LINEN) }
    const post = (q: Pixels, x: number, y0: number, y1: number, f: RGB) => { q.rect(x - 2, y0, 4, y1 - y0, slab(f, x - 2, 4)); for (const t of [0.3, 0.62]) q.rect(x - 3, y0 + (y1 - y0) * t, 6, 2, lit(f, 1.2)); q.ellipse(x, y0 - 2, 2.8, 2.8, ball(GOLD, x, y0 - 2, 2.6, 2.6)) }
    const quilt: Fill = (x, y) => [hex('#5fa3c4'), hex('#f0c25a'), hex('#e58a9c'), hex('#8fc07a'), LINEN][(Math.floor((x + 200) / 5) + Math.floor((y - r + 200) / 5) * 2) % 5]
    // Those arms and legs that are behind it all.
    if (wind) { fuzz(p, cx + (side ? 6 : 0), foot - 14, side ? 23 : 21, 15, SHAG) }
    else if (side) { for (const [x, u] of [[cx - 14, -s], [cx + 14, s]]) { const lift = u > 0 && step < 4 ? 3 : 0; arm(p, [[x, r + 4], [x + (hit ? 6 : u * 5), foot - 10 - lift * 0.5], [x + (hit ? 14 : u * 7), foot - 4 - lift]], shag); claw(p, x + (hit ? 15 : u * 7) + 2, foot - 1 - lift, shag) } }
    if (!wind && !dizzy) { p.rect(l + 3, r + 4, w - 6, hit ? 9 : side ? 11 : 13, DARK); if (!hit) p.ellipse(cx, r + 14, half - 4, 6, DARK) }
    if (wind) { for (const u of side ? [-6, 18] : [-10, 10]) claw(p, cx + u, foot - 1, glee) }
    // Hangings at the back, headboard, pillow, sleeper, quilt.
    const bounce = hit ? 6 : 0, zed = step === 1 || step === 2 ? 1 : 0
    const sleeper = (q: Pixels, x: number, y: number) => {
      const night = hex('#7fb7d8'); if (side) { q.poly([[x - 4, y - 5], [x - 12, y - 8 + zed], [x - 15, y - 1], [x - 11, y - 3], [x - 3, y + 2]], night); q.ellipse(x - 15, y, 2.2, 2.2, WHITE) }
      orb(q, x, y, 6, 5.6, hex('#f0c4a4')); if (!side) { q.poly([[x - 6, y - 1], [x - 5, y - 5], [x, y - 8], [x + 7, y - 6], [x + 11, y + 1], [x + 8, y - 1], [x + 5, y - 2]], night); q.ellipse(x + 11, y + 2, 2.2, 2.2, WHITE); q.rect(x - 6, y - 2, 12, 2, WHITE); q.rect(x - 5, y + 1, 3, 1, INK); q.rect(x + 2, y + 1, 3, 1, INK); q.rect(x - 1, y + 3, 2, 1 + zed, ROSE); for (const u of pair(x, 3, 2)) q.rect(u, y + 2, 2, 1, hex('#ef9a8a')) }
      else { q.poly([[x - 5, y - 3], [x + 3, y - 6], [x + 5, y - 3], [x - 3, y + 2]], night); q.rect(x + 2, y - 1, 3, 1, INK); q.rect(x + 5, y + 1, 2, 2, hex('#f0c4a4')); q.rect(x + 3, y + 3, 2, 1 + zed, ROSE); q.set(x + 1, y + 1, hex('#ef9a8a')) }
    }
    const canopy = () => { const c = lit(DRAPE, 1.2); before(p, q => { q.poly([[l - 1, top + 2], [l + 4, top - 2], [l + w - 4, top - 2], [l + w + 1, top + 2]], c); for (let i = 0; i * 6 < w + 2; i++) { const x = l - 1 + i * 6, wide = Math.min(6, l + w + 1 - x); q.rect(x, top + 1, wide, 6, i % 2 ? DRAPE : lit(DRAPE, 0.85)); q.ellipse(x + wide / 2, top + 7 + ((i + step) % 2), wide / 2, 2.4, i % 2 ? DRAPE : lit(DRAPE, 0.85)) } q.rect(l - 1, top + 2, w + 2, 1, GOLD) }) }
    if (side) {
      post(p, l + 2, top - 2, r + 6, deep); post(p, l + w - 3, top - 2, r + 6, deep)
      p.poly([[l + 1, r - 22], [l + 6, r - 25], [l + 6, r + 4], [l + 1, r + 4]], OAK); before(p, q => { q.poly([[l + 6, r - 13], [l + 12, r - 17], [l + 19, r - 12], [l + 18, r - 7], [l + 6, r - 7]], LINEN); q.poly([[l + 9, r - 7], [l + 18, r - 7], [l + 18, r - 9], [l + 12, r - 10]], lit(LINEN, 0.8)) })
      before(p, q => sleeper(q, l + 17, r - 15 - bounce)); before(p, q => { q.poly([[l + 20, r - 9 - bounce], [l + 28, r - 16 - bounce - zed], [l + 42, r - 14 - bounce], [l + 60, r - 11 - bounce * 0.6], [l + w - 5, r - 12 - bounce * 0.4], [l + w - 4, r + 3], [l + 8, r + 3], [l + 8, r - 6]], quilt); q.line(l + 21, r - 9 - bounce, l + 28, r - 15 - bounce - zed, WHITE, 2) })
      before(p, q => { q.poly([[l + w - 6, r - 14], [l + w - 1, r - 12], [l + w - 1, r + 5], [l + w - 6, r + 5]], OAK); q.rect(l, r, w, 5, slab(OAK, l, w)); q.rect(l, r, w, 1, oak); for (let x = l + 8; x < l + w - 6; x += 9) q.rect(x, r + 2, 4, 1, deep) })
      for (const x of [l - 1, l + w]) before(p, q => post(q, x, top - 2, r + 9, OAK)); canopy()
      before(p, q => { q.poly([[l + 1, top + 8], [l + 11, top + 8], [l + 6, r - 20], [l + 8, r - 12], [l + 1, r - 12]], DRAPE); q.rect(l + 2, r - 21, 5, 2, GOLD); q.line(l + 4, top + 9, l + 3, r - 22, lit(DRAPE, 0.7)) })
    } else {
      p.rect(l + 4, top + 6, w - 8, r - top - 6, lit(DRAPE, 0.6)); for (let x = l + 6; x < l + w - 5; x += 5) p.rect(x, top + 8, 1, r - top - 12, lit(DRAPE, 0.45))
      before(p, q => { q.ellipse(cx, r - 14, 18, 13, slab(OAK, cx - 18, 36)); q.ellipse(cx, r - 14, 14, 9.5, lit(OAK, back ? 1.12 : 0.8)); q.rect(cx - 18, r - 14, 36, 16, slab(OAK, cx - 18, 36)); q.ellipse(cx, r - 27, 3, 2.4, GOLD) })
      if (back) { p.poly([[cx, r - 9], [cx - 6, r - 15], [cx - 4, r - 19], [cx, r - 16], [cx + 4, r - 19], [cx + 6, r - 15]], DRAPE); for (const u of [-13, 12]) p.rect(cx + u, r - 12, 1, 14, deep) }
      else {
        before(p, q => { q.ellipse(cx, r - 13, 14, 6, LINEN); q.rect(cx + 6, r - 12, 6, 3, lit(LINEN, 0.82)) }); before(p, q => sleeper(q, cx, r - 16 - bounce)); before(p, q => { q.poly([[cx - 20, r - 6], [cx - 14, r - 10 - bounce], [cx - 5, r - 11 - bounce - zed], [cx + 5, r - 11 - bounce - zed], [cx + 14, r - 10 - bounce], [cx + 20, r - 6], [cx + 20, r], [cx - 20, r]], quilt); q.rect(cx - 12, r - 11 - bounce, 24, 2, WHITE) })
        before(p, q => { q.poly([[l + 3, r - 4], [cx - 10, r - 6], [cx, r - 9], [cx + 10, r - 6], [l + w - 3, r - 4], [l + w - 3, r + 6], [l + 3, r + 6]], slab(OAK, l, w)); q.rect(l + 5, r + 4, w - 10, 1, deep); q.poly([[cx, r + 3], [cx - 5, r - 2], [cx - 3, r - 5], [cx, r - 3], [cx + 3, r - 5], [cx + 5, r - 2]], DRAPE); for (const u of pair(cx, 9, 10)) { q.rect(u, r - 2, 10, 4, deep); q.rect(u + 1, r - 1, 8, 2, oak) } })
      }
      if (back) before(p, q => q.rect(l + 3, r, w - 6, 6, slab(OAK, l, w)))
      for (const x of [l + 1, l + w - 1]) before(p, q => { q.poly([[x - 1, top + 6], [x + (x < cx ? 11 : -11), top + 6], [x + (x < cx ? 4 : -4), r - 22], [x + (x < cx ? 5 : -5), r - 10], [x - 1, r - 10]], x < cx ? DRAPE : lit(DRAPE, 0.8)); q.rect(x < cx ? x + 1 : x - 5, r - 23, 5, 2, GOLD) })
      for (const x of [l, l + w]) before(p, q => post(q, x, top - 2, r + 9, OAK)); canopy()
    }
    // What lives underneath.
    if (dizzy) { before(p, q => { q.ellipse(cx + (side ? 20 : 0), foot - 4, side ? 14 : 19, 5.5, SHAG); if (!back) { for (const u of side ? [16, 26] : [-7, 7]) eye(q, cx + u, foot - 5, 4); q.poly([[cx + (side ? 32 : -2), foot - 2], [cx + (side ? 40 : 3), foot - 2], [cx + (side ? 41 : 4), foot + 1], [cx + (side ? 33 : -3), foot + 1]], ROSE) } }); before(p, q => { for (const u of side ? [-26, 5] : [-25, 25]) { claw(q, cx + u, foot - 1, SHAG) } }); return }
    if (wind) {
      const y = foot - 17, ends: Pt[][] = side ? [[[cx - 10, y + 4], [cx - 24, y - 2], [cx - 22, r + 4]], [[cx + 20, y + 4], [cx + 32, y - 2], [cx + 28, r + 4]]] : [[[cx - 15, y + 4], [cx - 27, y - 2], [cx - 20, r + 5]], [[cx + 15, y + 4], [cx + 27, y - 2], [cx + 20, r + 5]]]
      for (const e of ends) before(p, q => { arm(q, e, SHAG); q.ellipse(e[2][0], e[2][1] + 1, 5.5, 4, glee); for (const u of [-3, 0, 3]) q.rect(e[2][0] + u - 1, e[2][1] - 4, 2, 3, LINEN) })
      if (!back) { for (const u of side ? [12, 23] : [-8, 8]) eye(p, cx + u, y, side && u > 20 ? 4.4 : 5.4); grin(p, cx + (side ? 10 : -9), y + 9, side ? 5 : 6) } else p.poly([[cx - 3, foot - 8], [cx + 3, foot - 8], [cx + 8, foot - 3], [cx + 2, foot - 2]], shag)
      return
    }
    if (hit) { if (!back) { for (const u of side ? [16, 27] : [-8, 8]) eye(p, cx + u, foot - 4, 4) } before(p, q => { for (const u of [-1, 1]) { arm(q, [[cx + u * (half - 6), r + 7], [cx + u * (half + 4), foot - 6]], SHAG); claw(q, cx + u * (half + (side ? 6 : 8)), foot - 1, SHAG) } }); return }
    if (!back) { const by0 = r + 11; for (const u of side ? [20, 30] : [-8, 8]) eye(p, cx + u, by0 - 1, side ? 4 : 4.6); grin(p, cx + (side ? 18 : -7), by0 + 5, side ? 5 : 5) }
    for (const u of side ? [-1, 1] : [-1, 1]) {
      const step1 = side ? (u < 0 ? s : -s) : u * s, lift = step1 > 0 ? 3 : 0, x = side ? cx + (u < 0 ? -28 : 4) : cx + u * 20
      before(p, q => { if (side) { arm(q, [[x, r + 6], [x + step1 * 5 - 2, foot - 11 - lift], [x + step1 * 8, foot - 4 - lift]], SHAG); claw(q, x + step1 * 8 + 2, foot - 1 - lift, glee) } else { arm(q, [[x, r + 6], [x + u * 7, foot - 12 - lift], [x + u * 4, foot - 4 - lift]], u < 0 ? SHAG : lit(SHAG, 0.85)); claw(q, x + u * 4, foot - 1 - lift, back ? SHAG : glee) } })
    }
  }, spark(p, view, step) {
    const side = view === 'side', zed = (x: number, y: number, n: number) => { p.rect(x, y, n, 1, WHITE); p.rect(x, y + n - 1, n, 1, WHITE); for (let i = 0; i < n; i++) p.set(x + n - 1 - i, y + i, WHITE) }
    if (view !== 'back' && step !== POSE.strike) { const x = side ? 38 : 62, y = [47, 46, 45, 46, 33, 0, 58][step]; zed(x, y, 3); if (step !== 0) zed(x + 5, y - 5 - step % 2, 4) }
    if (step === POSE.strike) for (let i = 0; i < 60; i++) { const a = i * 0.105, x = 52 + Math.cos(a) * 49, y = 86 + Math.sin(a) * 4; if (i % 5 < 3) p.rect(x, y, 2, 1, i % 2 ? WHITE : hex('#d8c8a8')) }
    if (step === POSE.dizzy) stars(p, side ? 72 : 52, 80, side ? 18 : 24)
  } },

  /** Long, thin, on stilts under a coat of stars, and says that it is the moon. From behind one sees the planks. */
  otherMoon: { w: 108, h: 86, body: 31, glow: 0.3, paint(p, view, step) {
    const cx = 52, foot = 84, side = view === 'side', back = view === 'back', s = legs(step), d = sink(step) * (step < 4 ? 1 : 0), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, deep = lit(NIGHT, 0.7), hip = 56 + d, lean = side ? (wind ? -4 : hit ? 6 : 0) : 0
    const sky: Fill = (x, y) => ((x * 5 + y * 11) % 37 === 0 ? MOON : x < cx - 4 + lean ? lit(NIGHT, 1.25) : x > cx + 4 + lean ? deep : NIGHT)
    const sock: Fill = (_, y) => (Math.floor(y / 3) % 2 ? LINEN : hex('#62aebc'))
    // Stilts, with the soles of somebody much smaller halfway up.
    const stilt = (x: number, to: number, lift: number, f: number) => { limb(p, [[x, hip - 4], [x + (to - x) * 0.35, hip + 9]], 4, sock); bar(p, [x + (to - x) * 0.3, hip + 6], [to, foot - lift], 3, lit(WOOD, 1.15 * f)); p.rect(x + (to - x) * 0.4 - 3, hip + 11, 7, 2, lit(WOOD, 0.7)); p.rect(x + (to - x) * 0.4 - 2, hip + 9, side ? 6 : 5, 2, DARK); p.rect(to - 2, foot - lift - 1, 5, 2, lit(WOOD, 0.6)) }
    if (side) { stilt(cx - 1, cx - 2 - s * 9 - (hit ? 8 : 0), s > 0 ? 2 : 0, 0.75); stilt(cx + 1, cx + 2 + s * 9 + (hit ? 9 : 0), s < 0 ? 2 : 0, 1) }
    else { stilt(cx - 4, cx - 7 - (dizzy ? 5 : 0), s > 0 ? 4 : 0, 1); stilt(cx + 4, cx + 7 + (dizzy ? 5 : 0), s < 0 ? 4 : 0, 0.8) }
    const sy = 33 + d + (dizzy ? 2 : 0)
    if (side) p.poly([[cx - 4 + lean, sy], [cx + 4 + lean, sy], [cx + 6, hip - 6], [cx + 6, hip + 2], [cx, hip - 1], [cx - 8 - s, hip + 7], [cx - 11 - s, hip + 5], [cx - 6, hip - 8]], sky)
    else { p.poly([[cx - 7, sy], [cx + 7, sy], [cx + 7, hip - 8], [cx + 11 + s, hip + 5], [cx + 4, hip + 7], [cx, hip - 2], [cx - 4, hip + 7], [cx - 11 + s, hip + 5], [cx - 7, hip - 8]], sky); if (!back) { p.line(cx, sy + 3, cx, hip - 3, deep); for (const y of [40, 46, 52]) p.rect(cx - 3, y + d, 2, 2, GOLD) } else p.rect(cx - 4, hip - 9, 8, 2, GOLD) }
    // The head: a sickle sawn out of a board, and a nightcap on its upper horn.
    const hx = cx + lean + (side ? 2 : 0), hy = 21 + d, R = 12.5
    const cap = (q: Pixels, x: number, y: number, u: number) => { q.poly([[x - 5, y + 2], [x - 3, y - 4], [x + u * 3, y - 7], [x + u * 11, y - 5 + s], [x + u * 15, y + 6 + s], [x + u * 10, y + s], [x + 5, y + 2]], (a, b) => ((a * u + b + 80) % 6 < 3 ? LINEN : hex('#62aebc'))); q.rect(x - 6, y + 1, 12, 3, LINEN); q.ellipse(x + u * 15, y + 8 + s, 2.6, 2.6, FLAME) }
    const sickle = (q: Pixels, x: number, y: number, u: number, f: Fill) => { for (let j = -13; j < 13; j++) for (let i = -13; i < 13; i++) if (Math.hypot(i + 0.5, j + 0.5) <= R && Math.hypot(i + 0.5 - u * 7.5, j + 0.5 + 0.5) > 9.8) q.rect(x + i, y + j, 1, 1, f) }
    const glow: Fill = (x, y) => { const t = Math.hypot(x - hx + 3, y - hy + 4); return t < 7 ? lit(MOON, 1.4) : t > 12 ? lit(MOON, 0.84) : MOON }
    if (dizzy) {
      // Under the moon there was a mole.
      before(p, q => { orb(q, cx, 27, 7, 6.4, hex('#8a7488')); if (!back) { const x = side ? cx + 7 : cx; q.ellipse(x, 29, 3, 2.4, ROSE); if (side) { q.rect(cx + 2, 25, 4, 3, LENS); cross(q, cx + 2, 25, INK) } else for (const u of pair(cx, 1, 4)) { q.rect(u, 24, 4, 4, LENS); cross(q, u + 0.5, 24, INK) } } })
      before(p, q => { const x = side ? cx - 15 : cx - 21; if (!side) q.ellipse(x, 24, R, R, back ? (_, b) => (b % 6 === 0 ? lit(WOOD, 0.6) : WOOD) : DIM); if (!back) { sickle(q, x, 24, 1, lit(MOON, 0.9)); q.rect(x - 9, 22, 2, 1, INK); q.line(x - 7, 28, x - 5, 30, INK) } cap(q, x + 2, 11, -1) })
    } else if (back) {
      before(p, q => { const plank: Fill = (_, y) => (y % 6 === 0 ? lit(WOOD, 0.6) : y % 6 < 3 ? lit(WOOD, 1.15) : WOOD); q.ellipse(hx, hy, R, R, plank); q.rect(hx - 2, hy - 8, 4, 22, lit(WOOD, 0.8)); for (const v of [-6, 5]) bar(q, [hx - 9, hy + v], [hx + 9, hy + v], 3, lit(WOOD, 1.3)); for (const [a, b] of [[7, -7], [7, 4], [-8, -7], [-8, 4]]) q.set(hx + a, hy + b, STEEL) })
      // Whose ears are those?
      before(p, q => { orb(q, hx - 3, hy + 9, 4.6, 4, hex('#8a7488')) }); before(p, q => cap(q, hx - 1, hy - 11, 1))
    } else {
      if (!side) { p.ellipse(hx, hy, R, R, (x, y) => ((x * 3 + y * 5) % 29 === 0 ? lit(DIM, 1.2) : DIM)) }
      before(p, q => { sickle(q, hx, hy, 1, glow); if (side) { q.poly([[hx - 2.4, hy - 2], [hx + 3, hy + 1], [hx - 2, hy + 3]], glow); q.set(hx + 1, hy + 2, lit(MOON, 0.7)) } })
      const gape = wind || hit
      if (side) { p.rect(hx - 6, hy - 5, 3, hit ? 4 : 3, INK); p.set(hx - 6, hy - 5, WHITE); p.line(hx - 8, hy - 8, hx - 3, hy - 7, lit(MOON, 0.55)); p.line(hx - 8, hy + 4, hx - 5, hy + 6, INK); p.line(hx - 5, hy + 6, hx - 1, hy + 5, INK); if (gape) p.rect(hx - 6, hy + 5, 4, 3, INK); p.ellipse(hx - 8, hy + 1, 1.6, 1.4, hex('#f0a86a')) }
      else { p.rect(hx - 6, hy - 4, 3, 4, INK); p.set(hx - 6, hy - 4, WHITE); p.rect(hx + 3, hy - 4, 3, 4, SHINE); p.rect(hx + 4, hy - 3, 2, 2, INK); p.line(hx - 7, hy - 7, hx - 3, hy - 6, lit(MOON, 0.55)); p.line(hx + 2, hy - 6, hx + 6, hy - 7, lit(DIM, 0.5)); p.rect(hx - 7, hy + 4, 1, 1, INK); p.rect(hx - 6, hy + 5, 12, 1, INK); p.rect(hx + 6, hy + 4, 1, 1, INK); if (gape) p.rect(hx - 4, hy + 5, 8, 4, INK); else p.rect(hx - 3, hy + 6, 6, 1, INK); for (const u of [-4, 0, 3]) p.set(hx + u, hy + 5, LINEN); p.ellipse(hx - 7.5, hy + 2, 1.6, 1.3, hex('#f0a86a')) }
      before(p, q => cap(q, hx + (side ? 1 : 0), hy - 12, -1))
    }
    // The rod, and a star on the end of its line.
    const u = back ? -1 : 1, cane = hex('#c79a5a'), [hand, tip]: [Pt, Pt] = dizzy ? [[cx + u * 13, 58], [cx + u * 34, 80]] : wind ? (side ? [[cx - 12, 30], [cx - 34, 8]] : [[cx + u * 14, 26], [cx + u * 28, 6]]) : hit ? (side ? [[cx + 20, 40], [cx + 44, 34]] : [[cx + u * 13, 44], [cx + u * 25, 52]]) : side ? [[cx + 12, 46 + d], [cx + 32, 16 + d + s]] : [[cx + u * 13, 47 + d], [cx + u * 25, 14 + d + s]]
    const sh: Pt = [cx + lean + (side ? 0 : u * 7), sy + 4]
    if (!side) { const o: Pt = dizzy ? [cx - u * 13, 56] : wind ? [cx - u * 16, 40] : [cx - u * 12, 50 + d - s]; before(p, q => { limb(q, [[cx - u * 7, sy + 4], [cx - u * 13, sy + 11], o], 4.4, back ? NIGHT : lit(NIGHT, 1.15)); q.ellipse(o[0], o[1] + 1, 2.6, 2.6, LINEN) }) }
    before(p, q => { bar(q, [hand[0] - (tip[0] - hand[0]) * 0.2, hand[1] - (tip[1] - hand[1]) * 0.2], tip, 2, cane); limb(q, [sh, [(sh[0] + hand[0]) / 2 + (wind ? 0 : 1), (sh[1] + hand[1]) / 2 + (wind ? 5 : 3)], hand], 4.4, side ? lit(NIGHT, 1.2) : deep); q.ellipse(hand[0], hand[1], 2.8, 2.8, LINEN) })
  }, spark(p, view, step) {
    const cx = 52, side = view === 'side', u = view === 'back' ? -1 : 1, d = step < 4 ? step % 2 : 0, s = legs(step), pale = hex('#cfd6f4')
    const star = (x: number, y: number) => { x = Math.round(x); y = Math.round(y); p.rect(x - 3, y, 7, 1, FLAME); p.rect(x, y - 3, 1, 7, FLAME); p.rect(x - 1, y - 1, 3, 3, WHITE); p.set(x - 2, y + 2, FLAME); p.set(x + 2, y + 2, FLAME) }
    if (step === POSE.dizzy) { p.line(cx + u * 34, 80, cx + u * 42, 81, pale); star(cx + u * 44, 81); stars(p, cx, 13, 11) }
    else if (step === POSE.windup) { const [x, y] = side ? [18, 8] : [cx + u * 28, 6]; p.line(x, y, x + (side ? -4 : u * 6), y + 14, pale); p.line(x + (side ? -4 : u * 6), y + 14, x + (side ? 4 : u * 4), y + 24, pale); star(x + (side ? 4 : u * 4), y + 26) }
    else if (step === POSE.strike) { const [x, y] = side ? [96, 34] : [cx + u * 25, 52]; p.line(x, y, x + (side ? 6 : u * 3), y + 22, pale); star(x + (side ? 6 : u * 3), y + 24); if (side) for (let i = 0; i < 20; i++) { const a = 0.12 + i * 0.075; p.set(60 + Math.cos(a) * 36, 34 - Math.sin(a) * 27, i % 2 ? pale : WHITE) } }
    else { const x = cx + (side ? 32 : u * 25), y = 16 + d + s - (side ? 0 : 2), e = x + s * 3; p.line(x, y, e, y + 21, pale); star(e, y + 23) }
  } },

  /** The Highwaymouse: tricorn, mask and a red coat, lantern in hand, on the back of a cat who agreed to this for reasons of her own. */
  crumpet: { w: 76, h: 54, body: 31, glow: 0.06, paint(p, view, step) {
    const cx = 38, foot = 52, side = view === 'side', back = view === 'back', s = legs(step), d = sink(step) * (step < 4 ? 1 : 0), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, dim = lit(CAT, 0.72), sockF = LINEN, eyeC = LURK, trim = GOLD
    /** The rider, sitting at x, y. */
    const mouse = (q: Pixels, x: number, y: number, fallen = false) => {
      if (side) q.poly([[x - 3, y - 9], [x + 2, y - 10], [x - 4, y - 1], [x - 10, y + (step % 2 ? 1 : -1)], [x - 12, y - 5 + (step % 2)]], hex('#5a72b8')); else if (back) q.poly([[x - 5, y - 9], [x + 5, y - 9], [x + 7 + s, y + 1], [x - 7 + s, y + 1]], slab(hex('#5a72b8'), x - 7, 14)); else for (const u of [-1, 1]) q.poly([[x + u * 4, y - 9], [x + u * 8, y - 1], [x + u * 4, y]], hex('#4a5f9c'))
      if (!back) { q.poly([[x - 4, y - 9], [x + 4, y - 9], [x + 5, y + 1], [x - 5, y + 1]], slab(COAT, x - 5, 10)); if (!side) { q.rect(x - 1, y - 8, 2, 8, LINEN); q.set(x - 3, y - 5, trim); q.set(x + 2, y - 5, trim) } else q.rect(x + 2, y - 8, 2, 3, LINEN) }
      for (const u of side ? [-4] : [-6, 6]) { q.ellipse(x + u, y - 16, 4, 4, MOUSE); if (!back) q.ellipse(x + u, y - 16, 2.4, 2.6, hex('#e8a0a4')) }
      orb(q, x, y - 13, 5.4, 4.6, MOUSE)
      if (side) { q.poly([[x + 3, y - 15], [x + 10, y - 11], [x + 3, y - 9]], MOUSE); q.rect(x + 9, y - 12, 2, 2, ROSE); q.rect(x, y - 15, 6, 3, DARK); q.rect(x + 3, y - 15, 2, 2, fallen ? IRON : WHITE); q.line(x + 7, y - 9, x + 4, y - 7, lit(MOUSE, 1.4)) }
      else if (!back) { q.rect(x - 5, y - 15, 10, 3, DARK); if (fallen) { cross(q, x - 4, y - 15, WHITE); cross(q, x + 1, y - 15, WHITE) } else for (const u of pair(x, 1, 2)) { q.rect(u, y - 15, 2, 2, WHITE); q.set(u + 1, y - 14, INK) } q.rect(x - 1, y - 11, 2, 1, ROSE); q.set(x - 1, y - 10, WHITE); q.set(x, y - 10, WHITE) }
      const h = hex('#4a3f5e'); q.poly([[x - 8, y - 18], [x - 4, y - 19], [x, y - 23], [x + 4, y - 19], [x + 8, y - 18], [x + 3, y - 15.5], [x - 3, y - 15.5]], h); q.line(x - 7, y - 18, x - 3, y - 16, trim); q.line(x - 3, y - 16, x + 3, y - 16, trim); q.line(x + 3, y - 16, x + 7, y - 18, trim); q.line(x - 3, y - 20, x - 7, y - 24 - (step % 2), LINEN, 2)
    }
    const face = (q: Pixels, x: number, y: number, tilt = 0) => {
      for (const u of side ? [-3, 4] : [-6, 6]) { q.poly([[x + u - 3.4, y - 3], [x + u + (side ? 0 : u / 5), y - 11 + (wind ? 2 : 0)], [x + u + 3.4, y - 3]], CAT); if (!back) q.rect(x + u - 1, y - 7 + (wind ? 1 : 0), 2, 3, hex('#d98ca0')) }
      orb(q, x, y, side ? 8 : 9, 7, CAT); if (back) return
      if (side) { q.ellipse(x + 6.5, y + 3, 3.6, 2.8, sockF); q.rect(x + 9, y + 1, 2, 1, ROSE); if (dizzy) q.rect(x + 3, y - 1, 4, 1, eyeC); else { q.rect(x + 2, y - 3 + tilt, 5, wind || hit ? 5 : 3, eyeC); q.rect(x + 5, y - 3, 1, wind || hit ? 5 : 3, INK); if (wind) q.rect(x + 4, y - 3, 3, 4, INK) } q.line(x + 5, y + 4, x + 1, y + 6, lit(CAT, 1.5)) }
      else {
        for (const u of pair(x, 0, 4)) q.ellipse(u + 2, y + 3, 2.8, 2.2, sockF); q.rect(x - 1, y + 1, 2, 1, ROSE); q.set(x - 1, y + 3, INK); q.set(x, y + 3, INK)
        for (const u of pair(x, 2, 5)) { if (dizzy) { q.rect(u, y - 1, 5, 1, eyeC); continue } const big = wind || hit; q.rect(u, y - (big ? 4 : 2), 5, big ? 5 : 3, eyeC); q.rect(u + (big && wind ? 1 : 2), y - (big ? 4 : 2), wind ? 3 : 1, big ? 5 : 3, INK); if (!big) q.rect(u, y - 3, 5, 1, dim) }
        for (const u of [-1, 1]) { q.line(x + u * 6, y + 3, x + u * 11, y + 2, lit(CAT, 1.6)); q.line(x + u * 6, y + 4, x + u * 11, y + 6, lit(CAT, 1.6)) }
      }
    }
    const collar = (q: Pixels, x: number, y: number, w: number) => { q.rect(x - w / 2, y, w, 2, COAT); q.ellipse(x + (side ? 1 : 0), y + 2.5, 1.8, 1.8, GOLD) }
    if (dizzy) {
      // She has lost interest, and washes. He is where she left him.
      const m = cx + 20; before(p, q => bend(q, [[cx - 14, foot - 4], [cx - 30, foot + 1], [cx - 27, foot - 12]], 2.6, 2, () => dim))
      p.ellipse(cx - 8, foot - 8, 10, 9, ball(CAT, cx - 8, foot - 8, 10, 9)); p.poly([[cx - 15, foot - 10], [cx - 12, foot - 24], [cx - 1, foot - 24], [cx + 1, foot - 8]], slab(CAT, cx - 15, 16)); if (!back) p.ellipse(cx - 4, foot - 14, 3.4, 6, sockF); p.rect(cx - 6, foot - 1, 8, 2, sockF)
      before(p, q => face(q, cx - 6, foot - 28)); if (!back) before(p, q => { limb(q, [[cx, foot - 15], [cx + 6, foot - 20], [cx + 2, foot - 24]], 4, CAT); q.ellipse(cx + 2, foot - 25, 2.6, 2.6, sockF) })
      before(p, q => { q.poly([[m - 8, foot], [m - 3, foot - 9], [m + 4, foot - 9], [m + 9, foot]], slab(COAT, m - 8, 16)); mouse(q, m, foot, true); q.rect(m - 7, foot - 1, 5, 2, DARK); q.rect(m + 3, foot - 1, 5, 2, DARK) }); return
    }
    if (side) {
      const y = wind ? foot - 10 : hit ? foot - 19 : foot - 15 + d
      if (hit) {
        // The leap, claws first, the rider holding on by the scruff.
        bend(p, [[cx - 17, y + 4], [cx - 28, y + 2], [cx - 33, y - 8]], 2.6, 1.8, () => CAT)
        limb(p, [[cx - 11, y + 4], [cx - 19, y + 11], [cx - 27, foot - 2]], 4.4, dim); limb(p, [[cx - 8, y + 5], [cx - 14, y + 13], [cx - 21, foot - 1]], 4.4, CAT); p.ellipse(cx - 27, foot - 2, 3, 2.2, sockF); p.ellipse(cx - 21, foot - 1, 3, 2.2, sockF)
        bar(p, [cx - 12, y + 3], [cx + 12, y - 4], 13, slab(CAT, cx - 18, 36)); p.ellipse(cx - 11, y + 3, 8, 7.4, CAT); p.ellipse(cx + 11, y - 3, 7, 6.8, CAT); p.ellipse(cx + 6, y + 3, 6, 2.4, sockF)
        for (const [a, b] of [[24, -2], [27, 5]]) { limb(p, [[cx + 12, y + 1], [cx + a, y + b]], 4.4, b < 0 ? dim : CAT); p.ellipse(cx + a + 2, y + b, 3.2, 3, sockF); for (const v of [-2, 0, 2]) p.rect(cx + a + 4, y + b + v, 2, 1, WHITE) }
        before(p, q => mouse(q, cx - 6, y - 4)); before(p, q => { limb(q, [[cx - 4, y - 10], [cx + 5, y - 8]], 3, COAT); q.ellipse(cx + 6, y - 8, 1.6, 1.6, MOUSE) }); before(p, q => { q.line(cx - 10, y - 11, cx - 17, y - 17, lit(WOOD, 1.2)); lantern(q, cx - 18, y - 17) }); before(p, q => face(q, cx + 17, y - 9)); return
      }
      const rear = wind ? -6 : 0, chest = wind ? 3 : 0
      bend(p, [[cx - 15, y - 2 + rear], [cx - 27, y - 1 + rear], [cx - 27 + s * 2 + (wind ? 3 : 0), y - 15 + rear]], 2.6, 2, i => (i > 21 ? sockF : CAT))
      for (const [x, u, f] of [[-11, -s, dim], [10, s, dim], [-14, s, CAT], [7, -s, CAT]] as [number, number, RGB][]) { const lift = u > 0 ? 2 : 0, top = x < 0 ? y + 2 + rear : y + 2; if (wind && x > 0) { limb(p, [[cx + x, y + 4], [cx + x + 8, foot - 2]], 4, f); p.ellipse(cx + x + 10, foot - 1, 3, 2, sockF) } else { limb(p, [[cx + x, top], [cx + x + u * 2 - (x < 0 ? 2 : 0), (top + foot) / 2], [cx + x + u * 5, foot - 3 - lift]], 4, f); p.rect(cx + x + u * 5 - 2, foot - 3 - lift, 6, 3, sockF) } }
      p.poly([[cx - 16, y - 6 + rear], [cx + 12, y - 5 + chest], [cx + 14, y + 5 + chest / 2], [cx - 14, y + 5 + rear / 2]], slab(CAT, cx - 16, 40)); p.ellipse(cx - 11, y + rear, 8, 7, ball(CAT, cx - 11, y + rear, 8, 7)); p.ellipse(cx + 10, y + chest, 7, 6.4, CAT); p.ellipse(cx + 14, y + 2 + chest, 3.4, 4, sockF)
      before(p, q => { q.poly([[cx - 8, y - 6 + rear / 2], [cx + 4, y - 6 + rear / 4], [cx + 3, y + 1 + rear / 4], [cx - 7, y + rear / 2]], hex('#8a4a6a')); q.rect(cx - 7, y + rear / 2, 10, 1, GOLD) })
      const my = y - 5 + rear / 2; before(p, q => mouse(q, cx - 3, my)); before(p, q => { q.line(cx + 5, my - 4, cx + 8, my - 17 + (wind ? 4 : 0), lit(WOOD, 1.2)); q.line(cx + 8, my - 17 + (wind ? 4 : 0), cx + 12, my - 17 + (wind ? 4 : 0), lit(WOOD, 1.2)); lantern(q, cx + 12 + s, my - 16 + (wind ? 4 : 0)); limb(q, [[cx - 2, my - 6], [cx + 4, my - 5]], 3, COAT); q.ellipse(cx + 5, my - 5, 1.7, 1.7, MOUSE) })
      before(p, q => { q.rect(cx - 2, my, 3, 5, lit(COAT, 0.7)); q.rect(cx - 2, my + 4, 5, 2, DARK) })
      before(p, q => { collar(q, cx + 14, y + 1 + chest, 6); face(q, cx + 19, y - 7 + chest * 2 + (step === 2 ? 1 : 0)) }); return
    }
    const y = foot - 15 + d + (wind ? 4 : hit ? -2 : 0), u = back ? -1 : 1
    if (!back) bend(p, [[cx + 6, y], [cx + 20, y + 2], [cx + 18 + s * 2, y - 16 - (wind ? 5 : 0)]], 2.6, 2, i => (i > 22 ? sockF : CAT))
    for (const x of pair(cx, 2, 5)) { const lift = (x < cx ? s : -s) > 0 ? 3 : 0, out = hit && !back ? (x < cx ? -6 : 6) : 0; limb(p, [[x + 2.5, y + 2], [x + 2.5 + out, (hit && !back ? foot - 6 : foot - 4) - lift]], 5, x < cx ? CAT : dim); p.ellipse(x + 2.5 + out, (hit && !back ? foot - 4 : foot - 1.5) - lift, hit && !back ? 4.6 : 3.4, hit && !back ? 4 : 2.4, sockF); if (hit && !back) for (const v of [-2, 0, 2]) p.rect(x + 2 + out + v, foot - 1, 1, 3, WHITE) }
    orb(p, cx, y, 9.5, 8, CAT); if (!back) p.ellipse(cx, y + 3, 4.6, 5, sockF)
    const my = y - (back ? 5 : 9), light = (q: Pixels) => { const x = cx + u * 14; q.line(cx + u * 8, my - 4, cx + u * 10, my - 17, lit(WOOD, 1.2)); q.line(cx + u * 10, my - 17, x, my - 17, lit(WOOD, 1.2)); lantern(q, x + s, my - 16); limb(q, [[cx + u * 4, my - 7], [cx + u * 8, my - 5]], 3, COAT); q.ellipse(cx + u * 8, my - 5, 1.8, 1.8, MOUSE) }
    if (back) { before(p, q => face(q, cx, y - 6)); before(p, light); before(p, q => mouse(q, cx, my + 1)); before(p, q => { for (const x of pair(cx, 5, 3)) { q.rect(x, my - 1, 3, 5, lit(COAT, 0.7)); q.rect(x, my + 4, 3, 2, DARK) } }); before(p, q => bend(q, [[cx, y + 2], [cx + 3 + s * 3, y - 2], [cx - 14 + s * 2, y - 8 - (wind ? 6 : 0)]], 2.6, 2, i => (i > 16 ? sockF : CAT))) }
    else { before(p, light); before(p, q => mouse(q, cx, my)); before(p, q => { collar(q, cx, y + 1, 11); face(q, cx, y - 5 + (step === 2 ? 1 : 0)) }) }
  }, spark(p, view, step) { if (step === POSE.dizzy) stars(p, 58, 26, 9); if (step === POSE.strike && view === 'side') for (const [x, y, w] of [[4, 30, 9], [1, 36, 11], [6, 42, 6]]) p.rect(x, y, w, 1, WHITE) } },

  /** An owl in a shawl with spectacles as big as saucers, who has come about the cards you have had out since Tuesday. */
  overdue: { w: 64, h: 60, body: 31, glow: 0.12, paint(p, view, step) {
    const cx = 32, foot = 57, side = view === 'side', back = view === 'back', s = legs(step), d = sink(step) * (step < 4 ? 1 : 0), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, dim = lit(OWL, 0.68), y = 40 + d, claws = hex('#e59a3c'), up = wind || hit
    const plume: Fill = (a, b) => { const t = (a * 2 + (Math.floor(b / 4) % 2) * 3 + 60) % 7; return b % 4 === 0 && t < 3 ? dim : a < cx - 6 ? lit(OWL, 1.2) : a > cx + 7 ? lit(OWL, 0.8) : OWL }
    for (const [x, k] of side ? [[cx - 4 - s * 3, s], [cx + 2 + s * 3, -s]] : [[cx - 6, s], [cx + 6, -s]]) { const l = k > 0 ? 3 : 0; p.rect(x - 1, foot - 5 - l, 2, 4, claws); for (const u of side ? [-2, 1, 4] : [-3, 0, 3]) p.line(x, foot - 2 - l, x + u, foot - l, claws, 2) }
    // Tail, and a round stomach with rows of down.
    if (side) p.poly([[cx - 9, y + 4], [cx - 18, y + 13 + s], [cx - 13, y + 15 + s], [cx - 4, y + 12]], dim)
    p.ellipse(cx, y, side ? 12 : 14, 14, plume); if (!back) { const x = side ? cx + 5 : cx; p.ellipse(x, y + 3, side ? 6.4 : 9, 10, DOWN); for (let j = 0; j < 4; j++) for (let i = -2; i <= 2; i++) if (Math.abs(i) < 3 - (j > 2 ? 1 : 0) - (side ? 1 : 0)) { p.set(x + i * 4 + (j % 2) * 2 - 1, y - 1 + j * 4, dim); p.set(x + i * 4 + (j % 2) * 2, y + j * 4, dim) } }
    if (back) p.poly([[cx - 6, y + 9], [cx + 6, y + 9], [cx + 5 + s, y + 17], [cx - 5 + s, y + 17]], dim)
    const wing = (q: Pixels, u: number, f: RGB) => {
      if (up) { const x = cx + u * 11, h = hit ? 6 : 0; for (let i = 5; i >= 0; i--) { const a = 0.15 + i * 0.26 + h * 0.03; bar(q, [x, y - 6], [x + u * Math.cos(a) * 17, y - 6 - Math.sin(a) * 19 + 6], 5, i % 2 ? f : lit(f, 0.76)) } q.ellipse(x, y - 5, 5, 5, f) }
      else { const o = u * (dizzy ? 4 : 0) + (u === -1 ? -s : -s) * 0.5; q.poly([[cx + u * 9, y - 9], [cx + u * 16 + o, y - 1], [cx + u * 17 + o, y + 8], [cx + u * 12 + o, y + 12], [cx + u * 9, y + 4]], f); for (const v of [0, 4, 8]) q.line(cx + u * 11 + o, y + v, cx + u * 16 + o, y + v - 1, lit(f, 0.7)) }
    }
    const books = (q: Pixels, x: number, v: number) => { [[COAT, 13, 0], [hex('#4f7fc0'), 11, 1], [hex('#d8a040'), 12, 0]].forEach(([f, w, o], i) => { const a = x + (o as number) - 6, b = v - i * 4; q.rect(a, b, w as number, 4, f as RGB); q.rect(a + 1, b + 1, (w as number) - 1, 2, LINEN); q.rect(a, b, 2, 4, lit(f as RGB, 0.75)) }) }
    if (!side) { for (const u of [-1, 1]) before(p, q => wing(q, u, u < 0 ? OWL : lit(OWL, 0.85))) }
    // A shawl with a fringe, pinned with somebody's brooch.
    before(p, q => { if (side) { q.poly([[cx - 11, y - 10], [cx + 8, y - 11], [cx + 11, y - 6], [cx + 2, y - 2], [cx - 5, y + 5], [cx - 13, y - 1]], SHAWL); for (let i = 0; i < 5; i++) q.rect(cx - 12 + i * 3, y + 1 + (i < 3 ? i * 2 : 7 - i * 2), 1, 3, lit(SHAWL, 1.35)) } else if (back) { q.poly([[cx - 13, y - 9], [cx + 13, y - 9], [cx + 12, y - 3], [cx, y + 9], [cx - 12, y - 3]], slab(SHAWL, cx - 13, 26)); for (let i = -4; i <= 4; i++) q.rect(cx + i * 3, y + 9 - Math.abs(i) * 3, 1, 3, lit(SHAWL, 1.35)); q.line(cx - 7, y - 4, cx, y + 3, lit(SHAWL, 1.35)); q.line(cx, y + 3, cx + 7, y - 4, lit(SHAWL, 1.35)) } else { for (const u of [-1, 1]) q.poly([[cx, y - 10], [cx + u * 13, y - 10], [cx + u * 13, y - 3], [cx + u * 4, y + 1], [cx, y - 5]], u < 0 ? SHAWL : lit(SHAWL, 0.8)); for (let i = 0; i < 4; i++) for (const u of pair(cx, 4 + i * 3, 1)) q.rect(u, y - i, 1, 3, lit(SHAWL, 1.35)); q.ellipse(cx, y - 5, 2.4, 2.2, ROSE); q.set(cx - 1, y - 6, WHITE) } })
    // Her head comes about on its own, all the way if it must.
    const hx = cx + (side ? 3 : by(step, 0, 1, 0, -1)), hy = 23 + d + (hit ? 2 : 0), looks = !back || wind || hit, two = !side
    before(p, q => {
      for (const u of side ? [-5, 3] : [-9, 9]) q.poly([[hx + u - 3.5, hy - 5], [hx + u * 1.25 - (side ? 2 : 0), hy - 15 + (dizzy ? 4 : 0)], [hx + u + 3.5, hy - 5]], u < 0 ? OWL : dim)
      q.ellipse(hx, hy, side ? 11.5 : 14, 10.6, (a, b) => plume(a - (hx - cx), b))
      if (!looks) { q.poly([[hx - 3, hy - 9], [hx + 3, hy - 9], [hx, hy + 6]], dim); q.rect(hx - 10, hy - 1, 20, 1, GOLD); return }
      const eyes = two ? [-6, 6] : [5], big = hit ? 6.6 : wind ? 5.9 : 4.6
      for (const u of eyes) q.ellipse(hx + u, hy, 7.2, 7.6, DOWN); if (two) { q.poly([[hx - 5, hy - 8], [hx, hy - 3], [hx + 5, hy - 8], [hx, hy - 10]], dim) }
      for (const u of eyes) { const x = hx + u, v = hy + (dizzy ? (u < 0 ? 2 : -1) : 0); q.ellipse(x, v, big + 1.3, big + 1.3, GOLD); q.ellipse(x, v, big, big, dizzy ? LINEN : hit ? lit(AMBER, 1.3) : AMBER); if (dizzy) { q.ellipse(x, v, 3.4, 3.4, AMBER); q.ellipse(x, v, 2.4, 2.4, LINEN); q.rect(x - 1, v - 1, 2, 2, INK) } else { q.ellipse(x + (side ? 1.5 : 0), v, hit ? 1.4 : wind ? 3.6 : 2.4, hit ? 1.4 : wind ? 3.8 : 2.8, INK); q.rect(x - 2 + (side ? 1 : 0), v - 2.5, 2, 2, WHITE) } if (!up && !dizzy) q.rect(x - 4, v - 5, 9, step === 2 ? 3 : 2, lit(OWL, 0.85)) }
      if (two) { q.poly([[hx - 2.5, hy + 2], [hx + 2.5, hy + 2], [hx, hy + 8]], claws); q.rect(hx - 1, hy - 1, 2, 1, GOLD) } else { q.poly([[hx + 10, hy + 1], [hx + 14, hy + 4], [hx + 12, hy + 8], [hx + 9, hy + 5]], claws); q.line(hx - 2, hy, hx - 8, hy - 1, GOLD) }
    })
    // A pencil where a lady keeps a pencil.
    if (!dizzy) { const x = side ? hx - 7 : hx + (back ? -10 : 10); before(p, q => { bar(q, [x - 3, hy - 4], [x + 3, hy - 12], 2.4, FLAME); q.rect(x + 2, hy - 13, 2, 2, ROSE) }) }
    if (dizzy) { before(p, q => books(q, cx - 20, foot - 2)); before(p, q => { q.poly([[cx + 13, foot], [cx + 19, foot - 5], [cx + 25, foot], [cx + 19, foot + 1]], COAT); q.poly([[cx + 14, foot - 2], [cx + 19, foot - 5], [cx + 24, foot - 2], [cx + 19, foot - 1]], LINEN) }); return }
    if (side) { before(p, q => { if (up) wing(q, -1, OWL); else { q.poly([[cx - 6, y - 6], [cx + 3, y - 6], [cx + 6 + s * 2, y + 2], [cx + 12, y + 5], [cx + 9, y + 9], [cx - 1, y + 9], [cx - 7, y + 3]], OWL); for (const v of [0, 4]) q.line(cx - 4, y + v, cx + 3 + s, y + v + 2, dim) } }); if (!up) before(p, q => lantern(q, cx + 13 + s, y + 5)); return }
    if (up) return
    const u = back ? -1 : 1; before(p, q => { books(q, cx - u * 15, y + 6 - (s > 0 ? 1 : 0)); q.ellipse(cx - u * 18, y + 9, 3, 2, OWL) }); before(p, q => { lantern(q, cx + u * 17 + s, y + 7); q.ellipse(cx + u * 16, y + 6, 2.6, 2.4, OWL) })
  }, spark(p, view, step) {
    if (step === POSE.dizzy) { stars(p, 32, 8, 15); return }
    if (step === POSE.strike && view !== 'back') for (const r of [17, 22, 27]) for (let i = 0; i < 44; i++) { const a = i / 7, x = (view === 'side' ? 40 : 32) + Math.cos(a) * r, y = 25 + Math.sin(a) * r * 0.8; if (i % 3 && (view === 'side' ? Math.cos(a) > 0.35 : Math.sin(a) < 0.35)) p.set(x, y, r === 22 ? WHITE : AMBER) }
  } },

  /** A stub of candle in its own candlestick, knee high, with a snuffer for a spear. When it puts itself out, look for the ember. */
  wick: { w: 44, h: 48, body: 31, glow: 0.35, paint(p, view, step) {
    const cx = 20, foot = 45, side = view === 'side', back = view === 'back', s = legs(step), d = sink(step) * (step < 4 ? 1 : 0), wind = step === POSE.windup, hit = step === POSE.strike, dizzy = step === POSE.dizzy, wax = wind ? hex('#a9a0b4') : hit ? lit(WAX, 1.3) : WAX, dim = lit(wax, 0.74), brass = wind ? lit(BRASS, 0.75) : BRASS, y = foot - 7 + d
    for (const [x, k] of side ? [[cx - 3 - s * 2, s], [cx + 1 + s * 2, -s]] : [[cx - 5, s], [cx + 2, -s]]) { const l = k > 0 ? 2 : 0; p.rect(x, foot - 5 - l, 2, 4, dim); p.rect(x - (side ? 0 : 1), foot - 1 - l, 4, 2, hex('#7a4a3a')) }
    const top = y - 17 + (wind ? 2 : hit ? -2 : dizzy ? 5 : 0), lx = dizzy ? 3 : 0
    // The dish is behind him and before him both.
    p.ellipse(cx, y, 11, 3.4, lit(brass, 0.7))
    p.poly([[cx - 6, y], [cx - 6 + lx, top + 1], [cx - 4 + lx, top], [cx + 4 + lx, top], [cx + 6 + lx, top + 2], [cx + 6, y]], (a, b) => (a < cx - 3 + lx * (y - b) / 17 ? lit(wax, 1.15) : a > cx + 2 + lx * (y - b) / 17 ? dim : wax))
    for (const [u, v, h] of [[-6, 1, 6], [-3, 0, 3], [4, 1, 8], [1, 0, 2]]) { p.rect(cx + u + lx, top + v, 2, h + (dizzy ? 3 : step === 2 ? 1 : 0), lit(wax, 1.25)); p.rect(cx + u + lx, top + v + h + (dizzy ? 3 : step === 2 ? 1 : 0), 2, 1, dim) }
    if (dizzy) p.ellipse(cx + 5, y - 1, 7, 2.2, wax)
    p.rect(cx - 0.5 + lx, top - 3, 1, 3, INK)
    if (!back) {
      const v = top + 7, x = cx + lx + (side ? 1 : 0), eye = wind ? SHINE : INK
      if (dizzy) { for (const u of side ? [x + 0] : [x - 4, x + 1]) cross(p, u, v, INK); p.rect(x - 1, v + 5, 3, 2, INK) }
      else { for (const u of side ? [x + 1] : pair(x, 1, 2)) { p.rect(u, v - (wind ? 1 : 0), 2, 3, eye); if (!wind) p.set(u, v, WHITE) } if (!side) { p.rect(x - 4, v - 2, 3, 1, lit(dim, 0.7)); p.rect(x + 1, v - 2, 3, 1, lit(dim, 0.7)); p.set(x - 2, v + 4, INK); p.set(x + 1, v + 4, INK); p.rect(x - 1, v + 5, 2, hit ? 2 : 1, INK); for (const u of pair(x, 3, 2)) p.rect(u, v + 3, 2, 1, hex('#f0a07a')) } else { p.rect(x + 1, v + 5, 3, hit ? 2 : 1, INK); p.rect(x - 1, v + 3, 2, 1, hex('#f0a07a')) } }
    }
    before(p, q => { q.ellipse(cx, y + 1, 11, 3, (a, b) => (b <= y - 1 && Math.abs(a - cx) < 7 ? null : a < cx ? lit(brass, 1.2) : brass)); q.rect(cx - 9, y + 3, 18, 1, lit(brass, 0.65)); if (side || back) { const u = side ? -1 : 0; if (u) { q.rect(cx - 15, y - 1, 4, 1, brass); q.rect(cx - 15, y + 2, 4, 1, lit(brass, 0.7)); q.rect(cx - 16, y, 1, 2, brass) } else { q.ellipse(cx, y + 3, 3, 2.4, brass); q.rect(cx - 1, y + 2, 2, 2, DARK) } } })
    // The snuffer, a cone on a long handle, that he took from whoever used it on him.
    const u = back ? -1 : 1, ay = side ? y - 3 : y - 7, hy = ay + (wind ? 2 : hit ? -4 : dizzy ? 3 : -s), x = cx + u * (side ? 10 : 11)
    before(p, q => { q.line(cx + u * 5, ay, x, hy, wax, 2); if (dizzy) { q.line(x - 2, foot, x + 7, foot - 2, brass, 1); q.poly([[x + 11, foot - 5], [x + 7, foot - 4], [x + 7, foot], [x + 11, foot + 1]], brass); return } q.rect(x, hy - 13, 1, 20, lit(brass, 1.2)); const t = side ? hy - 4 : hy; q.rect(x, t - 21, 1, 2, brass); q.poly([[x - 1, t - 19], [x + 2, t - 19], [x + 3, t - 13], [x + 5, t - 11], [x - 4, t - 11], [x - 2, t - 13]], slab(brass, x - 3, 8)); q.rect(x - 4, t - 11, 9, 1, lit(brass, 1.35)) })
    if (!side) before(p, q => q.line(cx - u * 6, y - 7, cx - u * 9, y - 4 + (hit ? -7 : s), wax, 2))
  }, spark(p, _, step) {
    const cx = 20, d = step < 4 ? step % 2 : 0, top = 21 + d
    if (step === POSE.windup) { p.rect(cx - 1, 19, 2, 2, hex('#ff5a2c')); p.set(cx - 1, 19, FLAME); for (let i = 0; i < 13; i++) p.set(cx + Math.sin(i * 0.8) * (1 + i * 0.25), 17 - i, hex(i % 2 ? '#a8a2b8' : '#7d7890')); return }
    if (step === POSE.dizzy) { p.ellipse(cx + 3, 23, 1.6, 2.2, EMBER); p.set(cx + 2, 23, FLAME); stars(p, cx + 3, 15, 10); return }
    const h = by(step, 12, 10, 13, 11, 0, 18), w = by(step, 4, 4.4, 3.8, 4.2, 0, 8.5), lean = by(step, 0, -2, 0, 2, 0, 0), y = step === POSE.strike ? 19 : top
    for (const [f, k] of [[EMBER, 1], [FLAME, 0.7], [WHITE, 0.36]] as [RGB, number][]) { p.ellipse(cx, y - w * k * 0.7, w * k, w * k * 0.9, f); p.poly([[cx - w * k, y - w * 0.8 * k], [cx + lean * k, y - h * k], [cx + w * k, y - w * 0.8 * k]], f) }
    if (step === POSE.strike) for (let i = 0; i < 12; i++) { const a = i * 0.524; p.line(cx + Math.cos(a) * 13, 14 + Math.sin(a) * 10, cx + Math.cos(a) * (i % 2 ? 16 : 18), 14 + Math.sin(a) * (i % 2 ? 12.5 : 13.5), i % 2 ? EMBER : FLAME) }
  } },
} satisfies Record<string, Beast>
