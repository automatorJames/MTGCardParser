// Steering as with the floating joystick of touch-screen games. The cursor is the knob, and it pushes away from a hub that it
// drags along on a short leash. Which way it is pushed is the way to go, so that the same movement of the mouse does as much
// wherever on the screen it is made, and turning right round is a matter of coming back across the hub.

/** How far the knob goes from the hub before it drags it along, in pixels. Shorter turns quicker, longer is steadier. */
export const REACH = 32
/** So close to the hub it says nothing new, and what it said last holds. */
export const REST = 8

export class Stick {
  /** Where the knob is from the hub. */
  x = 0
  y = 0
  /** The way it was last pushed, clockwise from the right as it looks on the screen; null if it hasn't been. */
  bearing: number | null = null

  /** Takes hold of it, pushed some way already or, given none, at rest. */
  start(bearing: number | null, push = REACH) {
    this.bearing = bearing
    this.x = bearing === null ? 0 : Math.cos(bearing) * push
    this.y = bearing === null ? 0 : Math.sin(bearing) * push
  }

  /** The mouse has moved so far. */
  move(dx: number, dy: number) {
    this.x += dx
    this.y += dy
    const far = Math.hypot(this.x, this.y)
    if (far > REACH) { this.x *= REACH / far; this.y *= REACH / far }
    if (far > REST) this.bearing = Math.atan2(this.y, this.x)
  }
}
