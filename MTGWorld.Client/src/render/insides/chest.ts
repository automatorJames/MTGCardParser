import * as THREE from 'three'
import { lidModel } from '../../art/cottage.ts'
import { hex, lit, Pixels } from '../../art/pixels.ts'
import { pieceArt } from '../../art/pieces/index.ts'
import type { Site } from '../../world/area.ts'
import { FLIGHT } from '../../world/sim/places.ts'
import { shining } from '../three.ts'
import { type Kit, pixelated, shaft } from './inside.ts'

/** A treasure chest, wherever it stands: its lid, and the card that rises out of it as it is opened and goes to the player, if there is one. */
export class Chest {
  /** All of it, for whoever has it hidden. */
  readonly all = new THREE.Group()
  private readonly lid = new THREE.Group()
  private readonly prize: THREE.Mesh
  private readonly glow: THREE.Mesh
  private readonly holds: boolean
  private opened: number | null = null
  /** How long it has stood open, in seconds. */
  private since = 0

  constructor(kit: Kit, site: Site, region: number, holds: boolean) {
    const { all } = this, box = new THREE.Group(), { at, model } = pieceArt('chest')
    this.holds = holds
    box.position.set(-at![0], 0, -at![1])
    kit.add(model(region, 0), box, site)
    this.lid.position.set(0, 0.47, -0.31)
    kit.add(lidModel(), this.lid, site)
    this.prize = new THREE.Mesh(kit.keep(new THREE.PlaneGeometry(0.3, 0.42)), kit.keep(shining(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(prize())), alphaTest: 0.5, side: THREE.DoubleSide }), 0.35)))
    this.glow = kit.soft(shaft([[-0.4, 0.42, 0], [0.4, 0.42, 0]], [[-0.7, 1.5, 0], [0.7, 1.5, 0]], '#ffce5a'), 0.5)
    all.position.set(site.x, 0, site.y)
    all.add(box, this.lid, this.prize, this.glow)
    kit.group.add(all)
  }

  /** to is where the player is. */
  frame(open: boolean, clock: number, dt: number, to: { x: number; y: number }) {
    // The lid is found as it was left, with nothing in the chest any more if that was open; otherwise it swings.
    if (this.opened === null) { this.opened = open ? 1 : 0; this.since = open ? Infinity : 0 }
    this.opened += ((open ? 1 : 0) - this.opened) * (1 - Math.exp(-dt * 9))
    this.since = open ? this.since + dt : 0
    this.lid.rotation.x = -1.85 * this.opened
    const s = this.since, up = ease((s - 0.15) / 0.65), go = ease((s - FLIGHT + 0.55) / 0.55), { prize, glow } = this
    prize.visible = glow.visible = this.holds && s > 0.15 && go < 1
    if (!prize.visible) return
    // It rises, hangs there for a moment to be seen, and flies to the player.
    const x = to.x - this.all.position.x, z = to.y - this.all.position.z
    prize.position.set(x * go, (0.3 + up * 1.05 + Math.sin(clock * 4) * 0.03 * up) * (1 - go) + 0.8 * go + Math.sin(go * Math.PI) * 0.45, 0.1 + (z - 0.1) * go)
    prize.scale.setScalar((0.6 + up * 1.1) * (1 - go * 0.65))
    prize.rotation.y = Math.sin(clock * 3) * 0.35 * (1 - go) + go * Math.PI * 2
    glow.scale.y = Math.max(0.001, up * (1 - go))
  }
}
const ease = (t: number) => { const k = Math.max(0, Math.min(1, t)); return k * k * (3 - 2 * k) }

/** The card in the chest. */
function prize(): Pixels {
  const p = new Pixels(15, 21)
  p.rect(0, 0, 15, 21, hex('#2a1c30')); p.rect(1, 1, 13, 19, hex('#f0c040')); p.rect(2, 2, 11, 17, hex('#fff0c0'))
  p.rect(3, 4, 9, 7, (_, y) => lit(hex('#5a8fd0'), 1.3 - (y - 4) * 0.07)); p.ellipse(7.5, 7, 2.2, 2.2, hex('#fff6cf')); p.poly([[3, 11], [6, 7.5], [8, 10], [10, 8], [12, 11]], hex('#4f8a4a'))
  p.rect(3, 13, 9, 1, hex('#8a6a45')); p.rect(3, 15, 7, 1, hex('#8a6a45')); p.rect(3, 17, 8, 1, hex('#8a6a45'))
  return p
}
