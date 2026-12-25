import * as THREE from 'three'

// Seeing what matters: whatever stands between the camera and a fight gives way to it, and by night figures have a rim of moonlight.

type Compiled = Parameters<THREE.Material['onBeforeCompile']>[0]

/** How many can be seen through things at once. */
export const CLEARINGS = 4

/** Where things give way: the middle of whoever is to be seen, x east, y up and z south, and by how much, from 0 to 1; and how far round that in tiles, across and up, and from which height on. */
const clearings = { uClear: { value: Array.from({ length: CLEARINGS }, () => new THREE.Vector4()) }, uWide: { value: Array.from({ length: CLEARINGS }, () => new THREE.Vector3(1, 1, 0)) }, uClearings: { value: 0 } }

/** Has a material give way where it hides whoever is in a clearing. It goes pixel by pixel, in a pattern that stays where it is on the screen, so that nothing has to be sorted or drawn twice, and it throws its shadow as before. */
export function yielding<T extends THREE.Material>(m: T): T {
  const before = m.onBeforeCompile, key = m.customProgramCacheKey()
  m.onBeforeCompile = (s: Compiled, r: THREE.WebGLRenderer) => {
    before.call(m, s, r)
    Object.assign(s.uniforms, clearings)
    s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vStands;').replace('#include <project_vertex>', `#include <project_vertex>
      vec4 stands = vec4(transformed, 1.0);
      #ifdef USE_INSTANCING
        stands = instanceMatrix * stands;
      #endif
      vStands = (modelMatrix * stands).xyz;`)
    s.fragmentShader = s.fragmentShader.replace('#include <common>', `#include <common>
      uniform vec4 uClear[${CLEARINGS}]; uniform vec3 uWide[${CLEARINGS}]; uniform int uClearings; varying vec3 vStands;
      float gone() {
        float most = 0.0;
        for (int i = 0; i < ${CLEARINGS}; i++) {
          if (i >= uClearings) break;
          vec4 c = uClear[i]; vec3 w = uWide[i];
          // What of the upright picture of them is behind this.
          if (vStands.z < c.z + 0.12 || vStands.y < w.z) continue;
          vec3 q = cameraPosition + (vStands - cameraPosition) * ((c.z - cameraPosition.z) / (vStands.z - cameraPosition.z));
          most = max(most, c.w * (1.0 - smoothstep(0.55, 1.0, length((q.xy - c.xy) / w.xy))));
        }
        return most;
      }
      float sieve(vec2 p) { ivec2 i = ivec2(mod(p, 4.0)); int x = i.x ^ i.y; return (float(((x & 1) << 3) | ((i.y & 1) << 2) | (x & 2) | ((i.y & 2) >> 1)) + 0.5) / 16.0; }`)
      .replace('#include <clipping_planes_fragment>', '#include <clipping_planes_fragment>\n  if (uClearings > 0 && gone() > sieve(gl_FragCoord.xy)) discard;')
  }
  m.customProgramCacheKey = () => `${key}/yielding`
  return m
}

/** Someone to be seen: who, where the middle of them is, and how wide and high they are. */
export interface Seen { id: number; x: number; y: number; z: number; wide: number; tall: number; ground: number }
interface Clearing extends Seen { on: number; since: number }
/** For how long whoever is no longer to be seen through things still is, as one may lose heart and find it again; and how long it takes to open and to close, in seconds. */
const LINGER = 0.8, OPEN = 0.35, CLOSE = 0.6

/** Who can be seen through what is before them, and how far that has come: it opens and closes softly, and goes along with them. */
export class Clearings {
  private readonly all: Clearing[] = []

  step(seen: readonly Seen[], dt: number) {
    for (const s of seen.slice(0, CLEARINGS)) {
      const c = this.all.find(o => o.id === s.id)
      if (c) Object.assign(c, s, { since: 0 })
      else if (this.all.length < CLEARINGS) this.all.push({ ...s, on: 0, since: 0 })
    }
    for (let i = this.all.length - 1; i >= 0; i--) {
      const c = this.all[i]
      c.on = Math.max(0, Math.min(1, c.on + (c.since < LINGER ? dt / OPEN : -dt / CLOSE)))
      c.since += dt
      if (!c.on) this.all.splice(i, 1)
    }
    this.all.forEach((c, i) => {
      clearings.uClear.value[i].set(c.x, c.y, c.z, c.on * c.on * (3 - 2 * c.on))
      clearings.uWide.value[i].set(c.wide / 2 + 0.75, c.tall / 2 + 0.7, c.ground + 0.25)
    })
    clearings.uClearings.value = this.all.length
  }

  reset() { this.all.length = 0; clearings.uClearings.value = 0 }
}

/** The moonlight on people's edges: its color, as strong as it is just now; and which side of them the moon is on, 1 for east. */
const moon = { uRim: { value: new THREE.Color(0, 0, 0) }, uRimSide: { value: 1 } }
/** The moon's own color, as strong as it gets. */
const RIM = new THREE.Color(0.25, 0.37, 0.6)

/** Says how the moon stands, with dark from 0, by day, to 1. */
export function moonlight(dark: number, side: number) {
  moon.uRim.value.copy(RIM).multiplyScalar(dark)
  moon.uRimSide.value = Math.abs(side) < 0.15 ? Math.sign(moon.uRimSide.value) * 0.5 : Math.sign(side)
}

/** Gives somebody's picture a rim of moonlight by night, one pixel of the picture wide, along the top and the side the moon is on; all: right round, for a shape that has nothing else to be told by. */
export function moonlit<T extends THREE.Material>(m: T, all = false): T {
  const before = m.onBeforeCompile, key = m.customProgramCacheKey()
  m.onBeforeCompile = (s: Compiled, r: THREE.WebGLRenderer) => {
    before.call(m, s, r)
    Object.assign(s.uniforms, moon)
    s.fragmentShader = s.fragmentShader.replace('#include <map_pars_fragment>', `#include <map_pars_fragment>
      uniform vec3 uRim; uniform float uRimSide;
      float bare(vec2 off) { vec2 n = vec2(textureSize(map, 0)), at = (floor(vMapUv * n) + 0.5 + off) / n; return at.x < 0.0 || at.x > 1.0 || at.y > 1.0 || at.y < 0.0 ? 1.0 : step(textureLod(map, at, 0.0).a, 0.5); }`)
      .replace('#include <opaque_fragment>', `
        if (uRim.b > 0.0) {
          float side = bare(vec2(sign(uRimSide), 0.0)), top = bare(vec2(0.0, 1.0));
          ${all ? 'outgoingLight += uRim * 0.55 * max(max(side, top), bare(vec2(-sign(uRimSide), 0.0)));' : 'outgoingLight += uRim * max(side * 0.8, top * 0.55);'}
        }
        #include <opaque_fragment>`)
  }
  m.customProgramCacheKey = () => `${key}/moonlit${all}`
  return m
}
