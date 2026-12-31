import type { Prop, PropType } from '../area.ts'
import type { Pen } from './pen.ts'

// How the towns are laid out, in the order of the lands: each land builds after a manner of its own, and no two alike. A town is the plan of its
// land or its mirror image, some of the neighbors having changed houses, about something of its own (boasts.ts). Coordinates are in tiles.

type P = [number, number]
type Lot = [x: number, y: number, wide: number]
/** One of the places in a town that suit its card shop, which is larger than any house and stands where one looks first. */
export interface Stand {
  /** What there is to say for it, for whoever reads this. */
  where: string
  /** The spot before the door, by which the shop is put up: it takes the four rows to the north of it, and up to three tiles to each side of this one. Nothing of what else a town has may stand there. */
  at: P
  /** The ways to it, which come after those of the town; before the door a strip as wide as the shop is paved anyway. */
  ways?(p: Pen): void
  /** Which of the others stand elsewhere for its sake. */
  lots?: Partial<Record<1 | 2 | 3 | 4 | 5 | 6 | 7 | 8, Lot>>
  well?: P
  stalls?: P[]
  board?: P
}
export interface TownPlan {
  w: number
  /** How much land there is to the west of it all, where the way out is near the edge. */
  off?: number
  /** The tile left of the middle of the way out, which is two wide; and how far north the way from there goes straight. */
  gate: number
  to: number
  /** Water and hills, which come first; then the ways and squares; then what comes last. */
  lie?(p: Pen): void
  ways(p: Pen): void
  last?(p: Pen): void
  /** The places for the card shop, the best first. Which a town has goes by those about it (standsOf), so that no two neighbors have the same. */
  stands: Stand[]
  /** Where the other doors stand, from the second on: north-west corner and how wide. The last is the shop that is for sale. */
  lots: Lot[]
  /** The middle of the town's boast, and how many tiles it takes up to each side and to north and south. */
  boast: { at: P; wide: number; deep: number; reach: number; /** How far south one stands to look at it, if not just before it. */ from?: number }
  well: P
  stalls: P[]
  board: P
  lamps: P[]
  /** What grows about it: around the edge, and here and there; what lies underfoot; and how thick it all stands, from 0 to 1. */
  tall: Prop['type'][]
  low: PropType[]
  thick: number
}

const YARD = 34
export const HEIGHT = YARD

// White: a round place with a ring of houses looking in on it, and an avenue up to it, all as if drawn with a compass.
const white: TownPlan = {
  w: 40, gate: 19, to: 20, boast: { at: [20, 15.5], wide: 1, deep: 1, reach: 2.7 },
  ways(p) {
    p.plaza(20, 15.5, 6, 5.4)
    for (const [x, y] of [[12, 11.5], [28, 11.5], [6.5, 17.5], [33.5, 17.5], [10, 24.5], [30.5, 24.5]] as P[]) p.way([[x, y], [20 + (x - 20) * 0.35, 15.5 + (y - 15.5) * 0.35]])
    p.way([[14.5, 27.5], [25.5, 27.5]])
  },
  // Wheat, in fields with corners.
  last(p) { for (const x0 of [4, 31]) for (let y = 4; y < 9; y++) for (let x = x0; x < x0 + 5; x++) p.put('wheat', x + 0.5, y + 0.5, (x * 7 + y * 3) % 10 / 10, false) },
  stands: [
    { where: 'at the head of the square, straight up the avenue', at: [20, 8] },
    { where: 'by the gate, to the right as one comes in', at: [31, 28], ways(p) { p.way([[24, 28.5], [31, 28.5]], 2); p.way([[20, 8.5], [20, 11]]) }, lots: { 1: [18, 5, 4], 6: [11, 8, 3] } },
    { where: 'on the west side of the square', at: [8, 18], ways(p) { p.way([[8, 18.5], [15, 17]], 2); p.way([[19.5, 8.5], [19.5, 11]]); p.way([[8, 29.5], [14, 28]]) }, lots: { 1: [9, 6, 4], 3: [18, 5, 3], 4: [6, 26, 4] } },
    { where: 'at the end of a walk to the east, before the wheat', at: [32, 12], ways(p) { p.way([[32, 12.5], [28, 13.5], [23, 15]], 2); p.way([[20, 8.5], [20, 11]]); p.way([[34.5, 24.5], [29, 24.5]]) }, lots: { 2: [18, 5, 4], 5: [33, 21, 3] } },
    { where: 'on the corner of the avenue', at: [12, 23], ways(p) { p.way([[12, 23.5], [20, 23.5]], 2); p.way([[20, 8.5], [20, 11]]); p.way([[6.5, 29.5], [15, 28]]) }, lots: { 4: [18, 5, 4], 7: [5, 26, 3] }, well: [17.5, 20.5] },
  ],
  lots: [[10, 8, 4], [26, 8, 4], [5, 14, 3], [8, 21, 4], [32, 14, 3], [29, 21, 3], [13, 24, 3], [24, 24, 3]],
  well: [16.5, 19.5], stalls: [[15.5, 11.5], [24.5, 11.5]], board: [23.5, 19.5],
  lamps: [[17.5, 22.5], [22.5, 22.5], [17.5, 30.5], [22.5, 30.5], [14.5, 16.5], [25.5, 16.5]],
  tall: ['oak'], low: ['flowers', 'flowers', 'tuft'], thick: 0.62,
}

// Blue: a harbor with no sea. The houses stand about a basin, and the first thing one does is to cross a canal.
const blue: TownPlan = {
  w: 40, off: 8, gate: 8, to: 28, boast: { at: [20.5, 18.5], wide: 2, deep: 1, reach: 5.2, from: 22.6 },
  lie(p) { p.water(14, 14, 27, 23); p.water(-8, 24, 14, 25); p.water(27, 17, 39, 18); p.pond(21, 14, 5, 2.4); p.pond(21, 24, 5, 2.4) },
  ways(p) {
    p.way([[8, 11.5], [33, 11.5]], 2); p.pave(11, 11, 12, 28); p.pave(29, 11, 30, 28); p.pave(8, 27, 30, 28)
    // A pier.
    p.pave(20, 22, 21, 26)
    p.way([[4.5, 15.5], [11, 15.5]]); p.way([[4.5, 21.5], [11, 21.5]]); p.way([[33.5, 23.5], [30, 23.5]]); p.way([[33.5, 29.5], [30, 28]]); p.way([[4.5, 31.5], [8, 31.5]])
  },
  stands: [
    { where: 'at the head of the harbor', at: [20, 11] },
    { where: 'on the canal, right by the gate', at: [2, 27], ways(p) { p.pave(-1, 27, 8, 28); p.way([[-0.5, 16.5], [4.5, 15.5]]) }, lots: { 6: [-2, 13, 3], 8: [18, 7, 3] } },
    { where: 'on the east quay', at: [34, 24], ways(p) { p.way([[34, 24.5], [30, 24.5]], 2); p.way([[36.5, 15.5], [30, 15.5]]) }, lots: { 4: [18, 7, 4], 7: [35, 12, 3] } },
    { where: 'on the corner where the two quays meet', at: [32, 12], ways(p) { p.way([[32, 12.5], [28, 12.5]], 2) }, lots: { 2: [18, 7, 4], 3: [25, 7, 3] } },
    { where: 'on the west quay', at: [6, 16], ways(p) { p.way([[6, 16.5], [11, 16.5]], 2); p.way([[34.5, 16.5], [30, 16.5]]) }, lots: { 5: [18, 7, 3], 8: [33, 13, 3] } },
  ],
  lots: [[11, 7, 4], [25, 7, 4], [32, 8, 3], [32, 20, 3], [3, 12, 3], [3, 28, 3], [32, 26, 3], [3, 18, 3]],
  well: [13.5, 29.5], stalls: [[15.5, 26.5], [25.5, 26.5]], board: [10.5, 26.5],
  lamps: [[10.5, 23.5], [13.5, 13.5], [28.5, 13.5], [28.5, 24.5], [18.5, 25.8], [6.5, 29.5]],
  tall: ['palm'], low: ['reeds', 'tuft', 'flowers'], thick: 0.5,
}

// Black: crooked lanes about the graveyard, which was there first and has the best view.
const black: TownPlan = {
  w: 40, gate: 28, to: 26, boast: { at: [20, 15.5], wide: 1, deep: 1, reach: 2.7 },
  lie(p) { p.pond(7, 28, 3.6, 2.4); p.pond(34, 6, 2.6, 1.8) },
  ways(p) {
    p.way([[29, 27], [24, 22], [16, 23], [11, 21], [8, 15], [12, 10], [20, 8.5], [28, 9.5], [32, 15], [29, 22], [28, 25]], 1.7)
    p.way([[20, 22], [19.6, 18.5]]); p.way([[6.5, 22.5], [11, 21]]); p.way([[34.5, 24.5], [29, 23]]); p.way([[14.5, 28.5], [17, 27], [17, 23]]); p.way([[22.5, 28.5], [28, 28.5]])
  },
  last(p) {
    // Rows of them, not quite straight, and a fence that leans.
    for (const [x, y] of [[14.4, 12.6], [16.5, 12.3], [23.4, 12.5], [25.5, 12.7], [13.6, 15.4], [15.8, 15.6], [24.3, 15.4], [26.6, 15.7], [14.6, 18.6], [16.6, 18.4], [23.5, 18.6], [25.6, 18.3]] as P[]) p.put('grave', x, y, (x * 13 + y * 7) % 1)
  },
  stands: [
    { where: 'at the head of the lane, over the graves', at: [20, 8] },
    { where: 'by the gate', at: [34, 29], ways(p) { p.way([[34, 29.5], [28, 29.5]], 2) }, lots: { 6: [18, 4, 3] } },
    { where: 'by the west pond', at: [8, 24], ways(p) { p.way([[8, 24.5], [13, 24]], 2); p.way([[17, 23], [13.5, 22], [13, 17], [9.5, 14.5]], 1.7) }, lots: { 5: [18, 4, 3] }, stalls: [[23.5, 10.7], [16.5, 20.7]] },
    { where: 'on the east corner of the lane', at: [33, 14], ways(p) { p.way([[27, 9.5], [28, 12], [29, 14.5], [31, 17]], 1.7); p.way([[33, 14.5], [29.5, 15]], 2) }, lots: { 4: [18, 4, 3] } },
    { where: 'on the west corner of the lane', at: [6, 15], ways(p) { p.way([[13, 9.5], [11.2, 12], [11, 16], [10.5, 20]], 1.7); p.way([[6, 15.5], [11, 15.5]], 2); p.way([[5.5, 25.5], [10.5, 22.5]], 1.7) }, lots: { 3: [18, 4, 3], 5: [4, 22, 3] }, well: [13.5, 19.5] },
  ],
  lots: [[26, 5, 4], [9, 5, 4], [3, 11, 3], [34, 11, 3], [5, 19, 3], [33, 21, 3], [13, 25, 3], [21, 25, 3]],
  well: [11.5, 17.5], stalls: [[23.5, 10.7], [15.5, 20.7]], board: [26.5, 24.5],
  lamps: [[18.3, 20.5], [21.7, 20.5], [27.5, 30.5], [10.5, 12.5], [30.4, 11.6], [13.5, 24]],
  tall: ['dead'], low: ['mushroom', 'mushroom', 'reeds'], thick: 0.55,
}

// Red: a shelf under a cliff, with a crack across it that glows, and everybody pretending it doesn't.
const red: TownPlan = {
  w: 42, gate: 15, to: 12, boast: { at: [21, 15.6], wide: 1, deep: 1, reach: 2.7 },
  lie(p) { p.hill(8, 1.5, 9, 4.2); p.hill(28, 0, 14, 4.6); p.hill(26, -1, 9, 3.6, 3); p.hill(0, 15, 3.6, 7); p.hill(42, 26, 5, 6.5); p.hill(5, 32.5, 6, 3.4) },
  ways(p) {
    p.pave(6, 12, 34, 13); p.pave(13, 11, 24, 17); p.pave(27, 13, 28, 26); p.pave(6, 25, 34, 26)
    p.way([[36.5, 15.5], [33, 13]]); p.way([[24.5, 29.5], [24.5, 26]])
  },
  last(p) { p.crack([[1, 22], [7, 20], [12, 20], [18, 19], [23, 21], [31, 18], [37, 20], [41, 19]]) },
  stands: [
    { where: 'at the head of the square, under the cliff', at: [17, 11], stalls: [[24.5, 15.5], [11.5, 10.5]] },
    { where: 'beyond the crack, on the east of the lower street', at: [33, 25], ways(p) { p.way([[16.5, 10.5], [16.5, 12]]) }, lots: { 5: [15, 7, 3] } },
    { where: 'by the gate, over the crack', at: [9, 25], ways(p) { p.way([[16.5, 10.5], [16.5, 12]]); p.way([[21.5, 31.5], [16, 31.5]]) }, lots: { 6: [15, 7, 3], 7: [20, 28, 3] } },
    { where: 'at the east end of the upper street', at: [34, 12], ways(p) { p.pave(28, 12, 36, 13); p.way([[17, 10.5], [17, 12]]); p.way([[28.5, 11.5], [28.5, 12.5]]) }, lots: { 2: [15, 7, 4], 8: [27, 8, 3] } },
    { where: 'at the west end of the upper street', at: [9, 12], ways(p) { p.way([[16.5, 10.5], [16.5, 12]]) }, lots: { 3: [15, 7, 3] } },
  ],
  lots: [[22, 8, 4], [28, 8, 4], [7, 8, 3], [21, 21, 4], [32, 21, 3], [9, 21, 3], [4, 21, 3], [35, 12, 3]],
  well: [13.5, 17.5], stalls: [[24.5, 15.5], [18.5, 10.5]], board: [18.5, 17.5],
  lamps: [[14.2, 24.5], [17.8, 24.5], [14.2, 30.5], [17.8, 30.5], [26.2, 15.5], [12.4, 14.5]],
  tall: ['rock', 'rock', 'peak'], low: ['tuft', 'flowers'], thick: 0.42,
}

// Green: a clearing with a path that goes round and round, and houses among the trees, where the trees let them.
const green: TownPlan = {
  w: 40, gate: 21, to: 31, boast: { at: [20, 16], wide: 1, deep: 1, reach: 3.6 },
  lie(p) { p.pond(14.5, 19.5, 2.2, 1.6) },
  ways(p) {
    for (let a = 0; a < 6.3; a += 0.1) p.plaza(20 + Math.cos(a) * 8.4, 16 + Math.sin(a) * 6.6, 0.85)
    p.way([[22, 32], [19, 29], [21, 26], [20, 22.5]], 1.7)
    p.way([[31.5, 17.5], [28, 17]]); p.way([[7.5, 17.5], [12, 17]]); p.way([[30.5, 24.5], [25, 21.5]]); p.way([[8.5, 24.5], [14, 21.5]]); p.way([[13.5, 28.5], [19, 28.5]]); p.way([[27.5, 29.5], [21, 30]]); p.way([[29, 10.5], [26, 11.5]]); p.way([[11, 10.5], [14, 11.5]])
    p.way([[20, 22], [20, 18.5]])
  },
  stands: [
    { where: 'at the head of the ring', at: [20, 9] },
    { where: 'west of the ring, among the pines', at: [7, 18], ways(p) { p.way([[7, 18.5], [12, 17.5]], 2); p.way([[5.5, 29.5], [13, 28.5]]) }, lots: { 2: [11, 7, 4], 4: [18, 5, 4], 6: [4, 26, 3] } },
    { where: 'east of the ring, among the pines', at: [33, 18], ways(p) { p.way([[33, 18.5], [28, 17.5]], 2); p.way([[32.5, 29.5], [27, 29.5]]) }, lots: { 3: [18, 5, 3], 5: [31, 26, 3] } },
    { where: 'by the gate', at: [31, 30], ways(p) { p.way([[31, 30.5], [22, 30.5]], 2); p.way([[24.5, 28.5], [20, 29]]) }, lots: { 5: [18, 5, 3], 8: [23, 25, 3] } },
    { where: 'by the path, on the way in', at: [12, 29], ways(p) { p.way([[12, 29.5], [20, 29.5]], 2); p.way([[6.5, 23.5], [10, 22.5], [14, 21.5]]) }, lots: { 6: [5, 20, 3], 7: [18, 5, 3] } },
  ],
  lots: [[27, 7, 4], [9, 7, 4], [31, 14, 3], [5, 14, 4], [29, 21, 3], [7, 21, 3], [12, 25, 3], [26, 26, 3]],
  well: [24.5, 18.5], stalls: [[16.5, 13.5], [23.5, 13.5]], board: [18.4, 24.4],
  lamps: [[17.6, 27.5], [22.6, 27.5], [12.5, 13.5], [27.5, 13.5], [26.3, 22.5], [18, 20.6]],
  tall: ['pine', 'pine', 'oak'], low: ['mushroom', 'flowers', 'tuft', 'tuft'], thick: 0.78,
}

// The heath: one street, and a great deal of weather.
const heath: TownPlan = {
  w: 48, gate: 23, to: 17, boast: { at: [33, 20.5], wide: 1, deep: 1, reach: 2.7 },
  ways(p) { p.pave(4, 15, 43, 16); p.way([[10.5, 24.5], [16, 22.5], [24, 21.5]]); p.way([[37.5, 26.5], [31, 25.5], [24, 25.5]]); p.way([[33, 22.5], [30, 25]]); p.plaza(33, 20.5, 2.9, 2.6) },
  // A field that somebody has given up on, twice.
  last(p) { for (let y = 26; y < 31; y++) for (let x = 6; x < 17; x++) if ((x * 5 + y * 3) % 4) p.put('heather', x + 0.5, y + 0.4, ((x * 7 + y * 13) % 10) / 10, false) },
  stands: [
    { where: 'at the head of the way in, on the street', at: [24, 14], lots: { 4: [29, 11, 4] } },
    { where: 'on the green, beyond what the town is known for', at: [40, 23], ways(p) { p.way([[40, 23.5], [35, 23], [31, 24.5]], 2) }, lots: { 8: [22, 11, 3] } },
    { where: 'south of the street, before the heather', at: [13, 25], ways(p) { p.way([[13, 25.5], [18, 24.5], [24, 23]], 2) }, lots: { 7: [22, 11, 3] } },
    { where: 'at the west end of the street', at: [7, 14], lots: { 1: [22, 11, 4], 3: [12, 11, 3] } },
    { where: 'by the gate', at: [18, 29], ways(p) { p.way([[18, 29.5], [24, 29.5]], 2) } },
  ],
  lots: [[10, 11, 4], [16, 11, 4], [5, 11, 3], [28, 11, 4], [39, 11, 3], [34, 11, 3], [9, 21, 3], [36, 23, 3]],
  well: [21.5, 18.5], stalls: [[19.5, 17.5], [27.5, 17.5]], board: [26.5, 18.8],
  lamps: [[8.8, 17.5], [15.3, 17.5], [31.5, 17.5], [38.3, 17.5], [22.4, 28.5], [25.6, 28.5]],
  tall: ['birch'], low: ['heather', 'heather', 'heather', 'tuft'], thick: 0.4,
}

// The flats: something very large lay down here once, and the town has moved in between its ribs.
const flats: TownPlan = {
  w: 44, gate: 21, to: 11, boast: { at: [22, 15.5], wide: 1, deep: 1, reach: 2.7 },
  ways(p) {
    p.plaza(22, 15.5, 4.2, 3.6)
    for (const y of [12, 19.5, 26.5]) p.way([[y > 25 ? 11 : 6, y], [y > 25 ? 33 : 38, y]])
    p.way([[37.5, 24.5], [33, 26.5]]); p.way([[6.5, 24.5], [11, 26.5]])
  },
  stands: [
    { where: 'at the head of the square', at: [22, 11], ways(p) { p.way([[22, 11.5], [22, 13]], 2) } },
    { where: 'on the west side of the square', at: [11, 19], ways(p) { p.way([[22, 10.5], [22, 13]], 2); p.way([[6.5, 26.5], [12, 25.5]]) }, lots: { 1: [20, 7, 4], 4: [5, 23, 3] } },
    { where: 'at the east end of the upper street', at: [33, 11], ways(p) { p.way([[21.5, 10.5], [21.5, 13]], 2); p.way([[39.5, 18.5], [34, 18.5]]) }, lots: { 2: [11, 8, 4], 3: [38, 15, 3], 7: [20, 7, 3] } },
    { where: 'by the gate, to the right', at: [32, 26], lots: { 3: [20, 7, 3], 5: [37, 15, 3], 8: [11, 8, 3] }, ways(p) { p.way([[21.5, 10.5], [21.5, 13]], 2) } },
    { where: 'by the gate, to the left', at: [12, 26], lots: { 1: [20, 7, 4], 4: [11, 8, 4] }, ways(p) { p.way([[22, 10.5], [22, 13]], 2) } },
  ],
  lots: [[10, 15, 4], [29, 8, 4], [32, 15, 3], [11, 22, 3], [30, 22, 3], [5, 8, 3], [36, 8, 3], [36, 21, 3]],
  well: [18.5, 21.5], stalls: [[25.5, 18.5], [17.5, 12.6]], board: [25.5, 21.5],
  lamps: [[19.5, 24.5], [24.5, 24.5], [19.5, 30.5], [24.5, 30.5], [16.5, 18.4], [27.5, 13.4]],
  tall: ['dead', 'rock', 'bones'], low: ['tuft', 'tuft', 'flowers'], thick: 0.2,
}

// The works: three streets in rows, as in a yard, with a wheel laid flat in the middle for a square.
const works: TownPlan = {
  w: 40, off: 7, gate: 8, to: 10, boast: { at: [21, 17.5], wide: 1, deep: 1, reach: 2.7 },
  ways(p) {
    p.pave(8, 10, 33, 11); p.pave(8, 26, 33, 27); p.pave(32, 10, 33, 27); p.pave(9, 18, 33, 18); p.pave(33, 16, 37, 17)
    p.plaza(21, 17.5, 3.9)
    for (let i = 0; i < 10; i++) { const a = (i / 10) * 6.283 + 0.31; p.plaza(21 + Math.cos(a) * 4.5, 17.5 + Math.sin(a) * 4.5, 0.75) }
  },
  stands: [
    { where: 'in the middle of the upper street', at: [21, 10] },
    { where: 'beside the wheel', at: [13, 18], lots: { 2: [19, 6, 4], 6: [21, 22, 3], 8: [29, 22, 3] } },
    { where: 'on the lower street', at: [15, 26], lots: { 6: [21, 22, 3], 8: [19, 6, 3] } },
    { where: 'at the corner of the upper street', at: [29, 10], ways(p) { p.way([[4, 16.5], [8, 16.5]]) }, lots: { 1: [19, 6, 4], 4: [2, 13, 4] } },
    { where: 'by the gate', at: [2, 27], ways(p) { p.pave(-1, 27, 8, 28) }, lots: { 2: [19, 6, 4] } },
  ],
  lots: [[26, 6, 4], [11, 14, 4], [13, 6, 3], [27, 14, 4], [35, 13, 3], [16, 22, 3], [25, 22, 3], [12, 22, 3]],
  well: [15.5, 19.6], stalls: [[17.6, 12.6], [25.5, 12.6]], board: [10.6, 28.5],
  lamps: [[7.4, 24.5], [10.6, 24.5], [7.4, 30.5], [10.6, 30.5], [16.6, 20.6], [31.3, 19.6]],
  tall: ['pillar', 'pillar', 'cog'], low: ['tuft', 'flowers', 'tuft'], thick: 0.4,
}

// The middle: a square, about a square, about a square.
const middle: TownPlan = {
  w: 42, gate: 30, to: 25, boast: { at: [20.5, 17], wide: 1, deep: 1, reach: 2.7 },
  ways(p) {
    p.pave(9, 9, 31, 10); p.pave(9, 24, 31, 25); p.pave(9, 9, 10, 25); p.pave(30, 9, 31, 25)
    p.pave(15, 13, 25, 21); p.pave(20, 9, 20, 25); p.pave(9, 17, 31, 17)
    p.way([[5.5, 14.5], [9, 14.5]]); p.way([[5.5, 22.5], [9, 22.5]]); p.way([[35.5, 14.5], [31, 14.5]]); p.way([[35.5, 22.5], [31, 22.5]]); p.pave(13, 30, 30, 30)
  },
  last(p) { for (const x of [13.5, 27.5]) for (const y of [12.5, 21.5]) p.put('crystal', x, y, 0.3) },
  stands: [
    { where: 'at the head of the squares', at: [20, 9] },
    { where: 'east of the squares', at: [35, 15], ways(p) { p.way([[35, 15.5], [31, 15.5]], 2); p.way([[35.5, 26.5], [31, 25.5]]) }, lots: { 5: [18, 5, 3], 6: [34, 23, 3] } },
    { where: 'west of the squares', at: [5, 23], ways(p) { p.way([[5, 23.5], [9, 23.5]], 2) }, lots: { 4: [18, 5, 4] } },
    { where: 'by the gate', at: [22, 29], lots: { 8: [18, 5, 3] } },
    { where: 'on the corner of the squares', at: [12, 9], lots: { 1: [18, 5, 4] } },
  ],
  lots: [[11, 5, 4], [25, 5, 4], [4, 11, 3], [3, 19, 4], [34, 11, 3], [34, 19, 3], [13, 26, 3], [20, 26, 3]],
  well: [16.5, 14.5], stalls: [[24.5, 14.5], [16.5, 20.5]], board: [24.5, 20.5],
  lamps: [[14.5, 11.5], [26.5, 11.5], [14.5, 22.5], [26.5, 22.5], [29.4, 28.5], [32.6, 28.5]],
  tall: ['mast', 'mast', 'crystal'], low: ['wires'], thick: 0.5,
}

/**
 * Which of its land's places each town's card shop has, given the towns of one land in order: the one that is furthest from having been used
 * near by, those being asked first who are nearest. So neighbors differ, and all the places come up about as often.
 */
export function standsOf(towns: readonly { x: number; y: number; region: number }[]): number[] {
  const all = PLANS[towns[0]?.region ?? 0].stands.length, near = towns.map(t => towns.map((o, i) => ({ d: Math.hypot(o.x - t.x, o.y - t.y), i })).filter(o => towns[o.i] !== t).sort((a, b) => a.d - b.d).map(o => o.i))
  const has = towns.map((_, n) => n % all)
  // Each in its turn has the place that is had least near it, and least of all that of its nearest neighbor or of one whose nearest it is; after a few rounds nobody wants another.
  for (let round = 0; round < 8; round++) for (const n of towns.keys()) {
    const cost = Array.from({ length: all }, (_, s) => near[n].reduce((sum, i, rank) => sum + (has[i] === s ? 1 / (rank + 1) ** 2 + (near[i][0] === n ? 4 : 0) + (rank ? 0 : 4) : 0), ((s + n) % all) * 0.001))
    has[n] = cost.indexOf(Math.min(...cost))
  }
  return has
}

export const PLANS: readonly TownPlan[] = [white, blue, black, red, green, heath, flats, works, middle]
