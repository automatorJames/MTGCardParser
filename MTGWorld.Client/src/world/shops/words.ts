import { hash2 } from '../rng.ts'

// What a keeper has to say of a card, and of a deal. A word about a card is always the same for that card in that land.

export interface Told { name: string; types: string[]; typeLine: string; colors: string[]; manaValue: number }
const seedOf = (s: string) => [...s].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 9973, 7)
const pick = (of: string[], name: string, salt: number) => of[Math.floor(hash2(seedOf(name), salt, 21) * of.length)]

/** By what a card is; {n} is its name. The first that fits is asked, and one in three times a plain word for any card at all. */
const ABOUT: [(c: Told) => boolean, string[]][] = [
  [c => /Wall/.test(c.typeLine), ['{n}. Never hurt a soul. Never got the chance.', 'A wall. Good. You can lean things on a wall.']],
  [c => /Goblin/.test(c.typeLine), ['{n}! Keep it away from the lamp oil.', 'A goblin. Small, cheap, and always the first to attack.']],
  [c => /Elf|Druid/.test(c.typeLine), ['{n}. My cousin says she\u2019s the one in the picture. She isn\u2019t.', '{n}. Good for a green deck. It gives you more mana to play with.']],
  [c => /Dragon/.test(c.typeLine), ['{n}. Put it down slowly. Good. Now step back.', '{n}! We had a real one in this town once. We had a second floor then, too.']],
  [c => /Angel/.test(c.typeLine), ['{n}. I always stand up straighter near that one.', 'You\u2019d part with an angel? No, no, I\u2019m not judging.']],
  [c => /Zombie|Skeleton/.test(c.typeLine), ['{n}. Smells about right.', '{n}. I keep that one in a separate box. It upsets the others.']],
  [c => c.types.includes('Creature') && c.manaValue >= 6, ['{n}. It eats more than I do.', 'Big one, {n}. Worth the wait, if you live.', 'I\u2019ve seen people give up as soon as {n} hit the table.']],
  [c => c.types.includes('Creature') && c.manaValue <= 1, ['{n}. Small, but it turns up on time.', 'Everybody laughs at {n} until about turn three.', '{n}. Small creatures win duels too, if you have enough of them.']],
  [c => c.types.includes('Creature'), ['{n}. An honest day\u2019s work, that one.', 'A good solid body on {n}.', '{n}. Nothing fancy, but it does its work in a duel.', '{n}. A decent creature. Your deck could do worse.']],
  [c => c.types.includes('Land'), ['{n}. A good land. People always forget how much the lands matter.', '{n}. I\u2019ve been there. Nice view, bad inn.']],
  [c => /Aura/.test(c.typeLine), ['{n}. Lovely, until somebody kills the creature you\u2019ve put it on.', '{n}. Put it on a creature that\u2019s hard to kill, that\u2019s my advice.']],
  [c => c.types.includes('Artifact'), ['{n}. Any color of deck can play that. That\u2019s the beauty of artifacts.', '{n}. It\u2019s an artifact, so it goes in any deck at all.', 'They don\u2019t make things like {n} anymore. They ought to.']],
  [c => c.types.includes('Enchantment'), ['{n}. Put it on the table and nobody forgets it.', 'People read {n} three times, and then they sigh.']],
  [c => c.types.includes('Instant'), ['{n}. You can cast it on the other player\u2019s turn. Wait for the right moment.', 'Nobody ever expects {n}. That\u2019s why it works.', 'I lost my best card to {n} once. I never saw it coming.']],
  [c => c.types.includes('Sorcery'), ['{n}. Take your time with it. You\u2019ll have to.', 'I once saw {n} turn a lost duel around.']],
]
const ANY = ['{n}. Somebody loved this one.', 'Ah, {n}. I\u2019ve been wondering where that went.', '{n}, eh? You could build a whole deck around that.', 'Oh, I like {n}. I\u2019ve lost to it often enough.', '{n}. A good card in the right deck. Is yours the right deck?']

export function wordOn(card: Told): string {
  const fits = ABOUT.find(([is]) => is(card)), said = fits && hash2(seedOf(card.name), 3, 8) < 0.7 ? pick(fits[1], card.name, 1) : pick(ANY, card.name, 2)
  return said.replaceAll('{n}', card.name)
}

/** What is said when a deal is done, by the land: something bought, something dear, something sold, a set, what the keeper is after, and sleeves. */
export interface Patter { buy: string[]; dear: string[]; sell: string[]; taste: string[]; sleeves: string }
export const PATTER: Record<number, Patter> = {
  0: { buy: ['Entered in the ledger. In ink.', 'May it serve you, and you it.'], dear: ['A worthy card. Walk out slowly, so that they see.'], sell: ['The guild thanks you. The guild also counts it.', 'Fair and square. A pleasure, duelist.'], taste: ['Just the card we were missing! Thank you.'], sleeves: 'Your deck is properly dressed at last. Those sleeves will keep the wear off.' },
  1: { buy: ['Shake it dry before you shuffle.', 'Sold! It\u2019s a little damp. Lay it flat tonight and it\u2019ll be fine.'], dear: ['Don\u2019t drop that one. We\u2019d need a diver.'], sell: ['Thank you, I\u2019ll take it. Into the boat with it.', 'I\u2019ll buy that. It\u2019ll be sold again before high tide.'], taste: ['Oh! I\u2019ve been looking for one of those for weeks! Thank you!'], sleeves: 'Good sleeves, those. They keep the damp out, and the wear off.' },
  2: { buy: ['It was never here. Neither were you.', 'Don\u2019t ask it where it\u2019s been.'], dear: ['You\u2019re its fifth owner. Be good to it.'], sell: ['I\u2019ll buy it, and I won\u2019t ask where you got it. Lovely.', 'Here are your coins. It goes on the shelf tonight.'], taste: ['Come to me, my beauty. The card. I meant the card.'], sleeves: 'Sleeves for the whole deck. How thoughtful. Your cards will last twice as long.' },
  3: { buy: ['HA! Go and hit somebody with it!', 'Good buy! It\u2019s still warm from the forge!'], dear: ['I\u2019ll take it! I like that one! It hits hard!'], sell: ['Done! Next! Oh, it\u2019s you again! Done!', 'Bought! Throw it on the pile! Not THAT pile, that one\u2019s on fire!'], taste: ['YES! That\u2019s what I\u2019m after! Bring me more of those!'], sleeves: 'Sleeves! Good! These are nearly fireproof! I tested most of them!' },
  4: { buy: ['There. The scales are level, so it\u2019s yours.', 'A fair swap. May it do well in your deck.'], dear: ['That was a big swap! The whole tree will be talking about it.'], sell: ['One of yours for one of mine. A good swap, dear.', 'Thank you. Somebody will climb up here for that one.'], taste: ['Oh, that\u2019s just the kind I\u2019m fond of! Thank you.'], sleeves: 'Sleeves. Very wise. Every tree has bark, and every card should have a sleeve.' },
  8: { buy: ['DISPENSED. PLEASE REMOVE YOUR ARM.', 'THANK YOU, VALUED [CUSTOMER].'], dear: ['LARGE PURCHASE DETECTED. CONFETTI IS OUT OF STOCK.'], sell: ['ITEM SWALLOWED. COINS RETURNED. BURP SUPPRESSED.', 'THANK YOU. YOUR CARD IS NOW IN THE MACHINE.'], taste: ['THIS IS A CARD THE MACHINE WANTED. IT HAS PAID YOU EXTRA. I AM PERMITTED TO SMILE.'], sleeves: 'YOUR DECK IS NOW IN SLEEVES. IT IS SAFE FROM SCRATCHES.' },
}
