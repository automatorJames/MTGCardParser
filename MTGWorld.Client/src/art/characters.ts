import type { Look } from '../world/sim.ts'
import { hex, lit, Pixels, type RGB } from './pixels.ts'

// Small pixel people, painted once for each look, view and step of the walk.

/** quarter and away are the views between: turned half towards the viewer, and half from them. All but front and back face right. */
export type View = 'front' | 'quarter' | 'side' | 'away' | 'back'
export const SPRITE_W = 20
export const SPRITE_H = 27

interface Build {
  skin: RGB
  hair: RGB
  body: RGB
  trim: RGB
  legs: RGB
  cape?: RGB
  head: 'hair' | 'helm' | 'hood' | 'hat' | 'bald' | 'skull' | 'ears' | 'fin'
  hold?: 'sword' | 'staff' | 'bow' | 'club' | 'trident'
  /** Pixels shorter than a person. */
  short?: number
  wide?: number
  robe?: boolean
}

const b = (skin: string, hair: string, body: string, trim: string, legs: string, head: Build['head'], more: Partial<Build> = {}): Build =>
  ({ skin: hex(skin), hair: hex(hair), body: hex(body), trim: hex(trim), legs: hex(legs), head, ...more })

const BUILDS: Record<Exclude<Look, 'wolf' | 'hero'>, Build> = {
  knight: b('#e8b98f', '#c9ced8', '#c9ced8', '#e5c65a', '#8d94a3', 'helm', { hold: 'sword', cape: hex('#e8e2cf') }),
  cleric: b('#c98f63', '#f3ead0', '#f3ead0', '#e2b33c', '#cbbf9b', 'hood', { hold: 'staff', robe: true }),
  merfolk: b('#6fc3b2', '#2f8f9e', '#2a6f9c', '#8fe3d0', '#4aa89a', 'fin', { hold: 'trident' }),
  wizard: b('#e8b98f', '#2f56a8', '#2f56a8', '#9fd0ff', '#24407d', 'hat', { hold: 'staff', robe: true }),
  skeleton: b('#e4dfcc', '#e4dfcc', '#4a4152', '#8a7fa0', '#cfc9b4', 'skull', { hold: 'sword' }),
  zombie: b('#8aa06f', '#3d3a34', '#5a4a4f', '#7a5a4a', '#3f3a45', 'bald'),
  goblin: b('#7fae4a', '#7fae4a', '#a34a2c', '#e0a040', '#5a3a2c', 'ears', { hold: 'club', short: 5 }),
  brute: b('#b0643f', '#3a2320', '#6b4030', '#d9a05a', '#4a2f28', 'bald', { hold: 'club', wide: 2 }),
  elf: b('#e9c49a', '#d8b45a', '#3f7d45', '#c9d98a', '#5a4a30', 'ears', { hold: 'bow', cape: hex('#2f5f38') }),
  courier: b('#e3b58c', '#d9a83a', '#e2b33c', '#fff3b0', '#8a5f2e', 'hood', { cape: hex('#f0c84a') }),
  villager: b('#dca77f', '#6a4630', '#9a6f48', '#d8c79a', '#5b5148', 'hair'),
}

const HEROES: Build[] = [
  b('#e8b98f', '#b58442', '#efe6c8', '#d9a83a', '#8b7f6a', 'hair', { cape: hex('#d9a83a'), hold: 'sword' }),
  b('#d9a884', '#2c3550', '#2f73c0', '#a9dcff', '#2b3f66', 'hair', { cape: hex('#1f4f96'), hold: 'staff' }),
  b('#d6c2b8', '#1d1a24', '#4a3a5e', '#a07fd0', '#2a2433', 'hood', { cape: hex('#2f2440'), hold: 'staff' }),
  b('#c98a5e', '#c2401f', '#b8391f', '#ffb347', '#4f2f28', 'hair', { cape: hex('#7f2016'), hold: 'sword' }),
  b('#a9714a', '#4a2f1c', '#3f8a40', '#d9e08a', '#5d4527', 'hood', { cape: hex('#2a5c30'), hold: 'bow' }),
]

/** Paints one frame. The walk has four steps: stand, left, stand, right. far puts what is held in the hand away from the viewer, for a picture that is to be mirrored. */
export function paintCharacter(look: Look, region: number, view: View, step: number, far = false): Pixels {
  const p = new Pixels(SPRITE_W, SPRITE_H)
  if (look === 'wolf') return paintWolf(p, view, step).outline()
  const c = look === 'hero' ? HEROES[region] : BUILDS[look]
  const swing = step === 1 ? 1 : step === 3 ? -1 : 0
  const bob = swing ? 1 : 0
  const cx = 10, foot = 25, wide = c.wide ?? 0
  const legLen = c.short ? 4 : 6
  const torso = c.short ? 6 : 7
  const hip = foot - legLen
  const top = hip - torso + bob
  const headTop = top - 7
  const back = view === 'back' || view === 'away', side = view === 'side'
  // Half turned: the chest, the face and what is worn shift towards where the body points.
  const half = view === 'quarter' || view === 'away', turn = half ? 1 : 0
  const bw = side ? 6 : 8 + wide * 2
  const shade = (f: RGB, right = 1.0) => (x: number) => (x > cx + 1 ? lit(f, 0.78 * right) : x < cx - 2 ? lit(f, 1.12) : f)

  if (c.cape && !back) p.rect(cx - 5 - wide, top + 1, side ? 5 : half ? 8 + wide : 10 + wide * 2, torso + 3, lit(c.cape, 0.8))
  if (far) weapon()
  if (c.robe) {
    p.rect(cx - 3, hip - 1, 6, legLen, shade(c.body))
    p.rect(cx - 4, foot - 2, 8, 1, c.trim)
    p.rect(cx - 3 + swing, foot - 1, 2, 1, lit(c.legs, 0.7))
    p.rect(cx + 1 - swing, foot - 1, 2, 1, lit(c.legs, 0.7))
  } else if (side) {
    p.rect(cx - 2 - swing * 2, hip, 3, legLen - (swing > 0 ? 1 : 0), lit(c.legs, 0.72))
    p.rect(cx - 1 + swing * 2, hip, 3, legLen - (swing < 0 ? 1 : 0), c.legs)
  } else if (half) {
    // The legs both stride along the way it goes and pass each other.
    const lift = view === 'away' ? -1 : 1
    p.rect(cx - 3 - wide - (swing < 0 ? 1 : 0), hip, 3 + wide, legLen - (swing * lift > 0 ? 2 : 0), c.legs)
    p.rect(cx + (swing > 0 ? 1 : 0), hip, 3 + wide, legLen - (swing * lift < 0 ? 2 : 0), lit(c.legs, 0.8))
  } else {
    p.rect(cx - 3 - wide, hip, 3 + wide, legLen - (swing > 0 ? 2 : 0), c.legs)
    p.rect(cx, hip, 3 + wide, legLen - (swing < 0 ? 2 : 0), lit(c.legs, 0.8))
  }
  p.rect(cx - bw / 2, top, bw, torso, shade(c.body))
  p.rect(cx - bw / 2, hip - 2 + bob, bw, 1, c.trim)
  if (!side && !back) p.rect(cx - 1 + turn, top, 2, 2, c.trim)
  if (look === 'skeleton' && !back) for (let i = 0; i < 3; i++) p.rect(cx - 2 + turn, top + 1 + i * 2, 5, 1, c.skin)

  // Arms swing against the legs.
  const arm = (x: number, s: number, f: number) => {
    p.rect(x, top + 1 + s, 2, torso - 2, lit(c.body, f))
    p.rect(x, top + torso - 1 + s, 2, 2, lit(c.skin, f))
  }
  if (side) arm(cx - 1 - swing * 2, 0, 1.1)
  else { arm(cx - bw / 2 - 1, swing, 1.05); arm(cx + bw / 2 - 1, -swing, 0.75) }
  if (c.cape && back) p.rect(cx - 4 - wide - turn, top, 8 + wide * 2 - turn, torso + 3 - bob, shade(c.cape))

  // The head, eight across.
  const hx = cx - 4 + (side || half ? 1 : 0), hy = headTop
  p.rect(hx + 1, hy, 6, 8, c.skin)
  p.rect(hx, hy + 1, 8, 6, c.skin)
  p.rect(hx + 6, hy + 1, 2, 6, lit(c.skin, 0.84))
  const cover = (depth: number, f: RGB) => {
    p.rect(hx + 1, hy - 1, 6, 1, lit(f, 1.15))
    p.rect(hx, hy, 8, depth, f)
    p.rect(hx + 6, hy, 2, depth, lit(f, 0.8))
    // From half behind, a cheek still shows at the edge.
    if (back) { p.rect(hx, hy, half ? 6 : 8, 6, f); if (half) p.rect(hx + 6, hy, 2, 3, lit(f, 0.8)); else p.rect(hx + 6, hy, 2, 6, lit(f, 0.8)) }
    if (side) p.rect(hx, hy, 3, 6, f)
    if (view === 'quarter') p.rect(hx, hy, 2, 5, f)
  }
  switch (c.head) {
    case 'hair': cover(2, c.hair); if (!side && !back) { p.rect(hx, hy + 2, 1, 2, c.hair); p.rect(hx + 7, hy + 2, 1, 2, lit(c.hair, 0.8)) } break
    case 'helm': cover(3, c.hair); p.rect(cx - 1 + turn, hy - 3, 2, 3, c.trim); if (!back) p.rect(hx + (side ? 5 : 1), hy + 3, side ? 3 : 6, 2, hex('#22222e')); break
    case 'hood': cover(2, c.cape ?? c.body); if (!back) { p.rect(hx, hy, side ? 3 : half ? 2 : 1, 8, c.cape ?? c.body); if (!side) p.rect(hx + 7, hy, 1, 8, lit(c.cape ?? c.body, 0.75)) } break
    case 'hat': cover(1, c.hair); p.rect(hx - 1, hy, 10, 1, c.trim); p.poly([[hx + 1, hy], [hx + 7, hy], [hx + 3, hy - 6]], c.hair); break
    case 'fin': cover(1, c.hair); p.rect(cx - 1, hy - 3, side ? 4 : 2, 4, c.trim); break
    case 'ears': cover(c.short ? 0 : 2, c.hair); p.rect(hx - 2, hy + 2, 2, 2, c.skin); p.rect(hx - 3, hy + 1, 1, 2, c.skin); if (!side) { p.rect(hx + 8, hy + 2, 2, 2, lit(c.skin, 0.84)); p.rect(hx + 10, hy + 1, 1, 2, lit(c.skin, 0.84)) } break
    case 'skull': case 'bald': if (c.hair !== c.skin && c.head === 'bald') p.rect(hx + 2, hy - 1, 4, 1, c.hair); break
  }
  if (!back) {
    const eye = look === 'zombie' || look === 'goblin' ? hex('#ffe066') : hex('#20182a')
    const ey = hy + 4, big = c.head === 'skull' ? 2 : 1
    if (c.head === 'helm') { p.set(cx - 2 + turn, hy + 3, hex('#ffffff')); p.set(cx + 1 + turn, hy + 3, hex('#ffffff')) }
    else if (side) p.rect(hx + 6, ey, big, 2, eye)
    else { p.rect(cx - 2 + turn * 2, ey, big, 2, eye); p.rect(cx + 1 + turn * 2, ey, big, 2, eye) }
  }

  if (!far) weapon()
  return p.outline()

  // Held in the right hand, wherever that is seen from here.
  function weapon() {
    const right = back !== far
    const gx = side ? cx + 3 + swing * 2 : right ? cx + bw / 2 + 1 : cx - bw / 2 - 2, gy = top + torso - 1 + (side ? 0 : right ? -swing : swing)
    const steel = hex('#dfe6f0'), wood = hex('#8a5f38')
    switch (c.hold) {
      case 'sword': p.rect(gx, gy - 8, 1, 8, steel); p.rect(gx - 1, gy - 1, 3, 1, c.trim); p.rect(gx, gy, 1, 2, wood); break
      case 'staff': p.rect(gx, gy - 9, 1, 14, wood); p.rect(gx - 1, gy - 11, 3, 3, c.trim); break
      case 'trident': p.rect(gx, gy - 9, 1, 14, wood); p.rect(gx - 1, gy - 11, 1, 3, steel); p.rect(gx + 1, gy - 11, 1, 3, steel); p.rect(gx, gy - 12, 1, 4, steel); break
      case 'club': p.rect(gx, gy - 3, 1, 4, wood); p.rect(gx - 1, gy - 8, 3, 5, lit(wood, 0.8)); break
      case 'bow': p.line(gx, gy - 7, gx - 2, gy - 3, wood); p.line(gx - 2, gy - 3, gx, gy + 2, wood); p.line(gx, gy - 6, gx, gy + 1, hex('#e8e0cc')); break
    }
  }
}

function paintWolf(p: Pixels, view: View, step: number): Pixels {
  const fur = hex('#6d6a72'), dark = hex('#4b4852'), pale = hex('#a9a4a8'), eye = hex('#ffd54a')
  const s = step === 1 ? 1 : step === 3 ? -1 : 0
  if (view === 'side') {
    p.rect(1, 13, 4, 2, dark); p.rect(3, 14, 12, 6, fur); p.rect(4, 14, 9, 2, dark); p.rect(5, 19, 8, 1, pale)
    for (const [x, d] of [[4, s], [6, -s], [11, -s], [13, s]]) p.rect(x + d, 20, 2, 5, d > 0 ? fur : dark)
    p.rect(13, 10, 5, 6, fur); p.rect(17, 13, 3, 2, pale); p.rect(13, 8, 2, 2, dark); p.set(16, 12, eye); p.rect(19, 13, 1, 1, dark)
  } else {
    p.rect(6, 14, 8, 7, fur); p.rect(6, 14, 8, 2, dark)
    p.rect(6, 20, 2, 5 - Math.max(0, s), fur); p.rect(12, 20, 2, 5 - Math.max(0, -s), dark)
    if (view === 'front') {
      p.rect(6, 9, 8, 7, fur); p.rect(8, 13, 4, 3, pale); p.rect(9, 14, 2, 1, hex('#20182a'))
      p.set(7, 11, eye); p.set(12, 11, eye); p.rect(6, 7, 2, 2, dark); p.rect(12, 7, 2, 2, dark)
    } else {
      p.rect(7, 8, 6, 5, dark); p.rect(6, 7, 2, 2, dark); p.rect(12, 7, 2, 2, dark); p.rect(9, 12, 2, 7, pale)
    }
  }
  return p
}
