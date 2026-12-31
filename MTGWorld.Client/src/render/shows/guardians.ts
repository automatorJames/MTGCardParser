import * as THREE from 'three'
import { hex, type RGB } from '../../art/pixels.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { SET_NAMES } from '../../world/mobs.ts'
import { type Sim, STEP } from '../../world/sim.ts'
import { FALL, guardiansOf } from '../../world/systems/guardians.ts'
import type { Kit } from '../insides/inside.ts'
import type { Show } from './show.ts'

const DUST: RGB = [255, 246, 225], GOLD = hex('#ffe08a'), WHITE: RGB = [255, 255, 255]
/** What a lodger leaves in the air: feathers and sunlight, water, what was in the spoon, steam, chips, and works. */
const LEFT: Record<string, [RGB, RGB]> = { vesper: [hex('#a67c54'), hex('#ffd65a')], ninth: [hex('#a9d4f0'), hex('#5a63c4')], lint: [hex('#2b2530'), hex('#62c24a')], temper: [WHITE, hex('#d9d2dc')], gnaw: [hex('#f0d29a'), hex('#a8703c')], cuckoo: [hex('#d9a43c'), hex('#dfe6f0')] }

/** The fall of a guardian, as far as it is light and dust; and the posters by the card shops. */
export function guardians(): Show {
  let beams: THREE.Mesh[] = [], told = -1, hung: THREE.Mesh | null = null
  return {
    name: 'guardians',
    load() { beams = []; told = -1; hung = null },

    frame(sim, kit, clock) {
      const f = guardiansOf(sim).fall
      if (f?.site && !beams.length) beams = light(kit, f.site.x, f.site.y, COLOR_ACCENT[f.guardian.colors[0] ?? 8])
      if (!f && beams.length) { for (const b of beams) kit.group.remove(b); beams = [] }
      if (f?.site) {
        // It breaks through as the bars go down, and is gone again by the time one walks on.
        const on = Math.max(0, Math.min(1, (f.t - FALL.open - 0.3) / 1.4, (FALL.over - 0.6 - f.t) / 2))
        beams.forEach((b, i) => { b.visible = on > 0; (b.material as THREE.MeshBasicMaterial).opacity = on * (0.62 + 0.18 * Math.sin(clock * 1.7 + i * 2.1)) })
      }
      const poster = sim.area.kind === 'town' && sim.area.sites.find(s => s.name === 'Poster')
      if (poster && told !== sim.released) {
        told = sim.released
        if (hung) kit.group.remove(hung)
        hung = sheet(kit, sim)
        hung.position.set(poster.x, STEP + 0.93, poster.y - 0.04)
        kit.group.add(hung)
      }
    },

    happened(h, over, sim) {
      const f = guardiansOf(sim).fall, own = f && hex(COLOR_ACCENT[f.guardian.colors[0] ?? 8]), other = f && hex(COLOR_ACCENT[f.guardian.colors[1] ?? f.guardian.colors[0] ?? 8])
      if (h.kind === 'oyez') over.cry('Oyez! Oyez!', h.x, h.y, { up: 2.1, size: 21 })
      if (!f || !own || !other) return
      const { x, y } = f.site ?? f.who, half = f.site ? f.site.pass!.half + 0.5 : 2
      if (h.kind === 'felled') { over.burst(h.x, h.y, 26, GOLD, 4.5, 4.5, 7, 1.4); over.burst(h.x, h.y, 20, DUST, 3, 1.5, 8) }
      // In a cloud from top to toe, so that one looks for them in it and they aren't there.
      if (h.kind === 'triumph' && f.guardian.home === 'lodging') for (const u of [-0.9, 0, 0.9]) for (const up of [0.3, 1, 1.7, 2.4]) for (const [i, c] of [...(LEFT[f.guardian.key] ?? [own, other]), GOLD].entries()) over.burst(h.x + u + Math.sin(up * 5 + u) * 0.35, h.y + 0.1, i < 2 ? 11 : 2, c, 2.6 - i * 0.6, 1.2 + i * 0.6, i < 2 ? 18 - i * 6 : 7, up)
      if (h.kind === 'rumble') for (let u = -half; u <= half; u += 0.5) over.burst(x + u, y + 0.3, 4, DUST, 0.7, 0.8, 6, f.site ? 2.4 : 0.2)
      if (h.kind === 'gate') for (let u = -half; u <= half; u += 0.4) { over.burst(x + u, y + 0.4, 9, DUST, 1.8, 2.2, 9); over.burst(x + u, y + 0.4, 3, GOLD, 1.2, 4.5, 5) }
      if (h.kind === 'unveil') for (const c of [own, other, GOLD, WHITE]) { over.burst(x - half, y, 26, c, 3.4, 9, 7, 1.5); over.burst(x + half, y, 26, c, 3.4, 9, 7, 1.5) }
    },
  }
}

/** Light that comes through a gate from beyond it, in a few sheets. */
function light(kit: Kit, x: number, y: number, color: string): THREE.Mesh[] {
  return [[-1.1, '#fff2c8'], [-0.4, color], [0.3, '#fff2c8'], [1, color]].map(([u, c], i) => {
    const m = kit.soft(ray(x + (u as number), y - 1.2, x + (u as number) * 2.6, y + 5, c as string), 0)
    m.renderOrder = 5 + i
    kit.group.add(m)
    return m
  })
}

/** One of them: bright down the middle, and nothing at its edges, its top and its foot. */
function ray(x0: number, z0: number, x1: number, z1: number, color: string): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry(), c = new THREE.Color(color), pos: number[] = [], col: number[] = [], index: number[] = []
  for (const [i, [t, bright]] of [[-0.15, 0], [0.3, 1], [0.7, 0.5], [1, 0]].entries()) for (const s of [-1, 0, 1]) {
    const on = s ? 0 : bright
    pos.push(x0 + (x1 - x0) * t + s * (0.5 + t), 6 + (STEP - 6) * t, z0 + (z1 - z0) * t)
    col.push(c.r * on, c.g * on, c.b * on)
    if (i < 3 && s < 1) { const k = i * 3 + s + 1; index.push(k, k + 1, k + 4, k, k + 4, k + 3) }
  }
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
  g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3))
  g.setIndex(index)
  return g
}

/** What hangs by the shop: the name of the set and a picture that will do for any of them. */
function sheet(kit: Kit, sim: Sim): THREE.Mesh {
  const c = document.createElement('canvas'), W = (c.width = 72), H = (c.height = 96), g = c.getContext('2d')!, name = SET_NAMES[sim.released].toUpperCase(), hue = COLOR_ACCENT[sim.released % 5]
  g.fillStyle = '#f4e6c2'; g.fillRect(0, 0, W, H)
  g.fillStyle = '#8f2f33'; g.fillRect(3, 3, W - 6, 19); g.fillRect(3, H - 17, W - 6, 14)
  g.fillStyle = '#fff3cf'; g.textAlign = 'center'; g.font = '700 14px Georgia, serif'; g.fillText('NEW!', W / 2, 17)
  // Three cards in a fan.
  for (const [i, col] of [[-1, '#5a4a8a'], [1, '#3f7d5a'], [0, hue]] as const) {
    g.save(); g.translate(W / 2 + i * 13, 50 + Math.abs(i) * 3); g.rotate(i * 0.3)
    g.fillStyle = '#2a1f33'; g.fillRect(-10, -16, 20, 30); g.fillStyle = col; g.fillRect(-8, -14, 16, 26); g.fillStyle = '#fff6dc'; g.fillRect(-6, -12, 12, 10)
    g.restore()
  }
  g.fillStyle = '#fff3cf'
  let size = 11
  do g.font = `700 ${size}px Georgia, serif`; while (g.measureText(name).width > W - 9 && --size > 5)
  g.fillText(name, W / 2, H - 7)
  const map = kit.keep(new THREE.CanvasTexture(c))
  map.magFilter = THREE.NearestFilter; map.colorSpace = THREE.SRGBColorSpace
  return new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(0.75, 1)), kit.keep(new THREE.MeshLambertMaterial({ map })))
}
