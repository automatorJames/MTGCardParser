import { heightOf } from '../../art/bestiary.ts'
import { picture } from '../../cards/wild.ts'
import type { Gone } from '../../world/systems/away.ts'
import type { Show } from './show.ts'

/** Whoever has a card of the player's holds it up, so that there is no mistaking them, or their opinion of it. */
export const away = (): Show => ({
  name: 'away',
  overlay(sim, { g }, view) {
    const gone = sim.systems.find(s => s.name === 'away') as Gone | undefined
    if (!gone) return
    for (const x of gone.told.away) {
      const a = gone.who.get(x.id)
      if (!a || !sim.actors.includes(a) || Math.hypot(a.x - sim.player.x, a.y - sim.player.y) > 18) continue
      const p = view.project(a.x, a.y, heightOf(a.look) * a.size + 0.35 + a.z)
      if (!p) continue
      const w = 34, h = 47, art = picture(x.cards[0].name)
      g.save()
      g.imageSmoothingEnabled = false
      g.translate(Math.round(p.x), Math.round(p.y + Math.sin(sim.time * 2.6) * 3))
      // It waves it about.
      g.rotate(Math.sin(sim.time * 1.7 + a.id) * 0.13)
      // A second card shows behind the first.
      if (x.cards.length > 1) { g.fillStyle = '#1d1426'; g.fillRect(-w / 2 + 5, -h - 4, w, h); g.fillStyle = '#8a5f38'; g.fillRect(-w / 2 + 7, -h - 2, w - 4, h - 4) }
      g.fillStyle = '#1d1426'; g.fillRect(-w / 2, -h, w, h)
      g.fillStyle = '#efe4c8'; g.fillRect(-w / 2 + 2, -h + 2, w - 4, h - 4)
      g.fillStyle = '#6a4f86'; g.fillRect(-w / 2 + 4, -h + 8, w - 8, 20)
      if (art) g.drawImage(art, -w / 2 + 4, -h + 8, w - 8, 20)
      g.fillStyle = '#8a7a66'
      for (const [y, l] of [[4, 18], [32, 24], [36, 20], [40, 14]]) g.fillRect(-w / 2 + 5, -h + y, l, 2)
      g.restore()
    }
  },
})
