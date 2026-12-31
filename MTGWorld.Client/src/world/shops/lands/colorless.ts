import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Spot, type Town } from '../house.ts'
import type { Furniture } from '../../rooms/plan.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// The land with no color: the store is a machine, and so is everything in it. One family lets a wall of cells do the selling, the other a globe
// full of cards. Beside it is an arcade, an automat, a waiting room or the place where the machines are mended; and upstairs two beasts of
// light fight over a table, or a ball rolls among cards, or the shop's own mind sits and thinks. What it all looks like is in art/stores/odds.

const { E, S, W } = FACING
const COLD = 0xbfeaff, PINK = 0xff8ad0, GREEN = 0x8affc0, WARM = 0xffd8a0, VIOLET = 0xb49aff
const style: Style = { light: COLD, glow: GREEN, table: [{ piece: 'vend table', sits: 1.6, name: 'Steel Table', lines: ['The table keeps the score. It has opinions about your score.'] }, { piece: 'vend table', sits: 1.6, name: 'Steel Table', lines: ['\u201cTHIS TABLE IS LISTENING,\u201d says the table.'] }] }

/** A machine: how many tiles it takes, where its middle and the best place to look from are, both from its northwest corner, and what is to be read there. */
interface Machine { size: [number, number]; mid: [number, number]; from: [number, number]; reach: number; tall: number; name: string; verb?: string; lines: string[] }
const wall = (wide: number, tall: number, name: string, lines: string[], verb?: string): Machine => ({ size: [wide, 1], mid: [wide / 2, 0.4], from: [wide / 2, 1.6], reach: 1.5, tall, name, lines, verb })
const floor = (wide: number, deep: number, tall: number, name: string, lines: string[], verb?: string): Machine => ({ size: [wide, deep], mid: [wide / 2, deep / 2], from: [wide / 2, deep + 0.5], reach: deep / 2 + 0.75, tall, name, lines, verb })
const MACHINES = {
  goats: wall(1, 2.1, 'Goats', ['GOATS: load the goats onto the cart. The goats are against it.', 'The best score on GOATS is one goat. It was asleep.'], 'Play'),
  queue: wall(1, 2.1, 'Queue', ['QUEUE: a game about standing in a queue. You\u2019re third. You have been third since noon.', 'You let somebody go first, and lose. The machine calls it \u201cMANNERS BONUS: 0.\u201d'], 'Play'),
  moat: wall(1, 2.1, 'Moat 2', ['MOAT 2: jump over the moat. Nobody has done it, and nobody will say what happened to MOAT 1.', 'The knight falls into the moat again. The crocodile is getting fat.'], 'Play'),
  soup: wall(1, 2.1, 'Soup!', ['SOUP! Catch the onions in the pot. You catch one. The machine says \u201cTHAT WAS A SHOE.\u201d', 'SOUP! has nine levels. All of them are onion.'], 'Play'),
  taxes: wall(1, 2.1, 'Taxes', ['TAXES: you\u2019re the collector, and the dragon has kept no receipts.', 'You hand the dragon a form. It burns the form, and you, in that order.'], 'Play'),
  snails: wall(1, 2.1, 'Snail', ['SNAIL: a racing game. This race began in spring, and it\u2019s very close.', 'You press the button marked \u201cFASTER.\u201d The snail looks at you.'], 'Play'),
  wurm: { size: [3, 4], mid: [1.5, 2], from: [1.5, 4.5], reach: 2.7, tall: 3, name: 'Wurm Drop', verb: 'Play', lines: ['WURM DROP, a table as large as a bed. You keep the ball up, and the wurm would like to eat it.', 'The ball goes straight down the middle. It always does. The wurm says \u201cburp.\u201d', '\u201cDO NOT TILT,\u201d says a sign. The whole shop leans a little to the left.'] },
  arena: { size: [5, 3], mid: [2.5, 1.5], from: [2.5, 3.5], reach: 2.3, tall: 2.9, name: 'Table of Light', verb: 'Watch', lines: ['Whatever is played on this table fights over it, in light. Today it\u2019s a dragon against a hen.', 'The hen has 41 life, and the dragon has 7. Nobody at the table can explain the hen.', 'You put your hand through the dragon. It\u2019s warm, and a little offended.'] },
  claw: floor(2, 2, 2.5, 'The Claw', ['The Claw picks up a plush goblin, thinks better of it, and lets go. It costs one coin to watch.', 'Somebody won here once. Their picture hangs in another town, to keep hope alive.', 'The goblins in the glass box have their paws up. They\u2019d like to go home with you.'], 'Try'),
  puck: floor(3, 2, 1.4, 'Hover Puck', ['Hover Puck: hit the puck, and don\u2019t get hit by the puck. The score is 0\u20130, for the ninth day.', 'The puck floats on a breath of air. The table has been holding that breath for years.'], 'Watch'),
  mind: wall(7, 2.7, 'The Mind', ['This machine runs the shop, and sets the prices. It\u2019s thinking. It says so.', 'The paper that comes out of it says \u201cBUY LOW.\u201d The rest of the page says \u201cSORRY.\u201d', 'The face on the screen looks at your deck, and then politely at the ceiling.']),
  automat: wall(5, 2.6, 'Automat', ['Hot food, cold food, and other food, behind small doors. A coin opens a door. Hunger does not.', 'A door opens by itself and holds out a bun. You didn\u2019t pay. It looks disappointed in you.', 'Behind one of the doors there\u2019s a card on a plate. It\u2019s listed as \u201cother.\u201d']),
  cook: wall(2, 2.5, 'Soup Arm', ['An arm that stirs the soup, day and night. Nobody has told it that it may stop.', 'You ask the arm for a bowl of soup. It gives you the spoon, and then wants it back.']),
  diner: { size: [2, 1], mid: [1, 0.5], from: [1, 1.6], reach: 1.4, tall: 1.4, name: 'Booth', lines: ['A table with two red benches. The crumbs on it are arranged as a very good opening hand.', 'Whoever sat here has used a pancake as a playmat.'] },
  sweeper: { size: [3, 2], mid: [1.5, 1], from: [1.5, 2.5], reach: 2.4, tall: 1.4, name: 'Sweeper', lines: ['A machine that sweeps the floor, and the shop cat, who rides on it. The cat makes the floor hairy.', 'The sweeper goes round and round. The cat believes that she\u2019s driving.'] },
  fortune: wall(1, 2.4, 'Madam Volt', ['Madam Volt tells your fortune, on a ticket. \u201cYOU WILL DRAW A LAND.\u201d', '\u201cYOU WILL MEET A TALL STRANGER,\u201d says the ticket. \u201cHE BLOCKS.\u201d', 'Madam Volt looks into her ball for a long time. The ticket says \u201cOH DEAR.\u201d'], 'Ask'),
  photo: wall(2, 2.6, 'Picture Booth', ['A booth that takes your picture four times. In the third one you\u2019re always a goblin.', 'There are feet under the curtain. They were here yesterday, too.']),
  capsules: wall(2, 2.4, 'Surprises', ['Six machines that sell surprises in little balls. The surprise is how small it is.', 'You turn the crank. Out comes a ball, and inside it is a smaller ball.'], 'Try'),
  rival: { size: [3, 2], mid: [1.5, 1], from: [1.5, 2.5], reach: 1.8, tall: 2.3, name: 'The Machine\u2019s Table', verb: 'Watch', lines: ['Here one plays against the machine. It has won 4,112 times, and says \u201cgood game\u201d each time.', 'The arm lays down an Island, looks at it, and takes it back. It has been doing that all morning.'] },
  retired: wall(3, 2.4, 'Former Attendants', ['The attendants of before. The first was a bucket, the second fell over, and the third made tea.', 'All three are switched off. The one on the right just looked at you.']),
  button: { size: [1, 1], mid: [0.5, 0.5], from: [0.5, 1.6], reach: 1.4, tall: 1.6, name: 'Red Button', verb: 'Press', lines: ['You press the red button. Somewhere far off, a small light goes out. It was a nice light.', 'You press the red button again. Under it a slip of paper says \u201cWE SAID NO.\u201d', 'You press it once more. Nothing happens, but it happens to somebody else.'] },
  prizes: wall(5, 2.7, 'Prizes', ['What one can get for tickets. A comb is 12 tickets. The large frog is 90,000.', 'The large frog has hung there since the shop was built. He has a birthday, and guests.', 'Somebody once had enough tickets for the lamp. They chose 900 erasers.']),
  till: { size: [3, 1], mid: [1.5, 0.5], from: [1.5, 1.6], reach: 1.4, tall: 1.6, name: 'Ticket Eater', verb: 'Feed', lines: ['It eats tickets and tells you how many there were. Then it asks if there are any more.', 'You ring the bell. The ticket eater licks its lips, and nobody comes.'] },
  beds: wall(4, 2.7, 'Beds in the Wall', ['Beds for whoever missed the last cart. The one on the left is taken, by a pair of socks.', 'Somebody is snoring in there. They\u2019ve kept their deck under the pillow, and their hand on it.', '\u201cQUIET, PLEASE. SOMEBODY HAS TO BE UP FOR ROUND ONE.\u201d']),
  parts: wall(4, 2.6, 'Spare Parts', ['Spanners, arms and heads, sorted by size. One of the heads is following you with its eyes.', 'A drawer marked \u201cLEFT OVER.\u201d It\u2019s the fullest one, which is a worry.']),
  patient: floor(3, 2, 2, 'The Patient', ['An attendant is being repaired. His chest is open, and he\u2019s waving. He says it tickles.', '\u201cIT IS ONLY A LOOSE WIRE,\u201d he says. There are eleven loose wires.'], 'Greet'),
  number: wall(3, 2.6, 'Now Serving', ['\u201cNOW SERVING: 3.\u201d You take a ticket. It\u2019s number 9,204.', 'The number went up to four for a moment. Several people wept. It was a mistake.', 'The plant beside the tickets was a seed when somebody sat down here.']),
  chairs: floor(3, 1, 1.3, 'Waiting Chairs', ['Three chairs that are bolted to the floor, in case somebody loses patience and takes one along.', 'A newspaper on the chair says that a new set is coming. The set came out years ago.']),
  fizz: wall(2, 2.2, 'Drinks', ['FIZZ is the red machine, and FLAT is the blue one. They\u2019re the same drink, a week apart.', 'The machine takes your coin, hums, and gives you back a different coin.'], 'Try'),
} satisfies Record<string, Machine>
type Name = keyof typeof MACHINES
/** One of them, with its northwest corner on that tile; from is for when the usual place to look from isn't free. */
function put(name: Name, x: number, y: number, from?: [number, number]): Furniture {
  const m: Machine = MACHINES[name], use = look(m.name, from ?? [x + m.from[0], y + m.from[1]], m.reach, m.tall, m.lines)
  return { piece: `odd vend ${name}`, at: [x + m.mid[0], y + m.mid[1]], on: [x, y, x + m.size[0] - 1, y + m.size[1] - 1], use: m.verb ? { ...use, verb: m.verb } : use }
}
/** Those who sit at a table for two, in the booths, on the bolted chairs, or against the machine. */
const pair = (x: number, y: number, off: number): Spot[] => [at(x - off, y, E), at(x + off, y, W)]
const booth = (x: number, y: number) => ({ table: put('diner', x, y), seats: pair(x + 1, y + 0.5, 1.12) }), chairs = (x: number, y: number) => ({ row: put('chairs', x, y), seats: [at(x + 0.58, y + 0.55, S), at(x + 2.42, y + 0.55, S)] })

/** What a town's luck has settled before its rooms are told: which of the six games stand where, so that none comes twice; and who has the machine's own table, the claw, and the cat. */
interface Lot { t: Town; h: number; up: boolean; game(): Name; rival: boolean; third: number }
function lot(t: Town, h: number): Lot {
  const games = (['goats', 'queue', 'moat', 'soup', 'taxes', 'snails'] as Name[]).map((g, i) => ({ g, k: t.luck(60 + i) })).sort((a, b) => a.k - b.k).map(o => o.g)
  let n = 0
  // Which third room there is, if there is one: where children come the arcade is theirs, more often than not.
  const third = t.splendor !== 1 ? -1 : childish(t) && t.luck(45) < 0.45 ? 0 : t.among(44, [0, 1, 2, 3])
  return { t, h, up: t.splendor > 1, game: () => games[n++ % games.length], rival: t.luck(41) < 0.5, third }
}

// ---- The rooms with the counter

const steel = (x: number, y: number, from: [number, number], lines: string[]): Furniture => ({ piece: 'vend table', at: [x, y], on: [Math.floor(x) - 1, Math.floor(y), Math.floor(x), Math.floor(y)], use: look('Steel Table', from, 1.6, 1.2, lines) })
/** A wall of cells, fifteen by ten. */
const cells = ({ up, rival }: Lot): Room => ({
  name: 'counter', size: [15, 10], keeper: at(10.9, 3.7, S),
  furniture: [
    { piece: 'vend wall', at: [7.1, 1.6], on: [2, 1, 11, 1], use: { ...counter('The Machine', [6.5, 2.8], 1.9), verb: 'Use' } },
    { piece: 'vend booth', at: [12.6, 4.6], on: [12, 4, 13, 5], use: stall('grade', 'Grading Booth', 'Step up to', [11.2, 4.9], 1.9, 2.4) },
    { piece: 'vend mystery', at: [2.1, 5.4], on: [1, 5, 2, 5], use: stall('mystery', 'Mystery Slot', 'Try', [3.3, 5.6], 1.6, 2.3) },
    rival ? put('rival', 5, 5) : steel(7.2, 6.2, [7.2, 7.4], ['It is bolted to the floor. So are the chairs. So was a customer, briefly.', 'The table keeps the score. It has opinions about your score.']),
    slot('packs', [1.6, 2.7], [2.6, 3.1], Math.PI / 2), slot('album', [1.7, 8.4], [2.7, 8.3], 0.5), slot('precons', [13.3, 8.4], [12.3, 8.3], -0.5), slot('swag', [10.2, 8.3], [10.2, 7.2], Math.PI),
    up ? put('button', 4, 8, [5.6, 8.5]) : slot('cabinet', [4.5, 8.3], [5.6, 8.3], 0.4),
  ],
  lamps: [lamp(6.5, 3, 2.2, 12, COLD, 9), lamp(12.6, 5, 1.6, 7, GREEN, 4.5), lamp(2.3, 6, 1.6, 7, 0xff8ae0, 4.5)],
  seats: rival ? [at(5.26, 6, E)] : [at(5.6, 6.3, E), at(8.8, 6.3, W)], about: [{ x: 4.6, y: 3.4 }, { x: 8.3, y: 4.4 }],
})
/** The globe, thirteen by twelve, with the belt behind it; and before it, where there is a story above and no cabinet, the cat on her rounds. */
const globe = ({ up, rival }: Lot): Room => ({
  name: 'counter', size: [13, 12], keeper: at(8.9, 5.9, S),
  furniture: [
    { piece: 'vend globe', at: [6.5, 4.4], on: [5, 3, 7, 5], use: { ...counter('The Globe', [6.5, 6.7], 2.6), verb: 'Use' } },
    { piece: 'vend booth', at: [2.1, 3.4], on: [1, 2, 2, 4], use: stall('grade', 'Grading Booth', 'Step up to', [3.5, 4], 1.9, 2.4) },
    { piece: 'vend mystery', at: [10.9, 3], on: [10, 2, 11, 3], use: stall('mystery', 'Mystery Slot', 'Try', [9.6, 3.6], 1.7, 2.3) },
    { piece: 'vend belt', at: [6.5, 1.5], on: [2, 1, 10, 1], use: look('Conveyor', [6.5, 2.5], 1.5, 1.6, ['Cards ride past. One of them waves. No, it\u2019s only bent.', 'It goes in at one end of the wall and out at the other. Nobody has seen the middle.']) },
    rival ? put('rival', 2, 6, [3.5, 8.4]) : steel(4, up ? 7 : 8, [4, up ? 8.2 : 6.9], ['The chairs warm up when you sit. It\u2019s worse than when they don\u2019t.', '\u201cTHIS TABLE IS LISTENING,\u201d says the table.']),
    slot('packs', [11.3, 5.4], [10.4, 5.5], -Math.PI / 2), slot('swag', [11.3, 7.4], [10.4, 7.4], -Math.PI / 2), slot('precons', [11.3, 10.4], [10.4, 10.3], -0.6), slot('album', [9.2, 9.7], [8.3, 9.2], -0.4),
    up ? put('sweeper', 2, 9, [5.5, 10.2]) : slot('cabinet', [2.5, 10.3], [3.6, 10.2], 0.4),
  ],
  lamps: [lamp(6.5, 5.8, 2.6, 13, 0xd8f4ff, 9), lamp(2.5, 4.2, 1.6, 7, GREEN, 4.5), lamp(10.5, 3.8, 1.6, 7, 0xffd060, 4.5), lamp(6.5, 4.4, 3, 6, 0xffa0d8, 5), lamp(3.6, 9, 2.2, 6, COLD, 6)],
  seats: rival ? [at(2.26, 7, E)] : [at(2.5, up ? 7.2 : 8.2, E), at(5.5, up ? 7.2 : 8.2, W)], about: [{ x: 7.4, y: 8.4 }, { x: 4.6, y: 5.6 }],
})

// ---- Beside it

/** Where the four play for ante: about a belt that cards and buns ride round on, or at two tables that keep the score. */
function tables({ t, h, up, game, rival, third }: Lot): Room {
  // The deeper of them has something between the wall and the table, low enough to see the wall over it.
  const between = up || h < 12 || (childish(t) && third) ? '' : third ? 'puck' : rival ? 'pet' : 'rival'
  const loop = t.luck(42) < 0.55, a = duel(4, h - 4.5, 0, style), b = duel(4, h - 2.5, 1, style)
  return {
    name: 'tables', look: 'arcade', size: [9, h],
    furniture: [
      ...(loop ? [{ piece: 'odd vend loop', at: [4, h - 4] as [number, number], on: [3, h - 6, 4, h - 3] as Furniture['on'], use: look('Round Trip Table', [4, h - 1.6], 2.6, 1.5, ['Cards ride round and round, and whoever is quick takes one. The buns come round, too.', 'One card has gone round eleven times now. It has started to take it personally.', '\u201cPLEASE DO NOT PUT BACK A BUN THAT YOU HAVE BITTEN.\u201d'], 'Watch the game') }] : [a.table, b.table]),
      ...(up ? [slot('tourney', [3.6, 1.6], [3.6, 2.7]), slot('draft', [1.6, 3.6], [2.7, 3.8], 0.6), put(game(), 1, 1)] : [slot('tourney', [5.8, 1.6], [5.8, 2.7]), slot('draft', [7.4, 3.6], [6.4, 3.8], -0.6), put(game(), 1, 1), put(game(), 2, 1), ...(between === 'puck' || between === 'rival' ? [put(between, 1, 4, [2.5, 3.4])] : [])]),
    ],
    marshal: up ? at(4.4, 3.4, S) : at(4.5, 2.8, S), chairs: loop ? [at(2.6, h - 4.9, E), at(5.4, h - 4.9, W), at(2.6, h - 3.1, E), at(5.4, h - 3.1, W)] : [...a.chairs, ...b.chairs], seats: between === 'puck' ? pair(2.5, 5, 1.4) : between === 'rival' ? [at(1.3, 5, E)] : [], about: up ? [] : [{ x: 2.2, y: 3.2 }],
    nooks: up ? [] : [nook(3, 1, 2, 1, 'wares', 'wall', 'snack'), ...(h < 12 || between === 'puck' || between === 'rival' ? [] : [between ? nook(1, 4, 2, 1, 'pet') : nook(1, 3, 4, 3, 'game')])],
    lamps: [lamp(4, h - 3.9, 2.4, 10, COLD, 8), lamp(3.4, 2.6, 2.2, 6, PINK, 6)],
  }
}

/** The third room of a shop on one floor. Its doorway is in the eastern wall. */
const THIRD: ((o: Lot) => Room)[] = [
  ({ t, h, game }) => ({ // For whoever has coins and no homework.
    name: 'arcade', look: 'arcade', size: [9, h],
    furniture: [put(game(), 1, 1), put(game(), 2, 1), put(game(), 3, 1), put(game(), 4, 1), put('claw', 6, 1), put('sweeper', 1, h - 3, [4.6, h - 1.6]), ...(childish(t) ? [] : [put('puck', 2, 4, [3.5, 3.4])])],
    seats: childish(t) ? [] : pair(3.5, 5, 1.4), about: [{ x: 6.5, y: 4.4 }, { x: 5.4, y: h - 3.4 }], nooks: childish(t) ? [nook(1, 3, 5, h > 11 ? 5 : 4, 'game')] : [],
    lamps: [lamp(3, 3.2, 2.1, 9, PINK, 7), lamp(6.6, 3.4, 2.1, 7, 0xffe08a, 5), lamp(3.4, h - 3.4, 2.3, 8, COLD, 7)],
  }),
  ({ h }) => { // Dinner, by the coin.
    const a = booth(3, 4), b = booth(2, h - 3), c = booth(3, 6)
    return {
      name: 'automat', look: 'diner', size: [9, h], furniture: [put('automat', 1, 1), put('cook', 6, 1), a.table, b.table, ...(h > 11 ? [c.table] : [])], seats: [...a.seats, ...b.seats], about: [{ x: 6.4, y: 3.4 }, { x: 5.8, y: h - 2.6 }],
      lamps: [lamp(3.4, 2.7, 2.1, 9, WARM, 7), lamp(6.6, 3, 2, 7, 0xffb070, 5), lamp(3.6, h - 3.4, 2.3, 8, 0xfff0d8, 7)],
    }
  },
  ({ h }) => { // Where one waits, for what has been forgotten.
    const a = chairs(1, 4), b = chairs(4, 4), c = chairs(2, h - 3)
    return {
      name: 'waiting', look: 'soft', size: [9, h], furniture: [put('number', 1, 1), put('photo', 5, 1), put('fortune', 7, 1), a.row, b.row, c.row], seats: [...a.seats, ...b.seats, ...c.seats], about: [{ x: 3.4, y: h - 4.4 }], nooks: [nook(5, h - 4, 2, 2, 'cozy', 'pet', 'snack')],
      lamps: [lamp(2.5, 2.8, 2.1, 8, 0xffd0c0, 6), lamp(6.6, 2.9, 2, 8, VIOLET, 5.5), lamp(4, h - 3.2, 2.4, 9, COLD, 8)],
    }
  },
  ({ h, game }) => ({ // Where they are put right again, by each other.
    name: 'repairs', look: 'works', size: [9, h], furniture: [put('parts', 1, 1), put('capsules', 5, 1), put(game(), 7, 1), put('patient', 2, 4), put('sweeper', 1, h - 3, [4.6, h - 1.6])], about: [{ x: 5.8, y: 4.6 }, { x: 5.6, y: h - 3 }],
    lamps: [lamp(3, 4.6, 1.9, 10, 0xfff0c8, 6), lamp(5.8, 2.8, 2.1, 7, PINK, 5.5), lamp(3.4, h - 3, 2.3, 8, COLD, 7)],
  }),
]

// ---- Upstairs

/** What is at the far end of the largest rooms: the prizes with children before them, or beds and somewhere to sit. */
const far = (t: Town): Pick<Room, 'furniture' | 'lamps'> & Required<Pick<Room, 'nooks' | 'about'>> => childish(t)
  ? { furniture: [put('prizes', 15, 1), put('photo', 20, 1)], nooks: [nook(16, 3, 5, 3, 'game')], about: [{ x: 15.4, y: 4.4 }], lamps: [lamp(18, 3, 2.3, 9, PINK, 8)] }
  : { furniture: [put('beds', 15, 1), put('fizz', 20, 1)], nooks: [nook(16, 3, 4, 2, 'cozy')], about: [{ x: 20.4, y: 4.4 }], lamps: [lamp(17.4, 3, 2.3, 9, WARM, 8)] }

/** The large room, fifteen wide or twenty-three. The doorway from the smaller one is in its western wall, and its last row is left free for the stairs. */
const LARGE: ((o: Lot, small: string) => Room)[] = [
  ({ t }, small) => ({ // Under the long window, two beasts over a table.
    name: 'arena', look: 'deck', size: [15, 8],
    furniture: [put('arena', 5, 3), put('retired', 1, 1), slot('cabinet', [11.4, 1.6], [11.4, 2.7]), put('fortune', 13, 1)],
    seats: pair(7.5, 4.5, 1.5), about: [small && childish(t) ? { x: 9.5, y: 6.2 } : { x: 10.7, y: 5.2 }, { x: 4.4, y: 3.2 }], nooks: [nook(2, 4, 2, 2, 'cozy', 'museum'), small && childish(t) ? nook(10, 3, 4, 3, 'game') : nook(11, 4, 3, 2, 'museum', 'odd', ...(childish(t) ? [] : ['cozy' as const]))],
    lamps: [lamp(6.4, 5.6, 2.3, 7, 0xa8f0f4, 6), lamp(8.8, 5.6, 2.3, 6, 0xffc0e0, 6), lamp(7.5, 3.4, 2.4, 6, COLD, 6), lamp(2.6, 3, 2.2, 7, COLD, 6), lamp(12, 3, 2.2, 7, VIOLET, 6)],
  }),
  ({ game, rival }, small) => ({ // A ball, a wurm, and nobody going home.
    name: 'gallery', look: 'arcade', size: [15, 8],
    furniture: [put('wurm', 6, 1), put(game(), 1, 1), put(game(), 2, 1), put(game(), 3, 1), put(game(), 4, 1), slot('cabinet', [10.4, 1.6], [10.4, 2.7]), put('puck', 2, 4), ...(small !== 'prizes' ? [put('claw', 12, 1)] : rival ? [put('capsules', 12, 1)] : [put('rival', 11, 4)])],
    seats: pair(3.5, 5, 1.4), about: [{ x: 9.6, y: 4.6 }, { x: 5.4, y: 3 }], nooks: [small === 'prizes' && !rival ? nook(12, 1, 2, 1, 'wares', 'wall') : nook(11, 4, 3, 2, 'cozy', 'odd', ...(small === 'prizes' ? ['museum' as const] : []))],
    lamps: [lamp(7.5, 4.6, 2.4, 11, 0xfff0d0, 8), lamp(2.8, 3, 2.1, 8, PINK, 6), lamp(11.8, 3, 2.3, 8, COLD, 6.5), lamp(3.5, 5.6, 2.2, 5, COLD, 5)],
  }),
  ({ t, rival }, small) => { // What has been setting the prices all along.
    const wait = chairs(6, 4)
    return {
      name: 'mind', look: 'works', size: [15, 8],
      furniture: [put('mind', 4, 1), slot('cabinet', [2.4, 1.6], [2.4, 2.7]), t.luck(43) < 0.5 ? put('photo', 12, 1) : put('capsules', 12, 1), ...(rival ? [wait.row] : [put('rival', 6, 4)])],
      seats: rival ? wait.seats : [at(6.26, 5, E)], about: [small && childish(t) ? { x: 9.5, y: 6.2 } : { x: 10.2, y: 4.2 }, { x: 4.8, y: 3.6 }], nooks: [nook(2, 4, 2, 2, 'cozy'), small && childish(t) ? nook(10, 3, 4, 3, 'game') : nook(11, 4, 3, 2, 'museum', 'odd', 'cozy')],
      lamps: [lamp(7.5, 3, 2.2, 11, 0x9af0f0, 8), lamp(2.6, 3, 2.2, 7, 0xffd8a0, 6), lamp(12.2, 3, 2.2, 7, 0xffc890, 6), lamp(7.5, 5.4, 2.2, 6, COLD, 6)],
    }
  },
]
/** The smaller room, to the west of it. */
const SMALL: ((o: Lot) => Room)[] = [
  () => ({ // What all those tickets were for.
    name: 'prizes', look: 'arcade', size: [9, 8], furniture: [put('prizes', 1, 1), put('claw', 6, 1), put('till', 2, 3)], nooks: [nook(5, 4, 2, 2, 'museum', 'odd', 'cozy')], about: [{ x: 5.4, y: 3.4 }, { x: 1.6, y: 5.4 }], lamps: [lamp(3.4, 2.6, 2.3, 10, PINK, 7), lamp(6.6, 3.4, 2.1, 7, 0xffe08a, 5), lamp(3.6, 5.2, 2.2, 6, COLD, 6)],
  }),
  () => ({ // For whoever plays again tomorrow.
    name: 'bunks', look: 'soft', size: [9, 8], furniture: [put('beds', 1, 1), put('fizz', 6, 1)], nooks: [nook(2, 3, 3, 2, 'cozy')], about: [{ x: 5.8, y: 3.4 }], lamps: [lamp(2.8, 2.8, 2, 8, WARM, 6.5), lamp(6.6, 2.8, 2, 7, COLD, 5), lamp(3.6, 5.2, 2.2, 6, VIOLET, 6)],
  }),
  ({ t, game }) => ({ // Where the machines go at night, if they aren't well. The globe's shops have the cat downstairs.
    name: 'repairs', look: 'works', size: [9, 8], furniture: [put('parts', 1, 1), put(game(), 6, 1), put(game(), 7, 1), put('patient', 3, 3), ...(t.way ? [] : [put('sweeper', 1, 5, [4.6, 5.8])])], nooks: t.way ? [nook(1, 5, 3, 1, 'odd', 'museum', 'pet')] : [], about: [{ x: 6.6, y: 3.4 }, { x: 1.7, y: 3.6 }], lamps: [lamp(4, 3.8, 1.9, 10, 0xfff0c8, 6), lamp(6.8, 2.8, 2.1, 7, PINK, 5), lamp(3.6, 5.4, 2.2, 6, COLD, 6)],
  }),
]

export const colorless: Land = (t: Town): House => {
  const h = t.way ? 12 : 10, o = lot(t, h), shop = (t.way ? globe : cells)(o), play = tables(o)
  if (!o.up) return { ground: t.splendor ? [THIRD[o.third](o), shop, play] : [shop, play] }
  const wide = shop.size[0] + 8, small = t.splendor === 3 ? t.among(46, SMALL)(o) : null, large = t.among(47, LARGE)(o, small?.name ?? ''), end = !small && t.luck(48) < 0.6 ? far(t) : null
  const top: Room = end ? { ...large, size: [23, 8], furniture: [...large.furniture, ...end.furniture], lamps: [...large.lamps, ...end.lamps], nooks: [...large.nooks!, ...end.nooks], about: [...large.about!, ...end.about] } : large
  // The stairs go up along the eastern wall of the room with the tables.
  return { ground: [shop, play], upper: small ? [small, top] : [top], over: small || end ? 0 : wide - 15, stairs: wide - 3 }
}
