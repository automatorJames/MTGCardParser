import { heightOf } from '../../art/bestiary.ts'
import { hex, Pixels } from '../../art/pixels.ts'
import type { Show } from './show.ts'

const GOLD = { a: hex('#e8b84a'), b: hex('#fff0a8'), c: hex('#a8741c') }
function key(): Pixels {
  const rows = ['.bbaa.......', 'ba..ac......', 'b....abaaaaa', 'a....caacaca', 'ac..ac..c.c.', '.aacc.......'], p = new Pixels(rows[0].length + 2, rows.length + 2)
  rows.forEach((r, y) => [...r].forEach((c, x) => { if (c in GOLD) p.set(x + 1, y + 1, GOLD[c as keyof typeof GOLD]) }))
  return p.outline(0.2)
}

/** Over whoever has the key to a gate in a dungeon hangs that key, turning a little, so that one knows them from the others in there. */
export const turnkeys = (): Show => {
  let icon: HTMLCanvasElement | null = null
  return {
    name: 'turnkeys',
    overlay(sim, { g }, view) {
      const d = sim.area.deep
      if (!d) return
      for (const t of d.turnkeys) {
        const a = sim.actors.find(o => o.post === t.post), far = a ? Math.hypot(a.x - sim.player.x, a.y - sim.player.y) : Infinity
        if (!a || far > 13 || sim.speech?.of === a) continue
        // Clear of the sign of a temper, which hangs lower.
        const p = view.project(a.x, a.y, heightOf(a.look) * a.size + 1.05 + a.z)
        if (!p) continue
        icon ??= key().canvas()
        const w = icon.width * 3, h = icon.height * 3
        g.save(); g.imageSmoothingEnabled = false; g.globalAlpha = Math.min(1, (13 - far) / 2)
        g.translate(Math.round(p.x), Math.round(p.y - h / 2 + Math.sin(sim.time * 2.2) * 3)); g.rotate(Math.sin(sim.time * 1.3) * 0.12)
        g.drawImage(icon, -w / 2, -h / 2, w, h); g.restore()
      }
    },
  }
}
