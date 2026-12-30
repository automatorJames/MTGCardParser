// How fast a duel goes while a bot sits in for the player: the notches of the slider, from the slowest to the fastest. A notch is how
// long, in milliseconds, each move stays on the screen; at the last there is no waiting at all but for the bots' own thinking.

export const AUTO_PAUSES = [3000, 2000, 1400, 1000, 700, 450, 300, 180, 80, 0] as const

/** As fast as a bot's moves are shown at other times. */
export const USUAL_SPEED = AUTO_PAUSES.indexOf(700)

/** The notch that was chosen last, whatever has become of it in the browser's keeping. */
export const notch = (kept: unknown): number => (typeof kept === 'number' && Number.isInteger(kept) && kept >= 0 && kept < AUTO_PAUSES.length ? kept : USUAL_SPEED)

export const speedText = (at: number): string => (AUTO_PAUSES[at] === 0 ? 'As fast as the bots can play' : `${(AUTO_PAUSES[at] / 1000).toFixed(AUTO_PAUSES[at] % 100 ? 2 : 1)} s for each move`)
