import { hex, mix } from '../pixels.ts'
import { type Build, dress } from '../people/build.ts'
import { blade, type Held, HIDE, knob, rod } from '../people/held.ts'
import { band, belt, caped, clothed, type Kit, legged, plain, plated, skirted, sleeved } from '../people/parts.ts'
import { bright, drape, globe, limb, metal, ramp, tube } from '../people/pen.ts'
import { type Calling, gem, INK, kneecap, pauldrons, shoulders } from './kit.ts'

// White: the Paladin, whose armor has been polished every morning, and the Inquisitor, whose iron has been in the fire.

const PLATE = metal(hex('#b7c0d2')), GOLD = metal(hex('#dfa52e')), CREAM = ramp(hex('#f1e7ca')), SUN = hex('#fff0a8')

/** The sunrise a paladin wears behind the head: a ring of gold with rays, on a rod from the backplate. */
function nimbus({ p, s }: Kit) {
  const x = s.hx + 8 - (s.side ? 7 : s.half ? (s.back ? 1 : 2) : 0), y = s.hy + 7, flat = s.side ? 0.26 : s.half ? 0.86 : 1, g = bright(GOLD), n = 13
  for (let i = 0; i < n; i++) {
    const a = Math.PI * (0.86 + (1.28 * i) / (n - 1)), long = i % 2 ? 15.4 : 18.4, u = Math.cos(a) * flat, v = Math.sin(a)
    limb(p, [x + u * 11.5, y + v * 11.5], [x + u * long, y + v * long], 2.4, 0.8, i % 2 ? GOLD : g, false)
  }
  p.ellipse(x, y, 12.4 * flat, 12.4, (a, b) => { const d = Math.hypot((a + 0.5 - x) / flat, b + 0.5 - y); return d < 10 || b > y + 5 ? null : d < 11 ? GOLD[1] : a < x ? GOLD[4] : GOLD[2] })
}

const sunblade: Held = {
  carry: 'blade', long: 21,
  paint(p, at) {
    blade(p, at, 3, 22, 4, metal(hex('#c3cee2')), 5); rod(p, at, -4, 2, 2, HIDE)
    limb(p, at(2.5, -4.5), at(3.5, 0), 1.4, 2.4, bright(GOLD), false); limb(p, at(2.5, 4.5), at(3.5, 0), 1.4, 2.4, bright(GOLD), false)
    knob(p, at, 3, 1.8, bright(GOLD)); knob(p, at, -5, 1.7, bright(GOLD))
  },
}

const paladin = (c: Build): Build => ({
  ...c, hold: sunblade,
  art: {
    behind(k) { if (!k.s.back) caped(k, k.t.cape!, { long: 0.86, wide: 5, hem: CREAM }); plain.behind({ ...k, t: { ...k.t, cape: null } }); if (!k.s.looks) nimbus(k) },
    leg(k, l) { legged(k, l, CREAM, bright(PLATE), { up: 0.72, cuff: null }); kneecap(k, l, GOLD) },
    skirt(k) {
      skirted(k, CREAM, { long: 0.5, flare: 2.4, hem: GOLD, deep: 1 })
      // Plates hang from the belt over each hip.
      const { p, s } = k, y = s.hip - 1
      for (const d of s.side ? [0] : [-1, 1]) { const x = s.cx + d * (s.sw - 1.5) - (d ? 0 : 1), w = 3.6; p.poly([[x - w + 1, y], [x + w - 1, y], [x + w, y + 4], [x, y + 7], [x - w, y + 4]], globe(PLATE, x, y + 2, w + 1, 6)); p.line(x - w, y + 4, x, y + 6, GOLD[3]); p.line(x, y + 6, x + w - 1, y + 4, GOLD[1]) }
    },
    trunk(k) {
      const { p, s } = k, x = s.side ? s.cx + 4 : s.cx + s.turn * 1.4
      band(k, s.top, s.hip, plated(k, PLATE))
      band(k, s.top, s.top + 2, tube(GOLD, s.cx - 8, 16))
      if (!s.back) { if (s.side) { p.rect(x, s.top + 4, 2, 4, GOLD[3]); p.rect(x + 1, s.top + 3, 1, 6, GOLD[2]) } else p.stamp(x - 3, s.top + 2, ['...o...', '.o.o.o.', '..gGg..', 'oogGGoo', '..ggg..', '.o.o.o.', '...o...'], { o: GOLD[2], g: GOLD[3], G: GOLD[4] }) }
      belt(k, HIDE, GOLD)
    },
    arm(k, a) { sleeved(k, a, CREAM, { fore: bright(PLATE), hand: PLATE, cuff: GOLD }) },
    mantle(k) {
      pauldrons(k, bright(PLATE), GOLD, k.c.sex === 'f' ? 4.4 : 5.2, 4.4)
      shoulders(k, (x, y, out) => { k.p.rect(x + out * 1.4 - 0.5, y - 4, 1, 4, GOLD[4]) })
      if (k.s.back) caped(k, k.t.cape!, { long: 0.86, wide: 4, hem: CREAM })
      else if (!k.s.side) gem(k, k.s.cx - 1 + k.s.turn, k.s.top + 1, '#58b8e8')
    },
    head(k) {
      plain.head(k)
      const { p, s } = k, { hx, hy, side, back, half } = s, cx = hx + 8
      if (back) nimbus(k)
      // A circlet with a white stone.
      p.rect(side ? hx : hx - (back ? 1 : 0), hy + 3, side ? 15 : half && back ? 14 : back ? 18 : 16, 2, tube(GOLD, hx - 1, 18))
      if (!back) { p.rect(side ? hx + 1 : hx, hy + 5, side ? 14 : 16, 1, k.t.skin[1]); const x = side ? hx + 13 : cx - 2 + s.turn; p.rect(x, hy + 1, side ? 2 : 4, 4, GOLD[3]); p.rect(x + (side ? 0 : 1), hy + 2, 2, 2, SUN) }
    },
  },
})

const BLOOD = ramp(hex('#a01c2c')), LINEN = ramp(hex('#ece6e0')), GRIM = metal(hex('#6a6e7c')), EMBER = hex('#ff7a2a'), HOT = hex('#ffe08a')

/** A ring of iron with rays on a long shaft, straight from the fire. */
const brand: Held = {
  carry: 'pole', long: 24,
  paint(p, at, { tail }) {
    rod(p, at, -Math.min(tail, 17), 15, 2, GRIM); rod(p, at, -4, 4, 2.6, HIDE); knob(p, at, -Math.min(tail, 17), 1.6, GRIM)
    const [x, y] = at(20)
    p.ellipse(x, y, 5, 5, (u, v) => { const d = Math.hypot(u + 0.5 - x, v + 0.5 - y); return d < 2.6 ? null : d < 3.5 ? HOT : EMBER })
    for (const [u, v] of [[26.5, 0], [24.5, -5], [24.5, 5], [20, -7], [20, 7]] as const) { const a = at(20 + (u - 20) * 0.72, v * 0.72), b = at(u, v); limb(p, a, b, 1.8, 0.8, [GRIM[0], hex('#c8401e'), EMBER, HOT, HOT], false) }
    p.ellipse(x, y, 1.3, 1.3, HOT)
  },
}
/** A pierced pot of coals on a chain. */
const censer: Held = {
  carry: 'low', long: 14,
  paint(p, at, { step }) {
    const [x0, y0] = at(0), sway = step === 1 ? -1.5 : step === 3 ? 1.5 : 0, x = x0 + sway, y = y0 + 9
    for (let i = 1; i < 6; i++) p.set(x0 + (sway * i) / 6, y0 + i, GRIM[i % 2 ? 4 : 1])
    p.ellipse(x, y + 1, 3.4, 3.2, globe(GRIM, x, y + 1, 3.4, 3.2, true)); p.rect(x - 1.5, y - 3, 3, 2, GRIM[2]); p.rect(x - 2.5, y + 0.5, 1, 1, HOT); p.rect(x - 0.5, y + 0.5, 1, 1, EMBER); p.rect(x + 1.5, y + 0.5, 1, 1, EMBER); p.rect(x - 1, y + 4, 2, 1, GRIM[0])
  },
}

/** A stiff collar that stands up about the neck, open in front. */
function collar(k: Kit) {
  const { p, s } = k, { cx, top, turn } = s
  if (s.back) { p.poly([[cx - 8, top - 5], [cx + 8, top - 5], [cx + 6, top + 3], [cx - 6, top + 3]], drape(LINEN, () => cx - 8, () => cx + 8, 0)); p.rect(cx - 8, top - 5, 16, 1, BLOOD[2]) }
  else if (s.side) { p.poly([[cx - 7, top - 6], [cx + 1, top - 1], [cx + 5, top + 2], [cx - 5, top + 3]], LINEN[2]); p.line(cx - 7, top - 6, cx + 4, top + 1, BLOOD[2]) }
  else for (const d of [-1, 1]) { const x = cx + turn * 0.7; p.poly([[x + d * 9, top - 5], [x + d * 2, top + 4], [x + d * 5, top + 4], [x + d * 9, top + 1]], d < 0 ? LINEN[3] : LINEN[1]); p.line(x + d * 8.6, top - 5, x + d * 2, top + 3, BLOOD[d < 0 ? 3 : 1]) }
}

const inquisitor = (c: Build): Build => ({
  ...c, hold: brand,
  art: {
    behind(k) {
      const { p, s } = k
      plain.behind(k)
      if (!s.back && !s.side) p.poly([[s.cx - 9 + s.turn, s.top - 6], [s.cx + 9 + s.turn, s.top - 6], [s.cx + 8, s.top + 4], [s.cx - 8, s.top + 4]], BLOOD[0])
    },
    leg(k, l) { legged(k, l, k.t.legs, k.t.boots, { up: k.c.sex === 'f' ? 1 : 0.6, cuff: BLOOD }) },
    skirt(k) {
      const { p, s, c } = k, she = c.sex === 'f'
      skirted(k, LINEN, { long: she ? 0.8 : 0.9, flare: she ? 1.4 : 2, hem: BLOOD, deep: 2, from: s.hip - 3, slit: she })
      // The stole goes on down the front.
      if (!s.back && !she) { const x = s.side ? s.cx + 4 : s.cx + s.turn; const end = s.foot - 4 - (s.aloft ? 4 : 0); p.rect(x - 2, s.hip - 2, s.side ? 3 : 4, end - s.hip + 2, (u, v) => (v > end - 2 ? GOLD[2] : BLOOD[u < x ? 3 : u > x ? 1 : 2])) }
    },
    trunk(k) {
      const { p, s, c } = k, { cx, top, hip, side, back, turn } = s, she = c.sex === 'f'
      band(k, top, hip, clothed(k, LINEN))
      if (she) band(k, hip - 7, hip - 2, (x, y) => { const [a, b] = k.span(y), t = (x + 0.5 - a) / (b - a); return !back && !side && (x === cx + turn - 1 || x === cx + turn) ? ((y & 1) ? HOT : BLOOD[0]) : BLOOD[t < 0.2 ? 3 : t < 0.7 ? 2 : 1] })
      if (!back) {
        if (!side) { p.rect(cx - 2 + turn, top + 1, 4, hip - top - (she ? 8 : 2), x => BLOOD[x < cx + turn - 1 ? 3 : x < cx + turn + 1 ? 2 : 1]); for (let y = top + 3; y < hip - (she ? 8 : 3); y += 3) p.rect(cx - 1 + turn, y, 2, 1, GRIM[4]) }
        else p.rect(cx + 3, top + 1, 2, hip - top - (she ? 8 : 2), BLOOD[2])
      }
      belt(k, HIDE, GRIM)
      // A book of names on a chain at the hip.
      if (!she && !back) { const x = side ? cx - 3 : cx + 3 + turn; p.rect(x, hip + 1, 5, 6, INK); p.rect(x + 1, hip + 1, 3, 5, BLOOD[1]); p.rect(x + 1, hip + 3, 3, 1, GOLD[3]); p.rect(x + 4, hip + 1, 1, 5, LINEN[2]) }
    },
    arm(k, a) { sleeved(k, a, LINEN, { cuff: BLOOD, fore: k.c.sex === 'f' ? undefined : GRIM, hand: k.c.sex === 'f' ? ramp(hex('#7c1622')) : ramp(hex('#3a3038')), w: k.c.sex === 'f' ? 3.8 : 5 }) },
    mantle(k) {
      const { p, s } = k
      // A short red cape on the shoulders, to the elbows.
      if (s.side) p.poly([[s.cx - 4, s.top], [s.cx + 4, s.top], [s.cx + 6, s.top + 6], [s.cx - 7, s.top + 7]], drape(BLOOD, () => s.cx - 7, () => s.cx + 6, s.top + 1))
      else for (const d of s.back ? [0] : [-1, 1]) p.poly(d ? [[s.cx + d * 3 + s.turn * 0.6, s.top], [s.cx + d * (s.sw + 1), s.top + 1], [s.cx + d * (s.sw + 3), s.top + 6], [s.cx + d * (s.sw - 1), s.top + 7], [s.cx + d * 4 + s.turn * 0.6, s.top + 4]] : [[s.cx - s.sw, s.top], [s.cx + s.sw, s.top], [s.cx + s.sw + 3, s.top + 7], [s.cx, s.top + 9], [s.cx - s.sw - 3, s.top + 7]], drape(BLOOD, () => s.cx - s.sw - 3, () => s.cx + s.sw + 3, s.top + 1))
      collar(k)
    },
    head(k) {
      plain.head(k)
      const { p, s, c } = k, { hx, hy, side, back, turn } = s, cx = hx + 8, she = c.sex === 'f', skin = k.t.skin
      // The mark of his own iron on one cheek.
      if (!she && !back) { const u = side ? hx + 9 : hx + 11 + turn; if (!turn || side) { p.rect(u, hy + 10, 3, 1, skin[0]); p.rect(u + 1, hy + 9, 1, 3, mix(skin[0], hex('#c03028'), 0.5)) } }
      const hat = ramp(hex('#7a1522')), lean = she ? 2 : 0, h = she ? 9 : 12, w = she ? 5 : 6
      p.poly([[cx - w - 2, hy + 1], [cx - w + lean, hy - h], [cx + w + lean, hy - h - (she ? 1 : 0)], [cx + w + 2, hy + 1]], tube(hat, cx - w - 1 + lean * 0.5, w * 2 + 2)); p.rect(cx - w + lean, hy - h, w * 2, 1, hat[3])
      p.poly([[cx - w - 2, hy - 3], [cx + w + 2, hy - 3], [cx + w + 2, hy], [cx - w - 2, hy]], tube(LINEN, cx - w - 2, w * 2 + 4))
      if (!back) { const b = side ? cx + 3 : cx - 2 + turn; p.rect(b, hy - 4, 4, 5, GRIM[3]); p.rect(b + 1, hy - 3, 2, 3, INK) }
      p.poly(she ? [[cx - 13, hy + 3], [cx - 8, hy - 0.5], [cx + 8, hy - 1], [cx + 13, hy], [cx + 9, hy + 3], [cx - 8, hy + 4.4]] : [[cx - 13, hy + 1], [cx - 9, hy - 0.5], [cx + 9, hy - 0.5], [cx + 13, hy + 1], [cx + 9, hy + 3.4], [cx - 9, hy + 3.4]], (x, y) => (y >= hy + 2 ? hat[0] : x < cx - 4 ? hat[3] : x > cx + 7 ? hat[1] : hat[2]))
      if (!back) p.rect(side ? hx + 6 : hx + 1, hy + 4, side ? 9 : 14, 1, (x, y) => (p.over(x, y) ? skin[0] : null))
    },
  },
})

export const WHITE: [Calling, Calling] = [
  {
    name: 'Paladin', line: 'Keeps an oath, a bright sword, and a cloth to polish it with.',
    man: paladin(dress('#e8b98f', '#7a4c26', '#f1e7ca', '#dfa52e', '#8b7f6a', 'folk', { cape: hex('#d9982a'), locks: 'swept', face: { eyes: hex('#3f78b8'), brow: 'level', mouth: 'smile', jaw: 'square', lids: 'open' } })),
    woman: paladin(dress('#e2ab82', '#d8a548', '#f1e7ca', '#dfa52e', '#8b7f6a', 'folk', { sex: 'f', cape: hex('#d9982a'), locks: 'waves', lips: hex('#c4685a'), face: { eyes: hex('#3f8a9a'), brow: 'level', mouth: 'smile' } })),
  },
  {
    name: 'Inquisitor', line: 'Has a list, a hot iron, and all the time in the world.',
    man: inquisitor(dress('#d8b49a', '#6a6670', '#ece6e0', '#a01c2c', '#3a3440', 'folk', { locks: 'short', boots: hex('#2f2730'), face: { eyes: hex('#b83a30'), brow: 'fierce', mouth: 'scowl', jaw: 'gaunt', lids: 'narrow', lined: true } })),
    woman: inquisitor(dress('#ecc8ae', '#2a1c26', '#ece6e0', '#a01c2c', '#3a3440', 'folk', { sex: 'f', also: censer, locks: 'waves', boots: hex('#7c1622'), lips: hex('#c01f38'), face: { eyes: hex('#a83a48'), brow: 'fierce', mouth: 'lips', lids: 'sultry', shade: hex('#8a4a5a') } })),
  },
]
