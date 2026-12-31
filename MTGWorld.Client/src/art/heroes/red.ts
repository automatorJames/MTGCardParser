import { hex } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Held, HIDE, IRON, knob, rod, shape, STEEL, WOOD } from '../people/held.ts'
import { band, belt, caped, clothed, legged, plain, scaled, skirted, sleeved } from '../people/parts.ts'
import { bright, globe, limb, metal, ramp, tube } from '../people/pen.ts'
import { type Calling, kneecap, pauldrons, shoulders, spike } from './kit.ts'

// Red: the Dragonguard, who got the scales as a present, and the Reaver, who takes his presents himself.

const BRONZE = metal(hex('#a8602c')), GREAVE = metal(hex('#8a4a26')), SCARLET = ramp(hex('#b82a22')), GOLD = metal(hex('#e0a83a')), WING = ramp(hex('#8f1f1c'))

/** An axe, a hook and a point at the end of a pole. */
const halberd: Held = {
  carry: 'pole', long: 29,
  paint(p, at, { tail, flip }) {
    rod(p, at, -tail, 18, 2.2, WOOD); rod(p, at, -3, 3, 2.8, HIDE); const f = flip
    shape(p, at, [[15, 1 * f], [12, 7 * f], [17, 8 * f], [22, 6 * f], [20, 1 * f]], STEEL[2]); shape(p, at, [[12, 6 * f], [17, 8.6 * f], [22, 6 * f], [17, 6 * f]], STEEL[4]); shape(p, at, [[19, 0], [18, -6 * f], [15, -1 * f]], STEEL[1])
    shape(p, at, [[20, -1.6], [30, 0], [20, 1.6]], STEEL[4]); rod(p, at, 14, 21, 2.6, BRONZE)
  },
}

const dragonguard = (c: Build): Build => ({
  ...c, hold: halberd,
  art: {
    behind(k) { if (!k.s.back) caped(k, SCARLET, { long: 0.72, wide: 3 }); plain.behind({ ...k, t: { ...k.t, cape: null } }) },
    leg(k, l) { legged(k, l, SCARLET, GREAVE, { up: 0.72, cuff: GOLD }); kneecap(k, l, GOLD) },
    skirt(k) { skirted(k, SCARLET, { long: 0.5, flare: 2, hem: GOLD, deep: 1 }); const { s } = k; const f = scaled(k, BRONZE); band(k, s.hip - 1, s.hip + 3, f, 1) },
    trunk(k) { const { s } = k; band(k, s.top, s.hip, scaled(k, BRONZE)); band(k, s.top, s.top + 2, tube(GOLD, s.cx - 8, 16)); belt(k, HIDE, GOLD) },
    arm(k, a) { sleeved(k, a, SCARLET, { fore: BRONZE, hand: GREAVE, cuff: GOLD }) },
    mantle(k) { pauldrons(k, BRONZE, GOLD, k.c.sex === 'f' ? 4.4 : 5.2, 4.4); if (k.s.back) caped(k, SCARLET, { long: 0.72, wide: 2 }) },
    head(k) {
      plain.head(k)
      const { p, s, t } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8, m = BRONZE
      // An open helm with a dragon's wings.
      p.poly([[hx - 1, hy + 6], [hx - 1, hy], [cx - 5, hy - 4], [cx + 5, hy - 4], [hx + 17, hy], [hx + 17, hy + 6]], (x, y) => (!back && y > hy + 4 && x > hx + (side ? 7 : 1) && x < hx + 15 ? null : globe(m, cx, hy + 3, 10, 9, true)(x, y)))
      p.rect(hx - 1, hy + 3, side || !back ? 17 : 18, 2, tube(GOLD, hx - 1, 18)); if (!back) { p.rect(side ? hx + 14 : cx - 1 + turn, hy + 3, 2, 5, GOLD[3]); p.rect(hx + 2, hy + 5, 12, 1, (x, y) => (p.over(x, y) && !side ? t.skin[1] : null)) }
      const wing = (x: number, d: number) => { const pts: [number, number][] = [[x, hy + 3], [x + d * 4, hy - 9], [x + d * 6, hy - 3], [x + d * 10, hy - 6], [x + d * 9, hy], [x + d * 11, hy + 1], [x + d * 6, hy + 5], [x, hy + 6]]; p.poly(pts, (u, v) => WING[(u * d + v) % 3 === 0 ? 1 : 2]); limb(p, [x, hy + 3], [x + d * 4, hy - 9], 1.6, 1, GOLD, false); limb(p, [x, hy + 3], [x + d * 10, hy - 6], 1.4, 0.8, GOLD, false); limb(p, [x, hy + 4], [x + d * 11, hy + 1], 1.4, 0.8, GOLD, false) }
      if (side) wing(hx + 5, -1); else { wing(hx, -1); wing(hx + 16 - (half ? 2 : 0), 1) }
      p.poly([[cx - 1 + turn, hy - 4], [cx + 1 + turn, hy - 4], [cx + turn + (side ? -4 : 0), hy - 8]], GOLD[3])
    },
  },
})

const LEATHER = ramp(hex('#5a3226')), FUR = ramp(hex('#4a342c')), RUST = metal(hex('#8a6a5a')), HORN = ramp(hex('#d8c8a0')), GORE = hex('#b01c18')

/** A great axe with a notched edge, and more than one owner behind it. */
const axe: Held = {
  carry: 'shoulder', long: 22,
  paint(p, at, { flip }) {
    rod(p, at, -8, 19, 2.4, ramp(hex('#5c4030'))); rod(p, at, -2, 3, 3, HIDE); knob(p, at, -8, 1.6, IRON)
    for (const f of [flip, -flip]) { const big = f === flip ? 1 : 0.55; shape(p, at, [[13, f], [9, 8 * f * big], [14, 9.6 * f * big], [19, 9 * f * big], [22, 6 * f * big], [18, f]], IRON[2]); shape(p, at, [[9, 7 * f * big], [14, 9.8 * f * big], [20, 8.8 * f * big], [22, 6 * f * big], [15, 7 * f * big]], STEEL[4]); if (big === 1) shape(p, at, [[13, 10 * f], [14, 7.4 * f], [15.4, 10 * f]], GORE) }
    shape(p, at, [[18, -1.4], [24, 0], [18, 1.4]], IRON[4])
  },
}

const reaver = (c: Build): Build => ({
  ...c, hold: axe,
  art: {
    behind(k) { const { s, p } = k; if (!s.side && !s.back) p.ellipse(s.cx, s.top + 3, s.sw + 4, 5, (x, y) => FUR[(x * 3 + y) % 4 === 0 ? 3 : 1]); plain.behind(k) },
    leg(k, l) { legged(k, l, k.c.sex === 'f' ? k.t.skin : LEATHER, FUR, { up: k.c.sex === 'f' ? 0.95 : 0.6, cuff: RUST }); kneecap(k, l, IRON, 2.2) },
    skirt(k) { const { p, s } = k; skirted(k, LEATHER, { long: 0.45, flare: 1.6, hem: null, slit: k.c.sex === 'f' }); for (const x of s.side ? [-3, 1, 4] : [-6, -2, 2, 6]) { p.rect(s.cx + x, s.hip + 1, 1, 1, IRON[4]); p.rect(s.cx + x, s.hip + 3, 1, 1, IRON[3]) } },
    trunk(k) {
      const { p, s, c } = k, { cx, top, hip, side, back, turn } = s, she = c.sex === 'f'
      band(k, top, hip, clothed(k, LEATHER))
      if (she) { if (!back) { if (side) p.rect(cx + 2, top, 3, 2, k.t.skin[2]); else p.poly([[cx - 5 + turn, top], [cx + 5 + turn, top], [cx + turn, top + 4]], k.t.skin[2]) } band(k, top + 7, hip - 2, scaled(k, IRON, 3, 2)) }
      else { band(k, top + 5, hip - 2, scaled(k, IRON, 3, 2)); if (!back && !side) { p.poly([[cx - 4 + turn, top], [cx + 4 + turn, top], [cx + 2 + turn, top + 5], [cx - 2 + turn, top + 5]], k.t.skin[2]); p.line(cx - 2 + turn, top + 1, cx + 1 + turn, top + 4, k.t.skin[0]) } }
      if (!side) { const d = back ? -1 : 1; p.line(cx - 7 * d, top + 1, cx + 6 * d, hip - 3, HIDE[1], 2) }
      belt(k, HIDE, IRON)
    },
    arm(k, a) { sleeved(k, a, k.t.skin, { fore: LEATHER, cuff: IRON, w: k.c.sex === 'f' ? 4 : 5.6 }) },
    mantle(k) {
      const { p, s } = k
      if (s.back) p.poly([[s.cx - s.sw - 2, s.top], [s.cx + s.sw + 2, s.top], [s.cx + s.sw, s.top + 7], [s.cx, s.top + 10], [s.cx - s.sw, s.top + 7]], (x, y) => FUR[(x * 3 + y) % 4 === 0 ? 3 : (x + y) % 3 ? 2 : 1])
      pauldrons(k, IRON, LEATHER, 4.8, 4)
      shoulders(k, (x, y, out) => { for (const [u, v] of [[-3, -5], [0, -7], [3, -5]]) spike(k, [[x + out + u, y - 2], [x + out * 2 + u * 1.5, y + v]], 2.4, bright(STEEL)) })
    },
    head(k) {
      plain.head(k)
      const { p, s, c, t } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8
      p.rect(hx, hy + 3, side ? 15 : 16, 2, tube(IRON, hx - 1, 18))
      const horn = (x: number, d: number) => spike(k, [[x, hy + 3], [x + d * 6, hy + 1], [x + d * 8, hy - 5], [x + d * 6, hy - 10]], 4.6, HORN)
      if (side) horn(hx + 7, -1); else { horn(hx + 1, -1); horn(hx + 15 - (half ? 2 : 0), 1) }
      if (back) return
      // War paint, and what somebody's blade once left.
      const x = side ? hx + 11 : hx + 2 + turn
      if (c.sex === 'f') { p.rect(x, hy + 11, 3, 1, GORE); if (!side) p.rect(cx + 3 + turn, hy + 11, 3, 1, GORE) } else { const u = side ? hx + 13 : hx + 11 + turn; p.rect(u, hy + 5, 1, 2, t.skin[0]); p.rect(u, hy + 10, 1, 3, t.skin[0]); p.set(u + 1, hy + 12, t.skin[0]) }
    },
  },
})

export const RED: [Calling, Calling] = [
  {
    name: 'Dragonguard', line: 'Sworn to a dragon, who has never once asked for anything.',
    man: dragonguard(dress('#c98a5e', '#4a2418', '#b82a22', '#e0a83a', '#6a2018', 'folk', { locks: 'short', beard: true, face: { eyes: hex('#c87a20'), brow: 'level', mouth: 'smile', jaw: 'square' } })),
    woman: dragonguard(dress('#b87a50', '#a83a1c', '#b82a22', '#e0a83a', '#6a2018', 'folk', { sex: 'f', locks: 'plait', band: hex('#e0a83a'), lips: hex('#a04a3a'), face: { eyes: hex('#c87a20'), brow: 'level', mouth: 'smile' } })),
  },
  {
    name: 'Reaver', line: 'Was asked to leave the last three towns, and took the gates along.',
    man: reaver(dress('#b87858', '#8a2a16', '#5a3226', '#8a6a5a', '#4a2f28', 'folk', { locks: 'none', beard: true, wide: 1, face: { eyes: hex('#ffb020'), brow: 'fierce', mouth: 'scowl', jaw: 'square', lids: 'narrow', lined: true } })),
    woman: reaver(dress('#d09a74', '#c0341a', '#5a3226', '#8a6a5a', '#4a2f28', 'folk', { sex: 'f', locks: 'mane', lips: hex('#a01c24'), face: { eyes: hex('#e88a20'), brow: 'fierce', mouth: 'lips', lids: 'sultry', shade: hex('#7a3028') } })),
  },
]
