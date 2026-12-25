import * as THREE from 'three'
import { addBarrier } from '../art/barrier.ts'
import { groundColor, type Tile, tileOf, WATER } from '../art/ground.ts'
import { addHurdle, Model } from '../art/models.ts'
import { MOODS } from '../art/palette.ts'
import { lit, Pixels, type RGB } from '../art/pixels.ts'
import { type Area, floorAt, Ground, Hurdle, inside } from '../world/area.ts'
import { hash2 } from '../world/rng.ts'
import { STEP } from '../world/sim.ts'
import { PX, type Skins, texture } from './skins.ts'

/** The ground is made in squares this many tiles wide, so that only those in view need be drawn. */
export const CHUNK = 48

/** The ground as pictures, sixteen pixels to a tile, laid over stepped blocks. With only, just the square with that corner. Each mesh knows by userData.square of which it is. */
export function terrain(a: Area, ground: THREE.Group, cliffs: THREE.BufferGeometry[], skins: Skins, only?: string) {
  const done = new Map<string, HTMLCanvasElement>()
  const tile = (t: Tile) => {
    const key = `${t.region}/${t.kind}/${t.mask}/${t.variant}`
    let c = done.get(key)
    if (!c) {
      const p = new Pixels(PX, PX)
      p.rect(0, 0, PX, PX, (x, y) => groundColor(t, (x + 0.5) / PX, (y + 0.5) / PX, x * 2, y * 2))
      done.set(key, (c = p.canvas()))
    }
    return c
  }
  for (let y = 0; y < a.h; y += CHUNK) for (let x = 0; x < a.w; x += CHUNK) if (!only || only === `${x},${y}`) chunk(x, y, Math.min(CHUNK, a.w - x), Math.min(CHUNK, a.h - y))

  function chunk(x0: number, y0: number, w: number, h: number) {
    const canvas = document.createElement('canvas')
    canvas.width = w * PX
    canvas.height = h * PX
    const g = canvas.getContext('2d')!
    g.translate(-x0 * PX, -y0 * PX)
    const pos: number[] = [], nor: number[] = [], uv: number[] = []
    const cliff = new Model()
    for (let j = y0; j < y0 + h; j++)
      for (let i = x0; i < x0 + w; i++) {
        const t = tileOf(a, i, j)
        g.drawImage(tile(t), i * PX, j * PX)
        if (a.barrier && addBarrier(cliff, a, i, j)) continue
        if (t.kind === WATER) continue
        edges(g, i, j)
        const hurdle = a.hurdle[j * a.w + i], bridge = t.kind === Ground.Bridge
        if (hurdle === Hurdle.Pit) { pit(cliff, i, j, bridge); continue }
        if (hurdle && hurdle !== Hurdle.Low) addHurdle(cliff, t.region, i, a.level[j * a.w + i] * STEP, j, hurdle === Hurdle.AlongX, hash2(i, j, 11))
        const lv = bridge ? 1 : a.level[j * a.w + i], y = lv * STEP
        for (const [u, v] of [[0, 0], [0, 1], [1, 1], [0, 0], [1, 1], [1, 0]]) {
          pos.push(i + u, y, j + v); nor.push(0, 1, 0); uv.push((i + u - x0) / w, 1 - (j + v - y0) / h)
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
    if (!pos.length) return
    const geo = new THREE.BufferGeometry()
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
    geo.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3))
    geo.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2))
    const map = texture(canvas)
    const material = new THREE.MeshLambertMaterial({ map })
    material.addEventListener('dispose', () => map.dispose())
    const top = new THREE.Mesh(geo, material)
    top.receiveShadow = true
    top.userData.square = `${x0},${y0}`
    ground.add(top)
    for (const p of cliff.build()) {
      const m = new THREE.Mesh(p.geometry, skins[p.skin])
      m.receiveShadow = m.castShadow = true
      ground.add(m)
      m.userData.shared = true
      m.userData.square = `${x0},${y0}`
      cliffs.push(p.geometry)
    }
  }

  /** Marks where the ground rises, which must be plain to see from every side, as the face itself is hidden from most: a dark rim with light behind it along the top, and shade at the foot. */
  function edges(g: CanvasRenderingContext2D, i: number, j: number) {
    const here = floorAt(a, i, j)
    for (const [di, dj] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const there = floorAt(a, i + di, j + dj)
      if (there === here || there === 0) continue
      const strip = (from: number, wide: number, ink: string) => {
        g.fillStyle = ink
        const at = (d: number) => (d > 0 ? PX - from - wide : from)
        g.fillRect(i * PX + (di ? at(di) : 0), j * PX + (dj ? at(dj) : 0), di ? wide : PX, dj ? wide : PX)
      }
      if (there < here) { strip(0, 1, 'rgba(24,14,30,.75)'); strip(1, 1, 'rgba(255,250,215,.45)') }
      else { strip(0, 2, 'rgba(18,10,28,.5)'); strip(2, 2, 'rgba(18,10,28,.22)') }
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
