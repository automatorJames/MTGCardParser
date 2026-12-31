import { duel, lamp, nook, type Style } from '../common.ts'
import type { Furniture } from '../../rooms/plan.ts'
import { at, childish, FACING, type House, type Kind, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// Green: up a tree, where nothing is sold and everything is swapped. One family has its counter in the crown, against the trunk, and plays at
// slices of a log under the eyes of a wurm; the other built round the trunk itself, and plays among toadstools with an owl for a judge. Upstairs is
// a treehouse with a view, a glasshouse where cards are grown, or the roost where two owls have been at one game since the autumn.

const { E, S, W } = FACING
const SUN = 0xffe28a, MOSS = 0xd8ff8a, LANTERN = 0xffb860, DAY = 0xf4fbe0

/** What only Green has (art/stores/odds/green.ts): how many tiles of the wall behind it takes up, and what is to be read there. */
const ALONG: Record<string, [name: string, wide: number, tall: number, lines: string[]]> = {
  bookworm: ['Bookworm', 3, 2.4, ['A shelf of old books, and a worm with glasses that is going through all of them.', 'The worm has finished the rulebook. The rulebook now ends at page nine.', 'You ask if the book is good. The bookworm says that it was a little dry.']],
  prizes: ['Prizes', 3, 2.5, ['Prizes from the shop league, carved by whoever won them. Nobody here wins the same way twice.', 'First prize is a leaf of gold. Second prize is a leaf.', 'The wooden snail is for whoever finishes last. It was handed over a day late.']],
  larder: ['Larder', 3, 2.2, ['Berry pie, nut brittle, and mushrooms on sticks. The soup is made of whatever was near the pot.', 'A jar is labeled \u201cJAM.\u201d The one next to it is labeled \u201cALSO JAM, WE THINK.\u201d', 'You may taste the soup. The spoon goes round by itself, so you have to be quick.']],
  wurm: ['Wurm', 3, 2.4, ['A wurm has put its head through the wall to watch the games. Nobody has had the heart to mend the wall.', 'The wurm is eating a cabbage. It looks at your deck, and then at the cabbage again.', 'A sign says \u201cPLEASE DO.\u201d The wurm has eaten the rest of it, which said \u201cNOT FEED THE WURM.\u201d']],
  pots: ['Seedlings', 3, 2, ['Seeds in pots, each with a label. The one called \u201cELF\u201d has asked to be put nearer to the window.', 'A card is growing in one of the pots. It pops up, has a look round, and goes back down.', 'The pot marked \u201cBEAR\u201d has been watered three times today. It growls until somebody does.']],
  hive: ['Beehive', 2, 1.8, ['A beehive, and the honey from it. That\u2019s why every card in this shop sticks to the next one.', 'The bees are busy. One of them has been told that it\u2019s the queen, and can\u2019t stop talking about it.', 'You keep very still. A bee lands on your deck box, reads the label and leaves.']],
  board: ['Swap Board', 2, 2.2, ['What things are worth today: one bear for two elves, and one wurm for nine. The elves were not asked.', '\u201c1 ELF - 1 NUT.\u201d Somebody has done that swap, and is very pleased with the nut.']],
  rules: ['House Rules', 2, 2.2, ['\u201cNO GROWN-UPS.\u201d They made an exception for you, because you have cards to swap.', 'A pipe to talk through. Somebody at the other end says \u201cPassword?\u201d and giggles.', 'The box only says \u201cKEEP.\u201d The \u201cOUT\u201d has come off, so everybody keeps leaving things in it.']],
  clock: ['Woodpecker Clock', 1, 2.3, ['A clock with a woodpecker in it. It strikes the hour, and the half hour, and the clock.', 'The clock says ten past. The woodpecker says it was ten past when it moved in.']],
  owl: ['Owl Judge', 1, 2.4, ['The judge is an owl, and has read the whole rulebook. When you ask whose turn it is, it says \u201cWho?\u201d', 'The owl turns its head all the way round. Nothing at any of the tables gets past it.', 'You put a question to the owl. It blinks. That was the ruling.']],
  view: ['View', 5, 2.5, ['You can see the whole forest from here, and the treehouse next door. A basket goes over there and back with cards to swap.', 'You wave at the treehouse next door. A very small hand waves back, and shows you a very large dragon.', 'The spyglass is pointed at the neighbors\u2019 table. They have two Forests and a plan.']],
}
const thing = (key: string, x: number, y: number, on: Furniture['on'], from: [number, number], reach: number, name: string, tall: number, lines: string[], verb?: string): Furniture => ({ piece: `odd green ${key}`, at: [x, y], on, use: { ...look(name, from, reach, tall, lines), verb } })
/** One of those along the wall behind, from this column on. */
const along = (key: string, x: number): Furniture => { const [name, wide, tall, lines] = ALONG[key]; return thing(key, x + wide / 2, 1.4, [x, 1, x + wide - 1, 1], [x + wide / 2, 2.6], 1.5, name, tall, lines) }
const ROSTER: Record<string, (x: number, y: number) => Furniture> = {
  // Three tiles by one, low enough to be in the middle of a room.
  snails: (x, y) => thing('snails', x, y, [x - 1.5, Math.floor(y), x + 0.5, Math.floor(y)], [x, y + 1.05], 1.5, 'Snail Race', 1.5, ['Three snails are racing for the shop cup. This is round one of last year\u2019s.', 'Number 2 is in front. The crowd went home in the spring.', 'You cheer for a snail. It stops to see who called.']),
  hammock: (x, y) => thing('hammock', x, y, [x - 1.5, Math.floor(y), x + 0.5, Math.floor(y)], [x, y + 1.05], 1.5, 'Hammock', 2, ['Somebody is asleep in the hammock, with the rulebook over their face. They\u2019re on chapter one.', 'Whoever sleeps here has passed the turn. All of the turns.', 'The hammock sways, and so does the shop. It\u2019s hard to say which of them started.']),
  swing: (x, y) => thing('swing', x, y, [x - 1, Math.floor(y), x, Math.floor(y)], [x, y + 1.3], 1.6, 'Swing', 2.4, ['A hedgehog is on the swing. There\u2019s a line for the swing, and it\u2019s the hedgehog.', 'The hedgehog has been on the swing since breakfast. Nobody wants to be the one to lift it off.']),
}
const stump = (x: number, y: number, n: number): Furniture => ({ piece: 'tree stump', at: [x, y], on: [Math.round(x) - 1, Math.floor(y), Math.round(x), Math.floor(y)], use: look('Stump', [x, y + 1.2], 1.6, 1.3, [
  ['Players use this stump as a table. Somebody has numbered its nine hundred rings, and got lost at forty.', 'Somebody has scratched the score into the bark. It\u2019s 412 to 9, and the 9 is underlined.'], ['A game is laid out on this stump. An acorn is standing in for a lost token, and has already attacked twice.', 'The stump is a table, and the small stumps are chairs. The toadstools are only here to watch.'],
  ['This game has been on the same turn since the autumn. One of the cards has moss on it.', 'The rings of the stump show a dry year, a wet year, and a year of nothing but blue decks.'],
][n % 3]) })
const LOGS: Style = { light: SUN, table: [
  { piece: 'tree table', sits: 1.5, name: 'Log Table', lines: ['Both players are down to two life, and both are listening to a woodpecker.', 'Somebody has carved a heart into the table, and in it \u201cME + TRAMPLE.\u201d'] },
  { piece: 'tree table', sits: 1.5, name: 'Log Table', lines: ['The one on the left has nine Forests, no cards, and no regrets.', 'A leaf has come down on the table. It\u2019s in play now, and it\u2019s a good one.'] },
] }
const CAPS: Style = { light: SUN, table: [
  { piece: 'tree cap table', sits: 1.5, name: 'Toadstool Table', lines: ['They play on a toadstool that has come up flat. It was a round table until it rained.', 'The table is a toadstool. A sign says \u201cDON\u2019T EAT THE TABLE.\u201d There\u2019s a bite in the sign.'] },
  { piece: 'tree cap table', sits: 1.5, name: 'Toadstool Table', lines: ['\u201cIs that a creature, or is it growing there?\u201d \u201cI\u2019ll tell you when it blocks.\u201d', 'The table has grown by an inch since the game began. So have the creatures.'] },
] }

/** Which of its own things a town's shop has: none of them twice. */
class Choice {
  private had = new Set<string>()
  readonly t: Town
  constructor(t: Town) { this.t = t }
  /** One of these that isn't here yet: the next town of the family has the next of them, as far as it can. */
  one(salt: number, ...keys: string[]): string { const left = keys.filter(k => !this.had.has(k)), key = this.turn(salt, left.length ? left : keys); this.had.add(key); return key }
  turn<T>(salt: number, list: readonly T[]): T { return list[((this.t.nth >> 1) + salt) % list.length] }
  has(...keys: string[]) { for (const k of keys) this.had.add(k) }
}

/** The room with the counter, where it has the trunk behind it. Fifteen by eleven. */
function crown(c: Choice, up: boolean): Room {
  const wall = c.one(1, 'larder', 'prizes', 'pots', 'bookworm'), floor = c.one(0, 'snails', 'hammock')
  return {
    name: 'counter', size: [15, 11], shut: [[5, 1, 9, 1]], keeper: at(7.5, 2.45, S),
    furniture: [
      { piece: 'tree counter', at: [7.5, 3.5], on: [5, 2, 9, 3], use: { ...counter('Swapping Branch', [7.5, 4.5], 2), verb: 'Swap at' } },
      thing('till', 10.7, 3.4, [10, 3, 10, 3], [10.7, 4.55], 1.45, 'Acorn Till', 1.8, ['The till is an acorn. Nobody pays here, so there are cookies in the drawer.', 'The drawer opens by itself, and shuts by itself. It\u2019s only showing off the cookies.']),
      along(wall, 11), stump(4.2, 6.6, 0), stump(9.6, 6.6, 1), ROSTER[floor](5.5, 8.5),
      slot('album', [3.6, 3.5], [3.6, 4.6], 0.3), slot('packs', [1.6, 4.6], [2.6, 4.7], Math.PI / 2), slot('precons', [1.7, 9.3], [2.7, 9.2], 0.7), slot('swag', [13.4, 4.7], [12.4, 4.8], -Math.PI / 2), ...(up ? [] : [slot('cabinet', [13.3, 6.3], [12.3, 6.3], -0.9)]),
    ],
    nooks: [nook(1, 1, 3, 1, 'wares', 'wall')], seats: [at(2.95, 6.6, E), at(5.45, 6.6, W), at(8.35, 6.6, E), at(10.85, 6.6, W)], about: [{ x: 9.8, y: 8.9 }],
    lamps: [lamp(5.2, 4.7, 2.2, 8, SUN), lamp(9.8, 4.7, 2.2, 8, SUN), lamp(7.5, 8, 2, 6, MOSS)],
  }
}
/** The same built round the trunk, with a wing of floor on either side. Seventeen by eleven. */
function round(c: Choice, up: boolean): Room {
  // A plain shop has no other corners than these for what the town has got together, so there both are left to it.
  const plain = !c.t.splendor, own = !plain && c.t.luck(43) < 0.5, floor = plain ? undefined : c.one(1, 'snails', 'hammock')
  return {
    name: 'counter', size: [17, 11], shut: [[1, 1, 2, 1], [3, 1, 5, 2]], keeper: at(3.8, 2.5, S),
    furniture: [
      { piece: 'tree counter', at: [3.6, 3.6], on: [2, 3, 5, 3], use: { ...counter('Swapping Branch', [3.6, 4.6], 1.8), verb: 'Swap at' } },
      { piece: 'tree trunk', at: [8.5, 3.6], on: [6, 1, 10, 6], use: look('Great Tree', [8.5, 7.6], 4.1, 2.6, ['The shop goes all the way round this tree. There\u2019s a small door in it, and somebody behind the door.', 'The little door opens a crack. Two eyes look at you, and then at your deck box. The door shuts.', 'The tree creaks. You could swear that it said \u201cnext.\u201d']) },
      ...(own ? [along(c.one(0, 'larder', 'pots', 'prizes', 'bookworm'), 12)] : []), stump(13, 4.5, 2), ...(floor ? [ROSTER[floor](5.5, 8.5)] : []),
      { piece: 'tree nest', at: [15.4, 2.7], on: [15, 2, 15, 2], use: look('Nest', [14.4, 2.75], 1.4, 1.5, ['A magpie\u2019s nest. It holds three eggs, four dice, and a card that somebody still wants back.', 'The magpie looks at you. It looks at your deck box. It looks away, too slowly.']) },
      slot('packs', [1.6, 4.8], [2.6, 5], Math.PI / 2), slot('album', [2, 7.5], [3.2, 7.6], 0.6), slot('precons', [15.3, 9.3], [14.3, 9.2], -0.7), slot('swag', [15.4, 6.2], [14.4, 6.2], -Math.PI / 2), ...(up ? [] : [slot('cabinet', [10.5, 9.4], [10.5, 8.35])]),
    ],
    nooks: [...(own ? [] : [nook(12, 1, 3, 1, 'wares', 'wall', 'museum')]), ...(plain ? [nook(4, 7, 3, 2, 'cozy', 'odd', 'pet')] : [])], seats: [at(11.75, 4.5, E), at(14.25, 4.5, W)], about: [{ x: 7.3, y: 7.7 }, { x: 11.3, y: 7.1 }, { x: 4.6, y: 6 }],
    lamps: [lamp(3.6, 4.6, 2.2, 8, SUN), lamp(13, 4.4, 2.3, 9, SUN), lamp(8.5, 7.4, 2.2, 8, MOSS)],
  }
}

/** Where the four play: at two logs, with somebody who has come to watch. Eleven by eleven. */
function logs(c: Choice, up: boolean): Room {
  const one = duel(3.6, 6.5, 0, LOGS), two = duel(6.9, 8.5, 1, LOGS), first = c.one(0, 'wurm', 'bookworm', 'wurm', 'prizes')
  return {
    name: 'play', size: [11, 11], furniture: [one.table, two.table, along(first, 1), slot('tourney', [5.5, 1.6], [5.5, 2.7]), slot('draft', up ? [1.6, 4.4] : [9.4, 3.6], up ? [2.6, 4.5] : [8.4, 3.8], up ? 0.6 : -0.6), ...(up ? [] : [along(c.one(0, 'owl', 'clock'), 7)])],
    marshal: at(4.2, 3.3, S), chairs: [...one.chairs, ...two.chairs], about: [{ x: 6.2, y: 5 }], nooks: up ? [] : [nook(8, 1, 2, 1, 'wall')],
    lamps: [lamp(3.6, 6.4, 2.3, 9, SUN, 8), lamp(6.9, 8.2, 2.3, 7, SUN), lamp(3.4, 2.9, 2.2, 8, MOSS)],
  }
}
/** Or among the toadstools, before the owl. Nine by eleven. */
function caps(c: Choice, up: boolean): Room {
  const one = duel(4, 6.5, 0, CAPS), two = duel(4, 8.6, 1, CAPS); c.has('owl')
  return {
    name: 'play', look: 'glade', size: [9, 11], furniture: [one.table, two.table, ...(up ? [along('owl', 1), slot('tourney', [3.7, 1.6], [3.7, 2.7]), slot('draft', [1.6, 3.6], [2.6, 3.8], 0.6)] : [along(c.one(1, 'board', 'hive'), 1), along('owl', 3), slot('tourney', [5.6, 1.6], [5.6, 2.7]), slot('draft', [7.4, 3.6], [6.4, 3.8], -0.6)])],
    marshal: up ? at(4.3, 3.7, S) : at(4.5, 3.2, S), chairs: [...one.chairs, ...two.chairs], about: up ? [] : [{ x: 2, y: 4 }],
    lamps: [lamp(4, 7.4, 2.3, 10, SUN, 8), lamp(3, 2.8, 2.2, 8, 0xffd0a0)],
  }
}

/** The room on the other side: tea under a toadstool, the inside of a tree with books in it, a glasshouse, or the den, where the children are. */
const THIRD: ((c: Choice) => Room)[] = [
  c => { c.has('larder'); return {
    name: 'tearoom', look: 'glade', size: [9, 11],
    furniture: [thing('tea', 2.5, 1.85, [1, 1, 3, 2], [2.5, 3.6], 1.9, 'Toadstool Tearoom', 2.5, ['Tea is served under this toadstool. The kettle boils whenever somebody says \u201cjudge.\u201d', 'Three cups, all of them warm, and nobody here. You\u2019re being very politely avoided.', 'The menu says \u201cTEA.\u201d On the other side it says \u201cNO MORE TEA.\u201d']), along('larder', 5), stump(4, 5.6, 1)],
    seats: [at(2.75, 5.6, E), at(5.25, 5.6, W)], about: [{ x: 5.6, y: 3.6 }], nooks: [nook(1, 7, 4, 2, 'cozy', 'odd', 'pet')], lamps: [lamp(2.5, 3.2, 1.6, 8, LANTERN), lamp(5.2, 3.4, 2.2, 7, SUN), lamp(3.6, 7.6, 2.1, 6, MOSS)],
  } },
  c => { c.has('bookworm', 'clock'); return {
    name: 'library', look: 'hollow', size: [9, 11], furniture: [along('bookworm', 1), along('clock', 4)],
    about: [{ x: 5.8, y: 4 }, { x: 5, y: 7.6 }], nooks: [nook(5, 1, 3, 1, 'museum', 'wall'), nook(1, 4, 3, 2, 'cozy'), nook(1, 8, 4, 1, 'museum', 'pet')], lamps: [lamp(2.6, 2.9, 2, 9, LANTERN), lamp(5.8, 3.2, 2.1, 7, SUN), lamp(3.4, 6.8, 2.1, 7, MOSS)],
  } },
  c => { c.has('pots', 'hive'); return {
    name: 'hothouse', look: 'glass', size: [9, 11],
    furniture: [along('pots', 1), along('hive', 5), cardtree(3.5, 4.9)], about: [{ x: 6.2, y: 3.6 }, { x: 5.6, y: 8 }], nooks: [nook(1, 8, 4, 1, 'pet', 'museum', 'odd')], lamps: [lamp(3.5, 4.6, 2.5, 9, DAY, 8), lamp(5.8, 2.8, 2.2, 7, SUN), lamp(3.6, 8, 2.1, 5, MOSS)],
  } },
  c => { c.has('rules'); return {
    name: 'den', look: 'fort', size: [9, 11],
    furniture: [along('rules', 1), ROSTER.swing(2.6, 8.4)], about: [{ x: 6.4, y: 5.8 }, { x: 5.2, y: 9.2 }], nooks: [nook(4, 1, 3, 1, 'wares'), nook(1, 3, 5, 4, 'game', 'cozy', 'odd'), nook(6, 3, 2, 2, 'pet', 'odd')], lamps: [lamp(2.8, 4.4, 2.3, 9, SUN, 8), lamp(5.8, 3.4, 2.4, 7, LANTERN), lamp(3.6, 8, 2.1, 6, MOSS)],
  } },
]
function cardtree(x: number, y: number): Furniture {
  return thing('cardtree', x, y, [x - 1.5, Math.floor(y), x + 0.5, Math.floor(y) + 1], [x, y + 1.65], 1.9, 'Card Tree', 2.3, ['A tree that bears cards. Somebody planted a rare. So far it has only come up common.', 'The watering can tips by itself, every few breaths. Growing cards takes water, sun, and no hurry at all.', 'A ripe card drops off into the basket. It\u2019s a Forest. It\u2019s nearly always a Forest.'])
}

/** Upstairs: 15 tiles wide or more, with what the longer ones have besides at the western end. */
const UPPER: ((c: Choice, wide: number) => Room)[] = [
  // A treehouse with the forest in its window.
  (c, wide) => { const x = wide - 15; c.has('view', 'rules'); return {
    name: 'treehouse', look: 'fort', size: [wide, 8],
    furniture: [along('view', x + 5), slot('cabinet', [x + 11.5, 1.6], [x + 11.5, 2.7]), ROSTER[c.one(0, 'hammock', 'snails')](x + 11.5, 4), along(c.one(0, 'larder', 'prizes', 'pots'), x + 1), ...(x > 3 ? [along('rules', 1), ROSTER.swing(5, 3.6)] : [])],
    about: [{ x: x + 9.4, y: 5 }, { x: x + 4.6, y: 5.6 }], nooks: [nook(x + 5, 3, 4, 3, 'game', 'cozy', 'odd'), nook(x + 12, 1, 2, 1, 'wall', 'wares'), nook(x + 2, 3, 2, 2, 'cozy', 'odd', 'museum'), ...(x > 3 ? [nook(1, 3, 2, 2, 'cozy', 'pet')] : [])],
    lamps: [lamp(x + 7.5, 2.7, 2.2, 9, DAY, 8), lamp(x + 2.8, 3.2, 2.3, 8, SUN), lamp(x + 11.6, 3.2, 2.3, 8, LANTERN), ...(x > 3 ? [lamp(3, 3.4, 2.2, 8, SUN)] : [])],
  } },
  // A glasshouse, where cards are grown.
  (c, wide) => { const x = wide - 15, wall = c.one(0, 'pots', 'hive'); c.has('cardtree'); return {
    name: 'garden', look: 'glass', size: [wide, 8],
    furniture: [cardtree(x + 7.5, 3.9), along(wall, x + 2), slot('cabinet', [x + 9.6, 1.6], [x + 9.6, 2.7]), along(c.one(1, 'hive', 'pots', 'larder'), x + 11), ...(x > 3 ? [stump(3.2, 3.6, 0)] : [])],
    seats: x > 3 ? [at(1.95, 3.6, E), at(4.45, 3.6, W)] : [], about: [{ x: x + 5, y: 5 }, { x: x + 10, y: 5.2 }], nooks: [nook(x + 5, 1, 3, 1, 'museum'), nook(x + 2, 3, 3, 2, 'cozy', 'odd'), nook(x + 10, 3, 3, 2, 'cozy', 'odd', 'pet'), ...(x > 3 ? [nook(1, 1, 3, 1, 'wares', 'museum')] : [])],
    lamps: [lamp(x + 7.5, 3.6, 2.6, 11, DAY, 8), lamp(x + 3, 3, 2.3, 7, SUN), lamp(x + 12, 3, 2.3, 7, SUN), ...(x > 3 ? [lamp(3, 3.4, 2.2, 8, SUN)] : [])],
  } },
  // The roost, where it is always evening.
  (c, wide) => { const x = wide - 15; c.has('clock'); return {
    name: 'roost', look: 'roost', size: [wide, 8],
    furniture: [
      thing('night', x + 7.5, 3.9, [x + 6, 3, x + 8, 4], [x + 7.5, 5.55], 1.9, 'Night League', 2.3, ['Two owls play here after dark. By day they\u2019re asleep in the middle of turn nine.', 'One of the owls opens an eye, looks at the table and shuts it again. It still has the block.', 'The lamps are kept low all day for the owls. It makes no difference to how fast they play.']),
      along('clock', x + 5), slot('cabinet', [x + 9.6, 1.6], [x + 9.6, 2.7]), along(c.one(1, 'prizes', 'bookworm'), x + 1),
    ],
    about: [{ x: x + 5, y: 5 }, { x: x + 10.2, y: 5 }], nooks: [nook(x + 11, 1, 3, 1, 'museum', 'wares'), nook(x + 2, 3, 3, 2, 'cozy', 'museum'), nook(x + 10, 3, 4, 3, 'game', 'cozy', 'museum'), ...far(x, 'museum', 'odd'), ...(x > 3 ? [nook(1, 1, 3, 1, 'wares', 'wall')] : [])],
    lamps: [lamp(x + 7.5, 4.8, 2.7, 9, LANTERN, 8), lamp(x + 2.8, 3, 2, 8, 0xa8c8ff), lamp(x + 12, 3, 2, 8, 0xa8c8ff), ...(x > 3 ? [lamp(3, 3.4, 2, 8, LANTERN)] : [])],
  } },
]
const far = (x: number, ...kinds: Kind[]) => (x > 3 ? [nook(1, 3, 4, 3, 'game', ...kinds)] : [])

/** The small room beside it in the grandest: the nest, the beetles, or whichever of the third rooms would do up here. */
const CHAMBER: ((c: Choice) => Room)[] = [
  c => ({
    name: 'nest', size: [9, 8],
    furniture: [thing('nest', 3.5, 3.8, [2, 3, 4, 4], [3.5, 5.55], 1.95, 'Great Nest', 1.9, ['A nest as wide as a bed, with cushions, and an egg as tall as a child. The sign says \u201cSOON.\u201d It has said so for eleven years.', 'The egg rocks, and then stops as if it had been caught.', 'You may sit in the nest and read. Whoever does so ends up keeping the egg warm. That\u2019s the idea.']), along(c.one(0, 'board', 'hive'), 1)],
    about: [{ x: 6, y: 3 }], nooks: [nook(4, 1, 3, 1, 'wares', 'museum')], lamps: [lamp(3.5, 3.6, 2.2, 10, SUN, 8), lamp(5.8, 2.8, 2.2, 6, MOSS)],
  }),
  c => ({
    name: 'beetles', look: 'hollow', size: [9, 8],
    furniture: [{ piece: 'hall ring', at: [3.5, 4.1], on: [2, 3, 4, 5], use: look('Beetle Match', [3.5, 6.5], 2.55, 1.7, ['Two big beetles are pushing each other on a tree stump. The village bets leaves on them.', 'The green beetle pushes, then rests, then pushes again. It has all day.', 'Small mushrooms stand round the stump like an audience. One of them is new.']) }, along(c.one(0, 'board', 'hive'), 1)],
    about: [{ x: 6, y: 3 }], nooks: [nook(4, 1, 3, 1, 'wall', 'wares', 'museum')], lamps: [lamp(3.5, 4, 2.2, 11, LANTERN, 8), lamp(5.8, 2.8, 2.2, 7, SUN)],
  }),
  c => { c.has('bookworm'); return {
    name: 'library', look: 'hollow', size: [9, 8], furniture: [along('bookworm', 1)],
    about: [{ x: 5.4, y: 3 }], nooks: [nook(5, 1, 2, 1, 'museum', 'wall'), nook(1, 3, 3, 2, 'cozy'), nook(5, 3, 1, 1, 'museum', 'pet')], lamps: [lamp(2.6, 2.9, 2, 10, LANTERN, 8), lamp(5.6, 3.6, 2.1, 7, SUN)],
  } },
]

export const green: Land = (t: Town): House => {
  const c = new Choice(t), up = t.splendor > 1, shop = t.way ? round : crown, play = t.way ? caps : logs
  // The rooms that are about something are told first, so that the others leave it to them.
  if (!up) { const third = t.splendor ? [(childish(t) && t.luck(14) < 0.45 ? THIRD[3] : c.turn(0, THIRD.slice(0, 3)))(c)] : []; return { ground: [...third, shop(c, false), play(c, false)] } }
  // Both families come to 25 tiles, and the stairs go up along the eastern wall of where they play.
  const grand = t.splendor === 3, wide = !grand && t.luck(13) < 0.5 ? 21 : 15, nth = c.turn(0, [0, 1, 2]), upper = UPPER[nth](c, wide), rooms = grand ? [c.turn(1, nth === 1 ? CHAMBER : CHAMBER.slice(0, 2))(c), upper] : [upper]
  return { ground: [shop(c, true), play(c, true)], upper: rooms, over: grand ? 2 : 25 - wide, stairs: 22 }
}
