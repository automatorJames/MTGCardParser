import type { House } from '../../world/area.ts'
import { rng } from '../../world/rng.ts'
import { hex, lit, mix } from '../pixels.ts'
import { Builder, type ChimneyKind, type Rect, type V3 } from './kit.ts'
import { about, belonging, signFor } from './things.ts'
import type { Look } from './street.ts'

// Puts a house together as its look says (street.ts), with its north-west ground corner at the origin. It keeps within its footprint, and its
// door is in the middle of its south side, whatever its outline.

/** A house, and where its smoke comes out. */
export interface Built { model: Builder; smoke: V3[] }
/** The ground before its walls on either side of the door, the wall there, the top of the roof and an eave to hang things from: for what there is about it. */
export interface Room { left: V3; right: V3; wide: number; front: number; top: V3; eave: { x0: number; x1: number; y: number; z: number }; wall: number }

const DEEP = 3, FLOOR = 1.25
const WOOD = hex('#8a5f3a'), BONE = hex('#f3ead4')

export function buildHouse({ region, w }: Pick<House, 'region' | 'w'>, look: Look): Built {
  const r = rng(look.seed), b = new Builder(region, r), { c } = b, mid = w / 2, smoke: V3[] = []
  for (let i = 0; i < 4; i++) r()
  const { wall, roof } = look, flip = r() < 0.5 ? -1 : 1
  const kinds: ChimneyKind[] = region === 2 ? ['crooked', 'square', 'pots'] : region === 7 || region === 8 ? ['pipe', 'elbow', 'pots'] : ['square', 'pots', 'pipe', 'square']
  /** A chimney, on the side of the house that is said, or on either. */
  const chimney = (x: number, z: number, from: number, to: number, kind = kinds[Math.floor(r() * kinds.length)]) => { smoke.push(b.chimney(kind, x, z, from, to)) }

  /** What the corners and the face of a wall are made of, in the manner of the land. */
  const dress = ({ x0, x1, z1 }: Rect, y0: number, y1: number) => {
    const h = y1 - y0, wide = x1 - x0, z = z1
    if (region === 0) {
      for (const x of [x0 - 0.02, x1 - 0.1]) b.box(x, y0, z - 0.08, 0.12, h, 0.12, c.trim)
      b.box(x0, y1 - 0.1, z - 0.04, wide, 0.1, 0.08, c.trim)
      if (y0 > 0.5) { b.box(x0, y0, z - 0.04, wide, 0.1, 0.08, c.trim); for (const [a, e] of [[x0 + 0.08, x0 + 0.42], [x1 - 0.08, x1 - 0.42]]) b.beam([a, y0 + 0.1, z + 0.01], [e, y1 - 0.1, z + 0.01], 0.05, c.trim) }
    } else if (region === 1) for (let y = y0 + 0.2; y < y1 - 0.05; y += 0.2) b.box(x0 - 0.01, y, z - 0.03, wide + 0.02, 0.03, 0.045, lit(wall, 0.84))
    else if (region === 2) { for (let i = 0; i < 3; i++) { const x = x0 + 0.15 + r() * (wide - 0.6), y = y0 + 0.25 + r() * (h - 0.4); b.box(x, y, z - 0.02, 0.4, 0.07, 0.035, lit(wall, 0.7)) } b.beam([x0 + 0.04, y0, z], [x0 + 0.1, y1, z], 0.06, c.trim); b.beam([x1 - 0.04, y0, z], [x1 - 0.12, y1, z], 0.06, c.trim) }
    else if (region === 3) for (let x = x0 + 0.2; x < x1 - 0.1; x += 0.36) b.tube([x, y1 - 0.2, z - 0.05], [x, y1 - 0.2, z + 0.13], 0.05, 0.05, 5, c.trim)
    else if (region === 4) { for (let y = y0 + 0.12; y < y1; y += 0.24) for (const x of [x0, x1]) b.tube([x, y, z - 0.1], [x, y, z + 0.1], 0.115, 0.115, 6, y % 0.48 < 0.24 ? lit(WOOD, 1.15) : WOOD); for (let y = y0 + 0.24; y < y1 - 0.05; y += 0.24) b.box(x0, y - 0.015, z - 0.03, wide, 0.03, 0.04, lit(wall, 0.72)) }
    else if (region === 5) { if (y0 < 0.1) b.box(x0 - 0.03, 0, z - 0.03, wide + 0.06, 0.5, 0.05, c.stone, 'brick') }
    else if (region === 6) for (const [x, s] of [[x0, 1], [x1, -1]]) { b.tube([x, y0, z], [x + s * 0.05, y0 + h * 0.55, z + 0.05], 0.08, 0.065, 6, BONE); b.tube([x + s * 0.05, y0 + h * 0.55, z + 0.05], [x, y1, z], 0.065, 0.09, 6, BONE) }
    else if (region === 7) { for (const y of [y0 + 0.02, y1 - 0.12]) { b.box(x0 - 0.02, y, z - 0.03, wide + 0.04, 0.1, 0.06, c.trim); for (let x = x0 + 0.12; x < x1; x += 0.34) b.box(x, y + 0.03, z + 0.025, 0.05, 0.05, 0.02, c.spire) } }
    else { for (let x = x0 + wide / 3; x < x1 - 0.1; x += wide / 3) b.box(x, y0, z - 0.03, 0.03, h, 0.045, lit(wall, 0.78)); b.box(x0 - 0.02, y1 - 0.1, z - 0.03, wide + 0.04, 0.08, 0.06, c.spire) }
  }
  /** Windows over so much of a wall that faces south, but none where the door is. */
  const windows = (x0: number, x1: number, z: number, y: number, kind = look.window, many = Math.max(1, Math.floor((x1 - x0) / 0.92))) => {
    for (let i = 0; i < many; i++) {
      const x = x0 + ((i + 0.5) / many) * (x1 - x0)
      if (y < 1 && Math.abs(x - mid) < 0.72) continue
      b.window(kind, x, y, z, { shutters: look.shutters && kind !== 'round' && (x1 - x0) / many > 0.9 ? look.door : undefined, box: look.boxes ? look.bright : undefined })
    }
  }
  const skin = region === 7 || region === 3 ? 'brick' : 'plain'
  const walls = (q: Rect, y0: number, y1: number, color = wall) => {
    b.box(q.x0, y0, q.z0, q.x1 - q.x0, y1 - y0, q.z1 - q.z0, color, skin)
    if (y0 < 0.05) b.box(q.x0 - 0.04, 0, q.z0 - 0.04, q.x1 - q.x0 + 0.08, 0.2, q.z1 - q.z0 + 0.08, c.stone, 'brick')
    dress(q, y0, y1)
    // One to either side, for whoever looks along the street.
    const y = y0 + 0.5, z = (q.z0 + q.z1) / 2
    if (y1 - y0 > 0.9) for (const [x, a] of [[q.x1, Math.PI / 2], [q.x0, -Math.PI / 2]]) b.turned(x, z, a, () => b.window(look.window === 'wide' ? 'square' : look.window, x, y, z))
  }
  /** The roof of a block, of the kind it has or another. */
  const top = (q: Rect, y: number, rise: number, how: 'ridge' | 'point' | 'flat' | 'shed' = 'ridge', ns = false, color = roof): number => {
    if (how === 'ridge') b.ridged(look.ridged, q, y, rise, color, wall, ns)
    else if (how === 'point') { const s = Math.min(q.x1 - q.x0, q.z1 - q.z0) / 2; b.hipped(look.pointed, q, y, Math.min(rise, s * 1.9), color) }
    else if (how === 'shed') {
      const o = 0.14, a: V3 = [q.x0 - o, y - 0.05, q.z1 + o], e: V3 = [q.x1 + o, y - 0.05, q.z1 + o], f: V3 = [q.x1 + o, y + rise, q.z0 - 0.02], g: V3 = [q.x0 - o, y + rise, q.z0 - 0.02]
      b.quad(a, e, f, g, color, 'roof'); b.box(q.x0 - o, y - 0.13, q.z1 + o - 0.03, q.x1 - q.x0 + o * 2, 0.09, 0.03, lit(color, 0.72))
      for (const x of [q.x0, q.x1]) { const t: [V3, V3, V3] = [[x, y, q.z1], [x, y, q.z0], [x, y + rise, q.z0]]; b.tri(...t, wall); b.tri(t[2], t[1], t[0], wall) }
      b.quad([q.x1, y, q.z0], [q.x0, y, q.z0], [q.x0, y + rise, q.z0], [q.x1, y + rise, q.z0], wall)
    } else {
      b.box(q.x0 - 0.05, y, q.z0 - 0.05, q.x1 - q.x0 + 0.1, 0.06, q.z1 - q.z0 + 0.1, lit(roof, 1.05), 'roof')
      const n = Math.round((q.x1 - q.x0) / 0.4), s = (q.x1 - q.x0 + 0.1) / n
      b.box(q.x0 - 0.06, y, q.z1 - 0.06, q.x1 - q.x0 + 0.12, 0.16, 0.13, lit(wall, 1.05)); for (const x of [q.x0 - 0.06, q.x1 - 0.06]) b.box(x, y, q.z0, 0.12, 0.16, q.z1 - q.z0, lit(wall, 1.05))
      for (let i = 0; i < n; i += 2) b.box(q.x0 - 0.05 + i * s, y + 0.16, q.z1 - 0.06, s, 0.15, 0.13, lit(wall, 1.05))
      return y + 0.3
    }
    return y + rise
  }
  const flatland = region === 3 || region === 6 || region === 8
  const door = (z: number, kind = look.doorKind) => b.door(kind, mid, z, look.door)
  const room = (x0: number, x1: number, front: number, peak: V3, eave: number): Room => ({ left: [(x0 + 0.1 + mid - 0.5) / 2, 0, front], right: [(mid + 0.5 + x1 - 0.1) / 2, 0, front], wide: mid - 0.6 - x0, front, top: peak, eave: { x0, x1, y: eave, z: front }, wall: eave })
  const L = 0.15, R = w - 0.15, B = 0.15, Fr = DEEP - 0.5
  let at: Room

  switch (look.form) {
    case 'front': {
      // The empty shop at the end of the street: one great window, and a flat face for its board.
      const q = { x0: L, z0: B, x1: R, z1: DEEP - 0.15 }
      walls(q, 0, 1.75); door(q.z1, 'half'); top(q, 1.75, 1.2)
      for (const x of [0.62, w - 0.62]) b.window('wide', x, 0.55, q.z1, { w: 0.6 })
      at = room(L, R, q.z1, [mid, 2.9, 1.5], 1.6); chimney(w * 0.75, 0.9, 1.9, 3.4, 'square')
      break
    }
    case 'shop': {
      const q = { x0: L, z0: B, x1: R, z1: Fr }, h = look.way === 1 ? 2.2 : 1.7
      walls(q, 0, h); door(Fr, look.doorKind === 'round' ? 'plain' : look.doorKind)
      if (look.way === 0) { top(q, h, 1.35); dormer(mid, h + 0.35, Fr - 0.3) }
      else if (look.way === 1) {
        // A false front in steps, taller than what is behind it.
        top(q, h, 0.9, 'shed')
        for (let i = 0; i < 4; i++) { const s = (q.x1 - q.x0) * (0.5 - i * 0.12); b.box(mid - s, h - 0.15 + i * 0.34, Fr - 0.08, s * 2, 0.35, 0.14, lit(wall, 1.03), skin); b.box(mid - s - 0.04, h + 0.16 + i * 0.34, Fr - 0.1, s * 2 + 0.08, 0.06, 0.2, c.trim) }
        b.window('round', mid, h + 0.12, Fr + 0.06)
      } else top(q, h, 1.5, 'point')
      // Two shop windows, full of cards, under a striped awning.
      for (const s of [-1, 1]) {
        const x = mid + s * (w / 4 + 0.2), wide = Math.min(0.78, w / 2 - 0.72)
        b.box(x - wide / 2 - 0.07, 0.28, Fr - 0.02, wide + 0.14, 0.82, 0.12, c.trim); b.box(x - wide / 2, 0.36, Fr, wide, 0.66, 0.12, c.glow, 'glow')
        for (let i = 0; i < 3; i++) for (let k = 0; k < 2; k++) b.box(x - wide / 2 + 0.06 + (i * wide) / 3, 0.42 + k * 0.3, Fr + 0.115, wide / 3 - 0.09, 0.22, 0.02, [look.door, look.roof, look.bright][(i + k) % 3])
      }
      const n = Math.round((R - L) / 0.24), s = (R - L) / n
      for (let i = 0; i < n; i++) { const x = L + i * s, k = i % 2 ? hex('#f6efdf') : look.bright; if (Math.abs(x + s / 2 - mid) < 0.4) continue; b.quad([x, 1.16, Fr + 0.46], [x + s, 1.16, Fr + 0.46], [x + s, 1.5, Fr], [x, 1.5, Fr], k); b.box(x, 1.05, Fr + 0.44, s, 0.12, 0.02, k) }
      if (h > 2) windows(L, R, Fr, 1.5, look.window === 'wide' ? 'square' : look.window)
      at = room(L, R, Fr, [mid, h + 1.3, 1.2], h); chimney(mid + flip * (w * 0.28), 0.8, h, h + 1.5)
      break
    }
    case 'inn': {
      const q = { x0: L + 0.05, z0: B, x1: R - 0.05, z1: DEEP - 0.55 }, up = { x0: L - 0.05, z0: B, x1: R + 0.05, z1: DEEP - 0.3 }, h = 2.6
      walls(q, 0, 1.3); door(q.z1, look.doorKind === 'round' ? 'arched' : look.doorKind); windows(q.x0, q.x1, q.z1, 0.45, 'wide', 3)
      if (look.way === 1) {
        // A gallery along the front, with the rooms behind it.
        walls(q, 1.3, h); windows(q.x0, q.x1, q.z1, 1.75, look.window, 4)
        b.box(L, 1.26, q.z1, R - L, 0.09, 0.45, lit(c.trim, 1.3)); for (let i = 0; i <= 12; i++) b.box(L + (i * (R - L - 0.05)) / 12, 1.35, DEEP - 0.16, 0.05, 0.3, 0.05, c.trim); b.box(L, 1.63, DEEP - 0.18, R - L, 0.06, 0.09, c.trim)
        for (const x of [L, R - 0.09]) b.box(x, 0, DEEP - 0.2, 0.09, h, 0.09, c.trim)
        top({ ...q, z1: DEEP - 0.25 }, h, 1.3, region === 6 || region === 8 ? 'point' : 'ridge')
      } else {
        // The upper floor stands out over the lower.
        walls(up, 1.3, h); windows(up.x0, up.x1, up.z1, 1.72, look.window, 4); for (let i = 0; i < 6; i++) b.box(L + 0.1 + i * ((R - L - 0.32) / 5), 1.16, q.z1 - 0.1, 0.12, 0.15, 0.34, c.trim)
        if (look.way === 0) top(up, h, 1.35)
        else for (const [a, e] of [[up.x0, mid], [mid, up.x1]]) { top({ ...up, x0: a, x1: e }, h, 1.25, 'ridge', true); b.window('round', (a + e) / 2, h + 0.12, up.z1) }
      }
      at = room(L, R, q.z1, [mid, h + 1.35, 1.2], 1.2)
      chimney(0.75, 0.9, h, h + 1.75, region === 2 ? 'crooked' : 'square'); chimney(w - 0.75, 0.9, h, h + 1.55)
      break
    }
    case 'hall': {
      const z = DEEP - 0.45, q = { x0: L, z0: B, x1: R, z1: z }
      if (look.way === 0) {
        // Low walls, and a great roof whose beams cross at the ends.
        walls(q, 0, 1.75); top(q, 1.75, 2); for (const x of [L - 0.18, R + 0.18]) for (const s of [-1, 1]) b.beam([x, 3.4, 1.35 + s * 0.35], [x, 4.15, 1.35 - s * 0.35], 0.06, c.trim)
        porchOver(1.5, z, 1.7)
      } else if (look.way === 1) {
        // Pillars, and a gable over them.
        const back = { ...q, z1: z - 0.35 }
        walls(back, 0, 2.1); b.box(L - 0.05, 0, back.z1, R - L + 0.1, 0.12, 0.72, c.stone, 'brick')
        for (const x of [0.42, 1.18, w - 1.18, w - 0.42]) { b.tube([x, 0.12, z], [x, 2, z], 0.15, 0.12, 8, lit(c.stone, 1.12)); b.box(x - 0.19, 0.1, z - 0.19, 0.38, 0.1, 0.38, c.stone); b.box(x - 0.19, 1.96, z - 0.19, 0.38, 0.1, 0.38, c.stone) }
        b.box(L - 0.05, 2.05, B, R - L + 0.1, 0.16, z - B + 0.2, c.stone); b.ridged('gable', { ...q, z1: z + 0.12 }, 2.2, 1.15, roof, lit(wall, 1.06), true)
        b.disc(mid, 2.62, z + 0.1, 0.3, 0.05, c.spire); b.disc(mid, 2.62, z + 0.12, 0.2, 0.06, look.bright)
      } else {
        // A round roof between two stout towers.
        walls({ ...q, x0: 0.7, x1: w - 0.7 }, 0, 1.9); top({ ...q, x0: 0.6, x1: w - 0.6 }, 1.9, 1.5, region === 2 || region === 7 ? 'ridge' : 'point')
        for (const x of [0.62, w - 0.62]) { b.tube([x, 0, z - 0.45], [x, 2.7, z - 0.45], 0.48, 0.44, 9, lit(wall, 0.96), 'brick'); b.round(region === 3 ? 'mansard' : look.pointed, x, z - 0.45, 2.7, 0.56, 0.95, roof, 9); b.window('slit', x, 1.6, z + 0.0) }
      }
      const back = look.way === 1 ? z - 0.35 : z
      door(back, 'double'); if (look.way !== 2) windows(L, R, back, 0.5, 'tall', 4)
      for (const s of [-1, 1]) {
        // The banners of the hall, each with a blade on it.
        const x = mid + s * (look.way === 1 ? 0.62 : 0.78), y = look.way === 0 ? 0.42 : 0.75, k = look.way === 1 ? back + 0.02 : back + 0.03
        b.box(x - 0.16, y + 0.92, k, 0.32, 0.05, 0.07, c.trim); b.box(x - 0.13, y, k, 0.26, 0.92, 0.03, look.bright); b.tri([x - 0.13, y, k + 0.03], [x, y - 0.14, k + 0.03], [x + 0.13, y, k + 0.03], look.bright)
        b.box(x - 0.02, y + 0.3, k + 0.03, 0.04, 0.42, 0.015, hex('#f6f2e6')); b.box(x - 0.08, y + 0.28, k + 0.03, 0.16, 0.04, 0.02, hex('#4a4250'))
      }
      at = room(L, R, back, [mid, look.way === 0 ? 3.75 : 3.3, 1.3], 1.4); chimney(w * 0.72, 0.8, 1.9, look.way === 0 ? 3.7 : 3.6)
      break
    }
    case 'forge': {
      // A stone house on one side and the open forge on the other, under one lean roof.
      const right = flip > 0, q = { x0: right ? L : 1.05, z0: B, x1: right ? w - 1.05 : R, z1: Fr }, f0 = right ? w - 1.05 : L, f1 = right ? R : 1.05, fx = (f0 + f1) / 2
      walls(q, 0, 1.75, mix(wall, c.stone, 0.5)); door(Fr, 'planks'); if (look.way === 1 && flatland) top(q, 1.75, 0, 'flat'); else top(q, 1.75, 1.15, look.way === 2 ? 'point' : 'ridge', look.way === 1)
      for (const x of right ? [0.6] : [w - 0.6]) b.window('square', x, 0.55, Fr)
      b.box(f0, 0, B, f1 - f0, 1.3, 1.1, lit(c.stone, 0.85), 'brick'); b.box(f0 + 0.18, 0.3, B + 1.08, f1 - f0 - 0.36, 0.5, 0.05, c.glow, 'glow'); b.box(f0 + 0.12, 0.8, B + 1.05, f1 - f0 - 0.24, 0.09, 0.14, c.stone)
      b.quad([f0 - 0.08, 1.35, Fr + 0.12], [f1 + 0.08, 1.35, Fr + 0.12], [f1 + 0.08, 1.72, 0.6], [f0 - 0.08, 1.72, 0.6], lit(roof, 0.9), 'roof'); b.box(f0 - 0.08, 1.27, Fr + 0.09, f1 - f0 + 0.16, 0.08, 0.04, c.trim); b.box(right ? f1 - 0.09 : f0, 0, Fr - 0.02, 0.09, 1.3, 0.09, c.trim)
      const iron = hex('#4a4854'); b.tube([fx, 0, 2.15], [fx, 0.3, 2.15], 0.16, 0.13, 7, WOOD); b.box(fx - 0.2, 0.3, 2.06, 0.4, 0.14, 0.18, iron); b.tube([fx + 0.2, 0.4, 2.15], [fx + 0.36, 0.4, 2.15], 0.07, 0.01, 6, iron)
      chimney(fx, 0.75, 1.3, 3.1 + look.way * 0.2, 'forge'); at = room(q.x0, q.x1, Fr, [(q.x0 + q.x1) / 2, 2.9, 1.3], 1.6)
      break
    }
    case 'chapel': {
      const q = { x0: mid - 0.95, z0: B, x1: mid + 0.95, z1: Fr }, gallery = look.name === 'The Gallery', tx = mid + flip * (w / 2 - 0.55), pale = lit(wall, 1.05)
      if (gallery) {
        // Panes of glass in the roof, for the light, and a gilded frame over the door.
        const g = { ...q, x0: L, x1: R }
        walls(g, 0, 1.9, pale); top(g, 1.9, 0, 'flat'); b.box(mid - 0.75, 1.95, 0.6, 1.5, 0.4, 1.3, c.trim); b.ridged('gable', { x0: mid - 0.7, z0: 0.65, x1: mid + 0.7, z1: 1.85 }, 2.35, 0.55, lit(c.glow, 0.95), c.trim, false, 0.05)
        door(Fr, 'arched'); const gold = hex('#e6b94c'); b.box(mid - 0.42, 1.28, Fr, 0.84, 0.54, 0.05, gold); b.box(mid - 0.35, 1.35, Fr + 0.04, 0.7, 0.4, 0.03, hex('#8ec6e6')); b.tri([mid - 0.35, 1.35, Fr + 0.075], [mid + 0.35, 1.35, Fr + 0.075], [mid - 0.08, 1.66, Fr + 0.075], hex('#5a8f5a')); b.disc(mid + 0.2, 1.62, Fr + 0.06, 0.06, 0.02, hex('#fff0b0'))
        for (const s of [-1, 1]) { const x = mid + s * (w / 4 + 0.22); b.box(x - 0.24, 0.45, Fr, 0.48, 0.72, 0.05, gold); b.box(x - 0.18, 0.51, Fr + 0.04, 0.36, 0.6, 0.03, s > 0 ? hex('#c86a6a') : hex('#6a78c8')); b.disc(x, 0.86, Fr + 0.05, 0.11, 0.03, hex('#f3dcc0')) }
        at = room(L, R, Fr, [mid, 2.9, 1.2], 1.9)
        break
      }
      walls(q, 0, 1.7, pale); b.ridged(region === 7 || region === 8 ? 'barrel' : region === 2 ? 'flared' : 'gable', q, 1.7, 1.5, roof, pale, true); door(Fr, 'arched')
      b.disc(mid, 2.0, Fr - 0.01, 0.36, 0.05, c.trim, 'plain', 12); b.disc(mid, 2.0, Fr, 0.28, 0.06, c.glow, 'glow', 12); for (let i = 0; i < 3; i++) { const a = (i * Math.PI) / 3; b.beam([mid - Math.cos(a) * 0.28, 2 - Math.sin(a) * 0.28, Fr + 0.06], [mid + Math.cos(a) * 0.28, 2 + Math.sin(a) * 0.28, Fr + 0.06], 0.02, c.trim) }
      if (look.way === 0) {
        // A tower at its side.
        b.box(tx - 0.4, 0, 0.7, 0.8, 3, 0.8, pale, 'brick'); for (const y of [1.4, 2.3]) b.window('arched', tx, y, 1.5); b.box(tx - 0.46, 3, 0.64, 0.92, 0.08, 0.92, c.trim); b.hipped(look.pointed, { x0: tx - 0.4, z0: 0.7, x1: tx + 0.4, z1: 1.5 }, 3.12, 1.3, c.spire, 0.08)
      } else if (look.way === 1) {
        // A small belfry astride the ridge.
        for (const [u, v] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) b.box(mid + u * 0.24 - 0.04, 2.9, 1.9 + v * 0.24 - 0.04, 0.08, 0.85, 0.08, c.trim)
        b.box(mid - 0.34, 2.8, 1.56, 0.68, 0.2, 0.68, c.trim); b.tube([mid, 3.22, 1.9], [mid, 3.52, 1.9], 0.19, 0.08, 8, hex('#e6b94c')); b.hipped('witch', { x0: mid - 0.28, z0: 1.62, x1: mid + 0.28, z1: 2.18 }, 3.75, 0.95, c.spire, 0.08)
      } else {
        // The bell hangs in the gable wall, which is carried up for it.
        for (const x of [mid - 0.4, mid + 0.22]) b.box(x, 2.6, Fr - 0.2, 0.18, 1, 0.2, pale, 'brick'); b.box(mid - 0.46, 3.55, Fr - 0.24, 0.92, 0.14, 0.28, c.trim); b.tube([mid, 3.05, Fr - 0.1], [mid, 3.4, Fr - 0.1], 0.19, 0.08, 8, hex('#e6b94c')); b.ridged('gable', { x0: mid - 0.4, z0: Fr - 0.2, x1: mid + 0.4, z1: Fr }, 3.68, 0.35, c.spire, pale, true, 0.08)
      }
      for (const s of [-1, 1]) for (const z of [0.7, 1.4]) b.turned(mid + s * 0.95, z, (s * Math.PI) / 2, () => b.window('arched', mid + s * 0.95, 0.65, z))
      at = room(mid - 0.95 - (w - 1.9) / 2, R, Fr, [mid, 3.2, 1.2], 1.6); at.eave.x0 = q.x0; at.eave.x1 = q.x1
      break
    }
    case 'narrow': {
      const half = Math.min(1.05, mid - 0.25), q = { x0: mid - half, z0: 0.35, x1: mid + half, z1: Fr }, h = 2 * FLOOR + 0.15
      const all = () => { walls(q, 0, h); door(Fr); windows(q.x0, q.x1, Fr, 1.7, look.window, 2); b.window('round', mid, h + 0.25, Fr); if (flatland && look.way === 0) top(q, h, 0, 'flat'); else top(q, h, 1.75, 'ridge', true) }
      if (region === 2) bent(all, 0.1); else all()
      at = room(L, R, Fr, [mid, h + 1.7, 1.3], h); at.eave.x0 = q.x0; at.eave.x1 = q.x1; chimney(mid + flip * 0.72, 1, h, h + 1.5)
      break
    }
    case 'long': {
      const q = { x0: L, z0: B, x1: R, z1: Fr - 0.1 }
      walls(q, 0, 1.5); door(q.z1); windows(L, R, q.z1, 0.5, look.window === 'tall' || look.window === 'slit' ? 'square' : look.window, 3)
      if (flatland) top(q, 1.5, 0.75, 'point'); else top(q, 1.5, 1.1)
      for (const x of [L + 0.02, R - 0.1]) b.box(x, 0, q.z1 + 0.06, 0.08, 1.4, 0.08, c.trim)
      at = room(L, R, q.z1, [mid, flatland ? 2.25 : 2.6, 1.2], 1.4); chimney(mid + flip * w * 0.33, 1.1, 1.3, 2.95); if (w > 3) chimney(mid - flip * w * 0.3, 1.1, 1.3, 2.8)
      break
    }
    case 'cross': {
      const wing = flip > 0 ? { x0: w - 1.15, z0: 0.6, x1: R, z1: DEEP - 0.2 } : { x0: L, z0: 0.6, x1: 1.15, z1: DEEP - 0.2 }, q = { x0: L, z0: B, x1: R, z1: Fr - 0.25 }, x = (wing.x0 + wing.x1) / 2
      walls(q, 0, 1.45); top(q, 1.45, 1.35); door(q.z1); walls(wing, 0, 2); b.ridged(look.ridged === 'barrel' ? 'barrel' : 'gable', wing, 2, 1.15, lit(roof, 1.08), wall, true)
      b.window(look.window, x, 0.5, wing.z1, { box: look.boxes ? look.bright : undefined }); b.window(look.window === 'wide' ? 'square' : look.window, x, 1.45, wing.z1); b.window('square', mid - flip * (mid - 0.55), 0.55, q.z1)
      at = room(L, R, q.z1, [mid - flip * 0.5, 2.8, 1.1], 1.4); at.wide = 0.6; at[flip > 0 ? 'right' : 'left'] = at[flip > 0 ? 'left' : 'right']
      chimney(mid - flip * w * 0.3, 0.9, 1.6, 3.35)
      break
    }
    case 'tower': {
      const tx = flip > 0 ? w - 0.72 : 0.72, q = flip > 0 ? { x0: L, z0: B, x1: w - 0.55, z1: Fr } : { x0: 0.55, z0: B, x1: R, z1: Fr }, tall = 3 + look.way * 0.25
      const all = () => {
        walls(q, 0, 1.4); door(Fr); top(q, 1.4, 1.15, flatland ? 'point' : 'ridge'); b.window(look.window, mid - flip * (mid - 0.55), 0.5, Fr)
        if (look.way === 1) { b.box(tx - 0.52, 0, 1, 1.04, tall, 1.04, lit(wall, 0.96), 'brick'); b.hipped(look.pointed, { x0: tx - 0.52, z0: 1, x1: tx + 0.52, z1: 2.04 }, tall, 1.35, lit(roof, 1.06), 0.12); b.window('arched', tx, tall - 0.85, 2.04); b.window('slit', tx, 1.3, 2.04) }
        else { b.tube([tx, 0, 1.5], [tx, tall, 1.5], 0.6, 0.5, 10, lit(wall, 0.96), skin); b.tube([tx, tall - 0.9, 1.5], [tx, tall, 1.5], 0.56, 0.6, 10, lit(wall, 1.04)); b.round(look.pointed, tx, 1.5, tall, 0.72, 1.3, lit(roof, 1.06)); b.window('round', tx, tall - 0.72, 2.06); b.window('slit', tx, 1.05, 2.05); b.tube([tx, tall - 0.95, 1.5], [tx, tall - 0.88, 1.5], 0.62, 0.62, 10, c.trim) }
      }
      if (region === 2) bent(all, 0.09); else all()
      at = room(L, R, Fr, [mid - flip * 0.5, 2.5, 1.3], 1.35); at.wide = 0.6; at[flip > 0 ? 'right' : 'left'] = at[flip > 0 ? 'left' : 'right']; chimney(mid - flip * w * 0.3, 0.8, 1.5, 3)
      break
    }
    case 'porch': {
      const q = { x0: L, z0: B, x1: R, z1: DEEP - 0.8 }, h = look.way === 1 ? 2.75 : 2
      walls(q, 0, h); if (look.way === 2 || flatland) top(q, h, 1.2, 'point'); else top(q, h, 1.35)
      door(q.z1); windows(L, R, q.z1, 0.5); if (h > 2) windows(L, R, q.z1, 2.02, look.window, 3)
      // The boards, the roof over them and a rail on either side of the way in.
      b.box(L, 0, q.z1, R - L, 0.13, 0.66, lit(WOOD, 1.25)); const n = lit(roof, 1.1), y = 1.72
      b.quad([L - 0.08, y - 0.12, DEEP - 0.3], [R + 0.08, y - 0.12, DEEP - 0.3], [R + 0.08, y + 0.18, q.z1], [L - 0.08, y + 0.18, q.z1], n, 'roof'); b.box(L - 0.08, y - 0.2, DEEP - 0.33, R - L + 0.16, 0.08, 0.04, lit(n, 0.72))
      for (const x of [L, mid - 0.55, mid + 0.47, R - 0.08]) b.box(x, 0.13, DEEP - 0.36, 0.08, y - 0.3, 0.08, c.trim)
      for (const [a, e] of [[L, mid - 0.5], [mid + 0.5, R]]) { b.box(a, 0.48, DEEP - 0.22, e - a, 0.05, 0.05, c.trim); for (let x = a + 0.14; x < e - 0.05; x += 0.16) b.box(x, 0.13, DEEP - 0.21, 0.035, 0.36, 0.035, c.trim) }
      const s = mid - flip * (mid - 0.6); b.box(s - 0.18, 0.36, q.z1 + 0.2, 0.36, 0.06, 0.3, WOOD); b.box(s - 0.18, 0.4, q.z1 + 0.16, 0.36, 0.42, 0.05, WOOD); for (const u of [-0.16, 0.12]) b.beam([s + u, 0.15, q.z1 + 0.56], [s + u, 0.36, q.z1 + 0.2], 0.03, c.trim)
      at = room(L, R, DEEP - 0.3, [mid, h + 1.2, 1], y - 0.1); at.left[2] = at.right[2] = q.z1 + 0.02; at.left[1] = at.right[1] = 0.13; chimney(mid + flip * w * 0.3, 0.7, h, h + 1.6)
      break
    }
    case 'stair': {
      const s = flip, q = s > 0 ? { x0: L, z0: B, x1: w - 0.85, z1: Fr } : { x0: 0.85, z0: B, x1: R, z1: Fr }, side = s > 0 ? q.x1 : q.x0, h = 2 * FLOOR + 0.1, x0 = s > 0 ? side : side - 0.62
      walls(q, 0, h); door(Fr); windows(q.x0, q.x1, Fr, 1.7, look.window, 2); if (flatland) top(q, h, 0, 'flat'); else top(q, h, 1.2)
      // Up the side, to a door of its own under a little roof.
      for (let i = 0; i < 8; i++) b.box(x0, 0, DEEP - 0.4 - i * 0.2, 0.62, 0.17 * (i + 1), 0.21, i % 2 ? c.stone : lit(c.stone, 1.12), 'brick')
      b.box(x0, 0, B + 0.1, 0.62, 1.37, 0.85, c.stone, 'brick'); for (let i = 0; i < 5; i++) b.box(s > 0 ? x0 + 0.57 : x0, 0.2 + i * 0.3, DEEP - 0.42 - i * 0.36, 0.05, 0.42, 0.05, c.trim); b.beam([s > 0 ? x0 + 0.6 : x0 + 0.03, 0.62, DEEP - 0.4], [s > 0 ? x0 + 0.6 : x0 + 0.03, 1.85, 1.1], 0.03, c.trim)
      b.turned(side, 0.65, (s * Math.PI) / 2, () => { b.box(side - 0.25, 1.37, 0.65, 0.5, 0.85, 0.05, look.bright); b.box(side - 0.1, 1.85, 0.69, 0.2, 0.2, 0.03, c.glow, 'glow') })
      at = room(q.x0, q.x1, Fr, [(q.x0 + q.x1) / 2, h + (flatland ? 0.2 : 1.15), 1.3], h); at[s > 0 ? 'right' : 'left'] = at[s > 0 ? 'left' : 'right']; chimney((q.x0 + q.x1) / 2 - s * 0.5, 0.8, h, h + 1.6)
      break
    }
    case 'round': {
      const rad = 1.22, z = 1.3, h = 1.45 + look.way * 0.3, front = z + rad
      b.tube([mid, 0, z], [mid, h, z], rad, rad * (region === 3 ? 0.9 : 0.97), 14, wall, skin); b.tube([mid, 0, z], [mid, 0.22, z], rad + 0.05, rad + 0.04, 14, c.stone, 'brick'); b.tube([mid, h - 0.1, z], [mid, h, z], rad + 0.03, rad + 0.03, 14, c.trim)
      b.round(look.pointed, mid, z, h, rad + 0.24, look.pointed === 'dome' ? 1.05 : 1.75, roof, 14); door(front)
      for (const a of [-0.95, 0.95]) b.turned(mid, z, a, () => b.window(look.window === 'wide' ? 'square' : look.window, mid, 0.55, front - 0.02, { box: look.boxes ? look.bright : undefined }))
      if (w > 3) { const x = flip > 0 ? w - 0.82 : 0.1; b.box(x, 0, 0.4, 0.72, 1, 1.5, lit(wall, 0.92), skin); b.quad([x - 0.05, 0.95, 2], [x + 0.77, 0.95, 2], [x + 0.77, 1.35, 0.35], [x - 0.05, 1.35, 0.35], lit(roof, 0.9), 'roof'); b.window('slit', x + 0.36, 0.35, 1.9) }
      at = room(L, R, 2.15, [mid, h + (look.pointed === 'dome' ? 1 : 1.7), z], h); at.wide = 0.55; chimney(mid + flip * 0.7, 0.8, h + 0.2, h + 1.6)
      break
    }
    case 'crooked': {
      const q = { x0: L + 0.2, z0: B, x1: R - 0.2, z1: Fr - 0.15 }, up = { x0: L, z0: B, x1: R, z1: Fr }
      bent(() => { walls(q, 0, 1.3); door(q.z1); windows(q.x0, q.x1, q.z1, 0.5); walls(up, 1.3, 2.35, lit(wall, 1.05)); for (let i = 0; i < 5; i++) b.box(L + 0.08 + i * ((R - L - 0.28) / 4), 1.18, q.z1 - 0.1, 0.12, 0.13, 0.28, c.trim); windows(L, R, Fr, 1.65, look.window, 3); top(up, 2.35, 1.6, look.way === 1 ? 'point' : 'ridge', look.way === 2) }, 0.17)
      at = room(L, R, q.z1, [mid + flip * 0.3, 3.9, 1.3], 1.15); chimney(mid + flip * 0.9, 0.8, 2.2, 4.1, 'crooked')
      break
    }
    case 'sunk': {
      // A mound with a door in it, and whatever grows there growing on it.
      const turf = [hex('#a9b34e'), hex('#68b69b'), hex('#575a52'), hex('#b0714c'), hex('#6fa84c'), hex('#8d7a72'), hex('#d8cfbd'), hex('#7c866f'), hex('#adb2ba')][region], z = 1.35
      // A long one is no deeper for it.
      const flat = Math.min(1, 1.3 / (w / 2 - 0.08)), mound = (draw: () => void) => b.moved(draw, ([x, y, o]) => [x, y, z + (o - z) * flat])
      mound(() => b.round('dome', mid, z, 0, w / 2 - 0.08, 1.75, turf, 14, 'plain')); b.box(mid - 0.75, 0, 1.6, 1.5, 1.5, Fr - 1.6, wall, skin); dress({ x0: mid - 0.75, z0: 1.6, x1: mid + 0.75, z1: Fr }, 0, 1.5)
      b.ridged(look.ridged === 'gable' ? 'gable' : 'barrel', { x0: mid - 0.75, z0: 1.1, x1: mid + 0.75, z1: Fr }, 1.5, 0.55, roof, wall, true, 0.08); door(Fr, 'round')
      mound(() => { for (const s of [-1, 1]) b.turned(mid, z, s * 0.98, () => b.window('round', mid, 0.35, z + w / 2 - 0.22)) })
      for (let i = 0; i < 9; i++) { const a = 2 + r() * 5.4, d = 0.35 + r() * 0.5, x = mid + Math.cos(a) * d * (w / 2), y = 1.75 * Math.sqrt(Math.max(0, 1 - d * d)) - 0.04, k = region === 5 ? hex('#b0609c') : i % 3 ? lit(turf, 1.15) : look.bright; b.ball(x, y, z + Math.sin(a) * d * 1.2, region === 5 ? 0.13 : 0.09, k, 0.8) }
      at = room(L, R, 2.25, [mid, 1.95, 1.3], 1.3); at.wide = 0.5; chimney(mid + flip * 0.62, 0.9, 1.2, 2.55)
      break
    }
    case 'stack': {
      const q = { x0: L, z0: B, x1: R, z1: Fr }, a = flip > 0 ? [w * 0.34, R - 0.05] : [L + 0.05, w * 0.66], up = { x0: a[0], z0: 0.25, x1: a[1], z1: Fr - 0.55 }, x = (a[0] + a[1]) / 2, peak = { x0: x - 0.5, z0: 0.35, x1: x + 0.5, z1: 1.35 }
      const all = () => {
        walls(q, 0, 1.4); door(Fr); windows(L, R, Fr, 0.5); top(q, 1.4, 0, 'flat'); walls(up, 1.45, 2.5, lit(wall, 1.06)); b.window(look.window, x, 1.85, up.z1)
        if (look.way === 0 || !flatland) top(up, 2.5, 1, flatland ? 'point' : look.way === 1 ? 'shed' : 'ridge'); else { top(up, 2.5, 0, 'flat'); walls(peak, 2.55, 3.3, lit(wall, 0.95)); b.hipped(look.pointed, peak, 3.3, 0.6, roof, 0.1) }
      }
      if (region === 2) bent(all, 0.13); else all()
      // A ladder up to the terrace, where somebody has left a rug to air.
      const lx = mid - flip * (mid - 0.42); for (const u of [-0.12, 0.12]) b.beam([lx + u, 0, Fr + 0.3], [lx + u, 1.75, Fr], 0.03, WOOD); for (let i = 1; i < 7; i++) b.box(lx - 0.12, i * 0.24, Fr + 0.29 - i * 0.042, 0.24, 0.035, 0.035, WOOD)
      b.box(lx + flip * 0.55 - 0.2, 1.05, Fr + 0.08, 0.4, 0.62, 0.03, look.bright); for (const y of [1.15, 1.5]) b.box(lx + flip * 0.55 - 0.2, y, Fr + 0.11, 0.4, 0.06, 0.01, hex('#f6efdf'))
      at = room(L, R, Fr, [x, 3.5, 0.9], 1.35); chimney(mid - flip * w * 0.32, 0.7, 1.4, 2.5)
      break
    }
    case 'hull': {
      // Somebody's boat, which has been turned over and lived under since.
      const q = { x0: L + 0.12, z0: B + 0.1, x1: R - 0.12, z1: Fr }, n = 9, y = 1.15, hull = (i: number): [number, number, number] => { const t = i / n, u = 1 - Math.abs(t * 2 - 1) ** 2.6; return [L - 0.12 + t * (w - 0.06), Math.max(0.03, u), t] }
      walls(q, 0, 1.25); door(Fr); windows(q.x0, q.x1, Fr, 0.5, 'round', 3)
      const ring = (i: number, k: number): V3 => { const [x, u, t] = hull(i), a = (k / 6) * Math.PI; return [x, y + Math.sin(a) * (0.5 + 0.95 * u) + Math.abs(t * 2 - 1) ** 3 * 0.3 * (k % 6 ? 1 : 0.4), 1.35 + Math.cos(a) * 1.35 * (0.12 + 0.88 * u)] }
      for (let i = 0; i < n; i++) for (let k = 0; k < 6; k++) b.quad(ring(i, k), ring(i + 1, k), ring(i + 1, k + 1), ring(i, k + 1), k === 0 || k === 5 ? look.bright : k % 2 ? roof : lit(roof, 1.12), 'plain')
      for (let i = 0; i < n; i++) { const a = ring(i, 3), e = ring(i + 1, 3); b.beam([a[0], a[1] + 0.03, a[2]], [e[0], e[1] + 0.03, e[2]], 0.07, c.trim) }
      at = room(L, R, Fr, [mid, 2.6, 1.35], 1.2); chimney(mid + flip * w * 0.24, 1, 1.8, 3.15, 'elbow')
      break
    }
    case 'stilts': {
      // Up on posts, with a few steps to it and something kept under the floor.
      const q = { x0: L + 0.05, z0: B, x1: R - 0.05, z1: Fr - 0.35 }, y = 0.55
      for (const x of [L + 0.1, w * 0.36, w * 0.64, R - 0.1]) for (const z of [0.4, DEEP - 0.28]) b.tube([x, 0, z], [x, y, z], 0.08, 0.07, 6, WOOD)
      b.box(L, y - 0.05, B, R - L, 0.1, DEEP - 0.35, lit(WOOD, 1.25)); b.box(q.x0, y, q.z0, q.x1 - q.x0, 1.35, q.z1 - q.z0, wall); dress(q, y, y + 1.35); top(q, y + 1.35, 1.25, flatland ? 'point' : 'ridge')
      b.moved(() => { b.door(look.doorKind === 'round' ? 'arched' : look.doorKind, mid, q.z1, look.door); windows(q.x0, q.x1, q.z1, 0.45, look.window, 3) }, ([a, h, z]) => [a, h + y, z])
      for (let i = 0; i < 3; i++) b.box(mid - 0.4, 0, DEEP - 0.2 - 0.2 * i, 0.8, 0.16 * (i + 1), 0.22, lit(WOOD, 1.1 + (i % 2) * 0.12))
      for (const [a, e] of [[L, mid - 0.5], [mid + 0.5, R]]) { b.box(a, y + 0.36, DEEP - 0.27, e - a, 0.05, 0.05, c.trim); for (const x of [a, (a + e) / 2, e - 0.05]) b.box(x, y, DEEP - 0.27, 0.05, 0.4, 0.05, c.trim) }
      at = room(L, R, DEEP - 0.32, [mid, 3.1, 1.2], y + 1.2); at.left[1] = at.right[1] = y + 0.05; at.left[2] = at.right[2] = q.z1 + 0.05; chimney(mid + flip * w * 0.3, 0.8, 2, 3.45)
      break
    }
    case 'cap': {
      // A toadstool, hollowed out with its consent.
      const h = 1.55, stem = hex('#efe4cb'), red = [hex('#c8432f'), hex('#d88a2f'), hex('#8a5aa0')][look.way]
      b.tube([mid, 0, 1.35], [mid, 0.5, 1.35], 1.15, 0.98, 12, lit(stem, 0.94)); b.tube([mid, 0.5, 1.35], [mid, h, 1.35], 0.98, 0.92, 12, stem); door(2.42, 'round')
      b.round('cap', mid, 1.35, h, w / 2 + 0.02, 1.45, red, 14, 'plain'); b.tube([mid, h - 0.35, 1.35], [mid, h - 0.12, 1.35], 0.98, 1.08, 12, lit(stem, 1.05))
      for (const [a, s] of [[0.5, 0.62], [1.5, 0.78], [2.5, 0.6], [1.0, 0.3], [2.1, 0.32], [4.2, 0.6], [5.5, 0.6]]) b.ball(mid + Math.cos(a) * s * (w / 2), h + 1.42 * Math.sqrt(1 - s * s * 0.86) - 0.02, 1.35 + Math.sin(a) * s * (w / 2), 0.2, hex('#fbf4e2'), 0.45)
      b.window('round', mid + flip * 0.55, h + 0.36, 1.35 + w / 2 - 0.24); for (const a of [-1.05, 1.05]) b.turned(mid, 1.35, a, () => b.window('round', mid, 0.5, 2.32))
      at = room(L, R, 2.2, [mid, h + 1.45, 1.35], 1.2); at.wide = 0.5; chimney(mid - flip * 0.8, 0.9, h + 0.9, h + 1.75, 'elbow')
      break
    }
    case 'tree': {
      // In a hollow trunk, with a room among the leaves.
      const bark = hex('#7a5636'), leaf = [hex('#4f9a48'), hex('#6fae4a'), hex('#c8862f')][look.way], x = mid + flip * 0.75
      b.tube([mid, 0, 1.4], [mid, 0.6, 1.4], 1.3, 1, 9, lit(bark, 0.92)); b.tube([mid, 0.6, 1.4], [mid, 2.3, 1.4], 1, 0.72, 9, bark); door(2.52, 'arched'); for (const a of [-0.95, 0.9]) b.turned(mid, 1.4, a, () => b.window('round', mid, 0.8, 2.36))
      for (let i = 0; i < 6; i++) { const a = i * 1.05 + 0.3; b.blob(mid + Math.cos(a) * 0.85, 2.75 + (i % 2) * 0.25, 1.3 + Math.sin(a) * 0.72, 0.75, 0.55, 0.7, lit(leaf, 0.88 + r() * 0.2), r, 0.12) } b.blob(mid, 3.4, 1.25, 1, 0.62, 0.95, lit(leaf, 1.12), r, 0.1)
      b.box(x - 0.48, 1.9, 1.6, 0.96, 0.08, 0.9, lit(WOOD, 1.3)); b.box(x - 0.38, 1.98, 1.6, 0.76, 0.72, 0.72, wall); b.ridged('gable', { x0: x - 0.38, z0: 1.6, x1: x + 0.38, z1: 2.32 }, 2.7, 0.45, roof, wall, true, 0.12); b.window('square', x, 2.12, 2.32, { w: 0.3 }); b.beam([x, 1.9, 2.4], [mid + flip * 0.5, 1.2, 2], 0.06, WOOD)
      at = room(L, R, 2.4, [mid, 3.95, 1.25], 1.4); at.wide = 0.45; chimney(mid - flip * 0.7, 1.7, 1.6, 2.5, 'elbow')
      break
    }
    case 'mill': {
      const z = 1.35, h = 2.7, hub: V3 = [mid, 2.75, z + 1.02], cloth = hex('#f3e6ee')
      b.tube([mid, 0, z], [mid, 0.5, z], 1.2, 1.12, 10, c.stone, 'brick'); b.tube([mid, 0.5, z], [mid, h, z], 1.12, 0.72, 10, wall); b.tube([mid, 1.55, z], [mid, 1.62, z], 0.98, 0.97, 10, c.trim); b.round(look.pointed, mid, z, h, 0.86, 0.95, roof, 10); door(2.5); b.window('round', mid, 1.72, z + 0.9)
      b.tube([mid, 2.75, z + 0.4], hub, 0.09, 0.09, 6, c.trim)
      for (let i = 0; i < 4; i++) { const a = 0.45 + look.way * 0.2 + i * 1.571, u = Math.cos(a), v = Math.sin(a), at = (d: number, s: number, o = 0): V3 => [mid + u * d - v * s, 2.75 + v * d + u * s, hub[2] + o]; b.beam(at(0, 0), at(1.42, 0), 0.04, c.trim); const q = [at(0.35, 0.03, 0.02), at(1.4, 0.03, 0.02), at(1.4, 0.32, 0.02), at(0.35, 0.26, 0.02)] as const; b.quad(q[0], q[1], q[2], q[3], i % 2 ? cloth : look.bright); b.quad(q[3], q[2], q[1], q[0], cloth) }
      at = room(L, R, 2.2, [mid, 3.6, z], 1.4); at.wide = 0.5
      break
    }
    case 'ribs': {
      // In what is left of something large, with a cloth over it.
      const q = { x0: L + 0.3, z0: B + 0.2, x1: R - 0.3, z1: Fr - 0.1 }
      walls(q, 0, 1.6); door(q.z1, 'arched'); windows(q.x0, q.x1, q.z1, 0.5, 'round', 3); b.ridged('barrel', q, 1.6, 0.85, roof, wall)
      const n = w + 1; for (let i = 0; i < n; i++) { const x = L + 0.12 + (i * (R - L - 0.24)) / (n - 1); if (Math.abs(x - mid) < 0.5) continue; const p = (t: number): V3 => [x, Math.sin(t * Math.PI) ** 0.8 * 2.75, 1.4 + Math.cos(t * Math.PI) * 1.42]; for (let k = 0; k < 8; k++) b.tube(p(k / 8), p((k + 1) / 8), 0.12 - Math.abs(k - 3.5) * 0.008, 0.12 - Math.abs(k - 2.5) * 0.008, 6, lit(BONE, 0.92 + (k % 2) * 0.08)) }
      b.tube([L, 2.72, 1.4], [R, 2.72, 1.4], 0.13, 0.13, 6, lit(BONE, 0.95)); for (let x = L + 0.15; x < R; x += 0.36) b.tube([x, 2.75, 1.4], [x, 2.98, 1.36], 0.09, 0.04, 5, BONE)
      at = room(L, R, q.z1, [mid, 2.85, 1.4], 1.3); chimney(mid + flip * 0.6, 0.6, 1.6, 3.2, 'pipe')
      break
    }
    case 'tank': {
      // A boiler on its side, with a door cut in the end.
      const y = 1.25, rad = 1.2, copper = roof
      b.box(L + 0.25, 0, B + 0.1, R - L - 0.5, 0.5, Fr - B - 0.1, c.stone, 'brick'); b.tube([mid, y, 0.2], [mid, y, Fr - 0.12], rad, rad, 14, copper); b.disc(mid, y, Fr - 0.14, rad + 0.05, 0.1, lit(copper, 0.85), 'plain', 14); b.disc(mid, y, Fr - 0.06, rad - 0.1, 0.05, wall, 'plain', 14)
      for (const z of [0.5, 1.3]) b.tube([mid, y, z], [mid, y, z + 0.12], rad + 0.05, rad + 0.05, 14, c.spire); for (let i = 0; i < 14; i++) { const a = (i / 14) * Math.PI * 2; b.box(mid + Math.cos(a) * (rad - 0.02) - 0.03, y + Math.sin(a) * (rad - 0.02) - 0.03, Fr - 0.05, 0.06, 0.06, 0.04, c.spire) }
      door(Fr - 0.02, look.way ? 'plain' : 'round'); for (const s of [-1, 1]) b.disc(mid + s * 0.78, 1.2, Fr - 0.03, 0.2, 0.05, c.trim); for (const s of [-1, 1]) b.disc(mid + s * 0.78, 1.2, Fr, 0.14, 0.05, c.glow, 'glow'); b.window('round', mid, 1.5, Fr)
      b.tube([mid + flip * 0.5, 2.2, 1.1], [mid + flip * 0.5, 2.75, 1.1], 0.32, 0.32, 9, lit(copper, 1.1)); b.round('dome', mid + flip * 0.5, 1.1, 2.75, 0.36, 0.3, c.spire, 9, 'plain')
      at = room(L, R, Fr - 0.1, [mid, 2.45, 1.6], 1.2); at.wide = 0.45; chimney(mid - flip * 0.55, 1.1, 2.1, 3.6, 'pipe')
      break
    }
    case 'drum': {
      const z = 1.35, floors = look.way + 1
      let y = 0; for (let i = 0; i <= floors; i++) { const rad = 1.22 - i * (0.42 / floors) * 1.2, h = i ? 0.8 : 1.35; b.tube([mid, y, z], [mid, y + h, z], rad, rad, 12, i % 2 ? lit(roof, 1.05) : wall); b.tube([mid, y + h - 0.02, z], [mid, y + h + 0.07, z], rad + 0.09, rad + 0.09, 12, c.spire); if (i) for (const a of [-0.6, 0, 0.6]) b.turned(mid, z, a, () => b.disc(mid, y + 0.4, z + rad - 0.03, 0.14, 0.05, c.glow, 'glow')); y += h + 0.05 }
      b.round('dome', mid, z, y, 0.78, 0.62, roof, 12); b.tube([mid, y + 0.6, z], [mid, y + 1.05, z], 0.03, 0.02, 5, c.trim); b.ball(mid, y + 1.08, z, 0.1, c.spire); door(z + 1.22)
      for (const a of [-1, 1]) b.turned(mid, z, a, () => b.window('round', mid, 0.5, z + 1.18))
      at = room(L, R, 2.2, [mid, y + 0.6, z], 1.3); at.wide = 0.5; chimney(mid + flip * 0.95, 0.7, 1, y + 0.3, 'pipe')
      break
    }
    default: {
      const floors = look.way === 1 ? 2 : 1, h = floors * FLOOR + 0.3, q = { x0: L, z0: B, x1: R, z1: Fr }
      walls(q, 0, h); door(Fr); windows(L, R, Fr, 0.5); if (floors > 1) windows(L, R, Fr, 1.75, look.window, 3); top(q, h, 1.45)
      if (look.way !== 1) dormer(mid + flip * w * 0.2, h + 0.12, Fr - 0.4)
      at = room(L, R, Fr, [mid, h + 1.4, 1.3], h); chimney(mid - flip * w * 0.28, 0.9, h, h + 1.7)
    }
  }

  if (look.form !== 'front') {
    const lived = look.owner && belonging(b, look.owner, at, look, flip)
    signFor(b, look, at, mid)
    // What is known of who lives there counts for one of the things about the house.
    let side = flip
    for (const e of lived ? look.extras.slice(0, 1) : look.extras) if (about(b, e, at, look, side, w)) side = -side
  }
  return { model: b, smoke }

  /** The whole of it leaning, the more the higher; the door stays upright, more or less. */
  function bent(draw: () => void, much: number) { b.moved(draw, ([x, y, z]) => { const up = Math.max(0, y - 0.9); return [x + flip * (Math.sin(up * 1.25) * much * 1.6 + up * much * 0.35) + (x - mid) * up * 0.02, y - (x - mid) * flip * Math.min(1, up) * much * 0.35, z + up * 0.02] }) }
  function dormer(x: number, y: number, z: number) { b.box(x - 0.36, y, z - 0.7, 0.72, 0.62, 0.72, wall); b.ridged('gable', { x0: x - 0.36, z0: z - 0.9, x1: x + 0.36, z1: z + 0.02 }, y + 0.62, 0.42, lit(roof, 1.1), wall, true, 0.1); b.window('square', x, y + 0.1, z + 0.02, { w: 0.34 }) }
  function porchOver(half: number, z: number, y: number) { b.ridged('gable', { x0: mid - half / 2, z0: z - 0.3, x1: mid + half / 2, z1: DEEP - 0.3 }, y, 0.6, lit(roof, 1.1), wall, true, 0.1); for (const s of [-1, 1]) b.box(mid + s * (half / 2 - 0.05) - 0.06, 0, DEEP - 0.33, 0.12, y, 0.12, c.trim) }
}
