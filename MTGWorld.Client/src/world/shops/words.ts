import { hash2 } from '../rng.ts'

// What a keeper has to say of a card, and of a deal. A word about a card is always the same for that card in that land.

export interface Told { name: string; types: string[]; typeLine: string; colors: string[]; manaValue: number }
const seedOf = (s: string) => [...s].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 9973, 7)
const pick = (of: string[], name: string, salt: number) => of[Math.floor(hash2(seedOf(name), salt, 21) * of.length)]

/** By what a card is; {n} is its name. The first that fits is asked, and one in three times a plain word for any card at all. */
const ABOUT: [(c: Told) => boolean, string[]][] = [
  [c => /Wall/.test(c.typeLine), ['{n}. Never hurt a soul. Never got the chance.', 'A wall. Good. You can lean things on a wall.']],
  [c => /Goblin/.test(c.typeLine), ['{n}! Keep it away from the lamp oil.', 'A goblin. They come in when it rains, you know.']],
  [c => /Elf|Druid/.test(c.typeLine), ['{n}. My cousin sat for the picture.', 'That one waters itself.']],
  [c => /Dragon/.test(c.typeLine), ['{n}. Put it down slowly. Good. Now step back.', 'We had one of those. We had a roof, too.']],
  [c => /Angel/.test(c.typeLine), ['{n}. I always stand up straighter near that one.', 'You\u2019d part with an angel? No, no, I\u2019m not judging.']],
  [c => /Zombie|Skeleton/.test(c.typeLine), ['{n}. Smells about right.', 'It won\u2019t stay in the box. Trust me.']],
  [c => c.types.includes('Creature') && c.manaValue >= 6, ['{n}. It eats more than I do.', 'Big one, {n}. Worth the wait, if you live.', 'I\u2019ve seen {n} win a game by being looked at.']],
  [c => c.types.includes('Creature') && c.manaValue <= 1, ['{n}. Small, but it turns up on time.', 'Everybody laughs at {n} until about turn three.', 'I had a drawer of those. They organized.']],
  [c => c.types.includes('Creature'), ['{n}. An honest day\u2019s work, that one.', 'A good solid body on {n}.', '{n}. I knew somebody with that face.', 'That one looks better by lamplight. Don\u2019t we all.']],
  [c => c.types.includes('Land'), ['{n}. You can never have too much ground under you.', 'A place, is it? {n}. I\u2019ve been. Drafty.']],
  [c => /Aura/.test(c.typeLine), ['{n}. Lovely, until somebody kills what it\u2019s stuck to.', 'It\u2019s all about whom you put it on.']],
  [c => c.types.includes('Artifact'), ['{n}. I\u2019ve no idea what it does. It hums.', 'It still ticks. {n} always ticks.', 'They don\u2019t make {n} like they used to. They don\u2019t make it at all.']],
  [c => c.types.includes('Enchantment'), ['{n}. Put it on the table and nobody forgets it.', 'People read {n} three times, and then they sigh.']],
  [c => c.types.includes('Instant'), ['{n}. Best kept in the hand, with a smile.', 'Nobody expects {n}. Say it quickly.', 'I lost a hat to {n}.']],
  [c => c.types.includes('Sorcery'), ['{n}. Take your time with it. You\u2019ll have to.', 'I once saw {n} clear a room.']],
]
const ANY = ['{n}. Somebody loved this one.', 'Ah, {n}. I\u2019ve been wondering where that went.', '{n}, eh? There\u2019s a deck in that. Not mine.', 'I\u2019d know {n} anywhere. By the corners.', '{n}. You\u2019ve kept it well. Or it\u2019s kept you.']

export function wordOn(card: Told): string {
  const fits = ABOUT.find(([is]) => is(card)), said = fits && hash2(seedOf(card.name), 3, 8) < 0.7 ? pick(fits[1], card.name, 1) : pick(ANY, card.name, 2)
  return said.replaceAll('{n}', card.name)
}

/** What is said when a deal is done, by the land: something bought, something dear, something sold, a set, what the keeper is after, and sleeves. */
export interface Patter { buy: string[]; dear: string[]; sell: string[]; taste: string[]; sleeves: string }
export const PATTER: Record<number, Patter> = {
  0: { buy: ['Entered in the ledger. In ink.', 'May it serve you, and you it.'], dear: ['A worthy card. Walk out slowly, so that they see.'], sell: ['The guild thanks you. The guild also counts it.', 'Fair and square. Mostly square.'], taste: ['Just what the hall was wanting.'], sleeves: 'Properly dressed at last. Shoulders back, all sixty of you.' },
  1: { buy: ['Shake it dry before you shuffle.', 'It\u2019ll curl a bit. Character.'], dear: ['Don\u2019t drop that one. We\u2019d need a diver.'], sell: ['Mind the gap. There. In the boat with it.', 'It\u2019ll go out with the tide. In a good way.'], taste: ['Oh! Oh, I\u2019ve been fishing for one of those.'], sleeves: 'Waterproof. Water resistant. Water adjacent.' },
  2: { buy: ['It was never here. Neither were you.', 'Don\u2019t ask it where it\u2019s been.'], dear: ['It has had four owners. It misses none of them.'], sell: ['I won\u2019t ask. You won\u2019t tell. Lovely.', 'Its ticket says Thursday. They all say Thursday.'], taste: ['Come to me, my beauty. The card. I meant the card.'], sleeves: 'Little coats for the little dead. How thoughtful.' },
  3: { buy: ['HA! Go and hit somebody with it!', 'Still warm! That\u2019s how you know it\u2019s fresh!'], dear: ['That one bites! Good! So should you!'], sell: ['Done! Next! Oh, it\u2019s you again! Done!', 'On the pile! Not THAT pile, that one\u2019s on fire!'], taste: ['YES! That! More of that!'], sleeves: 'Fireproof! Tested it! Mostly!' },
  4: { buy: ['There. The twig is level, and so are we.', 'It knows the way to your deck. Let it lead.'], dear: ['A big trade. The tree will talk about it for a week, so about one word.'], sell: ['Leaf for leaf.', 'It\u2019ll like it here. Plenty of light.'], taste: ['Now that is worth climbing down for.'], sleeves: 'Bark, but thinner.' },
  8: { buy: ['DISPENSED. PLEASE REMOVE YOUR ARM.', 'THANK YOU, VALUED [CUSTOMER].'], dear: ['LARGE PURCHASE DETECTED. CONFETTI IS OUT OF STOCK.'], sell: ['ITEM SWALLOWED. COINS RETURNED. BURP SUPPRESSED.', 'YOUR CARD HAS JOINED US.'], taste: ['PREFERENCE MATCHED. I AM PERMITTED TO BE HAPPY.'], sleeves: 'SIXTY SMALL RAINCOATS APPLIED.' },
}
