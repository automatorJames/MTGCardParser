import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// Green: up a tree, where nothing is sold and everything is swapped.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xffe28a, glow: 0xd8ff8a }

const crown: Room = {
  name: 'counter',
  size: [13, 11], shut: [[1, 1, 3, 1], [9, 1, 11, 1], [1, 2, 2, 2], [10, 2, 11, 2], [1, 3, 1, 3], [11, 3, 11, 3], [4, 1, 8, 1], [4, 2, 4, 2]], cabinet: [[8.4, 9.4], [8.4, 8.3]], keeper: at(6.5, 2.45, S),
  furniture: [
    { piece: 'tree counter', at: [6.5, 3.5], on: [4, 2, 8, 3], use: { ...counter('Swapping Branch', [6.5, 4.5], 2), verb: 'Swap at' } },
    { piece: 'tree stump', at: [3.2, 6.2], on: [2, 6, 3, 6], use: look('Stump', [3.2, 7.4], 1.6, 1.2, ['Nine hundred rings. Somebody has numbered them, and got lost at forty.', 'The mushroom next to it is the referee.']) },
    { piece: 'tree stump', at: [9.8, 6.4], on: [9, 6, 10, 6], use: look('Stump', [9.8, 7.6], 1.6, 1.2, ['A game between a hedgehog and a patient child. The hedgehog is ahead.', 'An acorn is standing in for a lost token.']) },
    { piece: 'tree nest', at: [9.7, 3.2], on: [9, 2, 9, 3], use: look('Nest', [9.4, 4.5], 1.6, 1.7, ['Three eggs and a Forest. All of them are being kept warm.', 'She has woven a common into it. It\u2019s holding the whole thing up.']) },
    slot('album', [3.3, 3.3], [3.4, 4.4], 0.4), slot('packs', [1.7, 4.6], [2.7, 4.7], Math.PI / 2), slot('precons', [1.7, 9.3], [2.7, 9.2], 0.6), slot('swag', [11.35, 5], [10.4, 5.1], -Math.PI / 2), 
  ],
  lamps: [{ x: 4.4, y: 4.6, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 8.8, y: 4.6, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 6.5, y: 8, up: 2, strong: 6, color: 0xd8ff8a, far: 7 }],
  seats: [at(1.95, 6.3, E), at(4.5, 6, W), at(8.5, 6.4, E), at(11, 6.2, W)], about: [{ x: 4.6, y: 8.6 }],
}
const twins: Room = {
  name: 'counter',
  size: [17, 11], shut: [[1, 1, 2, 1], [6, 1, 10, 6], [14, 1, 15, 1], [3, 1, 5, 2]], cabinet: [[14.4, 9.3], [13.4, 9.3], -0.4], keeper: at(3.8, 2.5, S),
  furniture: [
    { piece: 'tree counter', at: [3.6, 3.6], on: [2, 3, 5, 3], use: { ...counter('Swapping Branch', [3.6, 4.6], 1.8), verb: 'Swap at' } },
    { piece: 'tree trunk', at: [8.5, 3.6], on: [6, 1, 10, 6], use: look('The Tree', [8.5, 7.6], 4.1, 2.6, ['There is a small door in it. It\u2019s ajar. Somebody closes it.', 'It creaks. You could swear it said \u201cnext.\u201d']) },
    { piece: 'tree stump', at: [12.4, 4], on: [12, 3, 13, 4], use: look('Stump', [11.6, 5.4], 1.8, 1.2, ['They have been on the same turn since autumn.', 'One of the players is a scarf on a branch. It\u2019s winning.']) },
    { piece: 'tree nest', at: [14.6, 2.7], on: [14, 2, 14, 2], use: look('Nest', [13.6, 2.6], 1.5, 1.7, ['A magpie\u2019s. It holds four dice, a spoon, and somebody\u2019s sideboard.', 'It looks at you. It looks at your deck box. It looks away.']) },
    { piece: 'tree hammock', at: [13, 7.6], on: [12, 7, 13, 7], use: look('Hammock', [12.4, 8.6], 1.6, 1.5, ['The occupant has passed the turn. All of the turns.', 'It sways. The whole shop sways. It\u2019s hard to say who started.']) },
    slot('packs', [1.6, 4.7], [2.6, 5], Math.PI / 2), slot('album', [2, 7.5], [3.35, 7.6], 0.6), slot('precons', [5.2, 7.9], [5.2, 8.9]), slot('swag', [15.3, 5], [14.4, 5.2], -Math.PI / 2), 
  ],
  lamps: [{ x: 3.6, y: 4.4, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 12.8, y: 4.6, up: 2.3, strong: 9, color: 0xffe28a, far: 7 }, { x: 8.5, y: 7.4, up: 2.4, strong: 8, color: 0xd8ff8a, far: 7 }],
  seats: [at(11.4, 3.6, E), at(14.3, 4.4, W)], about: [{ x: 6.6, y: 8.3 }, { x: 10.6, y: 8.8 }, { x: 4.4, y: 6 }],
}

export const green: Land = t => around(t, t.way ? twins : crown, style)
