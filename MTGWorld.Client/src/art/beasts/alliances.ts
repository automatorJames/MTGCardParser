import { type Fill, hex, lit, Pixels, type RGB } from '../pixels.ts'
import { ball, type Beast, INK, legs, man, orb, sink, slab, STEEL, WHITE } from './tools.ts'

type Spot = [number, number]
/** A number from 0 to 1 that is always the same for the same place. */
const grain = (x: number, y: number) => { const v = Math.sin(x * 12.9898 + y * 78.233) * 43758.5453; return v - Math.floor(v) }
/** Something painted by itself and laid over the rest with its own dark edge, so that it stands out from what is behind it. */
const over = (p: Pixels, paint: (q: Pixels) => void) => {
  const q = new Pixels(p.w, p.h); paint(q); q.outline()
  for (let k = 0; k < q.data.length; k += 4) if (q.data[k + 3]) p.data.set(q.data.subarray(k, k + 4), k)
}
/** A thick limb through some points. */
const limb = (p: Pixels, pts: Spot[], r0: number, r1: number, f: Fill) => {
  const n = pts.length - 1
  for (let i = 0; i <= n * 14; i++) { const u = i / 14, k = Math.min(n - 1, Math.floor(u)), t = u - k, r = r0 + (r1 - r0) * (u / n); p.ellipse(pts[k][0] + (pts[k + 1][0] - pts[k][0]) * t, pts[k][1] + (pts[k + 1][1] - pts[k][1]) * t, r, r, f) }
}

/** Alliances. */
export const ALLIANCES = {
  /** A lilac hippopotamus with a pleased look and a parrot's green wings, which beat all the while and seldom lift it. */
  phelddagrif: { w: 80, h: 56, body: 31, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), foot = 54, dip = sink(step), hide = hex('#b697d6'), pale = hex('#dcc8ee'), dim = hex('#7d5fa6'), toe = hex('#a9d3ea'), lime = hex('#cdec62'), green = hex('#6cc23c'), deep = hex('#2f7d38')
    // The wing goes up from the shoulder and then away, with the quills in a fan below its edge.
    const wing = (q: Pixels, x: number, y: number, dir: number, size: number, turn: number, f = 1) => {
      const at = (u: number, v: number): Spot => { const c = Math.cos(turn), n = Math.sin(turn); return [x + dir * (u * c - v * n) * size, y + (u * n + v * c) * size] }
      const edge = [at(0, 0), at(0, -8), at(3, -14), at(9, -17), at(15, -18)]
      for (let i = 10; i >= 0; i--) {
        const t = i / 10, k = Math.min(3, Math.floor(t * 4)), b = t * 4 - k, e0: Spot = [edge[k][0] + (edge[k + 1][0] - edge[k][0]) * b, edge[k][1] + (edge[k + 1][1] - edge[k][1]) * b], a = 1.15 - t * 1.25, long = 11 + t * 4
        const c = Math.cos(a + turn), n = Math.sin(a + turn), tip: Spot = [e0[0] + dir * c * long * size, e0[1] + n * long * size]
        q.line(e0[0], e0[1], tip[0], tip[1], lit(i % 2 ? green : deep, f), 2); q.line(e0[0] + dir * c * 3, e0[1] + n * 3, e0[0] + dir * c * long * 0.72 * size, e0[1] + n * long * 0.72 * size, lit(i % 2 ? lime : green, f), i % 2 ? 2 : 1)
      }
      for (let i = 0; i < 4; i++) q.line(edge[i][0], edge[i][1], edge[i + 1][0], edge[i + 1][1], lit(pale, f), 2)
      q.set(edge[1][0] - dir * 1.5, edge[1][1], WHITE); q.set(edge[2][0] - dir * 1.5, edge[2][1] - 1, WHITE)
    }
    const flap = [0, 0.3, 0.62, 0.3][step % 4]
    const leg = (x: number, y: number, lift: number, f: RGB) => { p.rect(x, y, 8, foot - y - lift, slab(f, x, 8)); p.rect(x - 0.5, foot - 2 - lift, side ? 9 : 8, 2, f); for (const u of [0, 3, 6]) p.rect(x + u, foot - lift, 2, 1, toe) }
    if (side) {
      const y = 37 + dip
      wing(p, 45, y - 9, -1, 0.9, flap * 0.8, 0.72)
      p.line(22, y - 4, 16, y - 1 - s, dim, 2); p.rect(14, y - 1 - s, 3, 4, deep)
      leg(26 - s * 2, y + 4, s < 0 ? 0 : s, dim); leg(48 + s * 2, y + 4, s < 0 ? 1 : 0, dim)
      orb(p, 38, y, 17.5, 11.5, hide); p.ellipse(38, y - 7, 10, 2.4, pale)
      leg(22 + s * 2, y + 4, s < 0 ? 1 : 0, hide); leg(43 - s * 2, y + 4, s > 0 ? 1 : 0, hide)
      // Its head, more nose than anything.
      over(p, q => {
        const hx = 56, hy = y - 5
        q.ellipse(hx - 4, hy - 9, 2, 3, hide); q.ellipse(hx + 2, hy - 10, 2.2, 3.2, hide); q.rect(hx + 1, hy - 11, 2, 3, hex('#e79ac0'))
        q.ellipse(hx - 1, hy, 8.5, 8.6, ball(hide, hx - 1, hy, 8.5, 8.6)); q.ellipse(hx + 8, hy + 5, 8, 6.6, ball(hide, hx + 8, hy + 5, 8, 6.6)); q.ellipse(hx + 8, hy + 1.5, 6, 2.2, pale)
        q.rect(hx + 10, hy - 2, 3, 2, hide); q.set(hx + 11, hy - 1, INK); q.set(hx + 12, hy - 1, INK)
        q.line(hx + 15, hy + 7, hx + 5, hy + 8, INK); q.line(hx + 5, hy + 8, hx + 2, hy + 5, INK); q.rect(hx + 11, hy + 8, 2, 2, WHITE)
        for (const [u, v] of [[8, 3], [11, 4], [9, 5]]) q.set(hx + u, hy + v, dim)
        q.rect(hx, hy - 5, 4, 5, WHITE); q.rect(hx + 1, hy - 4, 3, 4, hex('#4aa3d8')); q.rect(hx + 2, hy - 3, 2, 2, INK); q.set(hx + 1, hy - 4, WHITE); q.rect(hx - 1, hy - 7, 4, 1, dim)
      })
      over(p, q => wing(q, 41, y - 5, -1, 1, flap))
      return
    }
    const cx = 40, y = 37 + dip
    if (!back) for (const d of [-1, 1]) wing(p, cx + d * 8, y - 7, d, 0.85, flap, d < 0 ? 1 : 0.86)
    leg(cx - 12, y + 4, s > 0 ? 2 : 0, back ? hide : dim); leg(cx + 4, y + 4, s < 0 ? 2 : 0, dim)
    if (back) {
      for (const d of [-1, 1]) p.ellipse(cx + d * 6, y - 15, 2.4, 3.4, hide)
      orb(p, cx, y - 9, 9, 7, hide); orb(p, cx, y, 14, 12.5, hide); p.ellipse(cx - 3, y - 7, 6, 2.2, pale)
      for (const d of [-1, 1]) over(p, q => wing(q, cx + d * 7, y - 5, d, 0.85, flap, d < 0 ? 1 : 0.86))
      p.line(cx - 1, y - 1, cx - 1 + s, y + 6, dim, 2); p.ellipse(cx + s, y + 8, 2, 2.6, deep); p.set(cx - 1 + s, y + 7, green)
      return
    }
    orb(p, cx, y, 14, 12, hide)
    over(p, q => {
      const hy = y - 6
      for (const d of [-1, 1]) { q.ellipse(cx + d * 8, hy - 8, 2.8, 3.4, hide); q.ellipse(cx + d * 8, hy - 7.6, 1.4, 2, hex('#e79ac0')) }
      q.ellipse(cx, hy - 1, 9.5, 8.5, ball(hide, cx, hy, 9.5, 9)); q.ellipse(cx, hy + 7, 12, 7, ball(hide, cx, hy + 7, 12, 7)); q.ellipse(cx - 1, hy + 3.4, 8, 2.2, pale)
      for (const d of [-1, 1]) { q.ellipse(cx + d * 5, hy + 3, 2.2, 1.6, hide); q.rect(cx + d * 5 - 1, hy + 3, 2, 1, INK) }
      for (const [u, v] of [[-7, 7], [-4, 6], [3, 6], [6, 7], [-5, 8], [5, 8]]) q.set(cx + u, hy + v, dim)
      q.line(cx - 9, hy + 8, cx - 6, hy + 11, INK); q.rect(cx - 6, hy + 11, 12, 1, INK); q.line(cx + 8, hy + 8, cx + 5, hy + 11, INK); q.rect(cx - 5, hy + 10, 2, 2, WHITE); q.rect(cx + 3, hy + 10, 2, 2, WHITE)
      for (const d of [-1, 1]) { const u = cx + (d < 0 ? -7 : 3); q.rect(u, hy - 5, 4, 5, WHITE); q.rect(u + (d < 0 ? 1 : 0), hy - 4, 3, 4, hex('#4aa3d8')); q.rect(u + 1, hy - 3, 2, 2, INK); q.set(u + (d < 0 ? 1 : 0), hy - 4, WHITE); q.rect(u, hy - 7, 4, 1, dim) }
    })
  } },

  /** A black crow with a violet sheen, a crest it has slept on and a sour eye, that goes about standing on its own small thundercloud. */
  stormCrow: { w: 76, h: 58, body: 42, flies: true, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', t = step % 4, cx = 38, black = hex('#3a3154'), sheen = hex('#7d5fae'), night = hex('#221c36'), beak = hex('#c0633a'), shin = hex('#8a7a62'), dip = sink(step), y = 23 + dip
    const wing = (q: Pixels, x: number, v: number, d: number, lift: number, f: number) => {
      // Up, across, down, across.
      const n = 9, len = 22
      for (let i = n; i >= 0; i--) {
        const k = i / n, u = x + d * len * k * 0.8, w = v - Math.sin(k * 1.9) * 7 - lift * k, a = 1.35 - k * 0.95 - lift * 0.012, long = 8 + k * 6
        q.line(u, w, u + d * Math.cos(a) * long, w + Math.sin(a) * long, lit(i % 2 ? black : night, f), 2); q.line(u + d * Math.cos(a) * long * 0.6, w + Math.sin(a) * long * 0.6, u + d * Math.cos(a) * long, w + Math.sin(a) * long, lit(i % 2 ? sheen : black, f), 1)
      }
      for (let i = 0; i <= 18; i++) { const k = i / 18, u = x + d * len * k * 0.8, w = v - Math.sin(k * 1.9) * 7 - lift * k; q.rect(u - 1, w - 1, 3, 3, lit(black, f * 1.05)); q.set(u, w - 1, lit(sheen, f)) }
    }
    const lift = [8, 2, -5, 2][t]
    const cloud = () => {
      const top = hex('#98a2c0'), mid = hex('#606888'), low = hex('#3f4460'), b = t === 1 || t === 2 ? 1 : 0
      const puffs: [number, number, number][] = [[33, 46 - b, 7], [23, 48 + b, 6], [45, 47 + b, 6.4], [16, 51, 4.6], [53, 51, 4.6], [28, 51, 5], [39, 51, 5.4], [48, 52, 4]]
      over(p, q => { q.rect(19, 50, 38, 5, low); for (const [u, v, r] of puffs) q.ellipse(side ? u + 4 : u + 3, v, r, r * 0.9, (x, w) => { const k = (x - u - 3) * 0.3 + (w - v) * 0.9; return w > 54 ? null : k < -r * 0.45 ? top : k > r * 0.3 ? low : mid }) })
    }
    // Crest, a scowl and a hooked beak.
    const crest = (hx: number, hy: number, tips: Spot[]) => { for (const [i, [u, v]] of tips.entries()) p.line(hx + Math.sign(u) * 2, hy - 2, hx + u, hy + v + ((t + i) % 2), i % 2 ? sheen : black, 2) }
    const shins = (a: number, b: number) => { for (const [x, f] of [[a, 1], [b, 0.75]]) { p.line(x, y + 8, x + (side ? -2 : 0), y + 12, lit(shin, f), 1); p.line(x + (side ? -2 : 0), y + 13, x, 42, lit(shin, f), 1) } }
    const toes = (a: number, b: number) => { for (const x of [a, b]) { p.rect(x - 2, 42, 5, 1, shin); p.set(x - 3, 43, shin); p.set(x, 43, shin); p.set(x + 3, 43, shin) } }
    if (side) {
      wing(p, cx + 2, y - 1, -1, lift + 3, 0.72)
      for (let i = 0; i < 4; i++) p.line(cx - 8, y + 4, cx - 19 + i, y + 6 + i * 2 + (i + t) % 2, i % 2 ? sheen : night, 2)
      shins(cx - 3, cx + 4); cloud(); toes(cx - 3, cx + 5)
      p.ellipse(cx - 1, y + 3, 10, 6.6, ball(black, cx - 1, y + 3, 10, 6.6)); p.poly([[cx + 2, y - 2], [cx + 7, y - 9], [cx + 13, y - 5], [cx + 9, y + 5]], black)
      const hx = cx + 11, hy = y - 8
      crest(hx, hy, [[-9, 0], [-9, -4], [-7, -8], [-3, -10], [1, -10], [-8, 4]])
      p.ellipse(hx, hy, 5.6, 5.2, ball(black, hx, hy, 5.6, 5.2)); p.poly([[hx + 5, hy - 3], [hx + 10, hy - 1], [hx + 12, hy + 3], [hx + 11, hy + 6], [hx + 9, hy + 3], [hx + 4, hy + 3]], beak); p.line(hx + 5, hy + 1, hx + 8, hy + 1, lit(beak, 0.6)); p.line(hx + 5, hy - 2, hx + 9, hy - 1, lit(beak, 1.3))
      p.rect(hx + 1, hy - 2, 3, 3, hex('#e9dcff')); p.rect(hx + 2, hy - 1, 2, 2, INK); p.line(hx, hy - 4, hx + 4, hy - 2, night, 1)
      over(p, q => wing(q, cx + 3, y + 1, -1, lift, 1.05))
      return
    }
    if (!back) for (let i = -2; i <= 2; i++) p.line(cx + i, y + 6, cx + i * 3, y + 12, i % 2 ? sheen : night, 2)
    for (const d of [-1, 1]) wing(p, cx + d * 5 - (d > 0 ? 1 : 0), y, d, lift, d < 0 ? 1.05 : 0.86)
    shins(cx - 5, cx + 4); cloud(); toes(cx - 5, cx + 4)
    p.ellipse(cx, y + 3, 7.4, 8, ball(black, cx, y + 3, 7.4, 8))
    if (!back) for (const [u, v] of [[-3, 2], [1, 1], [-1, 4], [3, 4], [-4, 5], [1, 7]]) p.rect(cx + u, y + v, 2, 1, sheen)
    const hy = y - 8
    crest(cx, hy, [[-9, -1], [-8, -5], [-5, -9], [-1, -11], [4, -10], [8, -6], [9, -2]])
    p.ellipse(cx, hy, 6.4, 5.8, ball(black, cx, hy, 6.4, 5.8))
    if (back) { p.rect(cx - 1, hy - 3, 2, 5, sheen); over(p, q => { for (let i = -2; i <= 2; i++) q.line(cx + i * 1.4, y + 4, cx + i * 3, y + 13 - Math.abs(i) + (i + t & 1), i % 2 ? sheen : black, 2) }); return }
    for (const d of [-1, 1]) { const u = cx + (d < 0 ? -5 : 2); p.rect(u, hy - 1, 3, 3, hex('#e9dcff')); p.rect(u + (d < 0 ? 1 : 0), hy, 2, 1, INK); p.line(cx + d * 6 - (d > 0 ? 1 : 0), hy - 3, cx + d * 2 - (d > 0 ? 1 : 0), hy - 1, night, 1) }
    p.poly([[cx - 2, hy + 1], [cx + 2, hy + 1], [cx + 2, hy + 5], [cx, hy + 9], [cx - 2, hy + 5]], beak); p.rect(cx - 2, hy + 1, 2, 3, lit(beak, 1.3)); p.rect(cx - 1, hy + 6, 2, 2, lit(beak, 0.65))
  }, spark(p, view, step) {
    const t = step % 4, x = view === 'back' ? 44 : 30
    // It rains a little, and now and then there is a flash.
    if (t === 3) { const f = hex('#ffe873'); p.line(x + 2, 45, x - 1, 49, f, 2); p.line(x - 1, 49, x + 3, 50, f, 2); p.line(x + 3, 50, x, 57, f, 1) }
    for (let i = 0; i < 6; i++) { const u = 20 + i * 7, v = 55 + (i * 2 + t) % 3; if (t !== 3 || Math.abs(u - x) > 3) { p.set(u, v, hex('#a8dcff')); p.set(u, v - 1, hex('#6aa8dc')) } }
  } },

  /** Dead and dressed for court: a red coat over bare ribs, a grey stole as stiff as a gravestone, a helm all black horns, and an axe he carries head down. His jaw won't stay shut. */
  lordOfTresserhorn: { w: 66, h: 64, body: 34, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), dip = sink(step), cx = 33, foot = 62, red = hex('#96282f'), wine = hex('#5c1824'), stone = hex('#6a727c'), slate = hex('#454b56'), bone = hex('#d9d3b4'), iron = hex('#2c3440'), blue = hex('#5f7f95'), top = foot - 37 + dip, hem = foot - 3
    const stoned: Fill = (x, y) => { const k = (Math.floor(y) + (Math.floor(x / 2) & 1) * 2) & 3; return k === 0 ? slate : k === 1 ? lit(stone, 1.22) : stone }
    const axe = (q: Pixels, x: number, y: number, d: number) => {
      // The handle goes up past his shoulder, and the head hangs by the ground.
      const wood = hex('#6f5138')
      q.line(x + d * 3, y - 21, x, y + 11, wood, 2); for (let i = 0; i < 4; i++) q.rect(x + d * 3 - (i > 2 ? d : 0), y - 21 + i * 2, 2, 1, hex('#c9a878'))
      q.poly([[x, y + 5], [x + d * 4, y + 4], [x + d * 7, y], [x + d * 8, y - 5], [x + d * 11, y - 1], [x + d * 13, y + 7], [x + d * 11, y + 15], [x + d * 8, y + 19], [x + d * 7, y + 13], [x + d * 4, y + 10], [x, y + 9]], (a, b) => ((a - x) * d > 10.5 - ((b - y - 7) / 6) ** 2 ? STEEL : lit(STEEL, 0.62)))
      q.poly([[x, y + 5], [x - d * 5, y + 7], [x, y + 9]], lit(STEEL, 0.62))
    }
    const glove = (q: Pixels, x: number, y: number, f: number) => { q.rect(x - 1, y, 7, 3, lit(iron, f * 1.25)); q.rect(x, y + 3, 5, 4, lit(iron, f)); q.rect(x + 1, y + 7, 1, 1, lit(iron, f)); q.rect(x + 3, y + 7, 1, 1, lit(iron, f)); q.rect(x - 1, y, 7, 1, lit(blue, f)) }
    const boot = (x: number, lift: number, f: number) => { p.rect(x, foot - 8 - lift, 6, 7, lit(iron, f)); p.rect(x, foot - 1 - lift, side ? 8 : 6, 2, lit(iron, f * 0.8)) }
    const horn = (x: number, y: number, pts: Spot[], f = 1) => { let a: Spot = [x, y]; pts.forEach((b, i) => { p.line(a[0], a[1], x + b[0], y + b[1], lit(iron, f), i ? (i > 1 ? 1 : 2) : 3); p.line(a[0], a[1], x + b[0], y + b[1], i ? lit(blue, f) : lit(iron, f * 1.5), 1); a = [x + b[0], y + b[1]] }) }
    if (side) {
      boot(cx - 4 - s * 3, s > 0 ? 1 : 0, 0.8); boot(cx - 3 + s * 3, s < 0 ? 1 : 0, 1.1)
      // The far hand gropes ahead.
      limb(p, [[cx + 3, top + 6], [cx + 7, top + 12], [cx + 12 - s, top + 14]], 3, 2.4, wine); p.rect(cx + 12 - s, top + 12, 3, 5, iron); p.rect(cx + 15 - s, top + 13, 3, 2, iron); p.rect(cx + 15 - s, top + 16, 2, 1, iron)
      p.poly([[cx - 6, top + 2], [cx + 5, top + 2], [cx + 7, top + 18], [cx + 8 + s, hem], [cx - 10 + s, hem], [cx - 8, top + 16]], slab(red, cx - 9, 18)); for (const u of [-6, -2]) p.line(cx + u, top + 18, cx + u - 1 + s, hem - 1, wine)
      p.poly([[cx + 2, top + 1], [cx + 6, top + 2], [cx + 9, top + 18], [cx + 10 + s, hem + 1], [cx + 5 + s, hem + 1]], stoned)
      p.rect(cx - 7, top + 15, 13, 2, INK)
      p.poly([[cx - 9, top + 1], [cx - 7, top - 2], [cx + 6, top], [cx + 7, top + 4], [cx - 4, top + 6]], stoned)
    } else {
      boot(cx - 8, s > 0 ? 2 : 0, 1.1); boot(cx + 2, s < 0 ? 2 : 0, 0.8)
      p.poly([[cx - 9, top + 1], [cx + 9, top + 1], [cx + 8, top + 15], [cx + 13 + s, hem], [cx - 13 + s, hem], [cx - 8, top + 15]], slab(red, cx - 13, 26))
      for (const u of [-9, -6, 7, 10]) p.line(cx + u * 0.7, top + 18, cx + u + s, hem - 1, wine)
      if (!back) {
        // The coat is open on one side, and so is he.
        p.poly([[cx + 3, top + 4], [cx + 8, top + 4], [cx + 7, top + 14], [cx + 3, top + 14]], hex('#3a2a30')); for (let i = 0; i < 4; i++) p.line(cx + 3, top + 6 + i * 2, cx + 7 - (i > 2 ? 1 : 0), top + 5 + i * 2, bone)
        p.line(cx + 3, top + 15, cx + 9, top + 24, INK, 2); p.rect(cx - 8, top + 15, 5, 2, INK)
        p.poly([[cx - 5, top + 2], [cx + 3, top + 2], [cx + 4 + s, hem + 1], [cx - 5 + s, hem + 1]], stoned); p.line(cx - 5, top + 3, cx - 5 + s, hem, slate); p.line(cx + 3, top + 3, cx + 3 + s, hem, slate)
      } else { p.rect(cx - 8, top + 15, 16, 2, INK); p.rect(cx, top + 18, 1, 15, wine) }
      p.poly([[cx - 14, top], [cx - 5, top - 2], [cx + 5, top - 2], [cx + 14, top], [cx + 12, top + 4], [cx + 4, back ? top + 8 : top + 3], [cx - 4, back ? top + 8 : top + 3], [cx - 12, top + 4]], stoned)
    }
    const arm = (q: Pixels, x: number, d: number, sw: number, f: number) => { limb(q, [[x, top + 5], [x + d * 3, top + 11], [x + d * 3, top + 15 + sw]], 3.4, 3, (a, b) => (a < x + d * 2 - 1 ? lit(red, f * 1.15) : b > top + 13 + sw ? lit(red, f * 0.72) : lit(red, f))); return x + d * 3 - 2.5 }
    if (side) over(p, q => { const x = cx - 3 + s * 2, y = top + 18; axe(q, x - 1, y, -1); limb(q, [[cx - 3, top + 5], [cx - 5 + s, top + 11], [x, top + 16]], 3.4, 2.8, slab(red, cx - 8, 8)); glove(q, x - 3, y, 1.15) })
    else {
      const e = back ? -1 : 1
      over(p, q => { const x = arm(q, cx - e * 12, -e, s, back ? 0.85 : 1); glove(q, x, top + 18 + s, back ? 0.9 : 1.15) })
      over(p, q => { axe(q, cx + e * 16 - 1, top + 18 - s, e); const x = arm(q, cx + e * 12, e, -s, back ? 1 : 0.85); glove(q, x, top + 18 - s, back ? 1.15 : 0.95) })
    }
    // The head: what is left of a face, under the horns.
    const hx = cx + (side ? 3 : 0), hy = top - 13, gape = step % 2
    p.rect(hx - 2, hy + 10, 4, 4, lit(bone, 0.6))
    for (let i = 0; i < 5; i++) { const u = back ? -4 + i * 2 : side ? -6 + i * 0.7 : i < 3 ? -7 + i : 3 + i; p.line(hx + u, hy + 6, hx + u - (side ? 2 : back ? 0 : Math.sign(u)) - (i + step) % 2, hy + 14 + i % 3, i % 2 ? hex('#6a5a4c') : hex('#3c3230')) }
    if (side) { horn(hx - 1, hy - 1, [[-5, -1], [-10, -4], [-12, -8]], 0.85); horn(hx, hy + 3, [[-5, 1], [-9, 0], [-11, -2]]); horn(hx + 2, hy - 2, [[2, -4], [6, -6], [9, -6]]) }
    else for (const d of [-1, 1]) { horn(hx + d * 5 - (d > 0 ? 1 : 0), hy + 1, [[d * 5, 1], [d * 10, -1], [d * 13, -6]], d < 0 ? 1 : 0.85); horn(hx + d * 4 - (d > 0 ? 1 : 0), hy + 5, [[d * 5, 1], [d * 8, 0]], d < 0 ? 1 : 0.85); horn(hx + d * 2, hy - 2, [[d * 1, -4], [d * 3, -7]], d < 0 ? 1 : 0.85) }
    if (back) { orb(p, hx, hy + 4, 6.4, 7, iron); p.rect(hx - 1, hy - 2, 2, 12, blue); return }
    if (side) {
      p.poly([[hx - 3, hy], [hx + 5, hy], [hx + 7, hy + 5], [hx + 6, hy + 8], [hx + 1, hy + 9], [hx - 3, hy + 7]], bone); p.rect(hx + 1, hy + 9 + gape, 5, 3, lit(bone, 0.85)); p.rect(hx + 1, hy + 8, 5, 1 + gape, INK); p.set(hx + 5, hy + 8, WHITE); p.set(hx + 3, hy + 8, WHITE)
      p.ellipse(hx - 1, hy + 1, 6, 5, ball(iron, hx - 1, hy + 1, 6, 5)); p.rect(hx - 5, hy + 3, 4, 6, iron); p.rect(hx + 2, hy + 2, 5, 1, blue)
      p.rect(hx + 3, hy + 4, 3, 2, INK); p.set(hx + 5, hy + 4, hex('#ff6a3a')); p.rect(hx + 1, hy + 6, 1, 2, lit(bone, 0.65)); p.set(hx + 6, hy + 6, INK)
      return
    }
    p.poly([[hx - 5, hy], [hx + 5, hy], [hx + 5, hy + 6], [hx + 3, hy + 9], [hx - 3, hy + 9], [hx - 5, hy + 6]], slab(bone, hx - 5, 10)); p.rect(hx - 3, hy + 10 + gape, 6, 2, lit(bone, 0.85)); p.rect(hx - 3, hy + 8, 6, 2 + gape, INK); for (const u of [-2, 0, 2]) p.set(hx + u, hy + 8, WHITE)
    p.ellipse(hx, hy, 6.4, 4.4, ball(iron, hx, hy, 6.4, 4.4)); p.rect(hx - 6, hy + 1, 2, 7, iron); p.rect(hx + 4, hy + 1, 2, 7, iron); p.rect(hx - 6, hy + 2, 12, 1, blue); p.rect(hx - 1, hy - 4, 2, 7, blue)
    for (const u of [-4, 1]) { p.rect(hx + u, hy + 4, 3, 2, INK); p.set(hx + u + 1, hy + 4, hex('#ff6a3a')) }
    p.rect(hx - 1, hy + 6, 2, 1, INK); p.rect(hx - 4, hy + 7, 1, 1, lit(bone, 0.65)); p.rect(hx + 3, hy + 7, 1, 1, lit(bone, 0.65))
  } },

  /** Three of them, and all three are shouting: one with his hair on end behind a sword, one in a tin hat behind a shield, and one at the back who pumps his spear. */
  balduvianHorde: { w: 70, h: 64, body: 29, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', skin = hex('#d9925f'), daub = hex('#8fa6b8'), rope = hex('#e3b04a'), black = hex('#2b2836'), shine = hex('#5c6b8c'), hide = hex('#7a5236'), fur = hex('#c9b08a'), wood = hex('#a87440')
    type Kind = 'sword' | 'shield' | 'spear'
    const one = (kind: Kind, cx: number, foot: number, st: number, f: number) => over(p, q => {
      const flesh = lit(skin, f), paint = lit(daub, f), s = legs(st), e = back ? -1 : 1
      if (kind === 'spear') {
        // Up and down with the shouting.
        const x = side ? cx + 1 : cx - e * 7, up = st % 2 ? 0 : 3
        q.line(x, foot - 34 - 9 + up, x, foot - 14 + up, lit(wood, f), 1); q.poly([[x - 1.5, foot - 42 + up], [x + 0.5, foot - 47 + up], [x + 2.5, foot - 42 + up], [x + 0.5, foot - 39 + up]], STEEL)
      }
      const m = man(q, { cx, foot, view, step: st, skin: flesh, body: flesh, legs: lit(skin, f * 0.9), trim: lit(rope, f), bw: 10, torso: 9, leg: 10, eye: null, sleeve: flesh, bare: kind === 'spear' ? (back ? 'far' : 'both') : 'both' })
      const { hx, hy, top, hip, l, r } = m, d = sink(st)
      // Boots of hide with fur at the top.
      for (const n of [-1, 1]) { const lift = side ? (s * n < 0 ? 1 : 0) : s * n < 0 ? 2 : 0, x = side ? cx - (n < 0 ? 2 : 1) + n * s * 2 : n < 0 ? cx - 4 : cx; q.rect(x, foot - 3 - lift, side ? 4 : 4, 3, lit(hide, n < 0 && side ? f * 0.7 : f)); q.rect(x, foot - 4 - lift, side ? 3 : 4, 1, lit(fur, f)) }
      if (!side) q.rect(cx - 0.5, hip + 4, 1, foot - hip - 4, INK)
      // Grey bands about the chest, a kilt of hide with a hem of fur, and a rope at the neck.
      q.rect(l, top + 2, r - l, 1, paint); q.rect(l, top + 5, r - l, 1, paint); if (!side) { q.line(l + 1, top + 1, cx, top + 5, paint); q.line(r - 2, top + 1, cx, top + 5, paint) }
      q.rect(l - 1, hip - 2 + d, r - l + 2, 4, slab(lit(hide, f), l - 1, r - l + 2)); for (let u = l - 1; u < r + 1; u++) q.rect(u, hip + 2 + d, 1, 1 + ((u + st) & 1), lit(fur, f)); q.rect(l - 1, hip - 2 + d, r - l + 2, 1, lit(rope, f))
      for (let u = hx + 1; u < hx + 7; u++) q.set(u, top + (u & 1), lit(rope, u & 1 ? f : f * 0.75))
      const tufts = (pts: Spot[]) => pts.forEach(([u, v], i) => { const w = (i + st) % 2; q.line(hx + Math.max(0, Math.min(6, u)), hy + Math.max(0, Math.min(5, v)), hx + u, hy + v + w, i % 3 === 1 ? shine : black, 2) })
      if (kind === 'shield') {
        const hat = lit(STEEL, f * 0.9)
        q.ellipse(hx + 4, hy + 1.6, 5.4, 4.4, (x, y) => (y > hy + 1 ? null : x < hx + 3 ? lit(hat, 1.3) : x > hx + 6 ? lit(hat, 0.66) : hat)); q.rect(hx - 2, hy + 1, side ? 13 : 12, 1, lit(hat, 0.7)); q.rect(hx + 3, hy - 4, 2, 2, lit(rope, f))
        if (back) q.rect(hx, hy + 2, 8, 5, black); else if (side) { q.rect(hx, hy + 2, 3, 6, black); q.line(hx + 3, hy + 2, hx + 4, hy + 8, rope) } else { q.rect(hx - 1, hy + 2, 1, 6, black); q.rect(hx + 8, hy + 2, 1, 6, black) }
      } else if (side) { tufts([[-6, 7], [-8, 3], [-7, -1], [-4, -4], [0, -5], [4, -5], [7, -3]]); q.rect(hx, hy, 6, 2, black); q.rect(hx, hy + 1, 4, 5, black); q.line(hx + 1, hy, hx + 4, hy, shine) }
      else { tufts([[-4, 6], [-5, 2], [-4, -2], [-1, -4], [3, -5], [7, -4], [11, -2], [12, 2], [11, 6]]); q.rect(hx, hy, 8, 2, black); q.rect(hx - 1, hy + 1, 1, 5, black); q.rect(hx + 8, hy + 1, 1, 5, black); if (back) { q.rect(hx, hy, 8, 8, black); for (const u of [1, 4, 6]) q.rect(hx + u, hy + 1, 1, 6, shine) } else q.rect(hx + 1, hy, 3, 1, shine) }
      if (!back) {
        // Faces: a stripe under each eye, a painted jaw, and the mouth open or about to be.
        const wide = (st + (kind === 'sword' ? 0 : 1)) % 2
        q.rect(hx + (side ? 4 : 1), hy + 2, side ? 4 : 6, 6, flesh)
        if (side) { q.rect(hx + 5, hy + 2, 3, 1, black); q.rect(hx + 6, hy + 3, 1, 2, WHITE); q.set(hx + 7, hy + 3, INK); q.rect(hx + 5, hy + 4, 1, 3, paint); q.rect(hx + 8, hy + 4, 1, 2, flesh); q.rect(hx + 5, hy + 6 - wide, 3, 1 + wide, hex('#7c1f2a')); q.rect(hx + 3, hy + 7, 5, 1 + wide, kind === 'sword' ? paint : flesh) }
        else {
          q.rect(hx + 1, hy + 2, 2, 1, black); q.rect(hx + 5, hy + 2, 2, 1, black); q.rect(hx + 1, hy + 3, 2, 1, WHITE); q.rect(hx + 5, hy + 3, 2, 1, WHITE); q.set(hx + 2, hy + 3, INK); q.set(hx + 5, hy + 3, INK)
          q.rect(hx + 1, hy + 4, 1, 2, paint); q.rect(hx + 6, hy + 4, 1, 2, paint); if (kind === 'sword') { q.rect(hx + 1, hy + 6, 6, 3, paint) }
          q.rect(hx + 2, hy + 5, 4, 2 + wide, hex('#7c1f2a')); q.rect(hx + 2, hy + 5, 4, 1, WHITE)
        }
      }
      const arm = (x: number, y: number, to: Spot, k: number) => { q.line(x, y, to[0], to[1], lit(flesh, k), 3); q.rect((x + to[0]) / 2, (y + to[1]) / 2, 3, 1, paint); q.rect(to[0], to[1], 3, 3, lit(flesh, k * 1.1)) }
      if (kind === 'spear') { const up = st % 2 ? 0 : 3; if (side) arm(cx - 2, top + 1, [cx, foot - 27 + up], 0.95); else { arm(cx - e * 5 - (e > 0 ? 1 : 1), top + 1, [cx - e * 7 - 1, foot - 27 + up], 1); arm(cx + e * 5 - 1, top + 1, [cx + e * 6 - 1, top + 6 - s], 0.85) } }
      if (kind === 'sword') {
        if (side) { const h: Spot = [cx + 6, top + 4 + s]; q.line(h[0] + 2, h[1] + 1, h[0] + 13, h[1] - 4, STEEL, 2); q.line(h[0] + 3, h[1] + 2, h[0] + 13, h[1] - 3, lit(STEEL, 0.7)); q.line(h[0] + 3, h[1] - 2, h[0] + 4, h[1] + 3, rope); arm(cx - 1, top + 2, h, 1.08) }
        else { arm(cx - e * 6 - 1, top + 1, [cx - e * 8 - 1, top + 5 + s], 0.85); const h: Spot = [cx + e * 7 - 1, top + 4 - s]; q.line(h[0] + 1, h[1], h[0] + 1 + e * 2, h[1] - 14, STEEL, 2); q.line(h[0] + 2, h[1], h[0] + 2 + e * 2, h[1] - 13, lit(STEEL, 0.72)); q.rect(h[0] - 1, h[1] - 1, 6, 1, rope); arm(cx + e * 5 - 1, top + 1, h, 1) }
      }
      if (kind === 'shield') {
        const x = side ? cx + 4 : cx + (back ? 6 : -6), y = top + 6 + s * 0.5, w = side ? 4.4 : 6.4
        const disc = () => { q.ellipse(x, y, w, 6.6, lit(rope, f)); q.ellipse(x, y, w - 1.2, 5.4, lit(back ? hide : wood, f)); if (back) q.rect(x - 3, y - 1, 6, 2, fur); else { q.ellipse(x, y, 1.8, 2, STEEL); for (let i = 0; i < 6; i++) q.set(x + Math.cos(i * 1.047) * (w - 2.4) - 0.5, y + Math.sin(i * 1.047) * 4 - 0.5, STEEL) } }
        if (!side) arm(cx + (back ? -7 : 5), top + 1, [cx + (back ? -8 : 6), top + 6 - s], 0.85)
        disc()
      }
    })
    const a = step, b = (step + 2) % 4, c = (step + 1) % 4
    if (side) { one('spear', 30, 58, c, 0.86); one('shield', 15, 63, b, 0.95); one('sword', 46, 63, a, 1) }
    else if (back) { one('sword', 19, 58, a, 0.92); one('shield', 50, 58, b, 0.92); one('spear', 35, 63, c, 1) }
    else { one('spear', 35, 55, c, 0.88); one('shield', 21, 63, b, 1); one('sword', 48, 63, a, 1) }
  } },

  /** A silverback as big as a barn, slate and violet, with a brown belly and two good fangs. It has picked a tree, and the bird that lives in it is putting up with this. */
  gargantuanGorilla: { w: 68, h: 62, body: 31, paint(p, view, step) {
    const side = view === 'side', back = view === 'back', s = legs(step), t = step % 4, dip = sink(step), foot = 60, coat = hex('#4b5068'), silver = hex('#a5afbd'), dark = hex('#2d2b40'), skin = hex('#7d6c70'), tan = hex('#96785e'), bark = hex('#bf7040'), leaf = hex('#5f9e46')
    const shag = (f: RGB) => (x: number, y: number) => { const g = grain(Math.floor(x / 2), Math.floor(y / 3)); return g > 0.86 ? lit(f, 1.35) : g < 0.14 ? lit(f, 0.7) : f }
    const furry = (q: Pixels, x: number, y: number, rx: number, ry: number, f: RGB) => { const g = shag(f), hi = lit(f, 1.22), lo = lit(f, 0.7); q.ellipse(x, y, rx, ry, (u, v) => { const k = ((u - x) / rx) * 0.55 + ((v - y) / ry) * 0.8; return k < -0.42 ? hi : k > 0.42 ? lo : g(u, v) }) }
    const tree = (q: Pixels, a: Spot, b: Spot) => {
      const n = 40, wide = 5, up = Math.abs(b[1] - a[1]) > Math.abs(b[0] - a[0])
      for (let i = 0; i <= n; i++) { const k = i / n, x = a[0] + (b[0] - a[0]) * k, y = a[1] + (b[1] - a[1]) * k; for (let w = 0; w < wide; w++) q.rect(up ? x + w - 2 : x, up ? y : y + w - 2, up ? 1 : 2, up ? 2 : 1, w === 0 ? lit(bark, 1.3) : w > 3 || (w === 2 && i % 7 < 3) ? lit(bark, 0.6) : bark) }
      // Splinters where it was snapped, and leaves at the other end.
      for (const w of [-2, 0, 2]) q.line(up ? a[0] + w : a[0], up ? a[1] : a[1] + w, up ? a[0] + w : a[0] + 3 + w, up ? a[1] + 4 - Math.abs(w) : a[1] + w + 1, hex('#f0c890'))
      const sway = t % 2
      for (const [u, v, r] of [[-5, 1, 4.6], [5, 2, 4.4], [0, -2, 5.4], [1 + sway, 4, 4.6]]) q.ellipse(b[0] + u, b[1] + v, r, r * 0.85, (x, y) => (y < b[1] + v - r * 0.3 ? lit(leaf, 1.3) : grain(x, y) > 0.8 ? lit(leaf, 1.25) : y > b[1] + v + r * 0.3 ? lit(leaf, 0.66) : leaf))
      const bx = b[0] - 1, by = b[1] - 8 + sway; q.rect(bx - 1, by, 4, 3, hex('#e5503c')); q.rect(bx + 1, by - 2, 3, 3, hex('#e5503c')); q.set(bx + 4, by - 1, hex('#ffd84a')); q.set(bx + 2, by - 1, INK); q.set(bx - 2, by, hex('#a8342c'))
    }
    const fist = (q: Pixels, x: number, y: number) => { q.ellipse(x, y, 5, 3.6, ball(skin, x, y, 5, 3.6)); for (const u of [-3, 0, 3]) q.rect(x + u - 0.5, y, 1, 3, lit(skin, 0.55)) }
    if (side) {
      const y = 35 + dip
      // The far arm on its knuckles.
      limb(p, [[43, y - 2], [47 - s * 3, y + 10], [46 - s * 4, foot - 5]], 5.4, 4.4, dark); p.ellipse(47 - s * 4, foot - 3 - (s > 0 ? 1 : 0), 5, 3, lit(skin, 0.7))
      limb(p, [[20, y + 8], [22 - s * 3, foot - 5]], 6, 5, dark); p.rect(18 - s * 3, foot - 2, 11, 3, lit(skin, 0.6))
      furry(p, 21, y + 6, 13, 12, coat); furry(p, 33, y - 4, 16, 15, coat)
      // Silver all down its back.
      for (let i = 0; i < 26; i++) { const u = 10 + i, v = y - 5 - Math.sin(i / 25 * 2.2) * 13 + (i < 6 ? 6 - i : 0); p.rect(u, v, 1, 5 + (i % 3) * 2, i % 4 === 3 ? coat : silver) }
      p.ellipse(33, y + 8, 9, 4.6, tan)
      limb(p, [[17, y + 10], [17 + s * 3, foot - 5]], 6.4, 5.2, shag(coat)); p.rect(13 + s * 3, foot - 2 - (s < 0 ? 1 : 0), 12, 3, skin); for (const u of [8, 10]) p.set(13 + s * 3 + u, foot - (s < 0 ? 1 : 0), dark)
      over(p, q => {
        const hx = 49, hy = y - 13
        q.poly([[hx - 9, hy + 3], [hx - 7, hy - 7], [hx - 2, hy - 11], [hx + 4, hy - 8], [hx + 6, hy + 2], [hx, hy + 9], [hx - 7, hy + 9]], (x, v) => (v < hy - 7 + Math.floor(grain(Math.floor(x), 1) * 5) ? silver : shag(coat)(x, v)))
        q.ellipse(hx - 4, hy + 1, 1.8, 2.4, skin)
        q.poly([[hx, hy - 4], [hx + 6, hy - 4], [hx + 7, hy], [hx + 11, hy + 3], [hx + 11, hy + 7], [hx + 7, hy + 10], [hx, hy + 8]], ball(skin, hx + 5, hy + 3, 7, 8)); q.rect(hx, hy - 5, 8, 2, lit(silver, 1.2)); q.rect(hx + 1, hy - 3, 7, 1, dark); q.rect(hx + 4, hy - 2, 3, 2, hex('#ffb640')); q.set(hx + 6, hy - 1, INK); q.set(hx + 10, hy + 3, INK)
        q.rect(hx + 4, hy + 6, 7, 1 + t % 2, hex('#5a1c28')); q.rect(hx + 9, hy + 6, 1, 3, WHITE); q.rect(hx + 5, hy + 6, 1, 2, WHITE)
      })
      // The tree over its shoulder.
      over(p, q => tree(q, [50, y + 8 - s], [13, y - 23]))
      over(p, q => { limb(q, [[32, y - 4], [33 + s, y + 7], [43, y + 5 - s]], 6.4, 4.6, (x, v) => (v < y - 7 ? silver : shag(lit(coat, 1.12))(x, v))); q.ellipse(44, y + 4 - s, 4.4, 4.4, ball(skin, 44, y + 4 - s, 4.4, 4.4)); for (const v of [-2, 0, 2]) q.rect(44, y + 4 - s + v, 4, 1, lit(skin, 0.55)) })
      return
    }
    const cx = back ? 37 : 31, e = back ? -1 : 1, y = 36 + dip
    const free = () => over(p, q => { const lift = s > 0 ? 3 : 0; limb(q, [[cx - e * 13, y - 9], [cx - e * 20, y + 4], [cx - e * 19, foot - 6 - lift]], 6.6, 5, (x, v) => (v < y - 11 ? silver : shag(coat)(x, v))); fist(q, cx - e * 19, foot - 3 - lift) })
    const held = () => { over(p, q => tree(q, [cx + e * 23, foot - 5 - s], [cx + e * 24, 13 - s])); over(p, q => { limb(q, [[cx + e * 13, y - 9], [cx + e * 19, y + 3], [cx + e * 21, y - 1 - s]], 6.4, 4.8, (x, v) => (v < y - 11 ? silver : shag(lit(coat, back ? 1 : 0.86))(x, v))); const hy = y - 3 - s; q.ellipse(cx + e * 23, hy, 4.6, 4, ball(skin, cx + e * 23, hy, 4.6, 4)); for (const u of [-2, 0, 2]) q.rect(cx + e * 23 - 3, hy + u, 6, 1, lit(skin, 0.55)) }) }
    for (const d of [-1, 1]) { const lift = d === (s > 0 ? -1 : s < 0 ? 1 : 0) ? 2 : 0; limb(p, [[cx + d * 7, y + 10], [cx + d * 9, foot - 6 - lift]], 6.6, 5.4, shag(d < 0 ? coat : lit(coat, 0.8))); p.rect(cx + d * 9 - 6, foot - 2 - lift, 12, 3, lit(skin, d < 0 ? 1 : 0.8)); if (!back) for (const u of [-4, -1, 2]) p.rect(cx + d * 9 + u, foot - lift, 1, 1, dark) }
    if (back) { held() }
    furry(p, cx, y + 5, 14, 13, coat); furry(p, cx, y - 6, 17, 13, coat)
    if (back) {
      // The saddle of silver that gives it its name.
      for (let u = -12; u <= 12; u++) { const h = 20 - Math.abs(u) * 0.8 + (u & 1) * 3; p.rect(cx + u, y - 14 + (u / 5) ** 2, 1, h, u % 4 === 2 ? lit(silver, 0.78) : silver) }
      p.rect(cx, y - 10, 1, 16, lit(silver, 0.6)); furry(p, cx, y - 19, 8, 8, coat); p.ellipse(cx, y - 25, 4, 3, silver); free()
      return
    }
    p.ellipse(cx - 6, y - 3, 6.6, 5, ball(skin, cx - 6, y - 3, 6.6, 5)); p.ellipse(cx + 6, y - 3, 6.6, 5, lit(skin, 0.82)); p.ellipse(cx, y + 9, 9, 8, ball(tan, cx, y + 9, 9, 8)); p.set(cx, y + 11, dark)
    held(); free()
    over(p, q => {
      const hx = cx, hy = y - 17
      q.poly([[hx - 9, hy + 5], [hx - 8, hy - 4], [hx - 4, hy - 10], [hx + 4, hy - 10], [hx + 8, hy - 4], [hx + 9, hy + 5], [hx + 5, hy + 11], [hx - 5, hy + 11]], (x, v) => (v < hy - 7 + Math.floor(grain(Math.floor(x), 1) * 5) ? silver : shag(coat)(x, v)))
      for (const d of [-1, 1]) q.ellipse(hx + d * 9, hy, 1.8, 2.4, skin)
      q.ellipse(hx, hy + 1, 6.6, 5.4, skin); q.ellipse(hx, hy + 7, 7.4, 5, ball(skin, hx, hy + 7, 7.4, 5)); q.rect(hx - 7, hy - 4, 14, 2, lit(silver, 1.2)); q.rect(hx - 6, hy - 2, 12, 1, dark)
      for (const u of [-5, 2]) { q.rect(hx + u, hy - 1, 3, 2, hex('#ffb640')); q.set(hx + u + 1, hy, INK) }
      q.rect(hx - 2, hy + 3, 1, 1, INK); q.rect(hx + 1, hy + 3, 1, 1, INK); q.rect(hx - 1, hy + 2, 2, 1, lit(skin, 0.7))
      q.rect(hx - 5, hy + 7, 10, 2 + t % 2, hex('#5a1c28')); q.rect(hx - 4, hy + 7, 1, 3, WHITE); q.rect(hx + 3, hy + 7, 1, 3, WHITE)
    })
  } },
} satisfies Record<string, Beast>
