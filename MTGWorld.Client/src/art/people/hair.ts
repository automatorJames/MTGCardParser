import type { RGB } from '../pixels.ts'
import type { Locks } from './build.ts'
import type { Kit } from './parts.ts'
import type { Ramp } from './pen.ts'

// Hair, in strands: what covers the skull, by how far down it comes in each column; and what falls from it, behind the body
// and before it.

/** Over the skull, from one column left of it to one right of it: how far down the hair comes, by view. */
interface Cut { front: readonly number[]; quarter: readonly number[]; side: readonly number[]; back: readonly number[]; away: readonly number[] }
const CROWN = [5, 2, 0, -1, -2, -2, -3, -3, -3, -3, -3, -3, -2, -2, -1, 0, 2, 5]
const NECK = [9, 12, 13, 13, 14, 14, 14, 14, 14, 14, 14, 14, 14, 14, 13, 13, 12, 9], HALF = [9, 12, 13, 14, 14, 14, 14, 14, 13, 13, 12, 10, 7, 6, 6, 6, 5, 0]
export const CUTS = {
  /** Cropped, with a parting to one side. */
  short: { front: [7, 8, 7, 5, 4, 4, 3, 3, 4, 5, 5, 5, 5, 5, 5, 7, 8, 7], quarter: [9, 10, 10, 8, 7, 6, 5, 4, 4, 4, 5, 5, 5, 5, 5, 5, 6, 0], side: [9, 11, 12, 12, 11, 9, 7, 6, 6, 7, 5, 5, 4, 4, 4, 5, 4, 0], back: NECK, away: HALF },
  /** Drawn back from the forehead. */
  swept: { front: [6, 7, 5, 4, 3, 2, 2, 2, 1, 1, 2, 2, 2, 3, 4, 5, 7, 6], quarter: [9, 10, 9, 7, 6, 5, 4, 3, 2, 2, 2, 2, 2, 3, 3, 4, 5, 0], side: [10, 12, 12, 12, 11, 9, 7, 6, 5, 4, 4, 3, 3, 2, 2, 2, 0, 0], back: NECK, away: HALF },
  /** Parted in the middle and framing the face. */
  parted: { front: [10, 11, 10, 8, 6, 5, 4, 3, 2, 2, 3, 4, 5, 6, 8, 10, 11, 10], quarter: [11, 12, 12, 11, 9, 7, 6, 5, 4, 3, 2, 2, 3, 4, 6, 8, 9, 0], side: [12, 13, 14, 14, 13, 12, 11, 10, 9, 7, 6, 5, 5, 5, 6, 5, 4, 0], back: NECK, away: HALF },
  /** A thick fringe over the brow. */
  fringe: { front: [9, 10, 8, 6, 6, 5, 6, 6, 5, 6, 6, 5, 6, 6, 6, 8, 10, 9], quarter: [10, 12, 12, 11, 8, 6, 6, 5, 6, 6, 5, 6, 6, 5, 6, 6, 7, 0], side: [11, 13, 13, 13, 12, 10, 8, 8, 7, 6, 6, 6, 5, 6, 6, 6, 5, 0], back: NECK, away: HALF },
  /** Cut close, with a straight edge over the brow. */
  close: { front: [7, 8, 6, 3, 3, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 6, 8, 7], quarter: [9, 10, 10, 8, 5, 4, 3, 2, 2, 2, 2, 2, 2, 2, 3, 3, 4, 0], side: [9, 11, 12, 12, 10, 8, 6, 5, 4, 3, 3, 3, 3, 3, 3, 3, 0, 0], back: NECK, away: HALF },
} satisfies Record<string, Cut>

/** The tone of hair at a pixel of the head: strands, and a band of light round the crown. */
export function strands(r: Ramp, hx: number, hy: number) {
  return (x: number, y: number): RGB => {
    const u = (x + 0.5 - hx - 8) / 9.5, v = (y - hy - 4) / 10, s = -u * 0.55 - v * 0.6
    let n = s > 0.5 ? 3 : s > -0.3 ? 2 : s > -0.68 ? 1 : 0
    const ring = v + u * u * 0.3
    if (ring > -0.4 && ring < -0.24 && x % 4 !== 1) n = Math.min(4, n + 1)
    // They run together at the crown.
    const round = Math.sqrt(Math.max(0.12, 1 - ((y - hy - 7) / 11.5) ** 2)), way = (at: number) => Math.floor((at / 9 / round) * 5 + 60.3), m = way(x - hx - 7.5)
    if (m !== way(x - hx - 8.5) && m & 1) n = Math.max(0, n - 1)
    return r[n]
  }
}
/** Hair that hangs: strands from x, so wide, which wave if asked to. */
export function fall(r: Ramp, x0: number, w: number, wave = 0) {
  return (x: number, y: number): RGB => {
    const u = x - Math.floor(x0) + (wave ? Math.round(Math.sin(y * 0.42) * wave) : 0), t = (x + 0.5 - x0) / w, n = [2, 3, 2, 2, 1, 2, 2, 3, 2, 2, 1][((u % 11) + 11) % 11]
    return r[Math.max(0, Math.min(4, t > 0.78 ? n - 1 : t < 0.2 ? n + 1 : n))]
  }
}

/** Hair in tight curls: no strands, but small tufts with a light on each, darker towards the right and below. */
export function coils(r: Ramp, hx: number, hy: number) {
  return (x: number, y: number): RGB => {
    const row = Math.floor((y + 90) / 2), u = (x + 90 + (row & 1)) % 3, v = (y + 90) % 2, far = (x - hx - 8) / 11 + (y - hy - 3) / 16, n = u === 0 && v === 0 ? 3 : u === 2 && v === 1 ? 1 : 2
    return r[Math.max(0, Math.min(4, n + (far < -0.5 ? 1 : far > 0.55 ? -1 : 0)))]
  }
}
/** Locs: ropes that hang side by side, each turned on itself, with the dark between them. */
export const ropes = (r: Ramp, x0: number) => (x: number, y: number): RGB => { const n = Math.floor(x - x0 + 90), u = n % 3, k = (y + Math.floor(n / 3) * 2) % 4; return r[u === 2 ? 0 : u === 0 ? (k === 0 ? 2 : 3) : k === 2 ? 1 : 2] }

/** What covers the skull; thick raises it over the crown. */
export function cap(k: Kit, cut: Cut, r: Ramp = k.t.hair, thick = 0, tight = false) {
  const { p, s } = k, { hx, hy } = s, down = s.back ? (s.half ? cut.away : cut.back) : s.side ? cut.side : s.half ? cut.quarter : cut.front
  const f = tight ? coils(r, hx, hy) : strands(r, hx, hy)
  down.forEach((d, i) => { const from = CROWN[i] - (i > 2 && i < 15 ? thick : 0); if (d > from) p.rect(hx - 1 + i, hy + from, 1, d - from, f) })
  // A shadow where it lies on the forehead.
  if (!s.back) down.forEach((d, i) => { if (d > CROWN[i] && i > 1 && i < 16 && d < 9) p.set(hx - 1 + i, hy + d, k.t.skin[1]) })
}

/** The cut each way of wearing it goes with. */
export const cutOf = (l: Locks | undefined): Cut => (l === 'short' || l === undefined ? CUTS.short : l === 'swept' ? CUTS.swept : l === 'curly' || l === 'fringe' ? CUTS.fringe : l === 'crop' || l === 'afro' ? CUTS.close : l === 'pigtails' || l === 'plait' ? CUTS.fringe : CUTS.parted)

/** What hangs down behind the body, seen from before or from the side. long is how far down from the chin. */
export function hang(k: Kit, long: number, out: number, wave = 0, r: Ramp = k.t.hair) {
  const { p, s } = k, { hx, hy, side, half, swing, aloft } = s, y = hy + 3, end = hy + 15 + long - (aloft ? 3 : 0), blow = aloft ? 4 : Math.abs(swing)
  if (side) p.poly([[hx + 6, y], [hx - 1, y + 2], [hx - 1 - out - blow, end - 5], [hx + 1 - blow, end], [hx + 6, end - 2], [hx + 8, hy + 14]], fall(r, hx - 3, 12, wave))
  else p.poly([[hx + 1, y], [hx - out, y + 6], [hx - out - (half ? blow : 0), end - 4], [hx + 3, end], [hx + 13, end], [hx + 16 + out - (half ? 3 : 0), end - 4], [hx + 16 + out - (half ? 2 : 0), y + 6], [hx + 15, y]], fall(r, hx - out, 16 + out * 2, wave))
}
/** The same from behind, over whatever is worn. */
export function shawl(k: Kit, long: number, out: number, wave = 0, r: Ramp = k.t.hair) {
  const { p, s } = k, { hx, hy, half, swing } = s, y = hy + 7, end = hy + 15 + long, w = half ? 13 : 16, a = hx - out - (half ? 1 : 0), b = hx + w + (half ? 0 : out)
  p.poly([[a + out, y], [a, y + 5], [a - swing * 0.5, end - 4], [a + 3, end], [(a + b) / 2, end - 1], [b - 3, end], [b - swing * 0.5, end - 4], [b, y + 5], [b - out, y]], fall(r, a, b - a, wave))
}
/** A lock before each shoulder. */
export function curtains(k: Kit, long: number, w = 3, wave = 0, r: Ramp = k.t.hair) {
  const { p, s } = k, { hx, hy, side, half } = s, y = hy + 8
  if (side) return
  const one = (x: number, l: number) => p.poly([[x, y], [x + w, y], [x + w, y + l - 2], [x + w / 2, y + l], [x, y + l - 3]], fall(r, x, w + 1, wave))
  one(hx - 1, long); if (!half) one(hx + 17 - w, long)
}

/** What is left round a bald crown, which shines. */
function rim(k: Kit) {
  const { p, s, t: { hair: h, skin } } = k, { hx, hy, side, back, half, turn } = s, f = strands(h, hx, hy)
  p.rect(hx + 4 + turn, hy + 1, 4, 1, skin[4]); p.rect(hx + 3 + turn, hy + 2, 3, 1, skin[3])
  if (back) { const right = half ? 12 : 17; for (let x = -1; x < right; x++) { const from = 5 - Math.round(Math.abs(x - 8) / 5); p.rect(hx + x, hy + from, 1, NECK[x + 1] - from, f) } }
  else if (side) [9, 11, 12, 12, 11, 9, 7, 7].forEach((to, i) => { const from = 4 + (i > 5 ? 1 : 0); p.rect(hx - 1 + i, hy + from, 1, to - from, f) })
  else for (const [x, to] of half ? [[-1, 9], [0, 10], [1, 9], [2, 7]] : [[-1, 8], [0, 9], [1, 6], [14, 6], [15, 9], [16, 8]]) p.rect(hx + x, hy + 3, 1, to - 3, f)
}

/** What of a hairdo is behind the body. */
export function behind(k: Kit) {
  const { p, s, t: { hair } } = k, { hx, hy, side, half } = s
  if (s.back) return
  switch (k.c.locks) {
    case 'long': hang(k, 8, 1); break
    case 'waves': hang(k, 11, 2, 1); break
    case 'mane': hang(k, 7, 4, 1.2); break
    case 'afro': p.ellipse(hx + (side ? 6.5 : 8), hy + 4, 11, 10.5, coils(hair, hx, hy)); break
    case 'locs': { const f = ropes(hair, hx - 1); if (side) p.poly([[hx + 6, hy + 3], [hx - 2, hy + 5], [hx - 3, hy + 17], [hx, hy + 20], [hx + 6, hy + 18]], f); else p.poly([[hx, hy + 4], [hx - 2, hy + 9], [hx - 2, hy + 19], [hx + 18, hy + 19], [hx + 18, hy + 9], [hx + 16, hy + 4]], f); break }
    case 'tail': if (side || half) { const x = side ? hx - 5 - Math.abs(s.swing) : hx - 4; p.poly([[hx + 2, hy + 4], [x + 1, hy + 5], [x - 1, hy + 15], [x + 1, hy + 23], [x + 4, hy + 18], [hx + 2, hy + 9]], fall(hair, x, 6)) } break
  }
}

/** What of it is on the head. */
export function hair(k: Kit) {
  const { p, c, s, t: { hair: h, trim } } = k, { hx, hy, side, back, half } = s, l = c.locks ?? 'short'
  if (l === 'none') return
  if (l === 'rim') { rim(k); return }
  const tie = c.band ? k.band : trim, knot = (x: number, y: number, r: number) => p.ellipse(x, y, r, r, strands(h, x - 8, y - 2))
  if (l === 'bun') { if (side) knot(hx - 1, hy + 2, 4); else if (half) knot(hx + (back ? 7 : 4), hy + (back ? 1 : -2), 4.2); else if (!back) knot(hx + 8, hy - 4, 4) }
  cap(k, cutOf(l), h, l === 'mane' || l === 'afro' ? 2 : l === 'waves' || l === 'locs' ? 1 : 0, l === 'crop' || l === 'afro')
  switch (l) {
    case 'bun': if (back && !half) { knot(hx + 8, hy + 2, 4.6); p.rect(hx + 5, hy + 6, 6, 1, tie[1]) } break
    case 'long': if (back) shawl(k, 8, 1); else if (side) p.poly([[hx - 1, hy + 6], [hx + 5, hy + 8], [hx + 5, hy + 21], [hx, hy + 23], [hx - 2, hy + 18]], fall(h, hx - 2, 8)); else curtains(k, 12); break
    case 'waves': if (back) shawl(k, 11, 1.5, 1); else if (side) p.poly([[hx - 1, hy + 5], [hx + 6, hy + 8], [hx + 5, hy + 20], [hx, hy + 25], [hx - 3, hy + 18]], fall(h, hx - 3, 10, 1)); else curtains(k, 14, 3, 1); break
    case 'mane': if (back) shawl(k, 8, 4, 1.2); else if (side) p.poly([[hx - 2, hy + 1], [hx + 6, hy + 8], [hx + 5, hy + 19], [hx - 1, hy + 22], [hx - 5, hy + 13]], fall(h, hx - 5, 12, 1.2)); else curtains(k, 11, 4, 1); break
    case 'afro': if (back) p.ellipse(hx + 8, hy + 5, 11, 10.5, coils(h, hx, hy)); else if (side) p.ellipse(hx + 3, hy + 4.5, 7.5, 9, coils(h, hx, hy)); break
    case 'locs': {
      const f = ropes(h, hx - 1), edge = (x: number, y: number) => ((x + 90) % 3 === 2 || (x + 90) % 3 === (Math.floor(x / 3) & 1) ? 1 : 0) + y
      if (back) for (let x = hx - 1 - (half ? 1 : 0); x < hx + (half ? 13 : 17); x++) p.rect(x, hy + 5, 1, edge(x, 14), f)
      else if (side) for (let x = hx - 2; x < hx + 6; x++) p.rect(x, hy + 5, 1, edge(x, 13) - (x > hx + 3 ? 3 : 0), f)
      else { for (let x = hx - 2; x < hx + 2; x++) p.rect(x, hy + 7, 1, edge(x, 10), f); if (!half) for (let x = hx + 14; x < hx + 18; x++) p.rect(x, hy + 7, 1, edge(x, 10), f) }
      break
    }
    case 'curly': {
      const puff = (x: number, y: number, r: number) => p.ellipse(x, y, r, r, (u, v) => h[Math.hypot(u + 0.5 - x + 1, v + 0.5 - y + 1) < r * 0.45 ? 3 : Math.hypot(u + 0.5 - x, v + 0.5 - y) > r * 0.82 ? 1 : 2])
      const ring: [number, number][] = side ? [[14, 2], [11, -1], [7, -2], [3, 0], [0, 4], [-1, 8], [2, 11]] : back ? [[1, 3], [5, -1], [10, -1], [15, 3], [0, 8], [16, 8], [4, 6], [9, 4], [12, 8], [6, 11], [11, 12]] : [[1, 1], [5, -2], [10, -2], [15, 1], [-1, 6], [17, 6], [0, 10], [16, 10]]
      for (const [x, y] of ring) if (!(half && x > 14 && y > 5)) puff(hx + x, hy + y, 3.4)
      break
    }
    case 'tail':
      if (back) { p.rect(hx + 6, hy + 5, 4, 2, tie[2]); p.poly([[hx + 6, hy + 7], [hx + 10, hy + 7], [hx + 11 + s.swing, hy + 17], [hx + 8 + s.swing * 2, hy + 24], [hx + 5 + s.swing, hy + 17]], fall(h, hx + 5, 6)) } else if (side) p.rect(hx - 1, hy + 4, 2, 4, tie[2])
      break
    case 'pigtails': {
      const one = (x: number, out: number) => { p.poly([[x, hy + 9], [x + 4, hy + 9], [x + 4 + out, hy + 18], [x + 2 + out, hy + 23], [x + out, hy + 18]], fall(h, x, 5)); p.rect(x, hy + 7, 4, 2, tie[2]); p.set(x, hy + 7, tie[3]) }
      if (side) one(hx + 2, -2); else { one(hx - 3, -1); if (!(half && !back)) one(hx + 15 - (half ? 4 : 0), 1) }
      break
    }
    case 'plait': {
      const x = back ? hx + 6 : side ? hx + 2 : hx + 13 + (half ? 0 : 1), y = back ? hy + 11 : hy + 11
      for (let i = 0; i < 5; i++) { p.ellipse(x + 2 + (i % 2 ? 0.5 : -0.5), y + 1.5 + i * 3, 2.4, 2, (u, v) => h[u < x + 1 ? 3 : v > y + 2 + i * 3 ? 1 : 2]) }
      p.rect(x + 1, y + 15, 3, 2, tie[2]); p.rect(x + 1, y + 17, 2, 3, h[1])
      break
    }
  }
  if (c.band) { const b = k.band; for (let x = 0; x < 16; x++) p.set(hx + x, hy + (side ? 3 : x < 3 || x > 12 ? 3 : 2) + (back ? 1 : 0), b[x < 5 ? 3 : x < 11 ? 2 : 1]); if (!back) for (let x = 1; x < 15; x++) if (!side || x > 3) p.set(hx + x, hy + 3 + (side ? 1 : 0), b[1]) }
}
