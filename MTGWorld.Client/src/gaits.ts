import type { TrackName } from './sound/score.ts'

// How the player walks to each tune: which strokes of the bar a foot falls on, and in what manner.

/** plain is an ordinary walk, and wade is for water, whatever the tune. How each looks is in Feet, and how it sounds in TREADS. */
export type Gait = 'plain' | 'stroll' | 'march' | 'sway' | 'shamble' | 'skip' | 'prance' | 'tick' | 'wade'

/**
 * A bar to a line, a sixteenth to a letter: X a firm step, x a step, . a light one that is left out by night, + a hop on
 * the foot that came down last, - nothing. A * is no step but the height of the gait's own flourish, which lasts from the
 * step before it to the step after: it belongs where the tune takes a breath. It is done every other time it comes round,
 * and only by someone who has kept walking for a bar; otherwise it is an ordinary step. There are one, two, four or eight bars, so
 * that they come round with the tune.
 */
export interface Walk { gait: Gait; bars: string[] }

export const WALKS: Partial<Record<TrackName, Walk>> = {
  // Heels up behind, in the rest at the end.
  wander: { gait: 'stroll', bars: ['X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-xxX-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-xxX-x-', 'X-x-X-x-X-x-*-x-'] },
  // What a snare drum would play; and twice a high kick, with a salute.
  parade: {
    gait: 'march',
    bars: ['X-x-x-x-X-xxx-x-', 'X.x-x-X.x-x-X.x-', 'X-x-x-x-X-xxx-x-', 'X-x-X.x.X-x-*-x-', 'X-x-x-x-X-xxx-x-', 'X.x-x-X.x-x-X.x-', 'X-x.X-x.X-x.X-x.', 'X.x.x-x-X-x-*-x-'],
  },
  // A twirl on the held note, which is over the bar.
  tide: { gait: 'sway', bars: ['X---x---x-x-', 'X---x---x---', 'X---x-x-x---', 'X-----x-x-x-', 'X---x---x-x-', 'X---x-x-x---', 'X---x---x---', '*---x-x-x---'] },
  // The firm foot, and the one that is dragged after it; and where the tune stops to listen, a scurry on tiptoe with a look behind.
  tiptoe: { gait: 'shamble', bars: ['X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-xx', 'X-x-X-x-X---X-x-', 'X-x-X-.xX-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-xx', 'X-x-X-x-X---X-x-', 'X---*-x-X-x-X-x-'] },
  // A leap with everything flung out.
  jig: { gait: 'skip', bars: ['X--+X--+X--+X--+', 'X--+X--+X-x-X-x-', 'X--+X--+X--+X--+', 'X-x-X--+X-x-X---', 'X--+X--+X--+X--+', 'X--+X--+X-x-X-x-', 'X--+X--+X--+X--+', 'X--+X--+X---*-x-'] },
  // Up, and the heels come together on the beat after the last note.
  glade: { gait: 'prance', bars: ['X---x-x-X---x-x-', 'X-x-X-x-X---x-x-', 'X---x-x-X---x-x-', 'X-x-X-x-X-xxX---', 'X---x-x-X---x-x-', 'X-x-X-x-X---x-x-', 'X---x-x-X---x-x-', 'X-x-X-x-X-x-*-x-'] },
  // As if wound up; and at the end, the key goes round.
  automata: { gait: 'tick', bars: ['X-x-x-x-X-x-x-x-', 'X-x-x-x-X-x-xxx-', 'X-x-x-x-X-x-x-x-', 'X-x-x-x-X-xxx-x-', 'X-x-x-x-X-x-x-x-', 'X-x-x-x-X-x-xxx-', 'X-x-x-x-X-x-x-x-', 'X-x-x-x-X-x-*-x-'] },
  // No-man's land has no way of walking of its own.
}
