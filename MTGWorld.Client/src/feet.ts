import { CLICK, SPLIT, TUCK } from './art/characters.ts'
import { BOUND, DRAG, GLIDE, KICK, KNEE, SLUMP, STAR, TIPTOE, TWIRL } from './art/legs.ts'
import type { Gait, Walk } from './gaits.ts'
import { WALK } from './world/sim.ts'

// The player's footsteps: when each foot comes down, which is when it is heard and seen to, and how the body goes with it.
// Left to themselves they go by the ground covered. Given music they fall on its beat, in the pattern that goes with the
// tune (gaits.ts), and it is the length of the stride that gives: how fast the player moves is no business of theirs.

/** How much ground a step covers when there is no beat, and in water. */
const STRIDE = 0.8, STROKE = 1.1
/** How many steps a second suit a full walk to a beat; the beat is halved or doubled to come near it. */
const LIVELY = 3.5
/** How soon a step is spoken for, so that it can be heard at the very moment and not a frame late. */
const AHEAD = 0.035
/** No two steps come closer than this, in seconds, nor any two in water. */
const APART = 0.085, SLOW = 0.3

/** Where the music is. Everything is counted in half beats from the start of a section, each as long as the swing makes it, so that a whole number is on a beat or on the and of one. */
export interface Pulse {
  /** How long after it is played the music is heard and answered, in seconds: what the player does now was meant for so long ago. */
  late: number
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
/** The body as it is drawn: which picture of it, how far off the ground, how far it leans to the left and how far forward, how far it is to one side, and how many eighths of a turn it has spun. */
export interface Pose { legs: number; up: number; tilt: number; lean: number; aside: number; spin: number }

interface Stroke { wait: number; force: 0 | 1 | 2; same: boolean; left?: boolean }

export class Feet {
  /** Whether a foot came down just now, and what is to be heard of the next one. */
  fell = false
  heard: Footfall | null = null
  /** In how many seconds a flourish is at its height, when that is to be heard. */
  flourish: number | null = null
  gait: Gait = 'plain'
  readonly pose: Pose = { legs: 0, up: 0, tilt: 0, lean: 0, aside: 0, spin: 0 }
  private clock = 0
  private walking = false
  private flew = false
  /** Of the step last spoken for: when it falls, and with which foot; and whether it has yet to. */
  private told = 0
  private toldLeft = false
  private due: { at: number; left: boolean; firm: boolean; same: boolean } | null = null
  /** The flourish under way or about to be: when it is at its height. */
  private star: { at: number; heard: boolean } | null = null
  /** Which one was last thought about, by when it comes, and whether it is to be done; and whether the next is to be let pass. */
  private chance = { at: -9, on: false }
  private rest = false
  /** Since when the player has been walking in this manner without a stop. */
  private since = 0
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
    this.heard = this.flourish = null
    if (!grounded || speed < 0.25) {
      this.walking = false
      this.flew = !grounded
      this.due = this.star = null
      this.settle(dt)
      return
    }
    // Only at something like a full walk is there any call for more than putting one foot before the other.
    this.brisk = speed > WALK * (this.brisk ? 0.55 : 0.65)
    const gait: Gait = wet ? 'wade' : pulse?.walk && this.brisk ? pulse.walk.gait : 'plain'
    // In water it is always the left foot that begins.
    if ((gait === 'wade') !== (this.gait === 'wade')) { this.toldLeft = false; this.due = null }
    if (gait !== this.gait) { this.star = null; this.since = this.clock }
    this.gait = gait
    if (!this.walking) {
      // The first foot goes down at once, whatever the beat is doing. One come down from a jump has been heard already.
      this.walking = true
      this.since = this.clock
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
    if (this.star && !this.star.heard && this.star.at - this.clock < AHEAD) { this.star.heard = true; this.flourish = Math.max(0, this.star.at - this.clock) }
    this.carry(dt, next, pulse)
  }

  private land(at: number, left: boolean, firm: boolean) {
    this.fell = true
    this.was = at
    this.left = left
    this.firm = firm
    this.star = null
  }

  /** The next step by the ground covered. */
  private byGround(speed: number): Stroke {
    const far = this.gait === 'wade' ? STROKE : STRIDE
    return { wait: Math.max(0, far - this.gone) / speed, force: this.toldLeft ? 1 : 2, same: false }
  }

  /** The next step there is in the music, that isn't too close upon the last. */
  private toMusic(p: Pulse): Stroke {
    const soonest = Math.max(-0.05, this.told + APART - this.clock)
    if (this.gait === 'wade') {
      // One to a beat, which is even however the tune swings; or two where the beat is very slow, as no such tune does.
      const by = p.rate < 72 / 30 ? 1 : 2, after = Math.max(-0.05, this.told + SLOW - this.clock)
      for (let q = Math.floor(p.at / by) * by; ; q += by) if (p.until(q) > after) return { wait: p.until(q), force: 1, same: false }
    }
    if (this.gait !== 'plain' && p.walk) {
      const { bars } = p.walk, bar = p.meter * 4
      for (let i = Math.floor(p.at * 2) - 1, end = i + bar * 3; i < end; i++) {
        const at = ((i % (bar * bars.length)) + bar * bars.length) % (bar * bars.length), c = bars[Math.floor(at / bar)][at % bar]
        if (c === '-' || (c === '.' && p.dark)) continue
        const wait = p.until(i / 2)
        if (c === '*' && this.star) continue
        if (c === '*' && this.takes(this.clock + wait, (p.meter * 2) / p.rate)) { if (wait > 0 && this.clock + wait > this.was + 0.1) this.star = { at: this.clock + wait, heard: false }; continue }
        if (wait > soonest) return { wait, force: c === 'X' ? 2 : c === 'x' ? 1 : 0, same: c === '+' }
      }
    }
    this.pace(p.rate)
    for (let k = Math.floor(p.at * this.per) - 1; ; k++) { const wait = p.until(k / this.per); if (wait > soonest) return { wait, force: (k / this.per) % 2 === 0 ? 2 : 1, same: false } }
  }

  /** Whether to do the flourish that comes at some moment, which is thought about once. */
  private takes(at: number, bar: number): boolean {
    if (Math.abs(at - this.chance.at) < 0.2) return this.chance.on
    const ready = this.clock - this.since >= bar
    this.chance = { at, on: ready && !this.rest }
    if (ready) this.rest = !this.rest
    return this.chance.on
  }

  /** Takes a plain step to every beat, every half or every quarter, whichever suits the speed, and is slow to change its mind. */
  private pace(rate: number) {
    const off = (per: number) => Math.abs(Math.log2((rate * per) / (LIVELY * (this.brisk ? 1 : 0.5))))
    for (const per of [0.5, 1, 2]) if (off(per) < off(this.per) - 0.15) this.per = per
  }

  /** Carries the body from the last step to the next, each gait in its own way. */
  private carry(dt: number, next: { at: number; left: boolean; same: boolean }, pulse: Pulse | null) {
    const long = Math.max(0.05, next.at - this.was), u = Math.max(0, Math.min(1, (this.clock - this.was) / long)), arc = Math.sin(u * Math.PI), side = this.left ? 1 : -1, lead = next.left ? 0 : 1
    const stride = this.left ? 1 : 3, p = this.pose, ease = 1 - Math.exp(-16 * dt)
    let legs = u < 0.55 ? stride : 0, up = 0, tilt = 0, lean = 0, aside = 0, spin = 0
    // What is to be seen of a gait is in the arms and legs. The body itself is tipped only a very little.
    if (this.star) {
      // Half of it is before the height of it, and half after, however long either lasts.
      const { at } = this.star, now = this.clock, w = now < at ? (0.5 * (now - this.was)) / Math.max(0.05, at - this.was) : 0.5 + (0.5 * (now - at)) / Math.max(0.05, next.at - at), high = Math.sin(Math.max(0, Math.min(1, w)) * Math.PI)
      switch (this.gait) {
        // The heels meet on the beat itself.
        case 'prance': legs = w < 0.12 ? stride : w >= 0.5 && w < 0.82 ? CLICK : SPLIT; up = 0.44 * high; break
        case 'stroll': legs = w < 0.15 || w > 0.9 ? stride : TUCK; up = 0.32 * high; break
        case 'skip': legs = w < 0.12 ? stride : w < 0.28 || w > 0.8 ? SPLIT : STAR; up = 0.5 * high; break
        case 'march': legs = w < 0.2 || w > 0.88 ? KNEE[lead] : KICK; up = 0.03 * high; break
        case 'sway': legs = w < 0.1 || w > 0.93 ? 0 : TWIRL; up = 0.1 * high; spin = Math.round(8 * Math.max(0, Math.min(1, (w - 0.08) / 0.84))) % 8; break
        // Little quick steps, too light to be heard.
        case 'shamble': legs = TIPTOE[Math.floor(now * 11) % 2]; up = 0.03; break
        // Round by quarters, with a stop at each.
        case 'tick': legs = w < 0.1 || w > 0.93 ? 0 : TWIRL; spin = (Math.floor(Math.max(0, Math.min(0.999, (w - 0.08) / 0.84)) * 5) * 2) % 8; break
      }
    } else switch (this.gait) {
      case 'stroll': up = 0.045 * arc; tilt = 0.012 * side; break
      // Knees up, back straight.
      case 'march': legs = u < 0.3 ? stride : KNEE[lead]; up = 0.035 * arc; break
      // Up and down as on a deck, with an arm out to one side and then the other: one roll to two bars.
      case 'sway': {
        const roll = pulse ? Math.sin((pulse.at / (pulse.meter * 4)) * Math.PI * 2) : side
        legs = u < 0.75 ? GLIDE[this.left ? 0 : 1] : 0; up = 0.1 * arc * Math.min(1, long / 0.4); tilt = 0.035 * roll; aside = -0.06 * roll
        break
      }
      // Down on the good leg, and the other hauled after it.
      case 'shamble': legs = this.firm ? (u < 0.4 ? SLUMP : DRAG) : stride; up = this.firm ? 0 : 0.05 * arc; lean = this.firm ? 0.05 : 0; break
      case 'skip': legs = u < 0.15 ? stride : next.same ? KNEE[this.left ? 1 : 0] : long > 0.18 ? BOUND[lead] : stride; up = Math.min(0.26, long * 0.8) * arc; tilt = 0.025 * side; break
      case 'prance': legs = u < 0.12 ? 0 : long > 0.4 ? KNEE[lead] : BOUND[lead]; up = Math.min(0.2, long * 0.6) * arc; tilt = 0.015 * side; break
      // Nothing eases into anything: it is at one stop or at the next.
      case 'tick': legs = u < 0.5 ? stride : 0; up = u > 0.25 && u < 0.7 ? 0.05 : 0; tilt = u < 0.5 ? 0.03 * side : 0; break
      // The arms are held out of the water, one and then the other.
      case 'wade': legs = u < 0.7 ? GLIDE[this.left ? 0 : 1] : 0; up = 0.03 * arc; tilt = 0.015 * side; break
    }
    p.legs = legs
    p.up = up
    p.spin = spin
    p.tilt += (tilt - p.tilt) * ease
    p.lean += (lean - p.lean) * ease
    p.aside += (aside - p.aside) * ease
  }

  /** Standing still, or in the air, it straightens up. */
  private settle(dt: number) {
    const p = this.pose, left = Math.exp(-18 * dt)
    p.legs = p.spin = 0
    p.up *= left; p.tilt *= left; p.lean *= left; p.aside *= left
  }
}

/** How much shorter and longer than it would be a jump may be made: less short, if there is something to clear. */
export const STRETCH = { short: 0.56, clearing: 1, long: 1.38 }

/**
 * How long a jump should last so as to come down with the music: on a beat for choice, or half of one, or else a quarter.
 * What the player jumps to is the music as they hear it, which is a little behind what is being played, so the jump is
 * reckoned from when they meant it. Otherwise one made right on a beat would count as late, and miss the next.
 */
export function fit(natural: number, shortest: number, longest: number, p: Pulse): number {
  let best = natural, least = Infinity
  for (let i = Math.floor(p.at * 2); ; i++) {
    const t = p.until(i / 2)
    if (t > natural * longest) return best
    const cost = Math.abs((t + p.late) / natural - 1) + (i % 4 === 0 ? 0 : i % 2 === 0 ? 0.21 : 0.55)
    if (t >= natural * shortest && cost < least) { least = cost; best = t }
  }
}

/** How long a jump should last that takes the time of two: as long as if one had followed the other at once. */
export function fitTwo(natural: number, p: Pulse): number {
  const one = fit(natural, STRETCH.short, STRETCH.long, p)
  return one + fit(natural, STRETCH.short, STRETCH.long, { ...p, late: 0, until: half => p.until(half) - one })
}

/** How long to hold back a sound that comes a hair before the music, so that the two come together: the time to the next half beat, or nothing if that is too far off. */
export function nudge(p: Pulse | null, most: number): number {
  const wait = p ? p.until(Math.floor(p.at) + 1) : Infinity
  return wait < most ? Math.max(0, wait) : 0
}
