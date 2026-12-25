import * as THREE from 'three'
import { hex } from '../../art/pixels.ts'
import { lidModel } from '../../art/hill.ts'
import { groundAt, type Site } from '../../world/area.ts'
import { OPENS } from '../../world/dungeons/hive.ts'
import { STEP } from '../../world/sim/types.ts'
import type { Hill } from '../../world/systems/hive.ts'
import type { Show } from './show.ts'

/** The lid of the hive, which breathes until it comes off; and those in it, who feel what one of them does. */
export function hive(): Show {
  let lid: THREE.Group | null = null, site: Site | undefined, knocked = -9, now = 0, puff = 0
  return {
    name: 'hive',
    load(area, kit) {
      lid = null
      site = area.kind === 'world' ? area.sites.find(s => s.kind === 'hive') : undefined
      if (!site) return
      lid = new THREE.Group()
      kit.add(lidModel(), lid)
      kit.group.add(lid)
    },
    frame(sim, kit, clock) {
      now = clock
      if (!lid || !site) return
      lid.visible = Math.hypot(site.x - sim.player.x, site.y - sim.player.y) < 40
      const base = groundAt(sim.world, site.x, site.y) * STEP - kit.group.position.y, open = sim.released >= OPENS, { since } = sim.system<Hill>('hive'), t = open ? Math.min(1, Math.max(0, since - 0.4) / 0.9) : 0, jolt = Math.max(0, 1 - (clock - knocked) * 2.2)
      // Off with a hop, and against the side of the hill.
      lid.position.set(site.x + t * 1.75, base + 1.98 + (open ? Math.sin(t * Math.PI) * 1.1 - t * 1.55 : Math.max(0, Math.sin(clock * 1.7)) * 0.07 + Math.abs(Math.sin(clock * 26)) * jolt * 0.1), site.y + t * 1.05)
      lid.rotation.set(t * 0.35, t * 5, -t * 1.05)
    },
    lamps(sim) { return site && sim.released >= OPENS ? [{ x: site.ex, y: site.ey - 0.3 }] : [] },
    happened(h, over) {
      if (h.kind === 'lid') { knocked = now; over.burst(h.x, h.y, 14, hex('#ffcf70'), 1.6, 3.2, 5, 2) }
      if (h.kind === 'ow') over.cry('ow', h.x, h.y, { up: 1.3, size: 18, color: '#ffd9a0' })
      if (h.kind === 'settle') over.burst(h.x, h.y, 6, hex('#e8b48a'), 1.2, 0.8, 4)
      if (h.kind.startsWith('bud')) over.burst(h.x, h.y, 10, hex(['#ff8a5a', '#8ad0ff', '#ffe27a'][+h.kind[3]] ?? '#ffffff'), 1.6, 2.6, 5, 0.9)
    },
    overlay(sim, over, _, dt) {
      if (!site || sim.area !== sim.world || (puff -= dt) > 0 || Math.hypot(site.x - sim.player.x, site.y - sim.player.y) > 16) return
      puff = 0.35
      if (sim.released >= OPENS) over.burst(site.x, site.y, 1, hex('#ffcf70'), 0.4, 2.2, 4, 2)
    },
  }
}
