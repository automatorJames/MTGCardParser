import { hex, type RGB } from './pixels.ts'

export interface Mood {
  /** Three shades of the ground, from dark to light, and its bare earth. */
  ground: [RGB, RGB, RGB]
  earth: RGB
  road: RGB
  water: RGB
  leaf: RGB
  /** The light that falls here, how strong it is, and the haze in the distance. */
  light: RGB
  sky: RGB
  bright: number
  fog: RGB
  haze: number
  /** What drifts in the air, and which way it goes: up is negative. */
  mote: RGB
  moteFall: number
  motes: number
}

const m = (
  ground: string[], earth: string, road: string, water: string, leaf: string, light: string, sky: string,
  bright: number, fog: string, haze: number, mote: string, moteFall: number, motes: number,
): Mood => ({
  ground: ground.map(hex) as [RGB, RGB, RGB], earth: hex(earth), road: hex(road), water: hex(water), leaf: hex(leaf),
  light: hex(light), sky: hex(sky), bright, fog: hex(fog), haze, mote: hex(mote), moteFall, motes,
})

/** Each kind of land has a mood of its own, which the light, the air and the ground all follow. White, blue, black, red, green. */
export const MOODS: Mood[] = [
  m(['#a9b355', '#c2c767', '#dcd888'], '#a58a55', '#d9c79a', '#4aa3cf', '#8fae45', '#fff1cf', '#cfe4ff', 1.12, '#f3ecd2', 0.12, '#fff7d8', 0.25, 0.5),
  m(['#4f9f8a', '#68b69b', '#8fd0b0'], '#8d8763', '#e0cf9c', '#2b86c9', '#4fae78', '#e6f6ff', '#a9d8ff', 1.05, '#bfe4f2', 0.2, '#e8fbff', 0.1, 0.5),
  m(['#45434d', '#575558', '#6b6862'], '#37303a', '#77695f', '#33423f', '#46523c', '#cfc4e6', '#8d86ad', 0.98, '#6a6180', 0.34, '#a7e07a', -0.25, 0.8),
  m(['#94583f', '#b0714c', '#c98c5f'], '#74453a', '#dcb88e', '#3b7f9e', '#8a7a3a', '#ffdcb8', '#ffb596', 1.05, '#d98a62', 0.22, '#ffb347', -0.7, 0.9),
  m(['#4d8a3a', '#64a046', '#83b858'], '#6a5636', '#c2a472', '#2f8b93', '#2a7048', '#f6ffd8', '#b5dcb0', 1.0, '#7fae86', 0.2, '#e9ff8a', -0.08, 0.9),
]

export const SAND: [RGB, RGB, RGB] = [hex('#cdb47a'), hex('#e0cb92'), hex('#efe0ae')]
export const COLOR_ACCENT = ['#f2e6b8', '#4d9fe0', '#8b6fb0', '#e0573a', '#4fae52']

/** What each land builds with. White, blue, black, red, green. */
export const BUILD = [
  { wall: hex('#efe3c8'), roof: hex('#c9973a'), trim: hex('#8a6a45'), stone: hex('#ded6c4'), spire: hex('#e2b33c'), glow: hex('#fff0b0') },
  { wall: hex('#dfe8ea'), roof: hex('#2f78a8'), trim: hex('#4a6a7a'), stone: hex('#a9c0cc'), spire: hex('#2f6fb8'), glow: hex('#aef0ff') },
  { wall: hex('#7c7480'), roof: hex('#3d3148'), trim: hex('#2f2735'), stone: hex('#5c5565'), spire: hex('#5a3d78'), glow: hex('#a8f07a') },
  { wall: hex('#c98f68'), roof: hex('#7a2f26'), trim: hex('#54302a'), stone: hex('#8f5548'), spire: hex('#b8391f'), glow: hex('#ffb347') },
  { wall: hex('#cdb68a'), roof: hex('#4f7a35'), trim: hex('#5d4527'), stone: hex('#8a9270'), spire: hex('#3f7d3a'), glow: hex('#f0ff9a') },
]
