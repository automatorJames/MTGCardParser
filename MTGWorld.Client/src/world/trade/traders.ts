import type { Area } from '../area.ts'
import { hash2 } from '../rng.ts'
import { type Soul, type Spot, soulsIn } from '../talk/who.ts'

// People in the card shops who have their binder with them and want to trade: cards for cards, and never a
// coin. Who of them it is on which day is settled here, and how each of them talks. What is in a binder, what they are after and what
// they agree to is for the server to say (MTGWorld.Server/Shops/Traders.cs), and so is whether they are shrewd or easygoing.

/** The same three as the server's (Traders.Natures). */
export type Nature = 'shrewd' | 'fair' | 'loose'
export const TRADING: readonly Spot[] = ['store', 'hall']
/** How often there is nobody in a place who wants to trade, and how often one; otherwise it is two, and never more (Traders.MostPlace). */
export const NOBODY = 0.35, ONE = 0.45

/** Those who want to trade on a day, of those who are about in a town's shop or of those at its tables: the same ones all day. Whoever works there doesn't. */
export function tradersIn(world: Area, town: number, spot: Spot, day: number): Soul[] {
  const salt = TRADING.indexOf(spot), seed = (world.seed ?? 0) * 31 + salt * 977 + 5
  if (salt < 0) return []
  const all = soulsIn(world, town, spot).filter(s => s.nth > 0 && s.look === 'villager'), roll = hash2(town, day, seed), count = roll < NOBODY ? 0 : roll < NOBODY + ONE ? 1 : 2
  const luck = (s: Soul) => hash2(town * 100 + s.nth, day, seed + 1)
  return all.sort((a, b) => luck(a) - luck(b) || a.nth - b.nth).slice(0, count)
}

/** In a list of words {theirs} is a card in their binder, {yours} one or two of the player's, and {card} the one it is about. */
interface Talk { hello: string[]; again: string[]; pitch: string[]; close: string[]; short: string[]; far: string[]; add: string[]; much: string[]; gone: string[]; deal: string[] }

export const TALK: Record<Nature, Talk> = {
  shrewd: {
    hello: ['I know what every card in here is worth, down to the last coin. Make me an offer.', 'Let\u2019s trade. I should tell you that I\u2019ve never once made a bad trade.', 'You may look at my binder. Please don\u2019t breathe on it.'],
    again: ['You again! Our last trade was very good. For me, I mean.', 'Back for more? I\u2019ve been looking forward to your cards.'],
    pitch: ['My {theirs} for your {yours}. You won\u2019t get a better offer than that from me.', 'I could let you have {theirs} for {yours}. I\u2019m being generous.'],
    close: ['Nearly, but not quite. I did the sum twice.', 'You\u2019re a little short, and I think that you know it.'],
    short: ['That\u2019s too little. Did you hope that I wouldn\u2019t count?', 'No. My card is worth a good deal more than that.'],
    far: ['No. I can add, you know.', 'Is that a joke? I don\u2019t joke about cards.'],
    add: ['Put {card} on top, and it\u2019s a deal.', 'I\u2019d agree if you added {card}.'],
    much: ['Take {card} back. The rest is enough.'],
    gone: ['That\u2019s enough offers for one day. Come back tomorrow, and bring better ones.', 'We\u2019re done here. Tomorrow you can try again, with more cards.'],
    deal: ['Deal! It\u2019s a pleasure to do business with you.', 'Deal. Don\u2019t look up what those were worth until I\u2019ve gone.'],
  },
  fair: {
    hello: ['Would you like to trade? If it\u2019s about even, I\u2019m happy.', 'I have cards that I don\u2019t play, and I expect you do too. Let\u2019s trade.', 'Have a look at my binder. I\u2019d like us both to go home pleased.'],
    again: ['Good to see you! Our last trade was a fair one. Shall we do another?', 'Hello again. There are other cards in my binder now.'],
    pitch: ['How about my {theirs} for your {yours}? I think that\u2019s about even.', 'I\u2019d give you {theirs} for {yours}. Does that seem fair?'],
    close: ['That\u2019s nearly even. A little more, and I\u2019ll agree.', 'So close! It only needs a small card more.'],
    short: ['I\u2019d lose by that one. Can you offer a bit more?', 'Hmm, no. That isn\u2019t even yet.'],
    far: ['Sorry, that\u2019s far too little for it.', 'I\u2019d like to, but that wouldn\u2019t be fair to me.'],
    add: ['With {card} on top it would be even.', 'If you add {card}, we have a deal.'],
    much: ['That\u2019s more than it\u2019s worth! Take {card} back, and I\u2019ll gladly agree.'],
    gone: ['I don\u2019t think we\u2019ll agree today. Let\u2019s try again tomorrow.', 'Let\u2019s leave it for today. Come back tomorrow, and we\u2019ll find something.'],
    deal: ['Deal! That was a fair trade.', 'Deal. I think we both did well there.'],
  },
  loose: {
    hello: ['Hello! I have far too many cards. Take what you like, and give me something for it.', 'Trade? Oh, yes please! I never look up what they\u2019re worth. It spoils the fun.', 'Look through it all, please! I only want cards that I can use.'],
    again: ['You\u2019re back! I love the cards you gave me. What shall we trade today?', 'My favorite person to trade with! Come and look, there are new ones.'],
    pitch: ['Ooh, would you take my {theirs} for your {yours}? Please say yes!', 'I\u2019d give you {theirs} for {yours}. Is that all right?'],
    close: ['Oh, just a tiny bit more, and it\u2019s yours!', 'Nearly! Have you got one more little card for me?'],
    short: ['Even I think that\u2019s a bit too little.', 'Hmm. My friends told me to say no to trades like that one.'],
    far: ['I give a lot away, but not that much!', 'For that? Oh dear, no. I\u2019d get into trouble at home.'],
    add: ['Could I have {card} as well? Then yes!', 'If {card} came with it, I\u2019d say yes at once.'],
    much: ['No, no, that\u2019s too much! Keep {card}. I\u2019m happy with the rest.'],
    gone: ['I think I\u2019ll put my binder away for today. Come back tomorrow!', 'My head is spinning. Let\u2019s trade tomorrow instead.'],
    deal: ['Deal! Oh, I love it. Thank you!', 'Yes! It\u2019s going right into my deck.'],
  },
}
/** Once they have traded for the day, or had enough of it, and the player looks in again. */
export const SHUT = 'That was our trading for today. Come back tomorrow, and there\u2019ll be other cards in my binder.'

export const filled = (line: string, by: Record<string, string>): string => line.replace(/\{(\w+)\}/g, (_, k: string) => by[k] ?? '')
