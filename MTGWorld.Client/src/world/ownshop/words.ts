import { ROBBERS_CAST } from '../robbers/cast.ts'
import type { Caller, OwnNews } from './types.ts'

// What is said in and about the shop. Norbert minds it while the player is out. Norbert is a hat stand.

/** Those who come who aren't creatures, by their number. */
const PEOPLE = [
  'a baker, floury', 'a very small knight', 'somebody\u2019s aunt', 'a retired pirate', 'a man with a goose', 'two students sharing one coat', 'a judge, off duty', 'a beekeeper', 'a nervous wizard', 'the postman, on his round',
  'a woman who was only sheltering from the rain', 'a child with a jar of coins', 'an undertaker, whistling', 'a cartographer who was lost', 'a tuba player', 'a night watchman, asleep', 'a goatherd and one goat', 'a scholar of puddles', 'a chimney sweep', 'a duchess, incognito',
  'a farmer with opinions', 'a locksmith, just looking', 'a ghost, probably', 'a lady with eleven hats',
] as const
const pick = <T>(of: readonly T[], seed: number): T => of[seed % of.length]
export const whoCame = (x: { creature: string | null; seed: number }): string => (x.creature ? `${/^(the|[A-Z][a-z]+(,| of))/.test(x.creature) ? '' : /^[AEIOU]/.test(x.creature) ? 'an ' : 'a '}${x.creature}` : pick(PEOPLE, x.seed))
const cap = (s: string) => s[0].toUpperCase() + s.slice(1)
const coins = (n: number) => `${n.toLocaleString('en-US')} ${n === 1 ? 'coin' : 'coins'}`

/** Every kind of news, and a few ways to tell each: {who}, {card}, {coins}, {robber} and {n} are filled in. */
const NEWS: Record<string, readonly string[]> = {
  sold: [
    '{who} bought {card} for {coins}. Norbert drove a hard bargain, by saying nothing.', '{who} left {coins} in the box for {card}, and a biscuit.', '{who} took {card} for {coins}, counted it out twice, and thanked the hat stand.',
    '{who} paid {coins} for {card} and told Norbert the whole story of why. Norbert is a good listener.', '{card} went to {who} for {coins}. It has gone to a good home. It has gone to a home, at any rate.', '{who} bought {card} for {coins}, sniffed it, and nodded.',
    '{who} paid {coins} for {card}, all of it in very small change.', '{who} asked Norbert for a discount on {card}. Norbert did not blink. {coins}.',
  ],
  above: ['{who} paid {coins} for {card} without looking at the number. Norbert looked at it for them.', '{who} said {coins} for {card} was robbery, and then paid it, robbed.', '{who} had wanted {card} since childhood. {coins}. Childhood is expensive.'],
  rush: ['{who} queued since dawn for the new set, and had {card} for {coins}.', '{who} elbowed four people to get at {card}. {coins}, and an apology.', '{who} bought {card} for {coins}, still warm from the printer.'],
  poor: ['{who} fell in love with {card}, turned out both pockets, and left a button.', '{who} came to visit {card} again. One day, they said. One day.', '{who} offered Norbert a turnip for {card}. Norbert held firm.', '{who} asked whether {card} could be had by the week.', '{who} counted out what {card} costs, got as far as seven, and began again.'],
  dear: ['{who} looked at {card}, then at the price, then at the door.', '{who} read the price of {card} out loud, twice, slower the second time.', '{who} laughed at what you ask for {card}. Not a nice laugh.', '{who} would have had {card} for less. They told Norbert how much less. Norbert forgot.'],
  bare: ['{who} came in, admired the empty shelves, and left with a sense of space.', '{who} tried to buy Norbert.', '{who} found nothing to their taste, and stroked the wallpaper instead.', '{who} only came in to get warm. The till did not.'],
  fake: ['{who} held {card} up to the light. The light said no. They tore it in half, and told the street.', '{who} licked {card}. It came off on their tongue. So did your good name, a little.'],
  worn: ['{who} found the crease your label forgot, in {card}. They have told their friends. They have a lot of friends.', '{who} read \u201c{card}, as new\u201d, and laughed until they had to sit down.'],
  'back fake': ['{who} came back with a fake {card}, a cousin, and a loud voice. That was {coins}, with the fine.', '{who} had {card} looked at by somebody who knows. Now everybody knows. {coins}.'],
  'back worn': ['{who} came back with {card} and a magnifying glass. They have their {coins} again.', '{who} wants a word about {card}. The word was \u201ccrease\u201d. {coins} back.'],
  burgled: ['In the night {robber} got in by the window and out with {coins}. Norbert saw everything. Norbert says nothing.', 'The window is open, {coins} are gone, and there is a note: \u201cLovely shop. {robber}.\u201d'],
  'burgled card': ['In the night {robber} made off with {card}. Try the pawnbrokers. Try to look surprised.', '{robber} broke in and took {card}, and straightened the others. It may turn up at a pawnbroker\u2019s.'],
  'foiled lock': ['{robber} spent half the night on your new lock, and left it a compliment.', 'There are eleven bent hairpins under the window. The lock is very pleased with itself. {robber} is not.'],
  'foiled dog': ['{robber} got as far as the sill. The dog has half a trouser leg, and will not discuss it.', 'The dog barked once, at {robber}, at the right moment. It has had a sausage.'],
  'foiled dragon': ['{robber} came in by the window, saw the dragon, and went out by the wall.', 'The dragon yawned in its sleep. {robber} left without their shoes, which are now yours.', '{robber} tiptoed past the dragon as far as the first toe.'],
  others: ['And {n} more came and went. Norbert remembers every one of them, and will not say.', '{n} others looked in. Norbert has the names, somewhere in the hats.'],
}
const robber = (key: string | null) => ROBBERS_CAST.find(r => r.key === key)?.name ?? 'somebody'
/** way is which of the ways to tell it, if not the one it comes to by itself. */
export function newsLine(n: OwnNews, way = n.seed): string {
  const line = pick(NEWS[n.kind] ?? NEWS.bare, way)
  // Somebody told of with a comma ("a baker, floury") needs another before the sentence goes on.
  const who = whoCame(n)
  const said = line.replace(/\{who\}(?= \w)/g, who.includes(',') ? `${who},` : who).replaceAll('{who}', who).replaceAll('{card}', n.card ?? 'something').replaceAll('{coins}', coins(n.coins)).replaceAll('{robber}', robber(n.with)).replaceAll('{n}', String(n.count))
  // Every sentence of it begins with a capital, whoever it begins with.
  return cap(said.replace(/([.!?] )([a-z])/g, (_, a, b) => a + b.toUpperCase())) + (n.kind === 'others' && n.coins ? ` Between them they left ${coins(n.coins)}.` : '')
}
/** All of it, no two told in the same way while there is another. */
export function newsLines(news: readonly OwnNews[]): string[] {
  const used = new Map<string, Set<number>>()
  return news.map(n => {
    const ways = (NEWS[n.kind] ?? NEWS.bare).length, had = used.get(n.kind) ?? new Set<number>()
    if (had.size === ways) had.clear()
    let way = n.seed % ways
    while (had.has(way)) way = (way + 1) % ways
    used.set(n.kind, had.add(way))
    return newsLine(n, way)
  })
}
/** What is worth telling: of those who bought nothing, each way there is to tell it once, and the rest are only counted. */
export function worthTelling(news: readonly OwnNews[]): OwnNews[] {
  const told = new Map<string, number>(), left: OwnNews[] = []
  const kept = news.filter(n => {
    if (n.kind === 'others') { left.push(n); return false }
    if (n.kind !== 'poor' && n.kind !== 'dear' && n.kind !== 'bare') return true
    const times = told.get(n.kind) ?? 0
    told.set(n.kind, times + 1)
    if (times < NEWS[n.kind].length) return true
    left.push(n)
    return false
  })
  if (!left.length) return kept
  const more: OwnNews = { kind: 'others', seed: left[0].seed, creature: null, card: null, with: null, count: 0, coins: 0 }
  for (const n of left) { more.count += n.count; if (n.kind === 'others') more.coins += n.coins }
  return [...kept, more]
}
export const newsTone = (kind: string): 'good' | 'bad' | 'plain' => (['sold', 'above', 'rush'].includes(kind) || kind.startsWith('foiled') ? 'good' : /fake|worn|burgled/.test(kind) ? 'bad' : 'plain')

/** What a customer says as they come up, by what they are after. */
const HELLO = {
  buy: ['This one. {card}. I\u2019d give you {theirs} for it.', 'I\u2019ve been looking at {card} for an hour. {theirs}?', '{card}! My mother had one. {theirs}, and don\u2019t tell her.', '{theirs} for {card}. It\u2019s what I\u2019ve got in this hand.'],
  keen: ['Oh! Oh, it\u2019s {card}. Be calm. {theirs}. I\u2019m calm.', '{card}, here, in this town! {theirs}, before anybody sees it?'],
  full: ['{card}, please. {theirs}, as it says. I\u2019m not one to argue.', 'I\u2019ll have {card}. {theirs}. There. Easy.'],
  sell: ['Do you buy? {card}. I\u2019d want {theirs}. It\u2019s been in a drawer.', 'I found {card} in a coat. Not my coat. {theirs}?', '{card}, {theirs}. I need the money for a boat. A small one.'],
  talk: [
    'I\u2019m only looking. With my hands behind my back. See?', 'Is the hat stand for sale?', 'Nice shop. It wants a cat. Everything wants a cat.', 'Do you do weddings?', 'I had a shop once. It\u2019s a pond now.', 'Which one is the strongest card? No, don\u2019t tell me. Which?',
    'I\u2019ll be back with my wife. She\u2019s the one with taste.', 'It smells of cards in here. Good.', 'You\u2019ve spelled \u201cshop\u201d right. The last one hadn\u2019t.', 'Could I use your window? To look out of?', 'I\u2019ve come about the noise. There isn\u2019t any. I\u2019d like some.', 'Do you take turnips?',
  ],
}
export function greeting(c: Caller): string {
  const kind = c.wants === 'buy' ? (c.theirs >= c.yours ? 'full' : c.taste ? 'keen' : 'buy') : c.wants
  return pick(HELLO[kind], c.seed).replace('{card}', c.name ?? 'this').replace('{theirs}', String(c.theirs))
}
/** And what they answer, by how it went (Custom.Haggle). */
const ANSWERS: Record<string, readonly string[]> = {
  deal: ['Done! Pleasure doing business.', 'Shake on it. Mind the claw. I haven\u2019t got a claw. Just mind.', 'You\u2019re a gentle soul. Done.'],
  half: ['Halfway. All right. That\u2019s what halves are for.', 'In the middle, then, like civilized people.', 'Hm. Hm! Yes.'],
  yielded: ['Fine. FINE. You\u2019ve a face like a wall.', 'All right, all right. What\u2019s money for.', 'You drive a hard bargain. I drive a soft one, it seems.'],
  pack: ['A whole pack? On top? Done, before you wake up.', 'Ooh, a crinkly one. Sold.'],
  closer: ['Not that much. But I can come up to {theirs}.', '{theirs}. I can feel my wallet crying.'],
  more: ['{theirs}, then. I\u2019m stretching.', 'You\u2019re not even blinking. {theirs}?', '{theirs}, and I walk home.'],
  last: ['{theirs}. That\u2019s my last word, and I\u2019m running out of others.', '{theirs}. Once more and I go and look at hats.'],
  left: ['Well! I shall take my coins somewhere they\u2019re wanted.', 'No? Then no. Good day to the hat stand.', 'I\u2019ve had warmer welcomes from a well.'],
  gone: ['Another time, then.', 'Right you are. Lovely shop.', 'I\u2019ll tell people about you. Nice things.'],
  fake: ['Hold on. HOLD on. That\u2019s painted. I\u2019m telling everybody.'], worn: ['As new, is it? And what\u2019s this, a dimple? I\u2019ll tell my friends.'],
}
/** Someone who sells goes down where someone who buys goes up. */
const SELLS: Record<string, readonly string[]> = { closer: ['That little? {theirs}, and I\u2019m crying.'], more: ['{theirs}, then. It\u2019s robbery. Mine.', 'I could let it go at {theirs}.'], last: ['{theirs}. Under that, it goes back in the coat.'] }
export const answerTo = (said: string, seed: number, theirs?: number, sells = false): string => pick((sells && SELLS[said]) || ANSWERS[said] || ANSWERS.gone, seed).replace('{theirs}', String(theirs ?? ''))

/** Why a card goes for more or less in this town than elsewhere (Market.Lean). */
export const LEANS = {
  plenty: 'There\u2019s plenty of it in these parts.', scarce: 'Hard to come by around here.', sought: 'The town is mad about that set.', stale: 'Nobody here can look at that set anymore.', season: 'It\u2019s the season for it.',
} as const

/** What people say of the place, by its standing from 0 to 100. */
export const standingWord = (n: number): string => (n < 12 ? 'People cross the street' : n < 30 ? 'Spoken of, in whispers' : n < 45 ? 'Count your change there' : n < 60 ? 'A shop' : n < 75 ? 'A nice little shop' : n < 90 ? 'Straight as a ruler' : 'You could buy blindfolded there')
export const GUARDS = {
  lock: { name: 'A proper lock', about: 'For the window that doesn\u2019t quite shut. It stops one burglar in two.' },
  dog: { name: 'A dog', about: 'She sleeps with one ear open. The other one is for show. Few get past her.' },
  dragon: { name: 'A sleeping dragon', about: 'Nobody has ever burgled a shop with a dragon in it. Nobody has ever said they did, at least.' },
} as const
/** Names for whoever can't think of one. */
export const SHOP_NAMES = ['The Bent Corner', 'Norbert & Friend', 'The Second Mulligan', 'Mint Condition', 'The Spare Land', 'Sleeves & Sundries', 'The Last Wildcard', 'Tap & Go', 'The Honest Fold', 'Draw Seven'] as const
