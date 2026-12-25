import { pick } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { NOTHING } from '../factions/words.ts'
import type { System } from './system.ts'

/** Something there is to tell, on which day, and in the color of which land, if of any. */
export interface Piece { day: number; text: string; color: number | null }

export interface Tidings extends System {
  /** The news of late, the newest last. */
  all: Piece[]
  /** What is being told just now, and for how many seconds more. */
  telling: { dawn: number | null; pieces: Piece[]; left: number } | null
}
export const tidingsOf = (sim: Sim): Tidings => sim.system<Tidings>('tidings')
/** Tells the player some news, at once or, at dawn, with whatever else there is; and people in the towns will know of it. */
export function tell(sim: Sim, text: string, color: number | null = null) {
  const t = tidingsOf(sim), piece = { day: sim.day, text, color }, longer = 2.5 + text.length * 0.05
  t.all = [...t.all, piece].slice(-KEPT)
  if (t.telling) { t.telling.pieces.push(piece); t.telling.left += longer } else t.telling = { dawn: null, pieces: [piece], left: 2 + longer }
}
const KEPT = 40

/** The news, of which there is some every dawn. It comes last of the systems, when all the others have had their say. */
export function tidings(): Tidings {
  const me: Tidings = {
    name: 'tidings', all: [], telling: null,
    step(_, dt) { if (me.telling && (me.telling.left -= dt) <= 0) me.telling = null },
    dawn(sim, day) {
      if (!me.telling?.pieces.some(p => p.day === day)) me.telling = { dawn: day, pieces: [{ day, text: pick(sim.random, NOTHING), color: null }], left: 6 }
      else { me.telling.dawn = day; me.telling.pieces = me.telling.pieces.filter(p => p.day === day) }
    },
    save: () => me.all,
    load(_, saved) { me.all = saved as Piece[] },
  }
  return me
}
