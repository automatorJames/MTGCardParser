import { type Area, inside } from '../world/area.ts'
import { MOODS, type Mood } from '../art/palette.ts'
import { mix, type RGB } from '../art/pixels.ts'

/** The mood of the land around the player, which drifts from one to the next as they walk. */
export class MoodBlend {
  private readonly weight = [0, 0, 0, 0, 0]
  private fresh = true

  update(a: Area, x: number, y: number, dt: number): Pick<Mood, 'light' | 'sky' | 'bright' | 'fog' | 'haze' | 'mote' | 'moteFall' | 'motes'> {
    const now = [0, 0, 0, 0, 0]
    let n = 0
    for (let v = -6; v <= 6; v += 2)
      for (let u = -6; u <= 6; u += 2) {
        const i = Math.floor(x + u), j = Math.floor(y + v)
        if (!inside(a, i, j)) continue
        now[a.region[j * a.w + i]]++
        n++
      }
    const t = this.fresh ? 1 : 1 - Math.exp(-dt * 1.4)
    this.fresh = false
    let color: { light: RGB; sky: RGB; fog: RGB; mote: RGB } | null = null
    let bright = 0, haze = 0, fall = 0, motes = 0, sum = 0
    for (let r = 0; r < 5; r++) {
      const w = (this.weight[r] += (now[r] / Math.max(1, n) - this.weight[r]) * t)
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
