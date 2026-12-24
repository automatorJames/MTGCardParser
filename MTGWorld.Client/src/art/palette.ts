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

/** Each kind of land has a mood of its own, which the light, the air and the ground all follow. White, blue, black, red, green, then the heath, the flats and the works, and the land with no color. */
export const MOODS: Mood[] = [
  m(['#a9b355', '#c2c767', '#dcd888'], '#a58a55', '#d9c79a', '#4aa3cf', '#8fae45', '#fff1cf', '#cfe4ff', 1.12, '#f3ecd2', 0.12, '#fff7d8', 0.25, 0.5),
  m(['#4f9f8a', '#68b69b', '#8fd0b0'], '#8d8763', '#e0cf9c', '#2b86c9', '#4fae78', '#e6f6ff', '#a9d8ff', 1.05, '#bfe4f2', 0.2, '#e8fbff', 0.1, 0.5),
  m(['#45434d', '#575558', '#6b6862'], '#37303a', '#77695f', '#33423f', '#46523c', '#cfc4e6', '#8d86ad', 0.98, '#6a6180', 0.34, '#a7e07a', -0.25, 0.8),
  m(['#94583f', '#b0714c', '#c98c5f'], '#74453a', '#dcb88e', '#3b7f9e', '#8a7a3a', '#ffdcb8', '#ffb596', 1.05, '#d98a62', 0.22, '#ffb347', -0.7, 0.9),
  m(['#4d8a3a', '#64a046', '#83b858'], '#6a5636', '#c2a472', '#2f8b93', '#2a7048', '#f6ffd8', '#b5dcb0', 1.0, '#7fae86', 0.2, '#e9ff8a', -0.08, 0.9),
  m(['#7d6480', '#957a93', '#b498ad'], '#5a4a52', '#cbb8a0', '#5f7f9c', '#b0609c', '#f6e8f4', '#c3bfe0', 1.03, '#b9a8c4', 0.27, '#f4cbe8', 0.08, 0.6),
  m(['#bdb3a2', '#d2c9b9', '#e7e0d1'], '#a39480', '#a8937a', '#86c2bf', '#a9a67c', '#fff6e6', '#d8e4ea', 1.05, '#e9e2d4', 0.3, '#ffffff', -0.03, 0.35),
  m(['#667060', '#7c866f', '#99a086'], '#5f5548', '#b9a78a', '#4a7f7c', '#7f9a50', '#ffeccb', '#bccac6', 1.0, '#a9af9c', 0.25, '#ffd98a', 0.12, 0.6),
  m(['#979ca6', '#adb2ba', '#c8ccd0'], '#6d6570', '#c49a5e', '#86a9b8', '#5fa596', '#fff4e2', '#cbd6ea', 1.02, '#c3c6cf', 0.24, '#ffe2a0', -0.06, 0.6),
]

export const SAND: [RGB, RGB, RGB] = [hex('#cdb47a'), hex('#e0cb92'), hex('#efe0ae')]
export const COLOR_ACCENT = ['#f2e6b8', '#4d9fe0', '#8b6fb0', '#e0573a', '#4fae52', '#c58ac0', '#d3c7ae', '#cf9a4c', '#cfd5de']

/** What each land builds with. In the order of the moods. */
export const BUILD = [
  { wall: hex('#efe3c8'), roof: hex('#c9973a'), trim: hex('#8a6a45'), stone: hex('#ded6c4'), spire: hex('#e2b33c'), glow: hex('#fff0b0') },
  { wall: hex('#dfe8ea'), roof: hex('#2f78a8'), trim: hex('#4a6a7a'), stone: hex('#a9c0cc'), spire: hex('#2f6fb8'), glow: hex('#aef0ff') },
  { wall: hex('#7c7480'), roof: hex('#3d3148'), trim: hex('#2f2735'), stone: hex('#5c5565'), spire: hex('#5a3d78'), glow: hex('#a8f07a') },
  { wall: hex('#c98f68'), roof: hex('#7a2f26'), trim: hex('#54302a'), stone: hex('#8f5548'), spire: hex('#b8391f'), glow: hex('#ffb347') },
  { wall: hex('#cdb68a'), roof: hex('#4f7a35'), trim: hex('#5d4527'), stone: hex('#8a9270'), spire: hex('#3f7d3a'), glow: hex('#f0ff9a') },
  { wall: hex('#dcd0d2'), roof: hex('#6f5a80'), trim: hex('#54465a'), stone: hex('#a79ca8'), spire: hex('#a85f9a'), glow: hex('#ffe0a8') },
  { wall: hex('#efe7d7'), roof: hex('#6fa39c'), trim: hex('#8a7a66'), stone: hex('#cfc5b2'), spire: hex('#4f8f8c'), glow: hex('#c8fff0') },
  { wall: hex('#b8a283'), roof: hex('#8f5230'), trim: hex('#4f4438'), stone: hex('#8f8a78'), spire: hex('#c9954a'), glow: hex('#ffc870') },
  { wall: hex('#d3d4d6'), roof: hex('#5f9a90'), trim: hex('#7a5f3f'), stone: hex('#a4a9b3'), spire: hex('#cf9f4c'), glow: hex('#d4f1ff') },
]
