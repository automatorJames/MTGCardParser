import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The heath: a woolshop, with somebody asleep in the middle of it; or with what became of her last coat.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xffd0a0, glow: 0xf0c0ff, table: [{ piece: 'wool table', sits: 1.45, name: 'Table with a Cozy', lines: ['The dice on this table are wearing little woolen hats.'] }, { piece: 'wool table', sits: 1.45, name: 'Table with a Cozy', lines: ['Two people are playing cards in mittens. It takes them a long time to draw a card.'] }] }

const fold: Room = {
  name: 'counter',
  size: [13, 11], shut: [[4, 1, 8, 2]], cabinet: [[11.4, 4.4], [10.4, 4.7], -0.5], keeper: at(6.5, 2.35, S),
  furniture: [
    { piece: 'wool counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Woolly Counter', [6.5, 4.6], 2) },
    { piece: 'wool shelf', at: [6.5, 1.25], on: [4, 1, 8, 1] },
    { piece: 'wool sheep', at: [6.3, 6.9], on: [5, 6, 7, 7], use: look('Duchess', [6.5, 8.6], 2.3, 1.9, ['A very big sheep called Duchess. She\u2019s asleep, and the shop was built around her.', 'You lean on Duchess. She\u2019s soft and warm.', 'Duchess snores. Nobody minds.', 'Duchess opens one eye, sees you, and goes back to sleep.'], 'Lean on Duchess') },
    { piece: 'wool loom', at: [10.9, 1.9], on: [10, 1, 11, 2], use: look('Loom', [10.8, 3.4], 1.7, 2.3, ['Somebody is weaving a giant card out of wool.', 'The loom works by itself, pushed by the wind from the window.', 'The words on the woolen card have been unpicked and done again.']) },
    { piece: 'wool basket', at: [1.7, 1.9], on: [1, 1, 2, 2], use: look('Basket of Wool', [3.4, 2.4], 2, 1.4, ['Balls of wool for sale. A sign says \u201cONE COPPER EACH.\u201d', 'You pull at a thread, and something in the basket pulls back.']) },
    { piece: 'wool table', at: [2.9, 6.5], on: [2, 6, 3, 6], use: look('Table with a Cozy', [2.9, 7.7], 1.6, 1.2, ['The dice on this table are wearing little woolen hats.']) },
    { piece: 'wool table', at: [10.1, 6.5], on: [9, 6, 10, 6], use: look('Table with a Cozy', [10.1, 7.7], 1.6, 1.2, ['Two people are playing cards in mittens. It takes them a long time to draw a card.']) },
    slot('packs', [1.6, 4.3], [2.6, 4.5], Math.PI / 2), slot('swag', [1.6, 5.4], [2.6, 5.4], Math.PI / 2), slot('album', [11.3, 9.3], [10.2, 9.2], -0.5), slot('precons', [1.6, 9.3], [2.6, 9.2], Math.PI / 2),
  ],
  lamps: [{ x: 4, y: 4.6, up: 2.2, strong: 8, color: 0xffd0a0, far: 7 }, { x: 9, y: 4.6, up: 2.2, strong: 8, color: 0xffd0a0, far: 7 }, { x: 6.5, y: 8, up: 2.6, strong: 7, color: 0xf0c0ff, far: 8 }],
  seats: [at(1.45, 6.5, E), at(4.35, 6.5, W), at(8.65, 6.5, E), at(11.55, 6.5, W)], about: [{ x: 3.2, y: 4.7 }],
}
const ball = { piece: 'wool ball', at: [6.5, 6.9] as [number, number], on: [5, 6, 7, 7] as [number, number, number, number], use: look('Ball', [6.5, 8.6], 2.2, 2.9, ['A ball of wool as big as a hut. It took years to wind.', 'The giant ball of wool turns slowly.', 'Somebody lost a deck in the middle of this ball of wool.', 'You walk around the ball, looking for the end of the thread.']) }

const winders: Room = { ...fold, furniture: fold.furniture.map(f => (f.piece === 'wool sheep' ? ball : f)) }

export const heath: Land = t => around(t, t.way ? winders : fold, style)
