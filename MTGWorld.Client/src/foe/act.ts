import type { Glimpse } from './mood.ts'
import { type Bearing, bearing, type News, news } from './mood.ts'
import { line, type Moment, type Temper, temperOf } from './words.ts'

// How whoever sits across carries on: what it does at each moment, out of what is seen on the table and a little chance. It knows
// nothing of pictures: a pose says which one is wanted, where, and what goes with it, all in the picture's own pixels.

export type Prop = 'sweat' | 'cloud' | 'bang' | 'stars' | 'dots' | 'sleep' | 'laugh' | 'heart' | 'puff' | 'steam' | 'smoke' | 'wisp' | 'leaf' | 'note' | 'glint' | 'fly' | 'coin' | 'crown' | 'flag'
export interface Pose {
  view: 'front' | 'side' | 'back'
  /** Whether it faces left: a side is painted facing right, which is where the table is. */
  left: boolean
  step: number
  /** To the right of where it sits, and off the ground. */
  dx: number
  up: number
  /** By how many rows it has sunk at the knees, and by how many at the chest. */
  sink: number
  breath: number
  /** Struck just now: all white for a moment. */
  pale: boolean
  prop: Prop | null
  /** Seconds since the prop came. */
  since: number
  gone: boolean
}
export interface Told { text: string; until: number }

interface Act { name: 'wince' | 'startle' | 'look' | 'cast' | 'charge' | 'gloat' | 'sigh' | 'nod' | 'heal' | 'perk' | 'tremble' | 'fidget' | 'bored' | 'dance' | 'farewell'; from: number; long: number; much: number }

const FIDGET: Record<Temper, Prop> = { beast: 'fly', noble: 'glint', grand: 'smoke', sly: 'glint', silly: 'coin', gruff: 'puff', gentle: 'note', grave: 'wisp', machine: 'steam', wild: 'leaf' }
/** Seconds between two things said in the middle of a duel, and how many there are at most; and between two times it gloats. */
export const QUIET = 28, MOST = 4, MODEST = 45
/** How long the game may wait for the player before it nods off, and for itself before it is seen to think. */
export const DOZE = 75, THINKS = 0.7

export interface Sitter {
  look: string
  /** What it began with, if that is known: life, and the player's. */
  life?: number
  yours?: number
  flies?: boolean
  /** One whose words are somebody else's business. */
  mute?: boolean
}

export class Across {
  private seen: Glimpse | null = null
  private act: Act | null = null
  private start = 1
  private yours = 1
  private mood: Bearing = 'easy'
  private moodAt = 0
  private changed = 0
  private fidgetAt = 0
  private dozing = false
  private saidAt = -99
  private said = 0
  private gloated = -99
  private low = false
  private later: { at: number; moment: Moment } | null = null
  /** What it is saying. */
  told: Told | null = null

  private readonly who: Sitter
  private readonly random: () => number
  constructor(who: Sitter, random: () => number = Math.random) { this.who = who; this.random = random }

  /** The table as it is now, at a time in seconds. */
  look(now: Glimpse, t: number) {
    const was = this.seen
    this.seen = now
    if (this.dozing) { this.dozing = false; this.begin('startle', t, 0.7) }
    this.changed = t
    if (!was || was.game !== now.game) {
      this.start = Math.max(now.them.life, was ? 0 : this.who.life ?? 0, 1)
      this.yours = Math.max(now.you.life, was ? 0 : this.who.yours ?? 0, 1)
      this.low = false
      this.act = null
      this.fidgetAt = t + 4 + this.random() * 5
      if (!was && !now.over && now.turn <= 1 && this.random() < 0.65) this.later = { at: t + 0.9, moment: 'begin' }
    }
    const mood = bearing(now, this.start, this.yours)
    if (mood !== this.mood) { this.mood = mood; this.moodAt = t }
    if (was && was.game === now.game) for (const n of news(was, now, this.start)) this.react(n, t)
    if (this.mood === 'beaten' && !this.low && !now.over) { this.low = true; if (this.random() < 0.7) this.later = { at: t + 0.9, moment: 'low' } }
  }

  private react({ what, much }: News, t: number) {
    switch (what) {
      case 'won': this.begin('dance', t, 5, 1, true); this.later = { at: t + 0.8, moment: 'win' }; break
      case 'beaten': this.begin('farewell', t, 7.5, 1, true); this.later = { at: t + 1.3, moment: 'lose' }; break
      case 'drawn': this.begin('nod', t, 0.8, 1, true); break
      case 'hurt': this.begin('wince', t, 0.7 + Math.min(1, much) * 0.8, much); if (much >= 0.3 && this.random() < 0.45) this.later = { at: t + 0.5, moment: 'hurt' }; break
      case 'struck':
        // It is glad of a good blow, and seldom shows how much.
        if (much >= 0.28 && t - this.gloated > MODEST && this.random() < 0.4) { this.gloated = t; this.begin('gloat', t, 1.6, much); if (this.random() < 0.5) this.later = { at: t + 0.3, moment: 'gloat' } }
        else this.begin('nod', t, 0.7, much)
        break
      case 'lost': this.begin('sigh', t, much >= 0.7 ? 1.5 : 0.9, much); break
      case 'felled': this.begin('nod', t, 0.7, much); break
      case 'cast': this.begin('cast', t, much ? 1.1 : 0.6, much); break
      case 'watch': this.begin(much ? 'startle' : 'look', t, much ? 1.1 : 1.5, much); break
      case 'danger': this.begin(much >= 1 ? 'tremble' : 'look', t, much >= 1 ? 1.8 : 1.2, much); break
      case 'attack': this.begin('charge', t, 0.9, much); break
      case 'healed': this.begin('heal', t, 1.1, much); break
      case 'turn': this.begin('perk', t, 0.3); break
    }
  }

  /** Whatever weighs less waits for nothing: it just isn't done while something else is. */
  private begin(name: Act['name'], t: number, long: number, much = 0, above = false) {
    const rank: Act['name'][] = ['fidget', 'bored', 'perk', 'nod', 'look', 'cast', 'charge', 'heal', 'sigh', 'startle', 'tremble', 'gloat', 'wince', 'dance', 'farewell']
    if (!above && this.act && t < this.act.from + this.act.long && rank.indexOf(this.act.name) > rank.indexOf(name)) return
    this.act = { name, from: t, long, much }
  }

  private say(moment: Moment, t: number) {
    if (this.who.mute) return
    const parting = moment === 'win' || moment === 'lose', between = !parting && moment !== 'begin'
    if (between && (t - this.saidAt < QUIET || this.said >= MOST)) return
    const text = line(this.who.look, moment, this.random)
    if (between) this.said++
    this.saidAt = t
    this.told = { text, until: t + 1.9 + text.length * 0.05 }
  }

  pose(t: number): Pose {
    const g = this.seen, idle = t - this.changed, temper = temperOf(this.who.look), waits = !!g && !g.over && !g.awaited
    if (this.later && t >= this.later.at) { const { moment } = this.later; this.later = null; this.say(moment, t) }
    if (this.told && t > this.told.until) this.told = null
    if (this.act && t >= this.act.from + this.act.long && this.act.name !== 'farewell') this.act = null
    if (waits && idle > DOZE) this.dozing = true
    if (!this.act && !this.dozing && t > this.fidgetAt) {
      this.fidgetAt = t + 8 + this.random() * 10
      if (!g?.over) this.begin(waits && idle > 25 && this.random() < 0.35 ? 'bored' : 'fidget', t, 1.8, this.random())
    }
    const low = this.mood === 'beaten' && !g?.over, slow = this.dozing ? 3.4 : low ? 2.6 : this.mood === 'worried' ? 1.1 : 2
    const pose: Pose = {
      view: 'front', left: false, step: 0, dx: 0, up: 0, sink: low ? 2 : this.dozing ? 1 : 0, breath: (t / slow) % 1 < 0.5 ? 0 : 1, pale: false, prop: null, since: 0, gone: false,
    }
    if (this.who.flies) { const beat = low || this.dozing ? 0.26 : 0.17; pose.step = Math.floor(t / beat) % 4; pose.up = (low ? 0 : 1) + ((t / 1.3) % 1 < 0.5 ? 0 : 1); pose.breath = 0 }
    if (this.dozing) this.with(pose, 'sleep', t - this.changed - DOZE)
    else if (g?.awaited && idle > THINKS) this.with(pose, 'dots', idle - THINKS)
    else if (low) this.with(pose, 'cloud', t - this.moodAt)
    else if (this.mood === 'worried' && (t - this.moodAt) % 5 < 1.2) this.with(pose, 'sweat', (t - this.moodAt) % 5)
    if (this.act) this.perform(pose, this.act, t - this.act.from, temper)
    return pose
  }

  private with(pose: Pose, prop: Prop, since: number) { pose.prop = prop; pose.since = since }

  private perform(p: Pose, { name, long, much }: Act, s: number, temper: Temper) {
    const strides = (every: number) => [1, 0, 3, 0][Math.floor(s / every) % 4], hop = (long: number, high: number) => Math.round(Math.abs(Math.sin((s / long) * Math.PI)) * high)
    switch (name) {
      case 'wince': {
        const hard = Math.min(1, much), back = Math.round((2 + hard * 5) * Math.max(0, 1 - s / long) ** 2)
        p.pale = s < 0.09 || (hard >= 0.3 && s > 0.18 && s < 0.26)
        p.dx = -back + (s < 0.4 && Math.floor(s / 0.06) % 2 ? 1 : 0)
        p.sink = Math.max(p.sink, s < long * 0.7 ? (hard >= 0.3 ? 2 : 1) : 0)
        p.breath = 0
        if (hard >= 0.3) this.with(p, 'stars', s)
        break
      }
      case 'startle': p.up += s < 0.26 ? Math.round(Math.sin((s / 0.26) * Math.PI) * 4) : 0; if (much || s < 0.7) this.with(p, 'bang', s); break
      case 'look': p.view = 'side'; break
      case 'cast': p.dx = s < 0.4 ? 2 : 0; if (!this.who.flies) p.step = s < 0.4 ? 1 : 0; if (much) this.with(p, 'glint', s); break
      case 'charge': p.dx = 2; p.view = 'side'; if (!this.who.flies) p.step = strides(0.11); break
      case 'gloat': p.up += hop(0.32, 3); this.with(p, 'laugh', s); p.sink = 0; break
      case 'sigh': p.sink = Math.max(p.sink, 1); p.breath = s < long / 2 ? 0 : 1; if (much >= 0.7) this.with(p, 'puff', s); break
      case 'nod': p.breath = Math.floor(s / 0.17) % 2; break
      case 'heal': this.with(p, 'heart', s); break
      case 'perk': p.up += 1; break
      case 'tremble': p.dx = Math.floor(s / 0.07) % 2; p.sink = Math.max(p.sink, 1); this.with(p, 'sweat', s % 1.2); break
      case 'fidget': if (much < 0.35) p.view = 'side'; else if (!p.prop) this.with(p, FIDGET[temper], s); break
      case 'bored': p.view = 'back'; break
      case 'dance': p.up += hop(0.3, 4); if (!this.who.flies) p.step = strides(0.15); this.with(p, 'crown', s); break
      case 'farewell':
        // It hangs its head, waves a handkerchief, and goes.
        if (s < 1) p.sink = 2
        else if (s < 4.6) { this.with(p, 'flag', s); p.sink = 0 }
        else { p.view = 'side'; p.left = true; p.prop = null; if (!this.who.flies) p.step = Math.floor((s - 4.6) / 0.13) % 4; p.dx = -Math.round((s - 4.6) * 34); p.gone = s > long }
        break
    }
  }
}
