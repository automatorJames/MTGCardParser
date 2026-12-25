import * as THREE from 'three'
import { chimneysOf } from '../../art/houses/index.ts'
import type { Show } from './show.ts'

/** How many puffs there are to a chimney, how long one lasts, and how high it gets. */
const PUFFS = { each: 5, last: 5.5, rise: 1.9 }

/** Smoke from the chimneys of a town: all of it is one thing to draw. */
export const chimneys = (): Show => {
  let puffs: THREE.InstancedMesh | null = null, from: ReturnType<typeof chimneysOf> = []
  const at = new THREE.Matrix4(), turn = new THREE.Quaternion(), way = new THREE.Vector3(1, 2, 0.5).normalize(), size = new THREE.Vector3(), spot = new THREE.Vector3()
  return {
    name: 'chimneys',
    load() { puffs = null; from = [] },
    frame(sim, kit, clock) {
      if (!puffs) {
        // Not as one comes in: the houses are put up after that.
        from = sim.area.kind === 'town' ? chimneysOf(sim.area) : []
        if (!from.length) return
        // The same stuff as other solid things are of.
        const ball = new THREE.IcosahedronGeometry(1, 0), n = ball.getAttribute('position').count
        ball.setAttribute('color', new THREE.Float32BufferAttribute(new Float32Array(n * 3).fill(0.78), 3))
        puffs = kit.many(ball, from.length * PUFFS.each)
      }
      from.forEach((c, i) => {
        for (let k = 0; k < PUFFS.each; k++) {
          const t = (clock / PUFFS.last + k / PUFFS.each + i * 0.37) % 1, s = 0.17 * Math.min(1, t * 6) * (1 + t * 0.9) * Math.min(1, (1 - t) * 2.2)
          spot.set(c.x + t * t * 0.9 + Math.sin(clock * 0.9 + k * 2 + i) * 0.07 * t, c.up + t * PUFFS.rise - kit.group.position.y, c.y)
          puffs!.setMatrixAt(i * PUFFS.each + k, at.compose(spot, turn.setFromAxisAngle(way, t * 2 + k), size.setScalar(s)))
        }
      })
      puffs.instanceMatrix.needsUpdate = true
    },
  }
}
