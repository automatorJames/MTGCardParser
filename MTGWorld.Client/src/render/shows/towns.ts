import * as THREE from 'three'
import { boastParts, overhead, type Part } from '../../art/towns/boasts.ts'
import { STEP } from '../../world/sim.ts'
import { PLANS } from '../../world/towns/plans.ts'
import type { Show } from './show.ts'

/** What moves in the middle of a town, and over its streets (art/towns/boasts.ts). */
export function towns(): Show {
  let all: { part: Part; group: THREE.Group }[] = []
  return {
    name: 'towns',
    load(area, kit) {
      all = []
      const site = area.kind === 'town' && area.sites.find(s => s.piece === 'boast')
      if (!site) return
      const put = (parts: Part[], x: number, y: number, own: boolean) => {
        for (const part of parts) {
          const group = new THREE.Group(), root = new THREE.Group()
          root.position.set(x, STEP, y)
          if (part.clear === undefined) kit.add(part.model, group, own ? site : undefined)
          else {
            const glass = kit.keep(new THREE.MeshLambertMaterial({ color: 0xcfeef0, transparent: true, opacity: part.clear, depthWrite: false }))
            for (const { geometry } of part.model.build()) group.add(new THREE.Mesh(kit.keep(geometry), glass))
          }
          root.add(group)
          kit.group.add(root)
          all.push({ part, group })
        }
      }
      put(boastParts(site.region, site.which!), site.x, site.y, true)
      put(overhead(site.region, area.w, site.which! % 2 === 1, PLANS[site.region].off ?? 0), 0, 0, false)
    },
    frame(_, __, clock) {
      for (const { part, group } of all) { group.position.set(...part.at); part.move(group, clock) }
    },
  }
}
