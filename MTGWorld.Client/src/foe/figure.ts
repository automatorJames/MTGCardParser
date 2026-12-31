import { beastOf, type BeastView, paintBeast } from '../art/bestiary.ts'
import { FINE, paintCharacter } from '../art/characters.ts'
import { hex, Pixels } from '../art/pixels.ts'
import type { Pose, Prop } from './act.ts'

// The picture of whoever sits across, put together from what there is of them already: the walk's four steps from three sides. To
// breathe, sink at the knees or hang its head it loses a row of pixels there, and all above comes down by one; nothing is stretched.
// What it feels is told by small things beside its head, painted here.

export interface Face { look: string; region: number; variant: number }

const INK: Record<string, string> = {
  k: '#20182a', w: '#ffffff', g: '#b9c0cc', d: '#7d8696', b: '#8fd0ff', B: '#4a9be0', y: '#ffd84a', o: '#ff8a2c', r: '#e2465c', p: '#ff9db0', m: '#9a7fe0', n: '#8a5f38', l: '#7cc95a', L: '#4a8f3c', c: '#9ff0e6', t: '#f4ead2',
}
/** Each prop in its moments, one after the other; a dot is clear. */
const DRAWN: Record<Prop, string[][]> = {
  sweat: [['..b..', '..b..', '.bbb.', 'bwbbB', '.bBB.']],
  cloud: [
    ['...ggg.....', '.ggwwggg...', 'gwwwwgggdg.', 'gggggdddddd', '.ddddddddd.', '...........', '.B...B...B.', '...B...B...'],
    ['...ggg.....', '.ggwwggg...', 'gwwwwgggdg.', 'gggggdddddd', '.ddddddddd.', '...B...B...', '...........', '.B...B...B.']],
  bang: [['.yy.', '.yy.', '.yy.', '.yy.', '.oo.', '....', '.yy.', '.oo.']],
  stars: [
    ['y.......y..', '.....w.....', '..y........', '.........w.'],
    ['...y.......', 'w.......y..', '...........', '.....y.....'],
    ['.......y...', '..w........', '.........y.', 'y..........']],
  dots: [['..........', '..........'], ['tt........', 'tt........'], ['tt..tt....', 'tt..tt....'], ['tt..tt..tt', 'tt..tt..tt']],
  sleep: [['....', '....', 'ttt.', '..t.', '.t..', 'ttt.'], ['...bbbb', '.....b.', '....b..', 'ttt.bbb', '..t....', '.t.....', 'ttt....']],
  laugh: [['y...y', '.y.y.', '.....', 'yy.yy'], ['.y.y.', 'y...y', '.....', '.y.y.']],
  heart: [['.rr.rr.', 'rpprrrr', 'rprrrrr', '.rrrrr.', '..rrr..', '...r...']],
  puff: [['.gg.', 'gwwg', '.gg.'], ['..gg..', '.gwwg.', 'gwwwwg', '.gggg.'], ['.g..g.', 'g....g', '......', '.g..g.']],
  steam: [['w.', '.w', 'w.'], ['.ww.', 'w..w', '..w.', '.w..'], ['w..w', '....', '.w..']],
  smoke: [['.dd', 'dgd', '.d.'], ['.dgg.', 'dggwg', '.dggd', '..d..'], ['..gg.g', '.g..g.', 'g.....', '.g....']],
  wisp: [['..c..', '..cc.', '.cwc.', '.cwwc', '..cc.'], ['.c...', '.cc..', '.cwc.', 'cwwc.', '.cc..']],
  leaf: [['.ll.', 'lllL', '.LL.'], ['..l.', '.lL.', '.lL.', '..L.']],
  note: [['..tt', '..t.', '..t.', 'ttt.', 'tt..'], ['.tt.', '.t..', '.t..', 'tt..', 'tt..']],
  glint: [['..w..', '..w..', 'wwyww', '..w..', '..w..'], ['.....', '..y..', '.ywy.', '..y..', '.....']],
  fly: [['w.w', '.k.'], ['...', 'wkw']],
  coin: [['.yyy.', 'yytyy', 'ytyyo', 'yyyoo', '.ooo.'], ['.yo', '.to', '.yo', '.yo', '.yo'], ['.y', '.y', '.y', '.y', '.y']],
  crown: [['y...y...y', 'yy.yyy.yy', 'yyyyryyyy', 'yyyyyyyyy', 'ooooooooo']],
  flag: [['www....', 'wgwwww.', 'wwwwgww', 'nwwwwww', 'n...wgw', 'n......', 'n......', 'n......'], ['....www', '.wwwwgw', 'wwgwwww', 'nwwwwww', 'nww....', 'n......', 'n......', 'n......']],
}
/** Moments of a prop in a second; once: it goes through them and stays at the last. */
const TIME: Partial<Record<Prop, number>> = { cloud: 4, stars: 9, laugh: 7, puff: 4, steam: 4, smoke: 2.5, wisp: 5, leaf: 3, note: 3, glint: 5, fly: 12, coin: 9, flag: 5, sleep: 0.8, dots: 2.5 }
const ONCE = new Set<Prop>(['puff', 'steam', 'smoke'])
/** Room about the picture for it to jump, to be thrown back and to have something by its head. */
const SIDE = 12, OVER = 15

const pictures = new Map<string, HTMLCanvasElement>()
function kept(key: string, make: () => HTMLCanvasElement) { let c = pictures.get(key); if (!c) { if (pictures.size > 220) pictures.clear(); pictures.set(key, (c = make())) } return c }
const paint = ({ look, region, variant }: Face, view: Pose['view'], step: number): Pixels =>
  beastOf(look) ? paintBeast(look, view as BeastView, step) : paintCharacter(look, region, view, step, false, false, variant)
const prop = (name: Prop, frame: number) => kept(`prop/${name}/${frame}`, () => {
  const rows = DRAWN[name][frame], p = new Pixels(Math.max(...rows.map(r => r.length)) + 2, rows.length + 2)
  rows.forEach((row, y) => [...row].forEach((c, x) => { if (c !== '.') p.set(x + 1, y + 1, hex(INK[c])) }))
  return p.outline(0.2).canvas()
})

export class Figure {
  /** How large it is, in pixels of a creature, with the room about it; and how tall and wide without. A person's own pixels are finer, so many to one of those. */
  readonly w: number
  readonly h: number
  readonly tall: number
  readonly wide: number
  readonly fine: number
  /** What it is painted on. */
  readonly canvas = document.createElement('canvas')
  private readonly face: Face
  private readonly box: { x: number; y: number; w: number; h: number }
  private readonly head: { x: number; y: number }
  private last = ''
  constructor(face: Face) {
    this.face = face
    const fine = this.fine = beastOf(face.look) ? 1 : FINE
    let l = Infinity, r = 0, top = Infinity, bottom = 0
    for (const view of ['front', 'side'] as const) for (const step of [0, 1, 2, 3]) {
      const p = paint(face, view, step)
      for (let y = 0; y < p.h; y++) for (let x = 0; x < p.w; x++) if (p.solid(x, y)) { l = Math.min(l, x); r = Math.max(r, x + 1); top = Math.min(top, y); bottom = Math.max(bottom, y + 1) }
    }
    this.box = { x: l, y: top, w: r - l, h: bottom - top }
    this.wide = Math.ceil((r - l) / fine); this.tall = Math.ceil((bottom - top) / fine)
    this.w = this.wide + SIDE * 2; this.h = this.tall + OVER
    this.canvas.width = this.w * fine; this.canvas.height = this.h * fine
    // The head is what is highest of the middle third, from the front.
    const p = paint(face, 'front', 0), at: number[] = []
    let high = top
    for (let y = top; y < bottom && at.length < 12 * fine; y++) { const row = Array.from({ length: p.w }, (_, x) => x).filter(x => Math.abs(x - p.w / 2) < p.w / 6 && p.solid(x, y)); if (row.length && !at.length) high = y; at.push(...row) }
    this.head = { x: at.length ? at.reduce((a, b) => a + b) / at.length - l : (r - l) / 2, y: high - top }
  }

  /** Whether the shape reaches so far down on both sides that it fills its box; for a shadow. */
  private picture(pose: Pose) {
    const { look, region, variant } = this.face
    return kept(`${look}/${region}/${variant}/${pose.view}/${pose.step}/${pose.left}`, () => { const p = paint(this.face, pose.view, pose.step); return (pose.left ? p.mirror() : p).canvas() })
  }

  /** Paints it as it is now, if that is any different from how it was. */
  draw(pose: Pose) {
    const { name, frame } = this.moment(pose), g = this.canvas.getContext('2d')!, key = JSON.stringify([pose.view, pose.step, pose.left, pose.dx, pose.up, pose.sink, pose.breath, pose.pale, name, frame, name && this.drift(name, pose.since), pose.gone])
    if (key === this.last) return
    this.last = key
    g.clearRect(0, 0, this.canvas.width, this.canvas.height)
    if (pose.gone) return
    const { box, fine } = this, from = this.picture(pose), left = pose.left ? from.width - box.x - box.w : box.x, x = Math.floor((this.canvas.width - box.w) / 2) + pose.dx * fine, up = pose.up * fine, floor = this.canvas.height, y = floor - box.h - up
    // Its shadow, which stays on the ground.
    g.fillStyle = '#0006'
    const sw = Math.round(box.w * 0.62) - Math.min(6 * fine, up), sx = Math.round(x + (box.w - sw) / 2)
    g.fillRect(sx + 2 * fine, floor - 2 * fine, sw - 4 * fine, 2 * fine); g.fillRect(sx, floor - fine, sw, fine)
    // Three parts: down to the chest, down to the knees, and the feet, which stay where they are.
    const chest = Math.round(box.h * 0.52), knees = Math.round(box.h * 0.84), sink = pose.sink * fine, breath = pose.breath * fine, part = (a: number, b: number, down: number) => { if (b > a) g.drawImage(from, left, box.y + a, box.w, b - a, x, y + a + down, box.w, b - a) }
    part(0, chest - breath, sink + breath)
    part(chest, knees - sink, sink)
    part(knees, box.h, 0)
    if (pose.pale) { g.globalCompositeOperation = 'source-atop'; g.fillStyle = '#fffc'; g.fillRect(0, 0, this.canvas.width, floor - 2 * fine); g.globalCompositeOperation = 'source-over' }
    if (!name) return
    // It is as large beside a person as beside a creature.
    const c = prop(name, frame), hx = (x + this.head.x) / fine, hy = (y + this.head.y + sink + breath) / fine, [u, v] = this.drift(name, pose.since)
    // Beside the head, or right over it for what hangs or sits there.
    const [px, py] = name === 'cloud' || name === 'stars' ? [hx - c.width / 2, hy - c.height + (name === 'stars' ? 3 : 1)] : name === 'crown' ? [hx - c.width / 2 + 0.5, hy - c.height + 2]
      : name === 'flag' ? [Math.min(this.w - c.width, (x + box.w) / fine - 5), hy + 2] : [hx + 6 + u, hy - 6 + v]
    g.imageSmoothingEnabled = false
    g.drawImage(c, Math.round(Math.max(0, Math.min(this.w - c.width, px)) * fine), Math.round(Math.max(0, py) * fine), c.width * fine, c.height * fine)
  }

  private moment({ prop: name, since }: Pose) {
    if (!name) return { name, frame: 0 }
    const n = DRAWN[name].length, at = Math.floor(since * (TIME[name] ?? 1))
    return { name, frame: ONCE.has(name) ? Math.min(n - 1, at) : at % n }
  }
  /** What rises rises, and what buzzes buzzes. */
  private drift(name: Prop, s: number): [number, number] {
    const t = Math.floor(s * 10) / 10
    if (name === 'sweat') return [0, Math.round(t * 5)]
    if (['steam', 'smoke', 'puff', 'heart', 'note', 'wisp'].includes(name)) return [Math.round(Math.sin(t * 4)), -Math.round(t * 4)]
    if (name === 'leaf') return [Math.round(Math.sin(t * 5) * 3), Math.round(t * 5) - 4]
    if (name === 'coin') return [2, -Math.round(Math.abs(Math.sin(t * 3.2)) * 6) + 4]
    if (name === 'fly') return [Math.round(Math.sin(t * 6.1) * 8) - 6, Math.round(Math.sin(t * 9.7) * 3) - 1]
    return [0, 0]
  }
}
