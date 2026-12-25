import { hex, lit, mix, Pixels, type RGB } from '../pixels.ts'

// The little ones, and those who pass by, each a few pictures, all of them on one sheet (sheet.ts). They look to the right.

/** A picture as it is written down, a letter to a pixel. A dot is nothing. */
const map = (rows: string[], of: Record<string, string | RGB>): Pixels => {
  const p = new Pixels(Math.max(...rows.map(r => r.length)), rows.length)
  rows.forEach((row, y) => [...row].forEach((c, x) => { const k = of[c]; if (k) p.set(x, y, typeof k === 'string' ? hex(k) : k) }))
  return p
}
const INK = '#1c1424'
export const WINGS = [['#f6a93c', '#c8572f'], ['#8fd0f5', '#4a7fd0'], ['#fbf3dc', '#e0b64a']] as const

export function littleOnes(): Record<string, Pixels> {
  const all: Record<string, Pixels> = {}
  WINGS.forEach(([a, b], i) => {
    const of = { a, b, k: INK, w: '#fff8e6' }
    all[`butterfly${i}/0`] = map(['aa...aa', 'awa.awa', 'aaakaaa', '.bbkbb.', '.bb.bb.'], of)
    all[`butterfly${i}/1`] = map(['.a...a.', '.aa.aa.', '..akab.', '..bkb..', '...b...'], of)
    all[`butterfly${i}/2`] = map(['...a...', '...aa..', '..kaa..', '..kbb..', '...b...'], of)
  })
  const green = { g: '#6fb04a', d: '#437a35', l: '#a6d86a', c: '#e8efb0', k: INK, w: '#ffffff' }
  all['frog/0'] = map(['.....gg..', '..gglwkg.', '.glllggg.', 'dgllgggcc', 'dggddgcc.', '.ddd.d.d.'], green)
  all['frog/1'] = map(['.....gg...', '..gglwkg..', '.glllgggc.', 'dgllggccdd', 'dgg.......', 'd.dd......', 'dd........'], green)
  const crow = { b: '#2b2540', d: '#1a1528', l: '#4b4470', y: '#e0a03c', w: '#efe8ff' }
  all['crow/0'] = map(['.......bb..', '......bwbyy', '..bbbbbbb..', '.bllllbbb..', 'dblllbbb...', 'd..bbbb....', '....y.y....'], crow)
  all['crow/1'] = map(['...........', '..bbbb.....', '.blllbbb...', 'dblllbbbb..', 'd..bbbbbwb.', '....y.y.bby', '.........y.'], crow)
  all['crow/2'] = map(['....l......', '...ll......', '...lll..bb.', '..bllbbbwby', 'ddbbbbbbb..', '...bbb.....', '...........'], crow)
  all['crow/3'] = map(['...........', '...........', '........bb.', '..bbbbbbwby', 'ddblllbbb..', '...llb.....', '...ll......', '....l......'], crow)
  const shell = { s: '#c98a5a', d: '#8e5636', l: '#ecc08a', b: '#d9cba0', e: '#a89668', k: INK }
  all['snail/0'] = map(['........k.k', '..sss...b.b', '.slllds.bb.', '.slddls.bb.', '.sldlls.bb.', '.dsssdbbbb.', 'ebbbbbbbbe.'], shell)
  all['snail/1'] = map(['.......k.k.', '..sss..b.b.', '.slllds.bb.', '.slddls.bb.', '.sldlls.bb.', '.dsssdbbbb.', '.ebbbbbbbe.'], shell)
  all['snail/2'] = map(['...........', '..sss......', '.slllds....', '.slddls....', '.sldlls....', '.dsssdb....', '..eeeee....'], shell)
  const leafs = [['#d98a3a', '#a85a2a'], ['#8fbf4f', '#5a8a3a'], ['#e0bf4a', '#b0862e']]
  leafs.forEach(([a, b], i) => { all[`leaf${i}/0`] = map(['.aa.', 'aaab', '.bb.', '..b.'], { a, b }); all[`leaf${i}/1`] = map(['aab.', '.aab'], { a, b }) })
  all['bee/0'] = map(['.ww..', 'ykyk.', 'ykykk'], { y: '#f7c83a', k: INK, w: '#e4f2ff' })
  all['bee/1'] = map(['.....', 'ykykw', 'ykykk'], { y: '#f7c83a', k: INK, w: '#e4f2ff' })
  all['cricket/0'] = map(['.....k.', '..gggk.', 'gggglgg', 'd.dd.d.'], { g: '#8fbf4f', l: '#c8e88a', d: '#5a8a3a', k: INK })
  all['cricket/1'] = map(['......k', '.dgggk.', 'd.gglgg', '...d.d.'], { g: '#8fbf4f', l: '#c8e88a', d: '#5a8a3a', k: INK })
  // Very small, with the lid of where they lived over their head, on the run.
  const gob = { l: '#b07a45', d: '#7a4f2c', g: '#8fbf4f', k: INK, w: '#fff8e6', r: '#b8483c', s: '#5f8a3a', b: '#5c4030' }
  all['tenant/0'] = map(['.llllllll.', 'dddddddddd', '.g.gggg.g.', '.ggkggkgg.', '..gggggg..', '..gwwwg...', '..rrrrr...', '..rrrrrs..', '..sb.bs...', '.bb...bb..'], gob)
  all['tenant/1'] = map(['.llllllll.', 'dddddddddd', '.g.gggg.g.', '.ggkggkgg.', '..gggggg..', '..gwwwg...', '..rrrrr...', '.srrrrr...', '...sbs....', '...bbb....'], gob)
  all['dot'] = map(['w'], { w: '#ffffff' })
  all['bead'] = map(['.w.', 'www', '.w.'], { w: '#ffffff' })
  all['eye'] = map(['.www.', 'wwkww', 'wkkkw', 'wwkww', '.www.'], { w: '#ffffff', k: '#5a5a6a' })
  all['glow'] = map(['.w.', 'www', '.w.'], { w: '#ffffff' })
  all['flame/0'] = map(['.o.', '.y.', 'yyy', 'owo', '.o.'], { o: '#ff9a3c', y: '#ffd76a', w: '#fffbe0' })
  all['flame/1'] = map(['..o', '.y.', 'yyo', 'owy', '.o.'], { o: '#ff9a3c', y: '#ffd76a', w: '#fffbe0' })
  all['disc'] = (() => { const p = new Pixels(16, 16); p.ellipse(8, 8, 8, 8, [255, 255, 255]); return p })()
  all['feather'] = map(['....w', '...ww', '..wwd', '.wwd.', '.wd..', 'wwd..', 'wd...', 'k....', 'k....'], { w: '#ffffff', d: '#c8c8d4', k: '#8a7a6a' })
  return all
}

/** The colors of the five feathers, as they are on cards, but lighter. */
export const PLUMES: readonly RGB[] = [hex('#fff3c4'), hex('#58b8ff'), hex('#a06ad8'), hex('#ff6248'), hex('#5fd86a')]

/** The bird's own body. The tail is drawn a bead at a time by whoever shows it (render/shows/passers.ts). */
export function birdPictures(): Record<string, Pixels> {
  const body = hex('#e8622f'), warm = hex('#f7a83a'), throat = hex('#2fae8f'), dark = hex('#8a2f2a'), crown = hex('#ffe27a'), all: Record<string, Pixels> = {}
  // From the side: wing up, out, down, out.
  for (let f = 0; f < 4; f++) {
    const p = new Pixels(26, 24), up = [1, 0.25, -0.75, 0.1][f]
    p.poly([[9, 13 - up * 9], [15, 10 - up * 3], [18, 13], [11, 14]], lit(body, 0.78))
    p.ellipse(13.5, 13.5, 6.6, 3.2, (_, y) => (y > 14 ? warm : body))
    p.ellipse(20, 10.6, 2.9, 2.7, (_, y) => (y > 10.8 ? throat : crown))
    p.poly([[22, 10], [26, 11], [22, 12.4]], hex('#f2ead2')); p.set(20, 10, hex(INK))
    p.line(18, 8, 16, 6, crown); p.line(19, 8, 18, 5, crown)
    p.poly([[6, 13 - up * 11], [9, 12 - up * 10], [17, 12], [12, 15]], (x, y) => (Math.abs(y - (13 - up * 11)) < 3 ? warm : (x + y) % 5 === 0 ? dark : lit(body, 1.12)))
    all[`bird/side${f}`] = p.outline(0.4)
    // From behind, as it goes away over one's head.
    const q = new Pixels(36, 22), v = up * 7
    for (const s of [-1, 1]) q.poly([[18 + s * 2, 11], [18 + s * 9, 9 - v * 0.7], [18 + s * 17, 11 - v], [18 + s * 13, 13 - v * 0.75], [18 + s * 7, 15 - v * 0.2], [18 + s * 2, 15]], (x, y) => (Math.abs(x + 0.5 - 18) > 13 ? warm : (x + y * 2) % 6 === 0 ? dark : lit(body, 1.05)))
    q.ellipse(18, 13, 3.2, 4.6, body); q.ellipse(18, 8.6, 2.5, 2.4, crown); q.set(17, 6, crown); q.set(19, 5, crown); q.ellipse(18, 16, 2.2, 1.8, warm)
    all[`bird/back${f}`] = q.outline(0.4)
  }
  for (let f = 0; f < 3; f++) {
    // Sitting: looking on, looking at you, and singing.
    const p = new Pixels(20, 20), at = f === 2 ? -1 : 0
    p.line(9, 16, 9, 19, hex('#6b4a3a')); p.line(12, 16, 12, 19, hex('#6b4a3a'))
    p.poly([[4, 16], [6, 9], [13, 7], [15, 12], [11, 17]], x => (x > 11 ? warm : body))
    p.poly([[4, 16], [6, 10], [11, 9], [10, 14]], (x, y) => ((x + y) % 4 === 0 ? dark : lit(body, 0.88)))
    p.ellipse(14, 6.6 + at, 3, 2.9, (_, y) => (y > 6.6 + at ? throat : crown))
    if (f === 1) { p.set(13, 6, hex(INK)); p.set(15, 6, hex(INK)); p.set(14, 7, hex('#f2ead2')); p.set(14, 8, hex('#f2ead2')) } else { p.set(14, 6 + at, hex(INK)); p.line(17, 6 + at, 19, f === 2 ? 4 : 7, hex('#f2ead2')); p.line(17, 7 + at, 19, 7, hex('#f2ead2')) }
    p.line(13, 3 + at, 11, 1, crown); p.line(14, 3 + at, 13, 0, crown); p.line(15, 3 + at, 16, 1, crown)
    all[`bird/sit${f}`] = p.outline(0.4)
  }
  return all
}

/** Where the flames are on the stag's picture, from its left upper corner, and what they stand on. */
export const CANDLES: readonly (readonly [number, number])[] = [[29, 9], [32, 5], [36, 2], [39, 7], [44, 7], [47, 2], [51, 5], [54, 9]]
export const STAG = { w: 60, h: 52 }
function stag(step: number, look: boolean): Pixels {
  const p = new Pixels(STAG.w, STAG.h), coat = hex('#8a6248'), light = hex('#b58a62'), horn = hex('#e2cda4'), wax = hex('#fff6dc'), hoof = hex('#2e2230')
  const go = [0, 1, 0, -1][step] ?? 0
  // Far legs and near legs, each of two pieces, so that they bend at the knee as they go.
  const leg = (x: number, swing: number, c: RGB, hind: boolean) => { const knee = x + swing * 2.4 + (hind ? -1 : 1), foot = x + swing * 5; p.line(x, 34, knee, 41, c, 3); p.line(knee, 41, foot, 48, c, 2); p.rect(foot, 48, 3, 2, hoof) }
  leg(14, -go, lit(coat, 0.7), true); leg(33, go, lit(coat, 0.7), false)
  p.ellipse(23, 30, 14.5, 7, (_, y) => (y > 33 ? light : y < 26 ? lit(coat, 1.12) : coat)); p.ellipse(12, 29, 5.5, 6, coat)
  p.poly([[6, 27], [3, 25], [6, 31]], light)
  for (const [x, y] of [[14, 27], [18, 25], [22, 27], [26, 25], [16, 30], [21, 31]]) p.set(x, y, lit(light, 1.2))
  p.poly([[30, 30], [35, 18], [42, 16], [42, 23], [37, 34]], coat); p.poly([[36, 34], [40, 22], [42, 22], [40, 33]], light)
  if (look) { p.ellipse(41, 18, 4.2, 5, coat); p.ellipse(41, 22, 2.4, 2.6, light); p.rect(40, 23, 2, 1, hoof); p.set(38, 17, hoof); p.set(43, 17, hoof); p.poly([[36, 15], [32, 13], [37, 18]], coat); p.poly([[45, 15], [50, 13], [45, 18]], coat) }
  else { p.ellipse(42, 18, 4.4, 4, coat); p.poly([[44, 16], [51, 20], [50, 23], [43, 22]], lit(coat, 1.05)); p.rect(50, 20, 2, 2, hoof); p.set(44, 17, hoof); p.poly([[38, 15], [33, 14], [38, 18]], lit(coat, 0.9)) }
  leg(11, go, coat, true); leg(31, -go, coat, false)
  // Both antlers, a branch for every candle.
  for (const [a, tips] of [[[39, 14], [[29, 13], [32, 9], [36, 6], [39, 11]]], [[43, 14], [[44, 11], [47, 6], [51, 9], [54, 13]]]] as [[number, number], [number, number][]][]) {
    const mid: [number, number] = [a[0] + (a[0] < 41 ? -4 : 5), 11]
    p.line(a[0], a[1], mid[0], mid[1], horn, 2)
    for (const [x, y] of tips) p.line(mid[0], mid[1], x, y, horn)
  }
  for (const [x, y] of CANDLES) p.rect(x, y + 1, 1, 4, (_, v) => (v === y + 1 ? wax : lit(wax, 0.9)))
  return p.outline(0.35)
}

function whale(f: number): Pixels {
  const back = hex('#46618a'), light = hex('#7f9fc4'), p = new Pixels(76, 24)
  // A long back, a head that takes up a third of it, a small eye that has seen a good deal.
  p.poly([[2, 24], [10, 15], [24, 8], [44, 5], [62, 7], [71, 13], [74, 24]], (x, y) => (y > 20 ? lit(back, 0.85) : y < 10 && (x * 7 + y * 3) % 11 < 3 ? lit(back, 1.18) : back))
  p.poly([[20, 9], [27, 2], [30, 8]], lit(back, 0.88))
  for (let i = 0; i < 5; i++) p.line(50 + i * 4, 21, 53 + i * 4, 24, light)
  p.rect(58, 16, 3, f ? 1 : 2, hex(INK)); if (!f) p.set(58, 16, hex('#ffffff')); p.line(55, 13, 60, 13, lit(back, 0.7))
  for (const [x, y] of [[36, 8], [40, 11], [33, 13], [47, 9]]) p.rect(x, y, 2, 1, light)
  return p
}
function fluke(f: number): Pixels {
  const back = hex('#46618a'), p = new Pixels(44, 28), bend = [0, 2, 4][f]
  p.poly([[19, 28], [20, 13], [24, 13], [26, 28]], back)
  p.poly([[22, 15], [12, 5 + bend], [1, 4 + bend * 2], [5, 11 + bend], [16, 16]], (_, y) => (y < 7 + bend ? lit(back, 1.2) : back)); p.poly([[22, 15], [32, 5 + bend], [43, 4 + bend * 2], [39, 11 + bend], [28, 16]], (_, y) => (y < 7 + bend ? lit(back, 1.2) : back))
  p.poly([[17, 13], [22, 8 + bend / 2], [27, 13], [22, 18]], back)
  return p
}

function balloon(f: number): Pixels {
  const p = new Pixels(46, 66), stripes = PLUMES.map(c => mix(c, hex('#fff6dc'), 0.15)), rope = hex('#8a6a4a'), wicker = hex('#b5834a')
  // The envelope is of ten strips, narrower the nearer they are to its edge.
  const strip = (x: number, y: number): RGB => { const u = (x + 0.5 - 23) / Math.max(1, Math.sqrt(Math.max(0, 1 - ((y - 20) / 24) ** 2)) * 21), a = Math.asin(Math.max(-1, Math.min(1, u))), i = Math.floor(((a + Math.PI / 2) / Math.PI) * 9.99); return lit(stripes[i % 5], 0.86 + 0.28 * Math.cos(a + 0.5)) }
  p.ellipse(23, 20, 21, 20, strip); p.poly([[5, 29], [41, 29], [28, 45], [18, 45]], strip)
  p.rect(17, 44, 12, 2, hex('#8a4a3a'))
  for (const x of [17, 22, 28]) p.line(x, 46, x < 22 ? 18 : x > 22 ? 27 : 22, 53, rope)
  // Somebody, in a hat.
  const skin = hex('#eebb92'), coat = hex('#b8483c'), arm = (s: number, up: boolean) => (up ? p.line(23 + s * 3, 53, 23 + s * (f % 2 ? 7 : 5), 47, coat, 2) : p.line(23 + s * 3, 53, 23 + s * 4, 56, coat, 2))
  p.rect(20, 52, 6, 5, coat); p.ellipse(23, 50, 2.4, 2.6, skin); p.rect(20, 47, 6, 1, hex('#4a3560')); p.rect(21, 45, 4, 2, hex('#4a3560'))
  arm(1, f > 0); arm(-1, f > 2)
  if (f > 0) p.rect(f % 2 ? 30 : 28, 45, 2, 2, skin); if (f > 2) p.rect(f % 2 ? 16 : 18, 45, 2, 2, skin)
  p.rect(16, 56, 14, 8, (x, y) => ((x + y) % 2 ? wicker : lit(wicker, 0.82))); p.rect(15, 55, 16, 2, lit(wicker, 0.7)); p.rect(13, 57, 3, 4, hex('#d8c59a')); p.rect(30, 57, 3, 4, hex('#d8c59a'))
  return p.outline(0.35)
}

const DRAGON = { r: '#d8503c', d: '#96302e', l: '#f28a5a', y: '#ffd76a', o: '#d99a2c', k: INK, w: '#fff8e6', b: '#f2c48a', h: '#f2e2b8' }
const plane = (rows: string[]) => map(rows, { w: '#fdf6e4', l: '#e2d4b4', d: '#b8a684', i: '#8a7aa0' })

export function passerPictures(): Record<string, Pixels> {
  const all: Record<string, Pixels> = { ...birdPictures() }
  for (let i = 0; i < 4; i++) all[`stag/${i}`] = stag(i, false)
  all['stag/look'] = stag(0, true)
  for (let i = 0; i < 2; i++) all[`whale/${i}`] = whale(i)
  for (let i = 0; i < 3; i++) all[`fluke/${i}`] = fluke(i)
  for (let i = 0; i < 5; i++) all[`balloon/${i}`] = balloon(i)
  // Asleep around everything it owns.
  all['dragon/0'] = map(['.................', '.....rrrrr.......', '...rrllllrr......', '..rrlldddlrrh....', '.rrldddddlrrrrr..', '.rrrddddrrrkkrrr.', '.drrrrrrrrrrrrrr.', '..ddyyyyybbbbdd..', '....oyyyo........'], DRAGON).outline(0.4)
  all['dragon/1'] = map(['......rrrr.......', '....rrllllrr.....', '...rrlldddlrh....', '..rrldddddlrr....', '.rrldddddlrrrrr..', '.rrrddddrrrkkrrr.', '.drrrrrrrrrrrrrr.', '..ddyyyyybbbbdd..', '....oyyyo........'], DRAGON).outline(0.4)
  all['dragon/up'] = map(['..........h.h....', '..........rrrr...', '..........rwkrrr.', '..rr......rrrrrr.', '.rrldd....rbbb...', '.rrldddr.rrb.....', 'd.rrdddrrrrb.....', 'dd.rrrrrrrbb.....', '.dddrrrrrrb......', '...yyyyyrr.......', '...oyyyo.........'], DRAGON).outline(0.4)
  all['dragon/fly0'] = map(['.....d...........', '....ddd...h.h....', '....dddd..rrrr...', '.....ddddrrwkrrr.', 'd....ddrrrrrrrrr.', 'dd..rrrrrrrbbb...', '.ddrrrrrrrb......', '...r..yyyr.......', '......yyy........'], DRAGON).outline(0.4)
  all['dragon/fly1'] = map(['..........h.h....', '..........rrrr...', '.........rrwkrrr.', 'd.......rrrrrrrr.', 'dd..rrddrrrbbb...', '.ddrrddddrb......', '...r.dddyr.......', '.....ddyyy.......', '......dyyy.......'], DRAGON).outline(0.4)
  const load = [{ s: '#c98a5a', l: '#ecc08a' }, { s: '#7a9ac8', l: '#b8d0ee' }, { s: '#b86a9a', l: '#e8a8cc' }]
  load.forEach((c, i) => {
    const of = { ...c, d: '#6b4636', b: '#d9cba0', e: '#a89668', k: INK, r: '#b8483c', y: '#ffd76a', p: '#8a6a4a', t: '#e8dcb8', n: '#5f9a6a' }
    const pack = [['....pp......', '...rrrr.....', '...rttr.....'], ['............', '..nnnnnn....', '..tntntn....'], ['....t.......', '...ttt......', '..pppppp....']][i]
    const at = ['...ssss..k.k', '..slllds.b.b', '..slddls.bb.', '..sldlls.bb.', '..dsssdbbbb.', '.ebbbbbbbbe.'], on = ['...ssss.k.k.', '..slllds.b.b', '..slddls.bb.', '..sldlls.bb.', '..dsssdbbbb.', 'eebbbbbbbbe.'], inside = ['...ssss.....', '..slllds....', '..slddls....', '..sldlls....', '..dsssdb....', '...eeeee....']
    all[`carrier${i}/0`] = map([...pack, ...at], of).outline(0.4); all[`carrier${i}/1`] = map([...pack, ...on], of).outline(0.4); all[`carrier${i}/2`] = map([...pack, ...inside], of).outline(0.4)
  })
  all['plane/0'] = plane(['w...........', 'wwww........', '.wwwwwww....', '.lwwwwwwwwww', '..lllllll...', '...ddd......']).outline(0.45)
  all['plane/1'] = plane(['............', 'ww..........', '.wwwwwwwwwww', '..lllllll...', '...dddd.....', '....dd......']).outline(0.45)
  all['plane/2'] = plane(['....ww......', '...wwww.....', '.wwwwwwwwwww', '.llllllll...', '............', '............']).outline(0.45)
  all['plane/lie'] = plane(['............', 'www.........', '.wwwiwwiww..', '.lwwiiwwwwww', '..lllllll...']).outline(0.45)
  const wisp = { w: '#c8fff2', c: '#7fe8dc', b: '#3fa8b8', k: '#143848' }
  all['wisp/0'] = map(['...c....', '..cc....', '..ccc...', '.cwwwc..', 'bcwwwwc.', 'bwkwkwcb', 'bcwwwwcb', '.bcwwcb.', '..bbbb..'], wisp)
  all['wisp/1'] = map(['....c...', '....cc..', '...ccc..', '..cwwwc.', '.cwwwwcb', 'bcwkwkwb', 'bcwwwwcb', '.bcwwcb.', '..bbbb..'], wisp)
  all['wisp/2'] = map(['...c....', '...cc...', '..cccc..', '.cwwwwc.', '.cwwwwcb', 'bwwwwwwb', 'bcwkkwcb', '.bcwwcb.', '..bbbb..'], wisp)
  return all
}
