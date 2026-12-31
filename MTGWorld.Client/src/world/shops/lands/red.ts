import { lookAt } from '../../sim/places.ts'
import { duel, lamp, nook, type Style } from '../common.ts'
import { at, childish, FACING, type House, type Land, type Room, type Town } from '../house.ts'
import { slot } from '../slots.ts'
import { counter, look, stall } from '../uses.ts'

// Red: the Cinderbraids' smithy, with tables round a forge and dice on an anvil; or a shop of the Slagfoots, who are goblins, with lava through
// the middle of it. The smiths have a gong for whoever wins and a room for whoever doesn't, a grill, a shelf of ashes, and upstairs a dragon over
// the hearth. The goblins have tables on chains or on powder kegs, a die too large to throw, machines, and upstairs a cage to play in or a slide to fly from.

const { E, S, W, N } = FACING
const LIGHT = 0xffc890, FIRE = 0xff9650, WARM = 0xffd8a0, PALE = 0xffe8c0, COOL = 0x9fd8d0

type Two = [number, number]
type Four = [number, number, number, number]
/** One of the land's own pieces (art/stores/odds/red.ts): where, on which tiles, from where it is looked at, and what is to be read there. */
const own = (key: string, where: Two, on: Four, name: string, from: Two, reach: number, tall: number, lines: string[], prompt?: string) => ({ piece: `odd ${key}`, at: where, on, use: look(name, from, reach, tall, lines, prompt) })

const GONG = (x: number) => ({ piece: 'odd gong', at: [x, 1.5] as Two, on: [x - 1, 1, x, 1] as Four, use: { ...look('Gong', [x, 2.65], 1.4, 2.6, ['A gong for whoever wins a duel. It has been rung in anger only once, and that\u2019s when it cracked.', 'You hit the gong. Everybody looks up and wants to know whom you beat.', 'The gong is mended with a plate from somebody\u2019s armor. They won\u2019t be needing it until Tuesday.']), verb: 'Hit', act: (sim, s) => { sim.happenAt('bell0', s); lookAt(sim, s) } } satisfies ReturnType<typeof look> })
const FLIP = (x: number, y: number) => own('flip', [x, y], [x - 1.5, Math.floor(y), x + 0.5, Math.floor(y) + 1], 'Table for Flipping', [x, Math.floor(y) + 2.5], 2.2, 1.5, ['This table is for flipping over when you lose. It\u2019s on a spring, and puts itself back.', 'The cards on the flipping table are nailed down. It\u2019s a very good hand. That\u2019s what makes people so angry.', 'The shop had eleven ordinary tables before it bought this one.'])
const HORN = (x: number) => own('horn', [x, 1.4], [x - 1, 1, x, 1], 'Shouting Horn', [x, 2.6], 1.4, 2.4, ['You shout into the horn, and it comes out in the street. The neighbors are very well informed about land shortages.', '\u201cONE LAND! ONE! LAND!\u201d says the horn, faintly. That was somebody last week. It\u2019s still in the pipe.'])
const SACK = (x: number) => own('sack', [x, 1.6], [x - 0.5, 1, x - 0.5, 1], 'Punching Bag', [x, 2.7], 1.3, 2.3, ['A punching bag with a face on it. It isn\u2019t meant to be anybody. The marshal has asked twice.', 'You give the bag a push. It comes back. It has better defense than your deck.'])
const HELMS = (x: number) => own('helms', [x, 1.4], [x - 1.5, 1, x + 0.5, 1], 'Loan Helmets', [x, 2.65], 1.5, 2, ['Helmets, lent out for the length of a duel. The dents are from cards that were put down with feeling.', 'One helmet has a candle on it, for reading long cards in the dark.', '\u201cPLEASE EMPTY HELMET BEFORE RETURNING.\u201d You decide not to ask.'])
const BUCKETS = (x: number) => own('buckets', [x, 1.4], [x - 1, 1, x, 1], 'Fire Buckets', [x, 2.6], 1.4, 2.2, ['Three buckets for a fire: sand, water, and more fire. The third one is for a second opinion.', 'The water bucket has a goldfish in it. Nobody has the heart to use it now.'])
const SALAMANDER = (x: number, y: number, from: Two) => own('salamander', [x, y], [Math.floor(x), Math.floor(y), Math.floor(x), Math.floor(y)], 'Salamander', from, 1.35, 1.1, ['The shop salamander is asleep on the coals. It dreams of being warm enough.', 'You hold out a hand to the salamander. It opens one eye, and lights your sleeve for you.', 'The bowl says \u201cSPARKY.\u201d The one under it, which has melted, says \u201cSPARKY\u201d as well.'], 'Pet the salamander')
const CASTER = (x: number, y: number) => own('caster', [x, y], [x - 1.5, Math.floor(y), x + 0.5, Math.floor(y) + 1], 'Dice Press', [x, Math.floor(y) + 2.5], 2.2, 2.4, ['A press that casts dice, one at a time, from old armor. A new one is ready every five seconds, and rolls away.', 'The box says \u201cALL SIXES.\u201d Those are the ones that went wrong, and they aren\u2019t for sale. You\u2019ve asked.', 'You pick up a new die. You put down the new die. You blow on your fingers.'])
const SLAB = (y: number) => own('slab', [7.5, y], [6, Math.floor(y), 8, Math.floor(y)], 'Finals Table', [7.5, Math.floor(y) + 1.5], 1.6, 1.6, ['The last table of every tournament. It\u2019s one piece of black rock, because the wooden ones kept losing.', 'The seats are made of swords. They were handed in by people who had learned a card game instead.', 'There\u2019s a crack in the table, and something is glowing in it. They cover it with a playmat for the weddings.'], 'Look at the finals table')
const STANDS = (x: number, y: number) => own('stands', [x, y], [x - 1, Math.floor(y), x, Math.floor(y) + 1], 'Stands', [x, Math.floor(y) + 2.45], 2.1, 1.8, ['Crates to sit on and watch. The flag says \u201cGO GRUB.\u201d Grub has never played here, or anywhere.', 'There\u2019s popped corn between the crates from at least four tournaments. You can tell by the color.', 'A great felt hand, for pointing at the player who is losing.'])
const FEAST = (x: number, y: number, from: Two) => own('feast', [x, y], [Math.floor(x) - 1, Math.floor(y), Math.floor(x) + 1, Math.floor(y)], 'Supper Table', from, 2.4, 1.3, ['Supper and a duel on one table. Somebody has blocked with a pork chop.', 'There\u2019s gravy on a Mountain. They\u2019ve agreed that it\u2019s now a Swamp.'])
const ALLEY = (x: number, y: number) => own('alley', [x, y], [x - 1.5, y - 2.5, x + 0.5, y + 1.5], 'Dice Alley', [x, y + 2.9], 3.05, 2, ['You roll a very large die at six wooden goblins. The number on it doesn\u2019t matter. It never did.', 'The gutters on both sides are lava. It keeps people aiming for the middle.', 'The sign over the lane says \u201cTHROW & DUCK.\u201d The second part is for when they throw it back.'])
const VOLCANO = (x: number, y: number) => own('volcano', [x, y], [x - 1, Math.floor(y), x, Math.floor(y) + 1], 'Model Volcano', [x, Math.floor(y) + 2.55], 2.2, 1.9, ['A model volcano with a village at its foot. It goes off every six seconds. The villagers have a system.', 'The lava in the model is real. So is the village, says one of the goblins, and won\u2019t explain.', '\u201cDO NOT FEED.\u201d Somebody has fed it. There\u2019s a crust.'])
const BENCH = (x: number) => own('bench', [x, 1.4], [x - 1.5, 1, x + 0.5, 1], 'Workbench', [x, 2.65], 1.5, 2.3, ['A plan for a cart is pinned over the workbench. It has a note on it: \u201cBRAKES?\u201d The next plan is of a crater.', 'A small wind-up goblin walks up and down the bench. Nobody built it. It was there one morning.', 'There\u2019s a keg of powder on the workbench, with a lit fuse. It\u2019s there to read by.'])

const HOT = [
  { name: 'Hot Table', lines: ['The table is scorched in the shape of a hand.', 'They play so fast that the cards smoke. The cards do smoke.'] },
  { name: 'Hot Table', lines: ['\u201cAttack.\u201d \u201cAttack.\u201d \u201cAttack.\u201d It is still the first game.', 'One of the legs is a sword.'] },
].map(t => ({ ...t, piece: 'forge table', sits: 1.4 }))
const HUNG = [
  { name: 'Hanging Table', lines: ['This table hangs from chains. The goblins trust the ceiling more than the floor, and they\u2019ve met both.', 'The table swings. Every creature on it gets a turn at attacking.'] },
  { name: 'Hanging Table', lines: ['They\u2019ve drawn a chalk line round the shadow of the table, to see whether it has moved. It has.', 'Both players lean the same way at the same time. It looks like dancing. It\u2019s only the table.'] },
].map(t => ({ ...t, piece: 'odd swing', sits: 1.42 }))
const KEGS = [
  { name: 'Powder Table', lines: ['A door laid over two kegs of powder. The fuse is lit, and has been for years. It\u2019s a long fuse.', 'It says \u201cBOOM\u201d on both kegs. That\u2019s only the name of the company.'] },
  { name: 'Powder Table', lines: ['Everybody at this table plays quickly. Look at the fuse, and you\u2019ll see why.', 'Whoever wins may move the spark back to the start. Nobody has told the spark.'] },
].map(t => ({ ...t, piece: 'odd keg', sits: 1.42 }))

/** The smithy, round its forge; or, with the goblins, on both sides of the lava. What stands in one corner of it is the town's own. */
function forge(t: Town): Room {
  const other = t.splendor === 3 ? 'flip' : 'caster', spare = t.luck(40) < 0.5 ? null : t.splendor === 0 && t.luck(46) < 0.5 ? 'flip' : other
  return {
    name: 'counter',
    size: [15, 12], shut: [[4, 1, 10, 1], [4, 2, 4, 2], [10, 2, 10, 2]], keeper: at(7.5, 2.35, S),
    furniture: [
      { piece: 'forge counter', at: [7.5, 3.5], on: [5, 2, 9, 3], use: counter('Iron Counter', [7.5, 4.45], 1.9) },
      { piece: 'forge pit', at: [7.5, 7], on: [6, 6, 8, 7], use: look('Forge', [7.5, 8.6], 2.1, 1.7, ['It breathes in. It breathes out. Your eyebrows feel lighter.', 'A sign: \u201cNO SLEEVES WITHIN ONE ARM OF THE FIRE. THIS MEANS YOU, HASK.\u201d', 'Somebody is toasting bread on a sword.']) },
      { piece: 'forge anvil', at: [2.6, 2.4], on: [1, 1, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [2.7, 3.7], 1.9, 1.7) },
      { piece: 'forge table', at: [3, 6.6], on: [2, 6, 3, 7], use: look('Hot Table', [4.6, 6.6], 1.9, 1.3, HOT[0].lines) },
      spare === 'flip' ? FLIP(12.5, 6.5) : spare ? CASTER(12.5, 6.6) : { piece: 'forge table', at: [12, 6.6], on: [11, 6, 12, 7], use: look('Hot Table', [10.4, 6.6], 1.9, 1.3, HOT[1].lines) },
      slot('packs', [13.3, 2.6], [12.3, 3], -Math.PI / 2), slot('album', [11.5, 2.5], [11.5, 3.6]), slot('swag', [1.65, 10.3], [2.7, 10.3], Math.PI / 2), slot('precons', [13.4, 4.4], [12.4, 4.5], -Math.PI / 2),
      ...(t.splendor > 1 ? [] : [slot('cabinet', [13.3, 10.3], [12.3, 10.2], -0.6)]),
    ],
    lamps: [{ x: 7.5, y: 7, up: 1.3, strong: 15, color: FIRE, far: 9 }, { x: 7.5, y: 3, up: 1.9, strong: 7, color: LIGHT, far: 5 }, { x: 2.6, y: 2.9, up: 2, strong: 7, color: LIGHT, far: 5 }, { x: 12, y: 4.7, up: 2.2, strong: 7, color: LIGHT, far: 6 }],
    seats: [at(1.6, 6.6, E), at(4.4, 6.1, W), ...(spare ? [] : [at(10.6, 6.1, E), at(13.4, 6.6, W)])], about: [{ x: 5.3, y: 9.2 }, { x: 10, y: 9 }],
  }
}
function channel(t: Town): Room {
  const model = t.splendor !== 1 && t.luck(40) < 0.5
  return {
    name: 'counter',
    size: [15, 12], shut: [[1, 6, 3, 6], [5, 6, 9, 6], [11, 6, 13, 6], [8, 1, 13, 1], [8, 2, 8, 2], [13, 2, 13, 3]], keeper: at(10.9, 2.3, S),
    furniture: [
      { piece: 'forge counter', at: [10.9, 3.4], on: [9, 2, 12, 3], use: counter('Iron Counter', [10.9, 4.4], 1.8) },
      { piece: 'forge anvil', at: [3, 2.6], on: [2, 2, 3, 2], use: stall('dice', 'Dice Anvil', 'Roll at', [3, 3.8], 1.7, 1.7) },
      { piece: 'forge crane', at: [6.7, 1.7], on: [6, 1, 7, 1], use: look('Crucible', [6.6, 3], 1.8, 2.6, ['It pours whenever somebody says \u201cin response.\u201d', '\u201cSOUP\u201d has been chalked on the side. You hope it hasn\u2019t.']) },
      { piece: 'forge table', at: [4, 9], on: [3, 8, 4, 9], use: look('Hot Table', [5.6, 9.4], 2, 1.3, ['Two goblins, one deck. Nobody has pointed it out.', 'The dice have all been chewed.']) },
      model ? VOLCANO(9, 8.9) : { piece: 'forge table', at: [8.6, 9], on: [8, 8, 9, 9], use: look('Hot Table', [10.4, 9.6], 2.05, 1.3, ['The loser jumps the channel. The winner also jumps the channel.', 'A card has been nailed to the table to stop it being played again.']) },
      slot('packs', [1.6, 4.6], [2.6, 4.7], Math.PI / 2), slot('swag', [13.4, 5], [12.4, 5.1], -Math.PI / 2), slot('album', [6.4, 7.6], [6.5, 8.6]), slot('precons', [1.7, 1.6], [1.7, 2.9]),
      ...(t.splendor > 1 ? [] : [slot('cabinet', [13.3, 10.3], [12.3, 10.2], -0.6)]),
    ],
    lamps: [{ x: 3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 7.3, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 11.8, y: 6.5, up: 0.5, strong: 7, color: 0xff7a30, far: 5 }, { x: 10.9, y: 3.6, up: 2.2, strong: 8, color: 0xffd0a0 }, { x: 4.6, y: 3, up: 2.2, strong: 7, color: LIGHT, far: 6 }, { x: 7.5, y: 9.4, up: 2.4, strong: 6, color: 0xffd0a0, far: 8 }],
    seats: [at(2.5, 9, E), at(5.5, 8.6, W), ...(model ? [] : [at(7.1, 9, E), at(10.1, 8.6, W)])], about: [{ x: 7.8, y: 4.9 }, { x: 12.4, y: 8.7 }],
  }
}

/** Where the four play, two at a table: along the coals or by the gong at the smiths'; on chains or over powder at the goblins'. With stairs in it there is less of a wall. */
function play(t: Town, up: boolean): Room {
  const kind = t.luck(41) < 0.5, signs = up ? [slot('tourney', [3.6, 1.6], [3.6, 2.7]), slot('draft', [1.6, 3.6], [2.7, 3.8], 0.6)] : [slot('tourney', [5.6, 1.6], [5.6, 2.7]), slot('draft', [7.4, 3.6], [6.4, 3.8], -0.6)]
  const room = { name: 'play', size: [9, 12] as Two, marshal: up ? at(4.3, 3.4, S) : at(4.4, 2.6, S), about: up ? [] : [{ x: 6.4, y: 5.4 }] }
  if (t.way === 0 && kind) return {
    ...room, look: 'soot',
    furniture: [own('grate', [4, 8], [3, 6, 4, 9], 'Long Grate', [4, 10.5], 2.65, 1.3, ['One long table with a fire down the middle, for warm hands and hot sausages. Hold your cards well up.', 'There\u2019s a smell of supper and of somebody\u2019s sideboard.', 'Whoever loses turns the skewers. The skewers are always done to a turn.'], 'Watch the games'), ...signs, ...(up ? [BUCKETS(2)] : [])],
    chairs: [at(2.6, 7, E), at(5.4, 7, W), at(2.6, 8.8, E), at(5.4, 8.8, W)], nooks: up ? [] : [nook(1, 1, 3, 1, 'snack', 'wares'), nook(1, 3, 4, 2, 'cozy', 'odd')],
    lamps: [lamp(4, 7.2, 1.5, 9, FIRE, 7), lamp(4, 9.4, 1.6, 6, FIRE, 6), lamp(3.8, 2.8, 2.2, 8, PALE, 6)],
  }
  const style: Style = { light: LIGHT, table: t.way === 0 ? HOT : kind ? HUNG : KEGS }, a = duel(4, 7.5, 0, style), b = duel(4, 9.5, 1, style)
  return {
    ...room, look: t.way === 0 ? 'timber' : kind ? 'patch' : 'den', furniture: [a.table, b.table, ...signs, ...(t.way === 0 ? [GONG(2), ...(up ? [SALAMANDER(1.6, 5.6, [2.7, 5.7])] : [])] : kind ? [] : [BUCKETS(2)])], chairs: [...a.chairs, ...b.chairs],
    nooks: [...(t.way === 1 && kind ? [nook(1, 1, up ? 2 : 3, 1, 'wares', 'wall')] : []), up ? nook(1, 5, 1, 1, 'pet', 'museum') : nook(1, 3, 4, 3, 'game', 'cozy')].slice(0, t.way === 0 && up ? 0 : 2),
    lamps: [lamp(4, 8, 2.3, 9, t.way ? WARM : LIGHT, 8), lamp(3.6, 2.8, 2.2, 7, PALE, 6), ...(t.way ? [lamp(1.8, 5, 1.8, 4, COOL, 5)] : [])],
  }
}

/** A plinth with a card that won't go out, and the ashes of those that did: below, or upstairs, where there are only eight rows. */
const ashes = (h: 8 | 12): Room => ({
  name: 'ashes', look: 'soot', size: [9, h],
  furniture: [
    own('urns', [2.5, 1.4], [1, 1, 3, 1], 'Shelf of Ashes', [2.5, 2.65], 1.5, 2.2, ['The ashes of cards that burned here, in jars, with their names on. People bring flowers. The flowers burn too.', '\u201cSerra Angel. Taken too soon, by a candle.\u201d', 'One jar is labeled \u201cPEPPER.\u201d They found out at dinner.']),
    own('relic', [4, h > 8 ? 5 : 3.9], h > 8 ? [3, 4, 4, 5] : [3, 3, 4, 4], 'The Card That Won\u2019t Go Out', [4, h > 8 ? 6.5 : 5.5], 1.75, 2, ['This card caught fire on the day the shop opened, and has been burning since. It\u2019s only slightly played.', 'You can still read the last line on the burning card. It says \u201cdamage.\u201d', 'The glass is there to keep the fire in. Or to keep people from offering for the card.']),
    BUCKETS(7),
  ],
  nooks: h > 8 ? [nook(1, 8, 4, 2, 'cozy', 'museum', 'odd')] : [], about: [{ x: 6, y: 3.6 }, ...(h > 8 ? [{ x: 5.6, y: 9.6 }] : [])],
  lamps: [lamp(2.5, 2.8, 1.9, 8, LIGHT, 6), lamp(4.2, h > 8 ? 6.6 : 5.5, 1.5, 7, FIRE, 6), ...(h > 8 ? [lamp(3.4, 9, 2, 7, WARM, 6)] : [lamp(6.6, 3, 2, 5, PALE, 5)])],
})

const SMITHS_THIRD = [
  (): Room => ({ // Everybody eats here, and some of them play.
    name: 'grill', look: 'timber', size: [9, 12],
    furniture: [
      own('grill', [3.5, 1.9], [1, 1, 5, 2], 'The Grill', [3.2, 3.5], 1.8, 2.8, ['Sausages, chops and something large on a spit. The cook makes everybody wash before they shuffle.', 'The chili comes in hot, hotter and closed.', 'The cook asks how you want it. The choices are \u201cburned\u201d and \u201cgood and burned.\u201d']),
      own('sauces', [7, 1.4], [6, 1, 7, 1], 'Hot Sauces', [7, 2.6], 1.4, 2.4, ['Hot sauces, from mild to regret. The last bottle is kept in a cage, and it rattles.', 'A bottle called \u201cUntap, Upkeep, Ouch.\u201d', '\u201cONE DROP. WE MEAN IT. ONE.\u201d There\u2019s a hole in the shelf under it.']),
      FEAST(3.5, 6.4, [5.7, 6.5]),
    ],
    seats: [at(2.7, 5.5, S), at(2.7, 7.35, N), at(4.4, 5.5, S), at(4.4, 7.35, N)], about: [{ x: 6.4, y: 4.2 }, { x: 5.8, y: 10 }],
    nooks: [nook(1, 9, 4, 1, 'pet', 'museum', 'odd')], lamps: [lamp(2.8, 3.1, 1.7, 10, FIRE, 7), lamp(3.6, 6.4, 2.3, 9, WARM, 7), lamp(6.8, 2.7, 2, 6, PALE, 5)],
  }),
  (): Room => ({ // Where one goes after losing, so that nothing else gets broken.
    name: 'cooling', look: 'plain', size: [9, 12],
    furniture: [FLIP(3.5, 4.5), HORN(2), own('quench', [3.6, 1.55], [3, 1, 3, 1], 'Quenching Barrel', [3.6, 2.65], 1.3, 1.4, ['A barrel of cold water to put your head in after a bad duel. It goes \u201ctssss.\u201d', 'The towel by the barrel says \u201cSORRY FOR YOUR LOSS.\u201d']), SACK(6.5)],
    nooks: [nook(1, 8, 4, 3, 'game', 'cozy')], about: [{ x: 5.8, y: 3.8 }, { x: 6.2, y: 6.6 }], lamps: [lamp(3.5, 4.6, 2.3, 10, WARM, 8), lamp(5.6, 2.6, 2, 6, PALE, 6), lamp(3.4, 9, 2.2, 7, LIGHT, 6)],
  }),
  () => ashes(12),
]
const GOBLINS_THIRD = [
  (): Room => ({ // The children have it, and nobody has asked for it back.
    name: 'den', look: 'den', size: [9, 12], furniture: [VOLCANO(6, 1.95)], about: [{ x: 6.4, y: 6 }, { x: 5.8, y: 10 }],
    nooks: [nook(1, 1, 3, 1, 'wares', 'snack'), nook(1, 4, 4, 4, 'game'), nook(1, 9, 4, 1, 'odd', 'pet', 'museum')], lamps: [lamp(3, 5.6, 2.3, 10, WARM, 8), lamp(6, 2.4, 1.8, 7, FIRE, 5), lamp(3, 9.4, 1.9, 5, COOL, 5)],
  }),
  (): Room => ({
    name: 'alley', look: 'patch', size: [9, 12], furniture: [ALLEY(3.5, 3.5)], about: [{ x: 5.9, y: 6.2 }, { x: 5.8, y: 10 }],
    nooks: [nook(6, 1, 2, 1, 'snack', 'wall', 'wares'), nook(6, 3, 2, 2, 'cozy'), nook(1, 9, 4, 1, 'pet', 'odd', 'museum')], lamps: [lamp(3.5, 5, 2.2, 9, WARM, 7), lamp(3.5, 2.2, 1.4, 8, FIRE, 5), lamp(6.6, 2.8, 2, 6, COOL, 5)],
  }),
  (): Room => ({
    name: 'works', look: 'patch', size: [9, 12],
    furniture: [own('shuffler', [3, 1.9], [1, 1, 4, 2], 'Shuffling Machine', [3, 3.5], 1.8, 2.6, ['A steam engine that shuffles your deck. It puts most of the cards back.', 'The needle on the dial is in the red. The goblins have moved the red, so that\u2019s all right.', 'The shuffling machine found a Mountain in a deck that had none. Nobody knows where it gets them.']), BENCH(6.5)],
    nooks: [nook(1, 5, 4, 3, 'game', 'odd'), nook(1, 9, 3, 1, 'museum', 'pet', 'odd')], about: [{ x: 6, y: 5.4 }, { x: 5.6, y: 9.8 }], lamps: [lamp(3, 3.2, 2, 9, WARM, 7), lamp(6.6, 2.8, 2, 6, PALE, 5), lamp(3.2, 7, 2.2, 8, LIGHT, 7)],
  }),
]

/** What a wide upper story has at its far end: room for the children, or what is for the losers at the smiths', and at the goblins' the alley. */
function wing(t: Town): Pick<Room, 'furniture' | 'lamps'> & { nooks: NonNullable<Room['nooks']> } {
  if (childish(t) && t.luck(44) < 0.4) return { furniture: [], nooks: [nook(15, 1, 3, 1, 'wares'), nook(19, 1, 3, 1, 'museum', 'wall'), nook(16, 3, 4, 3, 'game')], lamps: [lamp(18.5, 3.6, 2.3, 9, WARM, 8)] }
  return t.way === 0
    ? { furniture: [FLIP(17.5, 3.5), HORN(16), SACK(19.5)], nooks: [nook(20, 3, 2, 2, 'cozy', 'pet')], lamps: [lamp(17.8, 3.4, 2.3, 10, WARM, 8)] }
    : { furniture: [ALLEY(17.5, 3.5)], nooks: [nook(20, 1, 2, 1, 'snack', 'wares'), nook(20, 3, 2, 2, 'cozy', 'pet')], lamps: [lamp(17.5, 3, 1.9, 10, FIRE, 7)] }
}
/** Upstairs at the smiths': the hall with the dragon over the hearth, or the one with the bell. */
function hall(t: Town, wide: 15 | 23, dragon: boolean): Room {
  const far = wide === 23 ? wing(t) : { furniture: [], nooks: [], lamps: [] }, y = dragon ? 4.35 : 3.5
  return {
    name: dragon ? 'hall' : 'bell', look: 'timber', size: [wide, 8],
    furniture: [
      SLAB(y),
      ...(dragon
        ? [own('hearth', [7.5, 1.45], [5, 1, 9, 1], 'Runner-Up', [7.5, 2.75], 1.45, 3, ['A dragon\u2019s head over the hearth. The plate says \u201cRUNNER-UP.\u201d It came second, and took it badly.', 'The dragon\u2019s head is stuffed, says the smith. The dragon\u2019s head blinks.', 'You look the dragon in the eye. It looks at your deck, and breathes out through its nose.']), HELMS(2.5), FEAST(3.4, 4.4, [3.4, 5.75]), slot('cabinet', [11.5, 1.6], [11.5, 2.7])]
        : [own('striker', [3, 1.5], [2, 1, 3, 1], 'High Striker', [3, 2.75], 1.5, 3.1, ['Hit the peg with the hammer, and the weight goes up as far as you\u2019re strong. It goes from \u201cOH\u201d to \u201cBOLT.\u201d', '\u201cRING THE BELL AND WIN A GOOSE.\u201d It rings now and then, and nobody has ever come for the goose.']), HELMS(6.5), slot('cabinet', [9.6, 1.6], [9.6, 2.7]), STANDS(12, 3.9)]),
      ...far.furniture,
    ],
    seats: [at(5.95, y + 0.05, E), at(9.05, y + 0.05, W), ...(dragon ? [at(2.6, 3.5, S), at(2.6, 5.35, N)] : [])], about: [...(dragon ? [] : [{ x: 4.6, y: 5.6 }]), { x: 10.2, y: 5.4 }],
    nooks: [...(dragon ? [nook(12, 1, 2, 1, 'wares', 'wall'), nook(11, 3, 3, 2, 'museum', 'cozy', 'odd')] : [nook(2, 4, 3, 1, 'pet', 'odd'), nook(11, 1, 3, 1, 'museum', 'wares')]), ...far.nooks],
    lamps: [lamp(7.5, 3, 1.7, 12, dragon ? FIRE : LIGHT, 8), lamp(3, 3, 2.3, 8, WARM, 7), lamp(11.8, 3, 2.3, 8, PALE, 7), ...far.lamps],
  }
}
/** And at the goblins': the cage, or the slide that those who fly go off from. One has gone through the wall. */
function loft(t: Town, wide: 15 | 23, cage: boolean): Room {
  const far = wide === 23 ? wing(t) : { furniture: [], nooks: [], lamps: [] }
  return {
    name: cage ? 'pit' : 'hangar', look: cage ? 'patch' : 'sky', size: [wide, 8],
    furniture: [
      ...(cage
        ? [own('cage', [7.5, 3.5], [6, 2, 8, 4], 'The Cage', [7.5, 5.5], 2.15, 2, ['Two go into the cage, and one comes out. Then the other one comes out, and they have soup.', '\u201cNO BITING.\u201d There are tooth marks in the sign.', 'The door of the cage doesn\u2019t lock. It doesn\u2019t have to. They\u2019re in the middle of a game.'], 'Watch the cage match'), STANDS(3, 3.9), slot('cabinet', [11.5, 1.6], [11.5, 2.7])]
        : [own('glider', [8, 3.9], [6, 3, 9, 4], 'Flying Machine', [8, 5.5], 1.8, 2.2, ['A flying machine, for delivering cards in a hurry. It delivers them all over the place.', 'Somebody\u2019s boots are still in the flying machine. The rest of them left through the wall.', 'It says \u201cONE WAY\u201d on the slide. That isn\u2019t an order. It\u2019s an apology.']), own('landings', [11, 1.4], [10, 1, 11, 1], 'Map of Landings', [11, 2.6], 1.4, 2.4, ['A map of where the flying goblins have come down so far. One of them hit the shop.', 'There\u2019s a red cross on the map in the middle of the sea. He sends his regards.']), slot('cabinet', [12.8, 1.6], [12.8, 2.7]), SALAMANDER(3.2, 4.5, [3.3, 5.6])]),
      ...far.furniture,
    ],
    seats: cage ? [at(6.3, 3.55, E), at(8.7, 3.55, W)] : [], about: [{ x: 4.6, y: 5.4 }, { x: 10.6, y: 5.2 }, ...(cage ? [] : [{ x: 4.4, y: 2.9 }])],
    nooks: [...(cage ? [nook(2, 1, 2, 1, 'wall'), nook(12, 1, 2, 1, 'wall', 'wares')] : [nook(6, 1, 3, 1, 'wares', 'museum')]), nook(11, 3, 3, 2, 'cozy', 'odd'), ...far.nooks],
    lamps: [lamp(7.5, 3.6, 2.6, 12, WARM, 8), lamp(3, 3, 2.2, 8, cage ? LIGHT : COOL, 7), lamp(12, 3, 2.2, 8, LIGHT, 7), ...far.lamps],
  }
}
/** The smaller room upstairs, in the grandest shops: ashes or dice at the smiths', and at the goblins' whoever sleeps on the takings, or their young. */
function chamber(t: Town): Room {
  const lamps = [lamp(4, 3.2, 2.1, 10, WARM, 7), lamp(2.4, 2.4, 1.9, 5, LIGHT, 5)], one = t.luck(45) < 0.55
  if (t.way === 0) return one ? ashes(8) : { name: 'casting', look: 'soot', size: [9, 8], furniture: [CASTER(3.5, 3.7)], nooks: [nook(1, 1, 3, 1, 'wares'), nook(5, 1, 3, 1, 'museum', 'wares')], about: [{ x: 5.9, y: 3.4 }], lamps }
  if (!one && childish(t)) return { name: 'den', look: 'den', size: [9, 8], furniture: [VOLCANO(7, 1.95)], nooks: [nook(1, 1, 3, 1, 'wares', 'snack'), nook(1, 3, 4, 3, 'game')], about: [{ x: 5.6, y: 3.4 }], lamps: [lamp(3, 3.6, 2.2, 9, WARM, 7), lamp(6.6, 2.4, 1.8, 7, FIRE, 5)] }
  return {
    name: 'takings', look: 'den', size: [9, 8], furniture: [own('hoard', [4.5, 3.8], [3, 3, 5, 4], 'Night Guard', [4.5, 5.5], 1.95, 1.6, ['A young dragon asleep on this week\u2019s takings. The goblins hired it to guard the money, and can\u2019t get the money back.', 'The dragon opens one eye. You put the coin down again. The eye closes.', 'It\u2019s only small. It can only eat you a bit at a time.'], 'Look at the night guard')],
    nooks: [nook(1, 1, 3, 1, 'museum'), nook(5, 1, 2, 1, 'museum', 'wares')], about: [{ x: 6.6, y: 3.2 }], lamps: [lamp(4.4, 3.4, 1.9, 11, 0xffd890, 7), lamp(2.4, 2.4, 1.9, 5, COOL, 5)],
  }
}

export const red: Land = (t: Town): House => {
  const up = t.splendor > 1, shop = t.way === 0 ? forge(t) : channel(t), long = t.luck(43) < 0.5, kind = t.luck(42) < 0.5
  if (!up) return { ground: t.splendor ? [(t.way === 0 ? t.among(47, SMITHS_THIRD) : childish(t) && t.luck(44) < 0.5 ? GOBLINS_THIRD[0] : t.among(47, GOBLINS_THIRD.slice(1)))(), shop, play(t, false)] : [shop, play(t, false)] }
  const upper = (wide: 15 | 23) => (t.way === 0 ? hall(t, wide, kind) : loft(t, wide, kind))
  return { ground: [shop, play(t, true)], upper: t.splendor === 3 ? [chamber(t), upper(15)] : [upper(long ? 23 : 15)], over: t.splendor === 3 || long ? 0 : 8, stairs: 20 }
}
