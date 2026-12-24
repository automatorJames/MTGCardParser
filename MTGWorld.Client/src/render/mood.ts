import { type Area, landsAround } from '../world/area.ts'
import { MOODS, type Mood } from '../art/palette.ts'
import { mix, type RGB } from '../art/pixels.ts'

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

export const css = (c: RGB, a = 1) => `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${a})`
