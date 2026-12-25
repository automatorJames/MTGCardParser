import * as THREE from 'three'
import type { Skin } from '../art/models.ts'
import { Pixels, type RGB } from '../art/pixels.ts'
import { hash2 } from '../world/rng.ts'
import { shining } from './three.ts'

// Pictures as textures, and what solid things are covered with.

/** How many pixels of the art there are to a tile. */
export const PX = 16

export const texture = (c: HTMLCanvasElement, repeat = false) => {
  const t = new THREE.CanvasTexture(c)
  t.colorSpace = THREE.SRGBColorSpace
  t.magFilter = THREE.NearestFilter
  t.minFilter = THREE.LinearMipmapLinearFilter
  t.anisotropy = 8
  if (repeat) t.wrapS = t.wrapT = THREE.RepeatWrapping
  return t
}

/** A pale pattern of pixels that a building's own colors show through. */
function skinTexture(skin: Skin): THREE.Texture {
  const p = new Pixels(PX, PX)
  p.rect(0, 0, PX, PX, (x, y) => {
    const n = hash2(x, y, 9), g = (v: number): RGB => [v, v, v]
    if (skin === 'brick') return y % 4 === 3 || (x + (Math.floor(y / 4) % 2) * 4) % 8 === 7 ? g(196) : g(n > 0.85 ? 255 : 240)
    if (skin === 'roof') return y % 4 === 3 ? g(176) : (x + (Math.floor(y / 4) % 2) * 2) % 4 === 3 ? g(208) : g(n > 0.8 ? 255 : 238)
    return n > 0.92 ? g(222) : n < 0.06 ? g(255) : g(243)
  })
  return texture(p.canvas(), true)
}

export type Skins = Record<Skin, THREE.Material>
export const makeSkins = (): Skins => ({
  plain: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('plain') }),
  brick: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('brick') }),
  roof: new THREE.MeshLambertMaterial({ vertexColors: true, map: skinTexture('roof') }),
  glow: shining(new THREE.MeshBasicMaterial({ vertexColors: true })),
})
