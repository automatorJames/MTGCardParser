// The time of day, and where the sun and the moon stand. x is east and y south, as everywhere.

/** How many seconds a day and a night last together. */
export const DAY = 600
/** When a new game begins, and when the sun rises and sets. The moon is up for the rest of it. */
const START = 8.5, RISES = 6, SETS = 20

export const hourAt = (time: number): number => (START + (time / DAY) * 24) % 24
/** How many times the sun has come up since the game began. */
export const dawnsBy = (time: number): number => Math.floor((START - RISES + (time / DAY) * 24) / 24)
/** The hours at which the day can be held, to look at it. */
export const HELD = { morning: 7.4, noon: 13, evening: 18.8, night: 22.6 } as const
export const isNight = (hour: number): boolean => hour < RISES || hour >= SETS

/** What is up in the sky. */
export interface Lamp {
  moon: boolean
  /** The way to it, one long. */
  x: number
  y: number
  up: number
  /** How much of its light gets here: nothing as it touches the horizon, where the one gives way to the other. */
  strength: number
}

const ease = (from: number, to: number, v: number): number => { const t = Math.max(0, Math.min(1, (v - from) / (to - from))); return t * t * (3 - 2 * t) }

/** It comes up in the east, stands highest in the south, and goes down in the west: so shadows swing from west to east, and never fall towards the viewer. */
export function lampAt(hour: number): Lamp {
  const moon = isNight(hour), t = moon ? ((hour - SETS + 24) % 24) / (24 - SETS + RISES) : (hour - RISES) / (SETS - RISES)
  const high = (Math.sin(t * Math.PI) * (moon ? 50 : 62) * Math.PI) / 180, round = ((0.5 - t) * 150 * Math.PI) / 180
  return { moon, x: Math.sin(round) * Math.cos(high), y: Math.cos(round) * Math.cos(high), up: Math.sin(high), strength: ease(0.02, 0.2, high) }
}

/** How much of the night there is in the air, from 0 to 1, and how much of a sunrise or a sunset. */
export const gloom = (hour: number): number => (hour < 12 ? 1 - ease(RISES - 1, RISES + 0.8, hour) : ease(SETS - 0.8, SETS + 1, hour))
export const blush = (hour: number): number => { const off = Math.min(Math.abs(hour - RISES - 0.4), Math.abs(hour - SETS + 0.4)); return 1 - ease(0.3, 2.4, off) }
