import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The works: a machine that sorts, and a train that is never late, as nobody has written down when it should come.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xffc070, glow: 0xffe0b0, table: [{ piece: 'cog table', sits: 1.45, name: 'Bolted Table', lines: ['The tables here are bolted to the floor, because the machine shakes everything.'] }, { piece: 'cog table', sits: 1.45, name: 'Bolted Table', lines: ['The players take a turn each time the train whistles.'] }] }

const sorter: Room = {
  name: 'counter',
  size: [15, 11], shut: [[5, 1, 9, 2]], cabinet: [[13.4, 4.4], [12.4, 4.7], -0.5], keeper: at(7.5, 2.4, S),
  furniture: [
    { piece: 'cog counter', at: [7.5, 3.45], on: [5, 3, 9, 3], use: counter('Parcels Counter', [7.5, 4.6], 2) },
    { piece: 'cog sorter', at: [7.5, 6.6], on: [6, 6, 8, 7], use: look('Sorter', [7.5, 8.7], 2.6, 2.9, ['This machine sorts cards by color.', 'The machine stops at a gold card, and hums while it thinks.', 'You hold out your hand, and the machine tries to sort it.', 'A sign says \u201cPLEASE DON\u2019T PUT SANDWICHES IN THE MACHINE.\u201d']) },
    { piece: 'cog drawers', at: [12.6, 1.55], on: [11, 1, 13, 1], use: look('Drawers', [12.4, 2.8], 1.7, 2.2, ['There\u2019s a little drawer here for every card in the world.', 'You open a drawer, and a small bell rings.']) },
    { piece: 'cog boiler', at: [1.95, 1.75], on: [1, 1, 2, 2], use: look('Boiler', [3.4, 2.4], 2, 2.6, ['The boiler drives the machine. There\u2019s a teapot on top of it.', 'The boiler goes \u201cthup,\u201d and a puff of steam comes out.']) },
    { piece: 'cog table', at: [3, 6.6], on: [2, 6, 3, 6], use: look('Bolted Table', [3, 7.8], 1.6, 1.2, ['The tables here are bolted to the floor, because the machine shakes everything.']) },
    { piece: 'cog table', at: [12, 6.6], on: [11, 6, 12, 6], use: look('Bolted Table', [12, 7.8], 1.6, 1.2, ['The players take a turn each time the train whistles.']) },
    slot('packs', [1.6, 4.6], [2.6, 4.8], Math.PI / 2), slot('swag', [1.6, 5.6], [2.6, 5.6], Math.PI / 2), slot('album', [13.3, 9.3], [12.2, 9.2], -0.5), slot('precons', [1.6, 9.3], [2.6, 9.2], Math.PI / 2),
  ],
  lamps: [{ x: 4.4, y: 4.4, up: 2.3, strong: 8, color: 0xffc070, far: 7 }, { x: 10.6, y: 4.4, up: 2.3, strong: 8, color: 0xffc070, far: 7 }, { x: 7.5, y: 7.6, up: 2.7, strong: 9, color: 0xffe0b0, far: 7 }],
  seats: [at(1.55, 6.6, E), at(4.45, 6.6, W), at(10.55, 6.6, E), at(13.45, 6.6, W)], about: [{ x: 4.6, y: 4.8 }],
}

export const works: Land = t => around(t, sorter, style)
