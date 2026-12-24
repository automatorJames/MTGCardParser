// Leading the player by the cursor. They go towards it; but what the hand does is felt sooner than the cursor gets anywhere,
// so while it moves they already turn the way it is going. The further off the cursor is, the less a movement would turn them,
// and the further ahead it is taken to be, so that the first answer to a movement is the same at any distance.

/** For how long ahead the cursor's movement is reckoned with, in seconds for each pixel it is away from the player, and at most. */
const AHEAD = 1 / 6500, MOST = 0.06
/** How soon it is taken up that the cursor goes faster, and that it goes slower, a second: the latter at once, or the player would swing past it. */
const FASTER = 40, SLOWER = 140

export class Lead {
  private x = 0
  private y = 0
  private vx = 0
  private vy = 0
  private fresh = true

  /** Nothing is being led. */
  rest() { this.fresh = true }

  /** Where to take the cursor to be, given where it is, and where on the screen the player is. */
  step(at: { x: number; y: number }, from: { x: number; y: number }, dt: number): { x: number; y: number } {
    if (this.fresh) { this.vx = this.vy = 0; this.fresh = false }
    else if (dt > 0) {
      const vx = (at.x - this.x) / dt, vy = (at.y - this.y) / dt, t = 1 - Math.exp(-(Math.hypot(vx, vy) < Math.hypot(this.vx, this.vy) ? SLOWER : FASTER) * dt)
      this.vx += (vx - this.vx) * t
      this.vy += (vy - this.vy) * t
    }
    this.x = at.x
    this.y = at.y
    // Only what goes across turns the player. What goes to or from them would do no more than throw the cursor over their head.
    const dx = at.x - from.x, dy = at.y - from.y, far = Math.hypot(dx, dy)
    if (far < 1) return at
    const across = ((dx * this.vy - dy * this.vx) / far) * Math.min(MOST, far * AHEAD), by = Math.max(-0.7, Math.min(0.7, across / far)) * far
    return { x: at.x - (dy / far) * by, y: at.y + (dx / far) * by }
  }
}
