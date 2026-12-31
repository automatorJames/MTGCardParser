import { hex } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Held, HIDE, rod, shape } from '../people/held.ts'
import { band, belt, caped, clothed, type Kit, legged, plain, scaled, skirted, sleeved } from '../people/parts.ts'
import { bright, globe, limb, metal, type Pt, type Ramp, ramp, tube } from '../people/pen.ts'
import { type Calling, gem, shoulders, spike } from './kit.ts'

// Green: the Warden, whom the forest asks before it does anything rash, and the Hexer, whom it doesn't talk about.

const LEAF = ramp(hex('#4f9a3c')), MOSS = ramp(hex('#2f6a34')), BARK = ramp(hex('#6b4a2c')), GOLD = metal(hex('#c8b04a')), ANTLER = ramp(hex('#d9c39a'))

/** A long bow of living wood, with a leaf or two still on it. */
const longbow: Held = {
  carry: 'bow', long: 17,
  paint(p, at, { flip }) {
    const f = flip, arc: Pt[] = [[18, -4 * f], [15, -0.5 * f], [9, 3 * f], [3, 3.6 * f], [0, 1.6 * f], [-3, 3.6 * f], [-9, 3 * f], [-15, -0.5 * f], [-18, -4 * f]]
    limb(p, at(16, -2 * f), at(-16, -2 * f), 0.8, 0.8, ramp(hex('#e8e6d0')), false); arc.slice(1).forEach((b, i) => limb(p, at(...arc[i]), at(...b), 2, 2, BARK, false)); rod(p, at, -3, 3, 2.8, HIDE, 2 * f)
    for (const [u, v] of [[12, 3.6], [-11, 4]]) shape(p, at, [[u - 2, v * f], [u, (v + 2.6) * f], [u + 2.4, v * f]], LEAF[3])
  },
}

/** Leaves laid one over the other, along an edge. */
const leaves = (k: Kit, pts: readonly Pt[], r: Ramp, size = 3) => { for (const [i, [x, y]] of pts.entries()) { k.p.poly([[x - size, y - 1], [x, y - size], [x + size, y - 1], [x, y + size + 1]], (u, v) => (u === Math.floor(x) ? r[1] : v < y ? r[3] : r[i % 2 ? 2 : 1])) } }

const warden = (c: Build): Build => ({
  ...c, hold: longbow,
  art: {
    behind(k) { const { s, p } = k; if (!s.back) { caped(k, MOSS, { long: 0.76, wide: 3.5, ragged: true }); const x = s.side ? s.cx - 6 : s.cx + 6; p.line(x, s.top + 6, x + (s.side ? -4 : 5), s.top - 6, BARK[1], 4); for (const d of [0, 2, 4]) p.rect(x + (s.side ? -5 : 4) + d, s.top - 9 + (d === 2 ? -1 : 0), 1, 4, d === 2 ? [250, 244, 226] : LEAF[4]) } plain.behind({ ...k, t: { ...k.t, cape: null } }) },
    leg(k, l) { legged(k, l, ramp(hex('#7a6a44')), BARK, { up: 0.8, cuff: LEAF }) },
    skirt(k) { const { s } = k; skirted(k, MOSS, { long: 0.42, flare: 2 }); leaves(k, (s.side ? [-4, 0, 4] : [-7, -3.5, 0, 3.5, 7]).map(x => [s.cx + x, s.hip + 2] as Pt), LEAF) },
    trunk(k) { const { s, p } = k; band(k, s.top, s.hip, scaled(k, LEAF, 4, 3)); if (!s.back && !s.side) p.line(s.cx - 7, s.top + 1, s.cx + 6, s.hip - 3, HIDE[2], 2); belt(k, BARK, GOLD) },
    arm(k, a) { sleeved(k, a, ramp(hex('#cfc48c')), { fore: BARK, cuff: LEAF }) },
    mantle(k) {
      const { s, p } = k
      if (s.back) { caped(k, MOSS, { long: 0.76, wide: 2.5, ragged: true }); p.poly([[s.cx - 4, s.top - 1], [s.cx, s.top - 3], [s.cx + 5, s.top + 9], [s.cx + 1, s.top + 11]], tube(BARK, s.cx - 4, 9)); for (const d of [-5, -3, -1]) p.rect(s.cx + d, s.top - 6 - (d === -3 ? 1 : 0), 1, 5, d === -3 ? [250, 244, 226] : LEAF[4]) }
      shoulders(k, (x, y, out) => leaves(k, [[x + out, y - 1], [x + out * 3, y + 1]], LEAF, 3.4)); if (!s.back) gem(k, s.side ? s.cx + 3 : s.cx - 1 + s.turn, s.top + 1, '#e8c23a')
    },
    head(k) {
      plain.head(k)
      const { p, s, t } = k, { hx, hy, side, back, half, turn } = s
      // An elf's ears, and a circlet with antlers.
      const ear = (x: number, d: number) => { p.poly([[x, hy + 7], [x + d * 6, hy + 4], [x + d * 3, hy + 9], [x, hy + 11]], t.skin[d < 0 ? 2 : 1]); p.set(x + d, hy + 8, t.skin[0]) }
      if (side) ear(hx + 6, -1); else { ear(hx, -1); if (!(half && !back)) ear(hx + 16, 1) }
      const g = bright(GOLD); p.rect(hx, hy + 3, side ? 15 : 16, 1, tube(g, hx, 16)); if (!back) gem(k, side ? hx + 13 : hx + 7 + turn, hy + 2, '#5fd06a')
      const horn = (x: number, d: number) => { spike(k, [[x, hy + 1], [x + d * 4, hy - 4], [x + d * 5, hy - 8], [x + d * 4, hy - 13]], 2.6, ANTLER); spike(k, [[x + d * 3.6, hy - 4], [x + d * 9, hy - 7]], 1.8, ANTLER); spike(k, [[x + d * 5, hy - 7], [x + d * 9, hy - 12]], 1.8, ANTLER) }
      if (side) { horn(hx + 8, -1); horn(hx + 10, 1) } else { horn(hx + 3, -1); horn(hx + 13, 1) }
    },
  },
})

const RAG = ramp(hex('#3a4a2c')), PLUM = ramp(hex('#4a2f4c')), THORN = ramp(hex('#5a3f34')), VENOM = hex('#a8f03c'), SAP = hex('#5fae1e')

/** A crooked staff that has something lit in the crook of it. */
const crook: Held = {
  carry: 'pole', long: 27,
  paint(p, at, { tail, step }) {
    const pts: Pt[] = [[-tail, 0], [-8, 1], [0, 0], [8, -1.4], [15, 0], [19, 4], [24, 5], [27, 1], [25, -3], [22, -3]]
    pts.slice(1).forEach((b, i) => limb(p, at(...pts[i]), at(...b), i < 4 ? 2.4 : 2, i < 4 ? 2.4 : 1.8, THORN, false)); for (const [u, v] of [[5, 2.6], [12, -3.4], [22, 7.4]]) shape(p, at, [[u - 1.4, v * 0.4], [u, v], [u + 1.4, v * 0.4]], THORN[3])
    const [x, y] = at(21.6, 0.6); p.ellipse(x, y, 2.6, 2.6, (u, v) => (Math.hypot(u + 0.5 - x, v + 0.5 - y) < 1.5 ? [246, 255, 200] : step % 2 && u < x ? SAP : VENOM))
  },
}

const hexer = (c: Build): Build => ({
  ...c, hold: crook,
  art: {
    behind(k) { if (!k.s.back) caped(k, PLUM, { long: 0.86, wide: 3.5, ragged: true }); plain.behind({ ...k, t: { ...k.t, cape: null } }) },
    leg(k, l) { legged(k, l, k.t.legs, k.t.boots, { up: k.c.sex === 'f' ? 1 : 0.5, cuff: k.c.sex === 'f' ? THORN : null }) },
    skirt(k) { const she = k.c.sex === 'f'; skirted(k, RAG, { long: she ? 0.82 : 0.9, flare: 2, hem: PLUM, deep: 3, from: k.s.hip - 3, slit: she }) },
    trunk(k) {
      const { p, s, c } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
      band(k, top, hip, clothed(k, RAG))
      if (c.sex === 'f') { band(k, top + 6, hip - 1, clothed(k, PLUM)); if (!back) { if (side) p.rect(cx + 2, top, 3, 2, k.t.skin[2]); else { p.poly([[m - 5, top], [m + 5, top], [m, top + 5]], k.t.skin[2]); p.line(m - 4, top + 7, m + 3, top + 10, LEAF[2]); p.line(m + 4, top + 7, m - 3, top + 10, LEAF[1]) } } }
      else if (!back && !side) for (const y of [top + 4, top + 7]) { p.rect(m - 3, y, 6, 1, ramp(hex('#d8cfb4'))[2]); p.set(m - 3, y + 1, [200, 190, 160]); p.set(m, y + 1, [200, 190, 160]); p.set(m + 2, y + 1, [200, 190, 160]) }
      belt(k, THORN, null); if (!back) p.ellipse(side ? cx + 3 : m + 4, hip + 2, 2, 2.6, globe(ramp(SAP), side ? cx + 3 : m + 4, hip + 2, 2, 2.6, true))
    },
    arm(k, a) { sleeved(k, a, RAG, { bare: 0.5, w: k.c.sex === 'f' ? 4 : 5 }) },
    mantle(k) { const { s } = k; if (s.back) caped(k, PLUM, { long: 0.86, wide: 2.5, ragged: true }); shoulders(k, (x, y, out) => { k.p.ellipse(x + out, y, 4.6, 3.4, globe(MOSS, x + out, y, 4.6, 3.4)); for (const u of [-3, 1]) spike(k, [[x + out + u, y - 1], [x + out * 3 + u * 1.6, y - 6]], 1.8, THORN) }) },
    head(k) {
      plain.head(k)
      const { p, s } = k, { hx, hy, side, back } = s
      // A crown of thorns as long as fingers.
      p.rect(hx - 1, hy + 1, side ? 16 : 18, 2, (x, y) => THORN[(x + y) % 3]); p.rect(hx, hy + 3, side ? 14 : 16, 1, (x, y) => (x % 3 ? null : p.over(x, y) ? THORN[1] : null))
      for (const [u, v, w] of side ? [[1, -4, -3], [5, -8, -2], [9, -9, 0], [13, -5, 2]] : [[0, -4, -4], [3, -9, -3], [8, -11, 0], [13, -9, 3], [16, -4, 4]]) spike(k, [[hx + u, hy + 2], [hx + u + w * 0.3, hy + v * 0.5], [hx + u + w, hy + v]], 2.6, THORN)
      if (!back) for (const u of side ? [11] : [4, 11]) p.set(hx + u, hy + 1, VENOM)
    },
  },
})

export const GREEN: [Calling, Calling] = [
  {
    name: 'Warden', line: 'Speaks for the trees. The trees would like you to step back.',
    man: warden(dress('#c08a5c', '#5a3820', '#4f9a3c', '#c8b04a', '#5d4527', 'folk', { locks: 'long', boots: hex('#6b4a2c'), face: { eyes: hex('#4f9a3c'), brow: 'level', mouth: 'smile', jaw: 'round' } })),
    woman: warden(dress('#8f5f3e', '#3a2418', '#4f9a3c', '#c8b04a', '#5d4527', 'folk', { sex: 'f', locks: 'waves', boots: hex('#6b4a2c'), lips: hex('#8a4438'), face: { eyes: hex('#7ac04a'), brow: 'arch', mouth: 'smile' } })),
  },
  {
    name: 'Hexer', line: 'Has a cure for everything, once you have caught it.',
    man: hexer(dress('#a9a878', '#4c5a3a', '#3a4a2c', '#4a2f4c', '#2f3428', 'folk', { locks: 'long', beard: true, boots: hex('#2f2a24'), face: { eyes: hex('#a8f03c'), brow: 'fierce', mouth: 'scowl', jaw: 'gaunt', lids: 'narrow', lined: true } })),
    woman: hexer(dress('#c4bf96', '#1f3a26', '#3a4a2c', '#4a2f4c', '#2f3428', 'folk', { sex: 'f', locks: 'waves', boots: hex('#3a2438'), lips: hex('#5a2458'), face: { eyes: hex('#8ad020'), brow: 'fierce', mouth: 'lips', lids: 'sultry', shade: hex('#4a7a34') } })),
  },
]
