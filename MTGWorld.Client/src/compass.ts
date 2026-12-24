// Steering by how the mouse is moved, and not by where the cursor is. Which way the player goes is a bearing: moving the mouse
// turns it towards the way the mouse went, always by as much for as much, and with the mouse at rest it stays as it is.

/** How far the mouse has to move to bring it round by a quarter turn, in pixels. */
export const QUARTER = 45
/** And to set off some way from a standstill, when there is nothing to be turned from. */
const FLICK = 4

/** An angle turned towards another by no more than so much, the short way round. */
function towards(from: number, to: number, most: number): number {
  const off = ((((to - from) % (Math.PI * 2)) + Math.PI * 3) % (Math.PI * 2)) - Math.PI
  return from + Math.max(-most, Math.min(most, off))
}

export class Compass {
  /** Clockwise from the right, as it looks on the screen. */
  bearing = 0
  private fresh = true
  private x = 0
  private y = 0

  /** Takes a bearing to begin with. The first flick from there sets it outright. */
  start(bearing: number) { this.bearing = bearing; this.fresh = true; this.x = this.y = 0 }

  /** From now on the bearing is only turned, and no longer set. */
  settle() { this.fresh = false }

  /** The mouse has moved so far. Whether that was enough to mean anything. */
  move(dx: number, dy: number): boolean {
    if (!dx && !dy) return false
    if (this.fresh) {
      this.x += dx
      this.y += dy
      if (Math.hypot(this.x, this.y) < FLICK) return false
      this.bearing = Math.atan2(this.y, this.x)
      this.fresh = false
      return true
    }
    this.bearing = towards(this.bearing, Math.atan2(dy, dx), (Math.hypot(dx, dy) / QUARTER) * (Math.PI / 2))
    return true
  }
}
