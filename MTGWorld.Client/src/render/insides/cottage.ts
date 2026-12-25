import * as THREE from 'three'
import { armchairModel, catModel } from '../../art/cottage.ts'
import { HOBBY_ART } from '../../art/stores/hobbies.ts'
import { homeShell } from '../../art/stores/homes.ts'
import type { Area } from '../../world/area.ts'
import { cottageName } from '../../world/rooms/cottage.ts'
import { HOBBIES } from '../../world/rooms/hobbies.ts'
import { going, setUp } from '../parts.ts'
import { burning } from './fire.ts'
import { FurnishedRoom } from './furnished.ts'
import { type InsideKind, type Kit, shaft } from './inside.ts'

/** What moves by the hearth of any room that has one: the fire, the cat, if she is about, and the light they lie in. */
export function fireside(kit: Kit, area: Area): (sim: unknown, clock: number) => void {
  const { group } = kit, of = (piece: string) => area.sites.find(s => s.piece === piece), site = of('cat'), seat = of('armchair'), hearth = of('hearth')!, cat = new THREE.Group()
  if (site) {
    const { cushion, cat: body } = catModel(), bed = new THREE.Group()
    bed.position.set(site.x, 0, site.y)
    bed.scale.setScalar(1.15)
    kit.add(cushion, bed, site); kit.add(body, cat, site)
    cat.position.y = 0.06
    bed.add(cat); group.add(bed)
  }
  if (seat) {
    const chair = new THREE.Group()
    chair.position.set(seat.x, 0, seat.y)
    chair.rotation.y = -0.75
    chair.scale.setScalar(1.08)
    kit.add(armchairModel(), chair, seat); group.add(chair)
  }
  const light = new THREE.PointLight(0xff9a45, 16, 11, 1.5), { pictures, sheet } = burning(kit)
  light.position.set(hearth.x, 0.75, 2.05)
  const flames = [[0, 1.52, 0.62], [-0.23, 1.58, 0.42], [0.22, 1.57, 0.46]].map(([x, z, s]) => {
    const m = new THREE.Mesh(sheet, pictures[0])
    m.position.set(hearth.x + x, 0.1, z)
    m.scale.setScalar(s)
    return m
  })
  group.add(light, ...flames)
  return (_, clock) => {
    // The fire is never still, and the room's light goes with it.
    flames.forEach((f, i) => {
      f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]
      f.scale.y = f.scale.x * (1.05 + Math.sin(clock * 11 + i * 2) * 0.14)
    })
    light.intensity = 15 + Math.sin(clock * 9.1) * 1.4 + Math.sin(clock * 14.7 + 1) * 1.1 + Math.sin(clock * 3.3) * 1.2
    cat.scale.set(1 + Math.sin(clock * 1.9) * 0.012, 1 + Math.sin(clock * 1.9) * 0.055, 1)
  }
}

/** The cottages, with what moves in them, in the manner of their land. */
export const cottages: InsideKind[] = HOBBIES.map((_, n) => ({
  plan: cottageName(n),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: homeShell,
    without: ['cat', 'armchair'],
    more(kit) {
      // Daylight slanting in from the east, down to the chest.
      for (const d of [0, 0.3, 0.6, 0.9]) kit.group.add(kit.soft(shaft([[9.9, 2.05, 4.02 + d], [9.9, 1.25, 4.02 + d]], [[7.9, 0.03, 4.75 + d], [8.9, 0.03, 4.75 + d]], '#ffe9b8'), 0.13))
      const fire = fireside(kit, area), site = area.sites.find(s => s.piece === `hobby ${n}`)!, all = setUp(kit, HOBBY_ART[n].parts(), [site.x, 0, site.y], site)
      return (sim, clock) => { fire(sim, clock); going(all, clock) }
    },
  }),
}))
