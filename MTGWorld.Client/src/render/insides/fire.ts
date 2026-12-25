import * as THREE from 'three'
import { hex, Pixels } from '../../art/pixels.ts'
import { shining } from '../three.ts'
import { type Kit, pixelated } from './inside.ts'

/** The three pictures a flame goes through, and the card it is drawn on, which stands on its bottom edge. */
export function burning(kit: Kit): { pictures: THREE.Material[]; sheet: THREE.BufferGeometry } {
  return {
    pictures: [0, 1, 2].map(i => kit.keep(shining(new THREE.MeshBasicMaterial({ map: kit.keep(pixelated(flame(i))), alphaTest: 0.5, side: THREE.DoubleSide }), 0.8))),
    sheet: kit.keep(new THREE.PlaneGeometry(1, 1).translate(0, 0.5, 0)),
  }
}

function flame(n: number): Pixels {
  const p = new Pixels(14, 18), lean = [-1, 1, 0][n]
  const tongue = (w: number, h: number, c: string) => p.poly([[7 - w, 18], [7 - w * 0.9, 18 - h * 0.4], [7 + lean, 18 - h], [7 + w * 0.8, 18 - h * 0.5], [7 + w, 18]], hex(c))
  tongue(6, 17, '#e8541f'); tongue(4.6, 12 + n, '#ff9a2e'); tongue(3, 8, '#ffd95a'); tongue(1.6, 4, '#fff6cf')
  return p
}
