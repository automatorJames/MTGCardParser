// What a keeper has to say of prices: why a thing is dear here or cheap, what they are missing, and what they have heard.
// It is told, and never in a table; on the price itself is only a small arrow.

/** As the server gives them (MTGWorld.Server/Shops/Stores.Trade.cs). */
export interface Sign { way: 1 | -1; why: 'plenty' | 'scarce' | 'sought' | 'stale' | 'season' | 'house' | 'taste' | 'ours' }
export interface Talk { season: number; sought: string | null; stale: string | null; rumor: { town: number; name: string } | null; /** What the player wishes for, if a town nearby has it. */ wish?: { town: number; name: string } | null }
export interface Missing { name: string; pays: number; copy: number | null }

/** The year has four parts, each with its fashion. */
export const SEASONS = [
  { name: 'the thaw', wants: 'creatures' }, { name: 'high summer', wants: 'instants and sorceries' }, { name: 'the harvest', wants: 'artifacts' }, { name: 'the long nights', wants: 'enchantments' },
]
const SEASON = [
  'It\u2019s the thaw. Everything\u2019s waking up, and everybody wants creatures. You\u2019ll get more for one now, and pay more.',
  'High summer. Everyone plays fast in the heat. Instants and sorceries fetch more now, and cost more.',
  'It\u2019s harvest time. Everybody wants tools, so artifacts fetch more just now, and cost more too.',
  'These are the long nights. People stay in, and they buy enchantments. Those fetch more now, and cost more.',
]

/** What there is too much of about here, by the land. */
const PLENTY: Record<number, string> = {
  0: 'White cards? Every second household has a drawer of them, neatly folded. They go for less here.', 1: 'Blue washes in with every tide. If you want blue, buy it here. If you have blue, sell it elsewhere.',
  2: 'Black cards are cheap here. There are so many about. You\u2019d get more for yours in another land.', 3: 'Red cards? We\u2019ve got heaps of them! They\u2019re cheap here! Sell yours somewhere else!',
  4: 'Green cards grow on trees here, dear, so they\u2019re cheap. Swap yours in some other land.', 8: 'We dig artifacts out of the ground here, so they\u2019re cheap. They fetch more in other lands.',
}
const TASTE: Record<number, string> = {
  0: 'The hall is always in want of {taste}. I\u2019ll go above the usual for those.', 1: 'My weakness is {taste}. Bring me those, and I\u2019ll forget to haggle.', 2: 'Between ourselves, I pay well for {taste}. Don\u2019t ask who for.',
  3: '{taste}! I pay GOOD money for {taste}!', 4: 'Lay {taste} on the scales, and they\u2019ll weigh a little more than they should. I\u2019ve a soft thumb.', 8: 'PREFERENCE STORED: {taste}. PREMIUM APPLIES.',
}
const MISSING: Record<number, string> = {
  0: 'There is a gap in the third row where {card} should be. I look at it every morning. {pays} coins, to whoever fills it.', 1: '{card}. I\u2019ve been fishing for one all week. I\u2019d give {pays} for it, wet or dry.',
  2: 'If a {card} should happen to fall into your pocket, I\u2019d happen to have {pays} coins.', 3: 'You seen a {card}? I NEED a {card}! {pays} coins! Don\u2019t tell my sister!',
  4: 'I\u2019ve been looking everywhere for a {card}. I\u2019ve saved up {pays} coins for whoever brings me one.', 8: 'ERROR: SLOT D4 IS EMPTY. INSERT {card}. REWARD: {pays}.',
}
const HAVE: Record<number, string> = {
  0: 'Is that\u2026 don\u2019t move. Is that {card} you have there? {pays} coins, and I\u2019ll ring the bell.', 1: 'Is that {card} you have there? I\u2019ve been after one! {pays} coins for it, and careful over the gap!',
  2: 'I see that you have {card}. I\u2019ve been after one. {pays} coins for it, and we never spoke.', 3: 'THAT! THAT\u2019S IT! {card}! {pays}! NOW!',
  4: 'Oh, you\u2019ve found one. {card}, look at it. {pays} coins. They\u2019re a bit mossy.', 8: '{card} DETECTED ON YOUR PERSON. PLEASE. {pays} COINS. I SAID PLEASE.',
}
const THANKS: Record<number, string> = {
  0: 'Thank you! My row is complete. For you I might even sell the card in the glass cabinet. Ask me.', 1: 'Oh, thank you! That\u2019s the last one I needed. Ask me about the card in the glass cabinet. I might sell it to you now.',
  2: 'You\u2019ve made me very happy. The card in the glass cabinet, by the way: ask me again. I might sell it to you.', 3: 'YES! That\u2019s the one! You\u2019re family now! Want the card in the glass cabinet? Now we can TALK!',
  4: 'There. That was the only one I still wanted. Ask me about the card in the glass cabinet. I might part with it now.', 8: 'ROW COMPLETE. HAPPINESS: 100%. CABINET LOCK: RECONSIDERING.',
}
const SOUGHT = ['Ever since the poster went up, it\u2019s been {set}, {set}, {set}. I\u2019d pay more for it, and charge it, too.', 'People here are mad about {set} just now. Those cards cost more, and I pay more for them.', 'Anything from {set} goes the day it comes in. I\u2019ve stopped putting it in the window.']
const STALE = ['Nobody here wants {set} anymore. So it\u2019s cheap just now, if you do.', '{set}? We have a whole crate of it left. It\u2019s cheap just now.']
const RUMOR = ['I hear that they\u2019re crying out for {card} over in {town}.', 'A peddler came by from {town}. The shopkeeper there will pay very well for {card}.', 'If you have {card}, take it to the shop at {town}. They want one badly there.']
const WISH = ['You\u2019re the one who wishes for {card}? The crier won\u2019t stop. There\u2019s one in the case at {town}, I hear.', 'You\u2019ve got the look of somebody who wants {card}. {town} has one. I\u2019d hurry, but then I always would.']
const HERE = 'See that {card}? They\u2019d pay well for it in {town}. I only sell things. I don\u2019t carry them.'

/** Of a card in the case, and of one of the player's own. */
const WARE: Record<string, string[]> = {
  'plenty-1': ['We have plenty of those around here. That\u2019s why it\u2019s cheap.', 'That color is common in this land, so it doesn\u2019t cost much.'], scarce1: ['That came from another land. That\u2019s why it costs more here.', 'You don\u2019t see many of those here, so it costs a bit more.'],
  sought1: ['Everybody wants that set just now. That\u2019s why it\u2019s dear.'], 'stale-1': ['Nobody\u2019s asked for that set in a week. Take it off my hands.'],
  season1: ['Everybody wants that kind of card at this time of year. It\u2019ll be cheaper next season.'], 'house-1': ['I don\u2019t ask as much as other shops do. I like the company.', 'Cheap? I\u2019d call it friendly.'], house1: ['It\u2019s dearer here than elsewhere, I know. There\u2019s no other shop for miles.', 'I have to ask a little more than others. The rent here is dreadful.'],
}
const COPY: Record<string, string[]> = {
  'plenty-1': ['I\u2019ll take it, but I\u2019ve a barrel of those. You\u2019d get more for it somewhere else.', 'Oh, another one. Lovely. Put it with the others.'], scarce1: ['Now that we don\u2019t see here. I can stretch a little.', 'All that way, and in your pocket? I\u2019ll give you a bit extra.'],
  sought1: ['Oh, that set! Everybody wants it here. I can pay you more for it.'], 'stale-1': ['That set\u2019s gone quiet here. I can\u2019t give you what it\u2019s worth.'], season1: ['Just the time of year for it. You\u2019ll do well with that.'],
  taste1: ['Oh, that\u2019s just the kind of card I want! I\u2019ll pay you extra for it.', 'Somebody told you what I like! I\u2019ll pay you extra for that one.'], 'ours-1': ['I know that one. I sold it to you. You can have your money back, or a bit less of it.', 'That\u2019s a card I sold you. I\u2019ll take it back, but for a bit less than you paid.'],
}

/** The machines don't know how to talk quietly. */
const inVoice = (land: number, s: string) => (land === 8 ? s.toUpperCase() : s)
const fill = (s: string, of: Record<string, string | number>) => s.replace(/(?:\b(a ))?\{(\w+)\}/gi, (_, a: string | undefined, k: string) => { const w = String(of[k] ?? ''); return (a ? (/^[aeiou]/i.test(w) ? a.trim() + 'n ' : a) : '') + w }).replace(/^\p{Ll}/u, c => c.toUpperCase())
const pick = (of: string[], n: number) => of[Math.abs(n) % of.length]

export const missingWords = (land: number, m: Missing): string => fill((m.copy ? HAVE : MISSING)[land], { card: inVoice(land, m.name), pays: m.pays })
export const thanksWords = (land: number): string => THANKS[land]
export const signWords = (land: number, s: Sign, whose: 'ware' | 'copy', n: number): string => inVoice(land, pick((whose === 'ware' ? WARE : COPY)[`${s.why}${s.way}`] ?? [''], n))

/** In a word or two, for the arrow on a price. */
export function signTitle(s: Sign, whose: 'ware' | 'copy'): string {
  const why = { plenty: 'there are plenty here', scarce: 'they are rare here', sought: 'the set is the talk of the town', stale: 'they are tired of the set here', season: 'they are in season', house: 'that is how it is in this shop', taste: 'the keeper is after those', ours: 'it came from this shop' }[s.why]
  return `${whose === 'ware' ? (s.way > 0 ? 'Dearer' : 'Cheaper') : s.way > 0 ? 'Brings more' : 'Brings less'} than elsewhere: ${why}`
}

/** All there is to hear from a keeper who is asked what sells, the best first. n turns the ones there are several of. */
export function news(land: number, o: { taste: string; talk: Talk; missing: Missing | null; towns: { id: number; name: string }[]; shelf: string[]; n: number }): string[] {
  const { talk, missing, n } = o, r = talk.rumor, town = r && o.towns.find(t => t.id === r.town), say = (s: string, of: Record<string, string | number> = {}) => fill(inVoice(land, s).replace(/\{\w+\}/g, x => x.toLowerCase()), land === 8 ? Object.fromEntries(Object.entries(of).map(([k, v]) => [k, String(v).toUpperCase()])) : of)
  const wish = talk.wish, there = wish && o.towns.find(t => t.id === wish.town)
  return [
    ...(wish && there ? [say(pick(WISH, n), { card: wish.name, town: there.name })] : []),
    ...(missing ? [missingWords(land, missing)] : []),
    say(TASTE[land], { taste: o.taste }),
    ...(r && town ? [say(o.shelf.includes(r.name) ? HERE : pick(RUMOR, n + r.town), { card: r.name, town: town.name })] : []),
    ...(talk.sought ? [say(pick(SOUGHT, n), { set: talk.sought })] : []),
    say(PLENTY[land]),
    ...(talk.stale ? [say(pick(STALE, n), { set: talk.stale })] : []),
    say(SEASON[talk.season]),
  ]
}

/** What is said at the glass cabinet: while it isn't for sale, once it is, as it is bought, and when the cushion is empty. */
export const CABINET = {
  not: ['It\u2019s not for sale. Don\u2019t ask.', 'No. That one\u2019s my own. I only like people to look at it.', 'I don\u2019t sell that to strangers. Bring me a card I\u2019m missing, or help the town out, and then ask me again.'],
  sale: ['For you? \u2026All right. I\u2019ve had it since I opened this shop. But I\u2019ll sell it to you.', 'I always said I\u2019d never sell it. For you I will.', 'You\u2019ve been good to this place. It\u2019s for sale. There, I\u2019ve said it. It\u2019s dear, mind.'],
  sold: ['Go on, take it before I cry on it. It\u2019s mint. It has to stay mint.', 'It\u2019ll be so quiet in there.'],
  gone: ['The card that lay here has been sold. The cushion still has a dent in it.', '\u201cSOLD,\u201d says a small card. Under it, smaller: \u201cto someone nice.\u201d', 'I\u2019ll put another special card in here. Give me a few days.'],
}
