import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// Blue: half under water. One goes round by the boards, the goods lie in boats, and there is an auction.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { S, N } = FACING
const style: Style = { light: 0xffc98a, glow: 0x48d8ff }

const pier: Room = {
  name: 'counter',
  size: [15, 12], shut: [[1, 4, 4, 7], [6, 4, 9, 7], [1, 1, 7, 1], [1, 2, 1, 3], [7, 2, 7, 2]], cabinet: [[9.6, 10.4], [9.6, 9.3]], keeper: at(4.5, 2.2, S), hand: at(10.55, 1.95, S),
  furniture: [
    { piece: 'tide counter', at: [4.5, 3.1], on: [2, 2, 6, 3], use: counter('Boat Counter', [5.5, 4.4], 1.9) },
    { piece: 'tide block', at: [11.8, 2], on: [10, 1, 13, 2], use: stall('auction', 'Auction Block', 'Bid at', [11.8, 3.7], 2.1, 2.3) },
    { piece: 'tide bench', at: [11.9, 5.3], on: [11, 5, 12, 5] },
    { piece: 'tide tank', at: [8.6, 1.4], on: [8, 1, 9, 1], use: look('Fish Tank', [8.6, 2.6], 1.5, 2, ['One fish, looking disappointed in your curve.', 'A tiny castle, a tiny diver, and a tiny sign that says \u201cno fishing.\u201d']) },
    slot('packs', [13.4, 7.3], [12.4, 7.3], -Math.PI / 2), slot('album', [1.7, 10.4], [2.7, 10.4], 0.5), slot('precons', [13.3, 10.4], [12.3, 10.3], -0.6), slot('swag', [4.1, 9.5], [5.35, 9.5]), 
  ],
  lamps: [{ x: 4.5, y: 3.3, up: 2, strong: 10, color: 0xffc98a }, { x: 11.8, y: 2.8, up: 2.6, strong: 12, color: 0xfff0d0 }, { x: 7, y: 6, up: 0.4, strong: 7, color: 0x48d8ff, far: 7 }, { x: 11, y: 8.4, up: 2, strong: 6 }],
  seats: [at(11.4, 4.6, N), at(12.6, 4.6, N), at(13.3, 4.4, N), at(10.4, 4.5, N)], about: [{ x: 8.2, y: 9 }, { x: 5.5, y: 6.8 }],
}
const basin: Room = {
  name: 'counter',
  size: [15, 13], shut: [[4, 4, 10, 8], [1, 1, 1, 2]], cabinet: [[10.4, 11.4], [10.4, 10.3]], keeper: at(6.35, 6.25, S), hand: at(2.3, 1.95, S),
  furniture: [
    { piece: 'tide gondola', at: [7.5, 6.4], on: [4, 4, 10, 8], use: { ...counter('Gondola', [7.5, 9.45], 3.3), tall: 1.9 } },
    { piece: 'tide block', at: [3.55, 2], on: [2, 1, 5, 2], use: stall('auction', 'Auction Block', 'Bid at', [3.5, 3.6], 2.1, 2.3) },
    { piece: 'tide great tank', at: [11, 1.6], on: [9, 1, 13, 1], use: look('Great Tank', [11, 2.9], 1.9, 2.8, ['The big fish looks at your hand. Then at you. Then it says no.', '\u201cCOUNTERSPELL. Do not tap glass. He taps back.\u201d']) },
    { piece: 'tide bench', at: [2.2, 5.6], on: [1, 5, 2, 5] },
    slot('swag', [13.4, 4.5], [12.4, 4.5], -Math.PI / 2), slot('packs', [13.4, 7.2], [12.4, 7.2], -Math.PI / 2), slot('album', [13.2, 11.4], [12.2, 11.3], -0.5), slot('precons', [1.6, 8.2], [2.6, 8.2], Math.PI / 2), 
  ],
  lamps: [{ x: 7.5, y: 6.4, up: 2.2, strong: 12, color: 0xffd090, far: 8 }, { x: 3.5, y: 2.8, up: 2.6, strong: 11, color: 0xfff0d0 }, { x: 11, y: 2.6, up: 1.4, strong: 11, color: 0x5ce0ff, far: 7 }, { x: 7.5, y: 6.4, up: -0.1, strong: 6, color: 0x3cc8ff, far: 6 }],
  seats: [at(2, 4.6, N), at(3.1, 4.4, N), at(1.6, 6.6, N)], about: [{ x: 12, y: 3.4 }, { x: 11.6, y: 9 }, { x: 4.4, y: 10.3 }],
}

export const blue: Land = t => around(t, t.way ? basin : pier, style)
