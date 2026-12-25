// The one beat that everything keeps to. Each track plays by it, whatever its own tempo: where two are heard at once, or a
// day tune gives way to its night one, the clock glides from the one tempo to the other, and nothing falls out of step.

export class Clock {
  /** Beats a minute. */
  tempo = 100
  private at = 0
  private since = 0

  /** Which beat it is at a moment, in seconds. */
  beatAt(t: number): number { return this.at + ((t - this.since) * this.tempo) / 60 }
  /** When a beat falls. */
  when(beat: number): number { return this.since + ((beat - this.at) * 60) / this.tempo }

  /** Begins afresh: a beat falls at that moment, at that tempo, and says which one it is. */
  strike(t: number, tempo: number): number {
    this.at = Math.ceil(this.beatAt(t))
    this.since = t
    this.tempo = tempo
    return this.at
  }

  /** Keeps another tempo from some moment on, without skipping or repeating anything. */
  turn(t: number, tempo: number) {
    this.at = this.beatAt(t)
    this.since = t
    this.tempo = tempo
  }
}

/** Where a moment within a beat falls once swung, both in beats: the second half of a beat comes late by so much. */
export function swing(beat: number, late: number): number {
  const whole = Math.floor(beat), part = beat - whole
  return whole + (part < 0.5 ? part * 2 * late : late + (part - 0.5) * 2 * (1 - late))
}

/** The other way about: how many half beats have gone by, each as long as the swing makes it. A whole number is on the beat, or on the and of it. */
export function halves(swung: number, late: number): number {
  const whole = Math.floor(swung), part = swung - whole
  return whole * 2 + (part < late ? part / late : 1 + (part - late) / (1 - late))
}
