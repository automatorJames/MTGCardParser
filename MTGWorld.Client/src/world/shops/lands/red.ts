import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// Red: tables round a forge, and dice on an anvil; or a goblin\u2019s shop with lava through the middle of it.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xffc890, glow: 0xff9650, table: [{ piece: 'forge table', sits: 1.4, name: 'Hot Table', lines: ['The table is scorched in the shape of a hand.', 'They play so fast that the cards smoke. The cards do smoke.'] }, { piece: 'forge table', sits: 1.4, name: 'Hot Table', lines: ['\u201cAttack.\u201d \u201cAttack.\u201d \u201cAttack.\u201d It is still the first game.', 'One of the legs is a sword.'] }] }

const forge: Room = {
  name: 'counter',
  size: [15, 12], shut: [[4, 1, 10, 1], [4, 2, 4, 2], [10, 2, 10, 2]], cabinet: [[13.3, 10.3], [12.3, 10.2], -0.6], keeper: at(7.5, 2.35, S),
  furniture: [
    { piece: 'forge counter', at: [7.5, 3.5], on: [5, 2, 9, 3], use: counter('Iron Counter', [7.5, 4.45], 1.9) },
    { piece: 'forge pit', at: [7.5, 7], on: [6, 6, 8, 7], use: look('Forge', [7.5, 8.6], 2.1, 1.7, ['It breathes in. It breathes out. Your eyebrows feel lighter.', 'A sign: \u201cNO SLEEVES WITHIN ONE ARM OF THE FIRE. THIS MEANS YOU, HASK.\u201d', 'Somebody is toasting bread on a sword.']) },
    { piece: 'forge anvil', at: [2.6, 2.4], on: [1, 1, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [2.7, 3.7], 1.9, 1.7) },
    { piece: 'forge table', at: [3, 6.6], on: [2, 6, 3, 7], use: look('Hot Table', [4.6, 6.6], 1.9, 1.3, ['The table is scorched in the shape of a hand.', 'They play so fast that the cards smoke. The cards do smoke.']) },
    { piece: 'forge table', at: [12, 6.6], on: [11, 6, 12, 7], use: look('Hot Table', [10.4, 6.6], 1.9, 1.3, ['\u201cAttack.\u201d \u201cAttack.\u201d \u201cAttack.\u201d It is still the first game.', 'One of the legs is a sword.']) },
    slot('packs', [13.3, 2.6], [12.3, 3], -Math.PI / 2), slot('album', [11.5, 2.5], [11.5, 3.6]), slot('swag', [1.65, 10.3], [2.7, 10.3], Math.PI / 2), slot('precons', [13.4, 4.4], [12.4, 4.5], -Math.PI / 2), 
  ],
  lamps: [{ x: 7.5, y: 7, up: 1.3, strong: 15, color: 0xff9650, far: 9 }, { x: 7.5, y: 3, up: 1.9, strong: 7, color: 0xffc890, far: 5 }, { x: 2.6, y: 2.9, up: 2, strong: 7, color: 0xffc890, far: 5 }, { x: 12, y: 4.5, up: 2.2, strong: 6, color: 0xffc890, far: 6 }],
  seats: [at(1.6, 6.6, E), at(4.4, 6.1, W), at(10.6, 6.1, E), at(13.4, 6.6, W)], about: [{ x: 5.3, y: 9.2 }, { x: 10, y: 9 }],
}
const channel: Room = {
  name: 'counter',
  size: [15, 12], shut: [[1, 6, 3, 6], [5, 6, 9, 6], [11, 6, 13, 6], [8, 1, 13, 1], [8, 2, 8, 2], [13, 2, 13, 3]], cabinet: [[6.4, 10.4], [6.4, 9.6]], keeper: at(10.9, 2.3, S),
  furniture: [
    { piece: 'forge counter', at: [10.9, 3.4], on: [9, 2, 12, 3], use: counter('Iron Counter', [10.9, 4.4], 1.8) },
    { piece: 'forge anvil', at: [3, 2.6], on: [2, 2, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [3, 3.8], 1.7, 1.7) },
    { piece: 'forge crane', at: [6.7, 1.7], on: [6, 1, 7, 1], use: look('Crucible', [6.6, 3], 1.8, 2.6, ['It pours whenever somebody says \u201cin response.\u201d', '\u201cSOUP\u201d has been chalked on the side. You hope it hasn\u2019t.']) },
    { piece: 'forge table', at: [4, 9], on: [3, 8, 4, 9], use: look('Hot Table', [5.6, 9.4], 2, 1.3, ['Two goblins, one deck. Nobody has pointed it out.', 'The dice have all been chewed.']) },
    { piece: 'forge table', at: [8.6, 9], on: [8, 8, 9, 9], use: look('Hot Table', [10.4, 9.6], 2.05, 1.3, ['The loser jumps the channel. The winner also jumps the channel.', 'A card has been nailed to the table to stop it being played again.']) },
    slot('packs', [1.6, 4.6], [2.6, 4.7], Math.PI / 2), slot('swag', [13.4, 5], [12.4, 5.1], -Math.PI / 2), slot('album', [6.4, 7.6], [6.5, 8.6]), slot('precons', [1.7, 1.6], [1.7, 2.9]), 
  ],
  lamps: [{ x: 3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 7.3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 11.8, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 10.9, y: 3.6, up: 2.2, strong: 8, color: 0xffd0a0 }, { x: 4.6, y: 3, up: 2.2, strong: 7, color: 0xffc890, far: 6 }, { x: 7.5, y: 9.4, up: 2.4, strong: 6, color: 0xffd0a0, far: 8 }],
  seats: [at(2.5, 9, E), at(5.5, 8.6, W), at(7.1, 9, E), at(10.1, 8.6, W)], about: [{ x: 7.8, y: 4.9 }, { x: 12.4, y: 8.7 }],
}

export const red: Land = t => around(t, t.way ? channel : forge, style)
