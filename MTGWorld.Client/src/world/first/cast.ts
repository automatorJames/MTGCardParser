import type { Snapshot } from '../sim/snapshot.ts'

// Who is met in the first minutes of a new game besides the player's parents (family.ts), and what they say.

/** Fennel's cousin, whose deck is in MTGWorld.Server/First/Cousin.cs: as strong as the weakest creature there is. */
export const COUSIN = { name: 'Peregrine', look: 'cousin', strength: 1, life: 16 }

/** What Fennel gives for beating the cousin, and for having lost, as the server has it (FirstModule). */
export const PRIZE = 200, PITY = 100

/** What Fennel says. Of several lines about one thing that is over and over so, one after the other; the rest all in a row. */
export const SAYS = {
  stuck: ['Help! Over here! In the brambles!', 'I only wanted a look at the berries. Now I\u2019m stuck.', 'Can you cut me out? Swing at the brambles!'],
  hurt: ['Mind my hair!', 'The brambles! Not the Fennel!'],
  free: ['Phew! Thank you! I\u2019m Fennel.', 'Wait, is that a deck? You\u2019ve got a deck!', `Hey, if you can beat my cousin, I\u2019ll give you ${PRIZE} coins!`, 'My family has heaps of coins. Come on, it\u2019s this way!'],
  come: ['This way!', 'Come on!', 'My cousin is just over there!'],
  there: 'Peregrine! I\u2019ve found somebody who plays!',
  won: ['You won! You really won! Did you see that face?', `A deal\u2019s a deal. Here, ${PRIZE} coins!`],
  lost: ['Oh my. Your deck sucks quite a bit\u2026', `Here, take these ${PITY} coins, and buy some better cards.`],
  drawn: ['Nobody won? I\u2019ve never seen that before.', `Here, take ${PITY} coins, and buy some better cards.`],
  shop: (town: string) => `There\u2019s a card shop in ${town}. That\u2019s where I\u2019m going now.`,
  what: 'Everything you do brings the NEXT SET of cards nearer. Beating a guardian at a gate brings it nearest!',
  bye: 'See you there!',
  /** Whenever they meet again. */
  again: ['Have you beaten a guardian yet? They\u2019re at the gates, and in the keeps! Beat one, and the next set of cards is almost here.', 'Every time you win a good card, swap it for a weak one in your deck. That\u2019s how mine got good.', 'The lands in that box are free. Peregrine still paid for them.', 'Peregrine wants another duel with you. I said you were busy.'],
} as const

/** What the cousin says, on meeting the player also how a duel begins here and how in a town: to whoever comes along alone, on meeting the player, at the table, and after it. */
export const PROUD = {
  alone: ['Have you seen Fennel? My cousin is late, as usual.', 'Please don\u2019t stand so near. This coat is new.'],
  hail: 'This is who you found, Fennel? In those clothes?',
  /** By whether duels on the road begin with two lands in play, which the player can change in the settings. */
  rules: (lands: boolean) => lands
    ? ['Very well. We\u2019ll both start with two basic lands in play, as is the fashion for quick duels like this.', 'The drafts and tournaments in towns work differently. Those are full games: you start at 20 life, with no lands in play.']
    : ['Very well. I hear you like to lay every land yourself. So we both start with none in play. How quaint.', 'The drafts and tournaments in towns are longer still. Those are full games: you start at 20 life.'],
  begin: 'Every card in my deck was expensive. We play without an ante, just for fun. I wouldn\u2019t want to win anything of yours.',
  hurt: 'Mind the coat!',
  won: 'Of course I won. I only buy the best.',
  lost: 'That was luck! I wasn\u2019t even looking at my cards.',
  drawn: 'I would have won on my next turn.',
} as const

/** What a game that has only just begun goes on from: nothing, but for the first minutes being still to come. The place is nowhere, as they begin by going to where they are to be. */
export const FRESH: Snapshot = { time: 0, where: '', at: [-1000, -1000], beaten: [], opened: [], emptied: [], insides: {}, systems: { first: { step: 'home', tale: 2 } } }
