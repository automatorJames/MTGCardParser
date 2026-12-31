import type { Furniture } from '../../rooms/plan.ts'
import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The works: a machine that sorts, and a train that is never late, as nobody has written down when it should come. The Sprockets keep a
// post office for cards, with pigeonholes, tubes and a platform to wait on; the Ratchets have the long belt, the great wheel, and a table
// round which the biscuits go by rail. Upstairs are the dining car, which has never left, the signal box with the whole line on a table, and
// the room behind the face of the clock. What only this land has looks as art/stores/odds/works.ts has it.

const { E, S, W } = FACING
const LAMP = 0xffc070, WARM = 0xffe0b0
const style: Style = { light: LAMP, table: [{ piece: 'cog table', sits: 1.45, name: 'Bolted Table', lines: ['The tables here are bolted to the floor, because the machine shakes everything.', 'Both players have mulliganed twice. They blame the vibrations.'] }, { piece: 'cog table', sits: 1.45, name: 'Bolted Table', lines: ['The players take a turn each time the train whistles.', 'A card has slipped between the boards. It has been sending postcards.'] }] }

const odd = (key: string, x: number, y: number, on: Furniture['on'], name: string, from: [number, number], tall: number, lines: string[]): Furniture => ({ piece: `odd works ${key}`, at: [x, y], on, use: look(name, from, Math.hypot(from[0] - x, from[1] - y) + 0.35, tall, lines) })
/** Against the wall behind, three tiles from this one on. */
const wall = (key: string, x: number, name: string, tall: number, lines: string[]): Furniture => odd(key, x + 1.5, 1.4, [x, 1, x + 2, 1], name, [x + 1.5, 2.6], tall, lines)

const TUBES = (x: number) => wall('tubes', x, 'Air Tubes', 2.6, ['Letters go up these tubes with a \u201cfoomp.\u201d Nobody has asked where they come out.', 'The fourth tube is for soup. It was a long winter.', 'You put your ear to a tube, and hear a very small \u201chello?\u201d'])
const BOARD = (x: number) => wall('board', x, 'Departures', 2.5, ['Round one is late. Round two is later. Lunch is on time. Lunch is always on time.', 'A bench for waiting on. The suitcase has been waiting since spring, and has the best seat.', 'The board flaps, thinks about it, and says \u201cMAYBE.\u201d'])
const LOST = (x: number) => wall('lost', x, 'Lost Property', 2.4, ['Things that were left on the train: six umbrellas, a horn, and somebody\u2019s teeth.', 'The goose was handed in on Monday. It hasn\u2019t moved. Neither has the queue.', 'One of the bags hops now and then. The label says \u201cNOT MINE.\u201d'])
const ENGINES = (x: number) => wall('engines', x, 'Old Engines', 2.5, ['Model engines that have earned a rest. One has been taken apart to see why it was happy.', 'Each engine has a brass plate with the longest delay it ever had.', 'You say \u201cchoo.\u201d Somebody across the room says \u201cIt\u2019s \u2018chuff.\u2019\u201d'])
const LEVERS = (x: number) => wall('levers', x, 'Signal Levers', 2.4, ['Nine levers for the signals. The red one says \u201cASK FIRST,\u201d and nobody knows whom.', 'One lever moves by itself. It has been here longer than the staff.', 'A bell rings twice: \u201ctrain coming.\u201d Three times would be \u201ctrain sorry.\u201d'])
const CUCKOOS = (x: number) => wall('cuckoos', x, 'Cuckoo Clocks', 2.3, ['Five cuckoo clocks, set to five times, so that one of them is always right.', 'One of the cuckoos is a dragon. It was cheaper to make the hole bigger.', 'A half-mended clock, a sandwich and a spring. The spring is the only one still going.'])
const TROLLEY = (x: number, y: number) => odd('trolley', x, y, [Math.floor(x - 0.8), Math.floor(y), Math.floor(x + 0.8), Math.floor(y)], 'Tea Trolley', [x, Math.floor(y) + 1.6], 1.5, ['A tea trolley. The urn has been boiling since the shop opened, and has opinions.', 'The cake is under observation. It was taller this morning.', '\u201cONE CUP PER ROUND. TWO IF YOU LOST.\u201d The second cups go quickly.'])
const DRIVER: Furniture = odd('driver', 1.6, 8.4, [1, 8, 1, 8], 'Train Driver', [2.75, 8.3], 1.5, ['The train driver is a cat, and is asleep. The train hasn\u2019t noticed.', 'The cat\u2019s hat says \u201cDRIVER.\u201d The cat\u2019s face says \u201cnot now.\u201d', 'Two suitcases and a cat. All three have been going somewhere for years.'])
const TRUNKS = wall('trunks', 4, 'Unclaimed Trunks', 1.4, ['Trunks that nobody has claimed. The labels are from towns that aren\u2019t on the map.', 'A lid goes up, somebody looks to see whether it\u2019s their stop, and it isn\u2019t.', 'One of the cases is full of left socks. Somewhere there\u2019s a very calm person.'])
const CART = (x: number, y: number, from: [number, number]) => odd('cart', x, y, [Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y)], 'Parcel Cart', from, 1.6, ['A cart full of parcels. The top one has been about to fall since Monday.', '\u201cFRAGILE,\u201d says one parcel. \u201cSo am I,\u201d somebody has written under it.'])
const POST: Furniture = odd('post', 1.5, 8.45, [1, 8, 1, 8], 'Platform Clock', [2.65, 8.4], 2.3, ['This is platform two. There\u2019s no platform one. People have written in about it.', 'The clock on the post is right, which makes everybody who comes by feel late.'])
const SCALE = (x: number, y: number, from: [number, number]) => odd('scale', x, y, [Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y)], 'Deck Scale', from, 1.9, ['A scale for decks. Yours weighs as much as a guinea pig with plans.', 'The needle swings, and settles on \u201cTOO MANY LANDS.\u201d It says that to everybody.', 'A notice says that heavy decks win more. It was written by whoever sells sleeves.'])
const STAMPER = (x: number, y: number) => odd('stamper', x, y, [Math.floor(x - 0.6), Math.floor(y), Math.floor(x + 0.6), Math.floor(y)], 'Stamping Machine', [x, Math.floor(y) + 1.6], 2, ['A machine that stamps letters. It has stamped a biscuit as well, first class.', 'Bonk. A letter is now official. It doesn\u2019t look any happier.', 'A tally on the side: 9,000 letters, one thumb, one sandwich.'])
const AUTOMATON = (x: number, y: number) => odd('automaton', x, y, [Math.floor(x) - 1, Math.floor(y) - 1, Math.floor(x) + 1, Math.floor(y)], 'Clockwork Duelist', [x, Math.floor(y) + 1.6], 2.2, ['A brass gentleman who plays cards. He has been about to attack since spring.', 'He takes a card, thinks better of it, and puts it back. He\u2019s very lifelike.', 'There\u2019s nobody inside. You checked, and somebody inside said so.'])

/** The room with the counter, fifteen by ten. The Sprockets': a wall of pigeonholes, tubes, and the round machine. */
function office(up: boolean): Room {
  return {
    name: 'office', look: 'post', size: [15, 10], keeper: at(8, 2.4, S), shut: [[6, 1, 9, 2]],
    furniture: [
      { piece: 'cog counter', at: [8, 3.45], on: [6, 3, 9, 3], use: counter('Parcels Counter', [8, 4.55], 2) },
      { piece: 'cog sorter', at: [4.4, 5.95], on: [3, 5, 5, 6], use: look('Sorter', [4.4, 7.6], 2.1, 2.9, ['This machine sorts cards by color.', 'The machine stops at a gold card, and hums while it thinks.', 'You hold out your hand, and the machine tries to sort it.', 'A sign says \u201cPLEASE DON\u2019T PUT SANDWICHES IN THE MACHINE.\u201d']) },
      { piece: 'cog drawers', at: [12.6, 1.55], on: [11, 1, 13, 1], use: look('Drawers', [12.4, 2.7], 1.7, 2.2, ['There\u2019s a little drawer here for every card in the world.', 'You open a drawer, and a small bell rings.', 'One drawer is marked \u201cM.\u201d It\u2019s full of buttons. So is the one marked \u201cBUTTONS.\u201d']) },
      TUBES(1), DRIVER,
      slot('swag', [1.6, 3.9], [2.6, 3.8], Math.PI / 2), slot('packs', [13.4, 3.5], [12.4, 3.7], -Math.PI / 2), slot('precons', [13.4, 5.3], [12.4, 5.3], -Math.PI / 2), slot('album', [11, 4.6], [11, 5.65]),
      up ? CART(13.3, 8.4, [12.2, 8.4]) : slot('cabinet', [13.3, 8.4], [12.4, 8.4], -0.5),
    ],
    nooks: [nook(8, 5, 2, 2, 'odd', 'pet')], about: [{ x: 6.6, y: 4.7 }, { x: 6.5, y: 8.2 }, { x: 9.5, y: 8.2 }, { x: 12.3, y: 6.9 }],
    lamps: [lamp(5.2, 6.8, 2.6, 9, WARM), lamp(8, 3.7, 2.3, 8, LAMP), lamp(12, 4, 2.4, 8, LAMP)],
  }
}
/** The Ratchets': the boiler, the wheel that it drives, and the belt that the wheel drives. */
function engine(up: boolean): Room {
  return {
    name: 'engine', look: 'engine', size: [15, 10], keeper: at(7, 2.4, S), shut: [[5, 1, 8, 2]],
    furniture: [
      { piece: 'cog counter', at: [7, 3.45], on: [5, 3, 8, 3], use: counter('Parcels Counter', [7, 4.5], 2) },
      odd('belt', 6.5, 6, [3, 5, 9, 6], 'The Long Machine', [6.5, 7.6], 1.9, ['A belt with a box for each color. Every card gets a gentle shove at the right moment.', 'The last box says \u201cHMM.\u201d Gold cards go in there until somebody has a better idea.', 'You wave at a card going by. It\u2019s a Plains. It doesn\u2019t wave back.', 'Somebody has painted a face on the hopper. It gets more cards that way.']),
      odd('flywheel', 11.9, 1.4, [10, 1, 13, 1], 'The Great Wheel', [11.9, 2.7], 2.5, ['This wheel drives the belt, the train, and the bell for tea.', '\u201cDO NOT STOP IT.\u201d They stopped it once. It took nine people and a mattress.', 'The gauge trembles between \u201cFINE\u201d and \u201cFINE, PROBABLY.\u201d']),
      { piece: 'cog boiler', at: [1.95, 1.75], on: [1, 1, 2, 2], use: look('Boiler', [3.4, 2.5], 2, 2.6, ['The boiler drives the machine. There\u2019s a teapot on top of it.', 'The boiler goes \u201cthup,\u201d and a puff of steam comes out.', 'A needle points at the word \u201cTEA.\u201d']) },
      odd('bench', 4, 1.4, [3, 1, 4, 1], 'Workbench', [4, 2.6], 2.1, ['Where the machine is mended. Every tool has its outline, and one has only its outline.', 'A clockwork mouse runs up and down the bench. It\u2019s late for something very small.', 'There are three screws left over. There are always three screws left over.']),
      DRIVER,
      slot('swag', [1.6, 4.3], [2.6, 4.2], Math.PI / 2), slot('packs', [13.4, 3.5], [12.4, 3.7], -Math.PI / 2), slot('precons', [13.4, 5.3], [12.4, 5.3], -Math.PI / 2), slot('album', [10.9, 4.4], [10.9, 5.45]),
      up ? CART(13.3, 8.4, [12.2, 8.4]) : slot('cabinet', [13.3, 8.4], [12.4, 8.4], -0.5),
    ],
    about: [{ x: 9.8, y: 3.6 }, { x: 4.4, y: 8.3 }, { x: 11.4, y: 6.4 }, { x: 9.5, y: 8.3 }],
    lamps: [lamp(6.2, 5.6, 2.5, 9, WARM, 8), lamp(6.8, 3.5, 2.3, 7, LAMP), lamp(11.6, 3.4, 2.4, 9, LAMP, 8)],
  }
}

/** Where they play for ante, nine by ten: on a platform where no train stops, or at the table that has one. */
function platform(up: boolean): Room {
  const one = duel(4, 5.5, 0, style), two = duel(4, 7.5, 1, style)
  return { ...hall(up), name: 'platform', look: 'platform', furniture: [one.table, two.table, ...signs(up), POST, ...(up ? [] : [BOARD(1)])], chairs: [...one.chairs, ...two.chairs] }
}
function mess(up: boolean): Room {
  return {
    ...hall(up), name: 'mess', furniture: [{ piece: 'odd works express', at: [4, 6], on: [3, 4, 4, 7], use: look('Express Table', [5.9, 7.7], 2.7, 1.5, ['A train goes round between the players with tea and buns. It stops for nobody.', 'You need quick hands to eat here. The slower players have grown quite thin.', 'The sheep on the hill has seen forty tournaments, and has never been asked.']) }, ...signs(up)],
    chairs: [at(2.65, 5, E), at(5.35, 5, W), at(2.65, 6.8, E), at(5.35, 6.8, W)], nooks: up ? [] : [nook(1, 1, 3, 1, 'snack', 'wares', 'wall')],
  }
}
const signs = (up: boolean): Furniture[] => (up ? [slot('tourney', [3.7, 1.6], [3.7, 2.7]), slot('draft', [1.6, 3.4], [2.6, 3.5], 0.6), SCALE(7.4, 8.4, [6.3, 8.4])] : [slot('tourney', [5.7, 1.6], [5.7, 2.7]), slot('draft', [7.4, 3.6], [6.4, 3.8], -0.6), SCALE(7.4, 8.4, [6.3, 8.4])])
const hall = (up: boolean): Room => ({ name: '', size: [9, 10], furniture: [], marshal: up ? at(2.4, 2.4, S) : at(4.4, 2.6, S), about: up ? [{ x: 6.6, y: 6.6 }] : [{ x: 2, y: 3.4 }, { x: 7.2, y: 5.2 }], lamps: [lamp(4, 6, 2.4, 9, WARM, 8), lamp(3.6, 2.8, 2.4, 7, LAMP, 6)] })

/** The room on the other side of the counter's. */
const waiting = (): Room => ({ // For a train that is a table.
  name: 'waiting', look: 'lounge', size: [9, 10], furniture: [BOARD(1), TROLLEY(5.5, 1.6)], about: [{ x: 4.4, y: 3.4 }, { x: 5.6, y: 7.6 }, { x: 2.4, y: 3.2 }],
  nooks: [nook(1, 4, 3, 2, 'cozy'), nook(5, 4, 2, 2, 'cozy', 'pet'), nook(1, 7, 4, 1, 'odd', 'museum', 'pet')], lamps: [lamp(2.6, 3.2, 2.3, 8, LAMP), lamp(5.6, 3, 2.3, 7, WARM), lamp(3.6, 7, 2.3, 7, LAMP)],
})
const property = (): Room => ({ // What nobody has come back for, and the machine that says so in ink.
  name: 'property', look: 'lounge', size: [9, 10], furniture: [LOST(1), TRUNKS, STAMPER(5.4, 4.5)], about: [{ x: 4.4, y: 3.2 }, { x: 5.6, y: 8 }, { x: 6.6, y: 3.2 }],
  nooks: [nook(1, 4, 3, 1, 'museum', 'odd'), nook(1, 7, 4, 1, 'museum', 'odd', 'pet')], lamps: [lamp(2.6, 3, 2.3, 8, LAMP), lamp(5.4, 3.6, 2.2, 7, WARM), lamp(3.6, 6.6, 2.3, 7, LAMP)],
})
const parcels = (): Room => ({ // The children have it, and it's signed for.
  name: 'parcels', size: [9, 10], furniture: [odd('fort', 3, 1.5, [1, 1, 4, 1], 'Parcel Castle', [3, 2.65], 2, ['A castle made of parcels. They were to be delivered on Tuesday. They have been conquered.', '\u201cNO GROWNUPS,\u201d says the sign. The periscope turns to look at you, and lingers.', 'A small voice from inside asks for the password. It isn\u2019t \u201cplease.\u201d'])], about: [{ x: 6.6, y: 3.2 }, { x: 5.8, y: 8 }, { x: 6.7, y: 5.2 }],
  nooks: [nook(5, 1, 2, 1, 'wares', 'wall'), nook(1, 3, 5, 4, 'game'), nook(1, 7, 4, 1, 'odd', 'pet')], lamps: [lamp(3.2, 3, 2.4, 9, LAMP, 8), lamp(5, 6.4, 2.4, 8, WARM, 8)],
})
const challenger = (): Room => ({ // He plays whoever sits down, and has all day.
  name: 'challenger', size: [9, 10], furniture: [AUTOMATON(3.5, 4.4)], about: [{ x: 5.8, y: 3.2 }, { x: 5.6, y: 8 }, { x: 1.7, y: 5.8 }],
  nooks: [nook(1, 1, 3, 1, 'museum', 'wares', 'wall'), nook(5, 1, 2, 1, 'wares', 'wall', 'snack'), nook(5, 4, 2, 2, 'cozy', 'pet'), nook(1, 7, 4, 1, 'odd', 'museum', 'pet')], lamps: [lamp(3.6, 4.8, 2.3, 10, WARM, 7), lamp(5.4, 2.4, 2.2, 6, LAMP, 6), lamp(3.4, 7.6, 2.2, 6, LAMP, 6)],
})

/** Upstairs, eight deep. The dining car has a window to every table, and a country behind it that is wound round by hand. */
const booth = (x: number, on: Furniture['on']): Furniture => odd('booth', x, 1.9, on, 'Window Table', [x, 3.4], 1.5, ['A table by the window. The seats are soft, and so are most of the blocks.', 'Somebody has scratched \u201cI WAS TAPPED HERE\u201d into the paint.'])
const car = (): Room => ({
  name: 'car', look: 'car', size: [15, 8],
  furniture: [
    booth(3, [1, 1, 4, 2]), odd('view', 6, 1.9, [5, 1, 7, 2], 'The View', [6, 3.4], 2.2, ['The dining car has never moved. The country is on a roller, and is pulled past the windows.', 'There goes a sheep. There goes the same sheep.', 'You feel a little travel-sick, which is a compliment to whoever painted it.']), booth(9, [8, 1, 10, 2]),
    slot('cabinet', [11.5, 1.6], [11.5, 2.7]), TROLLEY(3.4, 4.5),
    { piece: 'cog table', at: [7.5, 4.6], on: [6, 4, 8, 4], use: look('Bolted Table', [7.5, 5.7], 1.5, 1.3, ['This table is bolted down as well, in case the car should ever leave.', 'They play for the seat by the window.'], 'Watch the game') },
  ],
  seats: [at(6.05, 4.6, E), at(8.95, 4.6, W), at(2.02, 1.95, E), at(3.98, 1.95, W), at(8.02, 1.95, E), at(9.98, 1.95, W)], about: [{ x: 12.6, y: 3.4 }, { x: 5, y: 3.4 }],
  nooks: [nook(12, 1, 2, 1, 'snack', 'wares'), nook(10, 4, 3, 2, 'cozy', 'pet', 'odd')], lamps: [lamp(3, 3, 2.3, 8, WARM), lamp(8, 3.6, 2.4, 9, WARM, 8), lamp(12, 3, 2.3, 7, LAMP)],
})
/** What is before the head of the stairs: children, or as much as would fit in their place. */
const corner = (t: Town) => (childish(t) ? [nook(10, 3, 4, 3, 'game', 'cozy')] : [nook(10, 3, 3, 2, 'cozy', 'odd'), nook(13, 3, 1, 1, 'pet', 'museum')])
/** The signal box, from which one sees the yard; and the line itself, smaller, so that something on it is where it should be. */
const box = (t: Town, wide: 15 | 23): Room => ({
  name: 'box', look: 'signal', size: [wide, 8],
  furniture: [
    odd('layout', 7.5, 4.3, [5, 3, 9, 5], 'The Whole Line', [7.5, 6.4], 1.7, ['The whole railway on one table. These trains are on time, as nobody is on them.', 'There\u2019s a card shop in the little town. In its window there\u2019s a table with a railway on it.', 'The mountain has snow on it. It\u2019s sugar. Somebody has been climbing it with a spoon.']),
    ENGINES(1), slot('cabinet', [5.5, 1.6], [5.5, 2.6]), LEVERS(8), ...(wide === 23 ? [AUTOMATON(17.5, 4.4)] : []),
  ],
  about: [{ x: 4.2, y: 3.6 }, { x: 10.6, y: 6.2 }, { x: 7.4, y: 2.5 }],
  nooks: [nook(12, 1, 2, 1, 'wares', 'snack', 'wall'), nook(2, 3, 2, 2, 'cozy', 'pet'), ...corner(t), ...(wide === 23 ? [nook(15, 1, 3, 1, 'museum', 'wares'), nook(19, 1, 2, 1, 'wall', 'wares')] : [])],
  lamps: [lamp(7.5, 4.2, 2.6, 11, WARM, 8), lamp(2.8, 3, 2.3, 7, LAMP), lamp(12, 3.2, 2.3, 8, LAMP), ...(wide === 23 ? [lamp(17.8, 3.8, 2.3, 10, WARM, 8)] : [])],
})
/** Behind the face of the clock in the tower, by whose light the best games are played. */
const tower = (t: Town): Room => ({
  name: 'tower', look: 'clock', size: [15, 8],
  furniture: [
    odd('clock', 7.5, 1.4, [6, 1, 8, 1], 'The Town Clock', [7.5, 2.65], 2.9, ['The town clock, from behind. In here time runs backward, but the rounds are still fifty minutes.', '\u201cMIND YOUR HEAD.\u201d The pendulum has the right of way.', 'Tock. You wait a moment, and are given the tick as well.']),
    { piece: 'cog table', at: [7.5, 4.3], on: [6, 3, 8, 4], use: look('Finals Table', [7.5, 5.4], 1.5, 1.3, ['The table for finals. Whoever is slow to block is looked at by a very large clock.', 'The hands\u2019 shadows cross the table once an hour. Everybody lifts their cards.']) },
    CUCKOOS(10), slot('cabinet', [5.4, 1.6], [5.4, 2.7]), AUTOMATON(3.4, 2.4),
  ],
  seats: [at(6.05, 4.3, E), at(8.95, 4.3, W)], about: [{ x: 9.6, y: 6.2 }, { x: 5.4, y: 6.3 }],
  nooks: [nook(2, 4, 1, 1, 'pet', 'museum'), ...corner(t)], lamps: [lamp(7.5, 2.6, 2.4, 13, 0xffe2a8, 9), lamp(3.4, 3.6, 2.2, 7, LAMP), lamp(11.6, 3.2, 2.2, 8, LAMP)],
})

/** Beside them in the grandest: the letters that nobody could read the address of, or what was left on the train. */
const letters = (t: Town): Room => ({
  name: 'letters', look: 'letters', size: [9, 8], furniture: [...(t.way ? [TUBES(1)] : []), CART(6.1, 3.6, [6.1, 4.7]), odd('letters', 3.5, 3.95, [2, 3, 4, 4], 'Dead Letters', [3.5, 5.6], 1.8, ['Letters that couldn\u2019t be delivered. The clerk who sorts them is in there somewhere, asleep.', 'You read one: \u201cDear sir, your deck is ready.\u201d It\u2019s from before there were decks.', 'The heap breathes in. One letter goes up. The heap breathes out.']), STAMPER(5.9, 1.5)],
  nooks: t.way ? [] : [nook(1, 1, 3, 1, 'museum')], about: [{ x: 6.9, y: 6.6 }], lamps: [lamp(3.4, 5.2, 2.5, 6, WARM, 7), lamp(5.8, 2.8, 2.1, 6, LAMP, 6)],
})
const luggage = (_: Town): Room => ({
  name: 'luggage', look: 'lounge', size: [9, 8], furniture: [LOST(1), TRUNKS], about: [{ x: 6.3, y: 2.9 }],
  nooks: [nook(2, 3, 4, 3, 'game', 'cozy', 'odd')], lamps: [lamp(2.8, 3, 2.3, 8, LAMP), lamp(5.2, 4, 2.2, 8, WARM)],
})

export const works: Land = (t: Town): House => {
  const up = t.splendor > 1, shop = t.way ? engine(up) : office(up), play = (t.luck(11) < 0.75 ? t.way === 1 : t.way === 0) ? mess(up) : platform(up)
  if (!up) return { ground: t.splendor ? [(childish(t) && t.luck(14) < 0.5 ? parcels : t.among(12, t.way ? [challenger, property] : [waiting, property]))(), shop, play] : [shop, play] }
  // The box is in either family's; the car is the Sprockets' alone and the tower the Ratchets'.
  const line = t.luck(12) < 0.4, long = line && t.splendor === 2 && t.luck(13) < 0.6, top = line ? box(t, long ? 23 : 15) : t.way ? tower(t) : car()
  return { ground: [shop, play], upper: t.splendor === 3 ? [(t.luck(15) < 0.6 ? letters : luggage)(t), top] : [top], over: t.splendor === 3 || long ? 0 : 8, stairs: 20 }
}
