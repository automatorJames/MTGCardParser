import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import type { Furniture } from '../../rooms/plan.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The flats: the dig, and whoever looks in at its window; or what they came upon the second time, and the frog who holds the lease of it.
// Below one sells and plays, between walls that are the cut through the ground, or under canvas. Upstairs is what they are proud of: Norman
// in his gallery, the roof with the view, or the tent from which it is all run; and in the grandest a room beside it, for a sleeper, for lizards or for the finds.

const { E, S, W } = FACING
const SUN = 0xfff0c8, MINT = 0xc8fff0, FIRE = 0xffb060, PALE = 0xe0f4ff

/** A thing of the land's own along the wall behind, from this column on, so many tiles wide. */
const wall = (key: string, x: number, wide: number, name: string, tall: number, lines: string[], from = x + wide / 2): Furniture => ({ piece: `odd ${key}`, at: [x + wide / 2, 1.4], on: [x, 1, x + wide - 1, 1], use: look(name, [from, 2.6], 1.6 + Math.abs(from - x - wide / 2), tall, lines) })
/** One that stands on the floor, from this tile on, and is looked at from the south. */
const stand = (key: string, x: number, y: number, wide: number, deep: number, name: string, tall: number, lines: string[]): Furniture => ({ piece: `odd ${key}`, at: [x + wide / 2, y + deep / 2], on: [x, y, x + wide - 1, y + deep - 1], use: look(name, [x + wide / 2, y + deep + 0.6], deep / 2 + 0.95, tall, lines) })

const BONE = [{ piece: 'dig table', sits: 1.45, name: 'Bone Table', lines: ['The table stands on a giant\u2019s knee. Nobody has told the giant.', 'A player has the winning card in hand, and sand on it. Nobody can read what it does.'] }, { piece: 'dig table', sits: 1.45, name: 'Bone Table', lines: ['The players blow the sand off their cards after every turn.', 'One player has six lands and no spells. Out here, that\u2019s called \u201ca view.\u201d'] }]
const PLANK = [{ piece: 'dig plank', sits: 1.5, name: 'Crate Table', lines: ['A plank on two crates. The crates say \u201cFRAGILE,\u201d and so does the player on the left.', 'Whoever sits here is asked to get up when somebody needs a jug out of the seat.'] }, { piece: 'dig plank', sits: 1.5, name: 'Crate Table', lines: ['One player attacks with everything. The other one says \u201cHm\u201d in a way that worries everybody.', 'The players use small bones to count damage. One of them has just eaten one.'] }]
const style = (table: Style['table']): Style => ({ light: SUN, table })

// What is on show here, and in no other land.
const crates = (x: number) => wall('crates', x, 3, 'Crates', 1.9, ['Crates from the dig. The one that says \u201cEMPTY\u201d has a tail.', '\u201cLEFT LEGS.\u201d You look round for the crate of right ones, and don\u2019t find it.', 'The crate says \u201cRARES?\u201d Somebody has already looked, and written the question mark.'])
const jars = (x: number) => wall('jars', x, 2, 'Water Jars', 1.9, ['Three jars of water. Something in the middle one lifts the lid to see who you are.', 'You say hello to the jar. The jar shuts.', 'The tall jar is two thousand years old. It\u2019s used for umbrellas, of which there are none.'])
const kettle = (x: number) => wall('kettle', x, 3, 'Camp Kitchen', 1.8, ['Mint tea, flat bread and dates. The kettle has never been let go cold, or been washed.', 'The bread crunches. That isn\u2019t the crust. It\u2019s the desert.', '\u201cONE DATE EACH.\u201d Under it, somebody has written \u201cYes, please. When?\u201d'])
const waterbar = (x: number) => wall('waterbar', x, 3, 'Water Bar', 2, ['Three barrels: \u201cWATER,\u201d \u201cWET WATER\u201d and \u201cMORE.\u201d Regulars say they can taste the difference.', 'The menu has one drink on it. There\u2019s a chef\u2019s recommendation, and it\u2019s that one.', 'Happy hour is whenever it rains. The last one was eleven years ago.'])
const slabs = (x: number, y = 0) => y ? stand('slabs', x, y, 3, 1, 'Fossils', 1.4, FOSSILS) : wall('slabs', x, 3, 'Fossils', 1.4, FOSSILS)
const FOSSILS = ['A shell, a fish and a hand of five cards, all turned to stone. It was a good hand.', 'The label on the fish says \u201cONE MILLION YEARS OLD.\u201d Yesterday it was a day younger.', 'The stone hand has five cards in it. The experts agree that it should have been played faster.']
const spades = (x: number) => wall('spades', x, 2, 'The Golden Spade', 1.9, ['The Golden Spade, for the find of the year. It has never been used, or it wouldn\u2019t be gold.', 'Spades for digging, and brushes for the last inch. The bent spade is from the first day.'])
const hats = (x: number) => wall('hats', x, 2, 'Hats and Boots', 1.7, ['Hats and boots for the dig. Shake the boots first. If they shake back, use another pair.', 'One hat has a name in it: \u201cNOT YOURS.\u201d'])
const desk = (x: number) => wall('desk', x, 3, 'Finds Desk', 2.1, ['Every find is written down here. Today\u2019s page says \u201cSand.\u201d So does yesterday\u2019s.', 'A map with a red cross wherever there might be cards. There\u2019s more cross than map.', 'The skull is only there to keep the hat in shape. The glass bird drinks more than the doctor does.'])
const lizards = (x: number) => wall('lizards', x, 3, 'Lizards', 2, ['Three tanks: \u201cRUTH,\u201d \u201cBIG RUTH\u201d and \u201cNOT RUTH.\u201d The last one holds two lizards, who play cards.', 'Big Ruth is doing push-ups. She has a match on Sunday.', 'The smallest lizard has been thinking about its turn since breakfast. The other one has shed its skin meanwhile.'])
const sleeper = (x: number) => wall('sleeper', x, 3, 'The Sleeper', 2.2, ['Somebody was buried in this box with a deck of cards. The lid opens now and then, to see if it\u2019s their turn.', 'The writing on the lid means \u201cWAKE ME FOR ROUND TWO.\u201d', 'Two green eyes look at you, and then at your deck. The lid closes again, politely.'])
const hourglass = (x: number, y: number) => stand('hourglass', x, y, 1, 1, 'Round Glass', 1.8, ['An hourglass, for timing the rounds. When it runs out, both players say they were about to win.', 'The hourglass turns itself over. There\u2019s a lizard in the works, and it\u2019s paid by the hour.'])
const cactus = (x: number, y: number) => stand('cactus', x, y, 1, 1, 'Cactus', 1.9, ['A cactus with a hat and a hand of cards. It has won three games, and nobody wants to shake on it.', 'The cactus gives nothing away. It\u2019s the best bluffer in the shop.'])
const sieve = (x: number, y: number) => stand('sieve', x, y, 3, 2, 'Card Sieve', 2.2, ['The big sieve shakes the sand out of the cards. The crates say \u201cSANDY\u201d and \u201cCLEAN.\u201d Both are sandy.', 'A card jumps, and lands on its other side. That counts as shuffling here.', '\u201cSHAKE WELL.\u201d It never stops.'])
const sandbox = (x: number, y: number) => stand('sandbox', x, y, 3, 2, 'Sandbox', 1.2, ['A sandbox, where the youngest customers dig for a monster. It\u2019s made of cloth, and they bury it again every evening.', 'A beetle is rolling a die through the sand. It has rolled a six, and is carrying on.'])
const winch = { ...stand('winch', 5, 6, 3, 2, 'Shaft', 2, ['A deep shaft, and a bucket on a rope. It comes up with cards in it, and goes down with sandwiches.', 'You drop a pebble into the shaft. After a while, somebody down there says \u201cThank you.\u201d', '\u201cMIND THE HOLE.\u201d The hole has been here longer than the shop, and gets in the way less.']) }
const pit: Furniture = { piece: 'dig pit', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Dig', [6.5, 8.6], 2.3, 1.5, ['They\u2019re digging up a card as big as a cart. Only one corner is showing.', 'A sign says \u201cBRUSHES ONLY.\u201d Somebody has left a spoon here.', 'The buried card is very old. Nobody knows yet which one it is.', 'A little flag says \u201cFIND NUMBER ONE.\u201d']) }
const pool: Furniture = { piece: 'dig pool', at: [6.5, 6.9], on: [5, 6, 7, 7], use: look('Pool', [6.5, 8.6], 2.3, 2.6, ['They dug here for cards, and found water instead.', 'A frog lives in the pool. It has a tiny snorkel.', 'Card packs hang from the palm tree, where the frog can\u2019t reach them.', 'A sign says \u201cNO DIVING.\u201d The water comes up to your ankle.']) }
const camel: Furniture = { piece: 'dig window', at: [10.9, 1.02], on: [10, 1, 11, 1], use: look('Window', [10.8, 2.6], 1.7, 2.4, ['A camel is looking in through the window. His name is Upkeep.', 'The camel at the window is chewing on somebody\u2019s Forest card.', 'The camel watches you count your coins.']) }
const lease = wall('lease', 10, 2, 'The Lease', 2.2, ['The frog\u2019s lease. The pool is his for ninety-nine years, and the shop pays him in flies.', 'The lease is signed with a wet foot. The lawyers say that it holds.', 'The frog\u2019s cousin sees to the paperwork. He looks at you over his glasses until you go away.'])
const finds: Furniture = { piece: 'dig shelf', at: [2.3, 1.35], on: [1, 1, 3, 1], use: look('Finds', [2.4, 2.6], 1.7, 2.2, ['Old things from the dig, each with a label: \u201cJUG. JUG. SKULL. JUG.\u201d', 'Boxes of cards, sorted by how deep they were buried.']) }

const RESERVED = ['A long chair under a parasol. It has been reserved since before the shop opened, by the lizard.', 'The lizard in the chair lowers its dark glasses, looks at your shoes and puts them back.']
const parasol = (x: number, y: number) => stand('parasol', x, y, 2, 2, 'Long Chair', 1.9, RESERVED)
const hammock = (x: number, y: number) => stand('hammock', x, y, 3, 2, 'Hammock', 1.8, ['A lizard is asleep in the hammock, with somebody\u2019s card on its belly. Nobody dares to ask for it back.', 'The hammock swings, though there\u2019s no wind. The lizard has a string tied to its tail.'])
/** A table for two of those who only play for the fun of it, by its middle. */
const table = (piece: string, x: number, y: number, name: string, ...lines: string[]): Furniture => ({ piece, at: [x, y], on: [Math.round(x) - 1, Math.floor(y), Math.round(x), Math.floor(y)], use: look(name, [x, y + 1.2], 1.6, 1.2, lines) })

/** Puts one of these into the shop, by the town's luck, that isn't in it yet. */
type Pick = (n: number, ...of: Furniture[]) => Furniture
function picking(t: Town): Pick {
  const had = new Set<string>()
  return (n, ...of) => { const left = of.filter(f => !had.has(f.piece)), one = t.among(n, left.length ? left : of); had.add(one.piece); return one }
}

/** The room with the counter, thirteen by eleven. The Spadeworthys have a hole in the middle of it; at Quillon's there is water in the hole. */
function shop(t: Town, pick: Pick, up: boolean): Room {
  const wet = t.way === 1, kind = t.luck(43) < 0.5 ? 'dig table' : 'dig plank'
  return {
    name: 'counter', look: wet ? 'spring' : '', size: [13, 11], shut: [[4, 1, 8, 2]], keeper: at(6.5, 2.35, S),
    furniture: [
      { piece: 'dig counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Crates', [6.5, 4.6], 2) },
      wet ? pool : t.luck(42) < 0.5 ? pit : winch, wet ? lease : camel, wet ? pick(41, finds, crates(1), waterbar(1), jars(2)) : pick(41, finds, crates(1), slabs(1)),
      ...(wet
        ? [table(kind, 2.9, 6.5, 'Poolside Table', 'A table by the pool. The cards are damp, and curl up like cats.'), table(kind, 10.1, 6.5, 'Poolside Table', 'Somebody at this table has asked the frog what he would do. He would block.')]
        : [table(kind, 2.9, 6.5, 'Practice Table', 'The table next to the packs. Everybody who sits here has \u201cjust one more\u201d to open.'), table(kind, 10.1, 6.5, 'Practice Table', 'Those who lose at this table say that it was the sand.')]),
      slot('packs', [1.6, 4.2], [2.6, 4.4], Math.PI / 2), slot('swag', [1.6, 5.4], [2.6, 5.4], Math.PI / 2), slot('album', [11.3, 9.3], [10.2, 9.2], -0.5), slot('precons', [1.6, 9.3], [2.6, 9.2], Math.PI / 2),
      // Without an upper story the glass cabinet stands here.
      up ? cactus(11, 4) : slot('cabinet', [11.4, 4.4], [10.4, 4.7], -0.5),
    ],
    nooks: [nook(3, 8, 2, 1, 'pet', 'odd', 'museum')],
    lamps: [lamp(6.5, 5.2, 2.8, 10, SUN, 9), lamp(2.6, 4, 2, 6, MINT, 6), lamp(10.6, 3.4, 2, 7, PALE, 6)],
    seats: [at(1.45, 6.5, E), at(4.35, 6.5, W), at(8.65, 6.5, E), at(11.55, 6.5, W)], about: [{ x: 3.4, y: 4.8 }],
  }
}

/** Where the four play who duel for ante: in the trench, at two tables between the layers; or under canvas, at one very long one or on crates. */
function play(t: Town, pick: Pick, up: boolean): Room {
  const kind = t.among(44, ['trench', 'spine', 'crates'] as const), long = kind === 'spine', of = style(kind === 'trench' ? BONE : PLANK), a = duel(4, 6.5, 0, of), b = duel(4, 8.5, 1, of)
  return {
    name: kind, look: kind === 'trench' ? 'strata' : 'tent', size: [9, 11],
    furniture: [
      ...(long
        ? [{ piece: 'dig spine', at: [4, 7], on: [3, 5, 4, 8], use: look('Spine Table', [5.9, 7], 2.1, 1.4, ['The table lies on the back of something very long. It was the only flat thing they had found.', 'Two games at once, and a candle on the skull. The skull has the best seat, and the best poker face.'], 'Watch the game') } satisfies Furniture]
        : [a.table, b.table]),
      ...(up ? [slot('tourney', [3.6, 1.6], [3.6, 2.7]), slot('draft', [1.6, 3.6], [2.7, 3.8], 0.6)] : [slot('tourney', [5.6, 1.6], [5.6, 2.7]), slot('draft', [6.7, 3.6], [5.9, 4.2], -0.5), pick(45, spades(1), hats(1), crates(1), slabs(1))]),
      hourglass(7, 6),
    ],
    marshal: up ? at(4.3, 3.4, S) : at(4.4, 2.6, S), chairs: long ? [at(2.6, 6.05, E), at(5.4, 6.05, W), at(2.6, 7.95, E), at(5.4, 7.95, W)] : [...a.chairs, ...b.chairs], about: up ? [] : [{ x: 2.4, y: 3.9 }],
    nooks: up ? [nook(1, 1, 2, 1, 'wall', 'wares', 'pet')] : [],
    lamps: [lamp(4, 7, 2.4, 10, SUN, 8), lamp(4, 2.8, 2.2, 7, kind === 'trench' ? SUN : 0xffd8a0, 7)],
  }
}

type Tells = (t: Town, pick: Pick) => Room
/** The third room of a shop on one floor: the sieve, the canteen, or the sandbox, where the noise is. */
const THIRD: readonly Tells[] = [
  (_, pick) => ({
    name: 'sieve', look: 'strata', size: [9, 11], furniture: [pick(46, desk(1), crates(1)), pick(55, jars(5), hats(5), spades(5)), pick(0, sieve(2, 4))], about: [{ x: 6.4, y: 4.4 }, { x: 1.6, y: 7 }],
    nooks: [nook(1, 8, 4, 1, 'museum', 'pet', 'odd')], lamps: [lamp(3.5, 4.6, 2.5, 10, SUN, 8), lamp(4, 2.6, 2.1, 6, MINT, 6), lamp(4.6, 8, 2.2, 6, SUN, 6)],
  }),
  (_, pick) => ({
    name: 'canteen', look: 'tent', size: [9, 11],
    furniture: [pick(0, kettle(1)), pick(55, jars(5), hats(5)), table('dig plank', 4, 4.5, 'Tea Table', 'The tea is hot, the day is hot, and between them one feels cool. Nobody knows how.', 'Whoever loses here has to drink the last of the pot. You can stand a spoon in it.'), pick(0, parasol(1, 7))],
    seats: [at(2.5, 4.5, E), at(5.5, 4.5, W)], about: [{ x: 6.2, y: 6 }], nooks: [nook(4, 8, 2, 1, 'pet', 'odd')], lamps: [lamp(2.2, 2.6, 1.3, 7, FIRE, 6), lamp(4.4, 4.8, 2.4, 9, SUN, 8), lamp(3, 8.2, 2, 5, 0xffd8a0, 5)],
  }),
  (_, pick) => ({
    name: 'sandbox', look: 'strata', size: [9, 11], furniture: [pick(0, lizards(1)), pick(55, hats(5), spades(5), jars(5)), pick(0, sandbox(1, 7))], about: [{ x: 6.4, y: 3.4 }, { x: 5.6, y: 9 }],
    nooks: [nook(1, 3, 5, 4, 'game', 'cozy')], lamps: [lamp(3.4, 4.4, 2.4, 9, SUN, 8), lamp(3, 7.6, 2.2, 8, SUN, 7), lamp(5.6, 2.4, 2.1, 5, MINT, 5)],
  }),
]

// The best room of the house. In the plainer of the two grand sorts of shop it may be half as wide again.
type Top = (t: Town, pick: Pick, long: boolean) => Room
/** Norman's gallery. He has the wall to himself; whoever plays before him says he looks into their hand. */
const gallery: Top = (t, pick, long) => ({
  name: 'gallery', look: 'strata', size: [long ? 23 : 15, 8],
  furniture: [
    { piece: 'odd norman', at: [6.05, 1.95], on: [2, 1, 9, 2], use: look('Norman', [6, 3.6], 2.2, 2.8, ['Norman, the largest find of the dig. He died with five cards in his hand, and the experts say that he was winning.', 'One of Norman\u2019s ribs is a broom. The real one is on order.', 'A board says \u201cPLEASE DO NOT DEAL HIM IN.\u201d There must have been a reason.', 'Norman\u2019s jaw moves in the draft. It looks just as if he\u2019s asking whose turn it is.']) },
    slot('cabinet', [12.4, 1.6], [12.4, 2.7]), table('dig table', 3.6, 4.5, 'Table before Norman', 'Whoever plays here says that Norman looks into their hand. He has no eyes, but he does have the time.'),
    ...(long ? [pick(0, slabs(16)), pick(56, spades(20), jars(20)), pick(0, sieve(16, 3))] : []),
  ],
  seats: [at(2.15, 4.5, E), at(5.05, 4.5, W)], about: [{ x: 11.4, y: 4.6 }, { x: 7.4, y: 4.4 }, ...(long ? [{ x: 20.6, y: 4.4 }] : [])],
  nooks: t.luck(47) < 0.75 ? [nook(8, 3, 4, 3, 'game', 'cozy')] : [nook(8, 4, 3, 1, 'museum')],
  lamps: [lamp(3.6, 3.2, 2.7, 9, SUN, 8), lamp(8.4, 3, 2.9, 11, SUN, 8), lamp(12.4, 3.4, 2.2, 6, MINT, 6), ...(long ? [lamp(18.4, 3.6, 2.5, 10, SUN, 9)] : [])],
})
/** The roof. There is no wall but the view; and a race, a hammock, and a long glass for seeing who is coming. */
const roof: Top = (t, pick, long) => ({
  name: 'roof', look: 'sky', size: [long ? 23 : 15, 8],
  furniture: [
    stand('telescope', 2, 1, 2, 2, 'Long Glass', 1.9, ['You look through the long glass. Far away, a camel is looking at you through a longer one.', 'The long glass is for spotting customers. The book beside it says \u201cone, last Tuesday.\u201d']),
    { piece: 'odd race', at: [9.5, 4.2], on: [8, 3, 10, 5], use: look('Lizard Race', [9.5, 6.4], 2.4, 1.4, ['Three lizards are running round a melon. It\u2019s a race, but nobody has marked the finish.', 'The gold lizard is in front. Or it\u2019s a whole lap behind.', 'You cheer. All three lizards stop to look at you, and then run on.']) },
    slot('cabinet', [12.4, 1.6], [12.4, 2.7]), pick(0, waterbar(6)), table('dig plank', 4, 4.5, 'Table with a View', 'The best table in the flats. Hold on to your cards. The last game is still coming down over the hills.'),
    ...(long ? [pick(0, hammock(15, 2)), ...(childish(t) ? [] : [pick(0, parasol(20, 2))])] : []),
  ],
  seats: [at(2.5, 4.5, E), at(5.5, 4.5, W)], about: [{ x: 7, y: 3.8 }, { x: 11.8, y: 4.4 }, ...(long ? [{ x: 14.4, y: 4.4 }] : [])], nooks: long && childish(t) ? [nook(18, 3, 4, 3, 'game')] : [],
  lamps: [lamp(3.6, 3.2, 2.6, 10, SUN, 9), lamp(9.4, 3.2, 2.7, 11, 0xffe8b8, 9), lamp(12.4, 3, 2.2, 5, SUN, 5), ...(long ? [lamp(18, 3.4, 2.6, 10, SUN, 9)] : [])],
})
/** The tent the dig is run from: the whole of it in small on a table, the kettle, the desk, and somewhere to lie down. */
const camp: Top = (_, pick, long) => ({
  name: 'camp', look: 'tent', size: [long ? 23 : 15, 8],
  furniture: [
    pick(0, kettle(1)), pick(0, desk(5)), slot('cabinet', [9.5, 1.6], [9.5, 2.7]), pick(0, hats(11)), pick(0, hammock(2, 3)),
    stand('model', 6, 3, 3, 2, 'Model of the Dig', 1.2, ['The whole dig in small, down to the camel. The tiny diggers have found something. It\u2019s a crumb.', 'A sign on the model says \u201cYOU ARE HERE.\u201d You wave. Nobody on it waves back.', 'The model is exact. If you bend down, there\u2019s a tiny shop in it, with a tiny model.']),
    ...(long ? [pick(0, slabs(15)), pick(0, jars(20))] : []),
  ],
  about: [{ x: 5.4, y: 5.4 }, { x: 9.6, y: 4.6 }, ...(long ? [{ x: 14.6, y: 4 }] : [])], nooks: [nook(10, 3, 3, 2, 'cozy', 'odd'), ...(long ? [nook(16, 3, 4, 3, 'game', 'odd')] : [])],
  lamps: [lamp(2.4, 2.7, 1.4, 6, FIRE, 6), lamp(7.4, 3.6, 2.4, 11, SUN, 8), lamp(11.6, 3.4, 2.3, 7, 0xffd8a0, 7), ...(long ? [lamp(18, 3.4, 2.4, 10, SUN, 8)] : [])],
})

/** Beside it in the grandest: somebody who was buried with a deck; lizards, who are kept warm; what has yet to be sifted; or the children. */
const CHAMBERS: readonly Tells[] = [
  () => ({
    name: 'tomb', look: 'tomb', size: [9, 8], furniture: [sleeper(3)], about: [{ x: 5.8, y: 3.4 }],
    nooks: [nook(1, 1, 1, 1, 'museum', 'pet'), nook(1, 4, 3, 1, 'museum')], lamps: [lamp(4.5, 2.8, 2.3, 9, 0xffd890, 7), lamp(2.6, 4.4, 2, 6, MINT, 6)],
  }),
  (_, pick) => ({
    name: 'lizards', look: 'spring', size: [9, 8], furniture: [pick(0, lizards(1)), pick(55, hats(5), jars(5), spades(5)), pick(0, parasol(1, 3)), pick(0, slabs(4, 4))], about: [{ x: 4.2, y: 3.4 }],
    lamps: [lamp(2.6, 2.6, 2, 8, 0xffd890, 7), lamp(5, 3.8, 2.3, 7, MINT, 7)],
  }),
  (_, pick) => ({
    name: 'store', look: '', size: [9, 8], furniture: [pick(0, crates(1)), pick(55, spades(5), jars(5)), pick(0, sieve(2, 3))], about: [{ x: 5.8, y: 3.4 }], lamps: [lamp(2.6, 2.8, 2, 8, SUN, 7), lamp(4.8, 4, 2.3, 7, SUN, 7)],
  }),
  (_, pick) => ({
    name: 'nursery', look: 'strata', size: [9, 8], furniture: [pick(0, lizards(1)), pick(55, hats(5), spades(5), jars(5))], about: [{ x: 6.4, y: 3.4 }], nooks: [nook(1, 3, 5, 3, 'game')],
    lamps: [lamp(3.4, 3.8, 2.4, 9, SUN, 8), lamp(4, 2.4, 2.1, 6, MINT, 6)],
  }),
]

export const flats: Land = (t: Town): House => {
  const pick = picking(t), grand = t.splendor === 3
  if (t.splendor < 2) {
    const third = t.splendor ? [(childish(t) && t.luck(49) < 0.5 ? THIRD[2] : t.among(50, THIRD.slice(0, childish(t) ? 3 : 2)))(t, pick)] : []
    return { ground: [...third, shop(t, pick, false), play(t, pick, false)] }
  }
  // What is upstairs goes by the family, but either may have the tent. The stairs go up along the eastern wall.
  const long = !grand && t.luck(51) < 0.5, top = (t.luck(52) < 0.34 ? camp : t.way ? roof : gallery)(t, pick, long), chamber = grand ? [(childish(t) && t.luck(54) < 0.45 ? CHAMBERS[3] : t.among(53, CHAMBERS.slice(0, 3)))(t, pick)] : []
  return { ground: [shop(t, pick, true), play(t, pick, true)], upper: [...chamber, top], over: grand || long ? 0 : 6, stairs: 18 }
}
