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
  'High summer. Tempers are short, and so are the games. They\u2019re all after instants and sorceries.',
  'It\u2019s harvest time. They want tools, and engines, and anything that lifts. Artifacts, in short.',
  'These are the long nights. People stay in and hang things on the walls. Enchantments, mostly.',
]

/** What there is too much of about here, by the land. */
const PLENTY: Record<number, string> = {
  0: 'White cards? Every second household has a drawer of them, neatly folded. They go for less here.', 1: 'Blue washes in with every tide. If you want blue, buy it here. If you have blue, sell it elsewhere.',
  2: 'Black\u2019s cheap here. People leave it to us. They leave us everything, in the end.', 3: 'Red? We sweep it off the step! Cheap! Take two!',
  4: 'Green grows on trees, here. You\u2019d do better with it by the sea, or among the dead.', 8: 'Machines come out of the ground here, love. Artifacts are cheap. Everything else is what it is.',
}
const TASTE: Record<number, string> = {
  0: 'The hall is always in want of {taste}. I\u2019ll go above the usual for those.', 1: 'My weakness is {taste}. Bring me those, and I\u2019ll forget to haggle.', 2: 'Between ourselves, I pay well for {taste}. Don\u2019t ask who for.',
  3: '{taste}! I pay GOOD money for {taste}!', 4: 'Lay {taste} on the scales, and they\u2019ll weigh a little more than they should. I\u2019ve a soft thumb.', 8: 'PREFERENCE STORED: {taste}. PREMIUM APPLIES.',
}
const MISSING: Record<number, string> = {
  0: 'There is a gap in the third row where {card} should be. I look at it every morning. {pays} coins, to whoever fills it.', 1: '{card}. I\u2019ve been fishing for one all week. I\u2019d give {pays} for it, wet or dry.',
  2: 'If a {card} should happen to fall into your pocket, I\u2019d happen to have {pays} coins.', 3: 'You seen a {card}? I NEED a {card}! {pays} coins! Don\u2019t tell my sister!',
  4: 'I can\u2019t find a {card} up any tree. I\u2019ve {pays} coins under the moss, for emergencies, and this is one.', 8: 'ERROR: SLOT D4 IS EMPTY. INSERT {card}. REWARD: {pays}.',
}
const HAVE: Record<number, string> = {
  0: 'Is that\u2026 don\u2019t move. Is that {card} you have there? {pays} coins, and I\u2019ll ring the bell.', 1: 'There\u2019s something in your net. That\u2019s my {card}! {pays} coins, and careful over the gap!',
  2: 'I couldn\u2019t help seeing your {card}. I never can. {pays}, and we never spoke.', 3: 'THAT! THAT\u2019S IT! {card}! {pays}! NOW!',
  4: 'Oh, you\u2019ve found one. {card}, look at it. {pays} coins. They\u2019re a bit mossy.', 8: '{card} DETECTED ON YOUR PERSON. PLEASE. {pays} COINS. I SAID PLEASE.',
}
const THANKS: Record<number, string> = {
  0: 'The row is full. I may sit down for a moment. If there is anything you\u2019ve had your eye on, even in the cabinet\u2026 ask.', 1: 'You wonderful creature. I\u2019d have given you the fish. Ask me about the cabinet one day. I might say yes.',
  2: 'You\u2019ve made an old sinner very happy. The cabinet, by the way, has a key. I might remember where.', 3: 'YES! You\u2019re family now! You want what\u2019s in the cabinet? We can TALK about the cabinet!',
  4: 'There. It was all I wanted. Well, that and quiet. You may look at what\u2019s in the cabinet. You may even ask.', 8: 'ROW COMPLETE. HAPPINESS: 100%. CABINET LOCK: RECONSIDERING.',
}
const SOUGHT = ['Ever since the poster went up, it\u2019s been {set}, {set}, {set}. I\u2019d pay more for it, and charge it, too.', 'They\u2019re mad about {set} here. Last week it was yo-yos.', 'Anything from {set} goes the day it comes in. I\u2019ve stopped putting it in the window.']
const STALE = ['Nobody here can look at {set} anymore. If you can, it\u2019s cheap.', '{set}? We had a whole crate. We still have a whole crate.']
const RUMOR = ['I hear that they\u2019re crying out for {card} over in {town}.', 'A peddler came by from {town}. The keeper there would give an arm for {card}. Nobody said whose arm.', 'If you\u2019re going by {town}, and you happen to have {card}: go in.']
const WISH = ['You\u2019re the one who wishes for {card}? The crier won\u2019t stop. There\u2019s one in the case at {town}, I hear.', 'You\u2019ve got the look of somebody who wants {card}. {town} has one. I\u2019d hurry, but then I always would.']
const HERE = 'See that {card}? They\u2019d pay well for it in {town}. I only sell things. I don\u2019t carry them.'

/** Of a card in the case, and of one of the player's own. */
const WARE: Record<string, string[]> = {
  'plenty-1': ['We have more of those than chairs. That\u2019s why it\u2019s cheap.', 'Local. No journey, no markup.'], scarce1: ['That came a long way. You\u2019re paying for its boots.', 'You don\u2019t see those here. You do now, but it\u2019ll cost you.'],
  sought1: ['Everybody wants that set just now. I blame the posters.'], 'stale-1': ['Nobody\u2019s asked for that set in a week. Take it off my hands.'],
  season1: ['They\u2019re in season. Come back when they aren\u2019t.'], 'house-1': ['I don\u2019t ask as much as some. I like the company.', 'Cheap? I\u2019d call it friendly.'], house1: ['I\u2019ve the only case for a mile, dear. The case costs, too.', 'It\u2019s the rent. Look at the ceiling. Somebody\u2019s paying for that ceiling.'],
}
const COPY: Record<string, string[]> = {
  'plenty-1': ['I\u2019ll take it, but I\u2019ve a barrel of those. You\u2019d get more for it somewhere else.', 'Oh, another one. Lovely. Put it with the others.'], scarce1: ['Now that we don\u2019t see here. I can stretch a little.', 'All that way, and in your pocket? I\u2019ll give you a bit extra.'],
  sought1: ['That set! They\u2019ll have it out of my hands before it\u2019s dry.'], 'stale-1': ['That set\u2019s gone quiet here. I can\u2019t give you what it\u2019s worth.'], season1: ['Just the time of year for it. You\u2019ll do well with that.'],
  taste1: ['Oh. Oh, now you\u2019re talking.', 'You\u2019ve been asking around about me.'], 'ours-1': ['I know that one. I sold it to you. You can have your money back, or a bit less of it.', 'That\u2019s one of mine. Did you two not get on?'],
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
  not: ['It\u2019s not for sale. Don\u2019t ask.', 'You ask. It\u2019s not for sale.', 'I don\u2019t sell that to strangers. Bring me something I\u2019m missing, or do something for the town, and we\u2019ll see how strange you are.'],
  sale: ['For you? \u2026All right. I\u2019ve had it since I opened. I\u2019ll say the price once, and then I\u2019ll look out of the window.', 'I said I\u2019d never sell it. I\u2019ve said a lot of things.', 'You\u2019ve been good to this place. It\u2019s for sale. There, I\u2019ve said it. It\u2019s dear, mind.'],
  sold: ['Go on, take it before I cry on it. It\u2019s mint. It has to stay mint.', 'It\u2019ll be so quiet in there.'],
  gone: ['The cushion still has the dent in it.', '\u201cSOLD,\u201d says a small card. Under it, smaller: \u201cto someone nice.\u201d', 'I\u2019ll find another. Give me a few days. You don\u2019t get over these things at once.'],
}
