import * as THREE from 'three'
import { addBarrier } from '../art/barrier.ts'
import { GROUND_VARIANTS, groundColor, type Tile, tileOf, WATER } from '../art/ground.ts'
import { addHurdle, Model } from '../art/models.ts'
import { MOODS } from '../art/palette.ts'
import { lit, Pixels, type RGB } from '../art/pixels.ts'
import { type Area, floorAt, Ground, Hurdle, inside } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import { STEP } from '../world/sim.ts'
import { PX, type Skins } from './skins.ts'
import { upright, type Water } from './three.ts'

/** The ground is made in squares this many tiles wide, so that only those about the player need be made, and only those in view drawn. */
export const CHUNK = 48

/** The pictures of single tiles, by what they are of, each as its pixels in one number apiece. */
const tiles = new Map<number, Uint32Array>()
function tile(t: Tile): Uint32Array {
  const key = ((t.region * 16 + t.kind) * 16 + t.mask) * GROUND_VARIANTS + t.variant
  let c = tiles.get(key)
  if (!c) {
    const p = new Pixels(PX, PX)
    p.rect(0, 0, PX, PX, (x, y) => groundColor(t, (x + 0.5) / PX, (y + 0.5) / PX, x * 2, y * 2))
    tiles.set(key, (c = new Uint32Array(p.data.buffer)))
  }
  return c
}

/** Lets go of what a shape is made of once the graphics card has it, but for the places of its corners if it is to be pointed at. Should the card lose it, it has to be made anew (Diorama.anew). */
export function fleeting(g: THREE.BufferGeometry, pointed = false): THREE.BufferGeometry {
  g.computeBoundingSphere()
  for (const [name, a] of [...Object.entries(g.attributes), ...(g.index ? [['index', g.index]] : [])] as [string, THREE.BufferAttribute][]) if (!pointed || name !== 'position') a.onUpload(forget)
  return g
}
function forget(this: THREE.BufferAttribute) { this.array = this.array.slice(0, 0) }

/**
 * One square of the ground, by its corner: a picture, sixteen pixels to a tile, laid over stepped blocks, with the water in it. It is
 * made a row of tiles at a time, and yields after each, as all of it takes longer than a frame does.
 */
export function* terrain(a: Area, x0: number, y0: number, skins: Skins, water: Water | null): Generator<void, THREE.Mesh[]> {
  const w = Math.min(CHUNK, a.w - x0), h = Math.min(CHUNK, a.h - y0), wide = w * PX, made: THREE.Mesh[] = []
  const paint = new Uint32Array(wide * h * PX), bytes = new Uint8Array(paint.buffer)
  const pos = new Float32Array(w * h * 18), uv = new Float32Array(w * h * 12)
  let n = 0
  const cliff = new Model()
  for (let j = y0; j < y0 + h; j++) {
    for (let i = x0; i < x0 + w; i++) {
      const t = tileOf(a, i, j), from = tile(t), corner = (j - y0) * PX * wide + (i - x0) * PX
      for (let r = 0; r < PX; r++) for (let c = 0; c < PX; c++) paint[corner + r * wide + c] = from[r * PX + c]
      if (a.barrier && addBarrier(cliff, a, i, j)) continue
      if (t.kind === WATER) continue
      edges(corner, i, j)
      const hurdle = a.hurdle[j * a.w + i], bridge = t.kind === Ground.Bridge
      if (hurdle === Hurdle.Pit) { pit(cliff, i, j, bridge); continue }
      if (hurdle && hurdle !== Hurdle.Low) addHurdle(cliff, t.region, i, a.level[j * a.w + i] * STEP, j, hurdle === Hurdle.AlongX, hash2(i, j, 11))
      const lv = bridge ? 1 : a.level[j * a.w + i], y = lv * STEP
      for (const [u, v] of CORNERS) {
        pos[n * 3] = i + u; pos[n * 3 + 1] = y; pos[n * 3 + 2] = j + v
        uv[n * 2] = (i + u - x0) / w; uv[n * 2 + 1] = (j + v - y0) / h
        n++
      }
      const mood = MOODS[t.region], earth = bridge ? ([140, 100, 62] as RGB) : lit(mood.earth, 0.95 + hash2(i, j) * 0.12)
      const side = (di: number, dj: number, p: [number, number], q: [number, number]) => {
        const n = inside(a, i + di, j + dj) ? a.level[(j + dj) * a.w + i + di] : 0
        if (n >= lv) return
        const low = bridge ? y - 0.16 : n * STEP - (n === 0 ? 0.1 : 0)
        const lip = bridge ? y : y - 0.12
        cliff.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], lip, q[1]], [p[0], lip, p[1]], earth, bridge ? 'plain' : 'brick')
        if (!bridge) cliff.quad([p[0], lip, p[1]], [q[0], lip, q[1]], [q[0], y, q[1]], [p[0], y, p[1]], lit(mood.ground[0], 0.9), 'plain')
      }
      side(0, 1, [i, j + 1], [i + 1, j + 1])
      side(1, 0, [i + 1, j + 1], [i + 1, j])
      side(-1, 0, [i, j], [i, j + 1])
      side(0, -1, [i + 1, j], [i, j])
    }
    yield
  }
  const pond = water?.over(a, x0, y0, w, h)
  if (pond) { fleeting(pond.geometry); made.push(pond) }
  if (!n) return made
  const geo = new THREE.BufferGeometry()
  geo.setAttribute('position', new THREE.BufferAttribute(pos.slice(0, n * 3), 3))
  geo.setAttribute('normal', upright(n))
  geo.setAttribute('uv', new THREE.BufferAttribute(uv.slice(0, n * 2), 2))
  const top = new THREE.Mesh(fleeting(geo), ground(bytes, wide, h * PX))
  top.receiveShadow = true
  top.userData.painted = true
  made.push(top)
  yield
  for (const p of cliff.build()) {
    const m = new THREE.Mesh(fleeting(p.geometry), skins[p.skin])
    m.receiveShadow = m.castShadow = true
    made.push(m)
  }
  return made

  /** Marks where the ground rises, which must be plain to see from every side, as the face itself is hidden from most: a dark rim with light behind it along the top, and shade at the foot. */
  function edges(corner: number, i: number, j: number) {
    const here = floorAt(a, i, j)
    for (const [di, dj] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const there = floorAt(a, i + di, j + dj)
      if (there === here || there === 0) continue
      const strip = (from: number, thick: number, ink: RGB, alpha: number) => {
        for (let d = from; d < from + thick; d++) for (let s = 0; s < PX; s++) {
          const x = di > 0 ? PX - 1 - d : di ? d : s, y = dj > 0 ? PX - 1 - d : dj ? d : s, k = (corner + y * wide + x) * 4
          for (let c = 0; c < 3; c++) bytes[k + c] = Math.round(ink[c] * alpha + bytes[k + c] * (1 - alpha))
        }
      }
      if (there < here) { strip(0, 1, [24, 14, 30], 0.75); strip(1, 1, [255, 250, 215], 0.45) }
      else { strip(0, 2, [18, 10, 28], 0.5); strip(2, 2, [18, 10, 28], 0.22) }
    }
  }

  /** A hole: a crack in the ground with its walls and a dark floor, or the stubs of the planks gone from a bridge. */
  function pit(m: Model, i: number, j: number, bridge: boolean) {
    const k = j * a.w + i
    if (bridge) {
      const alongX = a.ground[k - 1] !== Ground.Natural && a.level[k - a.w] === 0, wood: RGB = [128, 90, 54]
      for (const e of [0, 1]) for (let n = 0; n < 4; n++) {
        const l = 0.06 + hash2(k, n + e * 9) * 0.16, s = 0.08 + n * 0.22, from = e ? 1 - l : 0
        if (alongX) m.box(i + from, STEP - 0.08, j + s, l, 0.07, 0.16, wood)
        else m.box(i + s, STEP - 0.08, j + from, 0.16, 0.07, l, wood)
      }
      return
    }
    const y = a.level[k] * STEP, low = y - 1.3, mood = MOODS[a.region[k]]
    const open = (u: number, v: number) => inside(a, i + u, j + v) && a.hurdle[(j + v) * a.w + i + u] === Hurdle.Pit
    const wall = (p: [number, number], q: [number, number]) => {
      m.quad([p[0], low, p[1]], [q[0], low, q[1]], [q[0], y - 0.45, q[1]], [p[0], y - 0.45, p[1]], lit(mood.earth, 0.32), 'brick')
      m.quad([p[0], y - 0.45, p[1]], [q[0], y - 0.45, q[1]], [q[0], y, q[1]], [p[0], y, p[1]], lit(mood.earth, 0.75), 'brick')
    }
    if (!open(0, -1)) wall([i, j], [i + 1, j])
    if (!open(0, 1)) wall([i + 1, j + 1], [i, j + 1])
    if (!open(-1, 0)) wall([i, j + 1], [i, j])
    if (!open(1, 0)) wall([i + 1, j], [i + 1, j + 1])
    m.quad([i, low, j + 1], [i + 1, low, j + 1], [i + 1, low, j], [i, low, j], a.region[k] === 3 ? [214, 84, 30] : [18, 12, 24], a.region[k] === 3 ? 'glow' : 'plain')
  }
}

const CORNERS = [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]

/** The painted ground, whose pixels go once they are on the graphics card. It is made out here so that nothing in it holds on to what it was made from. */
function ground(bytes: Uint8Array<ArrayBuffer>, w: number, h: number): THREE.Material {
  const map = new THREE.DataTexture(bytes, w, h), stuff = new THREE.MeshLambertMaterial({ map })
  map.colorSpace = THREE.SRGBColorSpace
  map.minFilter = THREE.LinearMipmapLinearFilter
  map.generateMipmaps = true
  map.anisotropy = 8
  map.needsUpdate = true
  map.onUpdate = () => { (map.image as { data: unknown }).data = null }
  stuff.addEventListener('dispose', () => map.dispose())
  return stuff
}
