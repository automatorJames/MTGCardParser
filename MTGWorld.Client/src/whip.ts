/**
 * The hand's part in striking behind: from a blow, the cursor has to be thrown right across the player to the far side
 * and back again, as one cracks a whip. Lengths are in heights of the player as seen on the screen, times in seconds.
 */
export const WHIP = {
  /** How soon the cursor must be on the far side, and how soon back in front. */
  out: 0.22,
  all: 0.42,
  /** How far beyond the player it must go, and how nearly straight behind, as a slope: about 30 degrees to either side. */
  far: 1,
  true: 0.58,
  /** How far in front it must come back, within 45 degrees of the way the player runs. */
  home: 0.8,
}

export type WhipState = 'out' | 'back' | 'done' | 'failed'

export class Whip {
  state: WhipState = 'out'
  private readonly start: number
  constructor(start: number) { this.start = start }

  /** Takes in where the cursor is: how far ahead of the player, along the way they run, and how far to the side. */
  sample(ahead: number, aside: number, now: number): WhipState {
    const t = now - this.start
    if (this.state === 'out') {
      if (t > WHIP.out) this.state = 'failed'
      else if (ahead <= -WHIP.far && Math.abs(aside) <= -ahead * WHIP.true) this.state = 'back'
    } else if (this.state === 'back') {
      if (t > WHIP.all) this.state = 'failed'
      else if (ahead >= WHIP.home && Math.abs(aside) <= ahead) this.state = 'done'
    }
    return this.state
  }
}
