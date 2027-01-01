import { hex, mix, type RGB } from '../pixels.ts'
import type { Face, Locks } from './build.ts'
import type { Kit } from './parts.ts'
import { globe, PART, type Ramp, ramp } from './pen.ts'

// Heads: the skull and its jaw, the eyes, the brows, the nose and the mouth. A head is 16 by 16 from (hx, hy), with the
// brows at the fifth row, the eyes from the seventh, the nose at the eleventh and the mouth at the thirteenth.

const INK = hex('#1d1426'), WHITE = hex('#fffaf2')

/** How far the outline of a head comes in, row by row, from the front. */
const JAWS: Record<Face['jaw'], readonly number[]> = {
  round: [4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 4],
  fine: [4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 3, 4, 6],
  square: [4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 3],
  gaunt: [4, 2, 1, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 2, 3, 5],
}
/** And from the side, facing right: the back of the head, and the profile. */
const NAPE = [5, 3, 1, 0, 0, 0, 0, 0, 0, 0, 1, 2, 4, 6, 7, 9]
const PROFILES: Record<Face['jaw'], readonly number[]> = {
  round: [12, 14, 15, 15, 15, 15, 15, 14, 15, 16, 17, 16, 15, 16, 15, 13],
  fine: [12, 14, 15, 15, 15, 15, 15, 14, 14, 15, 16, 15, 15, 15, 14, 12],
  square: [12, 14, 15, 15, 15, 15, 16, 14, 15, 16, 17, 17, 15, 16, 16, 15],
  gaunt: [12, 14, 15, 15, 15, 15, 16, 14, 15, 17, 17, 17, 15, 16, 16, 13],
}

/** The features of someone, with what isn't said filled in. */
export function faceOf(c: { sex?: 'f' | 'm'; child?: boolean; old?: boolean; face?: Partial<Face>; lips?: RGB }, by = 0): Face {
  const f = c.sex === 'f', young = !!c.child
  return {
    eyes: EYES[by % EYES.length], lids: f ? 'lash' : 'open', brow: c.old ? 'bushy' : f ? 'arch' : young ? 'soft' : by % 3 ? 'level' : 'soft', mouth: c.lips ? 'lips' : by % 2 || young ? 'smile' : 'calm',
    jaw: f ? 'fine' : young ? 'round' : by % 5 < 2 ? 'square' : 'round', shade: hex('#8a5a80'), brows: [0, 0, 0], blush: f || young, lined: !!c.old, ...c.face,
  }
}
const EYES = ['#5a3a22', '#3f6fa8', '#4a7a3a', '#3a2a20', '#7a5a2a', '#5f7f8f', '#6a4a30'].map(hex)

/** Where the head begins and ends in a row, from its left edge. */
export function outline({ s, f }: Kit, y: number): [number, number] {
  if (s.side) return [NAPE[y], s.back ? 16 : PROFILES[f.jaw][y]]
  const i = s.back ? JAWS.round[y] : JAWS[f.jaw][y]
  // Half turned, the far cheek is rounder and the near one goes on to the ear.
  return s.view === 'quarter' ? [Math.max(0, i - 1), 16 - i] : [i, 16 - i]
}

/** The ways of wearing hair that leave the ears bare. */
const EARS: ReadonlySet<Locks> = new Set<Locks>(['none', 'short', 'swept', 'bun', 'tail', 'crop', 'rim'])
/** The head without hair, with its features if they are to be seen. */
export function head(k: Kit) {
  const { p, s, f, t: { skin } } = k, { hx, hy, side, back } = s
  p.part = back ? PART.rest : PART.face
  for (let y = 0; y < 16; y++) {
    const [a, b] = outline(k, y)
    for (let x = a; x < b; x++) p.set(hx + x, hy + y, skin[y === 15 ? 1 : x >= b - 2 ? 1 : x >= b - 1 || (x > 11 && y > 12) ? 1 : x < a + 2 && y > 5 && y < 12 && !side ? 3 : 2])
  }
  if (back) { if (s.half) { ear(k, 12); p.rect(hx + 14, hy + 8, 1, 4, skin[2]) } return }
  if (side) {
    p.rect(hx + 9, hy + 6, 4, 1, skin[3]); p.rect(hx + 9, hy + 10, 3, 2, skin[3]); p.set(hx + 15, hy + 11, skin[1]); p.rect(hx + 7, hy + 14, 5, 1, skin[1])
    ear(k, 6)
  } else if (s.view === 'quarter') ear(k, 2)
  else if (!k.c.locks || EARS.has(k.c.locks)) { p.rect(hx - 1, hy + 8, 1, 3, skin[2]); p.rect(hx + 16, hy + 8, 1, 3, skin[1]) }
  if (f.blush) {
    const c = mix(skin[2], hex('#ee6a60'), 0.3), u = s.turn
    if (side) p.rect(hx + 10, hy + 11, 3, 1, c); else { p.rect(hx + 2 + u, hy + 11, 3, 1, c); p.rect(hx + 11 + u, hy + 11, u ? 2 : 3, 1, c) }
  }
  if (f.lined) { if (side) p.line(hx + 11, hy + 11, hx + 12, hy + 13, skin[1]); else { p.set(hx + 4 + s.turn, hy + 12, skin[1]); p.set(hx + 11 + s.turn, hy + 12, skin[1]); p.rect(hx + 3 + s.turn, hy + 11, 2, 1, skin[1]); p.rect(hx + 11 + s.turn, hy + 11, 2, 1, skin[1]) } }
  nose(k); mouth(k)
  if (side) eye(k, hx + 11, -1); else { eye(k, hx + 3 + s.turn, -1); eye(k, hx + 10 + s.turn, 1, s.turn ? 2 : 3) }
  p.part = PART.rest
}

function ear({ p, s, t: { skin } }: Kit, at: number) { const { hx, hy } = s; p.rect(hx + at, hy + 7, 3, 4, skin[2]); p.set(hx + at + 1, hy + 11, skin[1]); p.rect(hx + at + 1, hy + 8, 1, 2, skin[1]); p.rect(hx + at + 3, hy + 7, 1, 4, skin[1]) }

function nose({ p, s, f, t: { skin } }: Kit) {
  const { hx, hy, side, turn } = s
  if (side) return
  const x = hx + 7 + turn, big = f.jaw === 'square' || f.jaw === 'gaunt'
  if (turn) { p.set(x + 1, hy + 9, skin[3]); p.rect(x + 1, hy + 10, 2, 1, skin[3]); p.rect(x + 1, hy + 11, 2, 1, skin[1]); if (big) p.set(x + 3, hy + 10, skin[1]) }
  else { p.set(x, hy + 10, skin[3]); p.rect(x + 1, hy + (big ? 9 : 10), 1, big ? 2 : 1, skin[1]); p.rect(x, hy + 11, 2, 1, skin[1]) }
}

function mouth({ p, c, s, f, t: { skin } }: Kit) {
  const { hx, hy, side, turn } = s, red = mix(skin[0], hex('#7a1f2a'), 0.45), y = hy + 13
  if (f.mouth === 'lips') {
    const l = ramp(c.lips ?? hex('#b04a4a'))
    if (side) { p.rect(hx + 13, hy + 12, 2, 1, l[1]); p.rect(hx + 13, y, 2, 1, l[3]) }
    else { const x = hx + 6 + turn; p.rect(x, hy + 12, 4, 1, l[1]); p.set(x + 1, hy + 12, l[2]); p.rect(x + 1, y, 2, 1, l[3]) }
    return
  }
  const x = side ? hx + 12 : hx + 6 + turn, w = side ? 3 : 4
  p.rect(x, y, w, 1, red)
  switch (f.mouth) {
    case 'smile': p.set(x - 1, y - 1, red); if (!side) p.set(x + 4, y - 1, red); break
    case 'scowl': p.set(x - 1, y + 1, red); if (!side) p.set(x + 4, y + 1, red); break
    case 'smirk': if (side) p.set(x - 1, y - 1, red); else { p.set(x + 4, y - 1, red); p.set(x + 5, y - 2, skin[1]) } break
    case 'fangs': p.rect(x - 1, y, w + (side ? 1 : 2), 1, red); p.set(side ? x + 1 : x, y + 1, WHITE); if (!side) p.set(x + 3, y + 1, WHITE); break
  }
  if (f.mouth !== 'fangs' && !side) p.rect(x + 1, y + 1, 2, 1, skin[1])
}

/** One eye, three across from x: outer is the side its outer corner is on. The far one of a face half turned is a little narrower. */
function eye({ p, s, f, c, t: { skin, hair } }: Kit, x: number, outer: -1 | 1, w = 3) {
  const y = s.hy + 7, lash = mix(INK, skin[0], f.lids === 'open' ? 0.3 : 0), iris = f.eyes, glow = mix(iris, WHITE, 0.35), dark = mix(INK, iris, 0.12), white = outer < 0 ? x : x + w - 1, in0 = outer < 0 ? x + 1 : x, wide = w - 1
  const fur = f.brows[0] + f.brows[1] + f.brows[2] ? f.brows : c.head === 'bald' ? skin[0] : mix(hair[1], hair[0], 0.4)
  p.part = PART.eye
  if (s.sore) { p.line(outer < 0 ? x : x + w - 1, y + 1, outer < 0 ? x + 2 : x + w - 3, y + 2, dark); p.line(outer < 0 ? x : x + w - 1, y + 3, outer < 0 ? x + 2 : x + w - 3, y + 2, dark) }
  else if (f.lids === 'glow') { p.rect(x, y, w, 4, INK); p.rect(x, y + 1, w, 2, iris); p.set(outer < 0 ? x + 1 : x + w - 2, y + 1, mix(iris, WHITE, 0.7)) }
  else if (f.lids === 'narrow') { p.rect(x, y + 1, w, 1, lash); p.set(white, y + 2, WHITE); p.rect(in0, y + 2, wide, 1, iris); p.set(outer < 0 ? in0 : in0 + wide - 1, y + 2, dark); p.rect(x, y + 3, w, 1, skin[1]) }
  else if (f.lids === 'sultry') {
    p.rect(x, y - 1, w, 2, f.shade); p.rect(x, y + 1, w, 1, lash); p.set(outer < 0 ? x - 1 : x + w, y, lash); p.set(outer < 0 ? x - 1 : x + w, y + 1, lash)
    p.set(white, y + 2, WHITE); p.rect(in0, y + 2, wide, 1, dark); p.set(white, y + 3, WHITE); p.rect(in0, y + 3, wide, 1, iris); p.set(outer < 0 ? in0 + wide - 1 : in0, y + 3, glow)
  } else {
    const tall = f.lids === 'lash' || c.child
    p.rect(x, y, w, 1, lash); if (f.lids === 'lash') p.set(outer < 0 ? x - 1 : x + w, y, lash)
    p.rect(white, y + 1, 1, tall ? 3 : 2, WHITE); p.rect(in0, y + 1, wide, 1, dark); p.set(in0, y + 1, tall ? WHITE : dark); p.rect(in0, y + 2, wide, 1, iris); if (tall) p.set(outer < 0 ? in0 : in0 + wide - 1, y + 2, dark)
    if (tall) p.rect(in0, y + 3, wide, 1, glow)
  }
  p.part = PART.face
  // The brow, from its outer end to its inner one.
  const b = s.hy + 5, at = (i: number, d: number) => p.set(outer < 0 ? x - 1 + i : x + w - i, b + d, fur)
  switch (f.brow) {
    case 'soft': at(1, 0); at(2, 0); at(3, 0); break
    case 'level': for (let i = 0; i < 4; i++) at(i, 0); break
    case 'bushy': for (let i = 0; i < 4; i++) { at(i, 0); if (i) at(i, -1) } break
    case 'fierce': at(0, -1); at(1, -1); at(1, 0); at(2, 0); at(2, 1); at(3, 1); at(4, 1); break
    case 'arch': at(0, 0); at(1, -1); at(2, -1); at(3, 0); break
  }
}

/** A beard on the jaw, with a moustache; long is how far it hangs below the chin. */
export function beard(k: Kit, long = 3, r: Ramp = k.t.hair) {
  const { p, s } = k, { hx, hy, side, back, turn } = s
  if (back) return
  const fill = (x: number, y: number) => r[(x * 3 + (y >> 1)) % 5 === 0 ? 1 : x > hx + 11 + turn ? 1 : (x + y) % 6 === 0 ? 3 : 2]
  if (side) {
    p.poly([[hx + 8, hy + 9], [hx + 10, hy + 12], [hx + 16, hy + 12], [hx + 16, hy + 15], [hx + 14, hy + 16 + long], [hx + 10, hy + 15 + long], [hx + 7, hy + 14]], fill)
    p.rect(hx + 13, hy + 13, 3, 1, k.t.skin[0])
    return
  }
  const [a, b] = [Math.max(0, turn - 1), 16]
  p.poly([[hx + a, hy + 9], [hx + a + 2, hy + 12], [hx + b - 2, hy + 12], [hx + b, hy + 9], [hx + b, hy + 13], [hx + b - 3, hy + 16 + long * 0.5], [hx + 8 + turn, hy + 16.5 + long], [hx + a + 3, hy + 16 + long * 0.5], [hx + a, hy + 13]], fill)
  p.rect(hx + 6 + turn, hy + 13, 4, 1, k.t.skin[0]); p.rect(hx + 6 + turn, hy + 12, 1, 1, r[3]); p.rect(hx + 9 + turn, hy + 12, 1, 1, r[3])
}

/** A bare skull. */
export function bones(k: Kit) {
  const { p, s, t: { skin } } = k, { hx, hy, side, back, turn } = s
  p.part = back ? PART.rest : PART.face
  p.ellipse(hx + 8, hy + 6.5, 8, 7, globe(skin, hx + 8, hy + 6.5, 8, 7, true))
  if (side) { p.rect(hx + 7, hy + 10, 8, 5, skin[2]); p.rect(hx + 7, hy + 14, 7, 1, skin[1]) } else if (!back) { p.rect(hx + 3 + turn, hy + 10, 10, 5, skin[2]); p.rect(hx + 11 + turn, hy + 10, 2, 5, skin[1]) } else p.rect(hx + 4, hy + 11, 8, 3, skin[1])
  if (!back) {
    const u = turn, socket = (x: number, w: number) => { p.part = PART.eye; p.rect(x, hy + 6, w, 4, INK); p.part = PART.face; p.rect(x, hy + 5, w, 1, skin[0]) }
    if (side) { socket(hx + 10, 4); p.rect(hx + 14, hy + 10, 1, 2, INK); for (const x of [9, 11, 13]) p.rect(hx + x, hy + 12, 1, 3, skin[0]) }
    else { socket(hx + 2 + u, 4); socket(hx + 10 + u, u ? 3 : 4); p.rect(hx + 7 + u, hy + 10, 2, 1, INK); for (const x of [4, 6, 8, 10]) p.rect(hx + x + u, hy + 12, 1, 3, skin[0]) }
  }
  p.part = PART.rest
}
