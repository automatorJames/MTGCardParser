import { around, type Style } from '../common.ts'
import { at, FACING, type Land, type Room } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The flats: the dig, and whoever looks in at its window; or what they came upon the second time.
// The room with the counter is told here, once for each of the two families; what is about it are the rooms that any land may have (shops/common.ts).

const { E, S, W } = FACING
const style: Style = { light: 0xfff0c8, glow: 0xc8fff0, table: [{ piece: 'dig table', sits: 1.45, name: 'Bone Table', lines: ['The table is made from a giant bone.'] }, { piece: 'dig table', sits: 1.45, name: 'Bone Table', lines: ['The players blow the sand off their cards after every turn.'] }] }

const dig: Room = {
  name: 'counter',
  size: [13, 11], shut: [[4, 1, 8, 2]], cabinet: [[11.4, 4.4], [10.4, 4.7], -0.5], keeper: at(6.5, 2.35, S),
  furniture: [
    { piece: 'dig counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Crates', [6.5, 4.6], 2) },
    { piece: 'dig pit', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Dig', [6.5, 8.6], 2.3, 1.5, ['They\u2019re digging up a card as big as a cart. Only one corner is showing.', 'A sign says \u201cBRUSHES ONLY.\u201d Somebody has left a spoon here.', 'The buried card is very old. Nobody knows yet which one it is.', 'A little flag says \u201cFIND NUMBER ONE.\u201d']) },
    { piece: 'dig window', at: [10.9, 1.02], on: [10, 1, 11, 1], use: look('Window', [10.8, 2.6], 1.7, 2.4, ['A camel is looking in through the window. His name is Upkeep.', 'The camel at the window is chewing on somebody\u2019s Forest card.', 'The camel watches you count your coins.']) },
    { piece: 'dig shelf', at: [2.3, 1.35], on: [1, 1, 3, 1], use: look('Finds', [2.4, 2.6], 1.7, 2.2, ['Old things from the dig, each with a label: \u201cJUG. JUG. SKULL. JUG.\u201d', 'Boxes of cards, sorted by how deep they were buried.']) },
    { piece: 'dig table', at: [2.9, 6.5], on: [2, 6, 3, 6], use: look('Bone Table', [2.9, 7.7], 1.6, 1.2, ['The table is made from a giant bone.']) },
    { piece: 'dig table', at: [10.1, 6.5], on: [9, 6, 10, 6], use: look('Bone Table', [10.1, 7.7], 1.6, 1.2, ['The players blow the sand off their cards after every turn.']) },
    slot('packs', [1.6, 4.2], [2.6, 4.4], Math.PI / 2), slot('swag', [1.6, 5.4], [2.6, 5.4], Math.PI / 2), slot('album', [11.3, 9.3], [10.2, 9.2], -0.5), slot('precons', [1.6, 9.3], [2.6, 9.2], Math.PI / 2),
  ],
  lamps: [{ x: 6.5, y: 5.2, up: 2.8, strong: 10, color: 0xfff0c8, far: 9 }, { x: 2.6, y: 4, up: 2, strong: 6, color: 0xc8fff0, far: 6 }, { x: 10.6, y: 3.4, up: 2, strong: 7, color: 0xe0f4ff, far: 6 }],
  seats: [at(1.45, 6.5, E), at(4.35, 6.5, W), at(8.65, 6.5, E), at(11.55, 6.5, W)], about: [{ x: 3.4, y: 4.8 }],
}
const pool = { piece: 'dig pool', at: [6.5, 6.9] as [number, number], on: [5, 6, 7, 7] as [number, number, number, number], use: look('Pool', [6.5, 8.6], 2.3, 2.6, ['They dug here for cards, and found water instead.', 'A frog lives in the pool. It has a tiny snorkel.', 'Card packs hang from the palm tree, where the frog can\u2019t reach them.', 'A sign says \u201cNO DIVING.\u201d The water comes up to your ankle.']) }

const spring: Room = { ...dig, furniture: dig.furniture.map(f => (f.piece === 'dig pit' ? pool : f)) }

export const flats: Land = t => around(t, t.way ? spring : dig, style)
