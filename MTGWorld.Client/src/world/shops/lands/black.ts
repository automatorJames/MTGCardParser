import { duel, lamp, nook } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// Black: a pawnshop in a cellar, too full of things, each with somebody's tag still on it. Moulder has his cage in the middle and nine clocks;
// his widowers have theirs in the corner, with the shelves, the organ and somebody who is probably a cat. Upstairs, under the roof, the
// former owners are asked about their cards, by the light of a ball of glass.

const { E, S } = FACING
const GREEN = 0xc8f0a0, VIOLET = 0xb58cff, TALLOW = 0xffa860

const coffin = (x: number, y: number, on: [number, number, number, number], from: [number, number]) => ({ piece: 'cellar coffin', at: [x, y] as [number, number], on, use: look('Coffin', from, 1.8, 1.5, ['Rows of cards on black velvet, and a pillow. The pillow is dented.', 'A brass plate: \u201cHe asked to be kept near the uncommons.\u201d', 'The lid is propped with a rulebook, the old edition.']) })

function vault(t: Town, up: boolean): Room {
  const cabinet = up ? [] : [slot('cabinet', [13.3, 8.4], [12.4, 8.4], -0.5)]
  return t.way === 0 ? {
    name: 'vault', size: [15, 10], keeper: at(6.5, 2.15, S), shut: [[3, 1, 9, 1], [3, 2, 3, 2]],
    furniture: [
      { piece: 'cellar cage', at: [6.5, 3.3], on: [4, 2, 8, 3], use: counter('Hatch', [6.5, 4.4], 1.8) },
      { piece: 'cellar tray', at: [10.6, 5.6], on: [10, 5, 11, 5], use: stall('tray', 'Doubtful Tray', 'Look through', [9.2, 5.7], 1.7, 1.5) },
      { piece: 'cellar clocks', at: [11.5, 2.1], on: [10, 1, 11, 2], use: look('Unclaimed Things', [10.6, 3.6], 1.9, 2.4, ['Nine clocks, no two of which agree. One runs backward and is the only one that\u2019s right.', 'A tag on the violin: \u201cBack Thursday.\u201d It doesn\u2019t say which.', 'Somebody has pawned a leg. The tag says \u201cspare.\u201d']) },
      coffin(1.75, 4, [1, 3, 1, 4], [2.8, 4.2]),
      slot('album', [9.6, 3.6], [9.6, 4.6], 0.2), slot('packs', [13.4, 3.5], [12.4, 3.7], -Math.PI / 2), slot('precons', [13.4, 5.2], [12.4, 5.2], -Math.PI / 2), slot('swag', [1.6, 8.3], [2.6, 8.2], Math.PI / 2), ...cabinet,
    ],
    nooks: [nook(1, 1, 2, 1, 'wares', 'wall'), nook(3, 6, 4, 2, 'museum', 'odd', 'pet')], about: [{ x: 5, y: 5 }, { x: 8.6, y: 7.2 }],
    lamps: [lamp(6.5, 3.2, 1.7, 7, GREEN, 6), lamp(10.6, 5.4, 1.3, 6, TALLOW, 5), lamp(2.2, 4, 1.4, 6, VIOLET, 5), lamp(5, 7, 1.7, 5, TALLOW, 6), lamp(12.4, 3, 1.8, 5, TALLOW, 5)],
  } : {
    name: 'vault', size: [15, 10], keeper: at(2.15, 3.4, E), shut: [[1, 1, 1, 5], [2, 1, 3, 1], [2, 5, 3, 5]],
    furniture: [
      { piece: 'cellar cage', at: [3.3, 3.4], on: [2, 2, 3, 4], turn: Math.PI / 2, use: counter('Hatch', [4.5, 3.4], 1.8) },
      { piece: 'cellar tray', at: [6.9, 5.4], on: [6, 5, 7, 5], use: stall('tray', 'Doubtful Tray', 'Look through', [6.9, 6.6], 1.6, 1.5) },
      { piece: 'cellar shelves', at: [7.5, 1.35], on: [5, 1, 9, 1], use: look('Unclaimed Things', [7.4, 2.5], 1.9, 2.5, ['A jar of teeth, a jar of buttons. The labels have been swapped.', 'A crown, small. \u201cFormer king. Paid in full.\u201d', 'Something on the top shelf turns to follow you. It\u2019s a cat. It\u2019s probably a cat.']) },
      { piece: 'cellar organ', at: [11.1, 1.9], on: [10, 1, 11, 2], use: look('Pipe Organ', [10.7, 3.5], 1.9, 3, ['You press a key. Somewhere below, somebody answers.', 'The sheet music is a decklist, played slowly.']) },
      coffin(10.6, 5.7, [10, 5, 10, 6], [9.4, 6]),
      slot('album', [8.8, 3.7], [8.8, 4.8], 0.2), slot('packs', [13.4, 3.5], [12.4, 3.7], -Math.PI / 2), slot('precons', [13.4, 5.2], [12.4, 5.2], -Math.PI / 2), slot('swag', [13.4, 1.7], [12.4, 2.4], -Math.PI / 2), ...cabinet,
    ],
    nooks: [nook(2, 7, 4, 1, 'odd', 'pet', 'museum')], about: [{ x: 5.6, y: 3.2 }, { x: 8.6, y: 7.6 }],
    lamps: [lamp(3.7, 3.4, 1.8, 8, 0xc08aff, 6), lamp(6.9, 5.2, 1.4, 6, TALLOW, 5), lamp(11, 3, 1.8, 7, 0x8cf0a0, 5.5), lamp(10.6, 5.8, 1.2, 5, VIOLET, 5), lamp(4, 7, 1.7, 5, TALLOW, 6)],
  }
}

/** Where they play for their own cards, for once: two tables under low lamps. */
function parlor(_: Town, up: boolean): Room {
  const one = duel(4, 5.5, 0), two = duel(4, 7.5, 1)
  return {
    name: 'parlor', look: 'parlor', size: [9, 10],
    furniture: [one.table, two.table, slot('tourney', up ? [3.7, 1.6] : [5.7, 1.6], up ? [3.7, 2.7] : [5.7, 2.7]), slot('draft', up ? [1.6, 3.4] : [7.4, 3.6], up ? [2.6, 3.5] : [6.4, 3.8], up ? 0.6 : -0.6)],
    marshal: up ? at(2.4, 2.4, S) : at(4.4, 2.6, S), chairs: [...one.chairs, ...two.chairs], nooks: up ? [] : [nook(1, 1, 3, 1, 'wall', 'wares')], about: [{ x: 6.4, y: 4.9 }],
    lamps: [lamp(4, 5.4, 1.7, 7, TALLOW, 6), lamp(4, 7.5, 1.7, 6, GREEN, 6), lamp(3.4, 2.4, 1.8, 5, VIOLET, 5)],
  }
}

const THIRD = [
  (): Room => ({ // The ossuary: whatever nobody came back for in time.
    name: 'ossuary', look: 'crypt', size: [9, 10], furniture: [coffin(1.75, 4.1, [1, 3, 1, 4], [2.8, 4.2])], about: [{ x: 4.4, y: 2.9 }],
    nooks: [nook(1, 1, 3, 1, 'museum'), nook(5, 1, 2, 1, 'museum', 'wares'), nook(3, 5, 3, 1, 'museum'), nook(1, 7, 4, 1, 'odd', 'museum', 'pet')], lamps: [lamp(2.6, 2.6, 1.8, 9, VIOLET, 6), lamp(4.6, 5.6, 1.8, 10, GREEN, 7), lamp(3, 8, 1.6, 5, TALLOW, 5)],
  }),
  (): Room => ({ // The widower's sitting room, with somebody else's furniture.
    name: 'sitting', look: 'parlor', size: [9, 10], furniture: [], about: [{ x: 6.4, y: 3.2 }, { x: 5.6, y: 7.4 }],
    nooks: [nook(1, 1, 2, 1, 'snack', 'wares'), nook(4, 1, 3, 1, 'museum', 'wares'), nook(1, 3, 3, 2, 'cozy'), nook(5, 4, 2, 2, 'cozy', 'pet'), nook(1, 7, 4, 1, 'pet', 'odd')], lamps: [lamp(2.6, 4, 1.7, 8, TALLOW, 6), lamp(5.8, 3.6, 1.7, 6, 0xffb890, 6)],
  }),
  (): Room => ({ // Under the arches the children have been left as well. Nobody has the tag.
    name: 'arches', look: 'crypt', size: [9, 10], furniture: [], about: [{ x: 6.6, y: 2.8 }, { x: 5.8, y: 8 }],
    nooks: [nook(1, 1, 3, 1, 'wares', 'wall'), nook(5, 1, 2, 1, 'wares', 'pet'), nook(1, 3, 5, 4, 'game'), nook(1, 7, 4, 1, 'odd', 'pet')], lamps: [lamp(3.4, 4.2, 2, 13, TALLOW, 8), lamp(5.4, 7.2, 1.8, 7, GREEN, 6), lamp(6, 2.2, 1.8, 5, VIOLET, 5)],
  }),
]

const attic = (t: Town, wide: 15 | 23): Room => ({
  name: 'attic', look: 'attic', size: [wide, 8],
  furniture: [
    { piece: 'odd seance', at: [7.5, 4.3], on: [6, 3, 8, 4], use: look('Former Owners', [7.5, 5.8], 2.1, 2.1, ['A round table where former owners are asked about their cards. Mostly they ask for them back.', 'A card is floating over the crystal ball. It\u2019s somebody\u2019s, and somebody knows it.', 'Three knocks mean yes. Four mean that the neighbors want to sleep.']) },
    slot('cabinet', [9.6, 1.6], [9.6, 2.7]),
    ...(t.way === 0
      ? [{ piece: 'cellar organ', at: [3.2, 1.9] as [number, number], on: [2, 1, 3, 2] as [number, number, number, number], use: look('Pipe Organ', [3.2, 3.5], 1.9, 3, ['You press a key. Somewhere below, somebody answers.', 'The sheet music is a decklist, played slowly.']) }]
      : [{ piece: 'cellar clocks', at: [3.3, 2.1] as [number, number], on: [2, 1, 3, 2] as [number, number, number, number], use: look('Pawned Clocks', [3.2, 3.6], 2, 2.4, ['Nine clocks, no two of which agree. At thirteen they all strike together.', 'Somebody has pawned a leg. The tag says \u201cspare.\u201d']) }]),
  ],
  about: [{ x: 5.2, y: 4.4 }, { x: 10.2, y: 4.8 }],
  nooks: [nook(11, 1, 3, 1, 'wares', 'museum'), nook(5, 1, 2, 1, 'wares', 'wall'), nook(10, 3, 3, 1, 'museum', 'odd'), ...(wide === 23 ? [nook(15, 1, 3, 1, 'museum', 'wares'), nook(19, 1, 3, 1, 'museum', 'wares'), nook(16, 3, 5, 3, 'game', 'cozy')] : [])],
  lamps: [lamp(7.5, 4.2, 1.5, 10, 0x9fd8ff, 7), lamp(3, 3, 1.8, 6, TALLOW, 6), lamp(12, 2.8, 1.8, 7, VIOLET, 6), ...(wide === 23 ? [lamp(18.5, 3.6, 1.9, 8, TALLOW, 7)] : [])],
})
/** The strongroom, for what even Moulder locks up. The children can open it. */
const strongroom = (loud: boolean): Room => ({
  name: 'strongroom', look: 'crypt', size: [9, 8], furniture: [loud ? coffin(6.75, 3.6, [6, 3, 6, 3], [5.6, 3.7]) : coffin(5.75, 3.6, [5, 3, 5, 3], [4.6, 3.7])], about: [loud ? { x: 5.5, y: 5.4 } : { x: 3.4, y: 3 }],
  nooks: [nook(1, 1, 3, 1, 'museum'), nook(5, 1, 2, 1, 'museum', 'wares'), loud ? nook(1, 3, 4, 3, 'game') : nook(1, 4, 3, 1, 'museum', 'odd')], lamps: [lamp(3, 2.8, 1.8, 10, GREEN, 7), lamp(5.8, 4, 1.6, 7, VIOLET, 5)],
})

export const black: Land = (t: Town): House => {
  const up = t.splendor > 1, long = t.luck(13) < 0.5
  if (!up) return { ground: t.splendor ? [(childish(t) && t.luck(14) < 0.5 ? THIRD[2] : t.among(12, THIRD))(), vault(t, false), parlor(t, false)] : [vault(t, false), parlor(t, false)] }
  return { ground: [vault(t, true), parlor(t, true)], upper: t.splendor === 3 ? [strongroom(childish(t)), attic(t, 15)] : [attic(t, long ? 23 : 15)], over: t.splendor === 3 || long ? 0 : 8, stairs: 20 }
}
