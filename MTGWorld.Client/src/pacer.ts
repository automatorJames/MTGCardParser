/** Lets through no more than so many frames a second, evenly, whatever the screen's own rate. */
export class Pacer {
  /** Frames a second; 0 is no limit. */
  cap = 0
  private due = 0

  /** Whether to draw at this moment, in milliseconds. */
  ready(now: number): boolean {
    if (!this.cap) return true
    // A little early will do, as the screen's moments are never quite even.
    if (now < this.due - 1) return false
    // Counted from when the frame was due and not from when it came, or the rate would fall well short of the cap.
    const each = 1000 / this.cap
    this.due = Math.max(this.due, now - each) + each
    return true
  }
}
