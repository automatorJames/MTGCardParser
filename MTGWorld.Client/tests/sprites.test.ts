import assert from 'node:assert/strict'
import { test } from 'node:test'
import { ARM, paintArm, paintCharacter, SPRITE_H, SPRITE_W, type View, watched } from '../src/art/characters.ts'
import { FIGURES, heroOf, HEROES, MAN, sexOfFigure, WOMAN } from '../src/art/heroes/index.ts'
import { hex, mix, type Pixels, type RGB } from '../src/art/pixels.ts'
import { POSES } from '../src/art/legs.ts'
import { flesh, PART, type Pen, ramp } from '../src/art/people/pen.ts'
import { FOOT } from '../src/art/people/stance.ts'

const VIEWS: View[] = ['front', 'quarter', 'side', 'away', 'back'], COLORS = [0, 1, 2, 3, 4]
const same = (p: Pixels) => Buffer.from(p.data).toString('base64')
/** The outline alone. */
const shape = (p: Pixels) => Array.from({ length: p.w * p.h }, (_, i) => p.data[i * 4 + 3] > 0)

test('the hero has eight different pictures for the eight ways to face, in every look and step', () => {
  const turn: [View, boolean][] = [['side', false], ['quarter', false], ['front', false], ['quarter', true], ['side', true], ['away', true], ['back', false], ['away', false]]
  for (const who of FIGURES) for (const color of COLORS) for (let step = 0; step < 4; step++) {
    const seen = new Set(turn.map(([view, left]) => { const p = paintCharacter('hero', color, view, step, left, false, who); return same(left ? p.mirror() : p) }))
    assert.equal(seen.size, 8, `${who}, color ${color}, step ${step}`)
  }
})

test('the four looks of a color are told apart from every side', () => {
  for (const color of COLORS) for (const view of VIEWS) assert.equal(new Set(FIGURES.map(who => same(paintCharacter('hero', color, view, 0, false, false, who)))).size, 4, `color ${color}, ${view}`)
})

test('every calling is known by its outline alone', () => {
  for (const view of ['front', 'side'] as View[]) {
    const all = COLORS.flatMap(c => [0, 2].map(f => ({ name: HEROES[c][f >> 1].name, shape: shape(paintCharacter('hero', c, view, 0, false, false, f)) })))
    all.forEach((a, i) => all.slice(i + 1).forEach(b => {
      let both = 0, either = 0
      a.shape.forEach((on, k) => { if (on && b.shape[k]) both++; if (on || b.shape[k]) either++ })
      assert.ok(1 - both / either > 0.12, `${a.name} and ${b.name} differ by ${(1 - both / either).toFixed(2)} from the ${view}`)
    }))
  }
})

/** Where something held covers a face, or comes within two pixels of an eye. */
function crossed(p: Pen): string | null {
  const now = (x: number, y: number) => p.seen![y * p.w + x] & 15, ever = (x: number, y: number) => p.seen![y * p.w + x] >> 4
  for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) {
    if (now(x, y) !== PART.held) continue
    if (ever(x, y) & (PART.face | PART.eye)) return `on the face at ${x}, ${y}`
    for (let v = -2; v <= 2; v++) for (let u = -2; u <= 2; u++) if (y + v >= 0 && y + v < p.h && x + u >= 0 && x + u < p.w && now(x + u, y + v) === PART.eye) return `beside an eye at ${x}, ${y}`
  }
  return null
}

test('nothing that is held crosses a face or touches an eye, in any look, view and pose', () => {
  const bad: string[] = []
  for (const color of COLORS) for (const who of FIGURES) for (const view of VIEWS) for (let step = 0; step < POSES; step++) for (const far of [false, true]) for (const reach of [false, true]) {
    if (reach && step > 3) continue
    const at = crossed(watched('hero', color, view, step, far, reach, who))
    if (at) bad.push(`${HEROES[color][who >> 1].name} ${who}, ${view}, step ${step}${far ? ', far' : ''}${reach ? ', reaching' : ''}: ${at}`)
  }
  for (let trade = 0; trade < 14; trade++) for (const view of VIEWS) for (let step = 0; step < 4; step++) { const at = crossed(watched('villager', trade % 9, view, step, false, false, trade * 1000 + 100411)); if (at) bad.push(`trade ${trade}, ${view}, step ${step}: ${at}`) }
  for (const look of ['watch/21100411', 'host/32204093', 'guildmaster', 'smith', 'cousin', 'skeleton', 'merfolk', 'goblin', 'wizard', 'elf']) for (const view of VIEWS) for (let step = 0; step < 4; step++) { const at = crossed(watched(look as never, 0, view, step)); if (at) bad.push(`${look}, ${view}, step ${step}: ${at}`) }
  assert.deepEqual(bad, [])
})

test('no mark is right below an eye, where it would look like tears', () => {
  const bad: string[] = []
  for (const color of COLORS) for (const who of FIGURES) {
    // What may be there is skin in any light, a blush, and hair that falls over it; and one pixel farther down the corner of a mouth. A mask is no tear: right below the eye it is wider than the eye. Nor is the rim of a pair of glasses, which is one pixel high and doesn't run down, nor the shadow of a hollow eye or a dark mask.
    const c = heroOf(color, who), skin = flesh(c.skin), plain: RGB[] = [...skin, mix(skin[2], hex('#ee6a60'), 0.3), ...ramp(c.hair)], mouth: RGB[] = [mix(skin[0], hex('#7a1f2a'), 0.45), ...(c.lips ? ramp(c.lips) : [])]
    for (const view of ['front', 'quarter', 'side'] as View[]) for (let step = 0; step < 4; step++) {
      const p = watched('hero', color, view, step, false, false, who), eye = (x: number, y: number) => (p.seen![y * p.w + x] & 15) === PART.eye, seen = new Set<string>()
      const is = (x: number, y: number, of: RGB[]) => of.some(c => c.every((n, i) => Math.abs(n - p.data[(y * p.w + x) * 4 + i]) <= 2)), dark = (x: number, y: number) => Math.max(...[0, 1, 2].map(i => p.data[(y * p.w + x) * 4 + i])) < 120, mark = (x: number, y: number) => p.solid(x, y) && !eye(x, y) && !is(x, y, plain) && !dark(x, y)
      const wide = (x: number, y: number) => { let a = x, b = x; while (mark(a - 1, y)) a--; while (mark(b + 1, y)) b++; return b - a + 1 }
      for (let y = 0; y < p.h - 3; y++) for (let x = 0; x < p.w; x++) if (eye(x, y) && !eye(x, y + 1)) if (mark(x, y + 1) && mark(x, y + 2) && !is(x, y + 2, mouth) && wide(x, y + 1) < 5) seen.add(`${x}, ${y + 1}`)
      if (seen.size) bad.push(`${HEROES[color][who >> 1].name} ${who}, ${view}, step ${step}: ${[...seen].join('; ')}`)
    }
  }
  assert.deepEqual(bad, [])
})

test('everybody stands on the ground, and no picture is cut off at its edge', () => {
  const cut: string[] = []
  for (const color of COLORS) for (const who of FIGURES) for (const view of VIEWS) for (let step = 0; step < POSES; step++) for (const far of [false, true]) {
    const p = paintCharacter('hero', color, view, step, far, false, who), name = `${HEROES[color][who >> 1].name} ${who}, ${view}, step ${step}, ${far}`
    if (step < 4) assert.ok(Array.from({ length: SPRITE_W }, (_, x) => p.solid(x, FOOT - 1)).some(Boolean), `${name} floats`)
    let rim = 0
    for (let y = 0; y < SPRITE_H; y++) rim += Number(p.solid(0, y)) + Number(p.solid(SPRITE_W - 1, y))
    for (let x = 0; x < SPRITE_W; x++) rim += Number(p.solid(x, 0)) + Number(p.solid(x, SPRITE_H - 1))
    if (rim > 7) cut.push(`${name}: ${rim}`)
  }
  assert.deepEqual(cut, [])
})

test('each look strikes with an arm and a weapon of its own, which stays inside its picture at every angle', () => {
  const seen = new Set<string>()
  for (const color of COLORS) for (const who of FIGURES) for (let at = 0; at < 24; at++) {
    const p = paintArm(color, at, 24, who)
    if (at === 3) seen.add(same(p))
    for (let i = 0; i < ARM; i++) assert.ok(!p.solid(i, 0) && !p.solid(i, ARM - 1) && !p.solid(0, i) && !p.solid(ARM - 1, i), `${color}, ${who}, ${at}`)
  }
  assert.ok(seen.size >= 15, String(seen.size))
})

test('a man and a woman of each calling, as old games know them', () => {
  assert.deepEqual(FIGURES.map(sexOfFigure), [MAN, WOMAN, MAN, WOMAN])
  for (const color of COLORS) for (const calling of HEROES[color]) { assert.notEqual(calling.man.sex, 'f'); assert.equal(calling.woman.sex, 'f') }
})

test('whoever comes with a trade that there is none of is painted all the same', () => {
  for (const variant of [99999, 199999, 299999, 0]) assert.ok(paintCharacter('villager', 0, 'front', 0, false, false, variant).w > 0)
})
