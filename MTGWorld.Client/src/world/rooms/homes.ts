import { townsfolk } from '../people.ts'
import { rng } from '../rng.ts'
import type { Area } from '../area.ts'
import type { Sim } from '../sim.ts'
import { actor } from '../sim/people.ts'
import type { Actor } from '../sim/types.ts'
import { CHEST, FIRE, stockChest } from './cottage.ts'
import { type Furnished, type Furniture, furnished, type Lamp } from './plan.ts'
import { seatThem } from './regulars.ts'
import { nextGoal } from '../guardians/next.ts'

// The houses of a town that have a trade or a purpose: the elder's study, the chapel and the duelists' hall. Each has somebody in.

const thing = (piece: string, at: [number, number], on: Furniture['on'], name: string, from: [number, number], reach: number, tall: number, lines: string[]): Furniture => ({ piece, at, on, use: { name, from, reach, tall, lines } })
type Someone = { x: number; y: number; facing?: number; as?: string; lines: string[][] }

/** A home of a kind: the first of those in it is whoever it belongs to, whose lines are one of several sets, by the town. */
function home(name: string, size: [number, number], furniture: Furniture[], lamps: Lamp[], who: Someone[], then?: (sim: Sim, room: Area, people: Actor[]) => void): Furnished {
  return furnished({
    name, size, furniture, lamps,
    finish(sim, room, door) { room.seed = 1 + (sim.town?.id ?? 0); stockChest(sim, room, door) },
    people(sim: Sim, room): Actor[] {
      const { id, region, name: town } = sim.town!, r = rng(3300 + id * 19 + name.length * 101), folk = townsfolk(r, (region + 3 + (id % 5)) % 9, town, 'the next town', 14).filter(o => o.size > 0.85)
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

export const study = home('study', [11, 9], [
  FIRE(5.5),
  thing('shelf', [2.95, 1.4], [2, 1, 3, 1], 'Bookshelf', [2.6, 2.6], 1.6, 2.6, ['\u201cA History of the Stack.\u201d It begins with the last chapter.', '\u201cRules of the Duel, Volume Nine.\u201d There are eleven more on the shelf.', 'A ladder of small bookmarks, each marking the same page.']),
  thing('shelf', [8.05, 1.4], [7, 1, 8, 1], 'Bookshelf', [8, 2.6], 1.6, 2.6, ['\u201cMy Life in Two Colors,\u201d by a mage who played both.', '\u201cWalls I Have Known,\u201d part one of six.']),
  thing('study desk', [5.5, 4.7], [4, 4, 6, 4], 'Desk', [5.5, 5.7], 1.7, 1.5, ['A letter, half written: \u201cDear Guardian, regarding your gate\u2026\u201d', 'A decklist from forty years ago, with one card crossed out and written back in.', 'The quill has been chewed almost bald.']),
  thing('study globe', [9.2, 3.3], [9, 3, 9, 3], 'Globe', [8.2, 3.6], 1.5, 1.8, ['A globe with all six lands on it. The colorless one in the middle is worn away by fingers.', 'You give it a spin. The owner of the globe winces.']),
  thing('study telescope', [1.8, 3.6], [1, 3, 1, 3], 'Telescope', [2.8, 3.7], 1.5, 1.8, ['It\u2019s pointed at the card shop.', 'The moon, very close. You could swear somebody up there is shuffling cards.']),
  CHEST(9, 6.5), { piece: 'plant', at: [1.5, 7.4], on: [1, 7, 1, 7] },
], [{ x: 5.5, y: 4.6, up: 1.7, strong: 7 }], [{ x: 5.5, y: 3.55, facing: S, as: 'Elder', lines: [
  ['Sit, sit. Not on that chair, that\u2019s the cat\u2019s. So is that one.', 'There\u2019s only one set of cards at first. Every time somebody beats a guardian, the carters bring a new one.', 'Every gate between the lands has a guardian. Beat the guardian in a duel, and that gate stays open for good.'],
  ['So you\u2019re a duelist too. Then learn your own deck first. Look through it before you change it.', 'Read the card. Then read it again. Then ask me, and I\u2019ll read it to you.', 'Shops in each land pay more for different cards. Ask the keeper what sells before you sell.'],
  ['They have forbidden my favorite card three times in my life. I\u2019ve still got it. Don\u2019t tell.', 'Keep to the roads if you\u2019re in a hurry. Go through the wild if you want creatures to duel.', 'There\u2019s a keep in the middle of every land, and a guardian in every keep. They\u2019re stronger than those at the gates.'],
] }])

export const chapel = home('chapel', [11, 11], [
  thing('chapel altar', [5.5, 2.1], [4, 1, 6, 2], 'Altar', [5.5, 3.6], 1.9, 3.4, ['A single land card, in a gold frame. You bow. It seems right.', '\u201cBlessed are the patient, for they shall draw it eventually.\u201d', 'The candles lean toward you a little, out of politeness.']),
  thing('chapel bell', [1.9, 2], [1, 1, 2, 2], 'Bell', [2.6, 3.4], 1.8, 2.7, ['You pull the rope. The bell goes \u201cdong.\u201d Somewhere a dog answers.', '\u201cRing once for help. Ring twice for a judge.\u201d']),
  { piece: 'chapel pew', at: [3, 5.6], on: [2, 5, 3, 5] }, { piece: 'chapel pew', at: [8, 5.6], on: [7, 5, 8, 5] },
  thing('chapel pew', [3, 7.4], [2, 7, 3, 7], 'Pew', [4.8, 7.4], 2, 1.2, ['Under the cushion: a peanut, a button and a homemade card.', 'Carved very small: \u201cI only wanted a third land.\u201d']),
  { piece: 'chapel pew', at: [8, 7.4], on: [7, 7, 8, 7] },
  { ...CHEST(9, 2.4), use: { ...CHEST(9, 2.4).use!, name: 'Alms Chest', from: [7.9, 3.7], reach: 1.9 } },
], [{ x: 5.5, y: 2.9, up: 2, strong: 9 }, { x: 5.5, y: 6.6, up: 2.4, strong: 6, far: 8 }], [{ x: 3.7, y: 3.9, facing: S, as: 'Keeper of Candles', lines: [
  ['Come in. Every color of mage is welcome here.', 'I light a candle for everybody who lost because they drew no lands. We go through a lot of candles.', 'Go in peace, and may you draw the lands you need.'],
  ['You\u2019ve just missed the singing. It\u2019s better that way. I sing.', 'You can sit here as long as you like. Nobody in a chapel will ask you for a duel.', 'If you must curse your luck, please do it in the garden.'],
] }, { x: 7.6, y: 6.5, lines: [['I\u2019m praying for a good draft. The last three went badly.', 'I come for the quiet, and the cushions.'], ['Shh. I\u2019m counting the lands in my deck. Seventeen. It\u2019s very calming.', 'I promised to be good if I drew the dragon. I drew the dragon. Now look at me.']] }])

export const duelhall = home('duelists hall', [15, 10], [
  thing('hall board', [7.5, 1.4], [5, 1, 9, 1], 'Standings', [7.5, 2.6], 2.1, 2.6, ['\u201cWins\u201d and \u201cNearly Won\u201d have separate columns. The second one is much longer.', 'Your name isn\u2019t on it. Yet. There\u2019s a space, though, and somebody has drawn a small hat over it.']),
  thing('hall table', [4, 4.8], [3, 4, 4, 4], 'A game going on', [4, 5.9], 1.5, 1.3, ['Both players are down to two life, and both are trying to look calm.', 'The whole table shakes when somebody declares an attack.']),
  thing('hall table', [11, 4.8], [10, 4, 11, 4], 'A game going on', [11, 5.9], 1.5, 1.3, ['Both graveyards are full, and nobody has any cards left in hand.', '\u201cIs that land tapped, or just crooked?\u201d \u201cCrooked.\u201d \u201cIt\u2019s tapped.\u201d']),
  thing('hall dummy', [2, 7.6], [1, 7, 2, 7], 'Straw Duelist', [3.3, 7.6], 1.7, 2.1, ['A straw man to practice on. It never blocks. It\u2019s still third in the standings.', 'You give it a stern look. It gives you nothing.']),
  thing('hall rack', [12.8, 1.5], [12, 1, 13, 1], 'Deck Library', [12.7, 2.6], 1.7, 2.3, ['Decks lent out by the hour. Every one is missing a Mountain.', '\u201cReturn them shuffled. Return them AT ALL.\u201d']),
  CHEST(2.1, 1.7, [3.4, 2.6]), { piece: 'plant', at: [13.5, 8.4], on: [13, 8, 13, 8] },
], [{ x: 4, y: 4.8, up: 2.2, strong: 8 }, { x: 11, y: 4.8, up: 2.2, strong: 8 }, { x: 7.5, y: 3, up: 2.3, strong: 6 }], [
  { x: 7.5, y: 4.1, facing: S, as: 'Marshal', lines: [['Welcome to the Duelists\u2019 Hall. Leave your sword by the door and put your deck on the table.', 'Would you like to play without staking a card? Enter a draft. There\u2019s a poster by the card shop.', 'I\u2019ve watched ten thousand duels. Most of them were lost by keeping a bad first hand.'], ['The rules are on that wall. The exceptions are on the other three.', 'The better your deck, the better the cards you can win. Come back whenever you\u2019ve improved yours.', 'If your first hand is bad, take a mulligan. There\u2019s no shame in it.']] },
  { x: 2.5, y: 4.8, facing: E, lines: [[]] }, { x: 5.5, y: 4.8, facing: W, lines: [[]] }, { x: 9.5, y: 4.8, facing: E, lines: [[]] }, { x: 12.5, y: 4.8, facing: W, lines: [[]] },
], (sim, room, [marshal, ...players]) => {
  seatThem(room, players)
  const next = nextGoal(sim)
  marshal.lines = ['Anybody at these tables will duel you, once a day each. You each stake a card, and the winner keeps both.', ...(next ? [`Once your deck is good, go and duel ${next.guardian.name}, the guardian at ${next.site.name.replace(/^The /, 'the ')}. Beat that one, and the next set of cards comes out.`] : []), ...marshal.lines]
})
