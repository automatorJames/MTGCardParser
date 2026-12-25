import type { Furniture, Lamp } from '../rooms/plan.ts'
import { slot } from './slots.ts'
import { counter, look, stall } from './uses.ts'

// How the stores are laid out: for each land two ways, which the towns of a land take in turn. What the pieces look like is in art/stores, a file to a land.

type Spot = { x: number; y: number; facing: number }
export interface Layout {
  size: [number, number]
  furniture: Furniture[]
  lamps: Lamp[]
  /** What else can't be walked on: water, a drop, the space behind a counter. Corners of tiles, both included. */
  shut: [number, number, number, number][]
  keeper: Spot
  /** Whoever runs what else there is, if that isn't the keeper; those at the tables, and those who stand about. */
  hand?: Spot
  seats: Spot[]
  about: { x: number; y: number }[]
}

const E = 0, S = Math.PI / 2, W = Math.PI, N = -Math.PI / 2
const at = (x: number, y: number, facing: number): Spot => ({ x, y, facing })

// White: a guild hall. Long tables, banners, and a place where champions stand.
const hall: Layout = {
  size: [17, 11], shut: [[4, 1, 12, 1], [5, 2, 5, 3], [11, 2, 11, 3]], keeper: at(8.5, 2.3, S),
  furniture: [
    { piece: 'guild counter', at: [8.5, 3.4], on: [6, 2, 10, 3], use: counter('Guild Counter', [8.5, 4.5], 2) },
    { piece: 'guild long', at: [4, 7], on: [3, 5, 4, 8], use: look('Long Table', [5.6, 7], 2.1, 1.4, ['Eleven games at once, and one very careful sandwich.', 'Somebody has carved \u201cTAP RESPONSIBLY\u201d into the end of the bench.']) },
    { piece: 'guild long', at: [13, 7], on: [12, 5, 13, 8], use: look('Long Table', [11.4, 7], 2.1, 1.4, ['Round three. Nobody is breathing.', 'The scorecards are filled in with a ruler.']) },
    { piece: 'guild trophies', at: [2.5, 1.35], on: [1, 1, 3, 1], use: look('Trophies', [2.6, 2.6], 1.6, 2.4, ['\u201cBest Sportsmanship.\u201d It has been contested four times.', 'A very small cup, for second. A smaller one, for third.', 'One is engraved only \u201cDespite Everything.\u201d']) },
    { piece: 'guild bracket', at: [14.5, 1.2], on: [13, 1, 15, 1], use: look('Bracket', [14.5, 2.4], 1.6, 2.6, ['The names meet two by two, and then there is one. It\u2019s \u201cBYE\u201d again.', '\u201cSundays: tournament. Mondays: apologies.\u201d']) },
    slot('album', [12.5, 3.4], [12.5, 4.5]), slot('swag', [4.5, 3.4], [4.5, 4.5]), slot('packs', [1.6, 3.6], [2.6, 3.7], Math.PI / 2), slot('draft', [15.35, 4.1], [14.4, 4.2], -0.5), slot('cabinet', [15.4, 9.3], [14.4, 9.3], -0.5),
  ],
  lamps: [{ x: 4, y: 7, up: 2.4, strong: 8, far: 8 }, { x: 13, y: 7, up: 2.4, strong: 8, far: 8 }, { x: 8.5, y: 3.8, up: 2.4, strong: 5, far: 6, color: 0xffe2a0 }],
  seats: [at(2.6, 6.1, E), at(5.4, 6.1, W), at(5.4, 8, W), at(11.6, 6.1, E), at(14.4, 6.1, W), at(14.4, 8, W)], about: [{ x: 7.2, y: 6.2 }],
}
const arena: Layout = {
  size: [17, 11], shut: [[2, 1, 6, 2], [1, 3, 1, 3], [7, 2, 7, 3], [1, 1, 1, 2]], keeper: at(4.4, 2.3, S),
  furniture: [
    { piece: 'guild counter', at: [4.4, 3.4], on: [2, 3, 6, 3], use: counter('Guild Counter', [4.4, 4.5], 2) },
    { piece: 'guild cup', at: [9.5, 1.9], on: [9, 1, 10, 2], use: look('The Great Cup', [9.5, 3.5], 1.9, 3, ['Two hundred names around the foot, and room for one more.', 'It is full of dice. It has always been full of dice.', 'You can see yourself in it, slightly heroic.']) },
    { piece: 'guild ring', at: [13.4, 4.4], on: [12, 3, 14, 5], use: look('Feature Table', [11.4, 5.2], 2.4, 1.8, ['Velvet ropes, two chairs, and forty people who would each have blocked.', '\u201cQUIET. A combat step is in progress.\u201d']) },
    { piece: 'guild broad', at: [4, 7.4], on: [2, 7, 5, 7], use: look('Practice Table', [4, 8.4], 1.5, 1.4, ['Squires practice here. They mostly practice sighing.', 'A slate says \u201cDays since a misclick: 0.\u201d']) },
    { piece: 'guild broad', at: [12.8, 8.5], on: [11, 8, 14, 8], use: look('Practice Table', [12.8, 7.4], 1.5, 1.4, ['Four players and five opinions.', 'The bench has been worn into two polite hollows.']) },
    slot('draft', [7.9, 1.6], [7.9, 2.8]), slot('packs', [1.6, 5.4], [2.6, 5.4], Math.PI / 2), slot('album', [11.6, 1.7], [11.6, 2.8]), slot('swag', [15.3, 7.1], [14.4, 7.1], -Math.PI / 2), slot('cabinet', [1.6, 9.3], [2.6, 9.3], 0.5),
  ],
  lamps: [{ x: 4.4, y: 4, up: 2.2, strong: 6 }, { x: 13.4, y: 4.4, up: 2.8, strong: 14, color: 0xfff0c8 }, { x: 9.5, y: 3.4, up: 2.8, strong: 7, color: 0xffe2a0 }, { x: 6, y: 8, up: 2.4, strong: 6, far: 8 }],
  seats: [at(12.05, 4.4, E), at(14.75, 4.4, W), at(3, 6.6, S), at(5, 6.6, S), at(12, 7.6, S), at(13.7, 9.4, N)], about: [{ x: 10.7, y: 5.6 }],
}

// Blue: half under water. One goes round by the boards, the goods lie in boats, and there is an auction.
const pier: Layout = {
  size: [15, 12], shut: [[1, 4, 4, 7], [6, 4, 9, 7], [1, 1, 7, 1], [1, 2, 1, 3], [7, 2, 7, 2]], keeper: at(4.5, 2.2, S), hand: at(10.55, 1.95, S),
  furniture: [
    { piece: 'tide counter', at: [4.5, 3.1], on: [2, 2, 6, 3], use: counter('Boat Counter', [5.5, 4.4], 1.9) },
    { piece: 'tide block', at: [11.8, 2], on: [10, 1, 13, 2], use: stall('auction', 'Auction Block', 'Bid at', [11.8, 3.7], 2.1, 2.3) },
    { piece: 'tide bench', at: [11.9, 5.3], on: [11, 5, 12, 5] },
    { piece: 'tide tank', at: [8.6, 1.4], on: [8, 1, 9, 1], use: look('Fish Tank', [8.6, 2.6], 1.5, 2, ['One fish, looking disappointed in your curve.', 'A tiny castle, a tiny diver, and a tiny sign that says \u201cno fishing.\u201d']) },
    slot('packs', [13.4, 7.3], [12.4, 7.3], -Math.PI / 2), slot('draft', [13.3, 9.4], [12.3, 9.5], -0.6), slot('album', [1.7, 9.4], [2.7, 9.4], 0.5), slot('swag', [4.1, 9.5], [5.35, 9.5]), slot('cabinet', [9.6, 10.4], [9.6, 9.3]),
  ],
  lamps: [{ x: 4.5, y: 3.3, up: 2, strong: 10, color: 0xffc98a }, { x: 11.8, y: 2.8, up: 2.6, strong: 12, color: 0xfff0d0 }, { x: 7, y: 6, up: 0.4, strong: 7, color: 0x48d8ff, far: 7 }, { x: 11, y: 8.4, up: 2, strong: 6 }],
  seats: [at(11.4, 4.6, N), at(12.6, 4.6, N), at(13.3, 4.4, N), at(10.4, 4.5, N)], about: [{ x: 8.2, y: 9 }, { x: 5.5, y: 6.8 }],
}
const basin: Layout = {
  size: [15, 13], shut: [[4, 4, 10, 8], [1, 1, 1, 2]], keeper: at(6.35, 6.25, S), hand: at(2.3, 1.95, S),
  furniture: [
    { piece: 'tide gondola', at: [7.5, 6.4], on: [4, 4, 10, 8], use: { ...counter('Gondola', [7.5, 9.45], 3.3), tall: 1.9 } },
    { piece: 'tide block', at: [3.55, 2], on: [2, 1, 5, 2], use: stall('auction', 'Auction Block', 'Bid at', [3.5, 3.6], 2.1, 2.3) },
    { piece: 'tide great tank', at: [11, 1.6], on: [9, 1, 13, 1], use: look('Great Tank', [11, 2.9], 1.9, 2.8, ['The big fish looks at your hand. Then at you. Then it says no.', '\u201cCOUNTERSPELL. Do not tap glass. He taps back.\u201d']) },
    { piece: 'tide bench', at: [2.2, 5.6], on: [1, 5, 2, 5] },
    slot('swag', [13.4, 4.5], [12.4, 4.5], -Math.PI / 2), slot('packs', [13.4, 7.2], [12.4, 7.2], -Math.PI / 2), slot('album', [13.2, 10.4], [12.2, 10.4], -0.5), slot('draft', [1.7, 9.6], [2.7, 9.7], 0.6), slot('cabinet', [10.4, 11.4], [10.4, 10.3]),
  ],
  lamps: [{ x: 7.5, y: 6.4, up: 2.2, strong: 12, color: 0xffd090, far: 8 }, { x: 3.5, y: 2.8, up: 2.6, strong: 11, color: 0xfff0d0 }, { x: 11, y: 2.6, up: 1.4, strong: 11, color: 0x5ce0ff, far: 7 }, { x: 7.5, y: 6.4, up: -0.1, strong: 6, color: 0x3cc8ff, far: 6 }],
  seats: [at(2, 4.6, N), at(3.1, 4.4, N), at(1.6, 6.6, N)], about: [{ x: 12, y: 3.4 }, { x: 11.6, y: 9 }, { x: 4.4, y: 10.3 }],
}

// Black: a pawnshop in a cellar, too full of things.
const cellar: Layout = {
  size: [11, 9], shut: [[2, 1, 8, 1], [2, 2, 2, 2]], keeper: at(5.5, 2.15, S),
  furniture: [
    { piece: 'cellar cage', at: [5.5, 3.3], on: [3, 2, 7, 3], use: counter('Hatch', [5.5, 4.4], 1.8) },
    { piece: 'cellar coffin', at: [1.75, 4.1], on: [1, 3, 1, 4], use: look('Coffin', [2.8, 4.2], 1.6, 1.5, ['Rows of cards on black velvet, and a pillow. The pillow is dented.', 'A brass plate: \u201cHe asked to be kept near the uncommons.\u201d']) },
    { piece: 'cellar clocks', at: [9.3, 2.1], on: [8, 1, 9, 2], use: look('Unclaimed Things', [8.2, 3.6], 2, 2.4, ['Nine clocks, no two of which agree. One runs backward and is the only one that\u2019s right.', 'A tag on the violin: \u201cBack Thursday.\u201d It doesn\u2019t say which.', 'Somebody has pawned a leg. The tag says \u201cspare.\u201d']) },
    { piece: 'cellar tray', at: [8.8, 5.6], on: [8, 5, 9, 5], use: stall('tray', 'Doubtful Tray', 'Look through', [7.4, 5.7], 1.7, 1.5) },
    slot('album', [1.65, 6], [2.7, 6], 0.7), slot('packs', [1.6, 7.3], [2.6, 7.2], Math.PI / 2), slot('draft', [9.4, 7.3], [8.4, 7.2], -0.6), slot('swag', [9.4, 3.7], [8.4, 4.2], -Math.PI / 2), slot('cabinet', [3.5, 7.5], [4.6, 7.4], 0.4),
  ],
  lamps: [{ x: 5.5, y: 3.2, up: 1.7, strong: 7, color: 0xc8f0a0, far: 6 }, { x: 8.8, y: 5.4, up: 1.3, strong: 5, color: 0xffa860, far: 4 }, { x: 1.9, y: 4, up: 1.4, strong: 5, color: 0xb58cff, far: 4.5 }],
  seats: [], about: [{ x: 3.7, y: 6.2 }, { x: 7.1, y: 6.8 }],
}
const crypt: Layout = {
  size: [13, 10], shut: [[1, 1, 1, 6], [2, 1, 3, 2], [2, 6, 3, 6]], keeper: at(2.15, 4.4, E),
  furniture: [
    { piece: 'cellar cage', at: [3.3, 4.4], on: [2, 3, 3, 5], turn: Math.PI / 2, use: counter('Hatch', [4.5, 4.4], 1.8) },
    { piece: 'cellar shelves', at: [7.5, 1.35], on: [5, 1, 9, 1], use: look('Unclaimed Things', [7.4, 2.5], 1.9, 2.5, ['A jar of teeth, a jar of buttons. The labels have been swapped.', 'A crown, small. \u201cFormer king. Paid in full.\u201d', 'Something on the top shelf turns to follow you. It\u2019s a cat. It\u2019s probably a cat.']) },
    { piece: 'cellar coffin', at: [11.2, 5.9], on: [10, 5, 11, 6], use: look('Coffin', [9.4, 6], 2.2, 1.5, ['The lid is propped with a rulebook, the old edition.', 'All rares, all a little gray. So was he, the plate says.']) },
    { piece: 'cellar tray', at: [6.6, 5.4], on: [6, 5, 7, 5], use: stall('tray', 'Doubtful Tray', 'Look through', [6.6, 6.6], 1.6, 1.5) },
    { piece: 'cellar organ', at: [11.1, 1.9], on: [10, 1, 11, 2], use: look('Pipe Organ', [10.7, 3.5], 1.9, 3, ['You press a key. Somewhere below, somebody answers.', 'The sheet music is a decklist, played slowly.']) },
    slot('album', [4.4, 7.5], [5.4, 7.5]), slot('packs', [11.4, 3.7], [10.4, 3.9], -Math.PI / 2), slot('draft', [11.3, 8.2], [10.3, 8.2], -0.6), slot('swag', [1.7, 7.9], [2.7, 7.9], Math.PI / 2), slot('cabinet', [7.6, 8.4], [7.6, 7.4]),
  ],
  lamps: [{ x: 3.7, y: 4.4, up: 1.8, strong: 8, color: 0xc08aff, far: 6 }, { x: 6.6, y: 5.2, up: 1.4, strong: 6, color: 0xffa860, far: 5 }, { x: 11, y: 3, up: 1.8, strong: 7, color: 0x8cf0a0, far: 5.5 }, { x: 11, y: 6, up: 1.2, strong: 4, color: 0xb58cff, far: 4 }],
  seats: [], about: [{ x: 8.6, y: 3.6 }, { x: 8.9, y: 7.7 }, { x: 5.4, y: 3.2 }],
}

// Red: tables round a forge, and dice on an anvil.
const forge: Layout = {
  size: [15, 12], shut: [[4, 1, 10, 1], [4, 2, 4, 2], [10, 2, 10, 2]], keeper: at(7.5, 2.35, S),
  furniture: [
    { piece: 'forge counter', at: [7.5, 3.5], on: [5, 2, 9, 3], use: counter('Iron Counter', [7.5, 4.45], 1.9) },
    { piece: 'forge pit', at: [7.5, 7], on: [6, 6, 8, 7], use: look('Forge', [7.5, 8.6], 2.1, 1.7, ['It breathes in. It breathes out. Your eyebrows feel lighter.', 'A sign: \u201cNO SLEEVES WITHIN ONE ARM OF THE FIRE. THIS MEANS YOU, HASK.\u201d', 'Somebody is toasting bread on a sword.']) },
    { piece: 'forge anvil', at: [2.6, 2.4], on: [1, 1, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [2.7, 3.7], 1.9, 1.7) },
    { piece: 'forge table', at: [3, 6.6], on: [2, 6, 3, 7], use: look('Hot Table', [4.6, 6.6], 1.9, 1.3, ['The table is scorched in the shape of a hand.', 'They play so fast that the cards smoke. The cards do smoke.']) },
    { piece: 'forge table', at: [12, 6.6], on: [11, 6, 12, 7], use: look('Hot Table', [10.4, 6.6], 1.9, 1.3, ['\u201cAttack.\u201d \u201cAttack.\u201d \u201cAttack.\u201d It is still the first game.', 'One of the legs is a sword.']) },
    slot('packs', [13.3, 2.6], [12.3, 3], -Math.PI / 2), slot('album', [11.5, 2.5], [11.5, 3.6]), slot('draft', [13.3, 9.4], [12.3, 9.5], -0.6), slot('swag', [1.65, 9.3], [2.7, 9.4], Math.PI / 2), slot('cabinet', [11.4, 10.4], [11.4, 9.4]),
  ],
  lamps: [{ x: 7.5, y: 7, up: 1.3, strong: 15, color: 0xff9650, far: 9 }, { x: 7.5, y: 3, up: 1.9, strong: 7, color: 0xffc890, far: 5 }, { x: 2.6, y: 2.9, up: 2, strong: 7, color: 0xffc890, far: 5 }, { x: 12, y: 4.5, up: 2.2, strong: 6, color: 0xffc890, far: 6 }],
  seats: [at(1.6, 6.6, E), at(4.4, 6.1, W), at(10.6, 6.1, E), at(13.4, 6.6, W)], about: [{ x: 5.3, y: 9.2 }, { x: 10, y: 9 }],
}
const channel: Layout = {
  size: [15, 12], shut: [[1, 6, 3, 6], [5, 6, 9, 6], [11, 6, 13, 6], [8, 1, 13, 1], [8, 2, 8, 2], [13, 2, 13, 3]], keeper: at(10.9, 2.3, S),
  furniture: [
    { piece: 'forge counter', at: [10.9, 3.4], on: [9, 2, 12, 3], use: counter('Iron Counter', [10.9, 4.4], 1.8) },
    { piece: 'forge anvil', at: [3, 2.6], on: [2, 2, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [3, 3.8], 1.7, 1.7) },
    { piece: 'forge crane', at: [6.7, 1.7], on: [6, 1, 7, 1], use: look('Crucible', [6.6, 3], 1.8, 2.6, ['It pours whenever somebody says \u201cin response.\u201d', '\u201cSOUP\u201d has been chalked on the side. You hope it hasn\u2019t.']) },
    { piece: 'forge table', at: [3.2, 9], on: [2, 8, 3, 9], use: look('Hot Table', [4.8, 9], 1.9, 1.3, ['Two goblins, one deck. Nobody has pointed it out.', 'The dice have all been chewed.']) },
    { piece: 'forge table', at: [11.8, 9], on: [11, 8, 12, 9], use: look('Hot Table', [10.2, 9], 1.9, 1.3, ['The loser jumps the channel. The winner also jumps the channel.', 'A card has been nailed to the table to stop it being played again.']) },
    slot('packs', [1.6, 4.6], [2.6, 4.7], Math.PI / 2), slot('swag', [13.4, 5], [12.4, 5.1], -Math.PI / 2), slot('album', [6.4, 8.4], [6.4, 9.5]), slot('draft', [1.7, 1.6], [1.7, 2.9]), slot('cabinet', [5.4, 10.4], [5.4, 9.4]),
  ],
  lamps: [{ x: 3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 7.3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 11.8, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 10.9, y: 3.6, up: 2.2, strong: 8, color: 0xffd0a0 }, { x: 4.6, y: 3, up: 2.2, strong: 7, color: 0xffc890, far: 6 }, { x: 7.5, y: 9.4, up: 2.4, strong: 6, color: 0xffd0a0, far: 8 }],
  seats: [at(1.7, 9, E), at(4.7, 8.5, W), at(10.3, 8.5, E), at(13.3, 9, W)], about: [{ x: 7.8, y: 4.9 }, { x: 8.6, y: 9.6 }],
}

// Green: up a tree, where nothing is sold and everything is swapped.
const crown: Layout = {
  size: [13, 11], shut: [[1, 1, 3, 1], [9, 1, 11, 1], [1, 2, 2, 2], [10, 2, 11, 2], [1, 3, 1, 3], [11, 3, 11, 3], [1, 9, 2, 9], [10, 9, 11, 9], [1, 8, 1, 8], [11, 8, 11, 8], [4, 1, 8, 1], [4, 2, 4, 2]], keeper: at(6.5, 2.45, S),
  furniture: [
    { piece: 'tree counter', at: [6.5, 3.5], on: [4, 2, 8, 3], use: { ...counter('Swapping Branch', [6.5, 4.5], 2), verb: 'Swap at' } },
    { piece: 'tree stump', at: [3.2, 6.2], on: [2, 6, 3, 6], use: look('Stump', [3.2, 7.4], 1.6, 1.2, ['Nine hundred rings. Somebody has numbered them, and got lost at forty.', 'The mushroom next to it is the referee.']) },
    { piece: 'tree stump', at: [9.8, 6.4], on: [9, 6, 10, 6], use: look('Stump', [9.8, 7.6], 1.6, 1.2, ['A game between a hedgehog and a patient child. The hedgehog is ahead.', 'An acorn is standing in for a lost token.']) },
    { piece: 'tree nest', at: [9.7, 3.2], on: [9, 2, 9, 3], use: look('Nest', [9.4, 4.5], 1.6, 1.7, ['Three eggs and a Forest. All of them are being kept warm.', 'She has woven a common into it. It\u2019s holding the whole thing up.']) },
    slot('album', [3.3, 3.3], [3.4, 4.4], 0.4), slot('packs', [1.7, 4.6], [2.7, 4.7], Math.PI / 2), slot('swag', [11.35, 5], [10.4, 5.1], -Math.PI / 2), slot('draft', [11.3, 7.4], [10.6, 8.4], -0.7), slot('cabinet', [3.5, 9.4], [2.7, 8.4], 0.3),
  ],
  lamps: [{ x: 4.4, y: 4.6, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 8.8, y: 4.6, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 6.5, y: 8, up: 2, strong: 6, color: 0xd8ff8a, far: 7 }],
  seats: [at(1.95, 6.3, E), at(4.5, 6, W), at(8.5, 6.4, E), at(11, 6.2, W)], about: [{ x: 4.6, y: 8.6 }],
}
const twins: Layout = {
  size: [17, 11], shut: [[1, 1, 2, 1], [6, 1, 10, 6], [14, 1, 15, 1], [1, 9, 1, 9], [15, 9, 15, 9], [3, 1, 5, 2]], keeper: at(3.8, 2.5, S),
  furniture: [
    { piece: 'tree counter', at: [3.6, 3.6], on: [2, 3, 5, 3], use: { ...counter('Swapping Branch', [3.6, 4.6], 1.8), verb: 'Swap at' } },
    { piece: 'tree trunk', at: [8.5, 3.6], on: [6, 1, 10, 6], use: look('The Tree', [8.5, 7.6], 4.1, 2.6, ['There is a small door in it. It\u2019s ajar. Somebody closes it.', 'It creaks. You could swear it said \u201cnext.\u201d']) },
    { piece: 'tree stump', at: [12.4, 4], on: [12, 3, 13, 4], use: look('Stump', [11.6, 5.4], 1.8, 1.2, ['They have been on the same turn since autumn.', 'One of the players is a scarf on a branch. It\u2019s winning.']) },
    { piece: 'tree nest', at: [14.6, 2.7], on: [14, 2, 14, 2], use: look('Nest', [13.6, 2.6], 1.5, 1.7, ['A magpie\u2019s. It holds four dice, a spoon, and somebody\u2019s sideboard.', 'It looks at you. It looks at your deck box. It looks away.']) },
    { piece: 'tree hammock', at: [13, 7.6], on: [12, 7, 13, 7], use: look('Hammock', [12.4, 8.6], 1.6, 1.5, ['The occupant has passed the turn. All of the turns.', 'It sways. The whole shop sways. It\u2019s hard to say who started.']) },
    slot('packs', [1.6, 4.7], [2.6, 5], Math.PI / 2), slot('album', [2, 7.5], [3.35, 7.6], 0.6), slot('swag', [15.3, 5], [14.4, 5.2], -Math.PI / 2), slot('draft', [5.2, 7.9], [5.2, 8.9]), slot('cabinet', [14.4, 9.3], [13.4, 9.3], -0.4),
  ],
  lamps: [{ x: 3.6, y: 4.4, up: 2.2, strong: 8, color: 0xffe28a, far: 7 }, { x: 12.8, y: 4.6, up: 2.3, strong: 9, color: 0xffe28a, far: 7 }, { x: 8.5, y: 7.4, up: 2.4, strong: 8, color: 0xd8ff8a, far: 7 }],
  seats: [at(11.4, 3.6, E), at(14.3, 4.4, W)], about: [{ x: 6.6, y: 8.3 }, { x: 10.6, y: 8.8 }, { x: 4.4, y: 6 }],
}

// The land with no color: the store is a machine.
const wall: Layout = {
  size: [15, 10], shut: [], keeper: at(10.9, 3.7, S),
  furniture: [
    { piece: 'vend wall', at: [7.1, 1.6], on: [2, 1, 11, 1], use: { ...counter('The Machine', [6.5, 2.8], 1.9), verb: 'Use' } },
    { piece: 'vend booth', at: [12.6, 5.6], on: [12, 5, 13, 6], use: stall('grade', 'Grading Booth', 'Step up to', [11.2, 5.9], 1.9, 2.4) },
    { piece: 'vend mystery', at: [2.1, 5.4], on: [1, 5, 2, 5], use: stall('mystery', 'Mystery Slot', 'Try', [3.3, 5.6], 1.6, 2.3) },
    { piece: 'vend table', at: [7.2, 6.2], on: [6, 6, 7, 6], use: look('Steel Table', [7.2, 7.4], 1.6, 1.2, ['It is bolted to the floor. So are the chairs. So was a customer, briefly.', 'The table keeps the score. It has opinions about your score.']) },
    slot('packs', [1.6, 2.7], [2.6, 3.1], Math.PI / 2), slot('album', [1.7, 7.9], [2.7, 7.9], 0.5), slot('draft', [13.3, 8.2], [12.3, 8.2], -0.5), slot('swag', [10.2, 8.3], [10.2, 7.2], Math.PI), slot('cabinet', [4.5, 8.3], [5.6, 8.3], 0.4),
  ],
  lamps: [{ x: 6.5, y: 3, up: 2.2, strong: 12, color: 0xbfeaff, far: 9 }, { x: 12.6, y: 6, up: 1.6, strong: 7, color: 0x8affc0, far: 4.5 }, { x: 2.3, y: 6, up: 1.6, strong: 7, color: 0xff8ae0, far: 4.5 }],
  seats: [at(5.6, 6.3, E), at(8.8, 6.3, W)], about: [{ x: 4.6, y: 3.4 }, { x: 8.3, y: 4.4 }],
}
const globe: Layout = {
  size: [13, 12], shut: [], keeper: at(8.9, 5.9, S),
  furniture: [
    { piece: 'vend globe', at: [6.5, 4.4], on: [5, 3, 7, 5], use: { ...counter('The Globe', [6.5, 6.7], 2.6), verb: 'Use' } },
    { piece: 'vend booth', at: [2.1, 3.4], on: [1, 2, 2, 4], use: stall('grade', 'Grading Booth', 'Step up to', [3.5, 4], 1.9, 2.4) },
    { piece: 'vend mystery', at: [10.9, 3], on: [10, 2, 11, 3], use: stall('mystery', 'Mystery Slot', 'Try', [9.6, 3.6], 1.7, 2.3) },
    { piece: 'vend belt', at: [6.5, 1.5], on: [2, 1, 10, 1], use: look('Conveyor', [6.5, 2.5], 1.5, 1.6, ['Cards ride past. One of them waves. No, it\u2019s only bent.', 'It goes in at one end of the wall and out at the other. Nobody has seen the middle.']) },
    { piece: 'vend table', at: [3.2, 8], on: [2, 8, 3, 8], use: look('Steel Table', [3.2, 6.9], 1.6, 1.2, ['The chairs warm up when you sit. It\u2019s worse than when they don\u2019t.', '\u201cTHIS TABLE IS LISTENING,\u201d says the table.']) },
    slot('packs', [11.3, 6.2], [10.4, 6.2], -Math.PI / 2), slot('swag', [11.3, 8.4], [10.4, 8.4], -Math.PI / 2), slot('album', [9.2, 9.7], [8.3, 9.2], -0.4), slot('draft', [1.6, 6], [2.6, 6.2], 0.6), slot('cabinet', [2.5, 10.3], [3.6, 10.2], 0.4),
  ],
  lamps: [{ x: 6.5, y: 5.8, up: 2.6, strong: 13, color: 0xd8f4ff, far: 9 }, { x: 2.5, y: 4.2, up: 1.6, strong: 7, color: 0x8affc0, far: 4.5 }, { x: 10.5, y: 3.8, up: 1.6, strong: 7, color: 0xffd060, far: 4.5 }, { x: 6.5, y: 4.4, up: 3, strong: 6, color: 0xffa0d8, far: 5 }],
  seats: [at(1.7, 8.2, E), at(4.7, 8.2, W)], about: [{ x: 6, y: 9 }, { x: 4.5, y: 6.3 }],
}

/** The same room as in a mirror, for a land whose towns are few: with something else in the middle of it, if wanted. */
function mirrored(l: Layout, swap: (f: Furniture) => Furniture = f => f): Layout {
  const [w] = l.size, turned = (s: Spot): Spot => at(w - s.x, s.y, W - s.facing)
  return {
    ...l, keeper: turned(l.keeper), seats: l.seats.map(turned), about: l.about.map(({ x, y }) => ({ x: w - x, y })), lamps: l.lamps.map(o => ({ ...o, x: w - o.x })), shut: l.shut.map(([a, b, c, d]) => [w - 1 - c, b, w - 1 - a, d]),
    furniture: l.furniture.map(swap).map(f => ({ ...f, at: [w - f.at[0], f.at[1]], on: [w - 1 - f.on[2], f.on[1], w - 1 - f.on[0], f.on[3]], turn: f.turn && -f.turn, use: f.use && { ...f.use, from: [w - f.use.from[0], f.use.from[1]] } })),
  }
}

// The heath: a woolshop, with somebody asleep in the middle of it; or with what became of her last coat.
const fold: Layout = {
  size: [13, 11], shut: [[4, 1, 8, 2]], keeper: at(6.5, 2.35, S),
  furniture: [
    { piece: 'wool counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Woolly Counter', [6.5, 4.6], 2) },
    { piece: 'wool shelf', at: [6.5, 1.25], on: [4, 1, 8, 1] },
    { piece: 'wool sheep', at: [6.3, 6.9], on: [5, 6, 7, 7], use: look('Duchess', [6.5, 8.6], 2.3, 1.9, ['She is asleep. She has been asleep since the shop was built. They built it round her.', 'You lean on her. It\u2019s the best chair in the land.', 'She snores in threes. Regulars pass the turn on the third.', 'She opens one eye, sees your deck, and closes it again.'], 'Lean on Duchess') },
    { piece: 'wool loom', at: [10.9, 1.9], on: [10, 1, 11, 2], use: look('Loom', [10.8, 3.4], 1.7, 2.3, ['A card, six feet high, in wool. It\u2019s legal, but nobody can shuffle it.', 'The shuttle goes to and fro by itself. The draft does it. The other sort of draft.', 'The rules text has been unpicked four times. Errata.']) },
    { piece: 'wool basket', at: [1.7, 1.9], on: [1, 1, 2, 2], use: look('Basket of Wool', [3.4, 2.4], 2, 1.4, ['\u201cODD BALLS: ONE COPPER.\u201d It means the wool. It might mean the wool.', 'You pull at an end. Something at the bottom pulls back.']) },
    { piece: 'wool table', at: [2.9, 6.5], on: [2, 6, 3, 6], use: look('Table with a Cozy', [2.9, 7.7], 1.6, 1.2, ['The dice have little hats on. You can\u2019t read them, but they\u2019re warm.', 'A game in mittens. It takes four turns to draw a card.']) },
    { piece: 'wool table', at: [10.1, 6.5], on: [9, 6, 10, 6], use: look('Table with a Cozy', [10.1, 7.7], 1.6, 1.2, ['The cloth is a scarf. The scarf is longer than the table. It goes out by the window.', 'They sleeve in wool here. Double sleeving is a second scarf.']) },
    slot('packs', [1.6, 4.3], [2.6, 4.5], Math.PI / 2), slot('cabinet', [11.4, 4.4], [10.4, 4.7], -0.5), slot('album', [11.2, 8.8], [10.2, 8.8], -0.5),
  ],
  lamps: [{ x: 4, y: 4.6, up: 2.2, strong: 8, color: 0xffd0a0, far: 7 }, { x: 9, y: 4.6, up: 2.2, strong: 8, color: 0xffd0a0, far: 7 }, { x: 6.5, y: 8, up: 2.6, strong: 7, color: 0xf0c0ff, far: 8 }],
  seats: [at(1.45, 6.5, E), at(4.35, 6.5, W), at(8.65, 6.5, E), at(11.55, 6.5, W)], about: [{ x: 3.2, y: 4.7 }],
}
const ball: Furniture = { piece: 'wool ball', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Ball', [6.5, 8.6], 2.2, 2.9, ['All the wool of one sheep. She was a large sheep. She\u2019s fine. She\u2019s in the sea.', 'It turns, very slowly, and gets no smaller.', 'There is a deck somewhere in the middle. They will get to it by autumn.', 'You walk round it, looking for the end. So has everybody.']) }

// The flats: the dig, and whoever looks in at its window; or what they came upon the second time.
const dig: Layout = {
  size: [13, 11], shut: [[4, 1, 8, 2]], keeper: at(6.5, 2.35, S),
  furniture: [
    { piece: 'dig counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Crates', [6.5, 4.6], 2) },
    { piece: 'dig pit', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Dig', [6.5, 8.6], 2.3, 1.5, ['Every find is numbered. This one is number one. It has been number one for eleven years.', 'A card as long as a cart. The rules text is one word. Nobody will read it aloud.', '\u201cBRUSHES ONLY.\u201d Somebody has used a spoon.', 'They think it\u2019s a common. That\u2019s what worries them.']) },
    { piece: 'dig window', at: [10.9, 1.02], on: [10, 1, 11, 1], use: look('Window', [10.8, 2.6], 1.7, 2.4, ['The camel is called Upkeep. You have to pay him every turn.', 'He is eating a Forest. It\u2019s all right. He always is.', 'He looks at you as if you had asked for change.']) },
    { piece: 'dig shelf', at: [2.3, 1.35], on: [1, 1, 3, 1], use: look('Finds', [2.4, 2.6], 1.7, 2.2, ['\u201cJUG. JUG. SKULL. JUG. SKULL (JUG?)\u201d', 'Boxes of cards, by depth. The deep ones have different borders.']) },
    { piece: 'dig table', at: [2.9, 6.5], on: [2, 6, 3, 6], use: look('Bone Table', [2.9, 7.7], 1.6, 1.2, ['They blow the sand off after every draw. It\u2019s become a tell.', 'The table is a hip. Please don\u2019t ask whose.']) },
    { piece: 'dig table', at: [10.1, 6.5], on: [9, 6, 10, 6], use: look('Bone Table', [10.1, 7.7], 1.6, 1.2, ['There\u2019s sand in the graveyard. Well. There would be.', 'Turn nine, and nobody has a land. \u201cLook about you,\u201d says the other one.']) },
    slot('packs', [1.6, 4.2], [2.6, 4.4], Math.PI / 2), slot('cabinet', [11.4, 4.4], [10.4, 4.7], -0.5), slot('album', [11.2, 8.8], [10.2, 8.8], -0.5),
  ],
  lamps: [{ x: 6.5, y: 5.2, up: 2.8, strong: 10, color: 0xfff0c8, far: 9 }, { x: 2.6, y: 4, up: 2, strong: 6, color: 0xc8fff0, far: 6 }, { x: 10.6, y: 3.4, up: 2, strong: 7, color: 0xe0f4ff, far: 6 }],
  seats: [at(1.45, 6.5, E), at(4.35, 6.5, W), at(8.65, 6.5, E), at(11.55, 6.5, W)], about: [{ x: 3.4, y: 4.8 }],
}
const pool: Furniture = { piece: 'dig pool', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Pool', [6.5, 8.6], 2.3, 2.6, ['They were digging for cards. The water has never been forgiven.', 'The packs are hung in the palm to keep them from the frog. The frog has a stick.', 'The frog looks at you, and pulls its snorkel up. The audience is over.', '\u201cNO DIVING.\u201d It comes up to your ankle.']) }

// The works: a machine that sorts, and a train that is never late, as nobody has written down when it should come.
const sorter: Layout = {
  size: [15, 11], shut: [[5, 1, 9, 2]], keeper: at(7.5, 2.4, S),
  furniture: [
    { piece: 'cog counter', at: [7.5, 3.45], on: [5, 3, 9, 3], use: counter('Parcels Counter', [7.5, 4.6], 2) },
    { piece: 'cog sorter', at: [7.5, 6.6], on: [6, 6, 8, 7], use: look('Sorter', [7.5, 8.7], 2.6, 2.9, ['It puts each card with its color. For the gold ones it stops, and thinks, and hums.', 'It has never made a mistake. It once made a face.', 'You hold your hand out. It sorts your glove under red.', '\u201cDO NOT PUT IN: SANDWICHES. AGAIN.\u201d']) },
    { piece: 'cog drawers', at: [12.6, 1.55], on: [11, 1, 13, 1], use: look('Drawers', [12.4, 2.8], 1.7, 2.2, ['A drawer for every card there is, and one for the cards there aren\u2019t.', 'You open one. A small bell rings, somewhere, for somebody.']) },
    { piece: 'cog boiler', at: [1.95, 1.75], on: [1, 1, 2, 2], use: look('Boiler', [3.4, 2.4], 2, 2.6, ['The tea is on it. The needle says \u201ctea.\u201d', 'It says \u201cthup.\u201d Everybody waits. It says \u201cthup\u201d again. Everybody goes on.']) },
    { piece: 'cog table', at: [3, 6.6], on: [2, 6, 3, 6], use: look('Bolted Table', [3, 7.8], 1.6, 1.2, ['The table shuffles for you. It\u2019s only the sorter, going by underneath.', 'A game played by the whistle. Both of them are waiting for the whistle.']) },
    { piece: 'cog table', at: [12, 6.6], on: [11, 6, 12, 6], use: look('Bolted Table', [12, 7.8], 1.6, 1.2, ['Somebody has tapped a cogwheel for mana, and it turned.', '\u201cBest of three\u201d is stamped into the edge, and under it: \u201cOF SEVEN.\u201d']) },
    slot('packs', [1.6, 4.6], [2.6, 4.8], Math.PI / 2), slot('cabinet', [13.4, 4.4], [12.4, 4.7], -0.5), slot('album', [13.2, 8.9], [12.2, 8.9], -0.5),
  ],
  lamps: [{ x: 4.4, y: 4.4, up: 2.3, strong: 8, color: 0xffc070, far: 7 }, { x: 10.6, y: 4.4, up: 2.3, strong: 8, color: 0xffc070, far: 7 }, { x: 7.5, y: 7.6, up: 2.7, strong: 9, color: 0xffe0b0, far: 7 }],
  seats: [at(1.55, 6.6, E), at(4.45, 6.6, W), at(10.55, 6.6, E), at(13.45, 6.6, W)], about: [{ x: 4.6, y: 4.8 }],
}

/** By the land's number, each with its two ways. */
export const LAYOUTS: Record<number, [Layout, Layout]> = { 0: [hall, arena], 1: [pier, basin], 2: [cellar, crypt], 3: [forge, channel], 4: [crown, twins], 5: [fold, mirrored(fold, f => (f.piece === 'wool sheep' ? ball : f))], 6: [dig, mirrored(dig, f => (f.piece === 'dig pit' ? pool : f))], 7: [sorter, mirrored(sorter)], 8: [wall, globe] }
