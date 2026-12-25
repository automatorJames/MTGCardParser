import { heightOf } from '../../art/bestiary.ts'
import { TEMPERS, type TemperName } from '../../art/tempers.ts'
import { temperOf } from '../../cards/copies/Temper.tsx'
import type { Show } from './show.ts'

const INK: Record<TemperName, string> = { salty: '#f2c95a', sharp: '#8fd8c4' }

/** Over a creature that is near and has a temper hangs the sign of it with the word for it, so that one knows before one is caught. What it means is told the first time (ui/widgets/tempers.tsx), and before every duel. */
export const tempers = (): Show => {
  const icons = new Map<TemperName, HTMLCanvasElement>()
  return {
    name: 'tempers',
    overlay(sim, { g }, view) {
      for (const a of sim.actors) {
        const name = temperOf(a.traits?.deck), far = name ? Math.hypot(a.x - sim.player.x, a.y - sim.player.y) : Infinity
        if (!name || far > 11 || a.mood === 'hidden') continue
        const p = view.project(a.x, a.y, heightOf(a.look) * a.size + 0.45 + a.z)
        if (!p) continue
        if (!icons.has(name)) icons.set(name, TEMPERS[name].icon.canvas())
        // A drop hangs and gathers; an eye blinks now and then.
        const icon = icons.get(name)!, t = sim.time + a.id * 1.7, k = 2, shut = name === 'sharp' && t % 3.7 < 0.13, sway = name === 'salty' ? Math.round(Math.sin(t * 2.4) * 2) : 0
        g.save(); g.imageSmoothingEnabled = false; g.globalAlpha = Math.min(1, (11 - far) / 2)
        const w = icon.width * k, h = icon.height * k * (shut ? 0.3 : 1), { word } = TEMPERS[name]
        g.font = 'bold 14px Georgia, serif'; g.textAlign = 'left'; g.textBaseline = 'middle'
        const left = Math.round(p.x - (w + 5 + g.measureText(word).width) / 2), middle = Math.round(p.y - (icon.height * k) / 2)
        g.lineWidth = 4; g.lineJoin = 'round'; g.strokeStyle = 'rgba(20,12,28,.85)'; g.strokeText(word, left + w + 5, middle)
        g.fillStyle = INK[name]; g.fillText(word, left + w + 5, middle)
        g.drawImage(icon, left, Math.round(p.y - icon.height * k + (icon.height * k - h) / 2 + sway), w, Math.round(h)); g.restore()
      }
    },
  }
}
