import * as THREE from 'three'
import { hallShell } from '../../art/hall.ts'
import { FALL, guardiansOf } from '../../world/systems/guardians.ts'
import { burning } from './fire.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, shaft } from './inside.ts'
import { BUILD } from '../../art/palette.ts'

/** The great hall of a keep. Its fires leap up when its lord falls. */
export const hall: InsideKind = {
  plan: 'great hall', distance: 1.34, high: 2.5,
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: hallShell,
    more(kit, room) {
      const { pictures, sheet } = burning(kit), glow = BUILD[room.region[0]].glow, color = `rgb(${glow.map(Math.round).join()})`
      for (const x of [3.6, 11.4]) kit.group.add(kit.soft(shaft([[x - 0.42, 4, 1.15], [x + 0.42, 4, 1.15]], [[x - 0.9, 0.03, 6.4], [x + 0.9, 0.03, 6.4]], color), 0.16))
      const fires = room.plan ? [[4.5, 5.5], [10.5, 5.5], [4.5, 8.5], [10.5, 8.5]].map(([x, y]) => { const f = new THREE.Mesh(sheet, pictures[0]); f.position.set(x, 0.98, y); kit.group.add(f); return f }) : []
      return (sim, clock) => {
        const f = guardiansOf(sim).fall, up = f ? Math.max(0, Math.min(1, (f.t - FALL.look) * 1.5, (FALL.over - f.t) / 2)) : 0
        fires.forEach((o, i) => { o.material = pictures[Math.floor(clock * 7 + i) % 3]; o.scale.set(0.62 + up * 0.5, (0.8 + Math.sin(clock * 5 + i * 1.7) * 0.07) * (1 + up * 2), 1) })
      }
    },
  }),
}
