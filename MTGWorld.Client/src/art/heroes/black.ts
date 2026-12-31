import { hex } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { type Held, HIDE, knob, rod, shape } from '../people/held.ts'
import { band, belt, caped, clothed, type Kit, legged, plain, plated, skirted, sleeved } from '../people/parts.ts'
import { bright, drape, limb, metal, type Pen, ramp, tube } from '../people/pen.ts'
import { type Calling, gem, INK, kneecap, shoulders } from './kit.ts'

// Black: the Gravewarden, who sees to it that the dead are left in peace, and the Vampire, who doesn't.

const SABLE = metal(hex('#3d4052')), SILVER = metal(hex('#c2c9d8')), SHROUD = ramp(hex('#2b2938')), SOUL = hex('#8ff5d8'), GLOW = hex('#e4fff4'), GHOST = hex('#3fae9a')

/** A glaive with the blade of a spade. */
const spade: Held = {
  carry: 'pole', long: 30,
  paint(p, at, { tail }) {
    rod(p, at, -tail, 17, 2, ramp(hex('#4a3c3a'))); knob(p, at, -tail, 1.4, SILVER); rod(p, at, -4, 4, 2.6, HIDE)
    const s = SILVER
    shape(p, at, [[17, -4.6], [24, -4.8], [28, -2.6], [31, 0], [28, 2.6], [24, 4.8], [17, 4.6], [16, 0]], s[2])
    shape(p, at, [[17, -4.6], [24, -4.8], [28, -2.6], [31, 0], [17, 0]], s[3]); limb(p, at(24, -4.4), at(30.6, 0), 1, 0.8, [s[4], s[4], s[4], s[4], s[4]], false); limb(p, at(24, 4.4), at(30.6, 0), 1, 0.8, [s[4], s[4], s[4], s[4], s[4]], false)
    rod(p, at, 15, 24, 1.6, SABLE); limb(p, at(17, -5), at(17, 5), 1.6, 1.6, SABLE, false)
  },
}
/** A lantern with a small cold light in it. */
const lantern: Held = {
  carry: 'low', long: 14,
  paint(p, at, { step }) {
    const [x0, y0] = at(0), x = x0 + (step === 1 ? -1 : step === 3 ? 1 : 0), y = y0 + 3
    p.rect(x - 1, y - 1, 2, 1, SABLE[4]); p.poly([[x - 4, y + 3], [x, y - 0.5], [x + 4, y + 3]], SABLE[3])
    p.rect(x - 3, y + 3, 6, 6, (u, v) => { const d = Math.hypot(u + 0.5 - x, v + 0.5 - y - 6); return d < 1.6 ? GLOW : d < 3 ? SOUL : GHOST })
    p.rect(x - 4, y + 3, 1, 6, SABLE[3]); p.rect(x + 3, y + 3, 1, 6, SABLE[1]); p.rect(x - 4, y + 9, 8, 2, x0 => SABLE[x0 < x ? 3 : 1])
  },
}

/** A silver skull that clasps a cloak. */
const skull = (p: Pen, x: number, y: number) => p.stamp(x, y, ['.www.', 'wwwww', 'wkwkw', '.www.', '.w.w.'], { w: SILVER[4], k: INK })

const gravewarden = (c: Build): Build => ({
  ...c, hold: spade, also: lantern,
  art: {
    behind(k) { if (!k.s.back) caped(k, k.t.cape!, { long: 0.9, wide: 5, ragged: true }); plain.behind({ ...k, t: { ...k.t, cape: null } }) },
    leg(k, l) { legged(k, l, SHROUD, SABLE, { up: 0.75, cuff: SILVER }); kneecap(k, l, SILVER, 2) },
    skirt(k) { skirted(k, SHROUD, { long: 0.62, flare: 1.8, hem: SILVER, deep: 1 }); const { p, s } = k; if (!s.back) { const x = s.side ? s.cx + 3 : s.cx + s.turn, end = s.hip + (s.foot - s.hip) * (s.aloft ? 0.4 : 0.56); p.poly([[x - 3, s.hip - 1], [x + 3, s.hip - 1], [x + 3, end - 2], [x, end], [x - 3, end - 2]], u => k.t.trim[u < x - 1 ? 3 : u < x + 2 ? 2 : 1]); p.rect(x - 1, s.hip + 1, 2, 4, SILVER[3]); p.rect(x - 2, s.hip + 2, 4, 1, SILVER[4]) } },
    trunk(k) {
      const { p, s } = k, { cx, top, hip, turn } = s
      band(k, top, hip, plated(k, SABLE))
      // Silver along the edges, and ribs of it.
      if (!s.back) for (let i = 0; i < 3; i++) { const y = top + 5 + i * 2; if (s.side) p.rect(cx + 1, y, 4, 1, SILVER[2]); else { p.rect(cx - 5 + turn + i, y, 4 - i * 0.5, 1, SILVER[3]); p.rect(cx + 1 + turn, y, 4 - i, 1, SILVER[1]) } }
      band(k, top, top + 1, tube(SILVER, cx - 8, 16))
      belt(k, HIDE, SILVER)
    },
    arm(k, a) { sleeved(k, a, SHROUD, { fore: SABLE, hand: SABLE, cuff: SILVER }) },
    mantle(k) {
      const { s } = k
      // Shoulder plates like the tops of two headstones.
      shoulders(k, (x, y, out) => {
        const w = k.c.sex === 'f' ? 4 : 5, m = x + out * 2
        k.p.rect(m - w, y - 4, w * 2, 8, plateOf(m - w, w * 2)); k.p.ellipse(m, y - 3, w, 4, (u, v) => (v < y - 3 ? (u < m - w * 0.3 ? SABLE[4] : u < m + w * 0.4 ? SABLE[3] : SABLE[2]) : null))
        k.p.rect(m - w, y + 3, w * 2, 1, SILVER[out > 0 ? 1 : 3]); k.p.rect(m - 1, y - 3, 1, 4, SILVER[4]); k.p.rect(m - 2, y - 2, 3, 1, SILVER[4])
      })
      if (s.back) caped(k, k.t.cape!, { long: 0.9, wide: 2.5, ragged: true })
    },
    head(k) {
      const { p, s, t } = k
      plain.head(k)
      if (s.back) return
      p.poly(s.side ? [[s.cx - 5, s.top], [s.cx + 5, s.top], [s.cx + 6, s.top + 4], [s.cx - 6, s.top + 4]] : [[s.cx - 8, s.top + 1], [s.cx - 4 + s.turn, s.top + 1], [s.cx + s.turn, s.top + 3], [s.cx + 4 + s.turn, s.top + 1], [s.cx + 8, s.top + 1], [s.cx + 3 + s.turn, s.top + 6], [s.cx - 3 + s.turn, s.top + 6]], tube(t.cape!, s.cx - 8, 16))
      skull(p, s.side ? s.cx + 2 : s.cx - 3 + s.turn, s.top + 2)
    },
  },
})
const plateOf = (x: number, w: number) => (u: number) => { const t = (u + 0.5 - x) / w; return SABLE[t < 0.15 ? 2 : t < 0.35 ? 4 : t < 0.6 ? 3 : t < 0.85 ? 2 : 1] }

const VELVET = ramp(hex('#241d2e')), CRIMSON = ramp(hex('#a3152f')), SILK = ramp(hex('#f2ecec')), RUBY = '#e0203c'

/** A thin sword with a basket of silver about the hand. */
const rapier: Held = {
  carry: 'point', long: 21,
  paint(p, at, { flip }) {
    rod(p, at, 1, 22, 1.1, [SILVER[1], SILVER[2], SILVER[4], SILVER[4], SILVER[4]]); rod(p, at, -4, 1, 1.8, VELVET); knob(p, at, -5, 1.3, metal(hex(RUBY)))
    limb(p, at(1.5, -3.4), at(1.5, 3.4), 1.6, 1.6, bright(SILVER), false); limb(p, at(1.5, 3.4 * flip), at(-3.5, 2.8 * flip), 1, 1, bright(SILVER), false)
  },
}

/** A collar like a bat's two wings, which stands higher than the ears. */
function wings(k: Kit, inside: boolean) {
  const { p, s } = k, { cx, top, turn, side, half } = s, up = top - 13
  if (side) { p.poly([[cx - 14, up - 1], [cx - 8, up + 4], [cx - 3, top - 3], [cx + 5, top + 1], [cx + 5, top + 3], [cx - 6, top + 4], [cx - 11, top - 4]], (x, y) => CRIMSON[(x + y) % 5 === 0 ? 1 : 2]); limb(p, [cx - 13.5, up], [cx - 10, top - 3], 2, 2, [VELVET[1], VELVET[2], VELVET[3], VELVET[4], VELVET[4]], false); limb(p, [cx - 10, top - 3], [cx - 5, top + 4], 2, 2, VELVET, false); return }
  for (const d of [-1, 1]) {
    const o = d * (half && d > 0 ? 11 : 13), x = cx + turn * 0.5
    p.poly([[x + o, up], [x + d * 9, up + 8], [x + d * 2, top + 3], [x + d * 7, top + 4], [x + o * 0.92, top - 3]], inside ? (u, v) => CRIMSON[(u * d + v) % 4 === 0 ? 0 : d < 0 ? 2 : 1] : tube(VELVET, x - 13, 26))
    p.line(x + o, up, x + o * 0.92, top - 3, VELVET[d < 0 ? 4 : 2]); p.line(x + o - d, up + 1, x + o * 0.92 - d, top - 3, VELVET[d < 0 ? 3 : 1])
  }
  if (!inside) { p.poly([[cx - 11, top - 5], [cx - 4, top - 2], [cx + 4, top - 2], [cx + (half ? 9 : 11), top - 5], [cx + 7, top + 4], [cx - 7, top + 4]], drape(k.t.cape!, () => cx - 9, () => cx + 9, 0)); p.line(cx - 10, top - 5, cx - 4, top - 2, CRIMSON[3]); p.line(cx - 4, top - 2, cx + 4, top - 2, CRIMSON[2]); p.line(cx + 4, top - 2, cx + (half ? 8 : 10), top - 5, CRIMSON[1]) }
}

const vampire = (c: Build): Build => ({
  ...c, hold: rapier,
  art: {
    behind(k) { if (!k.s.back) { caped(k, k.t.cape!, { long: 0.92, wide: 6, lining: CRIMSON }); if (!k.s.side) wings(k, true) } plain.behind({ ...k, t: { ...k.t, cape: null } }) },
    leg(k, l) { legged(k, l, VELVET, k.t.boots, { up: k.c.sex === 'f' ? 1.1 : 0.8, cuff: k.c.sex === 'f' ? CRIMSON : null }) },
    skirt(k) {
      const { p, s, c } = k
      if (c.sex === 'f') { skirted(k, CRIMSON, { long: 0.9, flare: 2.4, hem: VELVET, deep: 1, from: s.hip - 3, slit: true }); return }
      // The tails of a coat, open in front.
      skirted(k, VELVET, { long: 0.6, flare: 1.5, hem: null, slit: true })
      if (!s.back) p.rect(s.side ? s.cx + 3 : s.cx - 3 + s.turn, s.hip - 2, s.side ? 3 : 6, 2, CRIMSON[1])
    },
    trunk(k) {
      const { p, s, c } = k, { cx, top, hip, side, back, turn } = s, m = cx + turn
      if (c.sex === 'f') {
        band(k, top, hip, clothed(k, CRIMSON))
        // Laced black over the waist, and bare at the throat.
        band(k, top + 7, hip - 1, (x, y) => { const [a, b] = k.span(y), t = (x + 0.5 - a) / (b - a); return !back && !side && Math.abs(x + 0.5 - m) < 1 ? CRIMSON[y % 2 ? 4 : 1] : VELVET[t < 0.2 ? 3 : t < 0.75 ? 2 : 1] })
        if (!back) { if (side) p.rect(cx + 2, top, 3, 2, k.t.skin[2]); else { p.poly([[m - 5, top], [m + 5, top], [m + 3, top + 4], [m, top + 5], [m - 3, top + 4]], (x, y) => k.t.skin[x > m + 2 || y > top + 3 ? 1 : 2]) } p.rect(side ? cx + 1 : m - 3, top, side ? 4 : 6, 1, VELVET[1]); gem(k, side ? cx + 4 : m - 1, top + 1, RUBY) }
        return
      }
      band(k, top, hip, clothed(k, VELVET))
      if (back) return
      if (side) { p.rect(cx + 3, top + 1, 3, hip - top - 2, CRIMSON[2]); p.rect(cx + 4, top, 3, 5, SILK[3]); return }
      p.poly([[m - 4, top], [m + 4, top], [m + 3, hip - 1], [m, hip + 1], [m - 3, hip - 1]], x => CRIMSON[x < m - 1 ? 3 : x < m + 2 ? 2 : 1]); for (const y of [top + 7, top + 9, top + 11]) p.set(m, y, metal(hex('#dcaa3c'))[4])
      for (const d of [-1, 1]) p.line(m + d * 4.5, top, m + d * 3.5, hip - 2, VELVET[d < 0 ? 4 : 3])
      p.poly([[m - 2, top], [m + 2, top], [m + 3, top + 3], [m + 1, top + 6], [m - 1, top + 6], [m - 3, top + 3]], (x, y) => SILK[(x + y) % 3 === 0 ? 1 : 3]); gem(k, m - 1, top + 1, RUBY)
    },
    arm(k, a) { const she = k.c.sex === 'f'; sleeved(k, a, she ? ramp(hex('#3a1624')) : VELVET, { cuff: she ? null : SILK, hand: she ? VELVET : undefined, w: she ? 3.6 : 4.8 }) },
    mantle(k) { const { s } = k; if (s.back) { caped(k, k.t.cape!, { long: 0.92, wide: 4, hem: CRIMSON }) } else plain.mantle({ ...k, c: { ...k.c, trim: hex(RUBY) } }) },
    head(k) {
      const { p, s, c, t } = k, { hx, hy, side, back, half, turn } = s, cx = hx + 8, h = t.hair
      if (s.side) wings(k, true)
      plain.head(k)
      // Her hair goes down inside the cape.
      if (back) { if (c.sex === 'f') caped(k, k.t.cape!, { long: 0.92, wide: 4, hem: CRIMSON }); wings(k, false); return }
      // The hair comes to a point on the forehead.
      const u = side ? hx + 14 : cx - 1 + turn
      if (!side) { p.rect(u - 1, hy + 2, 4, 1, h[2]); p.rect(u, hy + 3, 2, 2, h[2]) } else p.rect(hx + 12, hy + 3, 2, 1, h[1])
      if (c.sex !== 'f') { p.rect(side ? hx + 14 : cx - 1 + turn, hy + 15, 2, side ? 2 : 3, h[1]); p.rect(side ? hx + 13 : cx - 1 + turn, hy + 14, 2, 1, h[2]) }
      else { const g = bright(SILVER); if (side) p.rect(hx + 5, hy + 1, 9, 1, g[3]); else { p.line(hx + 1 + turn, hy + 2, cx + turn, hy, g[2]); p.line(cx + turn, hy, hx + 14 + (turn ? 1 : 0), hy + 2, g[1]); p.rect(cx - 1 + turn, hy - 2, 2, 2, g[4]) } gem(k, side ? hx + 13 : cx - 1 + turn, hy + 1, RUBY); const e = side ? hx + 7 : hx - 1; p.rect(e, hy + 12, 1, 3, hex(RUBY)); if (!side && !half) p.rect(hx + 16, hy + 12, 1, 3, hex(RUBY)) }
    },
  },
})

export const BLACK: [Calling, Calling] = [
  {
    name: 'Gravewarden', line: 'Guards the dead from the living, and now and then the other way about.',
    man: gravewarden(dress('#cfa88e', '#2c2730', '#3d4052', '#6d5590', '#2b2938', 'hood', { cape: hex('#35304a'), beard: true, face: { eyes: hex('#4fae9a'), brow: 'level', mouth: 'calm', jaw: 'square' } })),
    woman: gravewarden(dress('#dab89e', '#d6d4e2', '#3d4052', '#6d5590', '#2b2938', 'hood', { sex: 'f', cape: hex('#35304a'), locks: 'long', lips: hex('#b0606a'), face: { eyes: hex('#4fae9a'), brow: 'level', mouth: 'smile', brows: hex('#8a8698') } })),
  },
  {
    name: 'Vampire', line: 'Very old, very well dressed, and never seen to eat.',
    man: vampire(dress('#d9d2de', '#1c1c2a', '#241d2e', '#a3152f', '#241d2e', 'folk', { cape: hex('#43325e'), boots: hex('#17121c'), locks: 'swept', face: { eyes: hex('#d8182c'), brow: 'fierce', mouth: 'fangs', jaw: 'gaunt', lids: 'narrow', lined: true } })),
    woman: vampire(dress('#e6dce6', '#1c1c2c', '#a3152f', '#a3152f', '#241d2e', 'folk', { sex: 'f', cape: hex('#43325e'), boots: hex('#17121c'), locks: 'waves', lips: hex('#c0102c'), face: { eyes: hex('#d8182c'), brow: 'arch', mouth: 'lips', lids: 'sultry', shade: hex('#7a4a78') } })),
  },
]
