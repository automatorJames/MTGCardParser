import * as THREE from 'three'
import { lidModel } from '../../art/cottage.ts'
import { hex, lit, Pixels } from '../../art/pixels.ts'
import { pieceArt } from '../../art/pieces/index.ts'
import type { Site } from '../../world/area.ts'
import { shining } from '../three.ts'
import { type Kit, pixelated, shaft } from './inside.ts'

/** A treasure chest, wherever it stands: its lid, and the card that rises out of it, if there is one. */
export class Chest {
  /** All of it, for whoever has it hidden. */
  readonly all = new THREE.Group()
  private readonly lid = new THREE.Group()
  private readonly prize: THREE.Mesh
  private readonly glow: THREE.Mesh
  private readonly holds: boolean
  private opened: number | null = null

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

  frame(open: boolean, clock: number, dt: number) {
    // The lid is found as it was left, and otherwise swings.
    this.opened ??= open ? 1 : 0
    this.opened += ((open ? 1 : 0) - this.opened) * (1 - Math.exp(-dt * 9))
    const t = this.opened
    this.lid.rotation.x = -1.85 * t
    this.prize.visible = this.glow.visible = this.holds && t > 0.05
    this.prize.position.y = 0.32 + t * 0.62 + Math.sin(clock * 2.2) * 0.035 * t
    this.prize.rotation.y = Math.sin(clock * 1.5) * 0.7
    this.glow.scale.y = t
  }
}

/** The card in the chest. */
function prize(): Pixels {
  const p = new Pixels(15, 21)
  p.rect(0, 0, 15, 21, hex('#2a1c30')); p.rect(1, 1, 13, 19, hex('#f0c040')); p.rect(2, 2, 11, 17, hex('#fff0c0'))
  p.rect(3, 4, 9, 7, (_, y) => lit(hex('#5a8fd0'), 1.3 - (y - 4) * 0.07)); p.ellipse(7.5, 7, 2.2, 2.2, hex('#fff6cf')); p.poly([[3, 11], [6, 7.5], [8, 10], [10, 8], [12, 11]], hex('#4f8a4a'))
  p.rect(3, 13, 9, 1, hex('#8a6a45')); p.rect(3, 15, 7, 1, hex('#8a6a45')); p.rect(3, 17, 8, 1, hex('#8a6a45'))
  return p
}
