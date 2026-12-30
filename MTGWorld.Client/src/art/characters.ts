import type { Look } from '../world/sim.ts'
import { lookArt } from './looks/index.ts'
import { type Hat, tradeOf } from '../world/people.ts'
import { pick, rng } from '../world/rng.ts'
import { hex, lit, Pixels, type RGB } from './pixels.ts'
import { BOUND, DRAG, GLIDE, KICK, KNEE, REEL, SAT, SLUMP, STAR, TIPTOE, TWIRL } from './legs.ts'

// Small pixel people, painted once for each look, view and step of the walk.

/** quarter and away are the views between: turned half towards the viewer, and half from them. All but front and back face right. */
export type View = 'front' | 'quarter' | 'side' | 'away' | 'back'
export const SPRITE_W = 20
export const SPRITE_H = 27

export interface Build {
  skin: RGB
  hair: RGB
  body: RGB
  trim: RGB
  legs: RGB
  cape?: RGB
  head: 'hair' | 'helm' | 'hood' | 'hat' | 'bald' | 'skull' | 'ears' | 'fin' | 'folk'
  hold?: 'sword' | 'staff' | 'bow' | 'club' | 'trident' | 'cane' | 'basket'
  /** Pixels shorter than a person. */
  short?: number
  wide?: number
  robe?: boolean
  /** What tells one of the townsfolk from another. */
  locks?: Locks
  beard?: boolean
  hat?: Hat
  hatColor?: RGB
  apron?: RGB
  pack?: boolean
  cut?: 'plain' | 'vest' | 'stripes' | 'sash'
  /** A tunic that goes on into a short skirt, a band round the hair, and the color of the lips. */
  skirt?: boolean
  band?: RGB
  lips?: RGB
}

type Locks = 'none' | 'short' | 'long' | 'bun' | 'curly' | 'tail' | 'pigtails' | 'mane' | 'plait'

/** Dresses someone: their skin, their hair, their clothes, what trims those, their legs, what is on their head, and whatever else. */
export function dress(skin: string, hair: string, body: string, trim: string, legs: string, head: Build['head'], more: Partial<Build> = {}): Build {
  return { skin: hex(skin), hair: hex(hair), body: hex(body), trim: hex(trim), legs: hex(legs), head, ...more }
}
const b = dress

const BUILDS: Record<string, Build> = {
  knight: b('#e8b98f', '#c9ced8', '#c9ced8', '#e5c65a', '#8d94a3', 'helm', { hold: 'sword', cape: hex('#e8e2cf') }),
  merfolk: b('#6fc3b2', '#2f8f9e', '#2a6f9c', '#8fe3d0', '#4aa89a', 'fin', { hold: 'trident' }),
  wizard: b('#e8b98f', '#2f56a8', '#2f56a8', '#9fd0ff', '#24407d', 'hat', { hold: 'staff', robe: true }),
  skeleton: b('#e4dfcc', '#e4dfcc', '#4a4152', '#8a7fa0', '#cfc9b4', 'skull', { hold: 'sword' }),
  goblin: b('#7fae4a', '#7fae4a', '#a34a2c', '#e0a040', '#5a3a2c', 'ears', { hold: 'club', short: 5 }),
  brute: b('#b0643f', '#3a2320', '#6b4030', '#d9a05a', '#4a2f28', 'bald', { hold: 'club', wide: 2 }),
  elf: b('#e9c49a', '#d8b45a', '#3f7d45', '#c9d98a', '#5a4a30', 'ears', { hold: 'bow', cape: hex('#2f5f38') }),
  golem: b('#b3a78f', '#7c725f', '#9a8f79', '#e0a23a', '#6f6757', 'bald', { wide: 2 }),
  construct: b('#c99a55', '#c99a55', '#b9793f', '#8ff0e0', '#74553a', 'helm', { wide: 2 }),
  scarecrow: b('#dcbc7c', '#7a5530', '#8a6a44', '#d9a83a', '#6a5230', 'hat', { hold: 'staff' }),
  drifter: b('#c98f63', '#5f5670', '#75698a', '#d8c8a8', '#4f4658', 'hood', { hold: 'staff', cape: hex('#8f82a0') }),
  courier: b('#e3b58c', '#d9a83a', '#e2b33c', '#fff3b0', '#8a5f2e', 'hood', { cape: hex('#f0c84a') }),
}

const HEROES: Build[] = [
  b('#e8b98f', '#b58442', '#efe6c8', '#d9a83a', '#8b7f6a', 'hair', { cape: hex('#d9a83a'), hold: 'sword' }),
  b('#d9a884', '#2c3550', '#2f73c0', '#a9dcff', '#2b3f66', 'hair', { cape: hex('#1f4f96'), hold: 'staff' }),
  b('#d6c2b8', '#1d1a24', '#4a3a5e', '#a07fd0', '#2a2433', 'hood', { cape: hex('#2f2440'), hold: 'staff' }),
  b('#c98a5e', '#c2401f', '#b8391f', '#ffb347', '#4f2f28', 'hair', { cape: hex('#7f2016'), hold: 'sword' }),
  b('#a9714a', '#4a2f1c', '#3f8a40', '#d9e08a', '#5d4527', 'hood', { cape: hex('#2a5c30'), hold: 'bow' }),
]

/** What a woman of each color has otherwise: her hair, a skirt to the tunic, and a little color on the lips. The clothes and what she holds are the same, and so is the arm that strikes (paintArm). */
const HEROINES: Partial<Build>[] = [
  { head: 'folk', locks: 'long', band: hex('#d9a83a') },
  { head: 'folk', locks: 'pigtails', band: hex('#a9dcff') },
  { locks: 'long', hair: hex('#6a2f6e') },
  { head: 'folk', locks: 'mane' },
  { head: 'folk', locks: 'plait', hair: hex('#6e4425'), band: hex('#d9e08a') },
]
const WOMEN = HEROES.map((h, i): Build => ({ ...h, ...HEROINES[i], skirt: true, lips: hex(['#cf8a72', '#bb7a6a', '#a8788a', '#a65a40', '#8a5238'][i]) }))
/** The player's two looks, which are the variants of a hero: a man and a woman. */
export const MAN = 0, WOMAN = 1

const SKINS = ['#f1cba6', '#e8b98f', '#dca77f', '#c98f63', '#a9714a', '#7d4f33']
const HAIR = ['#2a211f', '#4a2f1c', '#6a4630', '#8f5a2c', '#b58442', '#d8b45a', '#a8401f', '#8b8790']
const GREY = ['#c9c6cc', '#e6e2dc', '#9a97a0']
const CLOTH = ['#9a6f48', '#7a8a4a', '#4f7a8a', '#8a4a4f', '#b08a3a', '#5f5a86', '#c8b48a', '#3f6a58', '#a8623a', '#6d6470', '#b9728a', '#46567a']
/** What each land likes to wear. */
const LOCAL = [['#efe6c8', '#d9a83a', '#c7d3e0'], ['#2f73c0', '#6fb6d0', '#2b3f66'], ['#4a3a5e', '#2f2a3a', '#7a5a86'], ['#b8391f', '#d9743a', '#5a3028'], ['#3f8a40', '#7aa04a', '#5d4527'], ['#a85f9a', '#6f5a80', '#c8b8c8'], ['#efe7d7', '#6fa39c', '#b8a488'], ['#c9954a', '#8f5230', '#5f6a60'], ['#cfd5de', '#8d96a4', '#c49a5e']]
const LEGS = ['#5b5148', '#3f3a45', '#6b5238', '#46506a', '#77694f']

const folk = new Map<string, Build>()
/** One of the townsfolk, dressed for their trade and otherwise as chance would have it. */
function villager(region: number, variant: number): Build {
  const key = `${region}/${variant}`, known = folk.get(key)
  if (known) return known
  const r = rng(variant * 97 + region * 13 + 5), t = tradeOf(variant)
  for (let i = 0; i < 4; i++) r()
  const cloth = () => hex(pick(r, r() < 0.4 ? LOCAL[region] : CLOTH)), old = t.build === 'old'
  const made: Build = {
    skin: hex(pick(r, SKINS)), hair: hex(pick(r, old ? GREY : HAIR)), body: cloth(), trim: cloth(), legs: hex(pick(r, LEGS)), head: 'folk',
    locks: pick(r, (old ? ['none', 'long', 'bun', 'short'] : ['short', 'short', 'long', 'bun', 'curly', 'tail', 'none']) as Locks[]),
    beard: t.build !== 'child' && r() < (old ? 0.5 : 0.28), hat: pick(r, t.hats) ?? undefined, hatColor: cloth(),
    apron: t.apron ? hex(t.apron) : undefined, pack: t.pack, robe: t.robe || (t.build !== 'child' && r() < 0.22),
    cape: t.cape ? cloth() : undefined, hold: t.hold, wide: t.build === 'wide' ? 1 : 0, cut: pick(r, ['plain', 'vest', 'stripes', 'sash'] as const),
  }
  folk.set(key, made)
  return made
}

const made = new Map<string, Build>()
/** Whether one of the townsfolk has a beard. */
export const bearded = (region: number, variant: number): boolean => !!villager(region, variant).beard

/** One of those that came later (looks/). */
function later(look: string): Build {
  let c = made.get(look)
  if (!c) {
    const dressed = lookArt(look)?.dressed
    if (!dressed) throw new Error(`There are no looks for a ${look} (art/looks).`)
    made.set(look, (c = dressed()))
  }
  return c
}

/** Beyond the four steps of the walk: heels kicked up behind, legs flung apart, heels clicked together to one side, and knees bent on landing. */
export const TUCK = 4, SPLIT = 5, CLICK = 6, CROUCH = 7

/** Paints one frame. The walk has four steps: stand, left, stand, right. struck leaves out the arm that strikes, which is drawn by itself (paintArm). far puts what is held in the hand away from the viewer, for a picture that is to be mirrored. reach holds a hand out; variant tells the townsfolk apart. */
export function paintCharacter(look: Look, region: number, view: View, step: number, far = false, reach = false, variant = 0, struck = false): Pixels {
  const p = new Pixels(SPRITE_W, SPRITE_H)
  if (look === 'wolf') return paintWolf(p, view, step).outline()
  const c = look === 'hero' ? (variant === WOMAN ? WOMEN : HEROES)[region] : look === 'villager' ? villager(region, variant) : BUILDS[look] ?? later(look)
  const knee = step === KNEE[0] || step === KNEE[1], bound = step === BOUND[0] || step === BOUND[1], drag = step === DRAG
  const glide = step === GLIDE[0] || step === GLIDE[1], tip = step === TIPTOE[0] || step === TIPTOE[1], slump = step === SLUMP, low = drag || slump
  // With the arms doing something of their own.
  const posed = !struck && (glide || tip || step === KICK || step === STAR || step === TWIRL)
  const swing = step === 1 || step === KNEE[0] || step === BOUND[0] || step === GLIDE[0] || step === TIPTOE[0] ? 1 : step === 3 || step === KNEE[1] || step === BOUND[1] || step === GLIDE[1] || step === TIPTOE[1] ? -1 : 0
  const bob = step === 1 || step === 3 || low ? 1 : 0
  const cx = 10, foot = 25, wide = c.wide ?? 0
  const crouch = step === CROUCH, aloft = step === TUCK || step === SPLIT || step === CLICK || step === REEL || step === STAR, sat = step === SAT, sore = sat || step === REEL
  const legLen = (c.short ? 4 : 6) - (crouch ? 2 : sat ? 4 : slump ? 1 : 0)
  const torso = c.short ? 6 : 7
  const hip = foot - legLen
  const top = hip - torso + bob
  const headTop = top - (low ? 6 : 7)
  const back = view === 'back' || view === 'away', side = view === 'side'
  // Half turned: the chest, the face and what is worn shift towards where the body points.
  const half = view === 'quarter' || view === 'away', turn = half ? 1 : 0
  const bw = side ? 6 : 8 + wide * 2
  const shade = (f: RGB, right = 1.0) => (x: number) => (x > cx + 1 ? lit(f, 0.78 * right) : x < cx - 2 ? lit(f, 1.12) : f)

  if (c.cape && !back) p.rect(cx - 5 - wide, top + 1, side ? 5 : half ? 8 + wide : 10 + wide * 2, torso + 3, lit(c.cape, 0.8))
  if (far && !struck) weapon()
  if (aloft && !c.robe) antics()
  else if ((knee || bound || low || glide || tip || step === KICK || step === TWIRL) && !c.robe) gait()
  else if (sat && !c.robe) {
    // Legs straight out in front, and toes up.
    const shoe = lit(c.legs, 0.5)
    if (side || half) { p.rect(cx, foot - 3, 6, 2, lit(c.legs, 0.76)); p.rect(cx - 2, foot - 2, 8, 2, c.legs); p.rect(cx + 6, foot - 5, 2, 5, shoe) }
    else if (back) p.rect(cx - 4, foot - 2, 8, 2, c.legs)
    else { p.rect(cx - 4, foot - 2, 3, 2, c.legs); p.rect(cx + 1, foot - 2, 3, 2, lit(c.legs, 0.8)); p.rect(cx - 5, foot - 1, 3, 3, shoe); p.rect(cx + 2, foot - 1, 3, 3, shoe) }
  }
  else if (c.robe) {
    p.rect(cx - 3, hip - 1, 6, legLen, shade(c.body))
    p.rect(cx - 4, foot - 2, 8, 1, c.trim)
    p.rect(cx - 3 + swing, foot - 1, 2, 1, lit(c.legs, 0.7))
    p.rect(cx + 1 - swing, foot - 1, 2, 1, lit(c.legs, 0.7))
  } else if (side) {
    p.rect(cx - 2 - swing * 2 - (crouch ? 1 : 0), hip, 3, legLen - (swing > 0 ? 1 : 0), lit(c.legs, 0.72))
    p.rect(cx - 1 + swing * 2 + (crouch ? 1 : 0), hip, 3, legLen - (swing < 0 ? 1 : 0), c.legs)
  } else if (half) {
    // The legs both stride along the way it goes and pass each other.
    const lift = view === 'away' ? -1 : 1
    p.rect(cx - 3 - wide - (swing < 0 ? 1 : 0), hip, 3 + wide, legLen - (swing * lift > 0 ? 2 : 0), c.legs)
    p.rect(cx + (swing > 0 ? 1 : 0), hip, 3 + wide, legLen - (swing * lift < 0 ? 2 : 0), lit(c.legs, 0.8))
  } else {
    p.rect(cx - 3 - wide - (crouch ? 1 : 0), hip, 3 + wide, legLen - (swing > 0 ? 2 : 0), c.legs)
    p.rect(cx + (crouch ? 1 : 0), hip, 3 + wide, legLen - (swing < 0 ? 2 : 0), lit(c.legs, 0.8))
  }
  if (c.skirt) {
    // It swings out against the leading leg.
    const at = cx - bw / 2 - (side ? 0 : 1), w = bw + (side ? 1 : 2), long = sat ? 1 : 3
    p.rect(at, hip - 1, w, long, shade(c.body)); p.rect(at - (swing < 0 ? 1 : 0), hip - 2 + long, w + (swing ? 1 : 0), 1, lit(c.body, 0.72))
  }
  p.rect(cx - bw / 2, top, bw, torso, shade(c.body))
  p.rect(cx - bw / 2, hip - 2 + bob, bw, 1, c.trim)
  if (!side && !back) p.rect(cx - 1 + turn, top, 2, 2, c.trim)
  if (look === 'skeleton' && !back) for (let i = 0; i < 3; i++) p.rect(cx - 2 + turn, top + 1 + i * 2, 5, 1, c.skin)

  if (c.cut === 'stripes') for (let y = top + 1; y < hip - 2; y += 2) p.rect(cx - bw / 2, y, bw, 1, lit(c.trim, 0.9))
  if (c.cut === 'sash' && !back && !side) p.line(cx - bw / 2, top, cx + bw / 2 - 1, hip - 2, c.trim, 2)
  if (c.cut === 'vest' && !back) { p.rect(cx - bw / 2, top, side ? 4 : 2, torso - 1, lit(c.trim, 0.8)); if (!side) p.rect(cx + bw / 2 - 2, top, 2, torso - 1, lit(c.trim, 0.65)) }
  if (c.apron) {
    if (back) p.rect(cx - bw / 2, hip - 2 + bob, bw, 1, c.apron)
    else p.rect(side ? cx : cx - 3 + turn, top + 2, side ? 3 : 6, torso + 1, x => (x > cx + 1 ? lit(c.apron!, 0.82) : c.apron!))
  }
  if (c.pack && !back) { if (side) p.rect(cx - 7, top - 1, 5, 7, hex('#7a5a3a')); else { p.rect(cx - 3, top, 1, torso - 2, hex('#5a4028')); p.rect(cx + 2, top, 1, torso - 2, hex('#5a4028')) } }

  // Arms swing against the legs.
  const arm = (x: number, s: number, f: number) => {
    p.rect(x, top + 1 + s, 2, torso - 2, lit(c.body, f))
    p.rect(x, top + torso - 1 + s, 2, 2, lit(c.skin, f))
  }
  // Off the ground they fly up a little.
  const up = aloft ? -2 : bound ? -1 : low ? 1 : 0, pump = knee ? 2 : 1, right = back !== far
  if (posed) { /* They are painted over the head, further down. */ }
  else if (side) { if (!reach && !struck) arm(cx - 1 - swing * (knee ? 3 : 2) + (low ? 2 : 0), up, 1.1) }
  else { if (!struck || right) arm(cx - bw / 2 - 1 + (aloft ? -1 : 0), swing * pump + up, 1.05); if (!struck || !right) arm(cx + bw / 2 - 1 + (aloft ? 1 : 0), -swing * pump + up, 0.75) }
  if (c.cape && back) p.rect(cx - 4 - wide - turn, top, 8 + wide * 2 - turn, torso + 3 - bob, shade(c.cape))
  if (c.pack && back) { p.rect(cx - 4, top - 1, 8, 7, shade(hex('#7a5a3a'))); p.rect(cx - 4, top - 3, 8, 2, hex('#b8a888')) }

  // The head, eight across. On tiptoe it looks the other way from the body.
  const behind = tip && !side ? !back : back
  const hx = cx - 4 + (tip && side ? -1 : side || half ? 1 : 0) + (low && side ? 1 : 0), hy = headTop
  p.rect(hx + 1, hy, 6, 8, c.skin)
  p.rect(hx, hy + 1, 8, 6, c.skin)
  p.rect(hx + 6, hy + 1, 2, 6, lit(c.skin, 0.84))
  const cover = (depth: number, f: RGB) => {
    p.rect(hx + 1, hy - 1, 6, 1, lit(f, 1.15))
    p.rect(hx, hy, 8, depth, f)
    p.rect(hx + 6, hy, 2, depth, lit(f, 0.8))
    // From half behind, a cheek still shows at the edge.
    if (behind) { p.rect(hx, hy, half ? 6 : 8, 6, f); if (half) p.rect(hx + 6, hy, 2, 3, lit(f, 0.8)); else p.rect(hx + 6, hy, 2, 6, lit(f, 0.8)) }
    if (side) p.rect(tip ? hx + 5 : hx, hy, 3, 6, f)
    if (view === 'quarter') p.rect(hx, hy, 2, 5, f)
  }
  switch (c.head) {
    case 'hair': cover(2, c.hair); if (!side && !behind) { p.rect(hx, hy + 2, 1, 2, c.hair); p.rect(hx + 7, hy + 2, 1, 2, lit(c.hair, 0.8)) } break
    case 'helm': cover(3, c.hair); p.rect(cx - 1 + turn, hy - 3, 2, 3, c.trim); if (!behind) p.rect(hx + (side ? 5 : 1), hy + 3, side ? 3 : 6, 2, hex('#22222e')); break
    case 'hood': cover(2, c.cape ?? c.body); if (!behind) { p.rect(tip && side ? hx + 5 : hx, hy, side ? 3 : half ? 2 : 1, 8, c.cape ?? c.body); if (!side) p.rect(hx + 7, hy, 1, 8, lit(c.cape ?? c.body, 0.75)) } if (c.locks) spill(); break
    case 'hat': cover(1, c.hair); p.rect(hx - 1, hy, 10, 1, c.trim); p.poly([[hx + 1, hy], [hx + 7, hy], [hx + 3, hy - 6]], c.hair); break
    case 'fin': cover(1, c.hair); p.rect(cx - 1, hy - 3, side ? 4 : 2, 4, c.trim); break
    case 'ears': cover(c.short ? 0 : 2, c.hair); p.rect(hx - 2, hy + 2, 2, 2, c.skin); p.rect(hx - 3, hy + 1, 1, 2, c.skin); if (!side) { p.rect(hx + 8, hy + 2, 2, 2, lit(c.skin, 0.84)); p.rect(hx + 10, hy + 1, 1, 2, lit(c.skin, 0.84)) } break
    case 'folk': {
      if (c.locks !== 'none') cover(2, c.hair)
      tresses()
      if (c.band) p.rect(hx, hy + 1, 8, 1, x => (x > hx + 5 ? lit(c.band!, 0.8) : c.band!))
      if (c.hat) hat(c.hat, c.hatColor ?? c.trim)
      break
    }
    case 'skull': case 'bald': if (c.hair !== c.skin && c.head === 'bald') p.rect(hx + 2, hy - 1, 4, 1, c.hair); break
  }
  if (!behind) {
    const eye = look === 'golem' ? hex('#8ff0e0') : look === 'goblin' ? hex('#ffe066') : hex('#20182a')
    const ey = hy + 4, big = c.head === 'skull' ? 2 : 1
    if (c.head === 'helm') { p.set(cx - 2 + turn, hy + 3, hex('#ffffff')); p.set(cx + 1 + turn, hy + 3, hex('#ffffff')) }
    // Screwed shut.
    else if (sore) { if (side) p.rect(hx + 5, ey, 3, 1, eye); else { p.rect(cx - 3 + turn * 2, ey, 2, 1, eye); p.rect(cx + 1 + turn * 2, ey, 2, 1, eye) } }
    else if (side) p.rect(tip ? hx + 1 : hx + 6, ey, big, 2, eye)
    else { p.rect(cx - 2 + turn * 2, ey, big, 2, eye); p.rect(cx + 1 + turn * 2, ey, big, 2, eye) }
  }

  if (c.lips && !behind && c.head !== 'helm') p.rect(side ? (tip ? hx + 1 : hx + 6) : hx + 3 + turn * 2, hy + 6, side ? 1 : 2, 1, c.lips)
  if (c.beard && !behind) p.rect(side ? hx + 4 : hx + 1 + turn, hy + 6, side ? 4 : 6, 2, c.hair)
  if (c.beard && !behind) p.rect(side ? hx + 5 : hx + 2 + turn, hy + 8, side ? 3 : 4, 1, lit(c.hair, 0.85))

  if (posed) limbs()
  if (!far && !struck) weapon()
  if (reach) {
    // Straight ahead, as it looks from here.
    const y = top + 1, sleeve = lit(c.body, 1.15)
    if (side) { p.rect(cx - 1, y + 1, 7, 2, sleeve); p.rect(cx + 6, y + 1, 2, 2, c.skin) }
    else if (view === 'quarter') { p.rect(cx + 2, y + 1, 4, 2, sleeve); p.rect(cx + 5, y + 2, 3, 3, c.skin) }
    else if (view === 'front') { p.rect(cx - 6, y + 1, 3, 4, sleeve); p.rect(cx - 7, y + 5, 4, 3, c.skin) }
    else if (view === 'away') { p.rect(cx + 4, y - 1, 3, 3, sleeve); p.rect(cx + 6, y - 3, 2, 3, c.skin) }
    else { p.rect(cx + 4, y - 3, 3, 5, sleeve); p.rect(cx + 5, y - 6, 2, 3, c.skin) }
  }
  return p.outline()

  /** Both arms, when they aren't just swinging, over all the rest. */
  function limbs() {
    const y = top + 1, fore = lit(c.body, 1.18), aft = lit(c.body, 0.85), hand = c.skin, l = cx - bw / 2 - 1, r = cx + bw / 2 - 1
    const out = (left: boolean) => { if (left) { p.rect(l - 2, y, 4, 2, fore); p.rect(l - 4, y, 2, 2, hand) } else { p.rect(r, y, 4, 2, aft); p.rect(r + 4, y, 2, 2, hand) } }
    const hang = (left: boolean) => { p.rect(left ? l : r, y, 2, torso - 2, left ? fore : aft); p.rect(left ? l : r, y + torso - 2, 2, 2, hand) }
    if (step === STAR) {
      const [a, b] = side ? [cx + 1, cx - 2] : [r, l + 1]
      p.line(a, y, a + 4, y - 5, side ? fore : aft, 2); p.rect(a + 4, y - 7, 2, 2, hand)
      p.line(b, y, b - 4, y - 5, side ? aft : fore, 2); p.rect(b - 5, y - 7, 2, 2, hand)
    } else if (side) {
      if (glide && swing < 0) { p.rect(cx - 5, y + 1, 5, 2, fore); p.rect(cx - 7, y + 1, 2, 2, hand) }
      else if (glide) { p.rect(cx, y, 5, 2, fore); p.rect(cx + 5, y, 2, 2, hand) }
      else if (tip) { p.rect(cx - 1, y + 1, 5, 2, fore); p.rect(cx + 4, y + 1, 2, 3, hand) }
      else if (step === KICK) { p.rect(cx - 1, y, 4, 2, fore); p.line(cx + 2, y, cx + 4, headTop + 4, fore, 2); p.rect(cx + 4, headTop + 2, 2, 2, hand) }
      else { p.rect(cx - 1, y, 3, 4, fore); p.rect(cx, y + 1, 2, 2, hand) }
    } else if (glide) { out(swing > 0); hang(swing < 0) }
    else if (tip) for (const x of [l, r]) { p.rect(x, y + 1, 2, 3, x === l ? fore : aft); p.rect(x, y - 1, 2, 2, hand) }
    else if (step === KICK) {
      // The free hand goes to the brow, and the other stays at the side with whatever is in it.
      const free = back !== far
      hang(!free)
      if (free) { p.rect(l - 2, y, 3, 2, fore); p.rect(l - 2, y - 4, 2, 4, fore); p.rect(l, headTop + 2, 2, 2, hand) } else { p.rect(r + 1, y, 3, 2, aft); p.rect(r + 2, y - 4, 2, 4, aft); p.rect(r, headTop + 2, 2, 2, hand) }
    } else { out(true); out(false) }
  }
  /** Where the weapon's hand is, when it isn't just swinging. */
  function grip(right: boolean): [number, number] | null {
    const y = top + 1, l = cx - bw / 2 - 1, r = cx + bw / 2 - 1
    if (!posed || step === KICK) return null
    if (step === STAR) return side ? [cx + 6, y - 4] : right ? [r + 5, y - 4] : [l - 3, y - 4]
    if (tip) return side ? [cx + 5, y + 2] : [right ? r + 1 : l, y]
    if (step === TWIRL) return side ? [cx + 1, y + 2] : right ? [r + 5, y + 1] : [l - 4, y + 1]
    return side ? (swing > 0 ? [cx + 6, y + 1] : null) : right === swing < 0 ? (right ? [r + 5, y + 1] : [l - 4, y + 1]) : null
  }

  /** The legs in one of the livelier ways of walking (gaits.ts). The near one leads if it swings forward, and the far one if not. */
  function gait() {
    const near = c.legs, dim = lit(c.legs, 0.76), lead = swing > 0 ? near : dim, other = swing > 0 ? dim : near, shoe = lit(c.legs, 0.5)
    // Seen from in front or behind, they are side by side.
    const at = swing > 0 ? cx - 3 : cx, rest = swing > 0 ? cx : cx - 3, out = swing > 0 ? -1 : 1
    if (step === KICK) {
      p.rect(side || half ? cx - 2 : cx - 3, hip, 3, legLen, near); p.rect(side || half ? cx - 2 : cx - 3, foot - 1, 4, 1, shoe)
      // Straight out in front, which from ahead is all sole.
      if (side || half) { p.rect(cx, hip - 1, 6, 3, lit(c.legs, 1.25)); p.rect(cx + 6, hip - 3, 2, 5, shoe) }
      else { p.rect(cx, hip - 1, 3, 2, dim); if (!back) p.rect(cx, hip, 4, 4, shoe) }
    } else if (step === TWIRL) {
      p.rect(cx - 2, hip, 3, legLen, near); p.rect(cx - 2, foot - 1, 3, 1, shoe)
      p.rect(cx + 1, hip, 3, 2, lit(c.legs, 1.1)); p.rect(cx, hip + 2, 3, 2, shoe)
    } else if (slump) {
      if (side || half) { p.rect(cx - 5, hip, 3, legLen, dim); p.rect(cx - 6, foot - 1, 3, 1, shoe); p.rect(cx - 1, hip, 5, 2, near); p.rect(cx + 1, hip + 2, 3, legLen - 2, near); p.rect(cx + 1, foot - 1, 4, 1, shoe) }
      else { p.rect(cx - 4, hip, 3, legLen, near); p.rect(cx - 5, foot - 1, 4, 1, shoe); p.rect(cx + 1, hip, 3, legLen, dim); p.rect(cx + 2, foot - 1, 4, 1, shoe) }
    } else if (glide) {
      if (side || half) { p.line(cx - 2, hip, cx - 5, foot - 2, other, 2); p.rect(cx - 6, foot - 2, 2, 2, shoe); p.line(cx, hip, cx + 3, foot - 3, lead, 2); p.rect(cx + 4, foot - 2, 3, 2, shoe) }
      else { p.rect(rest, hip, 3, legLen, other); p.line(at + 1, hip, at + 1 + out * 2, foot - 3, lead, 2); p.rect(at + out * 2, foot - 2, 3, 2, shoe) }
    } else if (tip) {
      if (side || half) { p.rect(cx - 2, hip, 2, legLen, other); p.rect(cx - 1, foot - 1, 2, 1, shoe); p.rect(cx, hip, 4, 2, lead); p.rect(cx + 2, hip + 2, 2, 1, lead); p.rect(cx + 2, hip + 3, 2, 1, shoe) }
      else { p.rect(rest, hip, 2, legLen, other); p.rect(rest, foot - 1, 2, 1, shoe); p.rect(at, hip, 3, legLen - 3, lead); p.rect(at, hip + legLen - 3, 2, 1, shoe) }
    } else if (drag) {
      if (side || half) { p.line(cx - 2, hip, cx - 6, foot - 3, dim, 2); p.rect(cx - 8, foot - 2, 3, 2, shoe); p.rect(cx - 1, hip, 3, legLen, near); p.rect(cx, foot - 1, 3, 1, shoe) }
      else { p.rect(cx - 3, hip, 3, legLen, near); p.line(cx + 1, hip, cx + 3, foot - 3, dim, 2); p.rect(cx + 3, foot - 2, 3, 2, shoe) }
    } else if (knee) {
      if (side || half) {
        p.rect(cx - 2, hip, 3, legLen, other); p.rect(cx - 2, foot - 1, 4, 1, shoe)
        p.rect(cx - 1, hip - 1, 8, 3, lit(c.legs, 1.3)); p.rect(cx + 5, hip + 1, 2, 2, lit(c.legs, 1.1)); p.rect(cx + 5, hip + 3, 3, 2, shoe)
      } else { p.rect(rest, hip, 3, legLen, other); p.rect(at, hip - 1, 3, back ? 2 : 3, lit(lead, back ? 1 : 1.2)); p.rect(at, hip + (back ? 1 : 2), 3, 2, shoe) }
    } else if (side || half) {
      p.line(cx - 2, hip, cx - 5, hip + 2, other, 2); p.rect(cx - 7, hip + 1, 2, 3, shoe)
      p.line(cx, hip, cx + 4, hip + 3, lead, 2); p.rect(cx + 5, hip + 3, 3, 2, shoe)
    } else {
      p.rect(rest, hip, 3, legLen - 1, other)
      p.line(at + 1, hip, at + 1 + out * 2, hip + 2, lead, 3); p.rect(at + out * 3, hip + 3, 3, 2, shoe)
    }
  }

  /** The legs in a jump over something. All but front and back face right, so behind is to the left. */
  function antics() {
    const near = c.legs, off = lit(c.legs, 0.74), sole = lit(c.legs, 0.5)
    if (step === TUCK) {
      if (side || half) {
        const by = side ? 0 : 1
        p.rect(cx - 1, hip, 3, 3, off); p.rect(cx - 5 + by, hip + 1, 5, 2, off); p.rect(cx - 6 + by, hip - 1, 2, 3, sole)
        p.rect(cx, hip, 3, 4, near); p.rect(cx - 4 + by, hip + 3, 5, 2, near); p.rect(cx - 5 + by, hip + 1, 2, 4, sole)
      } else {
        // From straight on, only the knees are to be seen; from behind, the soles.
        p.rect(cx - 3, hip, 3, 4, near); p.rect(cx, hip, 3, 4, off)
        if (back) { p.rect(cx - 3, hip + 1, 2, 3, sole); p.rect(cx + 1, hip + 1, 2, 3, sole) } else { p.rect(cx - 3, hip + 3, 2, 1, lit(near, 1.25)); p.rect(cx + 1, hip + 3, 2, 1, near) }
      }
    } else if (step === SPLIT || step === REEL || step === STAR) {
      p.line(cx - 2, hip, cx - 5, hip + 4, near, 2); p.line(cx + 1, hip, cx + 4, hip + 4, off, 2)
      p.rect(cx - 7, hip + 4, 3, 2, sole); p.rect(cx + 4, hip + 4, 3, 2, sole)
    } else {
      // Knees out and heels together, off to one side.
      const s = side || half ? -1 : 1
      p.line(cx - 2, hip, cx + s * 2 - 2, hip + 3, near, 2); p.line(cx + 1, hip, cx + s * 4, hip + 2, off, 2)
      p.line(cx + s * 2 - 2, hip + 3, cx + s * 5, hip + 4, near, 2)
      p.rect(cx + s * 6 - 1, hip + 1, 2, 3, sole); p.rect(cx + s * 6 - 1, hip + 4, 2, 2, lit(sole, 1.3))
    }
  }

  /** Hair that comes out from under a hood, down both sides. */
  function spill() {
    const h = c.hair, dim = lit(h, 0.8)
    if (behind) p.rect(hx + 1, hy + 6, half ? 4 : 6, 5, shade(h))
    else if (side) p.rect(hx + 2, hy + 3, 2, 8, h)
    else { p.rect(hx + 1, hy + 2, 1, 5, h); p.rect(hx, hy + 7, 2, 5, h); p.rect(hx + 6 + turn, hy + 7, 2, 5, dim); if (!half) p.rect(hx + 6, hy + 2, 1, 5, dim); p.rect(hx + 1, hy + 2, 6, 1, h) }
  }

  function tresses() {
    const h = c.hair, dim = lit(h, 0.8)
    switch (c.locks) {
      case 'short': if (!side && !back) { p.rect(hx, hy + 2, 1, 2, h); p.rect(hx + 7, hy + 2, 1, 2, dim) } break
      case 'long':
        if (back) p.rect(hx, hy + 5, 8, 5, shade(h))
        else if (side) p.rect(hx - 1, hy + 1, 3, 9, h)
        else { p.rect(hx - 1, hy + 1, 2, 9, h); p.rect(hx + 7, hy + 1, 2, 9, dim) }
        break
      case 'bun': if (side) p.rect(hx - 2, hy - 1, 3, 4, h); else p.rect(hx + 2, hy - 4, 4, 4, shade(h)); break
      case 'curly':
        p.rect(hx + 1, hy - 2, 6, 2, h)
        p.rect(hx - 1, hy, 2, 5, h)
        if (!side) p.rect(hx + 7, hy, 2, 5, dim)
        break
      case 'tail': if (back) p.rect(cx - 1, hy + 4, 2, 8, dim); else if (side) { p.rect(hx - 2, hy + 2, 2, 7, h) } break
      case 'pigtails': {
        const tie = c.band ?? c.trim, one = (x: number, f: RGB) => { p.rect(x, hy + 3, 2, 1, tie); p.rect(x, hy + 4, 2, 6, f); p.rect(x, hy + 10, 1, 1, f) }
        if (side) one(hx, h); else { one(hx - 2, h); one(hx + 8, dim); if (!back) { p.rect(hx, hy + 2, 1, 2, h); p.rect(hx + 7, hy + 2, 1, 2, dim) } }
        break
      }
      case 'mane':
        p.rect(hx + 1, hy - 2, 6, 2, lit(h, 1.15))
        if (back) { p.rect(hx - 1, hy, 10, 9, shade(h)); p.rect(hx, hy + 9, 8, 2, dim) }
        else if (side) { p.rect(hx - 2, hy, 4, 9, h); p.rect(hx - 1, hy + 9, 3, 1, dim) }
        else { p.rect(hx - 2, hy + 1, 3, 8, h); p.rect(hx + 7, hy + 1, 3, 8, dim); p.rect(hx - 1, hy + 9, 2, 1, h); p.rect(hx + 7, hy + 9, 2, 1, dim) }
        break
      case 'plait': {
        const pale = lit(h, 1.3), x = back ? cx - 1 : side ? hx + 1 : hx + 6 + turn, y = back ? hy + 5 : hy + 6
        if (!side && !back) { p.rect(hx, hy + 2, 1, 4, h); p.rect(hx + 7, hy + 2, 1, 5, dim) }
        p.rect(x, y, 2, 8, h); for (let i = 0; i < 8; i += 2) p.set(x + ((i / 2) % 2), y + i, pale)
        p.rect(x, y + 7, 2, 1, c.trim)
        break
      }
    }
  }

  function hat(kind: Hat, f: RGB) {
    const dim = lit(f, 0.8)
    switch (kind) {
      case 'cap': p.rect(hx, hy - 2, 8, 3, shade(f)); if (!back) p.rect(side ? hx + 5 : hx + 1, hy + 1, side ? 5 : 6, 1, dim); break
      case 'brim': p.rect(hx, hy - 3, 8, 3, shade(f)); p.rect(hx, hy - 1, 8, 1, c.trim); p.rect(hx - 3, hy, 14, 1, dim); break
      case 'scarf':
        cover(2, f)
        if (!back) { p.rect(hx, hy + 1, side ? 3 : 1, 7, f); if (!side) p.rect(hx + 7, hy + 1, 1, 7, dim); p.rect(hx + 1, hy + 8, 6, 1, dim) }
        break
      case 'feather': p.rect(hx, hy - 2, 8, 3, shade(f)); p.rect(hx - 1, hy + 1, 10, 1, dim); p.line(hx + 1, hy - 2, hx - 2, hy - 5, hex('#f3ead0'), 2); break
      case 'hood': cover(2, f); if (!back) { p.rect(hx, hy, side ? 3 : 1, 8, f); if (!side) p.rect(hx + 7, hy, 1, 8, dim) } break
      case 'helm': cover(2, hex('#aab2c0')); p.rect(hx - 1, hy + 2, 10, 1, hex('#7d8594')); break
    }
  }

  // Held in the right hand, wherever that is seen from here.
  function weapon() {
    const right = back !== far
    const [gx, gy] = grip(right) ?? [side ? cx + 3 + swing * 2 : right ? cx + bw / 2 + 1 : cx - bw / 2 - 2, top + torso - 1 + (side ? 0 : right ? -swing : swing)]
    const steel = hex('#dfe6f0'), wood = hex('#8a5f38')
    switch (c.hold) {
      case 'sword': p.rect(gx, gy - 8, 1, 8, steel); p.rect(gx - 1, gy - 1, 3, 1, c.trim); p.rect(gx, gy, 1, 2, wood); break
      case 'staff': p.rect(gx, gy - 9, 1, 14, wood); p.rect(gx - 1, gy - 11, 3, 3, c.trim); break
      case 'trident': p.rect(gx, gy - 9, 1, 14, wood); p.rect(gx - 1, gy - 11, 1, 3, steel); p.rect(gx + 1, gy - 11, 1, 3, steel); p.rect(gx, gy - 12, 1, 4, steel); break
      case 'cane': p.rect(gx, gy - 1, 1, foot - gy, wood); p.rect(gx - 1, gy - 1, 2, 1, wood); break
      case 'basket': p.rect(gx - 1, gy + 1, 4, 3, wood); p.rect(gx - 1, gy + 1, 4, 1, lit(wood, 1.3)); p.set(gx, gy, hex('#e8b060')); p.set(gx + 1, gy, hex('#d8443a')); break
      case 'club': p.rect(gx, gy - 3, 1, 4, wood); p.rect(gx - 1, gy - 8, 3, 5, lit(wood, 0.8)); break
      case 'bow': p.line(gx, gy - 7, gx - 2, gy - 3, wood); p.line(gx - 2, gy - 3, gx, gy + 2, wood); p.line(gx, gy - 6, gx, gy + 1, hex('#e8e0cc')); break
    }
  }
}

export const ARM = 46
/** The hero's striking arm with what is in its hand, pointing one way of so many round from the right and down, about a shoulder in the middle of the picture. */
export function paintArm(region: number, at: number, of: number): Pixels {
  const p = new Pixels(ARM, ARM), c = HEROES[region], a = (at / of) * Math.PI * 2, x = Math.cos(a), y = Math.sin(a), m = ARM / 2
  const to = (far: number, aside = 0): [number, number] => [m + x * far - y * aside, m + y * far + x * aside]
  const stroke = (from: number, far: number, ink: RGB, wide = 1, aside = 0) => p.line(...to(from, aside), ...to(far, aside), ink, wide)
  const steel = hex('#eef3fa'), wood = hex('#8a5f38')
  if (c.hold === 'sword') { stroke(6, 17, steel, 2); stroke(7, 16, hex('#ffffff')); p.line(...to(7, -2), ...to(7, 2), c.trim, 1) }
  else if (c.hold === 'bow') { p.line(...to(6, -7), ...to(9, -3), wood, 1); p.line(...to(9, -3), ...to(9, 3), wood, 2); p.line(...to(9, 3), ...to(6, 7), wood, 1); p.line(...to(6, -7), ...to(6, 7), hex('#e8e0cc'), 1) }
  else { stroke(1, 17, wood, 1); p.rect(Math.round(to(17)[0]) - 1, Math.round(to(17)[1]) - 1, 3, 3, c.trim) }
  stroke(0, 5, lit(c.body, 1.12), 3)
  p.rect(Math.round(to(6)[0]) - 1, Math.round(to(6)[1]) - 1, 2, 2, c.skin)
  return p.outline()
}
/** Where that shoulder is in a picture of the hero, from its top left. */
export const shoulder = (view: View, far: boolean): [number, number] => {
  const back = view === 'back' || view === 'away'
  return [view === 'side' ? 10 : back !== far ? 13 : 7, 15]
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
