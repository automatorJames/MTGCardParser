// How finely the edges of things are smoothed: with four samples to a pixel, as long as the card keeps up with that.
//
// At the size of a 4K screen the scene with four samples takes a quarter of a gigabyte. Where another program has filled the
// card's memory, that is put into the computer's own, and a picture then takes ten or twenty times as long. With two it
// mostly still fits, and on so fine a screen it hardly looks any different.

/** A picture is late that takes longer than this; one alone counts for no more than so much, as when something is loaded; and after so much of it something is done. In milliseconds. */
const LATE = 42, ONE = 150, ENOUGH = 1500

export class Smoothing {
  /** Samples to a pixel; none if the player has chosen to do without. */
  samples = 4
  private late = 0

  /** Whether the player wants it. Switched off and on, it is tried in full again. */
  want(on: boolean) { if (on !== this.samples > 0) { this.samples = on ? 4 : 0; this.late = 0 } }

  /** Hears how long a picture took to come, and says whether there are now to be fewer samples. It goes no lower than two: whatever is still slow then is slow for another reason. */
  took(ms: number): boolean {
    if (this.samples !== 4) return false
    this.late = ms > LATE ? this.late + Math.min(ONE, ms) : Math.max(0, this.late - ms * 2)
    if (this.late < ENOUGH) return false
    this.samples = 2
    return true
  }
}
