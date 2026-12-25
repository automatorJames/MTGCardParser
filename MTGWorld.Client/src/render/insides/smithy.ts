import * as THREE from 'three'
import { SMITH_ART } from '../../art/stores/callings.ts'
import { homeShell } from '../../art/stores/homes.ts'
import { smithyName } from '../../world/rooms/smithy.ts'
import { INDOORS } from '../mood.ts'
import { going, setUp } from '../parts.ts'
import { burning } from './fire.ts'
import { FurnishedRoom } from './furnished.ts'
import type { InsideKind } from './inside.ts'

/** The smithy, whose fire breathes, with sparks going up from it now and then. */
export const smithies: InsideKind[] = SMITH_ART.map((work, n) => ({
  plan: smithyName(n),
  mood: () => ({ ...INDOORS, light: [255, 188, 130], sky: [170, 130, 130], bright: 0.5, mote: [255, 170, 80], moteFall: -0.3, motes: 0.7 }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: homeShell,
    more(kit, area) {
      const site = area.sites.find(s => s.piece === `work ${n}`)!, all = setUp(kit, work.parts(), [site.x, 0, site.y], site)
      const light = new THREE.PointLight(0xff8a3a, 20, 9, 1.4), { pictures, sheet } = burning(kit)
      light.position.set(3, 1.3, 2.3)
      const flames = [[2.95, 1.5, 0.42], [2.72, 1.56, 0.3], [3.22, 1.57, 0.32]].map(([x, z, s]) => { const m = new THREE.Mesh(sheet, pictures[0]); m.position.set(x, 0.86, z); m.scale.setScalar(s); return m })
      const spark = kit.keep(new THREE.PlaneGeometry(0.035, 0.035)), hot = kit.keep(new THREE.MeshBasicMaterial({ color: 0xffc04a })), sparks = Array.from({ length: 9 }, () => new THREE.Mesh(spark, hot))
      kit.group.add(light, ...flames, ...sparks)
      return (_, clock) => {
        going(all, clock)
        // The bellows: in and out, every four seconds or so.
        const breath = 0.5 + 0.5 * Math.sin(clock * 1.5)
        flames.forEach((f, i) => { f.material = pictures[Math.floor(clock * 9 + i * 1.7) % 3]; f.scale.y = f.scale.x * (0.8 + breath * 0.5 + Math.sin(clock * 11 + i * 2) * 0.12) })
        light.intensity = 15 + breath * 9 + Math.sin(clock * 9.1) * 1.4
        sparks.forEach((s, i) => { const t = (clock * (0.5 + i * 0.03) + i * 0.37) % 1; s.position.set(3 + Math.sin(i * 5 + t * 6) * 0.12 + (i / 9 - 0.5) * 0.5, 0.95 + t * 1.1, 1.75 + t * 0.35); s.visible = t < 0.55 + 0.1 * (i % 4) })
      }
    },
  }),
}))
