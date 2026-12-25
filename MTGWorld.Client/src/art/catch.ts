import { hash2 } from '../world/rng.ts'
import { type Fill, hex, lit, Pixels, type RGB } from './pixels.ts'

// What comes up out of the water: a fish by its name and its length, or whatever else was down there.

const letters = (s: string) => [...s].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 100003, 7), INK = hex('#20182a'), WHITE = hex('#ffffff')
const COATS: [string, string][] = [['#6fa3c7', '#d9ecf2'], ['#e08a4a', '#f7dfb0'], ['#7fb06a', '#e6eec0'], ['#b48ad0', '#efdcf2'], ['#d86a6a', '#f6d2c4'], ['#8d94a3', '#e4e8ee'], ['#d9b23f', '#fbf0b8']]
const W = 76, H = 48

export function catchArt(name: string, kind: 'fish' | 'junk' | 'coins' | 'card', inches: number): Pixels {
  const p = new Pixels(W, H)
  if (kind === 'coins') purse(p)
  else if (kind === 'junk') (JUNK[name] ?? JUNK['A Left Boot'])(p)
  else if (/Eel|Rope|Serpent/.test(name)) eel(p, name)
  else if (/Crab/.test(name)) crab(p)
  else fish(p, name, inches)
  return p.outline()
}

const round = (c: RGB, belly: RGB, cy: number, ry: number): Fill => (x, y) => { const v = (y - cy) / ry; return v > 0.35 ? belly : v < -0.45 ? lit(c, 0.78) : (x + y * 2) % 7 === 0 ? lit(c, 1.18) : c }

function fish(p: Pixels, name: string, inches: number) {
  const n = letters(name), [coat, under] = COATS[Math.floor(hash2(n, 3, 8) * COATS.length)].map(hex), flat = /Flat/.test(name), sword = /Sword/.test(name)
  const long = Math.min(30, 9 + inches * 0.42), tall = flat ? long * 0.72 : sword ? long * 0.27 : long * (0.42 + hash2(n, 4, 8) * 0.14), cx = 37, cy = 25
  const one = (cx: number, cy: number, long: number, tall: number, coat: RGB) => {
    const tail = cx + long * 0.8
    p.poly([[tail, cy], [tail + long * 0.5, cy - tall * 0.95], [tail + long * 0.36, cy], [tail + long * 0.5, cy + tall * 0.95]], lit(coat, 0.86))
    p.poly([[cx - long * 0.25, cy - tall * 0.8], [cx + long * 0.12, cy - tall * 1.5], [cx + long * 0.5, cy - tall * 0.6]], lit(coat, 0.72))
    p.ellipse(cx, cy, long, tall, round(coat, under, cy, tall))
    p.poly([[cx - long * 0.1, cy + tall * 0.2], [cx + long * 0.28, cy + tall * 0.95], [cx + long * 0.3, cy + tall * 0.1]], lit(coat, 0.7))
    p.line(cx - long * 0.45, cy - tall * 0.5, cx - long * 0.4, cy + tall * 0.5, lit(coat, 0.7))
    const ex = Math.round(cx - long * 0.68), ey = Math.round(cy - tall * 0.25)
    p.rect(ex - 1, ey - 1, 3, 3, WHITE); p.set(ex, ey, INK); if (/Asleep|Sleepy/.test(name)) p.rect(ex - 1, ey - 1, 3, 2, lit(coat, 0.8))
    // A mouth, that turns down as a fish's does.
    p.line(cx - long * 0.96, cy + tall * 0.22, cx - long * 0.78, cy + tall * 0.34, INK)
    return { ex, ey }
  }
  if (/Two/.test(name)) { one(33, 16, 15, 7, coat); one(41, 33, 15, 7, hex(COATS[(n + 2) % 7][0])); return }
  const { ex, ey } = one(cx, cy, long, tall, coat)
  if (/Glasses/.test(name)) { for (const x of [ex - 3, ex + 4]) { p.rect(x - 1, ey - 2, 6, 1, INK); p.rect(x - 1, ey + 3, 6, 1, INK); p.rect(x - 1, ey - 2, 1, 6, INK); p.rect(x + 4, ey - 2, 1, 6, INK) } p.line(ex + 9, ey, ex + 13, ey - 2, INK) }
  if (sword) p.poly([[cx - long * 0.9, cy - 2], [2, cy + 1], [cx - long * 0.9, cy + 2]], hex('#cfd6e2'))
  if (/Good Family/.test(name)) { p.rect(ex - 1, ey - Math.round(tall * 0.75) - 7, 8, 7, hex('#6a5f80')); p.rect(ex - 4, ey - Math.round(tall * 0.75) - 1, 14, 2, hex('#6a5f80')); p.rect(ex - 1, ey - Math.round(tall * 0.75) - 3, 8, 1, hex('#c8483f')) }
  if (/Old/.test(name)) p.poly([[cx - long * 0.95, cy + tall * 0.4], [cx - long * 0.6, cy + tall * 0.5], [cx - long * 0.8, cy + tall * 0.4 + 11]], hex('#eef0ea'))
  if (/Grandmother/.test(name)) { p.ellipse(ex + 3, cy - tall * 0.95, 6, 4, hex('#d9d5de')); p.ellipse(ex + 5, cy - tall * 1.25, 3, 3, hex('#c4bfcc')) }
  if (/Sing/.test(name)) for (const [x, y] of [[7, 9], [15, 5]] as const) { const note = hex('#ffd98a'); p.rect(x, y, 2, 8, note); p.ellipse(x, y + 8, 2.5, 2, note); p.rect(x + 1, y, 4, 2, note) }
}

function eel(p: Pixels, name: string) {
  const rope = /Rope/.test(name), serpent = /Serpent/.test(name), c = hex(rope ? '#cdb98a' : serpent ? '#3f8fa0' : '#5b7a5a'), under = hex(rope ? '#a58d5c' : serpent ? '#e8dca0' : '#c9d59a')
  for (let i = 0; i <= 120; i++) { const t = i / 120, x = 8 + t * 58, y = 24 + Math.sin(t * 11) * 10, r = rope ? 2.5 : 1.5 + (serpent ? 5 : 3) * Math.sin(Math.min(1, t * 1.25 + 0.12) * Math.PI) ** 0.5; p.ellipse(x, y, r, r, (u, v) => (rope ? ((u + v) % 4 < 2 ? c : under) : v > y + 1 ? under : c)) }
  if (!rope) { p.ellipse(9, 24, 4.5, 3.6, c); p.rect(7, 22, 2, 2, WHITE); p.set(7, 23, INK) }
  // A crest, of which it is very proud.
  if (serpent) for (let i = 0; i < 9; i++) { const t = 0.05 + i * 0.1, x = 8 + t * 58, y = 24 + Math.sin(t * 11) * 10 - 5; p.poly([[x - 3, y], [x + 1, y - 6], [x + 3, y]], hex('#d8573f')) }
}
function crab(p: Pixels) {
  const c = hex('#e0563f')
  for (const s of [-1, 1]) {
    for (let i = 0; i < 3; i++) p.line(37 + s * 12, 28 + i * 2, 37 + s * (21 - i * 2), 34 + i * 3, lit(c, 0.8), 2)
    p.line(37 + s * 12, 22, 37 + s * 20, 13, c, 3); p.ellipse(37 + s * 22, 10, 6, 5, c); p.poly([[37 + s * 22, 11], [37 + s * 20, 3], [37 + s * 26, 4]], () => null); p.line(37 + s * 22, 9, 37 + s * 23, 5, INK, 2)
    p.line(37 + s * 4, 18, 37 + s * 5, 12, c, 2); p.ellipse(37 + s * 5.5, 11, 2.5, 2.5, WHITE); p.rect(37 + s * 5, 10, 2, 2, INK)
  }
  p.ellipse(37, 26, 15, 9, round(c, lit(c, 1.3), 26, 9)); p.line(33, 29, 41, 29, INK)
}
function purse(p: Pixels) {
  const c = hex('#8a5a3a'), gold = hex('#e5b83f')
  p.ellipse(35, 29, 15, 13, round(c, lit(c, 0.8), 29, 13)); p.poly([[27, 18], [43, 18], [47, 8], [23, 8]], lit(c, 0.9)); p.rect(26, 16, 19, 3, hex('#c8483f'))
  for (const [x, y] of [[54, 36], [60, 40], [51, 42], [57, 31]]) { p.ellipse(x, y, 4, 3.2, gold); p.ellipse(x - 0.5, y - 0.5, 2, 1.4, lit(gold, 1.4)) }
}

const boot = (p: Pixels, c: RGB) => { p.poly([[28, 6], [42, 6], [43, 28], [56, 32], [57, 40], [27, 40]], (x, y) => (x < 32 ? lit(c, 1.2) : y > 34 ? lit(c, 0.8) : c)); p.rect(26, 40, 32, 3, lit(c, 0.5)); p.rect(27, 6, 16, 4, lit(c, 1.35)); for (let i = 0; i < 4; i++) p.line(42, 14 + i * 5, 46, 15 + i * 5, hex('#efe6c8')); p.line(52, 38, 60, 47, hex('#6f9a5a'), 2) }
const sheet = (p: Pixels, lines: number, red = false) => { p.poly([[20, 5], [54, 9], [51, 43], [17, 39]], hex('#f1e8cf')); for (let i = 0; i < lines; i++) p.line(24, 13 + i * 6, 47 - (i % 3) * 5, 15 + i * 6, hex('#6d6478')); if (red) { p.line(42, 30, 49, 39, hex('#d8473f'), 2); p.line(49, 31, 42, 39, hex('#d8473f'), 2) } }
const board = (p: Pixels) => { p.rect(35, 22, 5, 25, hex('#6b4a32')); p.rect(12, 7, 51, 19, hex('#a9794e')); p.rect(12, 7, 51, 2, hex('#c89a6a')); for (let i = 0; i < 9; i++) p.rect(17 + i * 5, 13 + (i % 2), 3, 6, hex('#efe6c8')) }
/** The same things as in the server's list of them (Small/Words.cs), by name. */
const JUNK: Record<string, (p: Pixels) => void> = {
  'A Left Boot': p => boot(p, hex('#7a5236')),
  'Another Left Boot': p => boot(p, hex('#46617a')),
  'A Merfolk\u2019s Homework': p => sheet(p, 4, true),
  'A Message in a Bottle': p => { p.ellipse(34, 28, 17, 9, (_, y) => (y < 23 ? hex('#cdeee0') : hex('#7fbfa6'))); p.rect(49, 24, 11, 8, hex('#7fbfa6')); p.rect(59, 25, 5, 6, hex('#b98a5a')); p.poly([[25, 26], [43, 24], [44, 31], [26, 33]], hex('#f1e8cf')) },
  'A Rope': p => eel(p, 'Rope'),
  'An Anchor': p => { const c = hex('#7d8797'); p.ellipse(37, 7, 5, 5, c); p.ellipse(37, 7, 2, 2, INK); p.rect(35, 11, 5, 30, c); p.rect(26, 15, 23, 4, lit(c, 0.8)); for (const s of [-1, 1]) { p.line(37, 41, 37 + s * 15, 32, c, 4); p.poly([[37 + s * 20, 34], [37 + s * 12, 33], [37 + s * 17, 25]], lit(c, 1.2)) } },
  'A Door': p => { p.rect(24, 2, 27, 44, hex('#8a5a3a')); for (const [x, y] of [[27, 6], [39, 6], [27, 26], [39, 26]]) p.rect(x, y, 9, 15, hex('#6b4230')); p.ellipse(47, 25, 2, 2, hex('#e5b83f')) },
  Weeds: p => { for (let i = 0; i < 9; i++) for (let t = 0; t < 34; t++) p.rect(20 + i * 4 + Math.sin(t * 0.25 + i) * 4, 44 - t * (0.6 + (i % 3) * 0.2), 2, 1, hex(i % 2 ? '#5f8f4c' : '#3f6f4a')) },
  'The Moon': p => { const c = hex('#efe9d6'); p.ellipse(37, 25, 20, 19, c); p.ellipse(37, 25, 14, 13, lit(c, 0.92)); for (const [x, y] of [[30, 18], [44, 30], [33, 33]]) p.ellipse(x, y, 3, 2.5, lit(c, 0.8)); p.line(37, 6, 41, 13, lit(c, 0.6)) },
  'A Fishing Rod': p => { p.line(8, 44, 58, 6, hex('#b98a5a'), 2); p.line(58, 6, 60, 30, hex('#cfd6e2')); p.ellipse(19, 36, 4, 4, hex('#8d94a3')); p.ellipse(61, 33, 4, 4, hex('#efc9a4')); p.rect(57, 28, 9, 2, hex('#5f8f4c')); p.rect(58, 37, 7, 7, hex('#c8483f')) },
  'A Sign': board,
  'An Umbrella': p => { const c = hex('#c8483f'); p.ellipse(37, 23, 25, 18, (x, y) => (y > 23 ? null : Math.floor((x - 12) / 10) % 2 ? c : lit(c, 1.35))); p.rect(36, 23, 3, 18, hex('#6b4a32')); p.line(38, 42, 44, 42, hex('#6b4a32'), 2); p.line(45, 38, 45, 42, hex('#6b4a32'), 2) },
  'The Lake\u2019s Plug': p => { const c = hex('#3f3a48'); p.poly([[20, 20], [54, 20], [49, 40], [25, 40]], x => (x < 30 ? lit(c, 1.3) : c)); p.ellipse(37, 20, 18, 5, lit(c, 1.5)); for (let i = 0; i < 6; i++) p.ellipse(37 + i * 5, 16 - i * 2.4, 2, 2, hex('#cfd6e2')) },
  'A Second Hook': p => { const c = hex('#cfd6e2'); for (const [x, s] of [[21, 1], [55, -1]] as const) { p.rect(x, 6, 3, 24, c); for (let i = 0; i <= 20; i++) { const a = (i / 20) * Math.PI; p.rect(x + s * 7 - Math.cos(a) * s * 7, 30 + Math.sin(a) * 8, 3, 3, c) } p.rect(x + s * 14, 24, 3, 6, c); p.ellipse(x + 1.5, 5, 3, 3, c) } },
}
