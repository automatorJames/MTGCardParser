// How loud things are, and what the player has chosen to do without for the sake of speed or a quiet machine. Kept in the browser.

export interface Settings {
  shadows: boolean
  bloom: boolean
  focus: boolean
  smooth: boolean
  particles: boolean
  motes: boolean
  /** Trees and rocks as solid things, rather than cut from card. */
  solid: boolean
  /** The share of the window's own pixels that are drawn each way. */
  resolution: 1 | 0.75 | 0.5
  /** Frames a second at most; 0 is as many as the screen shows. */
  cap: 0 | 60 | 30
  /** Whether both sides begin a duel on the road with two lands in play, to speed play, or with none. Drafts, tournaments and guardians have rules of their own. */
  lands: boolean
  /** Whether the player's steps and jumps keep to the music. */
  beat: boolean
  /** For whoever is working on the game or trying it out: whether what follows, down to the time of day, is offered at all. */
  debug: boolean
  /** Whether there are any mobs. */
  mobs: boolean
  /** Whether a click on the map goes there at once. */
  teleport: boolean
  /** Whether there are buttons in a duel to win or lose it at once, and to skip it, before and during. */
  decide: boolean
  skip: boolean
  /** And what time of day it is: it goes by, or is held at one hour. */
  day: 'passes' | 'morning' | 'noon' | 'evening' | 'night'
  /** How loud the music and everything else are, from 0 to 1. */
  music: number
  sounds: number
  /** Whether there is any music: switched at the top of the screen, and apart from how loud it is, so that it comes back as loud as it was. */
  tunes: boolean
  /** Whether one click takes a card in a draft, or two. */
  oneClick: boolean
}

export const FINEST: Settings = { shadows: true, bloom: true, focus: true, smooth: true, particles: true, motes: true, solid: true, resolution: 1, cap: 0, lands: true, beat: true, debug: false, mobs: true, teleport: false, decide: false, skip: false, day: 'passes', music: 0.6, sounds: 0.8, tunes: true, oneClick: false }
export const LIGHTEST: Settings = { shadows: false, bloom: false, focus: false, smooth: false, particles: false, motes: false, solid: false, resolution: 0.5, cap: 60, lands: true, beat: true, debug: false, mobs: true, teleport: false, decide: false, skip: false, day: 'passes', music: 0.6, sounds: 0.8, tunes: true, oneClick: false }

/** The debug mode switched on, with the buttons in duels there at once, or off, and with it all that it offers. */
export const debugging = (on: boolean): Partial<Settings> => ({ debug: on, mobs: true, teleport: false, decide: on, skip: on, day: 'passes' })

export const DAYS = ['passes', 'morning', 'noon', 'evening', 'night'] as const
const KEY = 'overworld.settings'

/** Reads what was kept, taking nothing that isn't a choice there is. */
export function parse(kept: string | null): Settings {
  let s: Partial<Record<keyof Settings, unknown>> = {}
  try { s = JSON.parse(kept ?? '{}') ?? {} } catch { /* As though nothing had been kept. */ }
  const flag = (k: 'shadows' | 'bloom' | 'focus' | 'smooth' | 'particles' | 'motes' | 'solid' | 'lands' | 'beat' | 'mobs' | 'teleport' | 'tunes' | 'oneClick' | 'decide' | 'skip') => (typeof s[k] === 'boolean' ? (s[k] as boolean) : FINEST[k])
  const share = (k: 'music' | 'sounds') => { const v = s[k]; return typeof v === 'number' && v >= 0 && v <= 1 ? v : FINEST[k] }
  const day = DAYS.find(d => d === s.day) ?? 'passes'
  // (What was kept before there was the one switch: on, if any of it was in use.)
  const debug = typeof s.debug === 'boolean' ? s.debug : !flag('mobs') || flag('teleport') || flag('decide') || flag('skip') || day !== 'passes'
  return {
    music: share('music'), sounds: share('sounds'), tunes: flag('tunes'), oneClick: flag('oneClick'), lands: flag('lands'), beat: flag('beat'),
    ...(debug ? { debug, mobs: flag('mobs'), teleport: flag('teleport'), decide: flag('decide'), skip: flag('skip'), day } : debugging(false) as Pick<Settings, 'debug' | 'mobs' | 'teleport' | 'decide' | 'skip' | 'day'>),
    shadows: flag('shadows'), bloom: flag('bloom'), focus: flag('focus'), smooth: flag('smooth'), particles: flag('particles'), motes: flag('motes'), solid: flag('solid'),
    resolution: s.resolution === 0.75 || s.resolution === 0.5 ? s.resolution : 1,
    cap: s.cap === 60 || s.cap === 30 ? s.cap : 0,
  }
}

let now: Settings = parse(typeof localStorage === 'undefined' ? null : localStorage.getItem(KEY))
const heard = new Set<() => void>()

export const settings = {
  get: (): Settings => now,
  set(change: Partial<Settings>) {
    now = { ...now, ...change }
    localStorage.setItem(KEY, JSON.stringify(now))
    for (const f of heard) f()
  },
  subscribe(f: () => void) { heard.add(f); return () => { heard.delete(f) } },
}

/** Whether there is any music to be heard. */
export const hasMusic = (s: Settings): boolean => s.tunes && s.music > 0
/** Turns the music off, or on again as loud as it was. */
export function switchMusic() { settings.set(hasMusic(now) ? { tunes: false } : { tunes: true, music: now.music || FINEST.music }) }
