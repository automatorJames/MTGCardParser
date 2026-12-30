import { type Area, landsAround } from '../world/area.ts'
import { MOODS, type Mood } from '../art/palette.ts'
import { mix, type RGB } from '../art/pixels.ts'
import { blush, gloom, type Lamp } from '../world/day.ts'

/** By a fire, with the dark outside. */
export const INDOORS: ReturnType<MoodBlend['update']> = {
  light: [255, 214, 160], sky: [214, 176, 158], bright: 0.62, fog: [30, 21, 36], haze: 0, mote: [255, 226, 160], moteFall: 0.05, motes: 0.3,
}

/** Far from any window, with only a breath of the land above. */
export const underground = (region: number): ReturnType<MoodBlend['update']> => ({
  light: mix([132, 146, 214], MOODS[region].light, 0.25), sky: mix([96, 92, 150], MOODS[region].sky, 0.3), bright: 0.36, fog: [12, 8, 18], haze: 0.15, mote: mix([255, 214, 150], MOODS[region].mote, 0.5), moteFall: -0.06, motes: 0.35,
})

/** The mood of the land around the player, which drifts from one to the next as they walk. */
export class MoodBlend {
  private readonly weight = MOODS.map(() => 0)
  private fresh = true

  update(a: Area, x: number, y: number, dt: number): Pick<Mood, 'light' | 'sky' | 'bright' | 'fog' | 'haze' | 'mote' | 'moteFall' | 'motes'> {
    const now = landsAround(a, x, y)
    const t = this.fresh ? 1 : 1 - Math.exp(-dt * 1.4)
    this.fresh = false
    let color: { light: RGB; sky: RGB; fog: RGB; mote: RGB } | null = null
    let bright = 0, haze = 0, fall = 0, motes = 0, sum = 0
    for (let r = 0; r < MOODS.length; r++) {
      const w = (this.weight[r] += (now[r] - this.weight[r]) * t)
      if (w < 0.001) continue
      const m = MOODS[r]
      sum += w
      const s = w / sum
      color = color
        ? { light: mix(color.light, m.light, s), sky: mix(color.sky, m.sky, s), fog: mix(color.fog, m.fog, s), mote: mix(color.mote, m.mote, s) }
        : { light: m.light, sky: m.sky, fog: m.fog, mote: m.mote }
      bright += m.bright * w; haze += m.haze * w; fall += m.moteFall * w; motes += m.motes * w
    }
    return { ...color!, bright: bright / sum, haze: haze / sum, moteFall: fall / sum, motes: motes / sum }
  }

  reset() { this.fresh = true }
}

type Shade = ReturnType<MoodBlend['update']>
/** The night outside the towns: how bright the ground is by its moon, how much less of the sky's light there is, and how near the mist comes. */
const WILD = { ground: 0.62, sky: 1.08, haze: 0.8 }
const MOON: RGB = [160, 192, 255], NIGHT: RGB = [96, 124, 204], DEEP: RGB = [22, 30, 64], BLACK: RGB = [9, 11, 26], GOLD: RGB = [255, 178, 104], ROSE: RGB = [206, 150, 186], HAZE: RGB = [236, 158, 128], FIREFLY: RGB = [226, 255, 150]

/** A land's mood as the hour changes it: gold and rose at either end of the day, and a pale blue night, which in the wild is close to black, with the mist drawn in. */
export function atHour(m: Shade, hour: number, lamp: Lamp, wild = false): Shade {
  const dark = gloom(hour), glow = blush(hour) * (1 - dark * 0.7)
  return {
    ...m,
    light: lamp.moon ? mix(m.light, MOON, 0.85) : mix(m.light, GOLD, glow * 0.7),
    sky: mix(mix(m.sky, ROSE, glow * 0.5), NIGHT, dark * 0.85),
    fog: mix(mix(m.fog, HAZE, glow * 0.4), wild ? BLACK : DEEP, dark * (wild ? 0.97 : 0.9)),
    haze: wild ? m.haze + (Math.max(m.haze, WILD.haze) - m.haze) * dark : m.haze,
    mote: mix(m.mote, FIREFLY, dark * 0.75),
  }
}

/** How strong the lamp in the sky has to be for the ground to be as bright as it should, which falls off as it sinks; and the sky's own light, which makes up for it at either end of the night. */
export function strengths(hour: number, lamp: Lamp, wild = false): { sun: number; sky: number } {
  const dark = gloom(hour), ground = lamp.moon ? (wild ? WILD.ground : 1.25) : 1.6 + 0.45 * lamp.up
  return { sun: Math.min(lamp.moon ? 2.1 : 5, ground / Math.max(0.15, lamp.up)) * lamp.strength, sky: 1.5 - (wild ? WILD.sky : 0.5) * dark + (0.45 * (1 - lamp.up) + 0.25 * (1 - lamp.strength)) * (1 - dark * 0.7) }
}

export const css = (c: RGB, a = 1) => `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${a})`
