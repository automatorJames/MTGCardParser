import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// Blue: half under water. One goes round by the boards, the goods lie in boats, and there is an auction. The Brackwaters have a pier, a galley
// and what the divers bring up, and upstairs the stern of a ship; the gondoliers sell from a gondola, play on boats turned over, and have the
// lamp of a lighthouse. An octopus lives with some of either.

const { E, S, W, N } = FACING
const WARM = 0xffc98a, SEA = 0x48d8ff, PALE = 0xfff0d0
type Tiles = [number, number, number, number]
/** One of the land's own pieces (art/stores/odds/blue.ts): where its middle is, its tiles, from where it is looked at, and what there is to be read. */
const thing = (key: string, name: string, middle: [number, number], on: Tiles, from: [number, number], reach: number, tall: number, lines: string[]) => ({ piece: `odd tide ${key}`, at: middle, on, use: look(name, from, reach, tall, lines) })
/** One that stands against the wall behind, so many tiles wide, from this column on. */
const wall = (key: string, name: string, x: number, wide: number, tall: number, lines: string[]) => thing(key, name, [x + wide / 2, 1.4], [x, 1, x + wide - 1, 1], [x + wide / 2, 2.6], 1.5, tall, lines)

const octopus = (x: number) => thing('octopus', 'The Octopus', [x + 2, 2], [x, 1, x + 3, 2], [x + 2, 3.5], 1.8, 2.6, ['An octopus who plays four games at once, all against himself. He\u2019s winning.', 'The octopus goes red all over when he draws a good card. Watch for it.', '\u201cOCTOPUS 212, YOU 0.\u201d He has only ever asked for one thing: eight sleeves.'])
const clock = (x: number) => wall('clock', 'Tide Clock', x, 2, 2.6, ['The tide clock shows when the water will be high. At \u201cHIGH,\u201d everybody lifts their deck.', 'It\u2019s a quarter past low. The little boat goes up and down with the tide.', 'The tide clock is never wrong. The sea has been late twice.'])
const maiden = (x: number) => wall('maiden', 'Figurehead', x, 2, 2.7, ['Margaret was the figurehead of a ship. She has held the same four cards since it sank.', 'The gull on Margaret\u2019s head looks at your cards, and then away. It\u2019s telling her.', 'Somebody has asked Margaret whether she\u2019ll block. They\u2019re still waiting.'])
const hoard = (x: number) => wall('hoard', 'Treasure Chest', x, 2, 1.5, ['A treasure chest from the bottom of the bay. It was full of dice. The pirates must have been waiting for a fourth player.', 'A crab lives in the treasure. It holds up one card, and it won\u2019t swap.', 'The cup in the chest says \u201cSECOND PLACE.\u201d No wonder they buried it.'])
const diver = (x: number) => wall('diver', 'Diving Suit', x, 1, 1.9, ['A diving suit with three cards in its gloves. The one who plays them is the goldfish.', 'The goldfish in the helmet looks at you. You\u2019d say that it has two Islands open.'])
const jelly = (x: number, y = 1.5) => thing('jelly', 'Jellyfish', [x + 0.5, y], [x, Math.floor(y), x, Math.floor(y)], [x + 0.5, y + 1.1], 1.4, 2.2, ['Two jellyfish go up and down in their glass. It\u2019s the longest game in the shop.', 'The jellyfish have no brain and no bones. They came fourth in the last tournament.'])
const bottle = (x: number) => wall('bottle', 'Ship in a Bottle', x, 3, 1.6, ['A ship in a bottle. The ship was easy. It took nine years to get the sea in.', 'Tiny sailors run about on the deck when you tilt the bottle. Don\u2019t tilt the bottle.'])
const bottles = (x: number) => wall('bottles', 'Messages in Bottles', x, 2, 2.4, ['Bottles that came in with the tide, each with a message. Most of them say \u201cYour turn.\u201d', 'You read a message from a bottle: \u201cHELP. Alone on an island. Have forty more in my deck.\u201d', 'One bottle holds a very small apology, from somebody called Gareth.'])
const pots = (x: number) => wall('pots', 'Lobster Pots', x, 2, 2.2, ['Lobster pots, for catching dice that roll off the pier. The lobster was a mistake, and has stayed.', 'The blue lobster looks at your deck. It seems to know which card you\u2019d rather not draw.'])
const claw = (x: number, y = 1.5) => thing('claw', 'Claw Machine', [x + 0.5, y], [x, Math.floor(y), x, Math.floor(y)], [x + 0.5, y + 1.1], 1.4, 2.1, ['A claw over a heap of toy fish. It picks one up, and lets it go again. It\u2019s a very gentle claw.', 'A sign on the claw machine: \u201cNOBODY HAS EVER WON. THE FISH THANK YOU.\u201d'])
const seal = (x: number, y: number) => thing('seal', 'The Shop\u2019s Seal', [x + 0.5, y], [x, Math.floor(y), x, Math.floor(y)], [x + 0.5, y + 1.1], 1.4, 1.8, ['The shop\u2019s seal. The papers from the town said that every shop must have one.', 'The seal has a die with twenty sides on its nose. It hasn\u2019t dropped it since spring.', 'The seal claps whenever somebody concedes. It means well.'])
const hammock = (x: number, y: number) => thing('hammock', 'Hammock', [x + 1.5, y + 0.5], [x, y, x + 2, y], [x + 1.5, y + 1.6], 1.5, 1.4, ['Somebody is asleep in the hammock. They lost in the first round, and said they\u2019d just rest their eyes.', 'A hat snores. You put the card that has slipped out back on the blanket.'])
const pool = (x: number, y: number) => thing('pool', 'Touch Pool', [x + 1.5, y + 1], [x, y, x + 2, y + 1], [x + 1.5, y + 2.55], 1.75, 1, ['A pool of sea stars and one ray, for petting. The ray comes round every sixteen seconds, for more.', '“BE GENTLE.” A sea star takes your finger, and looks as if it might keep it.', 'You put a hand in the pool. Something in there shakes it.'])

// Where they play for ante.
const GLASS: Style = { light: WARM, table: [
  { piece: 'odd tide table', sits: 1.5, name: 'Glass Table', lines: ['Two fish swim about under the glass, and look up at both hands. They don\u2019t tell.', 'Both players have cards left and neither will attack. Even the fish are bored.'] },
  { piece: 'odd tide table', sits: 1.5, name: 'Glass Table', lines: ['The table is a fish tank. When somebody slams down a dragon, the fish go and hide.', '\u201cIs that a counterspell in your hand?\u201d \u201cAsk the fish.\u201d'] },
] }
const HULLS: Style = { light: WARM, table: [
  { piece: 'odd tide hull', sits: 1.5, name: 'Upturned Boat', lines: ['A boat, turned over to be a table. The crab under it lifts a claw at every bad attack.', 'Both players sit on buckets. It keeps the games short.'] },
  { piece: 'odd tide hull', sits: 1.5, name: 'Upturned Boat', lines: ['This table was a boat until it hit another table. Both players are down to three life.', '\u201cYour move.\u201d \u201cNo, yours.\u201d The crab walks off. It has other tables to see to.'] },
] }

/** The Brackwaters' shop: two pools with boats in them, and the block. */
const pier = (t: Town, up: boolean): Room => ({
  name: 'counter',
  size: [15, 12], shut: [[1, 4, 4, 7], [6, 4, 9, 7], [3, 1, 5, 1], [1, 2, 1, 3], [7, 2, 7, 2]], keeper: at(4.5, 2.2, S), hand: at(10.55, 1.95, S),
  furniture: [
    { piece: 'tide counter', at: [4.5, 3.1], on: [2, 2, 6, 3], use: counter('Boat Counter', [5.5, 4.4], 1.9) },
    { piece: 'tide block', at: [11.8, 2], on: [10, 1, 13, 2], use: stall('auction', 'Auction Block', 'Bid at', [11.8, 3.7], 2.1, 2.3) },
    { piece: 'tide bench', at: [11.9, 5.3], on: [11, 5, 12, 5] },
    { piece: 'tide tank', at: [8.6, 1.4], on: [8, 1, 9, 1], use: look('Fish Tank', [8.6, 2.6], 1.5, 2, ['One fish, looking disappointed in your curve.', 'A tiny castle, a tiny diver, and a tiny sign that says \u201cno fishing.\u201d']) },
    { piece: 'tide lockers', at: [2, 1.4], on: [1, 1, 2, 1] }, { piece: 'tide lockers', at: [7, 1.4], on: [6, 1, 7, 1] },
    slot('packs', [13.4, 7.3], [12.4, 7.3], -Math.PI / 2), slot('album', [1.7, 10.4], [2.7, 10.4], 0.5), slot('precons', [13.3, 10.4], [12.3, 10.3], -0.6), slot('swag', [4.1, 9.5], [5.35, 9.5]),
    ...(up ? [] : [slot('cabinet', [9.6, 10.4], [9.6, 9.3])]), ...(up && t.luck(40) < 0.6 ? [seal(9, 9.5)] : []),
  ],
  lamps: [lamp(4.5, 3.3, 2, 10, WARM), lamp(11.8, 2.8, 2.6, 12, PALE), lamp(7, 6, 0.4, 7, SEA), lamp(11, 8.4, 2, 6)],
  seats: [at(11.4, 4.6, N), at(12.6, 4.6, N), at(13.3, 4.4, N), at(10.4, 4.5, N)], about: [{ x: 2.5, y: 8.7 }, { x: 5.5, y: 6.8 }], nooks: t.splendor === 1 ? [] : [nook(6, 9, 3, 1, 'museum', 'odd', 'pet')],
})
/** The gondoliers' shop: one pool, and all of the counter in it. */
const basin = (t: Town, up: boolean): Room => ({
  name: 'counter',
  size: [15, 13], shut: [[4, 4, 10, 8], [1, 1, 1, 2]], keeper: at(6.35, 6.25, S), hand: at(2.3, 1.95, S),
  furniture: [
    { piece: 'tide gondola', at: [7.5, 6.4], on: [4, 4, 10, 8], use: { ...counter('Gondola', [7.5, 9.45], 3.3), tall: 1.9 } },
    { piece: 'tide block', at: [3.55, 2], on: [2, 1, 5, 2], use: stall('auction', 'Auction Block', 'Bid at', [3.5, 3.6], 2.1, 2.3) },
    { piece: 'tide great tank', at: [11, 1.6], on: [9, 1, 13, 1], use: look('Great Tank', [11, 2.9], 1.9, 2.8, ['The big fish looks at your hand. Then at you. Then it says no.', '\u201cCOUNTERSPELL. Do not tap glass. He taps back.\u201d']) },
    { piece: 'tide bench', at: [2.2, 5.6], on: [1, 5, 2, 5] }, t.luck(41) < 0.5 ? pots(6) : bottles(6),
    slot('swag', [13.4, 4.5], [12.4, 4.5], -Math.PI / 2), slot('packs', [13.4, 7.2], [12.4, 7.2], -Math.PI / 2), slot('album', [13.2, 11.4], [12.2, 11.3], -0.5), slot('precons', [1.6, 8.2], [2.6, 8.2], Math.PI / 2),
    ...(up ? [] : [slot('cabinet', [10.4, 11.4], [10.4, 10.3])]), ...(up ? [t.luck(40) < 0.5 ? claw(1, 10.5) : seal(1, 10.5)] : []),
  ],
  lamps: [lamp(7.5, 6.4, 2.2, 12, 0xffd090, 8), lamp(3.5, 2.8, 2.6, 11, PALE), lamp(11, 2.6, 1.4, 11, 0x5ce0ff), lamp(7.5, 6.4, -0.1, 6, 0x3cc8ff, 6)],
  seats: [at(2, 4.6, N), at(3.1, 4.4, N), at(1.6, 6.6, N)], about: [{ x: 12, y: 3.4 }, { x: 11.6, y: 9 }, { x: 8.8, y: 10.6 }], nooks: [nook(3, 10, 3, 1, 'museum', 'odd', 'pet')],
})

/** Where the four play: by the Brackwaters at fish tanks, under the tide clock, and by the gondoliers at boats turned over, under Margaret. With the stairs in it, there is less room. */
function play(t: Town, up: boolean): Room {
  const way = t.way, h = way ? 13 : 12, style = way ? HULLS : GLASS, a = duel(4, h - 4.5, 0, style), b = duel(4, h - 2.5, 1, style)
  return {
    name: 'play', look: way ? 'quay' : 'mess', size: [9, h],
    furniture: [a.table, b.table, way ? maiden(1) : clock(1), slot('tourney', up ? [4.12, 1.6] : [5.6, 1.6], up ? [4.1, 2.7] : [5.6, 2.7]), slot('draft', up ? [1.6, 4.4] : [7.4, 3.6], up ? [2.7, 4.5] : [6.4, 3.8], up ? 0.6 : -0.6)],
    marshal: up ? at(4.3, 4.2, S) : at(4.2, 3, S), chairs: [...a.chairs, ...b.chairs], about: up ? [{ x: 6.4, y: h - 6.2 }] : [{ x: 6.4, y: h - 6.6 }],
    nooks: up ? [] : [nook(1, way ? 4 : 3, 4, 3, 'game', 'cozy', 'odd')],
    lamps: [lamp(4, h - 3.4, 2.3, 9, WARM, 8), lamp(3, 2.6, 2.2, way ? 8 : 6, PALE, 6)],
  }
}

/** The room on the other side of the shop, or the smaller one upstairs, which is less deep. */
const SIDE = {
  /** Where the bell goes down for what has been dropped between the planks. */
  dive: (t: Town, h: number): Room => ({
    name: 'dive', look: 'hold', size: [9, h],
    furniture: [
      thing('bell', 'Diving Bell', [4, 5.5], [2, 4, 5, 6], [4, 7.5], 2.15, 2.4, ['A diver goes down in this bell for what has fallen between the planks. So far: one rare, and forty left boots.', 'The bell is under water for a while, and comes up with a boot. The diver is very proud of it.', 'You knock on the bell. Somebody in it knocks back, twice. That means \u201cIn response.\u201d']),
      diver(1), t.luck(42) < 0.5 ? hoard(3) : pots(3), t.luck(43) < 0.5 ? claw(6) : jelly(6),
    ],
    nooks: [nook(1, h - 4, 4, 2, 'cozy', 'odd', 'museum')], about: [{ x: 6.6, y: 3.6 }, { x: 5.6, y: h - 2.4 }], lamps: [lamp(4, 5.4, 2.4, 11, WARM, 8), lamp(4, 5.6, 0.3, 4, SEA, 5), lamp(3, 2.4, 1.9, 7, WARM, 6)],
  }),
  /** Whoever keeps an octopus has to give it a room. */
  tanks: (_: Town, h: number): Room => ({
    name: 'tanks', look: 'deep', size: [9, h], furniture: [octopus(2), jelly(1), jelly(6), { piece: 'tide bench', at: [4, 5.4], on: [3, 5, 4, 5] }, ...(h > 11 ? [pool(1, h - 5)] : [])],
    seats: [at(3.4, 4.7, N), at(4.6, 4.7, N)], about: [{ x: 6.4, y: 3.8 }, { x: 5.8, y: h > 11 ? h - 3.6 : 6.4 }], lamps: [lamp(4, 3.6, 1.9, 10, 0x7fe0ff, 7), lamp(3.6, h - 4, 2.2, 9, 0xffd8a0, 7)],
  }),
  /** Chowder, and somewhere to sleep it off. */
  galley: (t: Town, h: number): Room => ({
    name: 'galley', look: 'galley', size: [9, h],
    furniture: [
      wall('chowder', 'Chowder', 1, 3, 1.9, ['The pot of chowder stirs itself. Nobody has asked what is in it, or who.', 'A sign: \u201cONE BOWL TO A PLAYER. HOLD THE BOWL OVER THE BOWL, NOT OVER THE CARDS.\u201d', 'A tentacle offers you a taste from the ladle. It needs salt. The tentacle seems hurt.']),
      t.luck(44) < 0.5 ? bottles(5) : pots(5), thing('hull', 'Galley Table', [4, 4.6], [3, 4, 4, 4], [4, 5.7], 1.3, 1.3, ['They play for who does the washing up. The bowls are from last week.', 'The cards on this table smell of chowder. So does everything else.']), hammock(1, h - 5),
    ],
    seats: [at(2.45, 4.5, E), at(5.55, 4.5, W)], nooks: [nook(1, h - 3, 4, 1, 'pet')], about: [{ x: 6, y: 3 }], lamps: [lamp(2.5, 2.8, 1.8, 10, 0xffb870, 7), lamp(4.6, 6, 2.3, 9, WARM, 8)],
  }),
  /** The children have a ship of their own. */
  wreck: (t: Town, h: number): Room => ({
    name: 'wreck', look: 'nursery', size: [9, h],
    furniture: [thing('wreck', 'The Wreck', [3, 1.95], [1, 1, 4, 2], [3, 3.4], 1.75, 2.8, ['The wreck of a rowing boat. It belongs to some pirates, who have to be home by six.', '\u201cNO GROWNUPS.\u201d Two eyes look at you through the hole. You pretend to be a customer.', 'You ask to come aboard. There\u2019s whispering, and then a small voice: \u201cHow many biscuits have you got?\u201d']), t.luck(45) < 0.5 ? claw(6) : seal(6, 1.5)],
    nooks: [nook(1, 4, 5, h > 11 ? 4 : 3, 'game'), ...(h > 11 ? [nook(1, h - 3, 4, 1, 'pet', 'odd')] : [])], about: [{ x: 6.5, y: 3.6 }, ...(h > 11 ? [{ x: 5.8, y: h - 2 }] : [])], lamps: [lamp(4, 4.6, 2.4, 11, 0xffe0b0, 8), lamp(6, 2.4, 2, 6, WARM, 6)],
  }),
  /** What the sea has given back, under lock and key. */
  salvage: (t: Town, h: number): Room => ({
    name: 'salvage', look: 'hold', size: [9, h],
    furniture: [hoard(1), diver(3), t.luck(46) < 0.5 ? bottle(4) : maiden(5), jelly(5, 4.5)], nooks: [nook(1, 3, 4, 3, 'odd', 'museum', 'cozy')], about: [{ x: 6.4, y: 3.2 }], lamps: [lamp(3, 3, 2, 10, WARM, 7), lamp(5.6, 3.4, 1.8, 8, SEA, 6)],
  }),
}

/** The nooks of the farther end of an upper story that goes over the whole house. */
const far = (t: Town) => [nook(19, 1, 3, 1, 'museum', 'wares'), nook(16, 3, 5, 3, ...(t.luck(47) < 0.6 ? ['game' as const, 'cozy' as const] : ['odd' as const, 'cozy' as const]))]
/** Upstairs by the Brackwaters: the stern of a ship, which came with the captain's desk. */
const cabin = (t: Town, wide: 15 | 23): Room => ({
  name: 'cabin', look: 'cabin', size: [wide, 8],
  furniture: [
    thing('stern', 'Stern Window', [7.5, 1.4], [5, 1, 9, 1], [8.6, 2.6], 1.75, 2.9, ['The back of a ship, built onto the back of a shop. The sea goes by, or the shop does.', 'A whale comes up, looks in at the players, and goes down again. It has seen better blocks.', 'There\u2019s a ship out there. It has been about to arrive since Tuesday.']),
    thing('desk', 'Captain\u2019s Desk', [7.5, 4], [6, 3, 8, 4], [7.5, 5.6], 1.8, 1.4, ['A chart of the five lands. The red line goes to four of them. At the green one, somebody has written \u201cbears.\u201d', 'The captain\u2019s deck, on the captain\u2019s desk, beside a note: \u201cSixty cards. Counted twice. Sixty-one.\u201d', 'You give the globe a push. Somewhere, somebody\u2019s soup goes over.']),
    slot('cabinet', [10.8, 1.6], [10.8, 2.7]), bottle(2), diver(1), claw(12), ...(wide === 23 ? [maiden(15), hoard(17)] : []), ...(t.luck(48) < 0.5 ? [hammock(2, 3)] : []),
  ],
  nooks: [...(t.luck(48) < 0.5 ? [] : [nook(2, 3, 3, 2, 'cozy', 'odd')]), nook(10, 3, 4, 3, 'game', 'cozy', 'odd'), ...(wide === 23 ? far(t) : [])], about: [{ x: 5.4, y: 3.6 }, { x: 9.6, y: 4.6 }],
  lamps: [lamp(7.5, 3.2, 2.2, 12, 0xffc880, 8), lamp(3, 3.4, 2.1, 8, WARM), lamp(11.8, 3.2, 2.1, 9, WARM), ...(wide === 23 ? [lamp(18.5, 3.4, 2.3, 10, WARM, 8)] : [])],
})
/** Upstairs by the gondoliers: a lighthouse without its tower. */
const lantern = (t: Town, wide: 15 | 23): Room => ({
  name: 'lantern', look: 'lantern', size: [wide, 8],
  furniture: [
    thing('lens', 'Lighthouse Lamp', [7.5, 2], [6, 1, 8, 2], [7.5, 3.6], 1.8, 2.7, ['The lamp of a lighthouse. It shows ships the way to the shop. Two have come in through the wall.', '\u201cDO NOT STARE AT THE LAMP.\u201d You stare at the lamp. Now there\u2019s a green dot on all your cards.', 'The lamp goes round once in a while. Whoever plays by it shows their hand to nine miles of sea.']),
    clock(3), slot('cabinet', [11.1, 1.6], [11.1, 2.7]), jelly(1), jelly(9, 1.5), hoard(12), ...(wide === 23 ? [bottle(15)] : []),
    thing('table', 'Glass Table', [3.5, 4.4], [3, 4, 3, 4], [3.5, 5.5], 1.3, 1.3, ['A game under the lamp. They have to wait for the light to come round before they can block.', 'Two fish, two players and one lamp. Every ninth second, everybody can see everything.']),
  ],
  seats: [at(2.0, 4.3, E), at(5.0, 4.3, W)], nooks: [nook(10, 3, 4, 3, 'game', 'cozy', 'odd'), ...(wide === 23 ? far(t) : [])], about: [{ x: 9.2, y: 4 }, { x: 8.2, y: 5.4 }],
  lamps: [lamp(7.5, 3.3, 1.8, 13, 0xfff0c0, 9), lamp(3, 3.4, 2.1, 8, 0xbfe0ff), lamp(12, 3.2, 2.1, 9, WARM), ...(wide === 23 ? [lamp(18.5, 3.4, 2.3, 10, WARM, 8)] : [])],
})
/** Or, by either, the octopus's own story, with the sea all along the wall. */
const aquarium = (t: Town, wide: 15 | 23): Room => ({
  name: 'aquarium', look: 'deep', size: [wide, 8],
  furniture: [octopus(5), jelly(3), jelly(10), slot('cabinet', [11.6, 1.6], [11.6, 2.7]), t.way ? seal(1, 1.6) : claw(1), pool(9, 3), ...(wide === 23 ? [jelly(15), diver(16), jelly(17)] : [])],
  nooks: [nook(1 + (wide === 23 ? 0 : 1), 3, 3, 2, 'cozy', 'odd'), ...(wide === 23 ? [] : [nook(13, 3, 1, 1, 'pet', 'museum')]), ...(wide === 23 ? far(t).slice(1) : [])], about: [{ x: 5.4, y: 4 }, { x: 8.4, y: 4.2 }],
  lamps: [lamp(7, 3.8, 2, 11, 0x9fe8ff, 8), lamp(3, 3.6, 2, 8, 0xffd8a0), lamp(11.6, 3.4, 2, 8, 0xffd8a0), ...(wide === 23 ? [lamp(18.5, 3.4, 2.1, 9, 0x9fe8ff, 8)] : [])],
})

/** No shop has the same thing twice, apart from tables and jellyfish: where the second would stand there is room for one of the scenes. */
function once(house: House): House {
  const seen = new Set<string>()
  const only = (r: Room): Room => {
    const twice = r.furniture.filter(({ piece }) => { if (!piece.startsWith('odd ') || /table|hull|jelly/.test(piece)) return false; const had = seen.has(piece); seen.add(piece); return had })
    return twice.length ? { ...r, furniture: r.furniture.filter(f => !twice.includes(f)), nooks: [...(r.nooks ?? []), ...twice.map(({ on: [a, b, c, d] }) => nook(a, b, c - a + 1, d - b + 1, 'museum', 'pet', 'wares', 'cozy'))] } : r
  }
  return { ...house, ground: house.ground.map(only), upper: house.upper?.map(only) }
}

export const blue: Land = (t: Town): House => {
  const up = t.splendor > 1, h = t.way ? 13 : 12, shop = t.way ? basin(t, up) : pier(t, up), kids = childish(t) && t.luck(14) < 0.45
  if (!up) return once({ ground: t.splendor ? [(kids ? SIDE.wreck : t.among(12, t.way ? [SIDE.galley, SIDE.tanks, SIDE.dive] : [SIDE.dive, SIDE.galley, SIDE.dive, SIDE.tanks]))(t, h), shop, play(t, false)] : [shop, play(t, false)] })
  const sea = t.luck(13) < 0.35, top = sea ? aquarium : t.way ? lantern : cabin, long = t.splendor === 2 && t.luck(15) < 0.5
  return once({ ground: [shop, play(t, up)], upper: t.splendor === 3 ? [(kids ? SIDE.wreck : sea || t.luck(16) < 0.5 ? SIDE.salvage : SIDE.tanks)(t, 8), top(t, 15)] : [top(t, long ? 23 : 15)], over: t.splendor === 3 || long ? 0 : 8, stairs: 20 })
}
