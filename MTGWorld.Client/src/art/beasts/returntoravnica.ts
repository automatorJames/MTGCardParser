import { type Fill, hex, lit, mix, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, EMBER, FLAME, INK, legs, sink, slab, WHITE } from './tools.ts'

type Pt = [number, number]

/** A straight piece as thick one way as another, which a line is not; it may taper. */
const bar = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, wide: number, f: Fill, end = wide) => {
  const n = Math.hypot(x1 - x0, y1 - y0) || 1, u = -(y1 - y0) / n / 2, v = (x1 - x0) / n / 2
  p.poly([[x0 + u * wide, y0 + v * wide], [x1 + u * end, y1 + v * end], [x1 - u * end, y1 - v * end], [x0 - u * wide, y0 - v * wide]], f)
}
/** A limb through several joints, round at each, from one thickness to another. */
const limb = (p: Pixels, at: Pt[], wide: number, f: Fill, end = wide) => at.forEach((a, i) => {
  const w = (k: number) => wide + ((end - wide) * k) / Math.max(1, at.length - 1)
  p.ellipse(a[0], a[1], w(i) / 2, w(i) / 2, f); if (i) bar(p, at[i - 1], a, w(i - 1), f, w(i))
})
/** Points along a curve that bends toward the middle one. */
const bend = (a: Pt, m: Pt, b: Pt, n = 6): Pt[] => Array.from({ length: n + 1 }, (_, i) => { const t = i / n, u = 1 - t; return [u * u * a[0] + 2 * u * t * m[0] + t * t * b[0], u * u * a[1] + 2 * u * t * m[1] + t * t * b[1]] as Pt })
/** Something in front of what is painted already, with a dark edge where the two meet to tell them apart. */
const before = (p: Pixels, draw: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h), own = new Pixels(p.w, p.h)
  draw(q); own.data.set(q.data); q.outline()
  for (let y = 0; y < q.h; y++) for (let x = 0; x < q.w; x++) if (own.solid(x, y) || (q.solid(x, y) && p.solid(x, y))) { const k = (y * q.w + x) * 4; p.set(x, y, [q.data[k], q.data[k + 1], q.data[k + 2]]) }
}
/** Flames with a white heart that stand on a line between two points and lean one way, each tongue leaping by itself. */
const blaze = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, tall: number, lean: number, step: number) => {
  const n = Math.max(3, Math.round(Math.abs(x1 - x0) / 4))
  for (const [k, f] of [[1, hex('#d8401a')], [0.78, EMBER], [0.55, FLAME], [0.34, hex('#fff6c8')]] as [number, RGB][]) for (let i = 0; i <= n; i++) {
    const t = i / n, mid = 1 - Math.abs(t - 0.5) * 1.1, h = tall * k * mid * (0.72 + 0.28 * Math.sin(i * 2.7 + step * Math.PI / 2)), x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t, w = (Math.abs(x1 - x0) / n) * 0.75 * (0.5 + k * 0.5)
    if (k < 0.5 && mid < 0.7) continue
    p.poly([[x - w, y + 1], [x - w * 0.9 + lean * h * 0.3, y - h * 0.45], [x + lean * h, y - h], [x + w * 0.9 + lean * h * 0.3, y - h * 0.4], [x + w, y + 1]], f)
  }
}

const BONE = hex('#d9b585'), OLD = hex('#a77745')
/** A skull in profile with its jaw hanging. */
const skull = (p: Pixels, x: number, y: number, dir: number) => {
  const U = (u: number) => x + dir * u, dim = lit(BONE, 0.7)
  p.ellipse(x - dir, y - 1, 5.6, 4.9, ball(BONE, x - dir, y - 1, 5.6, 4.9)); p.poly([[U(-2), y], [U(5), y - 1], [U(5.5), y + 4], [U(0), y + 5]], BONE); p.poly([[U(-1), y + 5], [U(4.5), y + 6], [U(4), y + 9], [U(1), y + 8]], dim)
  p.ellipse(U(2), y + 0.6, 1.7, 1.7, INK); p.rect(Math.min(U(4), U(5)), y + 2, 1, 1, INK)
}
/** One that looks at you. */
const grin = (p: Pixels, x: number, y: number) => {
  p.ellipse(x, y, 5.6, 5, ball(BONE, x, y, 5.6, 5)); p.rect(x - 3, y + 3, 6, 4, OLD); for (const u of [-3, -1, 1]) p.rect(x + u, y + 4, 1, 2, lit(BONE, 1.3))
  p.rect(x - 4, y, 3, 3, INK); p.rect(x + 1, y, 3, 3, INK); p.rect(x - 1, y + 2, 1, 2, INK)
}
const bone = (p: Pixels, [x0, y0]: Pt, [x1, y1]: Pt, f = OLD) => { bar(p, [x0, y0], [x1, y1], 2.2, f); const n = Math.hypot(x1 - x0, y1 - y0), u = -(y1 - y0) / n * 1.4, v = (x1 - x0) / n * 1.4; for (const [x, y] of [[x0, y0], [x1, y1]]) { p.ellipse(x + u, y + v, 1.6, 1.6, lit(f, 1.15)); p.ellipse(x - u, y - v, 1.6, 1.6, f) } }

/** A rat's fur: dark, with paler hairs all through it. */
const fur = (f: RGB, cx: number, cy: number, rx: number, ry: number): Fill => { const round = ball(f, cx, cy, rx, ry) as (x: number, y: number) => RGB; return (x, y) => { const c = round(x, y), u = Math.floor(x), v = Math.floor(y), k = (u * 7 + Math.floor((v + (u % 3)) / 4) * 5 + 900) % 13; return k === 0 ? lit(c, 1.14) : k === 6 ? lit(c, 0.8) : c } }
const RAT = hex('#2f4b52'), RIM = hex('#7d9ea0'), EYE = hex('#c8f58c'), PINK = hex('#96707a')
/** One of the pack, no more than ears, a nose and a tail that stands up. */
const little = (p: Pixels, view: string, x: number, foot: number, dir: number, hop: number) => {
  const f = lit(RAT, 0.84), y = foot - 6 - hop, U = (u: number) => x + dir * u
  if (view !== 'side') {
    limb(p, bend([x + dir * 4, y + 3], [x + dir * 11, y], [x + dir * 7, y - 12 - hop]), 1.8, PINK, 1); p.ellipse(x, y + 1, 6.4, 5.6, fur(f, x, y + 1, 6.4, 5.6)); for (const u of [-4, 2]) p.rect(x + u, foot - 2 - (u < 0 ? hop : 0), 3, 2, PINK)
    for (const u of [-1, 1]) { p.ellipse(x + u * 4.4, y - 5, 2.7, 2.7, RIM); if (view === 'front') p.ellipse(x + u * 4.4, y - 4.6, 1.6, 1.6, PINK) }
    if (view === 'front') { p.poly([[x - 4, y - 4], [x + 4, y - 4], [x + 1.6, y + 4], [x - 1.6, y + 4]], lit(RAT, 1.12)); p.rect(x - 3, y - 2, 2, 2, EYE); p.rect(x + 1, y - 2, 2, 2, EYE); p.rect(x - 1, y + 3, 2, 1, PINK) } return
  }
  limb(p, bend([U(-6), y + 2], [U(-13), y + 2], [U(-10), y - 9 - hop]), 1.8, PINK, 1); p.ellipse(x - dir, y + 1, 7, 5.2, fur(f, x - dir, y + 1, 7, 5.2)); p.rect(U(-4) - 1, foot - 2, 4, 2, PINK); p.rect(U(4) - 1 + hop, foot - 2, 3, 2, PINK)
  p.poly([[U(2), y - 5], [U(7), y - 4], [U(13), y + 1], [U(11), y + 3], [U(4), y + 3]], lit(RAT, 1.1)); p.ellipse(U(3), y - 5, 2.6, 2.8, RIM); p.ellipse(U(3.4), y - 4.6, 1.5, 1.6, PINK); p.rect(U(7), y - 3, 2, 2, EYE); p.rect(U(12), y, 1, 2, PINK)
}

/** Return to Ravnica. */
export const RETURNTORAVNICA = {
  /** An elf in a green hood, face painted white and black, with shaggy leaves for shoulders and a beaded belt: a skull hangs in the air over one black hand, the other holds a crooked staff with a nest of twigs, and old bones come along at the hem. */
  deathriteShaman: { w: 64, h: 66, body: 42, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 29 : 32, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d, hang = [0, -1, -2, -1][step % 4]
    const hood = hex('#465832'), deep = hex('#232e1d'), leaf = hex('#586e3a'), pale = hex('#9aa763'), robe = hex('#453628'), black = hex('#2b2a2e'), skin = hex('#d3a78c'), white = hex('#f0e6da'), wood = hex('#8a6544'), twig = hex('#5d6a34')
    const staff = (q: Pixels, x: number, y: number) => {
      limb(q, [[x - 2, y + 54], [x, y + 40], [x - 2, y + 30], [x + 1, y + 18], [x, y + 9]], 3, (u, v) => ((v + u) % 9 < 2 ? lit(wood, 0.7) : u < x ? lit(wood, 1.2) : wood))
      // Bare twigs that go every way from its head, a few leaves left on them.
      const twigs: [number, number, number, number][] = [[-8, 3, -2, 5], [-5, -3, -5, 5], [1, -5, -1, 2], [6, -2, 1, 5], [8, 5, 5, 7]]
      for (const [a, b, c, k] of twigs) { const g = bend([x + 1, y + 11], [x + c, y + k], [x + a, y + b], 4); g.forEach((h, i) => { if (i) q.line(g[i - 1][0], g[i - 1][1], h[0], h[1], i < 3 ? wood : twig, i < 3 ? 2 : 1) }) }
      for (const [a, b] of [[-8, 1], [-5, 2], [2, -2], [7, 1], [4, 5], [-3, 6]]) q.rect(x + a, y + b, 2, 2, (a + b) % 2 ? leaf : pale)
    }
    // Three rows of stiff dark leaves, every tip standing off from the one below.
    const shoulder = (q: Pixels, x: number, dir: number) => { for (let r = 2; r >= 0; r--) for (let i = 2; i >= 0; i--) { const u = x + dir * (i * 2.6 - 3 + r * 0.6), v = Y(23) + r * 3.4 + i * 0.6; q.poly([[u - dir * 2, v + 0.5], [u + dir * 2, v - 1.5], [u + dir * (7 + i * 0.7), v + 1 - (2 - r) * 1.6], [u + dir, v + 4]], (_, y) => (y < v + 0.4 ? pale : y < v + 2 ? leaf : deep)) } }
    const hand = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 2.6, 2.4, black); for (const [u, v] of [[-3, -5], [-1, -6], [1, -6], [3, -4]]) q.line(x + u * 0.7, y - 1, x + u, y + v, black) }
    const gown = (q: Pixels, x0: number, x1: number, h0: number, h1: number) => { q.poly([[x0, Y(36)], [x1, Y(36)], [h1, 59], [h1 - 2, 62], [h1 - 5, 59], [(h0 + h1) / 2 + 2, 62], [(h0 + h1) / 2 - 3, 59], [h0 + 3, 62], [h0, 59]], (x, y) => ((x + Math.floor(y / 7) + s + 60) % 6 < 1 ? lit(robe, 0.66) : x < h0 + (h1 - h0) * 0.3 ? lit(robe, 1.2) : x > h0 + (h1 - h0) * 0.72 ? lit(robe, 0.76) : robe)) }
    const beads = (q: Pixels, x0: number, x1: number, y: number) => { for (let x = x0; x < x1; x++) q.rect(x, y, 1, 2, [WHITE, hex('#9a4a38'), hex('#8fb0a8')][Math.abs(x - x0) % 3]) }
    // The bones that will not lie still where they walk.
    const litter = (q: Pixels, near: boolean) => {
      if (!near) { bone(q, [X(-19), 53 - s * 1.5], [X(-12), 61 - s]); bone(q, [X(13), 54 + s * 1.5], [X(22), 61 + s]); return }
      if (back) skull(q, X(-15), 56 - (s > 0 ? 3 : 0), 1); else grin(q, X(-15), 57 - (s > 0 ? 3 : 0)); bone(q, [X(7), 62 - (s < 0 ? 2 : 0)], [X(17), 57 - (s < 0 ? 4 : 0)], BONE)
    }
    if (side) {
      before(p, q => { bone(q, [cx - 15, 53 - s * 1.5], [cx - 9, 61 - s]); staff(q, cx - 15, 8 - d * 0.5) }); before(p, q => { limb(q, [[cx + 2, Y(27)], [cx - 8, Y(36)]], 4, skin); limb(q, [[cx - 8, Y(36)], [cx - 15, Y(34)]], 4, black); q.ellipse(cx - 16, Y(34), 2.8, 2.6, skin) })
      before(p, q => { q.rect(cx - 2 - s * 4, 61 - (s > 0 ? 1 : 0), 7, 3, lit(black, 0.8)); q.rect(cx - 1 + s * 4, 61 - (s < 0 ? 1 : 0), 7, 3, black) })
      before(p, q => { gown(q, cx - 6, cx + 6, cx - 9 - (s ? 2 : 0), cx + 8 + (s ? 2 : 0)); q.poly([[cx - 6, Y(37)], [cx - 7, Y(25)], [cx + 4, Y(23)], [cx + 7, Y(30)], [cx + 6, Y(37)]], slab(black, cx - 7, 14)); q.poly([[cx + 3, Y(24)], [cx + 6, Y(25)], [cx + 7, Y(31)], [cx + 5, Y(33)]], white); beads(q, cx - 6, cx + 6, Y(36)) })
      before(p, q => { q.poly([[cx - 9, Y(25)], [cx - 9, Y(13)], [cx - 6, Y(6)], [cx + 1, Y(3)], [cx + 5, Y(6)], [cx + 7, Y(11)], [cx + 3, Y(22)], [cx + 4, Y(25)]], (x, y) => (x < cx - 6 || y > Y(21) ? deep : y < Y(8) && x < cx + 2 ? leaf : hood)); q.poly([[cx + 1, Y(10)], [cx + 6, Y(9)], [cx + 8, Y(13)], [cx + 10, Y(17)], [cx + 8, Y(18)], [cx + 8, Y(21)], [cx + 4, Y(23)], [cx, Y(19)]], white); q.rect(cx + 1, Y(9), 5, 2, deep); q.rect(cx + 5, Y(13), 3, 2, INK); q.line(cx + 3, Y(15), cx + 5, Y(19), INK); q.rect(cx + 6, Y(19), 3, 1, INK); q.line(cx + 1, Y(13), cx + 2, Y(18), black) })
      before(p, q => { limb(q, [[cx - 2, Y(28)], [cx + 3, Y(36)]], 4.6, skin); limb(q, [[cx + 3, Y(36)], [cx + 18, Y(29)]], 4, black, 3.2); hand(q, cx + 19, Y(27)) }); before(p, q => shoulder(q, cx - 1, -1)); before(p, q => skull(q, cx + 20, 13 + hang, -1)); before(p, q => { grin(q, cx - 13, 57 - (s > 0 ? 3 : 0)); bone(q, [cx + 11, 62 - (s < 0 ? 2 : 0)], [cx + 19, 58 - (s < 0 ? 3 : 0)], BONE) }); return
    }
    before(p, q => litter(q, false)); if (!back) before(p, q => staff(q, X(21), 7 + s * 0.6))
    const raised = (q: Pixels) => { limb(q, [[X(-9), Y(27)], [X(-16), Y(34)]], 4.6, skin); limb(q, [[X(-16), Y(34)], [X(-21), Y(26)]], 4.4, black, 3.4); hand(q, X(-22), Y(24)) }, other = (q: Pixels) => { limb(q, [[X(9), Y(27)], [X(15), Y(36)]], 4.6, lit(skin, 0.86)); limb(q, [[X(15), Y(36)], [X(20), Y(32) + s * 0.6]], 4.2, black); q.ellipse(X(21), Y(31) + s * 0.6, 3, 2.8, skin) }
    if (back) before(p, q => staff(q, X(21), 7 + s * 0.6))
    before(p, raised); before(p, other)
    before(p, q => { for (const u of [-1, 1]) q.rect(X(u * 5) - 3, 61 - (s * u < 0 ? 2 : 0), 6, 3, black) })
    before(p, q => {
      gown(q, cx - 8, cx + 8, cx - 11, cx + 11); q.poly([[cx - 9, Y(24)], [cx + 9, Y(24)], [cx + 7, Y(37)], [cx - 7, Y(37)]], slab(black, cx - 9, 18)); beads(q, cx - 8, cx + 8, Y(36)); if (back) return
      // The pale mark on his breast, like a beaked mask.
      q.poly([[cx - 4, Y(25)], [cx - 1, Y(27)], [cx + 1, Y(27)], [cx + 4, Y(25)], [cx + 3, Y(30)], [cx + 4, Y(33)], [cx, Y(35)], [cx - 4, Y(33)], [cx - 3, Y(30)]], white); q.rect(cx - 2, Y(29), 1, 2, black); q.rect(cx + 1, Y(29), 1, 2, black); q.rect(cx - 1, Y(32), 2, 5, black); for (const u of [-6, 5]) q.rect(cx + u, Y(25), 1, 11, leaf); beads(q, cx - 2, cx + 2, Y(38)); beads(q, cx - 1, cx + 1, Y(41))
    })
    before(p, q => shoulder(q, cx - 9, -1)); before(p, q => shoulder(q, cx + 9, 1))
    before(p, q => {
      q.poly([[cx - 9, Y(25)], [cx - 9, Y(13)], [cx - 6, Y(6)], [cx - 1, Y(2)], [cx + 2, Y(2)], [cx + 6, Y(6)], [cx + 9, Y(13)], [cx + 9, Y(25)], [cx + 4, Y(27)], [cx - 4, Y(27)]], (x, y) => (x < cx - 3 && y < Y(12) ? leaf : x > cx + 5 ? deep : back && Math.abs(x - cx) < 1 ? deep : hood)); if (back) return
      q.poly([[cx - 6, Y(24)], [cx - 6, Y(12)], [cx - 3, Y(7)], [cx + 3, Y(7)], [cx + 6, Y(12)], [cx + 6, Y(24)]], deep); q.poly([[cx - 5, Y(11)], [cx - 2, Y(9)], [cx + 2, Y(9)], [cx + 5, Y(11)], [cx + 5, Y(18)], [cx + 2, Y(23)], [cx - 2, Y(23)], [cx - 5, Y(18)]], x => (x > cx + 2 ? lit(white, 0.84) : white))
      for (const u of [-4, 2]) { q.rect(cx + u, Y(14), 2, 2, INK); q.rect(cx + u + (u < 0 ? 0 : 1), Y(16), 1, 3, black) } q.rect(cx - 1, Y(9), 2, 3, black); q.line(cx - 5, Y(12), cx - 2, Y(13), black); q.line(cx + 4, Y(12), cx + 1, Y(13), black); q.rect(cx - 2, Y(20), 4, 1, INK); q.rect(cx - 1, Y(21), 1, 2, black); beads(q, cx - 3, cx + 3, Y(25))
    })
    before(p, q => skull(q, X(-21), 10 + hang, e)); before(p, q => litter(q, true))
  }, spark(p, view, step) {
    // A green breath about the skull.
    const x = view === 'side' ? 49 : view === 'back' ? 53 : 11; for (let i = 0; i < 4; i++) { const a = i * 1.57 + step * 0.8, u = x + Math.cos(a) * 8, v = 13 + Math.sin(a) * 9; if (!p.solid(u, v)) p.rect(u, v, 1, 1, hex(i % 2 ? '#a8e070' : '#d8f0a0')) }
  } },

  /** The demon bowed over his staff: a head lost in its own fire between two black horns edged with red, shoulders like hedgehogs of bone, both great spiked fists on a bronze staff that flares like a horn, chains, wings of flame, and below the belt nothing but black rags. */
  rakdosLordOfRiots: { w: 120, h: 102, body: 40, glow: 0.14, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 54 : 60, s = legs(step), d = sink(step) + 2, X = (u: number) => cx + e * u, Y = (v: number) => v + d, beat = [0, -3, 0, 3][step % 4]
    const hide = hex('#3b2826'), dark = hex('#1f1519'), rag = hex('#33262c'), skin = hex('#c05a2a'), glowing = hex('#f0924a'), shade = hex('#7a2f1e'), spike = hex('#e6c48a'), horn = hex('#4a3a40'), red = hex('#d8401f'), bronze = hex('#b9803a'), chain = hex('#9d8f92')
    // A wing that burns: an arm that rises and bows over, long dark red streaks hanging from it, and fire all along its top.
    const wing = (q: Pixels, x: number, y: number, dir: number, t: number, k = 1) => {
      const n = 10, arm = bend([0, 4], [13, -44 + beat], [40, -24 + beat], n).map(([u, v]) => [x + dir * u * k, y + v * k] as Pt)
      for (const pass of [0, 1]) for (let i = n; i > 0; i--) {
        if (i % 2 === pass) continue
        const [u, v] = arm[i], long = (36 + Math.sin(i * 0.34) * 9 - i * 0.7 - (i % 3) * 4) * k, tip: Pt = [u + dir * (i < 7 ? 2 : 1), v + long], f = pass ? hex('#9c2a1e') : hex('#651a1b')
        limb(q, bend([u, v], [u + dir * 3, v + long * 0.5], tip, 5), 8 * k, (_, b) => lit(b < v + 7 ? hex('#d2431c') : b > v + long * 0.8 ? lit(f, 0.75) : f, t), 1.5)
      }
      for (let i = 3; i <= n; i++) { const [u, v] = arm[i], h = (5 + (i % 3) * 2 + ((i + step) % 2) * 2); q.poly([[u - 3, v + 1], [u + dir * 2, v - h], [u + 3, v + 1]], lit(EMBER, t)) }
      limb(q, arm, 6.5 * k, lit(hex('#7a1f1b'), t), 4); limb(q, arm.slice(3), 6 * k, lit(EMBER, t), 4); limb(q, arm.slice(3), 3.6 * k, lit(FLAME, t), 2); arm.forEach(([u, v], i) => { if (i > 2 && i < n) q.rect(u - 1, v - 1, 3, 1, lit(hex('#fff6c8'), t)) })
    }
    const links = (q: Pixels, at: Pt[]) => at.forEach(([a, b], i) => { if (!i) return; const [x, y] = at[i - 1], n = Math.round(Math.hypot(a - x, b - y) / 2.5); for (let k = 0; k < n; k++) q.rect(Math.round(x + ((a - x) * k) / n), Math.round(y + ((b - y) * k) / n), 2, 2, (k + i) % 2 ? chain : lit(chain, 0.55)) })
    const pad = (q: Pixels, x: number, y: number, r: number, t: number) => {
      const f = lit(hex('#46302c'), t); for (let i = 0; i < 7; i++) { const a = -2.95 + i * 0.47, o = r + 5.5 + (i % 2) * 2; q.poly([[x + Math.cos(a - 0.16) * (r - 2), y + Math.sin(a - 0.16) * (r - 2)], [x + Math.cos(a) * o, y + Math.sin(a) * o], [x + Math.cos(a + 0.16) * (r - 2), y + Math.sin(a + 0.16) * (r - 2)]], spike) }
      q.ellipse(x, y, r, r * 0.92, ball(f, x, y, r, r)); for (let i = 0; i < 5; i++) { const a = -2.7 + i * 0.56, u = x + Math.cos(a) * r * 0.5, v = y + 1 + Math.sin(a) * r * 0.5; q.poly([[u - 1.6, v + 2.5], [u + Math.cos(a) * 5, v - 5], [u + 1.6, v + 2.5]], spike) }
      for (let i = 0; i < 9; i++) { const a = 0.25 + i * 0.33; q.rect(Math.round(x + Math.cos(a) * r * 0.84), Math.round(y + Math.sin(a) * r * 0.76), 2, 2, i % 2 ? bronze : shade) }
    }
    const arm = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number) => {
      const muscle = ball(skin, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 9, 10) as (x: number, y: number) => RGB
      limb(q, [a, b], 12, (x, y) => lit(muscle(x, y), t), 10); q.line(a[0], a[1] + 3, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + 2, lit(shade, t))
      const n = Math.hypot(c[0] - b[0], c[1] - b[1]), u = (c[0] - b[0]) / n, v = (c[1] - b[1]) / n, m = (k: number, o: number): Pt => [b[0] + u * n * k - v * o, b[1] + v * n * k + u * o]
      for (const k of [0.15, 0.36, 0.57, 0.75]) for (const o of [-1, 1]) { const g = m(k - 0.08, o * 4), h = m(k + 0.08, o * 4), i = m(k, o * (k === 0.36 ? 12 : 9.5)); q.poly([g, i, h], lit(spike, t)) }
      bar(q, b, c, 11, (x, y) => lit(Math.floor(((x - b[0]) * u + (y - b[1]) * v) / n * 12 + 24) % 3 === 0 ? hex('#3a1f1c') : (x - b[0]) * v - (y - b[1]) * u > 1 === (u > 0) ? hex('#9a5230') : hex('#673526'), t), 12); q.ellipse(c[0], c[1], 6, 5.4, ball(lit(glowing, t), c[0], c[1], 6, 5.4)); for (const k of [-3, 0, 3]) q.line(c[0] + k, c[1] - 1, c[0] + k + 1, c[1] + 4, lit(shade, t))
    }
    // The staff: a thin rod above the fists, a thick bronze horn below them.
    const staff = (q: Pixels, a: Pt, b: Pt, c: Pt) => { bar(q, a, b, 2.6, (x, y) => ((x + y) % 7 < 2 ? shade : hex('#e2a04c'))); bar(q, b, c, 5, (x, y) => ((y + 90) % 9 < 2 ? shade : x < (b[0] + c[0]) / 2 ? hex('#e2a04c') : bronze), 7.5); const u = (c[0] - b[0]) * 0.12, v = (c[1] - b[1]) * 0.12; bar(q, [c[0] - u, c[1] - v], [c[0] + u, c[1] + v], 7, hex('#e2a04c'), 15); q.ellipse(c[0] + u, c[1] + v, 7.6, 2.8, bronze); q.ellipse(c[0] + u, c[1] + v, 5.2, 1.5, dark) }
    const hornOf = (q: Pixels, at: Pt[], t: number) => { limb(q, at, 9.5, (x, y) => lit((x + y * 2 + 200) % 7 < 2 ? lit(horn, 0.7) : horn, t), 1.5); at.forEach((a, i) => { if (i) q.line(at[i - 1][0], at[i - 1][1] - 4.2 + (i - 1) * 0.55, a[0], a[1] - 4.2 + i * 0.55, red, 2) }) }
    // Rags that drag on the ground, every tail of them swinging by itself.
    const rags = (q: Pixels, x0: number, x1: number, h0: number, h1: number, trail: number) => {
      const n = 7, w = (h1 - h0) / n, pts: Pt[] = [[x0, Y(56)], [x1, Y(56)], [(x1 + h1) / 2 + 1, Y(74)], [h1, 90]]
      for (let i = n - 1; i >= 0; i--) { const sway = Math.sin(i * 1.9 + step * Math.PI / 2) * 1.8; pts.push([h0 + w * (i + 0.5) + sway + trail, 100 - (i % 2) * 3 - (sway > 1 ? 2 : 0)], [h0 + w * i, 90 - (i % 3) * 2]) }
      q.poly(pts, (x, y) => { const t = (x - h0) / (h1 - h0), g = Math.floor((x - cx) * (1 - (y - 56) * 0.005) * 0.5 + Math.sin(y * 0.16) * 1.4 + 60) % 4; return g === 0 ? dark : g === 2 ? (t < 0.45 ? hex('#5a4046') : rag) : rag })
    }
    if (side) {
      wing(p, cx + 4, Y(45), 1, 0.6, 0.95); before(p, q => wing(q, cx - 8, Y(46), -1, 1, 0.93))
      before(p, q => rags(q, cx - 15, cx + 9, cx - 23, cx + 12, -2)); before(p, q => staff(q, [cx + 45, 6 + d], [cx + 37, Y(43)], [cx + 27, Y(77)]))
      before(p, q => arm(q, [cx + 11, Y(43)], [cx + 21, Y(48)], [cx + 38, Y(37)], 0.72)); before(p, q => q.poly([[cx - 17, Y(40)], [cx - 6, Y(32)], [cx + 11, Y(36)], [cx + 14, Y(48)], [cx + 9, Y(60)], [cx - 14, Y(60)]], slab(hide, cx - 17, 30)))
      before(p, q => hornOf(q, bend([cx + 17, Y(29)], [cx + 29, Y(29)], [cx + 31, Y(14)]), 0.75)); before(p, q => blaze(q, [cx + 1, Y(33)], [cx + 22, Y(31)], 30, -0.12, step))
      before(p, q => { q.poly([[cx + 4, Y(28)], [cx + 15, Y(27)], [cx + 22, Y(33)], [cx + 24, Y(40)], [cx + 20, Y(45)], [cx + 12, Y(44)], [cx + 4, Y(38)]], (x, y) => (y < Y(31) ? shade : x > cx + 19 ? hex('#5c3024') : dark)); q.poly([[cx + 15, Y(34)], [cx + 21, Y(36)], [cx + 15, Y(37)]], FLAME); q.line(cx + 16, Y(41), cx + 22, Y(41), red); q.rect(cx + 20, Y(40), 1, 3, spike) })
      before(p, q => hornOf(q, bend([cx + 7, Y(30)], [cx - 5, Y(25)], [cx - 5, Y(8)]).concat([[cx - 11, Y(6)]]), 1.1))
      before(p, q => { links(q, [[cx - 14, Y(50)], [cx - 6, Y(59)], [cx + 8, Y(58)]]); links(q, [[cx - 10, Y(56)], [cx - 13 - s, Y(74)]]); links(q, [[cx + 3, Y(59)], [cx + 4 - s, Y(70)]]) })
      before(p, q => arm(q, [cx + 2, Y(48)], [cx + 15, Y(57)], [cx + 35, Y(49)], 1)); before(p, q => pad(q, cx - 7, Y(40), 15, 1)); return
    }
    if (!back) { wing(p, X(-12), Y(44), -e, 1); wing(p, X(12), Y(44), e, 0.9) }
    before(p, q => rags(q, cx - 13, cx + 13, cx - 20, cx + 20, 0)); if (back) before(p, q => staff(q, [X(33), Y(4)], [X(16), Y(44)], [X(3), Y(78)]))
    if (back) { before(p, q => arm(q, [X(-20), Y(44)], [X(-25), Y(57)], [X(-8), Y(58)], 0.9)); before(p, q => arm(q, [X(21), Y(44)], [X(29), Y(55)], [X(16), Y(47)], 0.9)) }
    before(p, q => { q.poly([[cx - 21, Y(38)], [cx - 9, Y(31)], [cx + 9, Y(31)], [cx + 21, Y(38)], [cx + 14, Y(59)], [cx - 14, Y(59)]], slab(hide, cx - 20, 40)); if (back) for (const v of [36, 41, 46, 51, 56]) q.poly([[cx - 3, Y(v + 2)], [cx, Y(v - 3)], [cx + 3, Y(v + 2)]], spike) })
    before(p, q => { links(q, [[cx - 13, Y(56)], [cx, Y(61)], [cx + 13, Y(56)]]); links(q, [[cx - 10, Y(58)], [cx - 12 - s, Y(77)]]); links(q, [[cx + 8, Y(59)], [cx + 9 - s, Y(73)]]); links(q, [[cx - 2, Y(61)], [cx - 3 - s, Y(69)]]) })
    const horns = (q: Pixels) => { hornOf(q, bend([cx - 7, Y(29)], [cx - 21, Y(30)], [cx - 18, Y(12)]).concat([[cx - 13, Y(7)]]), 1); hornOf(q, bend([cx + 7, Y(29)], [cx + 21, Y(30)], [cx + 18, Y(12)]).concat([[cx + 13, Y(7)]]), 0.85) }
    const pads = () => { before(p, q => pad(q, X(-22), Y(40), 14, 1)); before(p, q => pad(q, X(22), Y(41), 12.5, 0.9)) }
    if (back) { before(p, q => wing(q, X(-10), Y(46), -e, 1)); before(p, q => wing(q, X(10), Y(46), e, 0.9)) } pads()
    before(p, horns); before(p, q => blaze(q, [cx - 11, Y(31)], [cx + 11, Y(31)], 30, 0, step))
    before(p, q => {
      if (back) { q.poly([[cx - 8, Y(30)], [cx - 4, Y(28)], [cx + 4, Y(28)], [cx + 8, Y(30)], [cx + 9, Y(36)], [cx + 5, Y(41)], [cx - 5, Y(41)], [cx - 9, Y(36)]], (x, y) => (y < Y(31) ? shade : x < cx - 3 ? hide : dark)); return }
      q.poly([[cx - 9, Y(28)], [cx - 4, Y(30)], [cx + 4, Y(30)], [cx + 9, Y(28)], [cx + 9, Y(36)], [cx + 5, Y(45)], [cx, Y(48)], [cx - 5, Y(45)], [cx - 9, Y(36)]], (x, y) => (y < Y(32) ? shade : Math.abs(x + 0.5 - cx) < 1.5 && y < Y(40) ? hex('#5c3024') : dark))
      for (const u of [-1, 1]) q.poly([[cx + u * 2, Y(39)], [cx + u * 7, Y(35)], [cx + u * 7, Y(38)]], FLAME); q.rect(cx - 4, Y(42), 8, 1, red); for (const u of [-4, -1, 2]) q.rect(cx + u, Y(42), 1, 2, spike)
    })
    if (back) return
    before(p, q => staff(q, [X(33), Y(4)], [X(15), Y(48)], [X(3), Y(80)])); before(p, q => arm(q, [X(22), Y(47)], [X(30), Y(58)], [X(14), Y(51)], 0.88)); before(p, q => arm(q, [X(-21), Y(48)], [X(-22), Y(62)], [X(10), Y(61)], 1))
  }, spark(p, view, step) {
    for (let i = 0; i < 9; i++) { const a = (step + i * 1.3) % 4, x = (view === 'side' ? 64 : 60) + Math.sin(i * 2.3) * 40, y = 42 - a * 9 - (i % 3) * 5; if (y > 1 && !p.solid(x, y)) p.rect(x, y, a < 2 ? 2 : 1, 1, a < 1.5 ? FLAME : EMBER) }
  } },

  /** Three dryads grown from one pale root: a tall dark-haired one in a golden green robe with a veil, her hands held out under a crown of lights; a fair one with a white pointed cap and a leaf-green dress; a wild-haired one with a gold band, holding on to a branch. */
  trostani: { w: 78, h: 98, body: 47, glow: 0.08, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 38 : 39, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, b1 = [0, 1, 1, 0][step % 4], b2 = [1, 0, 0, 1][step % 4]
    const skin = hex('#eec29a'), gold = hex('#c9c23e'), sun = hex('#f0e678'), moss = hex('#7f8a2c'), veil = hex('#f4f0d2'), brown = hex('#3d2a22'), fair = hex('#ecd596'), mint = hex('#86bd84'), fern = hex('#2f5238'), curl = hex('#5b4026'), bark = hex('#cbbba0'), scar = hex('#5d4c3e'), wood = hex('#8a6a48')
    const birch = (f: RGB): Fill => (x, y) => ((Math.floor(x) + Math.floor(y / 3) * 5 + 300) % 11 < 3 && Math.floor(y) % 4 === 0 ? scar : (Math.floor(x * 0.7) + Math.floor(y) * 3 + 400) % 23 === 0 ? scar : f)
    const root = (q: Pixels, at: Pt[], w: number, end: number, t = 1) => { limb(q, at, w, birch(lit(bark, t)), end); at.forEach((a, i) => { if (i && w > 5) q.line(at[i - 1][0] - w * 0.2, at[i - 1][1] - w * 0.28, a[0] - w * 0.2, a[1] - w * 0.28, lit(bark, t * 1.25)) }) }
    const branch = (q: Pixels, at: Pt[], w = 2.6) => limb(q, at, w, (x, y) => ((x + y) % 5 < 1 ? lit(wood, 0.7) : wood), 1.2)
    // Her feet: the ends of the root, which feel their way forward one by one.
    const toes = (q: Pixels) => { for (const [u, k, r] of side ? [[-24, 1, 0], [-13, -1, 0], [14, 1, 1], [25, -1, 1]] : [[-29, 1, 0], [-15, -1, 0], [15, 1, 1], [29, -1, 1]]) { const up = s * k > 0 ? 3 : 0, go = side ? s * k * 2 : 0; root(q, [[cx + u * 0.3, 87], [cx + u * 0.7 + go, 87 - up], [cx + u + go, 94 - up]], 8, 3, r ? 0.84 : 1) } }
    const face = (q: Pixels, x: number, y: number, k: number, look: 'front' | 'side') => {
      q.poly([[x - 4 * k, y - 5 * k], [x + 4 * k, y - 5 * k], [x + 4.4 * k, y + 1], [x + 2 * k, y + 6 * k], [x - 1.6 * k, y + 6 * k], [x - 4.4 * k, y + 1]], a => (a > x + 2 * k ? lit(skin, 0.86) : skin))
      if (look === 'side') { q.rect(x + 4 * k, y + 1, 2, 2, skin); q.rect(x + 2, y - 1, 2, 2, INK); q.rect(x + 1, y - 3, 3, 1, brown); q.rect(x + 2, y + 4 * k, 2, 1, hex('#a8483c')); return }
      for (const u of [-3, 1]) { q.rect(x + u, y, 2, 2, INK); q.rect(x + u - (u < 0 ? 1 : 0), y - 2, 3, 1, brown) } q.rect(x - 1, y + Math.round(4 * k), 2, 1, hex('#a8483c'))
    }
    const palm = (q: Pixels, x: number, y: number, dir: number) => { q.ellipse(x, y, 2.3, 2, skin); for (const [u, v] of [[5, -2], [4, -4], [2, -5], [5, 0]]) q.line(x, y, x + dir * u, y + v, skin) }
    const tall = (q: Pixels, x: number) => {
      // The robe, open at the collar in a deep fold, golden above and mossy where it goes over into the wood.
      const w = side ? 0.78 : 1
      q.poly([[x - 5 * w, 30 + d], [x + 5 * w, 30 + d], [x + 11 * w, 36 + d], [x + 11 * w, 52], [x + 12 * w, 84], [x - 12 * w, 84], [x - 11 * w, 52], [x - 11 * w, 36 + d]], (a, y) => { const t = (y - 34) / 48, g = Math.floor((a - x) * 0.45 + Math.sin(y * 0.13) * 1.2 + 40) % 4; return lit(mix(g === 0 ? sun : gold, g === 2 ? hex('#4f4a22') : moss, Math.max(0, Math.min(1, t + (g === 2 ? 0.12 : 0)))), a > x + 6 * w ? 0.84 : 1) })
      if (!back && !side) { q.poly([[x - 4, 29 + d], [x + 4, 29 + d], [x + 1, 41 + d], [x - 1, 41 + d]], skin); q.line(x - 5, 30 + d, x - 1, 43 + d, sun, 2); q.line(x + 4, 30 + d, x, 43 + d, sun, 2) }
    }
    const tallHead = (q: Pixels, x: number) => {
      const y = 23 + d
      if (back) { q.poly([[x - 6, y - 5], [x - 3, y - 9], [x + 3, y - 9], [x + 6, y - 5], [x + 8, y + 12], [x, y + 15], [x - 8, y + 12]], a => ((a - x + 40) % 5 === 0 ? lit(veil, 0.8) : a > x + 3 ? lit(veil, 0.88) : veil)); return }
      if (side) { q.poly([[x + 2, y - 9], [x - 4, y - 8], [x - 8, y - 2], [x - 10, y + 12], [x - 2, y + 11], [x + 2, y - 3]], a => (a < x - 6 ? lit(veil, 0.84) : veil)); q.rect(x - 1, y + 4, 4, 5, lit(skin, 0.86)); face(q, x + 2, y, 1, 'side'); q.poly([[x + 6, y - 5], [x + 2, y - 8], [x - 4, y - 7], [x - 5, y + 9], [x - 1, y + 8], [x + 1, y - 2]], brown); q.line(x + 1, y - 9, x - 4, y - 7, veil, 2); return }
      q.poly([[x - 6, y - 4], [x - 3, y - 9], [x + 3, y - 9], [x + 6, y - 4], [x + 9, y + 10], [x + 5, y + 12], [x - 5, y + 12], [x - 7, y + 7]], veil); q.poly([[x - 6, y + 9], [x - 5, y - 6], [x, y - 8], [x + 5, y - 6], [x + 6, y + 9]], brown); q.rect(x - 2, y + 4, 4, 5, lit(skin, 0.86)); face(q, x, y, 1, 'front'); q.rect(x - 4, y - 5, 8, 2, brown); q.rect(x - 1, y - 4, 2, 1, skin)
    }
    const sister = (q: Pixels, x: number, y: number, light: boolean) => {
      const f = light ? mint : fern, hairs = light ? fair : curl, t = side ? 'side' : 'front', lean = light ? -2 : 0
      // Shoulders and dress; the hem frays into the bark.
      q.poly([[x - 5, y + 8], [x + 5, y + 8], [x + 5, y + 17], [x + 7 + lean, y + 32], [x + 3 + lean, y + 35], [x + lean, y + 31], [x - 3 + lean, y + 36], [x - 7 + lean, y + 31], [x - 5, y + 17]], (a, b) => { const g = (Math.floor(a - x + b * 0.25) + 60) % 5; return g === 0 ? lit(f, 1.3) : g === 3 || a > x + 3 ? lit(f, 0.76) : f })
      if (back) { if (light) q.poly([[x - 5, y - 4], [x + 5, y - 4], [x + 6, y + 13], [x - 6, y + 13]], a => ((a - x + 40) % 4 === 0 ? lit(fair, 0.8) : fair)); else { q.ellipse(x, y, 7.6, 7.4, ball(curl, x, y, 8, 7)); for (const [u, v] of [[-9, -2], [-8, 4], [8, -4], [9, 3]]) q.rect(x + u - 1, y + v, 3, 2, curl) } }
      else {
        if (light) q.poly([[x - 6, y - 4], [x + (side ? 2 : 5), y - 4], [x + (side ? 1 : 6), y + 10], [x + (side ? 0 : 3), y + 12], [x - 5, y + 12], [x - 7, y + 8]], a => ((a - x + 40) % 4 === 0 ? lit(fair, 0.8) : fair)); else { const g = side ? 3 : 0; q.ellipse(x - g, y - 1, 7.8, 7.2, ball(curl, x - g, y, 8, 7)); for (const [u, v] of side ? [[-12, -2], [-11, 4], [-9, 7], [4, -7]] : [[-9, -2], [-8, 4], [8, -5], [9, 1], [8, 5]]) q.rect(x + u - 1, y + v, 3, 2, curl) }
        q.rect(x - 2, y + 4, 4, 4, lit(skin, 0.94)); q.rect(x - 4, y + 7, 8, 2, skin); face(q, x + (side ? 1 : 0), y, 0.85, t); if (!light) for (const u of [-5, 4]) if (!side || u < 0) q.line(x + u, y - 3, x + u, y + 4, sun)
        q.rect(x - 4, y - 5, 8, 2, hairs); if (side && light) q.poly([[x - 6, y - 5], [x, y - 5], [x - 1, y + 2], [x - 2, y + 9], [x - 6, y + 9]], a => ((a - x + 40) % 4 === 0 ? lit(hairs, 0.8) : hairs))
      }
      if (light) { q.poly([[x - 6, y - 3], [x - 5, y - 6], [x - 1, y - 8], [x, y - 13], [x + 1, y - 8], [x + 5, y - 6], [x + 6, y - 3], [x, y - 5]], a => (a < x ? WHITE : veil)) } else { q.rect(x - 6, y - 4, 12, 2, sun); if (!back) q.rect(x - 1 + (side ? 4 : 0), y - 4, 2, 3, WHITE) }
    }
    const Lx = side ? cx - 9 : X(-18), Ly = 43 + b1, Dx = side ? cx + 15 : X(17), Dy = 50 + b2
    const fairOne = () => {
      before(p, q => root(q, bend([Lx - e * 2, Ly + 29], [Lx - e * 2, 90], [cx, 89]), 11, 9)); before(p, q => sister(q, Lx, Ly, true))
      // One hand at her shoulder, the other trailing.
      before(p, q => { const t = side ? 1 : e; limb(q, [[Lx + t * 4, Ly + 11], [Lx + t * 9, Ly + 15], [Lx + t * 4, Ly + 12 - b1]], 2.8, skin); limb(q, [[Lx - t * 5, Ly + 11], [Lx - t * 8, Ly + 17], [Lx - t * 10, Ly + 22 + s]], 2.8, skin) })
    }
    const darkOne = () => {
      before(p, q => sister(q, Dx, Dy, false)); if (back) return
      before(p, q => { branch(q, side ? [[cx - 2, 74], [cx + 10, 68], [cx + 23, 64], [cx + 30, 52], [cx + 29, 42]] : [[cx - 7, 76], [cx + 1, 69], [cx + 17, 68], [cx + 28, 61], [cx + 32, 50], [cx + 30, 42]], 4); branch(q, [[cx + 28, 59], [cx + 34, 54], [cx + 35, 48]], 1.8) }); before(p, q => { limb(q, [[Dx - (side ? 0 : 5), Dy + 11], [Dx - (side ? -2 : 8), Dy + 16], [Dx + (side ? 7 : -12), side ? 66 : 68]], 3, skin); q.ellipse(Dx + (side ? 7 : -12), side ? 66 : 68, 2, 2, skin); if (!side) limb(q, [[Dx + 5, Dy + 11], [Dx + 8, Dy + 15], [Dx + 6, 66]], 2.8, lit(skin, 0.86)) })
    }
    const arms = (q: Pixels, which: number) => {
      if (side) { const f = which < 0 ? 1 : 0.85, r = which < 0 ? 0 : 5; limb(q, [[cx, 37 + d], [cx + 5 + r, 44 + d]], 7, lit(gold, f)); q.poly([[cx + 2 + r, 41 + d], [cx + 9 + r, 39 + d], [cx + 9 + r, 47 + d], [cx + 3 + r, 50 + d]], lit(gold, f * 0.9)); limb(q, [[cx + 8 + r, 42 + d], [cx + 15 + r, 36 + d - s * which]], 3, skin); palm(q, cx + 16 + r, 35 + d - s * which, 1); return }
      const m = which * e, y = d - s * which; limb(q, [[cx + m * 8, 37 + d], [cx + m * 15, 42 + y * 0.5]], 7, which < 0 ? gold : lit(gold, 0.88)); q.poly([[cx + m * 13, 38 + y], [cx + m * 19, 37 + y], [cx + m * 20, 45 + y], [cx + m * 16, 50 + y], [cx + m * 12, 45 + y]], lit(gold, 0.8)); limb(q, [[cx + m * 17, 40 + y], [cx + m * 24, 33 + y]], 3, skin); palm(q, cx + m * 25, 32 + y, m)
    }
    before(p, toes); if (back) before(p, q => branch(q, [[cx - 17, 68], [cx - 28, 61], [cx - 32, 50], [cx - 30, 42]], 3.4)); else if (!side) before(p, q => { branch(q, [[cx - 22, 72], [cx - 31, 58], [cx - 33, 44], [cx - 29, 36]], 3); branch(q, [[cx - 32, 47], [cx - 36, 41]], 1.8) })
    if (side) before(p, q => arms(q, 1))
    if (back) { darkOne(); fairOne() }
    if (side) darkOne()
    before(p, q => tall(q, cx)); if (!side) { before(p, q => arms(q, -1)); before(p, q => arms(q, 1)) } before(p, q => tallHead(q, cx)); if (side) before(p, q => arms(q, -1))
    // The great root, rolled up about all three.
    before(p, q => { root(q, bend([cx - 21, 84], [cx - 4, 96], [cx + 22, 85]), 12, 10); const k = cx + (back ? -20 : 19); q.ellipse(k, 84, 5.4, 4.6, scar); q.ellipse(k, 84, 3.4, 2.7, hex('#33261f')) })
    if (back) before(p, q => root(q, [[cx, 89], [cx - 3, 76], [cx + 1, 66]], 9, 2)); if (!back) { if (!side) darkOne(); fairOne() }
  }, spark(p, view, step) {
    const cx = view === 'side' ? 39 : 39, d = sink(step), w = view === 'side' ? 0.62 : 1, hi = hex('#fffbd0'), lo = hex('#f4e36a')
    // The crown: leaves of light in an arc, the one in the middle a star.
    for (let i = -3; i <= 3; i++) { const a = i * 0.48, x = Math.round(cx + Math.sin(a) * 18 * w), y = Math.round(23 + d - Math.cos(a) * 18), on = (i + step + 8) % 4 !== 0, k = i ? 2 : 3, wide = i ? 1 : 2; for (let v = -k; v <= k; v++) for (let u = -wide; u <= wide; u++) if (Math.abs(v) + Math.abs(u) * 1.4 <= k) p.set(x + u, y + v, on && !u ? WHITE : on ? hi : lo) }
    for (let i = 0; i < 6; i++) { const x = cx + Math.sin(i * 2.1 + step * 0.35) * 30, y = 12 + ((i * 11 + step * 2) % 50); if (!p.solid(x, y)) p.rect(x, y, 1, 1, i % 2 ? lo : hex('#a8e060')) }
  } },

  /** The dragon at his ease, as on a balcony above his city: wine-dark, low on his forelegs like a cat, a long proud neck, a shut and knowing mouth, and a frill of sky-blue webs between dark spines that sweeps back from his face like a mane; one wing stands like an arch. */
  nivMizzetDracogenius: { w: 124, h: 94, body: 41, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', e = back ? -1 : 1, cx = side ? 64 : 62, s = legs(step), d = sink(step), X = (u: number) => cx + e * u, Y = (v: number) => v + d, beat = [0, -2, 0, 2][step % 4]
    const wine = hex('#8c3a30'), lightw = hex('#c0654a'), dim = hex('#55222a'), web = hex('#6f9be6'), sky = hex('#b4cdfa'), deep = hex('#3f5db4'), wingc = hex('#6e3230'), claw = hex('#d8c09a'), amber = hex('#ffd04a')
    const scales = (f: RGB, x0: number, w: number): Fill => (x, y) => { const t = (x + 0.5 - x0) / w, c = t < 0.28 ? lit(f, 1.2) : t > 0.68 ? lit(f, 0.72) : f; return (Math.floor(y) % 4 === 0 && (Math.floor(x) + (Math.floor(y / 4) % 2) * 2) % 4 < 2) ? lit(c, 0.76) : c }
    const frill = (q: Pixels, x: number, y: number, rays: [number, number][], t = 1) => {
      const tip = (i: number, k = 1): Pt => { const a = (rays[i][0] * Math.PI) / 180 + (i % 2 ? 0.02 : -0.02) * s; return [x + Math.cos(a) * rays[i][1] * k, y - Math.sin(a) * rays[i][1] * k] }
      for (let i = 0; i + 1 < rays.length; i++) {
        const a = tip(i), b = tip(i + 1), m: Pt = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2], k: Pt = [x + (m[0] - x) * 0.76, y + (m[1] - y) * 0.76], r = Math.max(rays[i][1], rays[i + 1][1])
        q.poly([[x, y], a, k, b], (u, v) => { const z = Math.hypot(u - x, v - y) / r; return lit(z > 0.66 ? sky : z > 0.44 ? web : deep, t) })
      }
      rays.forEach((_, i) => { bar(q, [x, y], tip(i), 4, lit(wine, t), 1.6); const a = tip(i, 0.35), b = tip(i, 0.8); q.line(a[0], a[1], b[0], b[1], lit(lightw, t)) })
    }
    // A wing held up like an arch: an arm to the wrist, long fingers, and brown skin in folds.
    const wing = (q: Pixels, root: Pt, wrist: Pt, ends: Pt[], t: number) => {
      const rim: Pt[] = [root, wrist]; ends.forEach((a, i) => { rim.push(a); const b = ends[i + 1]; if (b) rim.push([(a[0] + b[0]) * 0.43 + wrist[0] * 0.14, (a[1] + b[1]) * 0.43 + wrist[1] * 0.14]) })
      q.poly(rim, (x, y) => { const g = Math.atan2(y - wrist[1], x - wrist[0]), k = Math.floor((g + 4) * 7) % 3; return lit(k === 0 ? hex('#4b2128') : k === 1 ? wingc : hex('#854038'), t) })
      for (const a of ends) bar(q, wrist, a, 3, lit(wine, t), 1.4); bar(q, root, wrist, 7, lit(wine, t), 4.5); q.line(root[0], root[1] - 2, wrist[0], wrist[1] - 1, lit(lightw, t)); q.poly([[wrist[0] - 2.5, wrist[1]], [wrist[0], wrist[1] - 7], [wrist[0] + 2.5, wrist[1]]], lit(claw, t))
    }
    const paw = (q: Pixels, a: Pt, b: Pt, c: Pt, t: number, dir: number) => { const f = lit(wine, t); limb(q, [a, b], 12, ball(f, (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 9, 9), 9); limb(q, [b, c], 8.5, (x, y) => ((x * 2 + y * 3 + 300) % 9 < 1 ? lit(f, 0.75) : y < (b[1] + c[1]) / 2 - 1 ? lit(f, 1.2) : f), 7); q.ellipse(c[0] + dir * 2, c[1], 6.4, 4, ball(f, c[0], c[1], 6.4, 4)); for (const k of [-3, 1, 5]) { q.rect(c[0] + dir * (k + 1) - 1, c[1] + 2, 3, 2, lit(claw, t)); q.line(c[0] + dir * k, c[1] - 1, c[0] + dir * (k + 1), c[1] + 2, lit(dim, t)) } }
    // His face, turned a little aside: a blunt snout, a bearded chin, and an eye that has read you already.
    const face = (q: Pixels, x: number, y: number, dir: number, full: boolean) => {
      const P = (u: number, v: number): Pt => [x + dir * u, y + v]
      q.poly([P(-7, -6), P(0, -9), P(6, -6), P(13, 0), P(16, 3), P(15, 7), P(7, 9), P(0, 9), P(-7, 5)], (a, b) => (b < y - 3 ? lightw : b > y + 5 || (a - x) * dir < -4 ? dim : wine)); q.poly([P(3, -5), P(7, -5), P(14, 1), P(12, 3)], lightw)
      q.poly([P(1, -2), P(8, 0), P(7, 2), P(2, 1)], INK); q.rect(Math.min(P(4, 0)[0], P(5, 0)[0]), y - 1, 2, 2, amber); q.poly([P(-1, -5), P(9, -2), P(8, 0), P(0, -3)], lit(wine, 1.1)); if (full) { q.rect(x + dir * 12 - 1, y - 1, 2, 2, amber) }
      q.rect(x + dir * 14 - 1, y + 2, 1, 1, INK); const l = P(15, 6), m = P(7, 5), n = P(2, 3); q.line(l[0], l[1], m[0], m[1], INK); q.line(m[0], m[1], n[0], n[1], INK)
      for (const [u, v] of [[1, 9], [6, 9], [10, 8]]) q.poly([P(u - 1.5, v - 1), P(u + 1.5, v - 1), P(u - 1.5, v + 5)], wine); q.poly([P(10, -2), P(13, -7), P(12, 0)], lightw)
    }
    const RAYS: [number, number][] = [[-62, 20], [-38, 25], [-16, 29], [4, 32], [23, 33], [42, 33], [60, 32], [78, 30], [97, 28], [118, 25], [140, 21], [163, 18], [188, 15], [214, 13]]
    if (side) {
      const rays = RAYS.slice(0, 11).map(([a, l]) => [180 - a, l] as [number, number]), hx = cx + 27, hy = Y(36)
      before(p, q => wing(q, [cx + 8, Y(66)], [cx - 4, 18 - beat], [[cx - 28, 9 - beat], [cx - 42, 30 - beat], [cx - 36, 56]], 0.62))
      before(p, q => { limb(q, bend([cx - 30, 80], [cx - 62, 90], [cx - 56, 64 + s], 8), 9, scales(wine, cx - 60, 40), 3); q.poly([[cx - 57, 68 + s], [cx - 61, 57 + s], [cx - 54, 61 + s], [cx - 48, 56 + s], [cx - 51, 68 + s]], web); q.line(cx - 56, 67 + s, cx - 54, 60 + s, wine, 2) })
      before(p, q => paw(q, [cx + 8, Y(74)], [cx + 16 + s * 3, 82], [cx + 30 + s * 5, 88 - (s > 0 ? 2 : 0)], 0.68, 1)); before(p, q => paw(q, [cx - 24, Y(76)], [cx - 20 - s * 2, 84], [cx - 12 - s * 4, 88 - (s < 0 ? 2 : 0)], 0.68, 1))
      before(p, q => { q.poly([[cx - 36, Y(76)], [cx - 32, Y(66)], [cx - 18, Y(64)], [cx + 2, Y(62)], [cx + 18, Y(62)], [cx + 21, Y(74)], [cx + 14, Y(84)], [cx - 20, Y(87)], [cx - 32, Y(84)]], (x, y) => { const c = y < Y(69) ? lit(wine, 1.2) : y > Y(79) ? dim : wine; return (x * 3 + y * 5 + 300) % 13 < 2 ? lit(c, 0.78) : c }) })
      before(p, q => frill(q, hx - 2, hy, rays))
      before(p, q => { limb(q, bend([cx + 10, Y(72)], [cx + 15, Y(56)], [hx - 3, hy + 3], 8), 22, (x, y) => { const m = cx + 11 + (Y(72) - y) * 0.36, t = x - m; const c = t > 4 ? lightw : t < -5 ? dim : wine; return Math.floor(y + Math.abs(t) * 0.4) % 4 === 0 ? lit(c, 0.76) : c }, 10) })
      before(p, q => face(q, hx, hy, 1, false))
      before(p, q => wing(q, [cx - 2, Y(66)], [cx - 20, 30 + beat], [[cx - 44, 20 + beat], [cx - 58, 42 + beat], [cx - 48, 62], [cx - 26, 72]], 1)); before(p, q => paw(q, [cx - 25, Y(77)], [cx - 30 + s * 2, 83], [cx - 21 + s * 4, 88 - (s > 0 ? 2 : 0)], 1, 1)); before(p, q => paw(q, [cx + 7, Y(74)], [cx + 9 - s * 3, 83], [cx + 24 - s * 5, 88 - (s < 0 ? 2 : 0)], 1, 1)); return
    }
    const wings = (q: Pixels, dir: number) => (dir * e > 0
      ? wing(q, [X(12), Y(66)], [X(40), 15 + beat], [[X(57), 30 + beat], [X(58), 56 + beat], [X(47), 76], [X(28), 80]], back ? 0.9 : 0.86)
      : wing(q, [X(-12), Y(67)], [X(-36), 42 - beat], [[X(-57), 50 - beat], [X(-54), 70 - beat], [X(-42), 82], [X(-26), 82]], 1))
    if (!back) { before(p, q => wings(q, 1)); before(p, q => wings(q, -1)) }
    const bodyOf = (q: Pixels) => { q.ellipse(cx, Y(77), 24, 12, scales(wine, cx - 24, 48)); q.poly([[cx - 14, Y(64)], [cx + 14, Y(64)], [cx + 19, Y(80)], [cx - 19, Y(80)]], scales(wine, cx - 17, 34)) }
    const neck = (q: Pixels) => limb(q, bend([X(1), Y(74)], [X(4), Y(56)], [X(-3), Y(39)], 8), 25, (x, y) => { const m = X(1), t = (x + 0.5 - m), c = t < -4 ? lightw : t > 5 ? dim : wine; return !back && Math.abs(t) < 5 ? (Math.floor(y - Math.abs(t) * 0.5) % 4 === 0 ? dim : lit(wine, 1.12)) : Math.floor(y + x) % 4 === 0 ? lit(c, 0.78) : c }, 11)
    const fr = RAYS.map(([a, l]) => [back ? 180 - a : a, l] as [number, number])
    if (back) {
      before(p, q => face(q, X(-5), Y(36), -e, false)); before(p, neck); before(p, q => frill(q, X(-2), Y(36), fr, 0.9)); before(p, q => { q.ellipse(X(-3), Y(36), 7.5, 7.5, ball(wine, X(-3), Y(36), 7.5, 7.5)); limb(q, bend([X(-3), Y(39)], [X(4), Y(56)], [X(1), Y(72)], 8), 11, scales(wine, cx - 9, 18), 22) })
      for (const k of [-1, 1]) before(p, q => paw(q, [cx + k * 17, Y(76)], [cx + k * 24, 83 - (s * k > 0 ? 2 : 0)], [cx + k * 21, 88 - (s * k > 0 ? 2 : 0)], k < 0 ? 1 : 0.8, k))
      before(p, bodyOf); before(p, q => wings(q, 1)); before(p, q => wings(q, -1)); before(p, q => { for (let i = 0; i < 6; i++) q.poly([[cx - 3, Y(54 + i * 5)], [cx, Y(48 + i * 5)], [cx + 3, Y(54 + i * 5)]], lightw) })
      before(p, q => { limb(q, bend([cx, Y(80)], [cx + 10, 92], [cx + 32, 85 + s], 8), 10, scales(wine, cx - 4, 40), 3.5); q.poly([[cx + 31, 83 + s], [cx + 42, 77 + s], [cx + 39, 84 + s], [cx + 43, 89 + s], [cx + 31, 88 + s]], web); q.line(cx + 32, 85 + s, cx + 39, 84 + s, wine, 2) }); return
    }
    before(p, bodyOf); before(p, q => frill(q, X(-1), Y(36), fr)); before(p, neck); before(p, q => face(q, X(-4), Y(36), -1, true))
    before(p, q => paw(q, [cx + 17, Y(74)], [cx + 19, 83], [cx + 4, 88 - (s < 0 ? 3 : 0)], 0.86, -1)); before(p, q => paw(q, [cx - 15, Y(74)], [cx - 13, 82], [cx - 25, 88 - (s > 0 ? 3 : 0)], 1, -1))
  } },

  /** The rat that is a whole cellar of them: blue-black, its mouth wide open on four yellow teeth, one pale eye that shines, whiskers like a burst broom, and smaller ones with eyes like sparks running all around it. */
  packRat: { w: 92, h: 56, body: 34, paint(p, view, step) {
    const back = view === 'back', side = view === 'side', cx = 46, foot = 54, s = legs(step), d = sink(step), e = back ? -1 : 1, Y = (v: number) => v + d
    const light = hex('#5c8386'), gum = hex('#7e3a48'), throat = hex('#2a1018'), tooth = hex('#f2e2a4'), h = (k: number) => (step % 2 === k ? 2 : 0)
    const claws = (q: Pixels, x: number, y: number, t: number) => { q.rect(x - 3, y - 3, 7, 3, lit(PINK, t)); for (const k of [-3, 0, 3]) q.rect(x + k, y - 1, 1, 1, lit(WHITE, t * 0.9)) }
    if (side) {
      before(p, q => little(q, view, 15, foot - 7, 1, h(1))); before(p, q => little(q, view, 62, foot - 8, 1, h(0)))
      before(p, q => limb(q, bend([25, 42 + d], [2, 50], [7, 22 + s * 2], 8), 4, (x, y) => ((x + y) % 4 < 1 ? lit(PINK, 0.7) : PINK), 1.4))
      for (const [x, k] of [[30, -1], [57, 1]]) before(p, q => { limb(q, [[x, Y(40)], [x + 3 + k * s * 4, 50]], 7, lit(RAT, 0.66), 4); claws(q, x + 5 + k * s * 4, foot - (k * s > 0 ? 2 : 0), 0.7) })
      before(p, q => { const f = fur(RAT, 41, 36, 21, 14); q.poly([[22, Y(44)], [16, Y(38)], [21, Y(36)], [18, Y(29)], [25, Y(28)], [24, Y(21)], [32, Y(23)], [33, Y(16)], [40, Y(20)], [43, Y(14)], [48, Y(19)], [60, Y(22)], [64, Y(36)], [58, Y(46)], [40, Y(49)], [28, Y(48)]], f) })
      before(p, q => { limb(q, [[28, Y(40)], [25 + s * 2, 47], [29 + s * 4, 51]], 11, fur(RAT, 28, 42, 8, 9), 4); claws(q, 32 + s * 4, foot - (s > 0 ? 2 : 0), 1) }); before(p, q => { limb(q, [[55, Y(41)], [56 - s * 4, 50]], 8, fur(RAT, 55, 43, 6, 8), 4); claws(q, 58 - s * 4, foot - (s < 0 ? 2 : 0), 1) })
      // The head thrown forward, jaws as far apart as they go.
      const o = step % 2 ? 1 : 0
      before(p, q => { q.poly([[60, Y(30)], [82, Y(26)], [80, Y(36 + o)], [72, Y(43 + o)], [60, Y(38)]], throat); q.poly([[56, Y(32)], [62, Y(36)], [70, Y(42 + o)], [78, Y(39 + o)], [77, Y(43 + o)], [70, Y(47 + o)], [58, Y(43)]], fur(lit(RAT, 0.9), 66, 40, 10, 6)); q.line(64, Y(37), 74, Y(39 + o), gum, 2); q.poly([[74, Y(41 + o)], [78, Y(33 + o)], [79, Y(41 + o)]], tooth) })
      before(p, q => { q.poly([[49, Y(33)], [50, Y(20)], [56, Y(14)], [64, Y(13)], [74, Y(18)], [85, Y(21)], [87, Y(25)], [84, Y(28)], [74, Y(29)], [66, Y(33)], [60, Y(39)], [54, Y(39)]], fur(RAT, 66, 23, 19, 11)); q.line(68, Y(30), 82, Y(28), gum, 2); q.rect(85, Y(21), 3, 3, PINK); q.rect(80, Y(29), 3, 6, tooth); q.rect(83, Y(28), 2, 5, lit(tooth, 0.8)); q.poly([[70, Y(30)], [73, Y(30)], [72, Y(33)]], tooth); q.ellipse(68, Y(19.5), 3.4, 2.8, INK); q.ellipse(68, Y(19), 2.5, 1.9, EYE); q.poly([[63, Y(15)], [72, Y(18)], [72, Y(19)], [64, Y(18)]], lit(RAT, 0.5)) })
      before(p, q => { q.poly([[52, Y(19)], [48, Y(9)], [52, Y(6)], [58, Y(8)], [60, Y(15)], [58, Y(19)]], RIM); q.poly([[54, Y(17)], [51, Y(10)], [53, Y(8.5)], [57, Y(10)], [58, Y(15)], [57, Y(17)]], PINK) }); before(p, q => little(q, view, 76, foot, 1, h(0))); before(p, q => little(q, view, 43, foot, 1, h(1))); return
    }
    const X = (u: number) => cx + e * u
    before(p, q => little(q, view, X(-25), foot - 11, -e, h(0))); before(p, q => little(q, view, X(26), foot - 10, e, h(1)))
    if (!back) before(p, q => limb(q, bend([cx + 10, 42], [cx + 22, 30], [cx + 17, 6 + s * 2], 8), 3.4, PINK, 1.4))
    before(p, q => { for (const k of [-1, 1]) { limb(q, [[cx + k * 11, Y(42)], [cx + k * 14, 50]], 8, lit(RAT, 0.7), 5); claws(q, cx + k * 14, foot - (s * k > 0 ? 2 : 0), 0.85) } })
    before(p, q => q.poly([[cx - 18, Y(42)], [cx - 21, Y(38)], [cx - 17, Y(36)], [cx - 20, Y(31)], [cx - 16, Y(29)], [cx - 17, Y(23)], [cx - 11, Y(20)], [cx - 7, Y(21)], [cx - 4, Y(16)], [cx, Y(19)], [cx + 4, Y(16)], [cx + 7, Y(21)], [cx + 11, Y(20)], [cx + 17, Y(23)], [cx + 16, Y(29)], [cx + 20, Y(31)], [cx + 17, Y(36)], [cx + 21, Y(38)], [cx + 18, Y(42)], [cx + 10, Y(50)], [cx - 10, Y(50)]], fur(RAT, cx, Y(34), 18, 16)))
    const ears = (q: Pixels) => { for (const k of [-1, 1]) { const E = (r: number, f: RGB): void => q.poly([[cx + k * 7, Y(15)], [cx + k * (8 - r * 0.2), Y(9 - r)], [cx + k * (12 + r * 0.4), Y(7 - r)], [cx + k * (15 + r), Y(9)], [cx + k * (13 + r * 0.6), Y(15 + r * 0.5)]], f); E(1.5, RIM); E(-0.6, back ? RAT : PINK) } }
    if (back) {
      before(p, ears); before(p, q => q.ellipse(cx, Y(18), 11.5, 9, fur(RAT, cx, Y(18), 11.5, 9))); before(p, q => { q.ellipse(cx, Y(36), 17, 14, fur(RAT, cx, Y(36), 17, 14)); for (let i = 0; i < 6; i++) q.poly([[cx - 3, Y(25 + i * 3)], [cx, Y(20 + i * 3)], [cx + 3, Y(25 + i * 3)]], i % 2 ? light : lit(RAT, 0.7)) })
      before(p, q => limb(q, bend([cx, Y(44)], [cx - 16, 56], [cx - 15, 22 + s * 2], 9), 4.4, (x, y) => ((x + y) % 4 < 1 ? lit(PINK, 0.7) : PINK), 1.4))
    } else {
      const o = step % 2 ? 1 : 0
      before(p, ears)
      before(p, q => q.poly([[cx - 13, Y(20)], [cx - 9, Y(11)], [cx - 3, Y(9)], [cx + 3, Y(9)], [cx + 9, Y(11)], [cx + 13, Y(20)], [cx + 14, Y(29)], [cx + 9, Y(42 + o)], [cx + 4, Y(47 + o)], [cx - 4, Y(47 + o)], [cx - 9, Y(42 + o)], [cx - 14, Y(29)]], fur(RAT, cx, Y(26), 15, 19)))
      p.poly([[cx - 8, Y(27)], [cx + 8, Y(27)], [cx + 8, Y(36)], [cx + 4, Y(44 + o)], [cx - 4, Y(44 + o)], [cx - 8, Y(36)]], throat); p.ellipse(cx, Y(38 + o), 3.6, 4, gum); p.rect(cx - 3, Y(38 + o), 2, 6, tooth); p.rect(cx + 1, Y(38 + o), 2, 6, tooth)
      before(p, q => { q.poly([[cx - 5, Y(18)], [cx + 5, Y(18)], [cx + 9, Y(26)], [cx + 6, Y(30)], [cx - 6, Y(30)], [cx - 9, Y(26)]], ball(lit(RAT, 1.25), cx, Y(24), 9, 7)); q.rect(cx - 2, Y(21), 4, 3, PINK); q.rect(cx - 3, Y(30), 3, 7, tooth); q.rect(cx, Y(30), 3, 7, lit(tooth, 0.86)) }); for (const k of [-7, 6]) p.rect(cx + k, Y(29), 2, 3, tooth)
      for (const k of [-1, 1]) { p.ellipse(cx + k * 7.5, Y(17.5), 3.4, 3, INK); p.ellipse(cx + k * 7.5, Y(17), 2.5, 2, EYE); p.poly([[cx + k * 12, Y(13)], [cx + k * 3, Y(16)], [cx + k * 3, Y(18)], [cx + k * 12, Y(15.5)]], lit(RAT, 0.5)) }
    }
    before(p, q => little(q, view, X(-27), foot, -e, h(1))); before(p, q => little(q, view, X(28), foot, e, h(0)))
  }, spark(p, view, step) {
    if (view === 'back') return
    // Whiskers, far too many of them, on end.
    const d = sink(step), t = legs(step) * 0.05, at: [number, number, number, number][] = []
    if (view === 'side') [-2.5, -2.15, -1.8, -1.45, -1.1, -0.7, 2.5, 2.85, 3.2].forEach((a, i) => at.push([77 - (i % 2), 24 + d + (i > 5 ? 2 : 0), a + t, [15, 19, 21, 19, 17, 13, 12, 17, 15][i]]))
    else for (let i = 0; i < 6; i++) for (const k of [-1, 1]) at.push([46 + k * 7, 23 + d + (i % 3), k > 0 ? -1.15 + i * 0.3 + t : Math.PI + 1.15 - i * 0.3 - t, 13 + (i % 3) * 3])
    for (const [x, y, a, n] of at) for (let i = 3; i < n; i++) { const g = a + i * 0.016 * (Math.cos(a) < 0 ? -1 : 1), u = x + Math.cos(g) * i, v = y + Math.sin(g) * i; if (u < 90 && v > 1 && (view !== 'side' || Math.hypot(u - 68, v - 19 - d) > 4)) p.set(u, v, hex(i > n * 0.6 ? '#c4dcd6' : '#8fb3b0')) }
  } },
} satisfies Record<string, Beast>
