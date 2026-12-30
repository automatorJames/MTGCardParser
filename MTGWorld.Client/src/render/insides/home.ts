import * as THREE from 'three'
import { hovelShell } from '../../art/pieces/hovel.ts'
import { Model } from '../../art/models.ts'
import { hex } from '../../art/pixels.ts'
import { INDOORS } from '../mood.ts'
import { FurnishedRoom } from './furnished.ts'
import type { InsideKind } from './inside.ts'

/** How long a drop takes to gather under the roof, and to fall. */
const DROP = { every: 2.1, falls: 0.55, from: 2.4, to: 0.26 }

/** The room of the player's parents: little light, and a roof that leaks into a bucket. */
export const home: InsideKind = {
  plan: 'home',
  mood: () => ({ ...INDOORS, light: [255, 206, 150], sky: [150, 130, 140], bright: 0.46, motes: 0.5 }),
  make: (area, skins) => new FurnishedRoom(area, skins, {
    shell: hovelShell,
    more(kit) {
      const bucket = area.sites.find(s => s.piece === 'leak')!, drop = new THREE.Group(), body = new Model(), ring = new THREE.Mesh(kit.keep(new THREE.RingGeometry(0.8, 1, 16)), kit.keep(new THREE.MeshBasicMaterial({ color: 0xcfe8f0, transparent: true, depthWrite: false })))
      body.tube([0, 0, 0], [0, 0.09, 0], 0.035, 0.004, 6, hex('#a8d0e0'))
      kit.add(body, drop)
      ring.rotation.x = -Math.PI / 2
      ring.position.set(bucket.x, DROP.to, bucket.y)
      kit.group.add(drop, ring)
      return (_, clock) => {
        const t = clock % DROP.every, f = (t - (DROP.every - DROP.falls)) / DROP.falls
        drop.position.set(bucket.x, f > 0 ? DROP.from + (DROP.to - DROP.from) * f * f : DROP.from, bucket.y)
        drop.scale.setScalar(f > 0 ? 1 : 0.3 + (0.7 * t) / (DROP.every - DROP.falls))
        const after = Math.min(1, t / 0.5)
        ring.scale.setScalar(0.03 + after * 0.16)
        ring.material.opacity = (1 - after) * 0.6
      }
    },
  }),
}
