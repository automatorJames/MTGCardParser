import { pick, type Rng } from '../rng.ts'
import { type Laid, type Link, middle, type Role, type Room } from './deep.ts'

// Lays a dungeon out by chance: a chain of rooms from the way in to the boss, winding as it goes north, with rooms to
// the side of it, some behind one another, and a hidden one. Everything lies on a grid of cells, so that ways between rooms are always straight.

const CELL_W = 17, CELL_H = 15
const WIDTHS = [9, 11, 11, 13], HEIGHTS = [7, 9]

/** How many rooms there are one after another, and how many to the side. */
export const measure = (depth: number, castle: boolean): { main: number; sides: number } =>
  castle ? { main: 7, sides: 3 } : { main: [7, 8, 9, 10, 11][depth - 1], sides: [2, 3, 3, 4, 4][depth - 1] }

/** What each room of the chain is for. The fountain is halfway, and the longer it is the more often the kind plays its trick. */
export function roles(main: number): Role[] {
  const halfway = Math.floor(main / 2)
  return Array.from({ length: main }, (_, i): Role => (i === 0 ? 'entry' : i === main - 1 ? 'boss' : i === halfway ? 'fountain' : i === 1 || i === main - 2 || (i % 3 === 1 && i < main - 3) ? 'trick' : 'hall'))
}

export function lay(depth: number, castle: boolean, r: Rng): Laid {
  for (;;) { const laid = attempt(measure(depth, castle), r); if (laid) return laid }
}

function attempt({ main, sides }: { main: number; sides: number }, r: Rng): Laid | null {
  // Cells are counted from the way in, east and north.
  const cells: { c: number; r: number; role: Role; step: number; from: number }[] = [], at = (c: number, v: number) => cells.some(o => o.c === c && o.r === v)
  let c = 0, v = 0, went = 0
  roles(main).forEach((role, i) => {
    if (i > 0) {
      const ways: [number, number][] = [[0, 1], [0, 1], [1, 0], [-1, 0]]
      // The first step and the last are north, and never does it double back.
      const [dc, dr] = i === 1 || i === main - 1 ? [0, 1] : pick(r, ways.filter(([x]) => x === 0 || (x !== -went && Math.abs(c + x) < 2)))
      c += dc; v += dr; went = dc
    }
    cells.push({ c, r: v, role, step: i, from: i - 1 })
  })
  const taken = new Set<string>()
  const free = (x: number, y: number) => !at(x, y) && !taken.has(`${x},${y}`)
  /** A room of the chain with nothing to one side of it, and which side. */
  const beside = (from: number[]) => { const all = from.flatMap(i => [1, -1].filter(s => free(cells[i].c + s, cells[i].r)).map(s => ({ i, s: s as 1 | -1 }))); return all.length ? pick(r, all) : null }
  const inner = Array.from({ length: main - 2 }, (_, i) => i + 1)
  for (let n = 0; n < sides; n++) {
    // The third and what comes after may lie behind another, but no further out than that.
    const used = cells.slice(main).map(o => o.from), behind = n < 2 ? [] : cells.slice(main).map((_, i) => main + i).filter(i => Math.abs(cells[i].c) < 2)
    const b = beside([...inner, ...behind].filter(i => !used.includes(i)))
    if (!b) return null
    cells.push({ c: cells[b.i].c + b.s, r: cells[b.i].r, role: 'side', step: cells[b.i].step, from: b.i })
  }
  const hides = beside([...inner, ...cells.slice(main).map((_, i) => main + i)])
  if (!hides) return null
  taken.add(`${cells[hides.i].c + hides.s},${cells[hides.i].r}`)

  const cols = cells.map(o => o.c), west = Math.min(...cols), east = Math.max(...cols), north = Math.max(...cells.map(o => o.r))
  const w = (east - west + 1) * CELL_W + 12
  const rooms: Room[] = cells.map((o, id) => {
    const wide = o.role === 'boss' ? 13 : o.role === 'trick' ? pick(r, [11, 13]) : o.role === 'side' ? 9 : pick(r, WIDTHS), high = o.role === 'boss' ? 11 : o.role === 'trick' ? 9 : o.role === 'entry' ? 7 : pick(r, HEIGHTS)
    const mx = (o.c - west) * CELL_W + (CELL_W >> 1) + 6, my = (north - o.r) * CELL_H + (CELL_H >> 1) + 1
    const box = { x0: mx - (wide >> 1), y0: my - (high >> 1), x1: mx + (wide >> 1), y1: my + (high >> 1) }
    return { id, role: o.role, ...box, ...middle(box), step: o.step }
  })
  const h = rooms[0].y1 + 5, rock = new Uint8Array(w * h).fill(1)
  const dig = (x0: number, y0: number, x1: number, y1: number) => { for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) rock[y * w + x] = 0 }
  for (const o of rooms) dig(o.x0, o.y0, o.x1, o.y1)
  const links = cells.flatMap((o, id): Link[] => (o.from < 0 ? [] : [linked(rooms[o.from], rooms[id], w)])).map((l, id) => ({ ...l, id }))
  for (const l of links) dig(l.x0, l.y0, l.x1, l.y1)
  // The way out.
  const mx = Math.floor(rooms[0].x)
  dig(mx - 1, rooms[0].y1 + 1, mx + 1, h - 1)
  return { w, h, rock, rooms, links, secret: hidden(rooms[hides.i], hides.s, w, r) }
}

/** The way between two rooms that lie side by side or one above the other. */
export function linked(a: Room, b: Room, w: number): Link {
  const ns = Math.abs(a.x - b.x) < 1, mx = Math.floor(a.x), my = Math.floor(a.y)
  const run = ns ? { x0: mx - 1, x1: mx + 1, y0: Math.min(a.y1, b.y1) + 1, y1: Math.max(a.y0, b.y0) - 1 } : { x0: Math.min(a.x1, b.x1) + 1, x1: Math.max(a.x0, b.x0) - 1, y0: my - 1, y1: my + 1 }
  const u = ns ? mx : Math.floor((run.x0 + run.x1) / 2), v = ns ? Math.floor((run.y0 + run.y1) / 2) : my
  return { id: 0, from: a.id, to: b.id, ns, ...run, x: u + 0.5, y: v + 0.5, tiles: [-1, 0, 1].map(s => (ns ? v * w + u + s : (v + s) * w + u)), open: true }
}

/** Three tiles by three behind one tile of a room's east or west wall. */
export function hidden(room: Room, way: 1 | -1, w: number, r: Rng): Laid['secret'] {
  const i = way > 0 ? room.x1 + 1 : room.x0 - 1, j = room.y0 + 1 + Math.floor(r() * (room.y1 - room.y0 - 1)), x0 = way > 0 ? i + 1 : i - 3
  return { x: i + 0.5, y: j + 0.5, k: j * w + i, way, x0, y0: j - 1, x1: x0 + 2, y1: j + 1, found: false }
}
