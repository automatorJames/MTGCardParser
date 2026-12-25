import * as THREE from 'three'
import { sheet } from '../art/marvels/sheet.ts'
import type { RGB } from '../art/pixels.ts'
import type { Kit } from './insides/inside.ts'
import { PX, texture } from './skins.ts'
import { color } from './three.ts'

// Many small things that come and go, each kind of them in one call to the graphics card however many there are: pictures that
// stand in the world (Flock), what they keep the sun from (its shades), and bits of whatever was broken (Shards).

/** Which way a picture is turned: to the left, rolled over by so much, larger, lying on the ground, colored through, shining of itself from 0 to 1, or with its lowest part cut off, as by water. */
export interface Put { left?: boolean; roll?: number; size?: number; wide?: number; flat?: boolean; tint?: RGB; glow?: number; cut?: number; middle?: boolean }
const PLAIN: RGB = [255, 255, 255]

const painted = (shade: boolean) => {
  const map = texture(sheet().canvas)
  map.generateMipmaps = false
  map.minFilter = THREE.NearestFilter
  const m = shade ? new THREE.MeshBasicMaterial({ map, color: 0x0a0618, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }) : new THREE.MeshLambertMaterial({ map, alphaTest: 0.5, side: THREE.DoubleSide })
  m.onBeforeCompile = s => {
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nattribute vec4 iRect;\nattribute vec4 iTint;\nvarying vec4 vTint;')
      .replace('#include <uv_vertex>', '#include <uv_vertex>\n  vMapUv = iRect.xy + uv * iRect.zw;\n  vTint = iTint;')
      // Lit as people are, whichever way they are turned.
      .replace('#include <defaultnormal_vertex>', 'vec3 transformedNormal = (viewMatrix * vec4(0.0, 0.86, 0.5, 0.0)).xyz;')
    // Nor does one that looks to the left, and so is seen from behind, turn its face from the light.
    s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\nvarying vec4 vTint;').replace('#include <normal_fragment_begin>', 'vec3 normal = normalize(vNormal);\n  vec3 nonPerturbedNormal = normal;')
    s.fragmentShader = shade
      ? s.fragmentShader.replace('#include <map_fragment>', '#include <map_fragment>\n  diffuseColor = vec4(diffuse, step(0.5, diffuseColor.a) * vTint.a);')
      // What shines keeps its own color in any light, and the bloom takes it up (shining, three.ts).
      : s.fragmentShader.replace('#include <map_fragment>', '#include <map_fragment>\n  diffuseColor.rgb *= vTint.rgb;').replace('#include <opaque_fragment>', 'outgoingLight = mix(outgoingLight, diffuseColor.rgb * 1.1, vTint.a);\n  #include <opaque_fragment>').replace('#include <dithering_fragment>', '#include <dithering_fragment>\n  gl_FragColor.a = 1.0 - vTint.a;')
  }
  m.customProgramCacheKey = () => `flock${shade}`
  return { m, map }
}

/** One heap of pictures. */
class Heap {
  readonly mesh: THREE.InstancedMesh
  private readonly rect: THREE.InstancedBufferAttribute
  private readonly tint: THREE.InstancedBufferAttribute
  private n = 0
  private readonly most: number
  constructor(kit: Kit, most: number, shade: boolean) {
    const { m, map } = painted(shade), g = new THREE.PlaneGeometry(1, 1)
    kit.keep(map); kit.keep(m); kit.keep(g)
    this.most = most
    g.setAttribute('iRect', (this.rect = new THREE.InstancedBufferAttribute(new Float32Array(most * 4), 4)))
    g.setAttribute('iTint', (this.tint = new THREE.InstancedBufferAttribute(new Float32Array(most * 4), 4)))
    this.mesh = kit.keep(new THREE.InstancedMesh(g, m, most))
    this.mesh.frustumCulled = false
    this.mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage); this.rect.setUsage(THREE.DynamicDrawUsage); this.tint.setUsage(THREE.DynamicDrawUsage)
    // One of no size is there always, so that its shader is made before anybody walks.
    this.mesh.setMatrixAt(0, NONE)
    kit.group.add(this.mesh)
  }
  add(m: THREE.Matrix4, at: readonly [number, number, number, number], cut: number, c: readonly [number, number, number], a: number) {
    if (this.n >= this.most) return
    const { size } = sheet(), [x, y, w, h] = at, tall = h * (1 - cut)
    this.mesh.setMatrixAt(this.n, m)
    this.rect.setXYZW(this.n, x / size, 1 - (y + tall) / size, w / size, tall / size)
    this.tint.setXYZW(this.n++, c[0], c[1], c[2], a)
  }
  done() {
    if (!this.n) this.mesh.setMatrixAt(0, NONE)
    this.mesh.count = Math.max(1, this.n)
    this.mesh.instanceMatrix.needsUpdate = this.rect.needsUpdate = this.tint.needsUpdate = true
    this.n = 0
  }
}
const NONE = new THREE.Matrix4().makeScale(0, 0, 0), at = new THREE.Vector3(), size = new THREE.Vector3(), turn = new THREE.Quaternion(), angles = new THREE.Euler(), one = new THREE.Matrix4(), shift = new THREE.Matrix4()
const tints = new Map<RGB, [number, number, number]>()
const linear = (c: RGB): [number, number, number] => { let t = tints.get(c); if (!t) { const o = color(c); tints.set(c, (t = [o.r, o.g, o.b])) } return t }

export class Flock {
  private readonly cards: Heap
  private readonly shades: Heap
  private readonly down: number
  constructor(kit: Kit, most = 260, shades = 130) { this.cards = new Heap(kit, most, false); this.shades = new Heap(kit, shades, true); this.shades.mesh.renderOrder = 1; this.down = kit.group.position.y }

  /** Puts one there for this one picture: up is how high its foot is, or its middle. Call done when all of them are. */
  put(name: string, x: number, up: number, y: number, how: Put = {}) {
    const rect = sheet().at.get(name)!, { size: big = 1, wide = 1, cut = 0 } = how, w = (rect[2] / PX) * big * wide, h = (rect[3] / PX) * big * (1 - cut)
    this.matrix(x, up, y, how.left ? -w : w, h, how.roll ?? 0, !!how.flat, !!how.middle || !!how.flat)
    this.cards.add(one, rect, cut, linear(how.tint ?? PLAIN), how.glow ?? 0)
  }
  /** What it keeps the light from, on the ground under it: its own shape, or a disc so wide. */
  shade(name: string, x: number, up: number, y: number, dark: number, how: Put = {}) {
    const rect = sheet().at.get(name)!, { size: big = 1, wide = 1 } = how
    this.matrix(x, up + 0.025, y, (how.left ? -1 : 1) * (rect[2] / PX) * big * wide, (rect[3] / PX) * big, how.roll ?? 0, true, true)
    this.shades.add(one, rect, 0, [0, 0, 0], dark)
  }
  done() { this.cards.done(); this.shades.done() }

  private matrix(x: number, up: number, y: number, w: number, h: number, roll: number, flat: boolean, middle: boolean) {
    turn.setFromEuler(angles.set(flat ? -Math.PI / 2 : 0, 0, roll, 'XYZ'))
    one.compose(at.set(x, up - this.down, y), turn, size.set(w, h, 1))
    if (!middle) one.multiply(shift.makeTranslation(0, 0.5, 0))
  }
}

export interface Bit { x: number; y: number; z: number; vx: number; vy: number; vz: number; a: number; b: number; va: number; vb: number; w: number; h: number; d: number; color: RGB; age: number; lasts: number; floor: number; bounce: number }
/** Bits of things, which fly, turn over, bounce and lie about for a while. */
export class Shards {
  private readonly mesh: THREE.InstancedMesh
  private bits: Bit[] = []
  private readonly most = 220
  private readonly down: number
  constructor(kit: Kit) {
    this.mesh = kit.keep(new THREE.InstancedMesh(kit.keep(new THREE.BoxGeometry(1, 1, 1)), kit.keep(new THREE.MeshLambertMaterial()), this.most))
    this.mesh.setColorAt(0, new THREE.Color(1, 1, 1))
    this.mesh.setMatrixAt(0, NONE)
    this.mesh.count = 1
    this.mesh.castShadow = this.mesh.receiveShadow = true
    this.mesh.frustumCulled = false
    this.down = kit.group.position.y
    kit.group.add(this.mesh)
  }
  throw(b: Partial<Bit> & Pick<Bit, 'x' | 'y' | 'z' | 'vx' | 'vy' | 'vz' | 'w' | 'h' | 'd' | 'color' | 'floor'>) {
    if (this.bits.length >= this.most) this.bits.shift()
    this.bits.push({ a: Math.random() * 6, b: Math.random() * 6, va: (Math.random() - 0.5) * 22, vb: (Math.random() - 0.5) * 22, age: 0, lasts: 4.5 + Math.random() * 1.5, bounce: 0.35, ...b })
  }
  frame(dt: number) {
    if (!this.bits.length && this.mesh.count === 1) return
    this.bits = this.bits.filter(b => (b.age += dt) < b.lasts)
    this.bits.forEach((b, i) => {
      b.vz -= 15 * dt; b.x += b.vx * dt; b.y += b.vy * dt; b.z += b.vz * dt; b.a += b.va * dt; b.b += b.vb * dt
      const low = b.floor + Math.min(b.w, b.h, b.d) / 2
      if (b.z < low) {
        b.z = low
        const hard = -b.vz
        b.vz = hard > 1 ? hard * b.bounce : 0; b.vx *= 0.55; b.vy *= 0.55; b.va *= 0.5; b.vb *= 0.4
        // It comes to lie on its broad side.
        if (hard < 1) { b.a += (Math.round(b.a / Math.PI) * Math.PI - b.a) * Math.min(1, 14 * dt); b.va = b.vb = 0 }
      }
      const s = Math.min(1, (b.lasts - b.age) * 2.2)
      one.compose(at.set(b.x, b.z - this.down, b.y), turn.setFromEuler(angles.set(b.a, b.b, 0, 'YXZ')), size.set(b.w * s, b.h * s, b.d * s))
      this.mesh.setMatrixAt(i, one)
      const c = linear(b.color)
      this.mesh.setColorAt(i, scratch.setRGB(c[0], c[1], c[2]))
    })
    if (!this.bits.length) this.mesh.setMatrixAt(0, NONE)
    this.mesh.count = Math.max(1, this.bits.length)
    this.mesh.instanceMatrix.needsUpdate = this.mesh.instanceColor!.needsUpdate = true
  }
}
const scratch = new THREE.Color()
