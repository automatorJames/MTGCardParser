import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CHEST, FIRE, stockChest } from './cottage.ts'
import { type Furnished, type Furniture, furnished, type Lamp } from './plan.ts'

// The houses of a town that have a trade or a purpose: the elder's study, the smithy, the chapel and the duelists' hall. Each has somebody in.

const thing = (piece: string, at: [number, number], on: Furniture['on'], name: string, from: [number, number], reach: number, tall: number, lines: string[]): Furniture => ({ piece, at, on, use: { name, from, reach, tall, lines } })
type Someone = { x: number; y: number; facing?: number; as?: string; lines: string[][] }

/** A home of a kind: the first of those in it is whoever it belongs to, whose lines are one of several sets, by the town. */
function home(name: string, size: [number, number], furniture: Furniture[], lamps: Lamp[], who: Someone[]): Furnished {
  return furnished({
    name, size, furniture, lamps,
    finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); stockChest(sim, room, door) },
    people(sim: Sim, room): Actor[] {
      const { id, region, name: town } = sim.town!, r = rng(3300 + id * 19 + name.length * 101), folk = townsfolk(r, (region + 3 + (id % 5)) % 9, town, 'the next town', 14).filter(o => o.size > 0.85)
      void room
      return who.map((w, i) => {
        const one = folk[i], a = actor(sim, 'villager', region, w.as ? `${one.name.split(' ')[0]} the ${w.as}` : one.name, null, w.x, w.y)
        if (w.facing !== undefined) a.facing = a.stays = w.facing
        return Object.assign(a, { variant: one.variant, size: one.size, lines: w.lines[id % w.lines.length] })
      })
    },
  })
}
const E = 0, S = Math.PI / 2, W = Math.PI

export const study = home('study', [11, 9], [
  FIRE(5.5),
  thing('shelf', [2.95, 1.4], [2, 1, 3, 1], 'Bookshelf', [2.6, 2.6], 1.6, 2.6, ['\u201cA History of the Stack, in Reverse.\u201d', '\u201cRulings, Volume Nine: Why Not.\u201d', 'A ladder of small bookmarks, each marking the same page.']),
  thing('shelf', [8.05, 1.4], [7, 1, 8, 1], 'Bookshelf', [8, 2.6], 1.6, 2.6, ['\u201cMy Life in Two Colors.\u201d Signed. By the reader.', '\u201cWalls I Have Known.\u201d It\u2019s part one of six.']),
  thing('study desk', [5.5, 4.7], [4, 4, 6, 4], 'Desk', [5.5, 5.7], 1.7, 1.5, ['A letter, half written: \u201cDear Guardian, regarding your gate\u2026\u201d', 'A decklist from forty years ago, with one card crossed out and written back in.', 'The quill has been chewed by a professional.']),
  thing('study globe', [9.2, 3.3], [9, 3, 9, 3], 'Globe', [8.2, 3.6], 1.5, 1.8, ['Six lands and a hole in the middle where someone kept putting their finger.', 'You give it a spin. The elder flinches.']),
  thing('study telescope', [1.8, 3.6], [1, 3, 1, 3], 'Telescope', [2.8, 3.7], 1.5, 1.8, ['It\u2019s pointed at the card shop.', 'The moon, very close. Somebody up there is shuffling.']),
  CHEST(9, 6.5), { piece: 'plant', at: [1.5, 7.4], on: [1, 7, 1, 7] },
], [{ x: 5.5, y: 4.6, up: 1.7, strong: 7 }], [{ x: 5.5, y: 3.55, facing: S, as: 'Elder', lines: [
  ['Sit, sit. Not there. Not there either.', 'When I was young we had one set, and we were grateful, and we were wrong about every card in it.', 'The gates weren\u2019t always shut. Somebody lost a game, and sulked. That\u2019s all history is.'],
  ['You\u2019re the one with the deck. Everybody\u2019s the one with the deck.', 'Read the card. Then read it again. Then ask me, and I\u2019ll read it to you.', 'Each land pays for something different. That\u2019s not trade, that\u2019s character.'],
  ['I\u2019ve outlived three banned lists.', 'Take the middle road and you\u2019ll meet everyone. Take the edge and you\u2019ll meet yourself. The middle has better soup.', 'They say a keep never sleeps. Nonsense. I\u2019ve heard one snore.'],
] }])

export const smithy = home('smithy', [11, 9], [
  thing('smithy fire', [5.5, 2], [4, 1, 6, 2], 'Forge', [5.5, 3.3], 1.8, 2.2, ['The coals mutter to each other.', 'You hold your hands out. The forge holds its heat out. It\u2019s an understanding.']),
  thing('smithy anvil', [5.5, 4.6], [5, 4, 5, 4], 'Anvil', [6.4, 4.8], 1.3, 1.4, ['It rings, and then it rings a little more, to be sure.', 'A horseshoe, or possibly a very short sword.']),
  thing('smithy rack', [8.9, 1.4], [8, 1, 9, 1], 'Rack', [8.8, 2.6], 1.6, 2.4, ['\u201cSharp end AWAY from the customer.\u201d', 'One of the shields has a face-shaped dent in it. The other side has a face.']),
  thing('smithy bench', [1.6, 3.6], [1, 2, 1, 4], 'Workbench', [2.7, 3.7], 1.7, 1.5, ['Nails, sorted by mood.', 'A tiny suit of armor. For a cat? For a cat.']),
  CHEST(9, 6.2), { piece: 'barrel', at: [1.6, 6.6], on: [1, 6, 1, 6] }, { piece: 'barrel', at: [2.6, 7.4], on: [2, 7, 2, 7] },
], [{ x: 5.5, y: 2.9, up: 1.1, strong: 14, color: 0xff8a3a, far: 8 }, { x: 5.5, y: 6, up: 2, strong: 5 }], [{ x: 4.3, y: 4.7, facing: E, as: 'Smith', lines: [
  ['Mind the hot bit. It\u2019s all hot bit.', 'I make swords for people who play cards. They like how it looks on the hip.', 'You could shave with that. I did. Once.'],
  ['Everyone wants a legendary sword. Nobody wants a legendary hinge.', 'Bring me iron. Or sandwiches. I can work with sandwiches.', 'If it squeaks, it\u2019s finished. If it stops squeaking, bring it back.'],
] }])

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

export const duelhall = home('duelists hall', [15, 10], [
  thing('hall board', [7.5, 1.4], [5, 1, 9, 1], 'Standings', [7.5, 2.6], 2.1, 2.6, ['\u201cWins\u201d and \u201cMoral Wins\u201d have separate columns. One is much longer.', 'Your name isn\u2019t on it. Yet. There\u2019s a space, though, and somebody has drawn a small hat over it.']),
  thing('hall table', [4, 4.8], [3, 4, 4, 4], 'Duel', [4, 5.9], 1.5, 1.3, ['They\u2019re both at two life, and both pretending not to be.', 'The whole table shakes when somebody declares an attack.']),
  thing('hall table', [11, 4.8], [10, 4, 11, 4], 'Duel', [11, 5.9], 1.5, 1.3, ['Their graveyards are neater than their hands.', '\u201cIs that a tap or a tilt?\u201d \u201cIt\u2019s a tilt.\u201d \u201cIt\u2019s a tap.\u201d']),
  thing('hall dummy', [2, 7.6], [1, 7, 2, 7], 'Straw Duelist', [3.3, 7.6], 1.7, 2.1, ['It never blocks. It never blinks. It\u2019s third in the standings.', 'You give it a stern look. It gives you nothing.']),
  thing('hall rack', [12.8, 1.5], [12, 1, 13, 1], 'Deck Library', [12.7, 2.6], 1.7, 2.3, ['Decks lent out by the hour. Every one is missing a Mountain.', '\u201cReturn them shuffled. Return them AT ALL.\u201d']),
  CHEST(2.1, 1.7, [3.4, 2.6]), { piece: 'plant', at: [13.5, 8.4], on: [13, 8, 13, 8] },
], [{ x: 4, y: 4.8, up: 2.2, strong: 8 }, { x: 11, y: 4.8, up: 2.2, strong: 8 }, { x: 7.5, y: 3, up: 2.3, strong: 6 }], [
  { x: 7.5, y: 4.1, facing: S, as: 'Marshal', lines: [['Swords by the door, decks on the table, excuses in the bin.', 'You want practice? Hit the straw one. It can\u2019t concede.', 'I\u2019ve seen every way to lose. New ones come in on Fridays.'], ['Rules are on the wall. Exceptions are on the other wall.', 'No blood on the felt, please. It never shuffles out.', 'Stand up straight when you mulligan.']] },
  { x: 2.5, y: 4.8, facing: E, lines: [['I\u2019m winning. Don\u2019t look at the board.', 'One more turn. It\u2019s always one more turn.']] }, { x: 5.5, y: 4.8, facing: W, lines: [['They\u2019ve been thinking so long that I\u2019ve grown as a person.', 'I have it. Do I have it? I have it.']] },
  { x: 9.5, y: 4.8, facing: E, lines: [['Attack? Attack. Attack!', 'I only came in to get out of the rain.']] }, { x: 12.5, y: 4.8, facing: W, lines: [['No blocks. Wait. No, no blocks. Wait.', 'My deck is a gift from my aunt. So is my temper.']] },
])
