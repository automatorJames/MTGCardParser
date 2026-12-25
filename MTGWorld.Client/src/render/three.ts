import * as THREE from 'three'
import { type Area, inside } from '../world/area.ts'
import type { RGB } from '../art/pixels.ts'
import { MOODS } from '../art/palette.ts'
import type { Point } from '../world/path.ts'
import type { MoodBlend } from './mood.ts'

// Water, light and the camera's sums.

export const color = (c: RGB) => new THREE.Color().setRGB(Math.min(1, c[0] / 255), Math.min(1, c[1] / 255), Math.min(1, c[2] / 255), THREE.SRGBColorSpace)

/**
 * Marks a solid material as a light. A solid thing has no use for its alpha, so there it says how much the bloom should
 * leave it alone: 1 for everything ordinary, however brightly lit, and less for what shines of itself.
 */
export function shining<T extends THREE.Material>(m: T, amount = 1, person = false): T {
  m.onBeforeCompile = s => {
    // A person is lit the same way up whether standing, reeling or flat on their face.
    if (person) s.vertexShader = s.vertexShader.replace('#include <defaultnormal_vertex>', 'vec3 transformedNormal = (viewMatrix * vec4(0.0, 0.86, 0.5, 0.0)).xyz;')
    // A number of its own and not one written into the shader, or each new amount would have to be compiled, which can be felt.
    s.uniforms.uDull = { value: 1 - amount }
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nuniform float uDull;').replace('#include <dithering_fragment>', '#include <dithering_fragment>\n  gl_FragColor.a = uDull;')
  }
  m.customProgramCacheKey = () => `shining${person}`
  return m
}

/** Which way every card turns to cast its shadow: square to the light, or it would cast none with the light at its edge. */
export const cardTurn = { value: new THREE.Vector2(1, 0) }

/** What a card casts its shadow with. Each picture needs one of its own. */
export function cardShade(): THREE.Material {
  const m = new THREE.MeshDepthMaterial({ alphaTest: 0.5 })
  m.onBeforeCompile = s => {
    s.uniforms.uTurn = cardTurn
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nuniform vec2 uTurn;').replace('#include <project_vertex>', `
      vec4 stood = vec4(transformed, 1.0), foot = vec4(0.0, 0.0, 0.0, 1.0);
      #ifdef USE_INSTANCING
        stood = instanceMatrix * stood; foot = instanceMatrix * foot;
      #endif
      stood = modelMatrix * stood; foot = modelMatrix * foot;
      float aside = stood.x - foot.x;
      stood.x = foot.x + aside * uTurn.x; stood.z += aside * uTurn.y;
      vec4 mvPosition = viewMatrix * stood;
      gl_Position = projectionMatrix * mvPosition;`)
  }
  m.customProgramCacheKey = () => 'cardShade'
  return m
}

/** Takes what the bloom spreads from those marks alone, and not from whatever happens to be bright. */
export const BLOOM_FROM_LIGHTS = `
  uniform sampler2D tDiffuse; varying vec2 vUv;
  void main() {
    vec4 c = clamp(texture2D(tDiffuse, vUv), 0.0, 65504.0);
    gl_FragColor = vec4(c.rgb * (1.0 - clamp(c.a, 0.0, 1.0)), 1.0);
  }`

/** Lets go of what a shape is made of once the graphics card has it, but for the places of its corners if it is to be pointed at. Should the card lose it, it has to be made anew (Diorama.anew). */
export function fleeting(g: THREE.BufferGeometry, pointed = false): THREE.BufferGeometry {
  g.computeBoundingSphere()
  for (const [name, a] of [...Object.entries(g.attributes), ...(g.index ? [['index', g.index]] : [])] as [string, THREE.BufferAttribute][]) if (!pointed || name !== 'position') a.onUpload(forget)
  return g
}
/** The flat all round a square of the land that begins at the corner, so far out, with nothing under the square itself. */
export function around(w: number, h: number, far: number): THREE.BufferGeometry {
  const g = new THREE.BufferGeometry(), pos: number[] = []
  for (const [x0, y0, x1, y1] of [[-far, -far, w + far, 0], [-far, h, w + far, h + far], [-far, 0, 0, h], [w, 0, w + far, h]]) pos.push(x0, 0, y0, x0, 0, y1, x1, 0, y1, x0, 0, y0, x1, 0, y1, x1, 0, y0)
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
  g.setAttribute('normal', upright(pos.length / 3))
  return g
}

function forget(this: THREE.BufferAttribute) { this.array = this.array.slice(0, 0) }

/** Normals that all point up, for so many corners. */
export const upright = (n: number): THREE.BufferAttribute => { const a = new Int8Array(n * 4); for (let i = 0; i < n; i++) a[i * 4 + 1] = 127; return new THREE.BufferAttribute(a, 4, true) }

let waters: THREE.Color[] | null = null
/** The color of water at a corner of four tiles, which is that of the lands it lies in. */
function tinge(a: Area, x: number, y: number, c: THREE.Color): THREE.Color {
  waters ??= MOODS.map(m => color(m.water))
  c.setRGB(0, 0, 0)
  let count = 0
  for (let v = 0; v > -2; v--) for (let u = 0; u > -2; u--) if (inside(a, x + u, y + v)) { c.add(waters[a.region[(y + v) * a.w + x + u]]); count++ }
  return c.multiplyScalar(1 / Math.max(1, count))
}

/** Water, which is all of one material and moves as one, however many pieces it is made in. */
export class Water {
  private readonly time = { value: 0 }
  readonly stuff = new THREE.MeshLambertMaterial({ vertexColors: true })
  private readonly height: number

  constructor(height: number, pixels: number) {
    this.height = height
    this.stuff.onBeforeCompile = s => {
      s.uniforms.uTime = this.time
      s.vertexShader = s.vertexShader
        .replace('#include <common>', '#include <common>\nattribute vec2 local; attribute vec4 land; varying vec2 vLocal; varying vec4 vLand; varying vec2 vSea;')
        .replace('#include <begin_vertex>', '#include <begin_vertex>\nvLocal = local; vLand = land; vSea = position.xz;')
      s.fragmentShader = s.fragmentShader
        .replace('#include <common>', '#include <common>\nuniform float uTime; varying vec2 vLocal; varying vec4 vLand; varying vec2 vSea;')
        .replace('#include <color_fragment>', `#include <color_fragment>
          vec2 q = ${pixels > 0 ? `floor(vSea * ${pixels.toFixed(1)}) / ${pixels.toFixed(1)}` : 'vSea'};
          float w = sin(q.x * 2.1 + uTime * 0.9) + sin(q.y * 2.7 - uTime * 0.7) + sin((q.x + q.y) * 1.3 + uTime * 0.5) + sin((q.x - q.y) * 3.1 - uTime * 0.4) * 0.6;
          diffuseColor.rgb *= w > 2.1 ? 1.35 : (w < -1.7 ? 0.88 : 1.0);
          vec4 off = mix(vec4(1.0), vec4(1.0 - vLocal.x, 1.0 - vLocal.y, vLocal.x, vLocal.y), step(0.5, vLand));
          float shore = min(min(off.x, off.y), min(off.z, off.w)) + sin(uTime * 1.6 + q.x * 1.7 + q.y * 1.3) * 0.035;
          diffuseColor.rgb = shore < 0.13 ? mix(diffuseColor.rgb, max(diffuseColor.rgb * 1.5, vec3(0.92, 0.98, 1.0) * smoothstep(0.0, 0.35, diffuseColor.b)), 0.8) : (shore < 0.3 ? diffuseColor.rgb * 1.25 : diffuseColor.rgb);`)
    }
  }

  private mesh(pos: number[], col: number[], local: number[], land: number[]): THREE.Mesh {
    const n = pos.length / 3, idx = new Uint32Array((n / 4) * 6), g = new THREE.BufferGeometry()
    for (let q = 0; q < n / 4; q++) idx.set([q * 4, q * 4 + 3, q * 4 + 2, q * 4, q * 4 + 2, q * 4 + 1], q * 6)
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3))
    g.setAttribute('normal', upright(n))
    g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3))
    g.setAttribute('local', new THREE.Float32BufferAttribute(local, 2))
    g.setAttribute('land', new THREE.Float32BufferAttribute(land, 4))
    g.setIndex(new THREE.BufferAttribute(idx, 1))
    const m = new THREE.Mesh(g, this.stuff)
    m.receiveShadow = true
    return m
  }

  /** A surface over every tile of water in a box of tiles, and the shore about it, colored by the land it lies in; or null if there is none. */
  over(a: Area, x0: number, y0: number, w: number, h: number): THREE.Mesh | null {
    const pos: number[] = [], col: number[] = [], local: number[] = [], land: number[] = [], c = new THREE.Color()
    const wet = (i: number, j: number) => !inside(a, i, j) || a.level[j * a.w + i] === 0
    const near = (i: number, j: number) => wet(i, j) || wet(i + 1, j) || wet(i - 1, j) || wet(i, j + 1) || wet(i, j - 1) || wet(i + 1, j + 1) || wet(i - 1, j - 1) || wet(i + 1, j - 1) || wet(i - 1, j + 1)
    for (let j = y0; j < y0 + h; j++)
      for (let i = x0; i < x0 + w; i++) {
        if (!near(i, j)) continue
        // Which sides are land, east, south, west and north, so that foam keeps to the edges however small the pool.
        const sides = [wet(i + 1, j), wet(i, j + 1), wet(i - 1, j), wet(i, j - 1)].map(w => (w ? 0 : 1))
        for (const [x, y] of [[i, j], [i + 1, j], [i + 1, j + 1], [i, j + 1]]) {
          pos.push(x, this.height, y)
          tinge(a, x, y, c)
          col.push(c.r, c.g, c.b)
          local.push(x - i, y - j)
          land.push(...sides)
        }
      }
    return pos.length ? this.mesh(pos, col, local, land) : null
  }

  /** Open sea past the edge of the map. */
  sea(a: Area): THREE.Mesh {
    const pos: number[] = [], col: number[] = [], local: number[] = [], land: number[] = [], sea = color(MOODS[1].water), far = 90
    for (const [x0, y0, x1, y1] of [[-far, -far, a.w + far, 0], [-far, a.h, a.w + far, a.h + far], [-far, 0, 0, a.h], [a.w, 0, a.w + far, a.h]])
      for (const [x, y] of [[x0, y0], [x1, y0], [x1, y1], [x0, y1]]) { pos.push(x, this.height, y); col.push(sea.r, sea.g, sea.b); local.push(0.5, 0.5); land.push(0, 0, 0, 0) }
    return this.mesh(pos, col, local, land)
  }

  tick(dt: number) { this.time.value += dt }
}

/** The sun, the sky's own light, and motes in the air, all following the player and the mood of the land. */
export class Air {
  readonly sun = new THREE.DirectionalLight(0xffffff, 2)
  readonly sky = new THREE.HemisphereLight(0xffffff, 0x554433, 1)
  readonly points: THREE.Points
  private readonly seeds: Float32Array
  private readonly from: THREE.Vector3
  private readonly share: number
  private readonly reach: number
  private clock = 0

  constructor(scene: THREE.Scene, from: THREE.Vector3, reach: number, size: number, share = 1) {
    this.share = share
    this.from = from.normalize()
    this.reach = reach
    this.sun.castShadow = true
    this.sun.shadow.mapSize.set(2048, 2048)
    const c = this.sun.shadow.camera
    c.left = c.bottom = -reach; c.right = c.top = reach; c.near = 1; c.far = 90
    this.sun.shadow.bias = -0.0006
    this.sun.shadow.normalBias = 0.03
    scene.add(this.sun, this.sun.target, this.sky)
    const n = 160
    this.seeds = Float32Array.from({ length: n * 4 }, () => Math.random())
    const g = new THREE.BufferGeometry()
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(n * 3), 3))
    this.points = new THREE.Points(g, new THREE.PointsMaterial({ size, transparent: true, opacity: 0.85, depthWrite: false }))
    this.points.frustumCulled = false
    scene.add(this.points)
  }

  update(m: ReturnType<MoodBlend['update']>, at: THREE.Vector3, dt: number, sun: number, sky: number, from = this.from, soft = 1, firm = 1) {
    this.clock += dt
    this.sun.color.copy(color(m.light)); this.sun.intensity = sun * m.bright
    this.sky.color.copy(color(m.sky)); this.sky.groundColor.copy(color(m.fog)).multiplyScalar(0.6); this.sky.intensity = sky * m.bright
    // Moved by whole pixels of the shadow, so that its edges don't shimmer as the player walks.
    const s = (this.reach * 2) / this.sun.shadow.mapSize.x, across = new THREE.Vector3(0, 1, 0).cross(from).normalize(), up = from.clone().cross(across)
    this.sun.target.position.copy(from).multiplyScalar(at.dot(from)).addScaledVector(across, Math.round(at.dot(across) / s) * s).addScaledVector(up, Math.round(at.dot(up) / s) * s)
    this.sun.position.copy(this.sun.target.position).addScaledVector(from, 45)
    this.sun.shadow.radius = soft
    this.sun.shadow.intensity = firm
    const flat = Math.hypot(from.x, from.z) || 1
    cardTurn.value.set(from.z / flat, -from.x / flat)
    ;(this.points.material as THREE.PointsMaterial).color.copy(color(m.mote))
    if (!this.points.visible) return
    const p = this.points.geometry.getAttribute('position') as THREE.BufferAttribute, q = this.seeds, box = 24, tall = 7
    const shown = Math.floor(p.count * m.motes * this.share)
    for (let i = 0; i < p.count; i++) {
      q[i * 4 + 1] -= (m.moteFall * (0.4 + q[i * 4 + 3]) * dt) / 4
      q[i * 4] += Math.sin(this.clock * 0.7 + i) * dt * 0.012
      const wrap = (v: number, size: number) => ((v % size) + size) % size
      const x = at.x - box / 2 + wrap(q[i * 4] * box - at.x, box), z = at.z - box / 2 + wrap(q[i * 4 + 2] * box - at.z, box)
      p.setXYZ(i, x, i < shown ? wrap(q[i * 4 + 1] * tall, tall) + 0.3 : -50, z)
    }
    p.needsUpdate = true
  }
}

/** Follows a ray from the camera to where it meets the ground. */
export function pickGround(camera: THREE.Camera, ndcX: number, ndcY: number, height: (x: number, y: number) => number): Point | null {
  const ray = new THREE.Raycaster()
  ray.setFromCamera(new THREE.Vector2(ndcX, ndcY), camera)
  const { origin: o, direction: d } = ray.ray
  if (d.y > -0.01) return null
  let t = Math.max(0, (o.y - 4) / -d.y)
  for (let i = 0; i < 1200; i++, t += 0.04) {
    const x = o.x + d.x * t, y = o.y + d.y * t, z = o.z + d.z * t
    if (y <= height(x, z)) return { x, y: z }
  }
  return null
}

export function projectPoint(camera: THREE.Camera, w: number, h: number, x: number, y: number, z: number): Point | null {
  const v = new THREE.Vector3(x, y, z).project(camera)
  return Math.abs(v.z) > 1 ? null : { x: ((v.x + 1) / 2) * w, y: ((1 - v.y) / 2) * h }
}
