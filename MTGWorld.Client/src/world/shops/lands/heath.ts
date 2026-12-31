import type { Furniture } from '../../rooms/plan.ts'
import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look } from '../uses.ts'

// The heath: where one comes in out of the wind. The Lintwhistles' shops are a grandmother's house, built around a sheep who is asleep: a hearth
// to play by, tea, lambs, a fort of blankets, and upstairs a quilt with a card for every piece, or a bed with somebody in it. The Threadgolds'
// are a winder's shed about a ball of wool as big as a hut: socks, vats of dye, a wheel, and upstairs a machine that knits one sock for ever, or the kites.

const { E, S, W } = FACING
const WARM = 0xffd0a0, HEARTH = 0xff9a50, VIOLET = 0xe8c0ff, STORM = 0xc8b8ff
const style: Partial<Style> = { table: [
  { piece: 'wool table', sits: 1.45, name: 'Table with a Cozy', lines: ['The dice on this table are wearing little woolen hats.', 'The tablecloth is knitted. Tapped cards leave a dent in it, so nobody can cheat.'] },
  { piece: 'wool table', sits: 1.45, name: 'Table with a Cozy', lines: ['Two people are playing cards in mittens. It takes them a long time to draw a card.', 'Both players have a blanket over their knees. They have agreed not to attack until it\u2019s warmer.'] },
] }

type On = Furniture['on']
/** A thing that only the heath has (art/stores/odds/heath.ts): its key, its middle, its tiles, its name, from where it is looked at, how near one has to be, how tall it is, and what there is to read. */
const own = (key: string, middle: [number, number], on: On, name: string, from: [number, number], reach: number, tall: number, lines: string[], prompt?: string): Furniture => ({ piece: `odd heath ${key}`, at: middle, on, use: look(name, from, reach, tall, lines, prompt) })

/** What stands along a wall, two tiles wide, by its western tile. */
const WIDE: Record<string, [string, number, string[]]> = {
  socks: ['Odd Socks', 2.5, ['Odd socks, at half price. For the full price you still only get one.', 'Each of these socks has lost the other one. Two of them have been seen together, but it isn\u2019t official.', 'A striped sock with a note pinned to it: \u201cLEFT. OR RIGHT, FROM BEHIND.\u201d']],
  quilts: ['Folded Quilts', 2.4, ['Quilts, folded, with the shop\u2019s cat on top. The cat comes with the top one, or you can wait.', 'A quilt made of eighty old playmats. It\u2019s warm, but it slides off the bed.', 'You lift a corner to see the price. The cat puts a paw on it.']],
  sweaters: ['Sweaters for Beasts', 2, ['A sweater with three necks, for a hydra. There\u2019s a ball of wool in the pocket, in case it needs a fourth.', 'The long one is for a wurm. It has no sleeves, and it took a whole winter.', 'A label says \u201cDRAGONS: PLEASE ASK FOR WOOL THAT DOESN\u2019T BURN.\u201d']],
  buttons: ['Buttons and Dice', 2.2, ['Jars of buttons. Players use them as counters, and then somebody\u2019s coat won\u2019t close.', 'Knitted dice. They land softly, on whatever they like.', 'A jar labeled \u201cEYES (TEDDY BEAR).\u201d It\u2019s good that somebody wrote the second part.']],
  carding: ['Carding Bench', 1.9, ['A bench for carding, which means combing wool. People keep bringing the wrong sort of cards.', 'There\u2019s a Forest stuck in the drum. It has never been so fluffy.', 'The sign says \u201cCARDING.\u201d Under it, smaller: \u201cNo. The other kind.\u201d']],
}
/** And those of one tile. */
const SMALL: Record<string, [string, number, string[]]> = {
  moth: ['The Moth', 1.5, ['This is the Moth. In one night it ate nine sweaters, two playmats and a judge\u2019s hat.', 'The glass is thick, and the lid is tied down. The Moth is looking at your cloak.']],
  first: ['The First Sock', 1.5, ['The sock that the great ball of wool was begun with. The other one is still in the middle.', 'An old gray sock under glass. The label says \u201cDO NOT TOUCH,\u201d and also \u201cDO NOT SMELL.\u201d']],
  lamb: ['Lamb in a Basket', 1.2, ['A lamb in a basket. It looks out, sees that you\u2019re still here, and is very pleased.', 'The lamb has been told to sleep. It has been told four times.']],
  swift: ['Wool Winder', 1.4, ['A winder for wool, going round and round. The shop\u2019s cat was dizzy for a week.', 'You put a finger on the winder, and it stops. You take it away quickly, and nobody has seen.']],
  umbrellas: ['Umbrellas', 1.7, ['Umbrellas, as they come back from outdoors. The wind here turns them inside out for free.', 'The striped umbrella has been to the next town and back. Its owner only got as far as the gate.']],
  cactus: ['Knitted Cactus', 1.7, ['A knitted cactus. It needs no water, and it\u2019s very hard to sit on by mistake.', 'Somebody has watered the knitted cactus. It has been damp since May.']],
  queue: ['Sheep in the Line', 1.5, ['A sheep is waiting in line. She has a number, a basket and three cards to sell.', 'Her number is 9. The shop has been serving number 8 since Tuesday.', 'The sheep lets you go first. She\u2019s only here for the warmth.']],
}
/** What a town's shop has of these, each once: they are drawn one after another in an order that is the town's own. */
function chest(t: Town, not: string[] = []) {
  const order = (all: object, salt: number) => Object.keys(all).filter(k => !not.includes(k)).sort((a, b) => t.luck(salt + a.length * 7 + a.charCodeAt(0)) - t.luck(salt + b.length * 7 + b.charCodeAt(0))), two = order(WIDE, 40), one = order(SMALL, 300)
  return {
    /** Along the wall behind, on this tile and the next one. */
    wide(x: number): Furniture { const k = two.shift()!, [name, tall, lines] = WIDE[k]; return own(k, [x + 1, 1.4], [x, 1, x + 1, 1], name, [x + 1, 2.6], 1.5, tall, lines) },
    small(x: number, y: number, from: [number, number] = [x + 0.5, y + 1.6]): Furniture { const k = one.shift()!, [name, tall, lines] = SMALL[k]; return own(k, [x + 0.5, y + 0.5], [x, y, x, y], name, from, 1.4, tall, lines) },
  }
}
type Chest = ReturnType<typeof chest>
/** On the wall behind of one room of each shop. */
const CLOCK = (x: number): Furniture => own('clock', [x + 0.5, 1.4], [x, 1, x, 1], 'Sheep Clock', [x + 0.5, 2.6], 1.4, 2.6, ['A cuckoo clock without a cuckoo. A sheep comes out and says \u201cbaa,\u201d and that\u2019s as exact as it gets.', 'The clock says that it\u2019s half past baa.', 'The sheep in the clock is late. She has the longest way to work of anybody here.'])

const DUCHESS = look('Duchess', [6.5, 8.6], 2.3, 1.9, ['A very big sheep called Duchess. She\u2019s asleep, and the shop was built around her.', 'You lean on Duchess. She\u2019s soft and warm.', 'Duchess snores. Nobody minds.', 'Duchess opens one eye, sees you, and goes back to sleep.'], 'Lean on Duchess')
const BALL = look('Ball of Wool', [3, 4.6], 2.4, 2.9, ['A ball of wool as big as a hut. It took thirty years to wind.', 'The giant ball of wool turns slowly. Nobody is turning it.', 'Somebody lost a deck in the middle of this ball of wool. They still know every card in it.', 'You look for the end of the thread. It goes under the counter, through the wall and into the next town.'])
const COZY = (from: [number, number], n: number) => look('Table with a Cozy', from, 1.6, 1.2, style.table![n].lines)

/** A table to sort socks at, with somebody at either end. */
const PAIRS = own('pairs', [9.95, 6.75], [9, 6, 10, 7], 'Sock Table', [9.95, 8.5], 2, 1.3, ['A table heaped with odd socks. You turn over two, and if they match, you keep them. Nobody has kept any.', 'Something in the heap of socks looks at you. You decide that it was a button.', 'The record is one pair in an afternoon. The winner is still wearing it.'], 'Watch the game')
const WHEEL = (x: number): Furniture => own('wheel', [x, 2.2], [Math.floor(x - 1), 1, Math.floor(x - 1) + 2, 2], 'Spinning Wheel', [x, 3.7], 1.8, 2.1, ['A spinning wheel. Whoever pricks a finger on it sleeps for a hundred years, or until lunch.', 'The wheel turns by itself, and the thread gets longer. It\u2019s next week\u2019s socks.', 'Somebody has asked for gold thread out of straw. The answer on the note is \u201cTHAT\u2019S A DIFFERENT SHOP.\u201d'])
/** Whether the wheel stands in the room with the counter. */
const wheels = (t: Town) => t.luck(58) < 0.4

/** The Lintwhistles' room with the counter, fifteen by eleven, with Duchess in the middle of it. */
function fold(t: Town, up: boolean, c: Chest): Room {
  const sorts = t.luck(59) < 0.5
  return {
    name: 'fold', size: [15, 11], shut: [[4, 1, 8, 2]], keeper: at(6.5, 2.35, S),
    furniture: [
      { piece: 'wool counter', at: [6.5, 3.45], on: [4, 3, 8, 3], use: counter('Woolly Counter', [6.5, 4.6], 2) },
      { piece: 'wool shelf', at: [6.5, 1.25], on: [4, 1, 8, 1] },
      { piece: 'wool sheep', at: [6.3, 6.9], on: [5, 6, 7, 7], use: DUCHESS },
      wheels(t) ? WHEEL(11.5) : own('scarf', [11.5, 1.9], [10, 1, 12, 2], 'The Scarf', [11.5, 3.5], 1.9, 1.9, ['Granny\u2019s scarf. It begins on this chair, goes over the floor and leaves by the window.', 'The needles are knitting by themselves. They were told to go on until Granny is back from the counter.', 'Somebody once walked along the scarf to look for its end. They sent a postcard.']),
      ...(up ? [c.wide(1)] : [CLOCK(3)]), t.luck(51) < 0.5 ? own('queue', [4.4, 4.6], [4, 4, 4, 4], SMALL.queue[0], [4.4, 5.6], 1.4, 1.6, SMALL.queue[2]) : c.small(4, 4),
      { piece: 'wool basket', at: [8.5, 9.4], on: [8, 9, 8, 9], use: look('Basket of Wool', [7.4, 9.5], 1.5, 1.4, ['Balls of wool for sale. A sign says \u201cONE COIN EACH.\u201d', 'You pull at a thread, and something in the basket pulls back.']) },
      { piece: 'wool table', at: [2.9, 6.9], on: [2, 6, 3, 7], use: COZY([2.9, 8.2], 0) }, sorts ? PAIRS : { piece: 'wool table', at: [9.95, 6.5], on: [9, 6, 10, 6], use: COZY([9.95, 7.7], 1) },
      slot('packs', [1.6, 3.7], [2.6, 3.7], Math.PI / 2), slot('swag', [1.6, 5.1], [2.6, 5.2], Math.PI / 2), slot('album', [9.7, 3.7], [9.7, 4.8], 0.2), slot('precons', [13.4, 4.8], [12.4, 4.9], -Math.PI / 2),
      ...(up ? [c.small(13, 9, [12.3, 9.4])] : [slot('cabinet', [13.3, 9.4], [12.4, 9.4], -0.5)]),
    ],
    nooks: up ? [] : [nook(1, 1, 2, 1, 'snack', 'wares', 'wall')], seats: [at(1.45, 6.75, E), at(4.35, 6.9, W), at(8.4, sorts ? 6.75 : 6.5, E), at(11.5, sorts ? 6.75 : 6.5, W)], about: [{ x: 8.4, y: 5.2 }, { x: 11.8, y: 4.4 }],
    lamps: [lamp(4, 4.6, 2.2, 8, WARM), lamp(9, 4.6, 2.2, 8, WARM), lamp(6.5, 8.2, 2.6, 7, 0xf0c0ff, 8), lamp(11.6, 3, 1.9, 6, 0xffc080, 5)],
  }
}
/** The Threadgolds', as large, with the ball in the corner where it came to rest. */
function winders(t: Town, up: boolean, c: Chest): Room {
  const sorts = t.luck(59) < 0.6
  return {
    name: 'winders', size: [15, 11], shut: [[6, 1, 10, 2]], keeper: at(8, 2.35, S),
    furniture: [
      { piece: 'wool counter', at: [8, 3.45], on: [5, 3, 10, 3], use: counter('Woolly Counter', [8, 4.6], 2) },
      { piece: 'wool shelf', at: [8, 1.25], on: [6, 1, 10, 1] },
      { piece: 'wool ball', at: [2.55, 2.45], on: [1, 1, 3, 3], use: BALL },
      wheels(t) ? WHEEL(12.3) : { piece: 'wool loom', at: [12.4, 1.9], on: [11, 1, 13, 2], use: look('Loom', [12.2, 3.5], 1.8, 2.3, ['Somebody is weaving a giant card out of wool.', 'The loom works by itself, pushed by the wind from the window.', 'The words on the woolen card have been unpicked and done again. It\u2019s hard to weave an exception.']) },
      { piece: 'wool table', at: [4.1, 7.6], on: [3, 7, 4, 7], use: COZY([4.1, 8.8], 0) },
      sorts ? PAIRS : { piece: 'wool table', at: [9.95, 6.5], on: [9, 6, 10, 6], use: COZY([9.95, 7.7], 1) },
      { piece: 'wool basket', at: [1.75, 9.3], on: [1, 9, 1, 9], use: look('Basket of Wool', [2.9, 9.5], 1.5, 1.4, ['Balls of wool for sale. A sign says \u201cONE COIN EACH, OR SWAP FOR A SOCK.\u201d', 'You pull at a thread, and something in the basket pulls back.']) },
      slot('swag', [1.6, 5.4], [2.6, 5.4], Math.PI / 2), slot('album', [5, 4.9], [5, 5.9], 0.2), slot('packs', [13.4, 4.2], [12.4, 4.4], -Math.PI / 2), slot('precons', [13.4, 5.6], [12.4, 5.5], -Math.PI / 2),
      ...(up ? [c.small(13, 9, [12.3, 9.4])] : [slot('cabinet', [13.3, 9.4], [12.4, 9.4], -0.5)]),
    ],
    seats: [at(2.65, 7.6, E), at(5.55, 7.6, W), at(8.4, sorts ? 6.75 : 6.5, E), at(11.5, sorts ? 6.75 : 6.5, W)], about: [{ x: 6.6, y: 5.2 }, { x: 10.6, y: 4.8 }],
    lamps: [lamp(3.2, 4.4, 2.6, 8, VIOLET, 7), lamp(8, 4.7, 2.2, 9, WARM), lamp(12, 3.6, 2.2, 6, WARM, 6), lamp(7.5, 7.8, 2.5, 7, WARM, 8)],
  }
}

const CHAIR: Furniture = { piece: 'odd reading', at: [2, 4], on: [1, 3, 2, 4], use: look('Armchair', [2, 5.5], 1.7, 1.8, ['Granny\u2019s armchair. Nobody else sits in it. The cushion remembers.', 'A rulebook lies open on the armchair, with a biscuit to mark the page.']) }
/** Where the four play who duel for ante: by the hearth, or below the drying socks. */
function players(t: Town, up: boolean, c: Chest): Room {
  const warm = t.way === 0, one = duel(4, 6.5, 0, style), two = duel(4, 8.5, 1, style), loud = !up && childish(t) && t.luck(52) < 0.75
  return {
    name: warm ? 'hearth' : 'drying', size: [9, 11],
    furniture: [
      one.table, two.table,
      warm ? own('hearth', [2, 1.4], [1, 1, 2, 1], 'Hearth', [2, 2.65], 1.6, 2.5, ['A hearth with a kettle over it. Whoever sits nearest plays slowest.', 'The stockings are hung up by name. One of them says \u201cBYE.\u201d', 'The picture shows the first card ever sold here, done in wool. It was a sheep then, too.', 'The trophy on the shelf is for knitting. It\u2019s wearing a cozy.']) : c.wide(1),
      slot('tourney', up ? [3.6, 1.6] : [5.7, 1.6], up ? [3.6, 2.7] : [5.7, 2.7]), slot('draft', up ? [1.6, 3.8] : [7.4, 3.6], up ? [2.7, 4] : [6.4, 3.8], up ? 0.6 : -0.6),
      ...(up ? [c.small(7, 7)] : []), ...(loud || up || !warm ? [] : [CHAIR]),
    ],
    marshal: up ? at(4.3, 3.5, S) : at(4.4, 2.7, S), chairs: [...one.chairs, ...two.chairs],
    nooks: up ? [] : [nook(7, 5, 1, 1, 'pet', 'museum'), ...(loud ? [nook(1, 3, 4, 3, 'game')] : warm ? [] : [nook(1, 3, 3, 2, 'cozy', 'odd')])], about: up ? [] : [{ x: 6.2, y: 4.9 }],
    lamps: [lamp(4, 7.6, 2.3, 9, WARM, 8), warm ? lamp(2, 2.3, 0.9, 9, HEARTH, 6) : lamp(2.4, 2.7, 2.1, 7, VIOLET, 6), lamp(4.6, 3.4, 2.3, 6, WARM, 6)],
  }
}

/** The land's rooms of nine, that are as deep as the ground floor (eleven) or as the upper one (eight): a tearoom, a pen, a fort, the vats and the wheel. */
const TEA = (x: number, y: number): Furniture => own('tea', [x, y], [Math.floor(x) - 1, Math.floor(y), Math.floor(x), Math.floor(y)], 'Tea for Two', [x, y + 1.15], 1.4, 1.6, ['A table laid for tea, with a game going on between the cups. Somebody has tapped a biscuit.', 'Three floors of cakes. The top one is for whoever wins, so they look at each other\u2019s hands a lot.', 'One player has a scone in play. The other is reading the rules to see whether it can block.'])
const tearoom = (h: number, c: Chest): Room => ({
  name: 'tearoom', size: [9, h],
  furniture: [
    own('teapot', [2.05, 2.05], [1, 1, 2, 2], 'The Teapot', [2.1, 3.6], 1.9, 2, ['A teapot as big as a cow, in a knitted cozy. There\u2019s a tap, because nobody can lift it.', 'The tea has been standing since the shop opened. It\u2019s strong enough to stand without the pot.', 'A sign says \u201cONE CUP PER DUEL.\u201d Some of these duels are only about the cup.']),
    own('dresser', [5.5, 1.4], [4, 1, 6, 1], 'Dresser', [5.5, 2.6], 1.5, 2.5, ['A dresser full of cups. Each has a chip in it, and Granny knows whose fault each chip was.', 'There\u2019s a cake on the dresser with one slice gone. There are nine suspects.', 'The tin says \u201cBISCUITS.\u201d It\u2019s full of thread. It\u2019s always full of thread.']),
    TEA(4, 4.6), ...(h > 8 ? [TEA(4.1, 7.6), c.small(1, 5), c.small(1, 8), c.small(6, 5)] : []),
  ],
  seats: [at(2.65, 4.6, E), at(5.35, 4.6, W), ...(h > 8 ? [at(2.75, 7.6, E), at(5.45, 7.6, W)] : [])], about: [{ x: 3.4, y: 3 }],
  lamps: [lamp(2.2, 3.2, 1.9, 8, HEARTH, 6), lamp(4.6, 4.4, 2.3, 9, WARM, 7), ...(h > 8 ? [lamp(4, 7.4, 2.2, 7, WARM, 7)] : [])],
})
const barn = (h: number, c: Chest): Room => ({
  name: 'barn', size: [9, h],
  furniture: [
    own('pen', [3, 2.05], [1, 1, 4, 2], 'Pen', [3, 3.6], 1.9, 1.7, ['A pen for the lambs, in the middle of a card shop. They were only meant to stay for one night.', 'Three lambs in hats. They hop until they fall over, and then they hop again.', 'The sign says \u201cPLEASE WIPE HOOVES.\u201d The sheep can\u2019t read it, and the players don\u2019t.'], 'Look at the lambs'),
    c.wide(6), CARDSHEEP(3.6, h > 8 ? 5.9 : 5),
    ...(h > 8 ? [c.small(1, 8)] : []),
  ],
  nooks: h > 8 ? [nook(3, 8, 3, 1, 'pet', 'museum')] : [], about: [{ x: 6.3, y: 3.7 }, ...(h > 8 ? [{ x: 6.3, y: 6 }] : [])],
  lamps: [lamp(3, 3, 2.3, 9, WARM, 7), lamp(3.6, h > 8 ? 6 : 5, 2.2, 7, WARM, 7), lamp(6.6, 2.4, 2, 5, STORM, 5)],
})
/** Two sheep, who play. Three tiles by two, by their middle. */
function CARDSHEEP(x: number, y: number): Furniture {
  const u = Math.floor(x - 1.5), v = Math.floor(y - 0.6)
  return own('players', [x, y], [u, v, u + 2, v + 1], 'Two Sheep at Cards', [x, v + 2.5], 1.9, 1.7, ['Two sheep are playing cards. Neither has moved since you came in, and both think they\u2019re winning.', 'The sheep in the red hat has eaten its own creatures. It says that they\u2019re in the graveyard now.', 'The stake is a bucket of cabbage. It gets smaller during the duel.', 'You look at one sheep\u2019s hand. It\u2019s all Plains, and it looks delicious.'], 'Watch the sheep')
}
const fort = (h: number, c: Chest): Room => ({
  name: 'fort', size: [9, h],
  furniture: [
    own('fort', [3, 2], [1, 1, 4, 2], 'Blanket Fort', [4.9, 3.4], 2.5, 2.3, ['A fort made of quilts, two chairs and a broom. It has never been taken.', 'Somebody is looking at you out of the fort. They want to know the password, and they\u2019ve forgotten it too.', 'The sign says \u201cNO GROWNUPS.\u201d There\u2019s a hole in the wall for passing in biscuits.']),
    c.wide(6), ...(h > 8 ? [c.small(1, 8)] : []),
  ],
  nooks: [nook(1, 3, 5, h > 8 ? 4 : 3, 'game'), ...(h > 8 ? [nook(3, 8, 3, 1, 'pet', 'museum')] : [])], about: [{ x: 6.6, y: 3.6 }],
  lamps: [lamp(3, 2.5, 0.8, 2.6, 0xffd080, 4), lamp(3.6, 4.6, 2.3, 9, WARM, 8), lamp(6.4, 2.6, 2.1, 6, STORM, 6)],
})
const dyeworks = (h: number, c: Chest): Room => ({
  name: 'dyeworks', size: [9, h],
  furniture: [
    own('vats', [3.5, 2], [1, 1, 5, 2], 'Dye Vats', [3.5, 3.6], 1.9, 2.4, ['Five vats of dye, one for each color of card. Please don\u2019t dip your cards to change them.', 'The black vat isn\u2019t bubbling. It\u2019s only waiting.', 'The green is made of moss, the red of beetroot. Nobody will say what the blue is made of.', 'The white vat is full of milk. It was quicker than looking for white dye.']),
    c.wide(6),
    own('dipped', [3.6, h > 8 ? 5.5 : 5], [3, h > 8 ? 5 : 4, 4, h > 8 ? 5 : 4], 'Rainbow Sheep', [3.6, h > 8 ? 6.6 : 6.2], 1.4, 1.5, ['This sheep fell into all five vats. He goes into any deck now.', 'The sheep shakes himself. You have a green ear, and it will be gone by spring.', 'Moths have never touched him. They don\u2019t know where to start.'], 'Pet the sheep'),
    c.small(1, h > 8 ? 5 : 4), ...(h > 8 ? [c.small(1, 8)] : []),
  ],
  nooks: h > 8 ? [nook(3, 8, 3, 1, 'museum', 'pet')] : [], about: [{ x: 6.3, y: 3.7 }, { x: 5.4, y: h > 8 ? 7.4 : 4.6 }],
  lamps: [lamp(1.8, 3, 1.9, 7, 0xb8d8ff, 6), lamp(4.8, 3, 1.9, 8, 0xffb090, 6), lamp(4.4, h > 8 ? 6.4 : 5, 2.3, 8, WARM, 8)],
})
const spinnery = (h: number, c: Chest): Room => ({
  name: 'spinnery', size: [9, h],
  furniture: [
    WHEEL(2.6),
    c.wide(5), h > 8 ? c.small(1, 5) : c.small(5, 3), ...(h > 8 ? [c.small(1, 8)] : []),
  ],
  nooks: [nook(2, 4, 3, 2, 'odd'), ...(h > 8 ? [nook(3, 8, 3, 1, 'pet', 'museum')] : [])].map((n): NonNullable<Room['nooks']>[number] => (h > 8 && n.at[1] === 4 ? { ...n, at: [3, 5] } : n)), about: [{ x: 4.7, y: 3.6 }, { x: 6.3, y: h > 8 ? 6.6 : 5.6 }],
  lamps: [lamp(2.8, 3.2, 2.2, 9, WARM, 7), lamp(6, 2.6, 2, 6, STORM, 6), lamp(3.8, h > 8 ? 6.4 : 5.2, 2.2, 8, WARM, 7)],
})

/** Which of the rooms of nine a town has: its family's, or half of the time, where there are children, the fort. */
const third = (t: Town, h: number, c: Chest): Room => (childish(t) && t.luck(53) < 0.5 ? fort : t.among(54, t.way ? (wheels(t) ? [dyeworks] : [dyeworks, spinnery]) : [tearoom, barn]))(h, c)

const CABINET = slot('cabinet', [10.5, 1.6], [10.5, 2.7])
const WINDOW = (x: number): Furniture => own('storm', [x, 1.4], [Math.floor(x) - 1, 1, Math.floor(x) + 1, 1], 'Window Seat', [x, 2.65], 1.5, 2.4, ['A seat in the window, for watching the storm. It has been about to rain on the heath for four hundred years.', 'Lightning! You count until the thunder comes. It\u2019s late, as always.', 'That tree outside grew sideways. Everybody here gives directions by it.'], 'Watch the weather')
/** Upstairs, eight deep, with the glass cabinet. The far end of a long one is a room for whoever is young, or for two sheep. */
function above(t: Town, wide: 15 | 23, c: Chest): Room {
  const long = wide === 23, kids = childish(t) && t.luck(55) < 0.8, far: Partial<Room> = long ? { furniture: [...(kids ? [] : [CARDSHEEP(18.5, 4.3)]), c.wide(19)], nooks: [nook(15, 1, 3, 1, 'museum', 'wares', 'wall'), ...(kids ? [nook(16, 3, 5, 3, 'game')] : [])], lamps: [lamp(18.5, 4, 2.4, 9, WARM, 8)], about: [{ x: 15.4, y: 4.2 }] } : {}
  const room = (t.way ? [mill, loft] : [quilting, bedroom])[t.luck(56) < 0.5 ? 0 : 1](t, c)
  return { ...room, size: [wide, 8], furniture: [CABINET, ...room.furniture, ...(far.furniture ?? [])], nooks: [...(room.nooks ?? []), ...(far.nooks ?? [])], lamps: [...room.lamps, ...(far.lamps ?? [])], about: [...(room.about ?? []), ...(far.about ?? [])] }
}
/** The Lintwhistles' best room: the quilt. */
const quilting = (_: Town, c: Chest): Room => ({
  name: 'quilts', size: [15, 8],
  furniture: [
    own('quilt', [7.2, 4.3], [4, 3, 9, 4], 'The Quilt', [7.2, 5.7], 1.9, 1.6, ['A quilt with a card in every other patch. When it\u2019s done it will be the biggest deck in the world, and quite legal in bed.', 'Two needles are sewing by themselves. They\u2019re racing.', 'One patch is a very rare card. Somebody has sewn straight through it, neatly.']),
    WINDOW(7.2), c.wide(2), CLOCK(4), c.small(2, 3),
  ],
  seats: [at(4.55, 4.3, E), at(9.85, 4.3, W)], about: [{ x: 3.4, y: 5.3 }, { x: 10.4, y: 5.6 }],
  nooks: [nook(11, 1, 3, 1, 'museum', 'wares'), nook(11, 3, 3, 2, 'cozy', 'odd')],
  lamps: [lamp(7.2, 4.4, 2.7, 12, WARM, 8), lamp(3, 2.8, 2.2, 7, WARM, 6), lamp(7.2, 2.2, 1.8, 5, STORM, 5), lamp(12, 2.8, 2.3, 8, WARM, 7)],
})
/** Or somebody's bedroom, whom nobody wants to wake. */
const bedroom = (_: Town, c: Chest): Room => ({
  name: 'bedroom', size: [15, 8],
  furniture: [
    own('bed', [3.6, 2], [2, 1, 4, 2], 'Somebody in Bed', [3.4, 3.7], 1.9, 1.8, ['Somebody is asleep under four quilts. There are four slippers by the bed.', 'The one in the bed is Duchess\u2019s sister, Countess. She looks after the shop at night, in her way.', 'You tuck in a corner of the quilt. Somebody says \u201cbaa\u201d in their sleep.']),
    own('counting', [8.2, 4.3], [7, 3, 9, 4], 'Counting Sheep', [8.2, 5.7], 1.8, 1.7, ['Toy sheep jump over a fence, one after another. You\u2019re at eleven when you notice that you\u2019re leaning on the wall.', 'The fifth sheep is always the same one. The black sheep knows that you know.', 'The board next to the fence keeps count. It stopped at ten, and so did whoever was counting.'], 'Count the sheep'),
    WINDOW(7.2), CLOCK(5), c.small(2, 4),
  ],
  about: [{ x: 5.6, y: 4.2 }, { x: 10.6, y: 4.6 }], nooks: [nook(11, 1, 3, 1, 'museum', 'wares'), nook(11, 3, 3, 2, 'cozy', 'odd')],
  lamps: [lamp(5, 2.4, 1.6, 7, 0xffc080, 6), lamp(8.2, 4.4, 2.6, 10, WARM, 8), lamp(7.2, 2.2, 1.8, 5, STORM, 5), lamp(12, 2.8, 2.3, 8, WARM, 7)],
})
/** The Threadgolds' best room: the machine. */
const mill = (_: Town, c: Chest): Room => ({
  name: 'mill', size: [15, 8],
  furniture: [
    own('knitter', [7, 2.05], [5, 1, 8, 2], 'The Knitting Machine', [7, 3.7], 2, 2.4, ['A machine that knits socks. It began this one eleven years ago, and it hasn\u2019t got to the heel.', 'The lever has three settings: \u201cON,\u201d \u201cSTILL ON\u201d and \u201cSORRY.\u201d', 'You try to guess whose foot would fit this sock. You stop guessing.']),
    c.wide(2), CLOCK(9), CARDSHEEP(7, 5), c.small(2, 3),
  ],
  about: [{ x: 4.6, y: 4.5 }, { x: 9.6, y: 4.2 }], nooks: [nook(11, 1, 3, 1, 'museum', 'wares'), nook(11, 3, 3, 2, 'cozy', 'odd')],
  lamps: [lamp(7, 4.4, 2.5, 12, WARM, 8), lamp(8.4, 2.6, 0.8, 5, HEARTH, 4), lamp(3, 3, 2.2, 7, VIOLET, 6), lamp(12, 2.8, 2.3, 8, WARM, 7)],
})
/** Or the loft from which they fly their kites. */
const loft = (_: Town, c: Chest): Room => ({
  name: 'kites', size: [15, 8],
  furniture: [
    own('kites', [7.4, 4.3], [6, 3, 8, 4], 'Kite Bench', [7.4, 5.7], 1.9, 2, ['A bench for mending kites. This one is a dragon, or it will be when the red paper comes.', 'The box kite pulls at its string. It has heard that there\u2019s weather.', 'A note on the bench: \u201cIF YOU ARE LIFTED UP, LET GO EARLY.\u201d']),
    WINDOW(6.2), c.wide(2), CLOCK(8), c.small(3, 3),
  ],
  about: [{ x: 4.9, y: 4.4 }, { x: 10.2, y: 4.6 }], nooks: [nook(11, 1, 3, 1, 'museum', 'wares'), nook(11, 3, 3, 2, 'cozy', 'odd')],
  lamps: [lamp(7.4, 4.2, 2.6, 11, WARM, 8), lamp(6.2, 2.3, 1.8, 6, STORM, 5), lamp(3, 3, 2.2, 7, WARM, 6), lamp(12, 2.8, 2.3, 8, WARM, 7)],
})

export const heath: Land = (t: Town): House => {
  const up = t.splendor > 1, warm = t.way === 0, c = chest(t, warm ? ['first', 'queue'] : ['queue']), shop = warm ? fold(t, up, c) : winders(t, up, c), play = players(t, up, c)
  if (!up) return { ground: t.splendor ? [third(t, 11, c), shop, play] : [shop, play] }
  // The stairs go up along the eastern wall of the players' room.
  const wide = t.splendor < 3 && t.luck(57) < 0.5 ? 23 : 15
  return { ground: [shop, play], upper: t.splendor === 3 ? [third(t, 8, c), above(t, 15, c)] : [above(t, wide, c)], over: t.splendor === 3 || wide === 23 ? 0 : 8, stairs: 20 }
}
