import { duel, lamp, nook } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// White: a guild hall. Long tables, banners and trophies, everything square to the wall and dusted. The Pennants' halls have the bracket on
// the wall and tables for everybody; the Goldhelms' have the great cup, which has never been taken home. Upstairs the champions sit.

const { E, S, W, N } = FACING
const LIGHT = 0xffe2a0

/** The hall with the counter, fifteen by ten: by the Pennants with the bracket, by the Goldhelms with the cup. */
function hall(t: Town, up: boolean): Room {
  const cup = t.way === 1
  return {
    name: 'hall', size: [15, 10], keeper: at(6.5, 2.3, S), shut: [[4, 1, 8, 1]],
    furniture: [
      { piece: 'guild counter', at: [6.5, 3.4], on: [4, 2, 8, 3], use: counter('Guild Counter', [6.5, 4.5], 2) },
      cup
        ? { piece: 'guild cup', at: [11.6, 2], on: [11, 1, 12, 2], use: look('The Great Cup', [11.6, 3.6], 1.9, 3, ['Two hundred names around the foot, and room for one more.', 'It is full of dice. It has always been full of dice.', 'You can see yourself in it, slightly heroic.']) }
        : { piece: 'guild bracket', at: [11.5, 1.2], on: [10, 1, 12, 1], use: look('Bracket', [11.5, 2.4], 1.6, 2.6, ['The names meet two by two, and then there is one. It\u2019s \u201cBYE\u201d again.', '\u201cSundays: tournament. Mondays: apologies.\u201d']) },
      { piece: 'guild broad', at: [5, 6.5], on: [3, 6, 6, 6], use: look('Practice Table', [5, 7.6], 1.5, 1.4, cup ? ['Squires practice here. They mostly practice sighing.', 'A slate says \u201cDays since a misclick: 0.\u201d'] : ['Four players and five opinions.', 'The bench has been worn into two polite hollows.']) },
      slot('album', [9.6, 3.4], [9.6, 4.5]), slot('packs', [13.4, 3.5], [12.4, 3.7], -Math.PI / 2), slot('precons', [13.4, 5.3], [12.4, 5.3], -Math.PI / 2), slot('swag', [1.6, 5.4], [2.6, 5.3], Math.PI / 2),
      ...(up ? [] : [slot('cabinet', [13.3, 8.4], [12.4, 8.4], -0.5)]),
    ],
    nooks: [...(up ? [] : [nook(1, 1, 3, 1, 'wares', 'snack', 'museum')]), nook(8, 6, 2, 2, 'cozy', 'odd', 'pet')],
    seats: [at(4.1, 5.7, S), at(4.1, 7.35, N), at(6, 5.7, S), at(6, 7.35, N)], about: [{ x: 10.8, y: 4.6 }],
    lamps: [lamp(6.5, 3.9, 2.3, 7, LIGHT), lamp(5, 6.6, 2.4, 7, 0xffd890, 8), lamp(11.5, 3.6, 2.6, 8, 0xfff0c8, 8)],
  }
}

/** The players' hall, nine by ten: a long table with the four at it, or two short ones. */
function tables(t: Town, up: boolean): Room {
  const long = t.luck(11) < 0.55, one = duel(4, 5.5, 0), two = duel(4, 7.5, 1)
  return {
    name: 'tables', look: 'play', size: [9, 10],
    furniture: [
      ...(long
        ? [{ piece: 'guild long', at: [4, 6] as [number, number], on: [3, 4, 4, 7] as [number, number, number, number], use: look('Long Table', [5.9, 7.6], 2.65, 1.4, ['Eleven games at once, and one very careful sandwich.', 'Somebody has carved \u201cTAP RESPONSIBLY\u201d into the end of the bench.', 'The scorecards are filled in with a ruler.']) }]
        : [one.table, two.table]),
      slot('tourney', up ? [3.7, 1.6] : [5.7, 1.6], up ? [3.7, 2.7] : [5.7, 2.7]), slot('draft', up ? [1.6, 3.4] : [7.4, 3.6], up ? [2.6, 3.5] : [6.4, 3.8], up ? 0.6 : -0.6),
    ],
    marshal: up ? at(2.4, 2.4, S) : at(4.4, 2.6, S), chairs: long ? [at(2.6, 5, E), at(5.4, 5, W), at(2.6, 6.8, E), at(5.4, 6.8, W)] : [...one.chairs, ...two.chairs],
    nooks: up ? [] : [nook(1, 1, 3, 1, 'wall', 'wares')], about: up ? [] : [{ x: 2.2, y: 3.4 }],
    lamps: [lamp(4, 6, 2.4, 9, LIGHT, 8), lamp(3.6, 2.6, 2.4, 6, LIGHT, 6)],
  }
}

/** The room on the other side of the hall: the refectory, the scriptorium, or the page's room, where the noise is. */
const THIRD = [
  (): Room => ({
    name: 'refectory', look: 'play', size: [9, 10],
    furniture: [{ piece: 'guild broad', at: [4, 5.5], on: [2, 5, 5, 5], use: look('Dinner Table', [4, 6.6], 1.5, 1.4, ['Soup at noon, and an apology for the soup at one.', 'Everybody sits with their deck on the left and their spoon on the right. It was voted on.']) }],
    seats: [at(3.1, 4.7, S), at(3.1, 6.35, N), at(4.9, 4.7, S)], about: [{ x: 5.8, y: 2.8 }], nooks: [nook(1, 1, 3, 1, 'snack'), nook(5, 1, 2, 1, 'wall', 'snack'), nook(1, 7, 4, 1, 'pet', 'odd', 'museum')],
    lamps: [lamp(4, 5.4, 2.4, 9, LIGHT, 8), lamp(2.5, 2.4, 2, 6, 0xffc070, 5)],
  }),
  (): Room => ({
    name: 'scriptorium', look: 'quiet', size: [9, 10], furniture: [], about: [{ x: 6, y: 3 }, { x: 4.4, y: 6.4 }],
    nooks: [nook(1, 1, 3, 1, 'museum'), nook(5, 1, 2, 1, 'wares'), nook(1, 3, 4, 3, 'odd'), nook(5, 4, 2, 2, 'museum', 'cozy'), nook(1, 7, 4, 1, 'museum', 'wares')], lamps: [lamp(3, 3.4, 2.1, 8, LIGHT, 7), lamp(5.6, 6, 2.2, 7, 0xfff0c8, 7)],
  }),
  (): Room => ({
    name: 'pages', look: 'play', size: [9, 10], furniture: [], about: [{ x: 6.4, y: 3.2 }, { x: 5.6, y: 7.6 }],
    nooks: [nook(1, 1, 3, 1, 'wares'), nook(5, 1, 2, 1, 'pet', 'wall'), nook(1, 3, 5, 4, 'game'), nook(1, 7, 4, 1, 'odd', 'pet')], lamps: [lamp(3.6, 4.4, 2.4, 9, LIGHT, 8), lamp(5.4, 7, 2.2, 6, 0xffd890, 7)],
  }),
]

/** Upstairs, where the champions sit: a table on a dais with ropes about it, and what they have won. */
const champions = (wide: 15 | 23): Room => ({
  name: 'champions', look: 'high', size: [wide, 8],
  furniture: [
    { piece: 'guild ring', at: [7.5, 4.4], on: [6, 3, 8, 5], use: look('Champions\u2019 Table', [5.4, 5.2], 2.4, 1.8, ['Velvet ropes, two chairs, and forty people who would each have blocked.', '\u201cQUIET. A combat step is in progress.\u201d']) },
    { piece: 'guild trophies', at: [3.5, 1.35], on: [2, 1, 4, 1], use: look('Trophies', [3.5, 2.6], 1.6, 2.4, ['\u201cBest Sportsmanship.\u201d It has been contested four times.', 'A very small cup, for second. A smaller one, for third.', 'One is engraved only \u201cDespite Everything.\u201d']) },
    slot('cabinet', [9.6, 1.6], [9.6, 2.7]),
  ],
  seats: [at(6.15, 4.4, E), at(8.85, 4.4, W)], about: [{ x: 10.6, y: 5 }, { x: 4.6, y: 3.4 }],
  nooks: [nook(11, 1, 3, 1, 'museum'), nook(2, 3, 3, 3, 'cozy', 'museum'), nook(10, 3, 3, 2, 'museum', 'cozy'), ...(wide === 23 ? [nook(15, 1, 3, 1, 'museum', 'wares'), nook(19, 1, 3, 1, 'museum', 'wares'), nook(16, 3, 5, 3, 'game', 'odd')] : [])],
  lamps: [lamp(7.5, 4.4, 2.8, 14, 0xfff0c8, 9), lamp(3, 2.8, 2.4, 7, LIGHT), lamp(12, 2.8, 2.4, 7, LIGHT), ...(wide === 23 ? [lamp(18.5, 3.6, 2.4, 9, LIGHT, 8)] : [])],
})
/** Beside it in the grandest halls, what the guild has kept; and the children, where there are any, who have been told not to touch it. */
const treasury = (loud: boolean): Room => ({
  name: 'treasury', look: 'quiet', size: [9, 8], furniture: [{ piece: 'guild bracket', at: [5.5, 1.2], on: [4, 1, 6, 1], use: look('The First Bracket', [5.5, 2.4], 1.6, 2.6, ['The bracket of the first tournament ever held here. Two people came, and one was the judge.', 'The winner\u2019s name has been polished so often that it\u2019s gone.']) }],
  nooks: [nook(1, 1, 2, 1, 'museum', 'wares'), ...(loud ? [nook(1, 3, 4, 3, 'game')] : [nook(2, 3, 3, 1, 'museum'), nook(2, 5, 3, 1, 'museum', 'odd')]), nook(6, 3, 1, 1, 'museum', 'pet')], about: [{ x: 5.6, y: 3.4 }], lamps: [lamp(3, 2.8, 2.3, 8, LIGHT, 7), lamp(5.4, 4.6, 2.3, 6, 0xfff0c8, 6)],
})

export const white: Land = (t: Town): House => {
  const up = t.splendor > 1
  if (!up) return { ground: t.splendor ? [(childish(t) && t.luck(14) < 0.5 ? THIRD[2] : t.among(12, THIRD))(), hall(t, false), tables(t, false)] : [hall(t, false), tables(t, false)] }
  // The stairs go up along the eastern wall of the players' hall.
  return { ground: [hall(t, true), tables(t, true)], upper: t.splendor === 3 ? [treasury(childish(t)), champions(15)] : [champions(t.luck(13) < 0.5 ? 23 : 15)], over: t.splendor === 3 || t.luck(13) < 0.5 ? 0 : 8, stairs: 20 }
}
