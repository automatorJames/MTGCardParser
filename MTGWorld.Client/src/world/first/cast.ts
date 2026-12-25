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
  stuck: ['Psst! Down here! In the brambles!', 'I only wanted a look at the berries. Now I\u2019m stuck.', 'You\u2019ve got a blade! Swing it! At the brambles!'],
  hurt: ['Mind my hair!', 'The brambles! Not the Fennel!'],
  free: 'Phew! I\u2019m Fennel. Come and see what I found!',
  come: ['This way!', 'Come on, slowpoke!', 'It\u2019s not far!', 'Over here!'],
  fence: 'In there! Hup, over the fence!',
  over: ['Jump! It\u2019s only a little fence!', 'Hup! Like this!', 'There\u2019s a creature in here with a deck of its own!'],
  near: 'It wants to duel you! It\u2019s only little. Walk up to it.',
  won: 'You won! So you keep the card it staked. That\u2019s the rule!',
  lost: 'It won, so it keeps the card you staked. That\u2019s the rule. Come on, I know a shop.',
  shop: 'Now let\u2019s put a card in your deck. I know a shop!',
  gate: 'In here! Mind the flowers.',
  street: 'Up to the square, then left! It\u2019s the card shop.',
  door: 'This one! Wipe your feet.',
  deck: ['Let\u2019s see your cards! Put a good one in your deck, and take a weak one out.', 'The shopkeeper buys cards and sells them. I only look.'],
  done: 'Ooh. Better than mine! Now go and beat creatures for their cards. When your deck\u2019s good, beat a guardian at one of the gates. Then the NEXT SET comes out!',
  wave: 'Suit yourself! I\u2019ll be in the shop.',
  /** Whenever they meet again. */
  again: ['Have you beaten a guardian yet? They\u2019re at the gates, and in the keeps! Every time one\u2019s beaten, a new set of cards comes out. I\u2019ve saved up four coins.', 'Every time you win a good card, swap it for a weak one in your deck. That\u2019s how mine got good.', 'The lands in that box are free. I took forty. Now I\u2019m not allowed at the box anymore.', 'I beat a wolf once. It was a small wolf. It was a dog.', 'Thanks for cutting me out of the brambles! I\u2019ve only been back in twice.'],
} as const

/** What a game that has only just begun goes on from: nothing, but for the first minutes being still to come. The place is nowhere, so the player stays where new players stand. */
export const FRESH: Snapshot = { time: 0, where: '', at: [-1000, -1000], beaten: [], opened: [], emptied: [], insides: {}, systems: { first: { step: 'stuck' } } }
