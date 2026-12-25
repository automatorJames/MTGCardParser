import { rng } from '../world/rng.ts'
import { Model } from './models.ts'
import { BUILD } from './palette.ts'
import { hex, lit, type RGB } from './pixels.ts'

// The eight gates, whose way through runs north to south, and signposts. Whatever flanks the way fills two tiles to either side of it,
// three deep; nothing low hangs over the way itself, so that one can see through and past it.

type V3 = [number, number, number]
const WOOD = hex('#7a5233'), IRON = hex('#4a4754'), BONE = hex('#efe6cf'), BRASS = hex('#c9954a'), LEAF = hex('#4c8a3c')

const both = (use: (s: number) => void) => { use(-1); use(1) }
/** A block given by its middle. */
const block = (m: Model, x: number, y: number, z: number, w: number, h: number, d: number, c: RGB, skin?: 'brick' | 'roof' | 'glow') => m.box(x - w / 2, y, z - d / 2, w, h, d, c, skin)

/** What stands to both sides of a gate and over it. half is how far the way through reaches from its middle tile. */
export function gateModel(which: number, half: number): Model {
  const m = new Model(), e = half + 0.5, mid = e + 1, r = rng(70 + which)
  switch (which) {
    case 0: {
      // Two sentinels in pale stone, with their swords crossed over the road.
      const stone = hex('#e6dcc4'), dark = hex('#b9ad95'), gold = hex('#d9ae4a')
      both(s => {
        const x = s * mid
        block(m, x, 0, 0, 1.9, 0.7, 2.6, dark, 'brick'); block(m, x, 0.7, 0, 1.6, 0.14, 2.2, stone)
        m.tube([x, 0.84, 0], [x, 2.35, 0], 0.72, 0.42, 7, stone); m.tube([x, 2.35, 0], [x, 3.1, 0], 0.46, 0.58, 7, lit(stone, 1.05)); m.tube([x, 3.1, 0], [x, 3.28, 0], 0.62, 0.3, 7, gold)
        m.blob(x, 3.6, 0.02, 0.32, 0.38, 0.33, stone, r, 0.04); m.tube([x, 3.62, 0], [x, 4.1, 0], 0.36, 0.05, 7, gold); block(m, x, 3.5, 0.3, 0.34, 0.07, 0.1, hex('#5d5546'))
        // A shield on the far arm, a sword in the near one.
        m.tube([x + s * 0.55, 2, 0.4], [x + s * 0.55, 2, 0.52], 0.52, 0.5, 8, gold); m.tube([x + s * 0.55, 2, 0.52], [x + s * 0.55, 2, 0.6], 0.2, 0.06, 8, stone)
        const hand: V3 = [x - s * 0.72, 3.05, 0.35 + s * 0.09]; m.tube([x - s * 0.45, 2.95, 0.05], hand, 0.2, 0.17, 6, stone)
        const tip: V3 = [-s * 0.55, 4.55, hand[2]]; m.tube(hand, tip, 0.12, 0.05, 4, hex('#c9d2da')); m.tube([hand[0], hand[1] - 0.24, hand[2]], [hand[0], hand[1] + 0.24, hand[2]], 0.07, 0.07, 5, gold)
      })
      break
    }
    case 1: {
      // A drawbridge's towers, their lamps lit against the mist, and the chains that hold it.
      const c = BUILD[1], stone = hex('#8fa3b4')
      both(s => {
        const x = s * mid
        m.tube([x, -2, 0], [x, 3.2, 0], 1.05, 0.88, 9, stone, 'brick'); m.tube([x, 3.2, 0], [x, 3.42, 0], 1.06, 1.06, 9, lit(stone, 1.15)); m.tube([x, 3.42, 0], [x, 4.7, 0], 1.02, 0, 9, c.spire, 'roof')
        block(m, x, 1.6, 0.92, 0.24, 0.5, 0.1, c.glow, 'glow'); block(m, x - s * 0.93, 2.2, 0, 0.1, 0.5, 0.24, c.glow, 'glow')
        for (const z of [-1.6, 1.6]) for (let i = 0; i < 7; i++) { const t = i / 6; block(m, s * (e - 0.12), 2.6 - t * 2.4, z * t, 0.09, 0.2, 0.16, i % 2 ? IRON : lit(IRON, 1.4)) }
      })
      m.box(-e - 0.2, 3, -0.3, 2 * e + 0.4, 0.3, 0.6, WOOD); m.box(-e - 0.2, 3.3, -0.36, 2 * e + 0.4, 0.09, 0.72, lit(WOOD, 1.25))
      break
    }
    case 2: {
      // The ribs of something enormous that got this far and no further, its skull to one side of the road.
      for (const z of [-1.2, -0.3, 0.6]) both(s => {
        const big = 1 - Math.abs(z + 0.3) * 0.12, on = (t: number): V3 => [s * (mid + 0.35) * Math.cos(t * 1.52) ** 0.7, Math.sin(t * 1.55) * 4.1 * big, z + t * 0.25]
        for (let i = 0; i < 8; i++) m.tube(on(i / 8), on((i + 1) / 8 - (i === 7 ? 0.004 : 0)), 0.3 - i * 0.02, 0.28 - i * 0.02, 6, lit(BONE, 0.84 + i * 0.022))
      })
      for (let i = 0; i < 5; i++) { const z = -1.5 + i * 0.6; m.blob(0, 4.02 - Math.abs(i - 2) * 0.12, z + 0.2, 0.3, 0.26, 0.24, BONE, r, 0.1); m.tube([0, 4.15, z + 0.2], [0, 4.7 - Math.abs(i - 2) * 0.14, z + 0.05], 0.12, 0, 5, lit(BONE, 0.92)) }
      both(s => { block(m, s * mid, 0, 0, 1.9, 0.45, 2.5, hex('#4d4350'), 'brick') })
      { const x = mid + 0.1; m.blob(x, 1.05, 1.05, 0.62, 0.52, 0.72, BONE, r, 0.08); block(m, x, 0.45, 1.65, 0.72, 0.4, 0.6, lit(BONE, 0.93)); both(s => { m.tube([x + s * 0.26, 1.16, 1.5], [x + s * 0.27, 1.16, 1.74], 0.17, 0.15, 7, hex('#2a1f30')); m.tube([x + s * 0.26, 1.13, 1.7], [x + s * 0.26, 1.13, 1.76], 0.06, 0.06, 5, hex('#a8f07a'), 'glow'); m.tube([x + s * 0.4, 1.4, 0.9], [x + s * 0.95, 2.1, 0.7], 0.17, 0, 6, lit(BONE, 0.86)) }); for (let i = 0; i < 4; i++) block(m, x - 0.27 + i * 0.18, 0.3, 1.9, 0.1, 0.2, 0.08, BONE) }
      break
    }
    case 3: {
      // An arch the wind has cut in the red rock, broken at the top.
      const rock = hex('#a4553a'), pale = hex('#c97f52')
      both(s => {
        for (let i = 0; i < 5; i++) m.soft(s * (mid - i * 0.06 - (i > 3 ? 0.3 : 0)), 0.4 + i * 0.82, (r() - 0.5) * 0.3, 1.12 - i * 0.05, 0.66, 1.3 - i * 0.1, i % 2 ? pale : rock, r, 0.3, undefined, 26)
        m.soft(s * (e - 0.05), 4.05, 0, 0.85, 0.5, 0.85, s < 0 ? pale : rock, r, 0.3, undefined, 26)
        if (s < 0) m.soft(-0.5, 4.3, 0, 0.75, 0.42, 0.7, rock, r, 0.32, undefined, 26)
        // A brazier at each foot.
        m.tube([s * (e + 0.5), 0, 1.75], [s * (e + 0.5), 0.6, 1.75], 0.09, 0.09, 5, IRON); m.tube([s * (e + 0.5), 0.6, 1.75], [s * (e + 0.5), 0.8, 1.75], 0.13, 0.25, 7, IRON); m.tube([s * (e + 0.5), 0.8, 1.75], [s * (e + 0.5), 1.2, 1.75], 0.18, 0, 6, hex('#ffb347'), 'glow')
      })
      break
    }
    case 4: {
      // A hedge grown into an arch over the years by somebody very patient, and hung with lanterns.
      both(s => {
        const x = s * mid
        for (let i = 0; i < 4; i++) for (const z of [-0.8, 0, 0.8]) m.blob(x + (r() - 0.5) * 0.2, 0.5 + i * 0.78, z, 0.98 - i * 0.06, 0.62, 0.72, lit(LEAF, 0.78 + i * 0.09 + r() * 0.08), r, 0.14)
        m.tube([s * (e + 0.12), 0, 0.95], [s * (e + 0.12), 3, 0.95], 0.13, 0.11, 6, WOOD)
        for (let i = 0; i < 7; i++) m.blob(x + (r() - 0.5) * 1.5, 0.6 + r() * 2.8, 1.25 + r() * 0.2, 0.15, 0.13, 0.1, i % 3 ? hex('#f3e6dc') : hex('#e2566a'), r, 0.1)
      })
      for (let i = 0; i <= 6; i++) { const t = (i / 6) * Math.PI, x = -Math.cos(t) * (e + 0.35); m.blob(x, 3.15 + Math.sin(t) * 0.95, 0, 0.72, 0.5, 0.95, lit(LEAF, 1 + r() * 0.12), r, 0.14) }
      for (const [x, y] of [[-0.95, 2.75], [0, 3], [0.95, 2.75]]) { m.tube([x, y, 0.6], [x, y + 0.6, 0.6], 0.02, 0.02, 4, IRON); block(m, x, y - 0.26, 0.6, 0.24, 0.27, 0.24, hex('#ffd98a'), 'glow'); block(m, x, y, 0.6, 0.3, 0.06, 0.3, IRON) }
      break
    }
    case 5: {
      // Half of a wheel bigger than most towns are proud of.
      const R = e + 0.85, y = 0.9
      const on = (t: number, d: number, z: number): V3 => [-Math.cos(t) * d, y + Math.sin(t) * d, z]
      const n = 16
      for (let i = 0; i < n; i++) {
        const t = (i / n) * Math.PI, u = ((i + 1) / n) * Math.PI, c = lit(BRASS, 0.9 + (i % 2) * 0.12), I = R - 0.5, O = R + 0.25
        m.quad(on(u, I, 0.5), on(t, I, 0.5), on(t, O, 0.5), on(u, O, 0.5), c); m.quad(on(t, I, -0.5), on(u, I, -0.5), on(u, O, -0.5), on(t, O, -0.5), c)
        m.quad(on(u, O, 0.5), on(t, O, 0.5), on(t, O, -0.5), on(u, O, -0.5), lit(c, 1.12)); m.quad(on(t, I, 0.5), on(u, I, 0.5), on(u, I, -0.5), on(t, I, -0.5), lit(c, 0.7))
        if (i % 2 === 0) { const a = on(t + 0.1, O - 0.1, 0), b = on(t + 0.1, O + 0.5, 0); m.tube(a, b, 0.42, 0.28, 4, lit(BRASS, 0.95), 'plain', Math.PI / 4) }
        if (i % 4 === 2) m.tube(on(t, R - 0.12, 0.5), on(t, R - 0.12, 0.62), 0.15, 0.12, 6, IRON)
      }
      both(s => { block(m, s * mid, 0, 0, 2, 0.95, 2.6, hex('#8d8f96'), 'brick'); block(m, s * mid, 0.95, 0, 2.1, 0.12, 2.7, hex('#5b5d66')); const x = s * (mid + 0.35); m.tube([x, 1.4, 1.12], [x, 1.4, 1.34], 0.55, 0.55, 10, hex('#8f5a3a')); m.tube([x, 1.4, 1.34], [x, 1.4, 1.42], 0.16, 0.14, 6, BRASS); for (let i = 0; i < 8; i++) { const w = (i / 8) * Math.PI * 2; m.tube([x + Math.cos(w) * 0.5, 1.4 + Math.sin(w) * 0.5, 1.23], [x + Math.cos(w) * 0.7, 1.4 + Math.sin(w) * 0.7, 1.23], 0.11, 0.08, 4, hex('#8f5a3a')) } })
      break
    }
    case 6: {
      // A tollhouse: two small crooked houses leaning in over the road, with a booth, a bell and a painted pole.
      const c = BUILD[8], roof = hex('#5f9a90')
      both(s => {
        const x = s * mid, h = s < 0 ? 2.5 : 3
        block(m, x, 0, 0, 1.8, 1.2, 2.2, c.stone, 'brick'); block(m, x - s * 0.14, 1.2, 0, 1.95, h - 1.2, 2.3, c.wall)
        for (const z of [-1.1, 1.1]) block(m, x - s * 0.14, 1.12, z, 2, 0.13, 0.12, c.trim)
        m.gable(x - s * 0.14 - 1, h, -1.15, 2, 2.3, 1.05, roof, c.wall)
        block(m, x - s * 0.1, 1.6, 1.18, 0.5, 0.55, 0.05, c.trim); block(m, x - s * 0.1, 1.66, 1.21, 0.38, 0.43, 0.05, c.glow, 'glow')
        block(m, x + s * 0.3, 0, 1.12, 0.5, 0.95, 0.08, hex('#7a4a2e')); block(m, x + s * 0.55, h + 0.3, -0.3, 0.3, 1.2, 0.3, c.stone, 'brick')
      })
      m.box(-e - 0.3, 2.95, -0.09, 2 * e + 0.6, 0.18, 0.18, c.trim); m.tube([0, 2.6, 0], [0, 2.95, 0], 0.26, 0.09, 8, BRASS); m.blob(0, 2.56, 0, 0.07, 0.07, 0.07, IRON, r, 0)
      break
    }
    default: {
      // Two pylons that hum, with rings of light about them.
      const c = BUILD[8], light = hex('#bff2ff')
      both(s => {
        const x = s * mid
        m.tube([x, 0, 0], [x, 0.5, 0], 1.25, 1.12, 8, c.stone, 'brick', Math.PI / 8); m.tube([x, 0.5, 0], [x, 3.6, 0], 0.72, 0.4, 4, c.wall, 'brick', Math.PI / 4); m.tube([x, 3.6, 0], [x, 4.5, 0], 0.44, 0, 4, light, 'glow', Math.PI / 4)
        for (const [y, d] of [[1.3, 0.92], [2.1, 0.8], [2.9, 0.68]]) for (let i = 0; i < 12; i++) { const t = (i / 12) * Math.PI * 2, u = ((i + 1) / 12) * Math.PI * 2, tip = s * 0.18; m.tube([x + Math.cos(t) * d, y + Math.cos(t) * tip, Math.sin(t) * d], [x + Math.cos(u) * d, y + Math.cos(u) * tip, Math.sin(u) * d], 0.07, 0.07, 5, i % 4 ? c.spire : light, i % 4 ? 'plain' : 'glow') }
        m.tube([s * (e + 0.35), 0.5, 0.9], [s * (e + 0.35), 1.5, 0.9], 0.16, 0.05, 4, light, 'glow')
      })
    }
  }
  return m
}

/** What bars the way while a gate is shut. It sinks into the ground when the gate is opened. */
export function barsModel(which: number, half: number): Model {
  const m = new Model(), e = half + 0.5, n = (half * 2 + 1) * 2
  if (which === 7) {
    // Bars of nothing but light.
    for (const y of [0.35, 0.95, 1.55, 2.15]) m.tube([-e, y, 0], [e, y, 0], 0.07, 0.07, 6, hex('#bff2ff'), 'glow')
    for (let i = 0; i < 4; i++) { const x = -e + 0.6 + i * ((2 * e - 1.2) / 3); m.tube([x, 0.05, 0], [x, 2.45, 0], 0.04, 0.04, 5, hex('#8fd8f0'), 'glow') }
    return m
  }
  if (which === 4) {
    // A wicket, overgrown.
    for (let i = 0; i < n; i++) { const x = -e + (i + 0.5) * (2 * e / n), h = 1.5 + Math.sin((i + 0.5) / n * Math.PI) * 0.6; block(m, x, 0, 0, 0.26, h, 0.12, lit(WOOD, 1.1 + (i % 2) * 0.15)); m.tube([x, h, 0], [x, h + 0.2, 0], 0.17, 0, 4, lit(WOOD, 1.3), 'plain', Math.PI / 4) }
    for (const y of [0.4, 1.15]) m.box(-e, y, 0.05, 2 * e, 0.14, 0.09, WOOD)
    const r = rng(5); for (let i = 0; i < 6; i++) m.blob(-e + 0.2 + r() * (2 * e - 0.4), 0.3 + r() * 1.3, 0.14, 0.24, 0.2, 0.1, lit(LEAF, 0.9 + r() * 0.3), r, 0.2)
    return m
  }
  if (which === 2) {
    // Teeth, or tusks, crossed.
    for (let i = 0; i < n; i++) { const x = -e + (i + 0.5) * (2 * e / n), s = i % 2 ? 1 : -1; m.tube([x, 0, 0], [x + s * 0.5, 2.3 + (i % 3) * 0.25, s * 0.1], 0.17, 0, 6, lit(BONE, 0.85 + (i % 3) * 0.07)) }
    m.tube([-e, 1, 0.1], [e, 1.1, 0.1], 0.1, 0.1, 6, hex('#8a6238'))
    return m
  }
  if (which === 6) {
    // The painted pole, and planks behind it for whoever thinks of ducking under.
    for (let i = 0; i < n; i++) block(m, -e + (i + 0.5) * (2 * e / n), 0, -0.1, 0.4, 1.35 + (i % 2) * 0.1, 0.1, lit(WOOD, 1.05 + (i % 3) * 0.1))
    for (let i = 0; i < 6; i++) m.tube([-e + (i * 2 * e) / 6, 1.15, 0.12], [-e + ((i + 1) * 2 * e) / 6, 1.15, 0.12], 0.12, 0.12, 7, i % 2 ? hex('#f3ead0') : hex('#c8402f'))
    block(m, 0, 0.45, 0.02, 0.8, 0.5, 0.06, hex('#f3ead0')); block(m, 0, 0.66, 0.06, 0.6, 0.08, 0.04, hex('#8a3a2c'))
    return m
  }
  // A portcullis, of iron or of brass.
  const c = which === 5 ? BRASS : which === 3 ? hex('#5a3a34') : IRON
  for (let i = 0; i < n; i++) { const x = -e + (i + 0.5) * (2 * e / n); block(m, x, 0.12, 0, 0.13, 2.5, 0.13, lit(c, 1 + (i % 2) * 0.12)); m.tube([x, 0.12, 0], [x, -0.1, 0], 0.1, 0, 4, c, 'plain', Math.PI / 4); m.tube([x, 2.62, 0], [x, 2.85, 0], 0.1, 0, 4, lit(c, 1.3), 'plain', Math.PI / 4) }
  for (const y of [0.5, 1.25, 2]) m.box(-e, y, -0.09, 2 * e, 0.12, 0.18, lit(c, 1.15))
  m.tube([0, 1.3, 0.1], [0, 1.3, 0.22], 0.36, 0.32, 8, hex('#d9ae4a')); block(m, 0, 1.16, 0.23, 0.09, 0.22, 0.04, hex('#2a1f30'))
  return m
}

/** A post with a board for each way it names, cut to a point at the end that points. */
export function signModel(ways: readonly { way: string }[], region: number): Model {
  const m = new Model(), wood = lit(WOOD, 1.1), pale = hex('#d9bf92')
  m.tube([0, 0, 0], [0, 1.5, 0], 0.085, 0.07, 6, wood); m.tube([0, 1.5, 0], [0, 1.62, 0], 0.12, 0, 6, BUILD[region].spire)
  ways.forEach(({ way }, i) => {
    const y = 1.2 - i * 0.27, s = way === 'east' || way === 'north' ? 1 : -1, slant = way === 'north' ? -0.32 : way === 'south' ? 0.32 : 0
    const on = (x: number, u: number, z: number): V3 => [s * x, y + u, slant * x * 1.6 + 0.09 + z], c = lit(pale, 0.94 + (i % 2) * 0.1)
    const face = (z: number, turn: boolean) => {
      const pts = [on(-0.12, 0, z), on(0.5, 0, z), on(0.66, 0.1, z), on(0.5, 0.2, z), on(-0.12, 0.2, z)]
      if (turn) pts.reverse()
      for (let n = 1; n < 4; n++) m.tri(pts[0], pts[n], pts[n + 1], c)
    }
    face(0.04, s < 0); face(0, s > 0)
    m.quad(on(-0.12, 0.2, 0.04), on(0.5, 0.2, 0.04), on(0.5, 0.2, 0), on(-0.12, 0.2, 0), lit(c, 1.1)); m.quad(on(0.5, 0.2, 0.04), on(-0.12, 0.2, 0.04), on(-0.12, 0.2, 0), on(0.5, 0.2, 0), lit(c, 1.1))
    for (const u of [0.07, 0.13]) { const a = on(0.02, u, 0.045), b = on(0.42, u, 0.045); m.quad(s > 0 ? a : b, s > 0 ? b : a, s > 0 ? [b[0], b[1] + 0.025, b[2]] : [a[0], a[1] + 0.025, a[2]], s > 0 ? [a[0], a[1] + 0.025, a[2]] : [b[0], b[1] + 0.025, b[2]], hex('#6b4a30')) }
  })
  return m
}
