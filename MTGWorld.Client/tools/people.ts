// Sheets of pictures of people, to look at the art without the game. From MTGWorld.Client:
//   node --experimental-strip-types --no-warnings tools/people.ts out.png heroes white      every view, standing and in step, for each of a color's four
//   ... out.png poses white 2          all the poses of one of them (0 noble man, 1 noble woman, 2 base man, 3 base woman) in every view
//   ... out.png face white 2           one of them, or all four, from every side
//   ... out.png extra white 2          the same one with the weapon in the other hand, holding out a hand, and without the arm that strikes
//   ... out.png line [front]           all twenty in a row to a color, with their outlines alone beside them
//   ... out.png arms                   the blow of every calling at eight angles
//   ... out.png folk [region]          one of every trade and more, from the front, the quarter, the side and the back
//   ... out.png town [seed]           sixty of those who are met in the first towns of a world, as tall as they are there
//   ... out.png cast                  those who are the same in every game: who draft, who collect, and who keep the stores
//   ... out.png who 11105009,...       townsfolk by their numbers (world/crowd.ts), from every side
//   ... out.png looks smith,widow,...  anybody by their look, and creatures as well
// --k=5 says how many times as large (4 if it isn't said); --old=<folder of an older MTGWorld.Client> puts its pictures beside the new ones.
import { writeFileSync } from 'node:fs'
import { pathToFileURL } from 'node:url'
import { deflateSync } from 'node:zlib'
import { beastOf, frameOf, paintBeast } from '../src/art/bestiary.ts'
import { HEROES } from '../src/art/heroes/index.ts'
import { paintArm, paintCharacter, type View } from '../src/art/characters.ts'
import { POSES } from '../src/art/legs.ts'
import { Pixels } from '../src/art/pixels.ts'
import { drafter, drafters } from '../src/draft/cast.ts'
import { KEPT_BY } from '../src/world/crowd.ts'
import { makeOverworld } from '../src/world/overworld.ts'
import { soulsOf } from '../src/world/talk/who.ts'
import { COLLECTORS } from '../src/world/trade/collectors.ts'

const [out, what = 'heroes', ...rest] = process.argv.slice(2).filter(a => !a.startsWith('--')), flag = (n: string) => process.argv.find(a => a.startsWith(`--${n}=`))?.split('=')[1]
const K = Number(flag('k') ?? 4), COLORS = ['white', 'blue', 'black', 'red', 'green'], VIEWS: View[] = ['front', 'quarter', 'side', 'away', 'back']
const older = flag('old') ? ((await import(pathToFileURL(`${flag('old')}/src/art/characters.ts`).href)) as { paintCharacter: typeof paintCharacter }).paintCharacter : null

/** A picture and how many pixels of the sheet one of its own takes. */
interface Cell { p: Pixels; k: number }
const cell = (p: Pixels, k = K): Cell => ({ p, k })
const shape = (p: Pixels): Pixels => { const m = new Pixels(p.w, p.h); for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (p.solid(x, y)) m.set(x, y, [24, 18, 30]); return m }
const look = (name: string, view: View): Cell => (beastOf(name) ? cell(paintBeast(name, view === 'quarter' ? 'front' : view === 'away' ? 'back' : view, 0), K * 2 * frameOf(name).k) : cell(paintCharacter(name as never, 0, view, 0)))

const rows: Cell[][] = [], color = Math.max(0, COLORS.indexOf(rest[0]))
if (what === 'heroes') for (const f of rest[1] ? [Number(rest[1])] : [0, 1, 2, 3]) { rows.push(VIEWS.flatMap(v => [0, 1].map(s => cell(paintCharacter('hero', color, v, s, false, false, f))))); if (older) rows.push(VIEWS.flatMap(v => [0, 1].map(s => cell(older('hero', color, v, s, false, false, f & 1), K * 2)))) }
else if (what === 'poses') for (const v of VIEWS) for (let a = 0; a < POSES; a += 23) rows.push(Array.from({ length: Math.min(23, POSES - a) }, (_, i) => cell(paintCharacter('hero', color, v, a + i, false, false, Number(rest[1] ?? 0)))))
else if (what === 'face') for (const f of rest[1] ? [Number(rest[1])] : [0, 1, 2, 3]) rows.push(VIEWS.map(v => cell(paintCharacter('hero', color, v, 0, false, false, f))))
else if (what === 'extra') for (const v of VIEWS) rows.push([cell(paintCharacter('hero', color, v, 1, true, false, Number(rest[1] ?? 0))), cell(paintCharacter('hero', color, v, 0, false, true, Number(rest[1] ?? 0))), cell(paintCharacter('hero', color, v, 0, true, true, Number(rest[1] ?? 0))), cell(paintCharacter('hero', color, v, 1, false, false, Number(rest[1] ?? 0), true))])
else if (what === 'line') for (let c = 0; c < 5; c++) rows.push([0, 1, 2, 3].flatMap(f => { const p = paintCharacter('hero', c, (rest[0] as View) ?? 'front', 0, false, false, f); return [cell(p), cell(shape(p))] }))
else if (what === 'arms') HEROES.forEach((_, c) => rows.push([0, 2].flatMap(f => Array.from({ length: 8 }, (_, i) => cell(paintArm(c, i * 3, 24, f))))))
else if (what === 'folk') { const region = Number(rest[0] ?? 0); for (let t = 0; t < 14; t += 7) for (const v of ['front', 'quarter', 'side', 'back'] as View[]) { rows.push(Array.from({ length: 14 }, (_, i) => cell(paintCharacter('villager', region, v, 0, false, false, (t + (i >> 1)) * 1000 + (i % 2 ? 100417 : 200093))))); if (older && v !== 'quarter') rows.push(Array.from({ length: 14 }, (_, i) => cell(older('villager', region, v, 0, false, false, (t + (i >> 1)) * 1000 + (i % 2 ? 417 : 93)), K * 2))) } }
else if (what === 'town') {
  const all = soulsOf(makeOverworld(Number(rest[0] ?? 7))).filter(s => s.look === 'villager').slice(0, 60)
  for (let i = 0; i < all.length; i += 15) rows.push(all.slice(i, i + 15).map((s, n) => cell(paintCharacter('villager', s.town.region, n % 5 === 4 ? 'quarter' : 'front', 0, false, false, s.variant), K * s.size)))
} else if (what === 'cast') {
  const all = [...drafters.map(n => { const d = drafter(n); return cell(paintCharacter('villager', d.region, 'front', 0, false, false, d.variant)) }), ...COLLECTORS.map(c => cell(paintCharacter('villager', 0, 'front', 0, false, false, c.variant), K * (c.size ?? 1))), ...Object.keys(KEPT_BY).map(l => look(l, 'front'))]
  for (let i = 0; i < all.length; i += 13) rows.push(all.slice(i, i + 13))
} else if (what === 'who') for (const v of VIEWS) rows.push(rest[0].split(',').map(n => cell(paintCharacter('villager', Number(rest[1] ?? 0), v, 0, false, false, Number(n)))))
else if (what === 'looks') for (const v of ['front', 'side', 'back'] as View[]) rows.push(rest[0].split(',').map(n => look(n, v)))
else throw new Error(`There is no sheet called ${what}.`)

const GAP = 6, w = Math.max(...rows.map(r => r.reduce((n, c) => n + Math.round(c.p.w * c.k) + GAP, GAP))), highs = rows.map(r => Math.max(...r.map(c => Math.round(c.p.h * c.k)))), h = highs.reduce((a, b) => a + b + GAP, GAP), rgb = Buffer.alloc((w * 3 + 1) * h)
for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) rgb.set([112, 138, 92], y * (w * 3 + 1) + 1 + x * 3)
let top = GAP
rows.forEach((r, j) => {
  let left = GAP
  for (const { p, k } of r) {
    const cw = Math.round(p.w * k), ch = Math.round(p.h * k), y0 = top + highs[j] - ch
    for (let y = 0; y < ch; y++) for (let x = 0; x < cw; x++) { const i = (Math.min(p.h - 1, Math.floor(y / k)) * p.w + Math.min(p.w - 1, Math.floor(x / k))) * 4; if (p.data[i + 3]) rgb.set(p.data.subarray(i, i + 3), (y0 + y) * (w * 3 + 1) + 1 + (left + x) * 3) }
    left += cw + GAP
  }
  top += highs[j] + GAP
})
const table = Array.from({ length: 256 }, (_, n) => { for (let i = 0; i < 8; i++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n >>> 0 })
const chunk = (type: string, data: Buffer) => { const body = Buffer.concat([Buffer.from(type), data]), size = Buffer.alloc(4), sum = Buffer.alloc(4); size.writeUInt32BE(data.length); let c = 0xffffffff; for (const b of body) c = table[(c ^ b) & 255] ^ (c >>> 8); sum.writeUInt32BE((c ^ 0xffffffff) >>> 0); return Buffer.concat([size, body, sum]) }
const head = Buffer.alloc(13); head.writeUInt32BE(w, 0); head.writeUInt32BE(h, 4); head.set([8, 2, 0, 0, 0], 8)
writeFileSync(out, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', deflateSync(rgb)), chunk('IEND', Buffer.alloc(0))]))
console.log(`${out}: ${w} by ${h}`)
