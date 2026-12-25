import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { KEPT } from './callings.ts'
import { CHEST, FIRE, stockChest } from './cottage.ts'
import { type Furnished, type Furniture, furnished, type Lamp } from './plan.ts'
import { seatThem } from './regulars.ts'

// The houses of a town that have a trade or a purpose: the elder's study, the chapel and the duelists' hall. Each has somebody in.

export const thing = (piece: string, at: [number, number], on: Furniture['on'], name: string, from: [number, number], reach: number, tall: number, lines: string[]): Furniture => ({ piece, at, on, use: { name, from, reach, tall, lines } })
type Someone = { x: number; y: number; facing?: number; as?: string; lines?: string[] }

/** A home of a kind: the first of those in it is whoever it belongs to, and is somebody of those the town is known to have (talk/who.ts, which throws the same dice: hence the seed). What they say is in talk/; who isn't among those has lines of their own. */
export function home(name: string, size: [number, number], furniture: Furniture[], lamps: Lamp[], who: Someone[], then?: (sim: Sim, room: Area, people: Actor[]) => void, o: { seed?: number; skip?: number; title?: string } = {}): Furnished {
  return furnished({
    name, size, furniture, lamps, title: o.title ? () => o.title! : undefined,
    finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); stockChest(sim, room, door) },
    people(sim: Sim, room): Actor[] {
      const { id, region } = sim.town!, r = rng((o.seed ?? 3300 + name.length * 101) + id * 19), folk = townsfolk(r, (region + 3 + (id % 5)) % 9, 14).filter(o => o.size > 0.85)
      const all = who.map((w, i) => {
        const one = folk[i + (o.skip ?? 0)], a = actor(sim, 'villager', region, w.as ? `${one.name.split(' ')[0]} the ${w.as}` : one.name, null, w.x, w.y)
        if (w.facing !== undefined) a.facing = a.stays = w.facing
        return Object.assign(a, { variant: one.variant, size: one.size, lines: w.lines ?? [] })
      })
      then?.(sim, room, all)
      return all
    },
  })
}
const E = 0, S = Math.PI / 2, W = Math.PI

export const studyName = (region: number): string => `study ${region}`
export const studies: Furnished[] = KEPT.map(({ name, tall, lines }, region) => home(studyName(region), [11, 9], [
  FIRE(5.5),
  thing('shelf', [2.95, 1.4], [2, 1, 3, 1], 'Bookshelf', [2.6, 2.6], 1.6, 2.6, ['\u201cA History of the Stack.\u201d It begins with the last chapter.', '\u201cRules of the Duel, Volume Nine.\u201d There are eleven more on the shelf.', 'A ladder of small bookmarks, each marking the same page.']),
  thing('shelf', [8.05, 1.4], [7, 1, 8, 1], 'Bookshelf', [8, 2.6], 1.6, 2.6, ['\u201cMy Life in Two Colors,\u201d by a mage who played both.', '\u201cWalls I Have Known,\u201d part one of six.']),
  thing('study desk', [5.5, 4.7], [4, 4, 6, 4], 'Desk', [5.5, 5.7], 1.7, 1.5, ['A letter, half written: \u201cDear Guardian, regarding your gate\u2026\u201d', 'A decklist from forty years ago, with one card crossed out and written back in.', 'The quill has been chewed almost bald.']),
  thing('study globe', [9.2, 3.3], [9, 3, 9, 3], 'Globe', [8.2, 3.6], 1.5, 1.8, ['A globe with all six lands on it. The colorless one in the middle is worn away by fingers.', 'You give it a spin. The owner of the globe winces.']),
  thing('study telescope', [1.8, 3.6], [1, 3, 1, 3], 'Telescope', [2.8, 3.7], 1.5, 1.8, ['It\u2019s pointed at the card shop.', 'The moon, very close. You could swear somebody up there is shuffling cards.']),
  CHEST(9, 6.5), { piece: 'plant', at: [1.5, 7.4], on: [1, 7, 1, 7] },
  thing(`kept ${region}`, [2.9, 6.1], [2, 6, 3, 6], name, [4.5, 6.4], 1.8, tall, lines),
], [{ x: 5.5, y: 4.6, up: 1.7, strong: 7 }], [{ x: 5.5, y: 3.55, facing: S, as: 'Elder' }], undefined, { seed: 3300 + 5 * 101 }))

export const chapel = home('chapel', [11, 11], [
  thing('chapel altar', [5.5, 2.1], [4, 1, 6, 2], 'Altar', [5.5, 3.6], 1.9, 3.4, ['A single land card, in a gold frame. You bow. It seems right.', '\u201cBlessed are the patient, for they shall draw it eventually.\u201d', 'The candles lean toward you a little, out of politeness.']),
  thing('chapel bell', [1.9, 2], [1, 1, 2, 2], 'Bell', [2.6, 3.4], 1.8, 2.7, ['You pull the rope. The bell goes \u201cdong.\u201d Somewhere a dog answers.', '\u201cRing once for help. Ring twice for a judge.\u201d']),
  { piece: 'chapel pew', at: [3, 5.6], on: [2, 5, 3, 5] }, { piece: 'chapel pew', at: [8, 5.6], on: [7, 5, 8, 5] },
  thing('chapel pew', [3, 7.4], [2, 7, 3, 7], 'Pew', [4.8, 7.4], 2, 1.2, ['Under the cushion: a peanut, a button and a homemade card.', 'Carved very small: \u201cI only wanted a third land.\u201d']),
  { piece: 'chapel pew', at: [8, 7.4], on: [7, 7, 8, 7] },
  { ...CHEST(9, 2.4), use: { ...CHEST(9, 2.4).use!, name: 'Alms Chest', from: [7.9, 3.7], reach: 1.9 } },
], [{ x: 5.5, y: 2.9, up: 2, strong: 9 }, { x: 5.5, y: 6.6, up: 2.4, strong: 6, far: 8 }], [{ x: 3.7, y: 3.9, facing: S, as: 'Keeper of Candles' }, { x: 7.6, y: 6.5 }])

/** What the hall of each land has going on in the middle of it (art/stores/rings.ts), in the order of the lands. */
const RINGS: { name: string; tall: number; lines: string[] }[] = [
  { name: 'Scales', tall: 2.9, lines: ['Two cards are being weighed against each other. So far they weigh the same.', 'Somebody has put a crumb on one side, and somebody else has put a crumb on the other.', 'The label says \u201cBALANCE,\u201d which is the name of a very old card.'] },
  { name: 'Sea Battle', tall: 1.7, lines: ['Two toy ships are fighting in a tub of water. The red ship is sinking.', 'You hear tiny voices shouting \u201cFire!\u201d from the toy ships.', 'You put a finger in the water, and both ships rock.'] },
  { name: 'Pot of Lost Games', tall: 2.3, lines: ['Whoever loses a game here drops a pebble into this pot. It\u2019s nearly full.', 'The pot has a face, and it winks at you.', 'Something in the pot goes \u201cglub.\u201d'] },
  { name: 'Boxing Ring', tall: 1.7, lines: ['Two toy boxers, one red and one blue. Neither has landed a punch yet.', 'A sign says that this is round nine hundred and four.', 'The prize for the winner is a sandwich.'] },
  { name: 'Beetle Match', tall: 1.7, lines: ['Two big beetles are pushing each other on a tree stump. The village bets leaves on them.', 'The green beetle pushes, then rests, then pushes again.', 'Small mushrooms stand around the stump like an audience.'] },
  { name: 'Ram Ring', tall: 1.4, lines: ['Bonk! Two rams knock their heads together. They\u2019re friends, and it\u2019s only a game.', 'The rams look at each other for a long time before the next bonk.', 'A sign says \u201cPLEASE DO NOT SHOUT WHILE THE RAMS ARE THINKING.\u201d'] },
  { name: 'Lizard Race', tall: 1.4, lines: ['Three lizards are running round a melon. It\u2019s a race, but nobody has marked the finish.', 'The gold lizard is in front. Or it\u2019s a whole lap behind.', 'You cheer. All three lizards stop to look at you, and then run on.'] },
  { name: 'Clockwork Joust', tall: 1.9, lines: ['Two wind-up knights ride at each other, and miss every time.', 'The knights are wound up every morning. By evening they\u2019re very slow.', 'The score is still 0\u20130.'] },
  { name: 'Game of Light', tall: 2.4, lines: ['A game of cards made of light, and nobody is sitting at it. It plays by itself.', 'You put your hand through the glowing dragon. It feels warm.', 'A sign says \u201cPLEASE WAIT FOR YOUR TURN.\u201d You can\u2019t tell whose turn it is.'] },
]
/** Where the ring stands, and the two tables: in the middle with a table on either side, or with the tables one above the other across from it. */
const ROUNDS = [{ ring: 7.5, tables: [[3.2, 5.5], [11.8, 5.5]], marshal: [9.9, 3.5] }, { ring: 3.7, tables: [[11.2, 4.5], [11.2, 7.6]], marshal: [7.6, 4] }, { ring: 11.3, tables: [[3.8, 4.5], [3.8, 7.6]], marshal: [7.4, 4] }]
const LAMPS = [0xffe0a0, 0x9fe0ff, 0xb8f07a, 0xff9a58, 0xe8f090, 0xf0b0e0, 0xffecc0, 0xffb860, 0x90f0f0]
const COURTS: [string[], string[]] = [['Both players are down to two life, and both are trying to look calm.', 'The whole table shakes when somebody declares an attack.'], ['Both graveyards are full, and nobody has any cards left in hand.', '\u201cIs that land tapped, or just crooked?\u201d \u201cCrooked.\u201d \u201cIt\u2019s tapped.\u201d']]

export const hallName = (region: number): string => `duelists hall ${region}`
export const duelhalls: Furnished[] = RINGS.map(({ name, tall, lines }, region) => {
  const { ring, tables, marshal: [mx, my] } = ROUNDS[region % 3], left = Math.floor(ring) - 1, dummy = ring < 7 ? 13 : 2
  return home(hallName(region), [15, 11], [
    thing('hall board', [7.5, region === 4 ? 1.62 : 1.4], [5, 1, 9, 1], 'Standings', [7.5, 2.6], 2.1, 2.6, ['\u201cWins\u201d and \u201cNearly Won\u201d have separate columns. The second one is much longer.', 'Your name isn\u2019t on it. Yet. There\u2019s a space, though, and somebody has drawn a small hat over it.']),
    thing('hall ring', [ring, 6.4], [left, 5, left + 2, 7], name, [ring, 8.6], 2.2, tall, lines),
    ...tables.map(([x, y], i): Furniture => ({ piece: 'hall table', at: [x, y], on: [Math.floor(x - 0.9), Math.floor(y), Math.floor(x + 0.6), Math.floor(y)], use: { name: 'A game going on', from: [x, y + 1.1], reach: 1.5, tall: 1.3, lines: COURTS[i], prompt: 'Watch the game' } })),
    thing('hall dummy', [dummy, 9.1], [dummy - 1, 9, dummy, 9], 'Straw Duelist', [dummy < 7 ? 3.3 : 11.7, 9.1], 1.7, 2.1, ['A straw man to practice on. It never blocks. It\u2019s still third in the standings.', 'You give it a stern look. It gives you nothing.']),
    thing('hall rack', [12.8, 1.5], [12, 1, 13, 1], 'Deck Library', [12.7, 2.6], 1.7, 2.3, ['Decks lent out by the hour. Every one is missing a Mountain.', '\u201cReturn them shuffled. Return them AT ALL.\u201d']),
    CHEST(2.1, 1.7, [3.4, 2.6]),
  ], [{ x: ring, y: 7.4, up: 2.7, strong: 11, color: LAMPS[region], far: 7 }, ...tables.map(([x, y]) => ({ x, y, up: 2.2, strong: 7 })), { x: 7.5, y: 3, up: 2.3, strong: 5 }], [
    { x: mx, y: my, facing: S, as: 'Marshal' }, ...tables.flatMap(([x, y]) => [{ x: x - 1.5, y, facing: E }, { x: x + 1.5, y, facing: W }]),
  ], (_, room, [, ...players]) => seatThem(room, players), { seed: 3300 + 13 * 101 })
})
