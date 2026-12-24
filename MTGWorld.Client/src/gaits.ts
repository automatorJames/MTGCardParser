import type { TrackName } from './sound/score.ts'

// How the player walks to each tune: which strokes of the bar a foot falls on, and in what manner.

/** plain is an ordinary walk, and wade is for water, whatever the tune. How each looks is in Feet, and how it sounds in TREADS. */
export type Gait = 'plain' | 'stroll' | 'march' | 'sway' | 'shamble' | 'skip' | 'prance' | 'wade'

/**
 * A bar to a line, a sixteenth to a letter: X a firm step, x a step, . a light one that is left out by night, + a hop on
 * the foot that came down last, - nothing. There are one, two, four or eight bars, so that they come round with the tune.
 */
export interface Walk { gait: Gait; bars: string[] }

export const WALKS: Partial<Record<TrackName, Walk>> = {
  wander: { gait: 'stroll', bars: ['X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-x-', 'X-x-X-x-X-xxX-x-'] },
  // What a snare drum would play.
  parade: {
    gait: 'march',
    bars: ['X-x-x-x-X-xxx-x-', 'X.x-x-X.x-x-X.x-', 'X-x-x-x-X-xxx-x-', 'X-x-X-x-X.x.X-x-', 'X-x-x-x-X-xxx-x-', 'X.x-x-X.x-x-X.x-', 'X-x.X-x.X-x.X-x.', 'X.x.x-x-X---X---'],
  },
  tide: { gait: 'sway', bars: ['X---x---x-x-', 'X---x---x---', 'X---x-x-x---', 'X-----x-x-x-'] },
  // The firm foot, and the one that is dragged after it.
  tiptoe: { gait: 'shamble', bars: ['X-x-X-x-X-x-X-x-', 'X-x-X-x-X-x-X-xx', 'X-x-X-x-X---X-x-', 'X-x-X-.xX-x-X-x-'] },
  jig: { gait: 'skip', bars: ['X--+X--+X--+X--+', 'X--+X--+X-x-X-x-', 'X--+X--+X--+X--+', 'X-x-X--+X-x-X---'] },
  glade: { gait: 'prance', bars: ['X---x-x-X---x-x-', 'X-x-X-x-X---x-x-', 'X---x-x-X---x-x-', 'X-x-X-x-X-xxX---'] },
  // No-man's land has no way of walking of its own.
}
