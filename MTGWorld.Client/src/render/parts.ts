import * as THREE from 'three'
import type { Part } from '../art/towns/kit.ts'
import type { Site } from '../world/area.ts'
import type { Kit } from './insides/inside.ts'

// Things made of parts that each go their own way (art/towns/kit.ts), as they are put up and kept going.

export interface Going { part: Part; group: THREE.Group }

/** Puts up all the parts of something about a spot. With a site, it can be pointed at as that. */
export function setUp(kit: Kit, parts: Part[], at: [number, number, number], site?: Site): Going[] {
  return parts.map(part => {
    const group = new THREE.Group(), root = new THREE.Group()
    root.position.set(...at)
    if (part.clear === undefined) kit.add(part.model, group, site)
    else {
      const glass = kit.keep(new THREE.MeshLambertMaterial({ color: 0xcfeef0, transparent: true, opacity: part.clear, depthWrite: false }))
      for (const { geometry } of part.model.build()) group.add(new THREE.Mesh(kit.keep(geometry), glass))
    }
    root.add(group)
    kit.group.add(root)
    return { part, group }
  })
}
/** Each part is told anew from the clock, from where it belongs. */
export function going(all: readonly Going[], clock: number) { for (const { part, group } of all) { group.position.set(...part.at); part.move(group, clock) } }
