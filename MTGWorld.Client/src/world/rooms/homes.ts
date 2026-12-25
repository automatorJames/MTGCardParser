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
import { nextGoal } from '../guardians/next.ts'

// The houses of a town that have a trade or a purpose: the elder's study, the chapel and the duelists' hall. Each has somebody in.

export const thing = (piece: string, at: [number, number], on: Furniture['on'], name: string, from: [number, number], reach: number, tall: number, lines: string[]): Furniture => ({ piece, at, on, use: { name, from, reach, tall, lines } })
type Someone = { x: number; y: number; facing?: number; as?: string; lines: string[][] }

/** A home of a kind: the first of those in it is whoever it belongs to, whose lines are one of several sets, by the town. */
export function home(name: string, size: [number, number], furniture: Furniture[], lamps: Lamp[], who: Someone[], then?: (sim: Sim, room: Area, people: Actor[]) => void, o: { seed?: number; title?: string } = {}): Furnished {
  return furnished({
    name, size, furniture, lamps, title: o.title ? () => o.title! : undefined,
    finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); stockChest(sim, room, door) },
    people(sim: Sim, room): Actor[] {
      const { id, region, name: town } = sim.town!, r = rng((o.seed ?? 3300 + name.length * 101) + id * 19), folk = townsfolk(r, (region + 3 + (id % 5)) % 9, town, 'the next town', 14).filter(o => o.size > 0.85)
      const all = who.map((w, i) => {
        const one = folk[i], a = actor(sim, 'villager', region, w.as ? `${one.name.split(' ')[0]} the ${w.as}` : one.name, null, w.x, w.y)
        if (w.facing !== undefined) a.facing = a.stays = w.facing
        return Object.assign(a, { variant: one.variant, size: one.size, lines: w.lines[id % w.lines.length] })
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
  thing('shelf', [2.95, 1.4], [2, 1, 3, 1], 'Bookshelf', [2.6, 2.6], 1.6, 2.6, ['\u201cA History of the Stack, in Reverse.\u201d', '\u201cRulings, Volume Nine: Why Not.\u201d', 'A ladder of small bookmarks, each marking the same page.']),
  thing('shelf', [8.05, 1.4], [7, 1, 8, 1], 'Bookshelf', [8, 2.6], 1.6, 2.6, ['\u201cMy Life in Two Colors.\u201d Signed. By the reader.', '\u201cWalls I Have Known.\u201d It\u2019s part one of six.']),
  thing('study desk', [5.5, 4.7], [4, 4, 6, 4], 'Desk', [5.5, 5.7], 1.7, 1.5, ['A letter, half written: \u201cDear Guardian, regarding your gate\u2026\u201d', 'A decklist from forty years ago, with one card crossed out and written back in.', 'The quill has been chewed by a professional.']),
  thing('study globe', [9.2, 3.3], [9, 3, 9, 3], 'Globe', [8.2, 3.6], 1.5, 1.8, ['Six lands and a hole in the middle where someone kept putting their finger.', 'You give it a spin. The elder flinches.']),
  thing('study telescope', [1.8, 3.6], [1, 3, 1, 3], 'Telescope', [2.8, 3.7], 1.5, 1.8, ['It\u2019s pointed at the card shop.', 'The moon, very close. Somebody up there is shuffling.']),
  CHEST(9, 6.5), { piece: 'plant', at: [1.5, 7.4], on: [1, 7, 1, 7] },
  thing(`kept ${region}`, [2.9, 6.1], [2, 6, 3, 6], name, [4.5, 6.4], 1.8, tall, lines),
], [{ x: 5.5, y: 4.6, up: 1.7, strong: 7 }], [{ x: 5.5, y: 3.55, facing: S, as: 'Elder', lines: [
  ['Sit, sit. Not there. Not there either.', 'When I was young we had one set, and we were grateful, and we were wrong about every card in it.', 'The gates weren\u2019t always shut. Somebody lost a game, and sulked. That\u2019s all history is.'],
  ['You\u2019re the one with the deck. Everybody\u2019s the one with the deck.', 'Read the card. Then read it again. Then ask me, and I\u2019ll read it to you.', 'Each land pays for something different. That\u2019s not trade, that\u2019s character.'],
  ['I\u2019ve outlived three banned lists.', 'Take the middle road and you\u2019ll meet everyone. Take the edge and you\u2019ll meet yourself. The middle has better soup.', 'They say a keep never sleeps. Nonsense. I\u2019ve heard one snore.'],
] }]))

export const chapel = home('chapel', [11, 11], [
  thing('chapel altar', [5.5, 2.1], [4, 1, 6, 2], 'Altar', [5.5, 3.6], 1.9, 3.4, ['A single land, in a gold frame. You bow. It seems right.', '\u201cBlessed are the patient, for they shall draw it eventually.\u201d', 'The candles lean toward you a little, out of politeness.']),
  thing('chapel bell', [1.9, 2], [1, 1, 2, 2], 'Bell', [2.6, 3.4], 1.8, 2.7, ['You pull. It says \u201cdong,\u201d and so, somewhere, does a dog.', '\u201cRing once for help. Ring twice for a judge.\u201d']),
  { piece: 'chapel pew', at: [3, 5.6], on: [2, 5, 3, 5] }, { piece: 'chapel pew', at: [8, 5.6], on: [7, 5, 8, 5] },
  thing('chapel pew', [3, 7.4], [2, 7, 3, 7], 'Pew', [4.8, 7.4], 2, 1.2, ['Under the cushion: a peanut, a prayer and a proxy.', 'Carved very small: \u201cI only wanted a third land.\u201d']),
  { piece: 'chapel pew', at: [8, 7.4], on: [7, 7, 8, 7] },
  { ...CHEST(9, 2.4), use: { ...CHEST(9, 2.4).use!, name: 'Alms Chest', from: [7.9, 3.7], reach: 1.9 } },
], [{ x: 5.5, y: 2.9, up: 2, strong: 9 }, { x: 5.5, y: 6.6, up: 2.4, strong: 6, far: 8 }], [{ x: 3.7, y: 3.9, facing: S, as: 'Keeper of Candles', lines: [
  ['Come in. All colors welcome. Colorless, too.', 'I light one for everybody who\u2019s been stuck on two lands. We go through a lot of candles.', 'Go in peace, or in response. Whichever\u2019s first.'],
  ['We\u2019re between hymns. The last one had a very long upkeep.', 'I don\u2019t judge. We have a person for that, and they\u2019ve stepped out.', 'If you must curse your draws, use the garden.'],
] }, { x: 7.6, y: 6.5, lines: [['I\u2019m asking for a sign. Any sign. \u201cDRAFT\u201d would do.', 'I come for the quiet, and the cushions.'], ['Shh. I\u2019m counting my blessings. And my lands. Seventeen of each.', 'I promised to be good if I drew the dragon. I drew the dragon. Now look at me.']] }])

/** What the hall of each land has going on in the middle of it (art/stores/rings.ts), in the order of the lands. */
const RINGS: { name: string; tall: number; lines: string[] }[] = [
  { name: 'Scales', tall: 2.9, lines: ['One card against another. They\u2019ve been at it since the hall was opened. It\u2019s very close.', 'Somebody has put a crumb on the left. For fairness, somebody has put one on the right.', '\u201cBALANCE.\u201d It\u2019s banned nearly everywhere else.'] },
  { name: 'Sea Battle', tall: 1.7, lines: ['Two ships, one tub. The red one has been sinking since Tuesday, and is proud of it.', 'A very small voice says \u201cfire,\u201d and another says \u201cin response.\u201d', 'You put a finger in. There\u2019s an outcry.'] },
  { name: 'Pot of Lost Games', tall: 2.3, lines: ['Every game that\u2019s lost here goes in. It\u2019s nearly soup.', 'It winks at you. You didn\u2019t know pots had a side.', 'Something in there says that it kept a one-lander.'] },
  { name: 'Ring', tall: 1.7, lines: ['Round nine hundred and four. Neither of them has landed one. Neither of them has looked.', 'The red one says that he\u2019s winning. The blue one says that he is. The bell has gone home.', 'The prize is a sandwich. It was a sandwich.'] },
  { name: 'Beetle Stump', tall: 1.7, lines: ['Big Bramble against the Duke. The whole village has a leaf on it.', 'They push. They rest. They push. It\u2019s mostly about respect.', 'The mushrooms are the good seats.'] },
  { name: 'Ram Ring', tall: 1.4, lines: ['Bonk. They aren\u2019t cross. It\u2019s how they say good morning.', 'They look at each other for a long time. You could knit a sock in it. Somebody has.', '\u201cPLEASE DO NOT SAY \u2018MINT SAUCE.\u2019\u201d'] },
  { name: 'Lizard Race', tall: 1.4, lines: ['Three lizards, one melon, no finish. They\u2019ve been told about the finish.', 'The gold one is last, or a whole lap ahead. It comes down to whom you ask.', 'You cheer. All three stop, look at you, and go on.'] },
  { name: 'Clockwork Joust', tall: 1.9, lines: ['Wound up every morning. By teatime they only nod as they pass.', 'They\u2019ve missed each other four thousand times. It\u2019s built that way. It\u2019s kinder.', 'A little counter says 0\u20130. It has room for a lot more noughts.'] },
  { name: 'Game of Light', tall: 2.4, lines: ['There\u2019s nobody at either side. It\u2019s still a very good game.', 'You put your hand through the dragon. It\u2019s warm, and a little offended.', '\u201cPLAYER ONE: AWAY. PLAYER TWO: AWAY.\u201d Neither has conceded.'] },
]
/** Where the ring stands, and the two tables: in the middle with a table on either side, or with the tables one above the other across from it. */
const ROUNDS = [{ ring: 7.5, tables: [[3.2, 5.5], [11.8, 5.5]], marshal: [9.9, 3.5] }, { ring: 3.7, tables: [[11.2, 4.5], [11.2, 7.6]], marshal: [7.6, 4] }, { ring: 11.3, tables: [[3.8, 4.5], [3.8, 7.6]], marshal: [7.4, 4] }]
const LAMPS = [0xffe0a0, 0x9fe0ff, 0xb8f07a, 0xff9a58, 0xe8f090, 0xf0b0e0, 0xffecc0, 0xffb860, 0x90f0f0]
const COURTS: [string[], string[]] = [['They\u2019re both at two life, and both pretending not to be.', 'The whole table shakes when somebody declares an attack.'], ['Their graveyards are neater than their hands.', '\u201cIs that a tap or a tilt?\u201d \u201cIt\u2019s a tilt.\u201d \u201cIt\u2019s a tap.\u201d']]
const MARSHAL = [['Swords by the door, decks on the table, excuses in the bin.', 'You want practice with nothing at stake? There\u2019s the straw one. Or a draft: ask at the poster by the card shop.', 'I\u2019ve seen every way to lose. New ones come in on Fridays.'], ['Rules are on the wall. Exceptions are on the other wall.', 'No blood on the felt, please. It never shuffles out.', 'Stand up straight when you mulligan.']]

export const hallName = (region: number): string => `duelists hall ${region}`
export const duelhalls: Furnished[] = RINGS.map(({ name, tall, lines }, region) => {
  const { ring, tables, marshal: [mx, my] } = ROUNDS[region % 3], left = Math.floor(ring) - 1, dummy = ring < 7 ? 13 : 2
  return home(hallName(region), [15, 11], [
    thing('hall board', [7.5, region === 4 ? 1.62 : 1.4], [5, 1, 9, 1], 'Standings', [7.5, 2.6], 2.1, 2.6, ['\u201cWins\u201d and \u201cMoral Wins\u201d have separate columns. One is much longer.', 'Your name isn\u2019t on it. Yet. There\u2019s a space, though, and somebody has drawn a small hat over it.']),
    thing('hall ring', [ring, 6.4], [left, 5, left + 2, 7], name, [ring, 8.6], 2.2, tall, lines),
    ...tables.map(([x, y], i): Furniture => ({ piece: 'hall table', at: [x, y], on: [Math.floor(x - 0.9), Math.floor(y), Math.floor(x + 0.6), Math.floor(y)], use: { name: 'A game going on', from: [x, y + 1.1], reach: 1.5, tall: 1.3, lines: COURTS[i], prompt: 'Watch the game' } })),
    thing('hall dummy', [dummy, 9.1], [dummy - 1, 9, dummy, 9], 'Straw Duelist', [dummy < 7 ? 3.3 : 11.7, 9.1], 1.7, 2.1, ['It never blocks. It never blinks. It\u2019s third in the standings.', 'You give it a stern look. It gives you nothing.']),
    thing('hall rack', [12.8, 1.5], [12, 1, 13, 1], 'Deck Library', [12.7, 2.6], 1.7, 2.3, ['Decks lent out by the hour. Every one is missing a Mountain.', '\u201cReturn them shuffled. Return them AT ALL.\u201d']),
    CHEST(2.1, 1.7, [3.4, 2.6]),
  ], [{ x: ring, y: 7.4, up: 2.7, strong: 11, color: LAMPS[region], far: 7 }, ...tables.map(([x, y]) => ({ x, y, up: 2.2, strong: 7 })), { x: 7.5, y: 3, up: 2.3, strong: 5 }], [
    { x: mx, y: my, facing: S, as: 'Marshal', lines: MARSHAL }, ...tables.flatMap(([x, y]) => [{ x: x - 1.5, y, facing: E, lines: [[]] }, { x: x + 1.5, y, facing: W, lines: [[]] }]),
  ], (sim, room, [marshal, ...players]) => {
    seatThem(room, players)
    const next = nextGoal(sim)
    marshal.lines = ['Pull up a chair with any of them. A card each on the table, the winner keeps both, and once a day is plenty.', ...(next ? [`Win a few, build a better deck, and then go and see ${next.guardian.name} at ${next.site.name}. That\u2019s who the next set is stuck behind.`] : []), ...marshal.lines]
  })
})
