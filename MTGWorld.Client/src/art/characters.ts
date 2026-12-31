import type { Look } from '../world/sim.ts'
import { sexOf, tradeOf } from '../world/people.ts'
import { pick, rng } from '../world/rng.ts'
import { heroOf } from './heroes/index.ts'
import { lookArt } from './looks/index.ts'
import { type Build, dress, type Locks, type View } from './people/build.ts'
import { heldOf, lineOf } from './people/held.ts'
import { figure, type Kit, kit, plain } from './people/parts.ts'
import { PART, Pen, type Pt } from './people/pen.ts'
import { FOOT, SPRITE_H, SPRITE_W } from './people/stance.ts'
import { hex, Pixels } from './pixels.ts'

// Everybody with two legs, painted once for each look, view and step of the walk: who there is, and how they are dressed.
// The painting itself is in people/, and the player's own looks are in heroes/.

export { type Build, dress, type View } from './people/build.ts'
export { FINE, FRAME, SPRITE_H, SPRITE_W } from './people/stance.ts'
export { CLICK, CROUCH, SPLIT, TUCK } from './legs.ts'
export { type Figure, HEROES, heroOf, MAN, WOMAN } from './heroes/index.ts'

const b = dress

/** Bare ribs over nothing. */
function ribs(k: Kit) {
  const { p, s, t } = k, { cx, top, hip, side, back, turn } = s, dark = hex('#241c30'), m = side ? cx + 1 : cx + turn
  plain.trunk(k)
  const w = side ? 3 : 5
  p.rect(m - w, top + 1, w * 2, hip - top - 4, dark)
  for (let y = top + 2; y < hip - 3; y += 2) p.rect(m - w + (y > top + 7 ? 1 : 0), y, w * 2 - (y > top + 7 ? 2 : 0), 1, u => t.skin[u < m - 1 ? 3 : u < m + 2 ? 2 : 1])
  if (!side) p.rect(m - 1, top + 1, 2, hip - top - 4, t.skin[back ? 1 : 3])
}
/** Stone, with cracks that something shines through. */
function cracks(k: Kit) {
  const { p, s } = k, { cx, top, turn } = s, glow = hex('#ffb84a'), x = cx + (s.side ? 0 : turn), deep = k.t.skin[0]
  p.line(x - 5, top + 1, x - 2, top + 5, deep); p.line(x - 2, top + 5, x - 4, top + 9, deep); p.line(x + 5, top + 3, x + 2, top + 7, deep)
  if (!s.back) { p.set(x - 2, top + 5, glow); p.set(x - 3, top + 4, glow); p.set(x + 3, top + 6, glow) }
}

const BUILDS: Record<string, Build> = {
  knight: b('#e8b98f', '#c9ced8', '#c9ced8', '#e5c65a', '#8d94a3', 'helm', { hold: 'sword', cape: hex('#e8e2cf') }),
  merfolk: b('#6fc3b2', '#2f8f9e', '#2a6f9c', '#8fe3d0', '#4aa89a', 'fin', { hold: 'trident' }),
  wizard: b('#e8b98f', '#2f56a8', '#2f56a8', '#9fd0ff', '#24407d', 'hat', { hold: 'staff', robe: true, face: { brow: 'bushy' } }),
  skeleton: b('#e4dfcc', '#e4dfcc', '#4a4152', '#8a7fa0', '#cfc9b4', 'skull', { hold: 'sword', art: { trunk: ribs } }),
  goblin: b('#7fae4a', '#7fae4a', '#a34a2c', '#e0a040', '#5a3a2c', 'ears', { hold: 'club', short: 5, face: { eyes: hex('#ffe066'), lids: 'glow', brow: 'fierce', mouth: 'fangs' } }),
  brute: b('#b0643f', '#3a2320', '#6b4030', '#d9a05a', '#4a2f28', 'bald', { hold: 'club', wide: 2 }),
  elf: b('#e9c49a', '#d8b45a', '#3f7d45', '#c9d98a', '#5a4a30', 'ears', { hold: 'bow', cape: hex('#2f5f38') }),
  golem: b('#b3a78f', '#7c725f', '#9a8f79', '#e0a23a', '#6f6757', 'bald', { wide: 2, face: { eyes: hex('#ffb84a'), lids: 'glow', brow: 'level', mouth: 'calm', jaw: 'square' }, art: { mantle: cracks } }),
  construct: b('#c99a55', '#c99a55', '#b9793f', '#8ff0e0', '#74553a', 'helm', { wide: 2, face: { eyes: hex('#8ff0e0'), lids: 'glow' } }),
  scarecrow: b('#dcbc7c', '#7a5530', '#8a6a44', '#d9a83a', '#6a5230', 'hat', { hold: 'staff' }),
  drifter: b('#c98f63', '#5f5670', '#75698a', '#d8c8a8', '#4f4658', 'hood', { hold: 'staff', cape: hex('#8f82a0') }),
  courier: b('#e3b58c', '#d9a83a', '#e2b33c', '#fff3b0', '#8a5f2e', 'hood', { cape: hex('#f0c84a') }),
}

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
  const own = variant % 100000, r = rng(own * 97 + region * 13 + 5), t = tradeOf(variant)
  for (let i = 0; i < 4; i++) r()
  const cloth = () => hex(pick(r, r() < 0.4 ? LOCAL[region] : CLOTH)), old = t.build === 'old'
  const made: Build = {
    skin: hex(pick(r, SKINS)), hair: hex(pick(r, old ? GREY : HAIR)), body: cloth(), trim: cloth(), legs: hex(pick(r, LEGS)), head: 'folk',
    locks: pick(r, (old ? ['none', 'long', 'bun', 'short'] : ['short', 'short', 'long', 'bun', 'curly', 'tail', 'none']) as Locks[]),
    beard: t.build !== 'child' && r() < (old ? 0.5 : 0.28) && sexOf(variant) !== 'f', hat: pick(r, t.hats) ?? undefined, hatColor: cloth(),
    apron: t.apron ? hex(t.apron) : undefined, pack: t.pack, robe: t.robe || (t.build !== 'child' && r() < 0.22),
    cape: t.cape ? cloth() : undefined, hold: t.hold, wide: t.build === 'wide' ? 1 : 0, cut: pick(r, ['plain', 'vest', 'stripes', 'sash'] as const),
  }
  // What came later throws dice of its own, so that everybody keeps the clothes they have always had.
  const q = rng(own * 31 + region * 7 + 11), chance = q(), long = made.locks === 'long' || made.locks === 'bun' || made.locks === 'tail'
  made.child = t.build === 'child'
  made.old = old
  made.sex = made.beard ? 'm' : sexOf(variant) ?? (chance < (long ? 0.8 : 0.3) ? 'f' : 'm')
  if (made.sex === 'f') {
    if (made.locks === 'none') made.locks = 'bun'
    else if (made.locks === 'short') made.locks = q() < 0.5 ? 'waves' : 'plait'
    if (!made.robe && !made.child && q() < 0.55) made.skirt = true
    if (!made.child && q() < 0.4) made.lips = hex(pick(q, LIPS))
  } else if (made.locks === 'short' && q() < 0.4) made.locks = 'swept'
  made.boots = hex(pick(q, BOOTS))
  folk.set(key, made)
  return made
}
const LIPS = ['#b0504a', '#a8445c', '#c46a5a'], BOOTS = ['#4a342a', '#6a4630', '#3a3038', '#5a4a3c', '#7a5236']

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

const buildOf = (look: Look, region: number, variant: number): Build => (look === 'hero' ? heroOf(region, variant) : look === 'villager' ? villager(region, variant) : BUILDS[look] ?? later(look))

/** Paints one frame. The walk has four steps: stand, right, stand, left. struck leaves out the arm that strikes, which is drawn by itself (paintArm). far puts what is held in the hand away from the viewer, for a picture that is to be mirrored. reach holds the free hand out; variant tells the townsfolk apart, and the player's looks. */
export function paintCharacter(look: Look, region: number, view: View, step: number, far = false, reach = false, variant = 0, struck = false): Pixels {
  if (look === 'wolf') return paintWolf(view, step)
  return figure(kit(buildOf(look, region, variant), view, step, far, reach, variant), struck, far)
}
/** The same with a note for each pixel of what it belongs to (PART in people/pen.ts), now and ever, for the tests. */
export function watched(look: Look, region: number, view: View, step: number, far = false, reach = false, variant = 0, struck = false): Pen {
  return figure(kit(buildOf(look, region, variant), view, step, far, reach, variant, true), struck, far)
}

export const ARM = 96
/** How far from the shoulder the hand is in a blow, and how far what is in it may reach. */
const GRIP = 12, REACH = 36
/** The hero's striking arm with what is in its hand, pointing one way of so many round from the right and down, about a shoulder in the middle of the picture. */
export function paintArm(region: number, at: number, of: number, variant = 0): Pixels {
  const c = heroOf(region, variant), a = (at / of) * Math.PI * 2, ux = Math.cos(a), uy = Math.sin(a), m = ARM / 2, p = new Pen(ARM, ARM)
  const k = kit(c, 'side', 0, false, false), held = heldOf(c.hold), to = (n: number): Pt => [m + ux * n, m + uy * n]
  if (held) {
    // A long pole is held so far up that no more than its business end goes round.
    const slide = Math.min(0, REACH - GRIP - held.long), line = lineOf(to(GRIP + slide), [ux, uy])
    p.part = PART.held
    held.paint(p, line, { c, tail: Math.max(3, -slide + 4), flip: 1, step: 0 })
    p.part = PART.rest
  }
  const own = c.art?.arm ?? plain.arm
  own({ ...k, p, s: { ...k.s, side: false, half: false } }, { who: 'r', near: true, o: 0, shoulder: to(0), elbow: to(GRIP * 0.5), hand: to(GRIP), over: true, out: false, aim: [ux, uy] })
  return p.outline()
}
/** Where that shoulder is in a picture of the hero, from its top left. */
export const shoulder = (view: View, far: boolean): [number, number] => {
  const back = view === 'back' || view === 'away', out = view === 'side' ? 0 : view === 'front' || view === 'back' ? 8 : 6.5
  return [SPRITE_W / 2 + (back !== far ? out : -out), FOOT - 23]
}

/** A wolf, which is still painted by the larger pixels of a creature. */
function paintWolf(view: View, step: number): Pixels {
  const p = new Pixels(20, 27), big = new Pixels(SPRITE_W, SPRITE_H)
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
  p.outline()
  for (let y = 0; y < 54; y++) for (let x = 0; x < 40; x++) if (p.solid(x >> 1, y >> 1)) { const k = ((y >> 1) * 20 + (x >> 1)) * 4; big.set(x + 8, y + 10, [p.data[k], p.data[k + 1], p.data[k + 2]]) }
  return big
}
