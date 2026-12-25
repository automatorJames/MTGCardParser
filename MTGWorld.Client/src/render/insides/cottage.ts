import * as THREE from 'three'
import { armchairModel, catModel } from '../../art/cottage.ts'
import { burning } from './fire.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, shaft } from './inside.ts'

/** The cottage, with what moves in it: the fire and the cat. */
export const cottage: InsideKind = {
  plan: 'cottage',
  make: (area, skins) => new FurnishedRoom(area, skins, {
    without: ['cat', 'armchair'],
    more(kit) {
      const { group } = kit, of = (piece: string) => area.sites.find(s => s.piece === piece)!
      const site = of('cat'), { cushion, cat: body } = catModel(), bed = new THREE.Group(), cat = new THREE.Group()
      bed.position.set(site.x, 0, site.y)
      bed.scale.setScalar(1.15)
      kit.add(cushion, bed, site); kit.add(body, cat, site)
      cat.position.y = 0.06
      bed.add(cat)
      const seat = of('armchair'), chair = new THREE.Group()
      chair.position.set(seat.x, 0, seat.y)
      chair.rotation.y = -0.75
      chair.scale.setScalar(1.08)
      kit.add(armchairModel(), chair, seat)
      const light = new THREE.PointLight(0xff9a45, 16, 11, 1.5), { pictures, sheet } = burning(kit)
      light.position.set(5.5, 0.75, 2.05)
      const flames = [[5.5, 1.52, 0.62], [5.27, 1.58, 0.42], [5.72, 1.57, 0.46]].map(([x, z, s]) => {
        const m = new THREE.Mesh(sheet, pictures[0])
        m.position.set(x, 0.1, z)
        m.scale.setScalar(s)
        return m
      })
      group.add(bed, chair, light, ...flames)
      // Daylight slanting in from the east, down to the chest.
      for (const d of [0, 0.3, 0.6, 0.9]) group.add(kit.soft(shaft([[9.9, 2.05, 4.02 + d], [9.9, 1.25, 4.02 + d]], [[7.9, 0.03, 4.75 + d], [8.9, 0.03, 4.75 + d]], '#ffe9b8'), 0.13))
      return (_, clock) => {
        // The fire is never still, and the room's light goes with it.
        flames.forEach((f, i) => {
          f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]
          f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.14)
        })
        light.intensity = 15 + Math.sin(clock * 9.1) * 1.4 + Math.sin(clock * 14.7 + 1) * 1.1 + Math.sin(clock * 3.3) * 1.2
        cat.scale.set(1 + Math.sin(clock * 1.9) * 0.012, 1 + Math.sin(clock * 1.9) * 0.055, 1)
      }
    },
  }),
}
