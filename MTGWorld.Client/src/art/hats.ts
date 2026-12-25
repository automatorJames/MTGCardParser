import { CLICK, CROUCH, SPLIT, SPRITE_H, SPRITE_W, TUCK, type View } from './characters.ts'
import { BOUND, DRAG, GLIDE, KICK, KNEE, REEL, SAT, SLUMP, STAR, TIPTOE } from './legs.ts'
import { type Fill, hex, lit, mix, Pixels, type RGB } from './pixels.ts'

// Hats for the player. A hat is painted by itself, on a small canvas with a head in a known place, and then set on the
// player's picture wherever the head is in it. What they are called, cost and are said to be is in world/hats/words.ts.

/** A picture with a hat on is larger than one without: so much on either side, and so much above. The feet stay at the middle of the bottom edge. */
export const HAT_SIDE = 10, HAT_ABOVE = 20
export const WORN_W = SPRITE_W + HAT_SIDE * 2, WORN_H = SPRITE_H + HAT_ABOVE

/** Where the head is in a picture of the player, and what a hat does on it. */
export interface Head {
  /** The top left of the face, which is eight pixels square; there is a row of hair above it. */
  x: number
  y: number
  /** Which way the head looks, which on tiptoe isn't the way of the body. */
  view: View
  /** Whether it looks to the left in a picture that faces right. */
  turned: boolean
  /** How far a hat leans over, in pixels to a pixel of its height, to the right if more than nothing. */
  lean: number
  /** How far it has left the head. */
  lift: number
}

const LEAN: Record<number, number> = {
  1: 0.1, 3: -0.1, [KNEE[0]]: 0.12, [KNEE[1]]: -0.12, [BOUND[0]]: 0.12, [BOUND[1]]: -0.12, [GLIDE[0]]: 0.1, [GLIDE[1]]: -0.1, [TIPTOE[0]]: 0.07, [TIPTOE[1]]: -0.07,
  [DRAG]: 0.2, [SLUMP]: 0.24, [REEL]: -0.28, [SAT]: -0.24, [KICK]: -0.14, [CLICK]: 0.12,
}
const LIFT: Record<number, number> = { [TUCK]: 1, [SPLIT]: 1, [CLICK]: 1, [REEL]: 3, [STAR]: 2 }
const BEHIND: Record<View, View> = { front: 'back', quarter: 'away', side: 'side', away: 'quarter', back: 'front' }

/** Follows the sums by which paintCharacter places the hero's head; the test holds the two together. */
export function headAt(view: View, step: number): Head {
  const tip = step === TIPTOE[0] || step === TIPTOE[1], low = step === DRAG || step === SLUMP, side = view === 'side'
  const y = 5 + (step === 1 || step === 3 ? 1 : low ? 2 : 0) + (step === CROUCH ? 2 : step === SAT ? 4 : step === SLUMP ? 1 : 0)
  const x = 6 + (tip && side ? -1 : side || view === 'quarter' || view === 'away' ? 1 : 0) + (low && side ? 1 : 0)
  return { x, y, view: tip ? BEHIND[view] : view, turned: tip && side, lean: LEAN[step] ?? 0, lift: LIFT[step] ?? 0 }
}

/** The canvas of a hat by itself: how large it is, the middle of the head on it, and the top row of the face. */
const W = 40, H = 38, M = 20, Y = 22

/** How a hat is seen. */
interface Fit {
  side: boolean
  back: boolean
  half: boolean
  /** How far to the right of the middle a thing at the front of the hat is, and one at the back. */
  front: number
  rear: number
  /** Which side of the picture the wearer's right is on. From the side, whether that is the near one. */
  right: 1 | -1
  near: boolean
  /** Which moment of its own movement it is. */
  t: number
}

/** Paints over the player, and on b, behind. */
type Paint = (p: Pixels, b: Pixels, f: Fit) => void

export interface HatArt {
  paint: Paint
  /** For one that moves by itself: how many pictures there are of that, and how long each is seen, in seconds. */
  frames?: number
  every?: number
  /** How much it shines in the dark, from 0 to 1. */
  glow?: number
  /** One that doesn't leave the head whatever the wearer does. */
  grown?: boolean
}

const WHITE = hex('#fbf8ee'), INK = hex('#231c2c'), GOLD = hex('#edb93a'), RED = hex('#d13c37'), STRAW = hex('#e8c565')

/** Rows about a middle, from the top down, each as wide as it says; light from the upper left. */
function stack(p: Pixels, top: number, widths: number[], c: RGB | ((row: number) => RGB), dx = 0) {
  widths.forEach((w, i) => {
    const f = typeof c === 'function' ? c(i) : c, l = Math.floor(M - w / 2 + dx)
    p.rect(l, top + i, w, 1, x => (x - l < w * 0.28 ? lit(f, 1.18) : x - l >= w * 0.72 ? lit(f, 0.76) : f))
  })
}
/** Goes over what is painted already, between two rows. */
function grain(p: Pixels, from: number, to: number, f: (x: number, y: number, c: RGB) => RGB | null) {
  for (let y = from; y <= to; y++) for (let x = 0; x < p.w; x++) {
    if (!p.solid(x, y)) continue
    const k = (y * p.w + x) * 4, c = f(x, y, [p.data[k], p.data[k + 1], p.data[k + 2]])
    if (c) p.set(x, y, c)
  }
}
const dots = (p: Pixels, c: Fill, ...at: [number, number][]) => { for (const [x, y] of at) p.rect(x, y, 1, 1, c) }

const straw: Paint = (p, b, f) => {
  stack(p, Y - 5, [6, 8, 8], STRAW)
  stack(p, Y - 2, [8, 8], RED)
  stack(p, Y, [16, 14], i => (i ? lit(STRAW, 0.72) : STRAW))
  grain(p, Y - 5, Y + 1, (x, y, c) => (c[1] > 100 && (x + y * 2) % 4 === 0 ? lit(c, 0.84) : null))
  // The ends of the ribbon, down the back.
  if (f.back) { const x = M + f.rear; p.rect(x - 2, Y + 1, 2, 4, RED); p.rect(x + 1, Y + 1, 2, 5, lit(RED, 0.8)); p.rect(x - 2, Y - 2, 5, 2, lit(RED, 1.2)) }
  if (f.side) { b.line(M - 6, Y + 1, M - 8, Y + 5, RED, 2); p.rect(M - 5, Y - 2, 2, 2, lit(RED, 0.7)) }
  // A daisy that grew there.
  if (!f.side || f.near) { const x = f.side ? M + 1 : M + f.right * 3 - 1 + f.front / 2; p.rect(x - 1, Y - 3, 4, 2, WHITE); p.rect(x, Y - 4, 2, 4, WHITE); p.rect(x, Y - 3, 2, 2, GOLD) }
}

const propeller: Paint = (p, _, f) => {
  const slices = ['#e2483d', '#f3c63f', '#3f86d6', '#4caf55'].map(hex)
  const at = f.front + f.rear
  stack(p, Y - 4, [4, 6, 8, 8, 8], slices[0])
  grain(p, Y - 4, Y, x => { const s = Math.floor((x - M + 8 + at) / 2.7); return lit(slices[((s % 4) + 4) % 4], x < M - 2 ? 1.12 : x > M + 1 ? 0.82 : 1) })
  if (f.back) stack(p, Y + 1, [8], hex('#2f5fa0'))
  else p.rect(M - 4 + (f.side ? 3 : f.front), Y + 1, f.side ? 7 : 8 - f.front / 2, 1, hex('#2f5fa0'))
  p.rect(M - 1, Y - 6, 2, 2, hex('#b9bec9'))
  const r = [6, 4, 1, 4][f.t], a = f.t === 3 ? slices[2] : slices[0], c = f.t === 3 ? slices[0] : slices[2]
  if (r > 1) { p.rect(M - r, Y - 7 - (f.t === 1 ? 1 : 0), r, 2, a); p.rect(M, Y - 7 - (f.t === 3 ? 1 : 0), r, 2, c) } else p.rect(M - 1, Y - 8, 2, 3, slices[1])
  p.rect(M - 1, Y - 7, 2, 1, GOLD)
}

const topper: Paint = (p, _, f) => {
  const silk = hex('#4a4168')
  stack(p, Y - 10, [10, 10, 8, 8, 8, 8, 8], silk)
  stack(p, Y - 3, [8, 8], hex('#c43350'))
  stack(p, Y - 1, [8], lit(silk, 0.8))
  stack(p, Y, [14, 12], i => (i ? lit(silk, 0.7) : lit(silk, 1.05)))
  // Someone lives in it. From in front only his eyes are seen, now and then; from behind he is plain to see.
  const eye = hex('#ffe45e'), open = f.t > 1
  if (f.back) {
    const x = M - 3 + f.rear / 2
    if (f.t !== 0) { p.rect(x, Y - 8, 2, 2, eye); p.rect(x + 4, Y - 8, 2, 2, eye); dots(p, INK, [x + (f.t === 2 ? 0 : 1), Y - 7], [x + 4 + (f.t === 2 ? 0 : 1), Y - 7]) } else { p.rect(x, Y - 7, 2, 1, INK); p.rect(x + 4, Y - 7, 2, 1, INK) }
    p.rect(x, Y - 5, 6, 1, WHITE); dots(p, INK, [x + 1, Y - 5], [x + 4, Y - 5])
  } else if (open) {
    const x = M - 3 + f.front / 2
    if (f.side) { p.rect(M + 1, Y - 7, 2, 1, eye) } else { p.rect(x, Y - 7, 2, 1, eye); p.rect(x + 4, Y - 7, 2, 1, eye); if (f.t === 3) { p.rect(x, Y - 8, 2, 1, eye); p.rect(x + 4, Y - 8, 2, 1, eye); dots(p, INK, [x + 1, Y - 7], [x + 4, Y - 7]) } }
  }
}

const toque: Paint = (p, _, f) => {
  const cloth = hex('#f4eedf'), soup = hex('#8fbf3a'), up = f.t % 2
  stack(p, Y - 9 - up, [6, 10, 12, 12, 12, 10], cloth)
  if (up) stack(p, Y - 4, [10], cloth)
  stack(p, Y - 3, [8, 8, 8, 8, 8], cloth)
  p.rect(M - 6, Y - 6 - up, 1, 2, lit(cloth, 1)); p.rect(M - 2, Y - 8 - up, 1, 4, lit(cloth, 0.86)); p.rect(M + 2, Y - 7 - up, 1, 3, lit(cloth, 0.7))
  for (let x = M - 3; x < M + 4; x += 2) p.rect(x, Y - 3, 1, 4, lit(cloth, x > M ? 0.66 : 0.84))
  stack(p, Y + 1, [8], lit(cloth, 0.8))
  // The soup got in, and it hasn't finished cooking.
  const s = f.side ? M + 1 : M + (f.back ? -f.right : f.right) * 2
  p.rect(s - 2, Y - 9 - up, 4, 1, soup); p.rect(s - 1, Y - 8 - up, 2, 2 + up, lit(soup, 0.86)); p.rect(s, Y - 6, 1, 2, lit(soup, 0.8))
  if (f.t === 1) p.rect(s - 1, Y - 11, 2, 1, lit(soup, 1.3)); if (f.t === 2) { p.rect(s - 1, Y - 11, 3, 2, lit(soup, 1.3)); dots(p, WHITE, [s - 1, Y - 11]) } if (f.t === 3) dots(p, soup, [s - 3, Y - 12], [s, Y - 13], [s + 3, Y - 12])
}

/** A robin, from the side, from ahead and asleep. */
const ROBIN = [
  ['....bbb...', '...bbbbb..', '...bbkooyy', 'b..bbooo..', 'bb.bbbooo.', '.bbddbooo.', '..bdddoow.', '...bbbww..'],
  ['...bbbb...', '..bbbbbb..', '..bkookb..', '..boyyob..', '.bboooobb.', '.bdoooodb.', '.bdoooodb.', '..bwwwwb..'],
  ['..........', '..........', '...bbbb...', '..bbbbbbb.', 'b.bbkkooyy', 'bbbddbooo.', '.bbdddooo.', '..bbbwww..'],
]
const nest: Paint = (p, _, f) => {
  const twig = hex('#c09a58'), dark = hex('#80602f'), egg = hex('#8fd3e8'), inks: Record<string, RGB> = { b: hex('#80563f'), d: hex('#5c3b2e'), o: hex('#f07f35'), w: WHITE, y: hex('#ffd24a'), k: INK }
  // It looks about it, and naps, and doesn't mind which way the wearer goes.
  const [pose, d] = ([[0, 1], [1, 1], [0, -1], [0, -1], [2, -1]] as const)[f.t]
  ROBIN[pose].forEach((row, j) => { for (let i = 0; i < 10; i++) if (inks[row[i]]) p.set(d > 0 ? M - 5 + i : M + 4 - i, Y - 10 + j, inks[f.back && pose === 1 && row[i] !== 'd' ? 'b' : row[i]]) })
  p.rect(M - d * 6 - 1, Y - 4, 2, 2, egg); p.set(M - d * 6 - 1, Y - 4, WHITE)
  stack(p, Y - 2, [14, 14, 12, 10], twig)
  grain(p, Y - 2, Y + 1, (x, y, c) => { const k = (x * 3 + y * 5) % 7; return k < 2 ? dark : k === 3 ? lit(c, 1.25) : null })
  dots(p, twig, [M - 8, Y - 3], [M + 7, Y - 3], [M - 7, Y - 3], [M + 6, Y - 3], [M + 7, Y], [M - 7, Y + 1])
}

const knit: Paint = (p, b, f) => {
  const wool = ['#d9483f', '#f0a93a', '#f5dd5b', '#58b057', '#3f8fd0', '#8a5bbd'].map(hex), felt = hex('#c79a62')
  const antler = (q: Pixels, x: number, d: number, c: RGB) => {
    q.line(x, Y - 3, x + d * 4, Y - 5, c, 2); q.rect(d > 0 ? x + 4 : x - 4, Y - 9, 2, 5, c); q.rect(d > 0 ? x + 6 : x - 6, Y - 7, 2, 2, c); q.rect(d > 0 ? x + 2 : x - 2, Y - 8, 1, 3, lit(c, 1.2))
  }
  if (f.side) { antler(b, M, 1, lit(felt, 0.7)); antler(b, M - 3, -1, felt) } else { antler(b, M - 5, -1, lit(felt, 1.1)); antler(b, M + 3, 1, lit(felt, 0.82)) }
  stack(p, Y - 5, [4, 6, 8, 8, 8, 8, 10], i => wool[[0, 1, 2, 3, 4, 5, 0][i]])
  grain(p, Y - 5, Y, (x, y, c) => ((x + y) % 2 ? lit(c, 0.9) : null))
  stack(p, Y, [10, 10], hex('#f3ead6')); grain(p, Y, Y + 1, (x, _, c) => (x % 2 ? lit(c, 0.84) : null))
  // Flaps for the ears, with tassels.
  const flap = (x: number) => { p.rect(x, Y + 2, 2, 3, wool[4]); p.rect(x, Y + 5, 1, 2, wool[1]) }
  if (f.side) flap(M - 2); else { flap(M - 5); flap(M + (f.half && !f.back ? 4 : 3)) }
  stack(p, Y - 8, [4, 6, 4], WHITE); dots(p, lit(WHITE, 0.8), [M, Y - 7], [M + 1, Y - 6])
}

const windup: Paint = (p, b, f) => {
  const steel = hex('#3f66b0'), bone = hex('#f0e6cc')
  const horn = (q: Pixels, x: number, d: number, c: RGB) => { q.rect(d > 0 ? x : x - 2, Y - 3, 3, 3, c); q.rect(d > 0 ? x + 2 : x - 4, Y - 5, 3, 3, c); q.rect(d > 0 ? x + 4 : x - 5, Y - 8, 2, 4, lit(c, 1.1)) }
  if (f.side) { horn(b, M + 1, 1, lit(bone, 0.72)) } else { horn(p, M - 5, -1, bone); horn(p, M + 4, 1, lit(bone, 0.85)) }
  stack(p, Y - 5, [4, 8, 8, 8, 8], steel)
  stack(p, Y, [10, 10], i => (i ? lit(GOLD, 0.75) : GOLD))
  if (f.side) horn(p, M - 2, -1, bone)
  if (!f.back) { const x = M - 1 + f.front * 0.75; p.rect(x, Y - 5, 2, 5, GOLD); p.rect(x, Y - 3, 2, 2, RED) } else p.rect(M - 1 + f.rear / 2, Y - 5, 2, 5, lit(GOLD, 0.8))
  // Turned by nobody, a little at a time.
  const key = hex('#f4cf56'), r = [4, 3, 1, 3][f.t]
  p.rect(M - 1, Y - 8, 2, 3, lit(key, 0.7))
  if (r > 1) { p.rect(M - r - 1, Y - 11, r * 2 + 2, 3, key); p.rect(M - r, Y - 12, r - 1, 5, key); p.rect(M + 1, Y - 12, r - 1, 5, lit(key, 0.8)); if (r === 4) { p.rect(M - 4, Y - 10, 2, 1, hex('#7a5520')); p.rect(M + 2, Y - 10, 2, 1, hex('#7a5520')) } } else p.rect(M - 1, Y - 12, 2, 5, key)
}

const house: Paint = (p, _, f) => {
  const tile = hex('#3f8290'), wood = hex('#a9683a'), brick = hex('#b4503c')
  const c = f.side ? M - 4 : M + f.right * 4 - 1, smoke = hex('#e9e4ea')
  p.rect(c, Y - 11, 3, 6, brick); p.rect(c + 2, Y - 11, 1, 6, lit(brick, 0.75)); p.rect(c - 1, Y - 12, 5, 1, lit(brick, 1.2))
  if (f.t === 0) p.rect(c + 1, Y - 14, 2, 1, smoke); if (f.t === 1) p.rect(c, Y - 16, 3, 2, smoke); if (f.t === 2) { p.rect(c - 2, Y - 18, 4, 3, smoke); p.rect(c + 1, Y - 14, 1, 1, smoke) } if (f.t === 3) { p.rect(c - 3, Y - 19, 2, 1, smoke); p.rect(c + 1, Y - 19, 2, 1, smoke); p.rect(c, Y - 15, 2, 1, smoke) }
  stack(p, Y - 8, [6, 8, 10, 12, 14, 16], tile)
  grain(p, Y - 7, Y - 3, (x, y, t) => (t[2] > t[0] + 30 && (x + (y % 2) * 2) % 4 === 0 ? lit(t, 0.76) : null))
  stack(p, Y - 2, [10, 10, 10], wood); stack(p, Y + 1, [12], lit(wood, 0.72))
  const glass = hex('#ffe08a')
  if (f.back) { const x = M - 1 + f.rear / 2; p.rect(x - 1, Y - 2, 4, 3, hex('#6a3f26')); dots(p, GOLD, [x + 1, Y - 1]) }
  else { const x = M + (f.side ? 0 : f.front / 2); for (const u of f.side ? [x - 2, x + 2] : [x - 4, x + 2]) { p.rect(u, Y - 2, 2, 2, glass); dots(p, lit(glass, 0.75), [u + 1, Y - 1]) } }
  // The clock is right twice a day, and proud of it.
  if (!f.back) { const x = M - 2 + (f.side ? 1 : f.front / 2); p.rect(x, Y - 8, 4, 5, GOLD); p.rect(x - 0, Y - 7, 4, 3, WHITE); p.rect(x - 1, Y - 7, 1, 3, GOLD); p.rect(x + 4, Y - 7, 1, 3, lit(GOLD, 0.8)); dots(p, INK, [x + 1, Y - 6], [x + [1, 2, 1, 0][f.t], Y - 6 + [-1, 0, 1, 0][f.t]]) }
}

const rooster: Paint = (p, b, f) => {
  const down = hex('#f7efdc'), beak = hex('#f2a22e'), comb = hex('#dd3a35'), red = hex('#8a2a28'), flop = f.t % 2, caw = f.t === 2, turn = (f.front + f.rear) / 2
  const plume = ['#2f9a92', '#e8b23c', '#3a62b5'].map(hex)
  // Tail feathers, at the back.
  if (f.side) plume.forEach((c, i) => b.line(M - 4, Y - 1 + i, M - 8 - (i > 1 ? 1 : 0), Y - 7 + i * 4 - flop, c, 2))
  p.rect(M - 3 + turn, Y - 8, 2, 4, comb); p.rect(M - 1 + turn, Y - 9 + flop, 2, 5, comb); p.rect(M + 1 + turn, Y - 8 + flop, 2, 4, lit(comb, 0.8)); p.rect(M - 1 + turn, Y - 9 + flop, 1, 1, lit(comb, 1.3))
  stack(p, Y - 5, [6, 8, 8, 8, 8, 8, 10], down); for (let x = M - 5; x < M + 5; x += 2) p.rect(x, Y + 1, 1, 1, lit(down, 0.74))
  if (f.back) plume.forEach((c, i) => { const x = M - 3 + i * 2 + f.rear / 2; p.line(x, Y, x + (i - 1) * 3, Y - 7 - (i === 1 ? 2 + flop : 0), c, 2) })
  else if (f.side) {
    p.rect(M + 1, Y - 3, 1, 2, INK); p.rect(M + 4, Y - 2, 3, 2, beak); p.rect(M + 7, Y - 1, 1, 1, beak)
    if (caw) { p.rect(M + 4, Y, 2, 1, red); p.rect(M + 4, Y + 1, 3, 1, lit(beak, 0.8)) } else p.rect(M + 4, Y, 3, 1, lit(beak, 0.8))
    p.rect(M + 2, Y, 2, 2, comb)
  } else {
    const x = M + turn
    p.rect(x - 3, Y - 3, 1, 2, INK); p.rect(x + 2, Y - 3, 1, 2, INK); p.rect(x - 1, Y - 3, 2, 2, beak); p.rect(x - 1, Y - 1, 2, 1, caw ? red : lit(beak, 0.75)); if (caw) p.rect(x - 1, Y, 2, 1, lit(beak, 0.75))
    p.rect(x - 2, Y, 1, 2, comb); p.rect(x + 1, Y, 1, 2, lit(comb, 0.85))
  }
}

const wig: Paint = (p, _, f) => {
  const hair = hex('#ece8e6'), roll = hex('#b9b4c2')
  const curl = (x: number, w: number, from: number, n: number) => { for (let i = 0; i < n; i++) { p.rect(x, from + i * 3, w, 2, hair); p.rect(x, from + i * 3 + 2, w, 1, roll); p.rect(x + w - 1, from + i * 3, 1, 2, lit(hair, 0.84)) } }
  if (f.back) { curl(M - 6, f.half ? 11 : 12, Y - 1, 4); p.rect(M - 1, Y, 1, 10, roll) }
  else if (f.side) { curl(M - 6, 5, Y - 1, 4); curl(M - 2, 2, Y + 1, 2) }
  else { curl(M - 6, f.half ? 4 : 3, Y - 1, 4); curl(M + (f.half ? 4 : 3), f.half ? 2 : 3, Y - 1, 4) }
  stack(p, Y - 5, [6, 10, 12, 12, 12, 10], hair)
  grain(p, Y - 5, Y, (x, y, c) => ((x + (y % 2) * 2) % 4 === 0 ? mix(c, roll, 0.8) : null))
  if (!f.back) { stack(p, Y + 1, [f.side ? 6 : 8], roll, f.side ? 1 : 0); p.rect(M + f.front / 2, Y - 5, 1, 5, roll) }
  if (f.back || f.side) { const x = f.side ? M - 7 : M - 2 + f.rear / 2; p.rect(x, Y + 9, 2, 2, INK); if (!f.side) { p.rect(x + 3, Y + 9, 2, 2, INK); p.rect(x + 2, Y + 9, 1, 1, RED) } }
}

/** Not a hat, but it is worn on the head. From behind one sees only that there is a good deal of it. */
const beard: Paint = (p, b, f) => {
  const hair = (i: number) => lit(WHITE, i % 3 === 2 ? 0.84 : 1)
  if (f.back) { stack(b, Y + 7, [12, 14, 14, 12], hair); return }
  const dx = f.front * 0.6, wide = f.side ? 5 : 8
  // The mustache, the beard down to the belt, and a mouth, which has nothing to say to it.
  stack(p, Y + 6, [wide, wide + 1, wide + 1, wide, wide, wide - 1, wide - 2, wide - 3, 1], hair, dx)
  dots(p, lit(WHITE, 0.6), [M + dx - 1, Y + 7], [M + dx, Y + 7], [M + dx - 2, Y + 10], [M + dx + 1, Y + 12])
}
const crown: Paint = (p, _, f) => {
  const blue = hex('#59cbe8'), drop = (x: number) => (x > M ? 1 : 0)
  // It was made for a larger skull, and has slipped to one side.
  for (const [u, h] of [[-6, 5], [-3, 3], [-1, 6], [2, 3], [4, 5]]) {
    const x = M + u, y = Y - 2 + drop(x), c = lit(GOLD, u > 1 ? 0.8 : 1.12)
    p.rect(x, y - h, 2, h, c); p.rect(x - (u > 0 ? 1 : 0), y - 1, 3, 1, c)
    if (h > 3) { p.rect(x, y - h - 1, 2, 2, u === -1 ? RED : blue); p.set(x, y - h - 1, WHITE) }
  }
  for (let x = M - 6; x < M + 6; x++) for (let i = 0; i < 4; i++) p.set(x, Y - 2 + i + drop(x), lit(GOLD, (x < M - 3 ? 1.15 : x > M + 2 ? 0.76 : 1) * (i === 3 ? 0.78 : 1)))
  const x = M - 1 + f.front * 0.75 + f.rear, gem = (u: number, c: RGB) => { if (u >= M - 5 && u < M + 5) p.rect(u, Y - 1 + drop(u), u === x ? 2 : 1, 2, c) }
  gem(x, f.back ? blue : RED); gem(x - 4, blue); gem(x + 4, blue)
  const g = M - 5 + f.t * 3; p.set(g, Y - 2 + drop(g), WHITE); p.set(g + 1, Y - 1 + drop(g + 1), WHITE)
}

const volcano: Paint = (p, _, f) => {
  const rock = hex('#6d6474'), lava = hex('#ff7a24'), hot = hex('#ffd34d'), smoke = hex('#b7b0ba')
  stack(p, Y - 9, [6, 6, 8, 8, 8, 10, 10, 12, 12, 14, 16], rock)
  grain(p, Y - 8, Y + 1, (x, y, c) => ((x * 5 + y * 3) % 11 < 2 ? lit(c, 0.72) : null))
  p.rect(M - 3, Y - 9, 6, 1, hot); p.rect(M - 3, Y - 8, 6, 1, lava)
  const s = f.back ? -1 : 1, k = f.t % 2
  p.rect(M - 2 * s - (s < 0 ? 1 : 0), Y - 7, 2, 4 + k, lava); p.rect(M - 3 * s, Y - 4 + k, 1, 3, lava); p.rect(M + 1 * s, Y - 7, 1, 6, hot); p.rect(M + 2 * s, Y - 3, 1, 3 + k, lava)
  // It simmers, and every so often it does not.
  if (f.t === 0) p.rect(M - 1, Y - 12, 2, 2, smoke); if (f.t === 1) { p.rect(M - 1, Y - 14, 4, 3, smoke); dots(p, hot, [M - 2, Y - 10]) }
  if (f.t === 2) { p.rect(M + 1, Y - 17, 4, 3, smoke); p.rect(M - 2, Y - 12, 3, 2, smoke) }
  if (f.t === 3) { p.rect(M - 1, Y - 13, 2, 4, hot); p.rect(M - 2, Y - 11, 4, 2, lava); dots(p, lava, [M - 5, Y - 12], [M + 4, Y - 13], [M - 3, Y - 15]); dots(p, hot, [M + 6, Y - 10], [M + 2, Y - 16]) }
}

const acorn: Paint = (p, _, f) => {
  const cup = hex('#9a6a3a'), leaf = hex('#6cc04a'), s = [0, 1, 0, -1][f.t]
  stack(p, Y - 5, [6, 10, 12, 14, 14, 14, 12], cup)
  grain(p, Y - 5, Y + 1, (x, y, c) => ((x + y) % 4 === 0 || (x - y + 40) % 4 === 0 ? lit(c, 0.72) : (x + y) % 4 === 2 && (x - y + 40) % 4 === 2 ? lit(c, 1.25) : null))
  p.rect(M - 1, Y - 7, 2, 2, lit(cup, 0.75))
  // The rest of the oak is coming.
  p.line(M, Y - 8, M + s, Y - 11, lit(leaf, 0.8))
  const x = M + s, y = Y - 12
  p.rect(x - 5, y - 1 - (s < 0 ? 1 : 0), 4, 2, leaf); p.rect(x - 4, y - 2 - (s < 0 ? 1 : 0), 2, 1, lit(leaf, 1.2)); p.rect(x - 1, y, 1, 1, leaf)
  p.rect(x + 1, y - 2 - (s > 0 ? 1 : 0), 5, 2, lit(leaf, 0.85)); p.rect(x + 3, y - 3 - (s > 0 ? 1 : 0), 2, 1, leaf); p.rect(x, y - 1, 1, 1, leaf)
}

const nightcap: Paint = (p, _, f) => {
  const blue = hex('#5aa7d8'), stripe = (i: number) => (Math.floor(i / 2) % 2 ? WHITE : blue), d = f.side ? -1 : f.right, s = [0, 1, 0, -1][f.t]
  stack(p, Y - 7, [4, 6, 8, 8, 8, 8, 8], i => stripe(i + 1))
  // The point falls to the wearer's right, or down the back, and the star on it swings.
  const x = M + d * 3
  for (let i = 0; i < 9; i++) { const u = x + d * Math.min(5, i) - (d < 0 ? 1 : 0), v = Y - 8 + Math.max(0, i - 1) + (i > 5 ? 1 : 0); p.rect(u, v, 3 - (i > 5 ? 1 : 0), 3 - (i > 6 ? 1 : 0), lit(stripe(i), d > 0 ? 0.88 : 1.05)) }
  const u = x + d * 5 + s - (d < 0 ? 1 : 0), v = Y + 3
  p.rect(u - 1, v, 4, 2, hex('#ffd94f')); p.rect(u, v - 1, 2, 4, hex('#ffd94f')); dots(p, WHITE, [u, v])
  stack(p, Y, [10, 10], i => (i ? lit(WHITE, 0.84) : WHITE)); grain(p, Y, Y + 1, (cx, cy, c) => ((cx + cy) % 3 === 0 ? lit(c, 0.9) : null))
}

const candle: Paint = (p, _, f) => {
  const wax = hex('#f6ecd0'), brass = hex('#d9a63c'), fire = hex('#ff8a2a'), hot = hex('#ffe36a')
  if (!f.side || f.near) { const x = f.side ? M - 1 : M + f.right * 8 - 1; p.rect(x - 1, Y - 2, 4, 4, lit(brass, 0.9)); if (!f.side) p.rect(x, Y - 1, 2, 2, hex('#6d4a1c')) }
  stack(p, Y - 8, [6, 6, 6, 6, 6, 6, 6, 6], wax)
  p.rect(M - 4, Y - 7, 1, 4, lit(wax, 1.1)); p.rect(M + 3, Y - 8, 1, 6, lit(wax, 0.78)); p.rect(M - 1, Y - 8, 2, 1, lit(wax, 0.8))
  stack(p, Y - 1, [10, 14, 12], i => (i === 1 ? lit(brass, 1.15) : i ? lit(brass, 0.75) : brass))
  // It is fast asleep, which is the secret of a steady flame.
  if (!f.back) { const x = M + (f.side ? 1 : f.front / 2); if (f.side) p.rect(x, Y - 5, 2, 1, INK); else { p.rect(x - 2, Y - 5, 1, 1, INK); p.rect(x + 1, Y - 5, 1, 1, INK); p.rect(x - 1, Y - 3, 2, 1, hex('#c96a55')) } }
  const y = Y - 10, s = [0, 1, 0, -1][f.t], h = [0, 1, 1, 0][f.t]
  p.rect(M - 1, y + 1, 1, 1, INK); p.rect(M - 2, y - 2, 4, 3, fire); p.rect(M - 1 + s, y - 4 - h, 2, 3 + h, fire); if (f.t === 2) p.rect(M, y - 7, 1, 2, fire)
  p.rect(M - 1, y - 2, 2, 3, hot); if (h) p.rect(M - 1 + s, y - 3, 1, 1, hot)
}

const fedora: Paint = (p, b, f) => {
  const felt = hex('#8f6444'), fur = hex('#a9a7b4'), ring = hex('#3b3746'), s = [0, 1, 0, -1][f.t]
  // There may be a raccoon in it, but it's nobody's business.
  const ear = (x: number, k: number) => { p.rect(x, Y - 8, 3, 3, lit(fur, k)); p.rect(x + 1, Y - 7, 1, 2, hex('#e7a7a0')) }
  if (f.side) ear(M - 3, 1); else { ear(M - 5, 1.1); ear(M + 2, 0.85) }
  stack(p, Y - 6, [6, 8, 8, 8], felt); p.rect(M - 1 + f.front / 2, Y - 6, 2, 1, lit(felt, 0.6))
  stack(p, Y - 2, [8, 8], hex('#34293a')); stack(p, Y, [16, 12], i => (i ? lit(felt, 0.7) : lit(felt, 1.08)))
  const tail = (q: Pixels, x: number, d: number) => { for (let i = 0; i < 9; i++) { const w = i < 1 || i > 7 ? 2 : 3; q.rect(x + Math.round(d * Math.min(3, i / 2)) + (i > 3 ? s : 0), Y + 1 + i, w, 1, Math.floor(i / 2) % 2 ? ring : fur) } }
  if (f.back) tail(p, M - 1 + f.rear / 2, 0); else tail(b, f.side ? M - 6 : M + f.right * 6 - (f.right < 0 ? 2 : 0), f.side ? -1 : f.right)
}

const tam: Paint = (p, _, f) => {
  const cloth = hex('#b23a88'), d = f.side ? -1 : f.right
  stack(p, Y - 5, [10, 14, 16, 16, 12], cloth, d)
  stack(p, Y, [8, 8], i => lit(hex('#6f2058'), i ? 0.9 : 1.15))
  for (const k of [-1, 1]) p.line(M + d + k * 2, Y - 4, M + d + k * 6, Y - 3, lit(cloth, 0.72))
  p.rect(M + d - 1, Y - 6, 2, 1, lit(cloth, 0.7))
  // One spark. It does very little, but it does it to anything.
  const x = M - d * 8, y = Y - 8, c = hex('#c9f0ff')
  if (f.t === 1) p.rect(x, y, 1, 1, WHITE); if (f.t === 2) { p.rect(x - 2, y, 5, 1, c); p.rect(x, y - 2, 1, 5, c); p.set(x, y, WHITE) } if (f.t === 3) dots(p, c, [x - 2, y - 2], [x + 2, y - 2], [x - 2, y + 2], [x + 2, y + 2], [x, y])
}

const balloon: Paint = (p, _, f) => {
  const skin = hex('#e2c58c'), wicker = hex('#a8713a'), green = hex('#7fae4a'), up = [0, 1, 1, 0][f.t], patch = [hex('#c8553d'), hex('#7f9f4a')]
  for (const x of [M - 5, M + 4]) p.line(x, Y - 2, x, Y - 8 - up, hex('#7a5a38'))
  stack(p, Y - 18 - up, [6, 10, 12, 14, 14, 14, 14, 12, 10, 6], skin)
  for (const x of [M - 3, M + 2]) p.rect(x, Y - 17 - up, 1, 8, lit(skin, 0.8))
  const s = f.back ? -1 : 1; p.rect(M - 1 - s * 4, Y - 14 - up, 3, 3, patch[0]); p.rect(M - 1 + s * 3, Y - 12 - up, 3, 2, patch[1]); if (f.side) p.rect(M - 1, Y - 16 - up, 2, 2, patch[1])
  // The pilot, who has not yet been told where they are.
  const look = f.t > 1 ? 1 : 0, y = Y - 6
  p.rect(M - 2, y, 4, 4, green); p.rect(M - 4, y + 1, 2, 1, green); p.rect(M + 2, y + 1, 2, 1, lit(green, 0.8))
  if (!f.back) { dots(p, hex('#ffe066'), [M - 2, y + 1], [M + 1, y + 1], [M - 1, y + 1], [M, y + 1]); dots(p, INK, [M - 2 + look, y + 1], [M + look, y + 1]) }
  stack(p, Y - 2, [12, 12, 12, 10], wicker); grain(p, Y - 1, Y + 1, (x, cy, c) => ((x + cy) % 2 ? lit(c, 0.74) : null))
}

const bowl: Paint = (p, _, f) => {
  const glass = hex('#d9f2f8'), water = hex('#4fa9d8'), fish = hex('#ff8a30')
  stack(p, Y - 10, [8], glass); stack(p, Y - 9, [8, 10, 12, 14, 14, 14, 14, 12, 10], i => (i < 2 ? hex('#a9d9ea') : water))
  p.rect(M - 5, Y - 7, 10, 1, hex('#bfeaf5'))
  p.rect(M - 4, Y - 1, 8, 1, hex('#d8c08a')); p.rect(M + 3, Y - 4, 1, 3, hex('#4aa04a')); p.rect(M + 4, Y - 3, 1, 2, hex('#6cc04a'))
  stack(p, Y, [10, 10], i => lit(hex('#8a5bbd'), i ? 0.8 : 1.1)); grain(p, Y, Y + 1, (x, _, c) => (x % 2 ? lit(c, 0.85) : null))
  // Round and round, and every time it's all new.
  const at = [-3, -1, 1, 2, 0, -2][f.t], d = f.t < 3 ? 1 : -1, x = M + at, y = Y - 5 + (f.t % 3 === 1 ? 1 : 0)
  p.rect(x - 1, y, 3, 2, fish); p.rect(d > 0 ? x - 3 : x + 3, y - 1, 1, 4, lit(fish, 0.8)); p.rect(d > 0 ? x - 2 : x + 2, y, 1, 2, fish); dots(p, INK, [d > 0 ? x + 1 : x - 1, y])
  if (f.t % 2) dots(p, WHITE, [x + d * 3, y - 1])
  p.rect(M - 6, Y - 6, 1, 3, WHITE); p.rect(M - 5, Y - 7, 1, 1, WHITE)
}

const toadstool: Paint = (p, _, f) => {
  const cap = hex('#d8382f'), k = f.back ? 1 : 0
  stack(p, Y - 7, [6, 10, 12, 14, 16, 16, 16], cap)
  stack(p, Y, [14, 10], i => lit(hex('#f1e2bf'), i ? 0.75 : 1)); for (let x = M - 6; x < M + 7; x += 2) p.rect(x, Y, 1, 1, lit(hex('#f1e2bf'), 0.7))
  const at: [number, number, number][] = k ? [[-6, -4, 3], [0, -6, 3], [4, -3, 2], [-1, -2, 2]] : f.side ? [[-4, -5, 3], [2, -3, 3], [-7, -2, 2], [3, -6, 2]] : [[-3, -6, 3], [3, -4, 3], [-7, -3, 2], [-1, -2, 2]]
  for (const [x, y, w] of at) { p.rect(M + x, Y + y, w, 2, WHITE); p.rect(M + x + w - 1, Y + y + 1, 1, 1, lit(WHITE, 0.8)) }
  // A snail, on its way over.
  const x = M - 3 + f.t, y = Y - 9
  p.rect(x - 1, y + 1, 6, 1, hex('#e6c79a')); p.rect(x + 4, y - 1, 1, 2, hex('#e6c79a')); p.rect(x, y - 2, 3, 3, hex('#8a5bbd')); dots(p, lit(hex('#8a5bbd'), 1.4), [x + 1, y - 1], [x, y - 2])
}

const halo: Paint = (p, b, f) => {
  const gold = hex('#ffd859'), y = Y - 7 - (f.t === 1 || f.t === 2 ? 1 : 0), feather = hex('#fdfaf2'), flap = f.t % 2
  p.rect(M - 4, y - 1, 8, 1, lit(gold, 0.82)); p.rect(M - 6, y, 2, 1, gold); p.rect(M + 4, y, 2, 1, lit(gold, 0.85)); p.rect(M - 6, y + 1, 2, 1, gold); p.rect(M + 4, y + 1, 2, 1, gold); p.rect(M - 4, y + 2, 8, 1, lit(gold, 1.2))
  // Two small wings on a band, which do their best.
  p.rect(M - 4, Y, 8, 1, GOLD)
  const wing = (q: Pixels, x: number, d: number, c: RGB) => { q.rect(d > 0 ? x : x - 2, Y - 1, 3, 3, c); q.rect(d > 0 ? x + 2 : x - 4, Y - 3 - flap, 3, 4, c); q.rect(d > 0 ? x + 4 : x - 5, Y - 5 - flap, 2, 4, lit(c, 0.92)); q.rect(d > 0 ? x + 1 : x - 1, Y + 1, 1, 1, hex('#c9c3d4')) }
  if (f.side) { wing(b, M, -1, lit(feather, 0.7)); wing(p, M - 1, -1, feather) } else { wing(p, M - 5, -1, feather); wing(p, M + 4, 1, lit(feather, 0.9)) }
}

const wurm: Paint = (p, b, f) => {
  const hide = hex('#5fae4a'), eye = hex('#ffe45e'), shut = f.t === 0
  // It began at the top, and is resting.
  if (f.back) { const x = M + f.rear / 2; p.rect(x - 2, Y + 1, 4, 5, hide); p.rect(x + 1, Y + 1, 1, 5, lit(hide, 0.75)); p.rect(x - 1 + (f.t > 2 ? 1 : 0), Y + 6, 3, 2, lit(hide, 0.85)); p.rect(x + 1 + (f.t > 2 ? 1 : -1), Y + 8, 1, 2, hide) }
  else if (f.side) { b.line(M - 5, Y - 1, M - 8, Y + 4, hide, 4); b.line(M - 9, Y + 5, M - 10 - (f.t > 2 ? 1 : 0), Y + 8, lit(hide, 0.85), 2) }
  stack(p, Y - 6, [6, 10, 10, 10, 10, 10], hide)
  if (f.side) { p.rect(M + 4, Y - 3, 3, 3, hide); p.rect(M + 4, Y - 3, 3, 1, lit(hide, 1.2)); dots(p, INK, [M + 5, Y - 2]) }
  for (let i = 0; i < 3; i++) p.rect(f.side ? M - 5 + i * 3 : M - 1 + (f.half ? (f.back ? -2 + i : 1 - i) : 0), f.side ? Y - 8 + (i === 1 ? -1 : 0) : Y - 9 + i * (f.back ? 3 : 1), 2, f.side ? 3 : 2, hex('#e0793a'))
  if (f.back) { grain(p, Y - 5, Y + 7, (x, y, c) => (c[1] > c[0] + 20 && (x + y * 2) % 5 === 0 ? lit(c, 0.74) : null)); return }
  const l = f.side ? M - 4 : M - 5, w = f.side ? 11 : 10
  p.rect(l, Y, w, 1, hex('#8e2f3a')); for (let x = l; x < l + w; x += 2) p.rect(x, Y, 1, 2, WHITE)
  const orb = (x: number) => { p.rect(x, Y - 7, 3, 3, lit(hide, 1.15)); if (shut) p.rect(x, Y - 5, 3, 1, lit(hide, 0.5)); else { p.rect(x, Y - 6, 3, 2, eye); p.rect(x + (f.t === 1 ? 0 : f.t === 2 ? 2 : 1), Y - 6, 1, 2, INK) } }
  if (f.side) orb(M + 1); else { orb(M - 5 + f.front / 2); orb(M + 2 + f.front / 2); dots(p, INK, [M - 2 + f.front, Y - 2], [M + 1 + f.front, Y - 2]) }
}

const cat: Paint = (p, b, f) => {
  const fur = hex('#f0a052'), coat = hex('#d98440'), dark = hex('#a85523'), pale = hex('#fdeed4'), up = f.t === 1 || f.t === 2 ? 1 : 0, s = [0, 1, 1, 0][f.t], pink = hex('#e88a8a')
  const tail = (q: Pixels, x: number, d: number) => { for (let i = 0; i < 9; i++) q.rect(x + (i > 3 ? d * s : 0) + (i > 5 ? d : 0), Y - 1 + i, 2, 1, i > 6 ? pale : i % 3 === 1 ? dark : coat) }
  const head = (x: number, y: number) => {
    p.rect(x - 1, y + 1, 9, 5, dark)
    for (const [u, d] of [[x, 0], [x + 5, 1]]) { p.rect(u, y - 1, 2, 2, d ? lit(fur, 0.88) : fur); p.rect(u + d, y - 2, 1, 1, d ? lit(fur, 0.88) : fur); p.rect(u + 1 - d, y, 1, 1, pink) }
    p.rect(x, y + 1, 7, 5, fur); p.rect(x + 1, y + 4, 5, 2, pale); for (const u of [1, 3, 5]) p.rect(x + u, y + 1, 1, 1, dark)
    // One eye opens, to see whether anything has been done about dinner.
    p.rect(x + 1, y + 3, 2, 1, INK); if (f.t === 3) { p.rect(x + 4, y + 2, 2, 2, hex('#b8f07a')); p.rect(x + 5, y + 2, 1, 2, INK) } else p.rect(x + 4, y + 3, 2, 1, INK)
    p.rect(x + 3, y + 4, 1, 1, pink)
  }
  if (f.side) {
    tail(b, M - 7, -1)
    stack(p, Y - 5 - up, [8, 10, 12, 12, 12], coat, -1); stack(p, Y - up, up ? [12, 10] : [10], coat, -1)
    for (const x of [M - 5, M - 3, M - 1]) p.rect(x, Y - 5 - up, 1, 3, dark)
    head(M, Y - 6); p.rect(M + 1, Y + 1, 2, 1, pale); p.rect(M + 4, Y, 2, 2, pale)
  } else if (f.back) {
    stack(p, Y - 6 - up, [6, 10, 12, 14, 14, 14], coat); stack(p, Y - up, up ? [14, 12] : [12], coat); stack(p, Y + 1, [8], lit(coat, 0.75))
    for (const x of [M - 4, M - 1, M + 2]) p.rect(x + f.rear / 2, Y - 5 - up, 1, 3, dark)
    // Two ears, on the far side of it.
    p.rect(M - 4 - f.rear, Y - 8, 2, 2, fur); p.rect(M + 1 - f.rear, Y - 8, 2, 2, lit(fur, 0.85))
    tail(p, M + (f.half ? -4 : 2), 1)
  } else {
    tail(b, M + f.right * 7 - (f.right < 0 ? 1 : 0), f.right)
    stack(p, Y - 5 - up, [10, 14, 16, 16, 16], coat); stack(p, Y - up, up ? [16, 14] : [14], coat)
    for (const x of [M - 7, M - 5, M + 4, M + 6]) p.rect(x, Y - 4 - up, 1, 3, dark)
    head(M - 4 + f.front / 2, Y - 7); p.rect(M - 5, Y - 1, 2, 3, pale); p.rect(M + 3, Y - 1, 2, 3, lit(pale, 0.88))
  }
}

const feather: Paint = (p, b, f) => {
  const felt = hex('#4c9244'), red = hex('#e0503c')
  // A long one, that sweeps back and curls over at the tip.
  const quill = (q: Pixels, x: number, d: number) => {
    [[0, 2], [0, 3], [1, 4], [1, 4], [2, 5], [2, 5], [3, 5], [4, 4], [5, 4], [6, 3]].forEach(([u, w], i) => { for (let k = 0; k < w; k++) q.set(x + d * (u + k), Y - 1 - i, k === Math.floor(w / 2) ? lit(red, 0.68) : i % 3 === 2 && k === w - 1 ? lit(red, 0.8) : k === 0 ? lit(red, 1.35) : red) })
    q.rect(d > 0 ? x + 9 : x - 10, Y - 9, 2, 2, red); q.rect(d > 0 ? x + 10 : x - 10, Y - 7, 1, 1, lit(red, 0.8))
  }
  if (f.side ? !f.near : f.back) quill(b, f.side ? M - 1 : M + f.right * 2, f.side ? -1 : f.right)
  stack(p, Y - 5, [4, 6, 8, 8, 8], felt); p.rect(M - 1 + f.front / 2, Y - 5, 1, 3, lit(felt, 0.72))
  if (f.side) { p.rect(M - 6, Y - 3, 3, 4, lit(felt, 0.75)); p.rect(M - 6, Y, 13, 1, lit(felt, 1.2)); p.rect(M - 5, Y + 1, 9, 1, lit(felt, 0.7)); p.rect(M + 4, Y + 1, 5, 1, lit(felt, 0.8)); if (f.near) quill(p, M - 1, -1) }
  else if (f.back) { stack(p, Y - 2, [10, 12, 12, 8], i => lit(felt, i ? 0.8 : 1.15)); if (f.half) p.rect(M + 6, Y + 1, 2, 1, lit(felt, 0.6)) }
  else { stack(p, Y, [12, f.half ? 10 : 8], i => lit(felt, i ? 0.7 : 1.15), f.front / 2); quill(p, M + f.right * 3 - (f.right < 0 ? 1 : 0), f.right) }
}

export const HATS = {
  straw: { paint: straw },
  feather: { paint: feather },
  topper: { paint: topper, frames: 4, every: 1.3 },
  fedora: { paint: fedora, frames: 4, every: 0.35 },
  propeller: { paint: propeller, frames: 4, every: 0.09 },
  tam: { paint: tam, frames: 4, every: 0.22 },
  halo: { paint: halo, frames: 4, every: 0.28, glow: 0.35 },
  wurm: { paint: wurm, frames: 4, every: 0.9 },
  balloon: { paint: balloon, frames: 4, every: 0.7 },
  toadstool: { paint: toadstool, frames: 4, every: 1.6 },
  nightcap: { paint: nightcap, frames: 4, every: 0.4 },
  candle: { paint: candle, frames: 4, every: 0.14, glow: 0.6 },
  nest: { paint: nest, frames: 5, every: 0.8 },
  toque: { paint: toque, frames: 4, every: 0.45 },
  knit: { paint: knit },
  windup: { paint: windup, frames: 4, every: 0.3 },
  house: { paint: house, frames: 4, every: 0.6 },
  rooster: { paint: rooster, frames: 4, every: 0.5 },
  wig: { paint: wig },
  crown: { paint: crown, frames: 4, every: 0.16 },
  volcano: { paint: volcano, frames: 4, every: 0.4, glow: 0.45 },
  acorn: { paint: acorn, frames: 4, every: 0.5 },
  bowl: { paint: bowl, frames: 6, every: 0.35 },
  cat: { paint: cat, frames: 4, every: 0.8 },
  beard: { paint: beard, grown: true },
} satisfies Record<string, HatArt>

export type HatKey = keyof typeof HATS
export const HAT_KEYS = Object.keys(HATS) as HatKey[]

/** Which moment of its own movement a hat is at, so many seconds on. */
export function hatTick(hat: HatKey, clock: number): number {
  const h: HatArt = HATS[hat]
  return h.frames ? Math.floor(clock / (h.every ?? 0.3)) % h.frames : 0
}

/** The two layers of a hat, with the head at M and Y. */
function layers(hat: HatKey, view: View, far: boolean, tick: number): [Pixels, Pixels] {
  const p = new Pixels(W, H), b = new Pixels(W, H), side = view === 'side', back = view === 'back' || view === 'away', half = view === 'quarter' || view === 'away', h: HatArt = HATS[hat]
  h.paint(p, b, { side, back, half, front: side ? 4 : view === 'quarter' ? 2 : 0, rear: view === 'away' ? -2 : 0, right: back !== far ? 1 : -1, near: !far, t: tick % (h.frames ?? 1) })
  return [p, b]
}

/** Leans everything above the brim over. */
function leant(p: Pixels, by: number): Pixels {
  if (!by) return p
  const m = new Pixels(p.w, p.h)
  for (let y = 0; y < p.h; y++) {
    const d = Math.round(Math.max(0, Y - y) * by)
    for (let x = 0; x < p.w; x++) if (p.solid(x, y)) { const k = (y * p.w + x) * 4; m.set(x + d, y, [p.data[k], p.data[k + 1], p.data[k + 2]]) }
  }
  return m
}

/**
 * The player's picture with a hat on, on a larger canvas (WORN_W by WORN_H). frame is as paintCharacter gives it for the
 * same view, step and far, before it is mirrored; mirror what comes back just as one would have that. tick is hatTick's.
 */
export function wear(frame: Pixels, hat: HatKey, view: View, step: number, far = false, tick = 0): Pixels {
  const out = new Pixels(WORN_W, WORN_H), at = headAt(view, step)
  for (let y = 0; y < frame.h; y++) out.data.set(frame.data.subarray(y * frame.w * 4, (y + 1) * frame.w * 4), ((y + HAT_ABOVE) * WORN_W + HAT_SIDE) * 4)
  const made = layers(hat, at.view, at.turned !== far, tick).map(l => leant(at.turned ? l.mirror() : l, at.lean))
  const dx = HAT_SIDE + at.x + 4 - M, dy = HAT_ABOVE + at.y - ((HATS[hat] as HatArt).grown ? 0 : at.lift) - Y
  const each = (l: Pixels, f: (x: number, y: number, c: RGB) => void) => {
    for (let y = 0; y < l.h; y++) for (let x = 0; x < l.w; x++) if (l.solid(x, y)) { const k = (y * l.w + x) * 4; f(x, y, [l.data[k], l.data[k + 1], l.data[k + 2]]) }
  }
  const [over, under] = made, bare = new Pixels(W, H)
  bare.data.set(over.data)
  each(under.outline(), (x, y, c) => { if (!out.solid(x + dx, y + dy)) out.set(x + dx, y + dy, c) })
  // Where its edge falls on the player it is only a shadow.
  each(over.outline(), (x, y, c) => {
    const u = x + dx, v = y + dy, k = (v * WORN_W + u) * 4
    if (bare.solid(x, y) || !out.solid(u, v)) out.set(u, v, c)
    else if (out.data[k] + out.data[k + 1] + out.data[k + 2] > 120) out.set(u, v, lit([out.data[k], out.data[k + 1], out.data[k + 2]], 0.6))
  })
  return out
}

/** A hat on nobody, for a shelf or a bag. */
export function hatAlone(hat: HatKey, view: View = 'front', tick = 0): Pixels {
  const [p, b] = layers(hat, view, false, tick)
  for (let k = 0; k < p.data.length; k += 4) if (!p.data[k + 3] && b.data[k + 3]) p.data.set(b.data.subarray(k, k + 4), k)
  return p.outline()
}
