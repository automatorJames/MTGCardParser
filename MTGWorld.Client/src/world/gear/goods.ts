import ALL from '../../../../MTGWorld.Server/Gear/gear.json' with { type: 'json' }
import type { Player } from '../../cards/world.ts'

// The equipment there is, which the server has from the same file, and what it does, in words. What of it happens on the way about the world is
// systems/gear.ts; the rest is the server's (MTGWorld.Server/Gear).

export interface Ward { by: number; from: string[] }
/** What a piece of equipment does. Percentages are in hundredths. */
export interface Does {
  // In duels that begin as on the road do, and in dungeons.
  life?: number; deep?: number; foeLife?: number; card?: number; land?: number; play?: string[]; ward?: Ward; charm?: string; rule?: string
  rollYours?: number; rollTheirs?: number; keep?: number; payOff?: number; flask?: number; mend?: number
  // With coins, robbers and luck.
  coins?: number; bounty?: number; buy?: number; sell?: number; theft?: number; find?: number
  // On foot.
  speed?: number; road?: number; wade?: number; seen?: number; light?: number; chart?: number; calm?: number; stun?: number
}
export interface Goods { key: string; name: string; tier: number; price: number; says: string; does: Does; start?: number }

export const GEAR = ALL as unknown as readonly Goods[]
const byKey = new Map(GEAR.map(g => [g.key, g]))
export const gearOf = (key: string): Goods | undefined => byKey.get(key)
/** How much one can wear, and what the vendor gives for a piece. */
export const SLOTS = 2
export const fetches = (g: Goods): number => Math.floor(g.price / 2)
/** What the tiers are called. */
export const TIERS = ['', 'Common', 'Uncommon', 'Rare', 'Wonder'] as const

/** A piece the player has, as the server says: how they came by it, and in which slot they wear it. */
export interface OwnedGear { key: string; how: 'starter' | 'bought' | 'won' | 'found' | 'bounty'; from: string | null; at: string; slot: number | null }
export const ownedGear = (p: Player | null | undefined): OwnedGear[] => (p?.parts?.gear as { owned: OwnedGear[] } | undefined)?.owned ?? []
/** What is worn, by slot; null for an empty one. */
export function wornBy(p: Player | null | undefined): (string | null)[] {
  const slots: (string | null)[] = Array.from({ length: SLOTS }, () => null)
  for (const g of ownedGear(p)) if (g.slot !== null && g.slot < SLOTS) slots[g.slot] = g.key
  return slots
}

/** So much of one of these, all that is worn taken together. */
export const sumOf = (worn: readonly (string | null)[], of: keyof Does): number => worn.reduce((n, k) => { const v = k && byKey.get(k)?.does[of]; return n + (typeof v === 'number' ? v : 0) }, 0)

/** What a shop gives for a card worth so much to somebody who wears that, where it would have given so much: the server reckons the same (Gear.Sells). */
export const sells = (gives: number, worth: number, percent: number): number => (percent <= 0 || gives <= 0 ? gives : Math.max(gives, Math.min(Math.floor((gives * (100 + percent)) / 100), Math.floor((worth * 65) / 100))))

const many = (n: number, one: string, more = `${one}s`) => (n === 1 ? `1 ${one}` : `${n} ${more}`), times = (n: number) => (n === 1 ? 'once' : n === 2 ? 'twice' : `${n} times`)
const an = (name: string) => `${/^[AEIOU]/.test(name) ? 'an' : 'a'} ${name}`
const either = (all: string[]) => (all.length < 2 ? all[0] : `${all.slice(0, -1).join(', ')} or ${all.at(-1)}`)
const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']
function wards({ by, from }: Ward): string {
  if (from[0] === 'Any') return `Everything that damages you deals ${by} less.`
  if (from[0] === 'Flying') return `Creatures with flying deal ${by} less damage to you.`
  if (from[0] === 'Artifact') return `Artifacts deal ${by} less damage to you.`
  return COLORS.includes(from[0]) ? `Anything ${either(from.map(c => c.toLowerCase()))} deals ${by} less damage to you.` : `${from.map(t => `${t}s`).join(', ').replace('Wolfs', 'Wolves').replace(/, ([^,]*)$/, ' and $1')} deal ${by} less damage to you.`
}
const RULES: Record<string, string> = {
  tower: 'At the start of each of your turns, gain 1 life for each card in your hand past four.', scry: 'At the start of each of your turns, look at the top card of your deck. You may put it on the bottom.',
  vigil: 'Your creatures don\u2019t tap when they attack.', chill: 'Creatures that attack you get -1/-0.', sprout: 'Whenever a land of yours comes into play, you gain 1 life.',
  sip: 'Whenever a creature of yours deals combat damage to your opponent, you gain 1 life.', clamp: 'Whenever a creature of yours dies, you may pay 2 mana to draw a card.',
  strike: 'Your creatures get +1/+1 while they attack.', smash: 'Your creatures get +1/+0 and trample while they attack.', alone: 'A creature of yours that attacks alone gets +1/+0.',
  tough: 'Your creatures get +0/+1.', attack: 'Your creatures get +1/+0 while they attack.',
}

/** What it does, a line to each thing. duel says whether that is of use in a duel, or else about the world. */
export function doing(d: Does): { text: string; duel: boolean }[] {
  const all: { text: string; duel: boolean }[] = [], duel = (text: string | false | 0 | undefined) => { if (text) all.push({ text, duel: true }) }, also = (text: string | false | 0 | undefined) => { if (text) all.push({ text, duel: false }) }
  duel(d.life && `You begin with ${d.life} more life, in dungeons too.`)
  duel(d.deep && `You enter dungeons with ${d.deep} more life.`)
  duel(d.foeLife && `Your opponents begin with ${d.foeLife} less life.`)
  duel(d.card && `You begin with ${many(d.card, 'more card')} in hand.`)
  duel(d.land && `You begin with ${many(d.land, 'more land')} in play.`)
  for (const p of d.play ?? []) duel(`You begin with ${an(p)} in play.`)
  duel(d.ward && wards(d.ward))
  duel(d.charm && `Whenever you cast a ${d.charm.toLowerCase()} spell, you gain 1 life.`)
  duel(d.rule && RULES[d.rule])
  duel(d.rollYours && `Before a duel, you can redraw your own ante ${times(d.rollYours)}.`)
  duel(d.rollTheirs && `Before a duel, you can redraw your opponent\u2019s ante ${times(d.rollTheirs)}.`)
  duel(d.keep && `When you lose a duel, there is a ${d.keep}% chance that you keep your ante.`)
  also(d.payOff && `It costs ${d.payOff}% less to walk away from a duel.`)
  also(d.flask && `In each dungeon, you can drink from it ${times(d.flask)} to get back 10 life.`)
  also(d.mend && `Each duel you win in a dungeon gives you back ${d.mend} life.`)
  also(d.coins && `Duels you win pay ${d.coins}% more coins.`)
  also(d.bounty && `Bounties pay ${d.bounty}% more coins.`)
  also(d.buy && `Cards in shops cost ${d.buy}% less.`)
  also(d.sell && `Shops give you ${d.sell}% more for your cards.`)
  also(d.theft && (d.theft >= 100 ? 'Robbers can\u2019t take anything from you.' : `${d.theft}% of robbers get nothing from you.`))
  also(d.find && `You are ${d.find}% more likely to find equipment.`)
  also(d.speed && `You travel ${d.speed}% faster.`)
  also(d.road && `You are ${d.road}% faster on roads.`)
  also(d.wade && 'Water doesn\u2019t slow you down.')
  also(d.seen && `Creatures notice you from ${d.seen}% less far away.`)
  also(d.light && `You see ${d.light}% further at night.`)
  also(d.chart && `You uncover the map from ${d.chart}% further away.`)
  also(d.calm && `After a duel, everybody leaves you alone for ${d.calm} seconds longer.`)
  also(d.stun && `Creatures you strike stay stunned ${d.stun}% longer.`)
  return all
}

/** How one came by it, in a few words. */
export function cameBy({ how, from }: OwnedGear): string {
  if (how === 'starter') return 'You have had it from the start.'
  if (how === 'bought') return 'You bought it from an outfitter.'
  if (how === 'found') return from ? `You found it in ${from}.` : 'You found it.'
  if (how === 'bounty') return from ? `You got it from ${from}, along with a bounty.` : 'You got it along with a bounty.'
  return from ? `You won it from ${from}.` : 'You won it.'
}
