import * as THREE from 'three'
import { armchairModel, catModel } from '../../art/cottage.ts'
import { dwellingShell, movingOf, OWN_WALLS } from '../../art/stores/dwellings.ts'
import { homeShell } from '../../art/stores/homes.ts'
import type { Area } from '../../world/area.ts'
import { cottageName, DWELLINGS } from '../../world/rooms/dwellings.ts'
import { INDOORS } from '../mood.ts'
import { going, setUp } from '../parts.ts'
import { burning } from './fire.ts'
import { FurnishedRoom } from './furnished.ts'
import type { InsideKind, Kit } from './inside.ts'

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
    chair.rotation.y = -0.3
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

/** What light the cottages have that isn't that of any room: a glasshouse's, a cellar's, a night's. */
const MOODS: Record<number, Partial<typeof INDOORS>> = {
  1: { light: [240, 255, 214], sky: [190, 226, 180], bright: 1.05, mote: [220, 255, 170], motes: 0.8 }, 2: { light: [255, 250, 232], sky: [190, 216, 236], bright: 1.05 }, 3: { light: [226, 246, 255], sky: [160, 206, 224] },
  6: { light: [255, 196, 140], sky: [120, 100, 116], bright: 0.5 }, 8: { light: [255, 206, 170], sky: [150, 104, 124], bright: 0.55 }, 10: { light: [170, 190, 255], sky: [104, 116, 190], bright: 0.6, mote: [255, 240, 170], motes: 0.9 }, 12: { light: [255, 255, 255], sky: [214, 220, 232], bright: 1.05 },
}

/** The cottages, each with walls of its own but the last, which goes by its land, and with whatever moves in it. */
export const cottages: InsideKind[] = DWELLINGS.map(({ furniture }, n) => ({
  plan: cottageName(n),
  mood: () => ({ ...INDOORS, ...MOODS[n] }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: n < OWN_WALLS ? (region, w, h, seed) => dwellingShell(n, region, w, h, seed) : homeShell,
    without: ['cat', 'armchair'],
    more(kit) {
      const fire = area.sites.some(s => s.piece === 'hearth') ? fireside(kit, area) : null
      const all = furniture.flatMap(({ piece, at: [x, y] }, id) => setUp(kit, movingOf(piece), [x, 0, y], area.sites.find(s => s.id === id && s.piece === piece)))
      return (sim, clock) => { fire?.(sim, clock); going(all, clock) }
    },
  }),
}))
