import { BOUND, DRAG, KNEE } from './art/legs.ts'
import type { Gait, Walk } from './gaits.ts'
import { WALK } from './world/sim.ts'

// The player's footsteps: when each foot comes down, which is when it is heard and seen to, and how the body goes with it.
// Left to themselves they go by the ground covered. Given music they fall on its beat, in the pattern that goes with the
// tune (gaits.ts), and it is the length of the stride that gives: how fast the player moves is no business of theirs.

/** How much ground a step covers when there is no beat; and in water the first of a pair, and the second. */
const STRIDE = 0.8, STROKES = [0.6, 1.8] as const
/** How many steps a second suit a full walk to a beat; the beat is halved or doubled to come near it. */
const LIVELY = 3.5
/** How soon a step is spoken for, so that it can be heard at the very moment and not a frame late. */
const AHEAD = 0.035
/** No two steps come closer than this, in seconds; nor in water the second of a pair to the first, or the next pair to the last. */
const APART = 0.085, PAIR = 0.18, REST = 0.33

/** Where the music is. Everything is counted in half beats from the start of a section, each as long as the swing makes it, so that a whole number is on a beat or on the and of one. */
export interface Pulse {
  at: number
  /** In how many seconds one comes, or how long ago it was, if that is less than nothing. */
  until(half: number): number
  /** How many there are a second. */
  rate: number
  /** Beats in a bar. */
  meter: number
  dark: boolean
  walk: Walk | null
}
/** A step to be heard: in how many seconds, how firm it is (0 to 2), which foot, and in what manner of walking. */
export interface Footfall { wait: number; force: 0 | 1 | 2; left: boolean; gait: Gait }
/** The body as it is drawn: which picture of the legs, how far off the ground, how far it leans to the left and how far forward, and how far it is to one side. */
export interface Pose { legs: number; up: number; tilt: number; lean: number; aside: number }

interface Stroke { wait: number; force: 0 | 1 | 2; same: boolean; left?: boolean }

export class Feet {
  /** Whether a foot came down just now, and what is to be heard of the next one. */
  fell = false
  heard: Footfall | null = null
  gait: Gait = 'plain'
  readonly pose: Pose = { legs: 0, up: 0, tilt: 0, lean: 0, aside: 0 }
  private clock = 0
  private walking = false
  private flew = false
  /** Of the step last spoken for: when it falls, and with which foot; and whether it has yet to. */
  private told = 0
  private toldLeft = false
  private due: { at: number; left: boolean; firm: boolean; same: boolean } | null = null
  /** Of the step last taken. */
  private was = 0
  private left = false
  private firm = true
  private per = 1
  private brisk = false
  private gone = 0

  step(dt: number, speed: number, grounded: boolean, wet: boolean, pulse: Pulse | null) {
    this.clock += dt
    this.fell = false
    this.heard = null
    if (!grounded || speed < 0.25) {
      this.walking = false
      this.flew = !grounded
      this.due = null
      this.settle(dt)
      return
    }
    // Only at something like a full walk is there any call for more than putting one foot before the other.
    this.brisk = speed > WALK * (this.brisk ? 0.55 : 0.65)
    const gait: Gait = wet ? 'wade' : pulse?.walk && this.brisk ? pulse.walk.gait : 'plain'
    // In water it is always the left foot that begins.
    if ((gait === 'wade') !== (this.gait === 'wade')) { this.toldLeft = false; this.due = null }
    this.gait = gait
    if (!this.walking) {
      // The first foot goes down at once, whatever the beat is doing. One come down from a jump has been heard already.
      this.walking = true
      const left = gait === 'wade' || gait === 'shamble' || !this.toldLeft
      this.toldLeft = left
      this.told = this.clock + 0.06
      this.gone = 0
      if (!this.flew) this.heard = { wait: 0, force: 2, left, gait }
      this.flew = false
      this.land(this.clock, left, true)
    }
    this.gone += speed * dt
    if (this.due && this.clock >= this.due.at) { this.land(this.due.at, this.due.left, this.due.firm); this.due = null }
    let next = this.due
    if (!next) {
      const s = pulse ? this.toMusic(pulse) : this.byGround(speed), left = s.left ?? (s.same ? this.toldLeft : gait === 'shamble' ? s.force === 2 : !this.toldLeft)
      next = { at: this.clock + s.wait, left, firm: s.force === 2, same: s.same }
      if (s.wait < AHEAD) {
        this.due = next
        this.told = next.at
        this.toldLeft = left
        this.gone = -s.wait * speed
        // In water they always sound the same.
        this.heard ??= { wait: Math.max(0, s.wait), force: gait === 'wade' ? 1 : s.force, left, gait }
      }
    }
    this.carry(dt, next, pulse)
  }

  private land(at: number, left: boolean, firm: boolean) {
    this.fell = true
    this.was = at
    this.left = left
    this.firm = firm
  }

  /** The next step by the ground covered. */
  private byGround(speed: number): Stroke {
    const far = this.gait === 'wade' ? STROKES[this.toldLeft ? 0 : 1] : STRIDE
    return { wait: Math.max(0, far - this.gone) / speed, force: this.toldLeft ? 1 : 2, same: false }
  }

  /** The next step there is in the music, that isn't too close upon the last. */
  private toMusic(p: Pulse): Stroke {
    const soonest = Math.max(-0.05, this.told + APART - this.clock)
    if (this.gait === 'wade') {
      // A pair and a rest: two beats in all, or one where they are slow.
      const long = p.rate > 80 / 30 ? 4 : 2, left = !this.toldLeft
      // The second comes a quarter of the way through.
      const by = left ? long : long / 4, after = Math.max(-0.05, this.told + (left ? REST : PAIR) - this.clock)
      for (let q = Math.floor(p.at / by) * by; ; q += by) if (p.until(q) > after) return { wait: p.until(q), force: 1, same: false, left }
    }
    if (this.gait !== 'plain' && p.walk) {
      const { bars } = p.walk, bar = p.meter * 4
      for (let i = Math.floor(p.at * 2) - 1, end = i + bar * 3; i < end; i++) {
        const at = ((i % (bar * bars.length)) + bar * bars.length) % (bar * bars.length), c = bars[Math.floor(at / bar)][at % bar]
        if (c === '-' || (c === '.' && p.dark)) continue
        const wait = p.until(i / 2)
        if (wait > soonest) return { wait, force: c === 'X' ? 2 : c === 'x' ? 1 : 0, same: c === '+' }
      }
    }
    this.pace(p.rate)
    for (let k = Math.floor(p.at * this.per) - 1; ; k++) { const wait = p.until(k / this.per); if (wait > soonest) return { wait, force: (k / this.per) % 2 === 0 ? 2 : 1, same: false } }
  }

  /** Takes a plain step to every beat, every half or every quarter, whichever suits the speed, and is slow to change its mind. */
  private pace(rate: number) {
    const off = (per: number) => Math.abs(Math.log2((rate * per) / (LIVELY * (this.brisk ? 1 : 0.5))))
    for (const per of [0.5, 1, 2]) if (off(per) < off(this.per) - 0.15) this.per = per
  }

  /** Carries the body from the last step to the next, each gait in its own way. */
  private carry(dt: number, next: { at: number; left: boolean; same: boolean }, pulse: Pulse | null) {
    const long = Math.max(0.05, next.at - this.was), u = Math.max(0, Math.min(1, (this.clock - this.was) / long)), arc = Math.sin(u * Math.PI), side = this.left ? 1 : -1, lead = next.left ? 0 : 1
    const stride = this.left ? 1 : 3
    let legs = u < 0.55 ? stride : 0, up = 0, tilt = 0, lean = 0, aside = 0
    switch (this.gait) {
      case 'stroll': up = 0.045 * arc; tilt = 0.035 * side; break
      // Knees up, back straight.
      case 'march': legs = u < 0.3 ? stride : KNEE[lead]; up = 0.035 * arc; tilt = 0.015 * side; break
      // Up and down and from side to side, as on a deck: one roll to two bars.
      case 'sway': {
        const roll = pulse ? Math.sin((pulse.at / (pulse.meter * 4)) * Math.PI * 2) : side
        legs = u < 0.7 ? stride : 0; up = 0.1 * arc * Math.min(1, long / 0.4); tilt = 0.13 * roll; aside = -0.1 * roll
        break
      }
      // Down on the good leg, and the other hauled after it.
      case 'shamble': legs = this.firm ? (u < 0.35 ? stride : DRAG) : stride; up = this.firm ? 0 : 0.07 * arc; tilt = this.firm ? 0.05 : -0.05; lean = this.firm ? 0.2 : -0.02; break
      case 'skip': legs = u < 0.15 ? stride : next.same ? KNEE[this.left ? 1 : 0] : long > 0.18 ? BOUND[lead] : stride; up = Math.min(0.26, long * 0.8) * arc; tilt = 0.09 * side; break
      case 'prance': legs = u < 0.12 ? 0 : long > 0.4 ? KNEE[lead] : BOUND[lead]; up = Math.min(0.2, long * 0.6) * arc; tilt = 0.06 * side; break
      case 'wade': up = this.left ? 0 : 0.05 * arc; tilt = 0.08 * side; break
    }
    const p = this.pose, ease = 1 - Math.exp(-16 * dt)
    p.legs = legs
    p.up = up
    p.tilt += (tilt - p.tilt) * ease
    p.lean += (lean - p.lean) * ease
    p.aside += (aside - p.aside) * ease
  }

  /** Standing still, or in the air, it straightens up. */
  private settle(dt: number) {
    const p = this.pose, left = Math.exp(-18 * dt)
    p.legs = 0
    p.up *= left; p.tilt *= left; p.lean *= left; p.aside *= left
  }
}

/** How long a jump should last so as to come down with the music: as near as may be to how long it would last, on a beat for choice, or half of one, or else a quarter. */
export function fit(natural: number, shortest: number, longest: number, p: Pulse): number {
  let best = natural, least = Infinity
  for (let i = Math.floor(p.at * 2); ; i++) {
    const t = p.until(i / 2)
    if (t > natural * longest) return best
    const cost = Math.abs(t / natural - 1) + (i % 4 === 0 ? 0 : i % 2 === 0 ? 0.04 : 0.22)
    if (t >= natural * shortest && cost < least) { least = cost; best = t }
  }
}

/** How long to hold back a sound that comes a hair before the music, so that the two come together: the time to the next half beat, or nothing if that is too far off. */
export function nudge(p: Pulse | null, most: number): number {
  const wait = p ? p.until(Math.floor(p.at) + 1) : Infinity
  return wait < most ? Math.max(0, wait) : 0
}
