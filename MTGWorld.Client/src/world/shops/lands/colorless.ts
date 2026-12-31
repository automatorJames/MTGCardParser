import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// The land with no color: the store is a machine.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xbfeaff, glow: 0x8affc0, table: [{ piece: 'vend table', sits: 1.6, name: 'Steel Table', lines: ['The table keeps the score. It has opinions about your score.'] }, { piece: 'vend table', sits: 1.6, name: 'Steel Table', lines: ['\u201cTHIS TABLE IS LISTENING,\u201d says the table.'] }] }

const wall: Room = {
  name: 'counter',
  size: [15, 10], shut: [], cabinet: [[4.5, 8.3], [5.6, 8.3], 0.4], keeper: at(10.9, 3.7, S),
  furniture: [
    { piece: 'vend wall', at: [7.1, 1.6], on: [2, 1, 11, 1], use: { ...counter('The Machine', [6.5, 2.8], 1.9), verb: 'Use' } },
    { piece: 'vend booth', at: [12.6, 4.6], on: [12, 4, 13, 5], use: stall('grade', 'Grading Booth', 'Step up to', [11.2, 4.9], 1.9, 2.4) },
    { piece: 'vend mystery', at: [2.1, 5.4], on: [1, 5, 2, 5], use: stall('mystery', 'Mystery Slot', 'Try', [3.3, 5.6], 1.6, 2.3) },
    { piece: 'vend table', at: [7.2, 6.2], on: [6, 6, 7, 6], use: look('Steel Table', [7.2, 7.4], 1.6, 1.2, ['It is bolted to the floor. So are the chairs. So was a customer, briefly.', 'The table keeps the score. It has opinions about your score.']) },
    slot('packs', [1.6, 2.7], [2.6, 3.1], Math.PI / 2), slot('album', [1.7, 8.4], [2.7, 8.3], 0.5), slot('precons', [13.3, 8.4], [12.3, 8.3], -0.5), slot('swag', [10.2, 8.3], [10.2, 7.2], Math.PI), 
  ],
  lamps: [{ x: 6.5, y: 3, up: 2.2, strong: 12, color: 0xbfeaff, far: 9 }, { x: 12.6, y: 5, up: 1.6, strong: 7, color: 0x8affc0, far: 4.5 }, { x: 2.3, y: 6, up: 1.6, strong: 7, color: 0xff8ae0, far: 4.5 }],
  seats: [at(5.6, 6.3, E), at(8.8, 6.3, W)], about: [{ x: 4.6, y: 3.4 }, { x: 8.3, y: 4.4 }],
}
const globe: Room = {
  name: 'counter',
  size: [13, 12], shut: [], cabinet: [[2.5, 10.3], [3.6, 10.2], 0.4], keeper: at(8.9, 5.9, S),
  furniture: [
    { piece: 'vend globe', at: [6.5, 4.4], on: [5, 3, 7, 5], use: { ...counter('The Globe', [6.5, 6.7], 2.6), verb: 'Use' } },
    { piece: 'vend booth', at: [2.1, 3.4], on: [1, 2, 2, 4], use: stall('grade', 'Grading Booth', 'Step up to', [3.5, 4], 1.9, 2.4) },
    { piece: 'vend mystery', at: [10.9, 3], on: [10, 2, 11, 3], use: stall('mystery', 'Mystery Slot', 'Try', [9.6, 3.6], 1.7, 2.3) },
    { piece: 'vend belt', at: [6.5, 1.5], on: [2, 1, 10, 1], use: look('Conveyor', [6.5, 2.5], 1.5, 1.6, ['Cards ride past. One of them waves. No, it\u2019s only bent.', 'It goes in at one end of the wall and out at the other. Nobody has seen the middle.']) },
    { piece: 'vend table', at: [4, 8], on: [3, 8, 4, 8], use: look('Steel Table', [4, 6.9], 1.6, 1.2, ['The chairs warm up when you sit. It\u2019s worse than when they don\u2019t.', '\u201cTHIS TABLE IS LISTENING,\u201d says the table.']) },
    slot('packs', [11.3, 5.4], [10.4, 5.5], -Math.PI / 2), slot('swag', [11.3, 7.4], [10.4, 7.4], -Math.PI / 2), slot('precons', [11.3, 10.4], [10.4, 10.3], -0.6), slot('album', [9.2, 9.7], [8.3, 9.2], -0.4), 
  ],
  lamps: [{ x: 6.5, y: 5.8, up: 2.6, strong: 13, color: 0xd8f4ff, far: 9 }, { x: 2.5, y: 4.2, up: 1.6, strong: 7, color: 0x8affc0, far: 4.5 }, { x: 10.5, y: 3.8, up: 1.6, strong: 7, color: 0xffd060, far: 4.5 }, { x: 6.5, y: 4.4, up: 3, strong: 6, color: 0xffa0d8, far: 5 }],
  seats: [at(2.5, 8.2, E), at(5.5, 8.2, W)], about: [{ x: 7.4, y: 8.4 }, { x: 4.6, y: 6 }],
}

export const colorless: Land = t => around(t, t.way ? globe : wall, style)
