import { gloom } from '../../world/day.ts'
import { type Critter, landAt, touchesOn } from '../../world/systems/touches.ts'
import { Flock } from '../flock.ts'
import type { Show } from './show.ts'

const GLOW = [255, 240, 140] as [number, number, number], STINGS = ['Ow!', 'Ouch!', 'Not the ear!', 'I’m sorry!']

/** The small ones that answer whoever goes through the land. */
export function touches(): Show {
  let flock: Flock | null = null
  const look = (c: Critter, t: number): string => {
    const go = c.doing === 'go', tick = (rate: number, n: number) => Math.floor(t * rate + c.v * 10) % n
    switch (c.look) {
      case 'butterfly': return `butterfly${Math.floor(c.v * 2.999)}/${[0, 1, 2, 1][tick(13, 4)]}`
      case 'firefly': return 'dot'
      case 'frog': return go && c.z > 0.03 ? 'frog/1' : 'frog/0'
      case 'crow': return go ? `crow/${2 + tick(9, 2)}` : `crow/${Math.sin(t * 1.4 + c.v * 30) > 0.45 ? 1 : 0}`
      case 'snail': return c.doing === 'in' ? 'snail/2' : `snail/${tick(1.4, 2)}`
      case 'leaf': return `leaf${Math.floor(c.v * 2.999)}/${tick(6, 2)}`
      case 'bee': return `bee/${tick(20, 2)}`
      case 'cricket': return c.z > 0.03 ? 'cricket/1' : 'cricket/0'
      case 'tenant': return `tenant/${tick(12, 2)}`
    }
  }
  return {
    name: 'touches',
    load(area, kit) { flock = area.region.length > 40000 ? new Flock(kit, 90, 60) : null },
    frame(sim, _kit, clock) {
      if (!flock) return
      if (sim.area === sim.world) for (const c of touchesOn(sim).all) {
        const ground = landAt(sim.area, c.x, c.y), left = Math.abs(c.vx) > 0.05 ? c.vx < 0 : c.v < 0.5, name = look(c, clock)
        if (c.look === 'firefly') { const on = Math.max(0, Math.sin(clock * 1.9 + c.v * 60)) ** 0.6 * Math.min(1, c.age, c.left * 1.5) * gloom(sim.hour); if (on > 0.08) flock.put('bead', c.x, ground + c.z, c.y, { size: 0.45 + on * 0.6, tint: GLOW, glow: 0.35 + on * 0.65, middle: true }); continue }
        const small = c.left < 0.4 && c.look !== 'frog' ? c.left / 0.4 : 1
        flock.put(name, c.x, ground + c.z, c.y, { left, size: small, roll: c.look === 'leaf' ? Math.sin(clock * 5 + c.v * 20) * 0.6 : 0 })
        if (c.look !== 'leaf') flock.shade('disc', c.x, ground, c.y, Math.max(0.08, 0.3 - c.z * 0.07), { size: (c.look === 'crow' || c.look === 'tenant' ? 0.5 : c.look === 'bee' ? 0.14 : 0.34) * small, wide: 1 })
      }
      flock.done()
    },
    happened(h, over) {
      if (h.kind === 'plip') { over.ripple(h.x, h.y, 0.6); over.burst(h.x, h.y, 5, [223, 242, 255], 0.9, 2.2, 4, 0.3) }
      if (h.kind === 'caw' && h.force < 0.2) over.cry('Caw!', h.x, h.y, { up: 1, size: 16, color: '#cfc6ee' })
      if (h.kind === 'sting') over.cry(STINGS[h.force], h.x, h.y, { up: 1.5, size: 20, color: '#ffe08a' })
    },
  }
}
