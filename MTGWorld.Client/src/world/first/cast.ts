import type { Rival } from '../mobs.ts'
import type { Snapshot } from '../sim/snapshot.ts'

// Who is met in the first minutes of a new game, and what they say.

/** Whoever wants to play first: somebody's little one, in the manner of the land, drawn as its elders are but small. Their decks are in MTGWorld.Server/First/Young.cs, by the same names. */
export const YOUNG: Pick<Rival, 'look' | 'name' | 'girth'>[] = [
  { look: 'savannahLions', name: 'Lion Cub', girth: [0.5, 0.95, 1.8] },
  { look: 'lordOfAtlantis', name: 'Crown Prince of Atlantis', girth: [0.45, 0.42, 2] },
  { look: 'sengirVampire', name: "Baron's Nephew", girth: [0.5, 0.45, 1.65] },
  { look: 'shivanDragon', name: 'Shivan Hatchling', girth: [0.8, 1.15, 2.2] },
  { look: 'grizzlyBears', name: 'Bear Cub', girth: [0.5, 0.95, 1.7] },
]
/** How large they are, beside a grown one; and the life of their bodies, which gives them four in a duel. */
export const SMALL = 0.62, LIFE = 1

/** What Fennel says, a line to a time. Of several, one after the other. */
export const SAYS = {
  stuck: ['Psst! Down here! In the brambles!', 'I was only looking. The brambles were looking back.', 'You\u2019ve got a blade! Swing it! At the brambles!'],
  hurt: ['Mind my hair!', 'The brambles! Not the Fennel!'],
  free: 'Phew! I\u2019m Fennel. Come and see what I found!',
  come: ['This way!', 'Come on, slowpoke!', 'It\u2019s not far!', 'Over here!'],
  fence: 'In there! Hup, over the fence!',
  over: ['Jump! It\u2019s only a little fence!', 'Hup! Like this!', 'It\u2019s been waiting all day.'],
  near: 'It wants to play cards. It always wants to play cards.',
  won: 'You won! So you keep its card. That\u2019s the rule!',
  lost: 'It won! So it keeps your card. That\u2019s the rule. Come on, I know a shop.',
  shop: 'Now it goes in your deck. I know a place!',
  gate: 'In here! Mind the flowers.',
  street: 'Up to the square, then left! You can smell the cardboard.',
  door: 'This one! Wipe your feet.',
  deck: ['Let\u2019s see your cards! One goes in, one comes out.', 'He sells them, he buys them. I only look.'],
  done: 'Ooh. Better than mine! You could beat things for their cards, and then beat one of the big ones who sit at the gates. They\u2019re sitting on the NEXT SET.',
  wave: 'Suit yourself! I\u2019ll be in the shop.',
  /** Whenever they meet again. */
  again: ['Have you beaten a big one yet? At the gates, or in a keep! Every time one\u2019s beaten, a new set comes out. I\u2019ve saved up four coins.', 'One in, one out. That\u2019s how mine got good.', 'I\u2019m not allowed at the land box anymore.', 'I beat a wolf once. It was a small wolf. It was a dog.', 'The brambles say hello.'],
} as const

/** What a game that has only just begun goes on from: nothing, but for the first minutes being still to come. The place is nowhere, so the player stays where new players stand. */
export const FRESH: Snapshot = { time: 0, where: '', at: [-1000, -1000], beaten: [], opened: [], emptied: [], insides: {}, systems: { first: { step: 'stuck' } } }
