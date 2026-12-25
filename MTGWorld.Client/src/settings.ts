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
  /** Whether the player's steps and jumps keep to the music. */
  beat: boolean
  /** For whoever is working on the game: whether there are any mobs. */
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
}

export const FINEST: Settings = { shadows: true, bloom: true, focus: true, smooth: true, particles: true, motes: true, solid: true, resolution: 1, cap: 0, beat: true, mobs: true, teleport: false, decide: false, skip: false, day: 'passes', music: 0.6, sounds: 0.8 }
export const LIGHTEST: Settings = { shadows: false, bloom: false, focus: false, smooth: false, particles: false, motes: false, solid: false, resolution: 0.5, cap: 60, beat: true, mobs: true, teleport: false, decide: false, skip: false, day: 'passes', music: 0.6, sounds: 0.8 }

export const DAYS = ['passes', 'morning', 'noon', 'evening', 'night'] as const
const KEY = 'overworld.settings'

/** Reads what was kept, taking nothing that isn't a choice there is. */
export function parse(kept: string | null): Settings {
  let s: Partial<Record<keyof Settings, unknown>> = {}
  try { s = JSON.parse(kept ?? '{}') ?? {} } catch { /* As though nothing had been kept. */ }
  const flag = (k: 'shadows' | 'bloom' | 'focus' | 'smooth' | 'particles' | 'motes' | 'solid' | 'beat' | 'mobs' | 'teleport' | 'decide' | 'skip') => (typeof s[k] === 'boolean' ? (s[k] as boolean) : FINEST[k])
  const share = (k: 'music' | 'sounds') => { const v = s[k]; return typeof v === 'number' && v >= 0 && v <= 1 ? v : FINEST[k] }
  return {
    music: share('music'), sounds: share('sounds'), beat: flag('beat'), mobs: flag('mobs'), teleport: flag('teleport'), decide: flag('decide'), skip: flag('skip'), day: DAYS.find(d => d === s.day) ?? 'passes',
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
