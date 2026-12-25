import * as THREE from 'three'
import { hex, lit, mix, Pixels } from '../../art/pixels.ts'
import type { Maps } from '../../world/systems/maps.ts'
import { STEP } from '../../world/sim/types.ts'
import { type Kit, pixelated } from '../insides/inside.ts'
import type { Show } from './show.ts'

const SOIL = hex('#6b4a2c'), DARK = hex('#2c1c14')
/** Ground somebody has dug before, with a cross of twigs on it, and then the hole, deeper with every dig. */
function patch(dug: number): Pixels {
  const n = 30, p = new Pixels(n, n), rim = (x: number, y: number) => 11.5 + Math.sin(Math.atan2(y - 15, x - 15) * 5 + dug) * 1.4 + ((x * 7 + y * 13) % 5) * 0.35
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
    const d = Math.hypot(x - 14.5, y - 14.5), hole = dug * 3
    if (d > rim(x, y)) continue
    const speck = (x * 31 + y * 17 + x * y) % 7
    p.set(x, y, d < hole ? mix(DARK, SOIL, Math.max(0, d / hole - 0.55)) : d < hole + 2 && dug ? lit(SOIL, 1.35) : lit(SOIL, speck === 0 ? 1.22 : speck === 3 ? 0.8 : 1), dug ? 255 : 225)
  }
  if (!dug) for (const [i, j] of [[1, 1], [1, -1]]) for (let k = -6; k <= 6; k++) { p.rect(14 + k * i, 14 + k * j, 2, 2, k % 5 ? hex('#d8b98a') : hex('#a8845a')) }
  return p
}

/** Where a torn map leads, there is a patch of turned earth with a cross on it. */
export const maps = (): Show => {
  let laid = new Map<number, { mesh: THREE.Mesh; dug: number }>(), skins: THREE.Material[] = []
  return {
    name: 'maps',
    load(_, kit: Kit) { laid = new Map(); skins = [0, 1, 2, 3].map(dug => kit.keep(new THREE.MeshLambertMaterial({ map: kit.keep(pixelated(patch(dug))), transparent: true, depthWrite: false }))) },
    frame(sim, kit) {
      const maps = sim.systems.find(s => s.name === 'maps') as Maps | undefined
      if (!maps || sim.area !== sim.world) return
      for (const [id, at] of maps.at) {
        let one = laid.get(id)
        if (!one) {
          const mesh = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(1.7, 1.7).rotateX(-Math.PI / 2)), skins[0])
          mesh.receiveShadow = true
          mesh.position.set(at.x, sim.world.level[Math.floor(at.y) * sim.world.w + Math.floor(at.x)] * STEP + 0.03 - kit.group.position.y, at.y)
          kit.group.add(mesh)
          laid.set(id, (one = { mesh, dug: 0 }))
        }
        if (one.dug !== at.dug) one.mesh.material = skins[(one.dug = at.dug)]
      }
    },
    happened(h, over) {
      if (h.kind === 'dig') over.burst(h.x, h.y, 14, SOIL, 1.8, 3.4, 6)
      else if (h.kind === 'clunk') { over.burst(h.x, h.y, 26, SOIL, 2.4, 4.6, 7); over.burst(h.x, h.y, 14, hex('#ffe066'), 1.4, 5.5, 5); over.cry('Clunk!', h.x, h.y, { up: 1.4 }) }
    },
  }
}
