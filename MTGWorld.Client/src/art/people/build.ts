import type { Hat } from '../../world/people.ts'
import { hex, type RGB } from '../pixels.ts'
import type { Hold } from './held.ts'
import type { Parts } from './parts.ts'

// How somebody is described: what they wear, what their face is like, what they hold. The painter (parts.ts) makes a
// picture of it from any side and in any pose (stance.ts). Whoever needs more than there are words for here brings parts
// of their own, as the heroes do (heroes/).

/** quarter and away are the views between: turned half towards the viewer, and half from them. All but front and back face right. */
export type View = 'front' | 'quarter' | 'side' | 'away' | 'back'
/** Of those that don't say it themselves: crop is tight curls cut close, locs hang to the shoulders, and rim is what is left round a bald crown. */
export type Locks = 'none' | 'short' | 'long' | 'bun' | 'curly' | 'tail' | 'pigtails' | 'mane' | 'plait' | 'swept' | 'waves' | 'fringe' | 'crop' | 'afro' | 'locs' | 'rim'

/** The features of a face. What isn't said follows from who it is: a man, a woman, a child, somebody old. */
export interface Face {
  eyes: RGB
  /** open is wide and friendly, narrow has lids drawn down, lash is a woman's, sultry is that with lids half shut and painted, and glow has no lids, and no white, but light. */
  lids: 'open' | 'narrow' | 'lash' | 'sultry' | 'glow'
  brow: 'soft' | 'level' | 'fierce' | 'arch' | 'bushy' | 'none'
  mouth: 'smile' | 'calm' | 'scowl' | 'smirk' | 'lips' | 'fangs'
  jaw: 'round' | 'fine' | 'square' | 'gaunt'
  /** The lids of a painted eye. */
  shade: RGB
  /** The color of the brows, if it isn't the hair's. */
  brows: RGB
  blush: boolean
  /** Hollow cheeks and lines beside the mouth. */
  lined: boolean
}

export interface Build {
  skin: RGB
  hair: RGB
  body: RGB
  trim: RGB
  legs: RGB
  cape?: RGB
  boots?: RGB
  gloves?: RGB
  head: 'hair' | 'helm' | 'hood' | 'hat' | 'bald' | 'skull' | 'ears' | 'fin' | 'folk'
  /** In the hand that strikes, and in the other (held.ts). */
  hold?: Hold
  also?: Hold
  /** Anything but nothing is a short one, a goblin's size. */
  short?: number
  /** Broader, by so many. */
  wide?: number
  robe?: boolean
  /** A woman's shape and face, or a man's, which is also what it is if nothing is said; and one of somebody not yet grown. */
  sex?: 'f' | 'm'
  child?: boolean
  old?: boolean
  face?: Partial<Face>
  /** What tells one of the townsfolk from another. */
  locks?: Locks
  beard?: boolean
  /** How far a beard hangs below the chin: 3 if it isn't said. */
  whiskers?: number
  hat?: Hat
  hatColor?: RGB
  apron?: RGB
  pack?: boolean
  cut?: 'plain' | 'vest' | 'stripes' | 'sash'
  /** A tunic that goes on into a short skirt, a band round the hair, and the color of the lips. */
  skirt?: boolean
  band?: RGB
  lips?: RGB
  /** Parts painted otherwise than for everybody; plain in parts.ts has the usual ones, to call on. */
  art?: Partial<Parts>
}

/** Dresses someone: their skin, their hair, their clothes, what trims those, their legs, what is on their head, and whatever else. */
export function dress(skin: string, hair: string, body: string, trim: string, legs: string, head: Build['head'], more: Partial<Build> = {}): Build {
  return { skin: hex(skin), hair: hex(hair), body: hex(body), trim: hex(trim), legs: hex(legs), head, ...more }
}
