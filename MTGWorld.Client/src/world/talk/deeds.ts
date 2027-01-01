import type { News } from '../mulligan/edition.ts'
import { ROBBERS_CAST } from '../robbers/cast.ts'

// What the player has done, as far as people hear of it.

export type DeedKind = 'won' | 'lost' | 'guardian' | 'lodger' | 'set' | 'dungeon' | 'castle' | 'saved' | 'failed' | 'courier' | 'robber' | 'robbed' | 'carried' | 'fell' | 'sneezed' | 'sung' | 'found' | 'draftWon' | 'draftLost' | 'cupWon' | 'cupLost' | 'sold' | 'bought' | 'bounty'

export interface Deed {
  id: string
  kind: DeedKind
  /** The day it was done, or null if that isn't known, as with what the server tells of an earlier sitting. */
  day: number | null
  /** What goes into the blanks of the lines about it (lines.ts). */
  b: Record<string, string | number>
  /** The town it has to do with, if any. */
  town?: number
  /** Who has told it, in the order of the towns it has come to: it grows as it goes. */
  tellers?: { town: number; soul: string }[]
}

/** Of the creatures that go about, those whose card is a name. */
const NAMED = new Set(['Ali from Cairo', 'Uncle Istvan', 'Nicol Bolas', 'Dakkon Blackblade', 'Jedit Ojanen', 'Sol\'kanar the Swamp King', 'Baron Sengir', 'Autumn Willow', 'Phelddagrif', 'Teferi\'s Imp', 'Gallowbraid', 'Maraxus of Keld', 'Crovax the Cursed', 'Volrath the Fallen', 'Tsabo Tavoc', 'Draco', 'Lieutenant Kirtar', 'Balthor the Defiled', 'Wonder', 'Anger', 'Genesis', 'Visara the Dreadful', 'Phage the Untouchable', 'Bladewing the Risen', 'Glissa Sunseeker', 'Memnarch', 'Raksha Golden Cub', 'Meloku the Clouded Mirror', 'Heartless Hidetsugu', 'Iwamori of the Open Fist', 'Borborygmos', 'Rakdos the Defiler', 'Grand Arbiter Augustin IV', 'Isperia the Inscrutable', 'Arcum Dagsson', 'Norin the Wary', 'Mangara of Corondor', 'Mirri the Cursed', 'Ashling the Pilgrim', 'Vendilion Clique', 'Maralen of the Mornsong', 'Reaper King', 'Mayael the Anima', 'Progenitus', 'Malfegor', 'Thraximundar', 'Urabrask the Hidden', 'Geist of Saint Traft', 'Olivia Voldaren', 'Griselbrand', 'Prime Speaker Zegana', 'Zurgo Helmsmasher', 'Dragonlord Ojutai', 'Dragonlord Atarka', 'Dragonlord Silumgar', 'The Gitrog Monster', 'Hazoret the Fervent', 'The Scarab God', 'The Locust God', 'The Scorpion God', 'Captain Lannery Storm', 'Lyra Dawnbringer', 'God-Eternal Oketra', 'God-Eternal Kefnet', 'God-Eternal Bontu', 'Questing Beast', 'Lurrus of the Dream-Den', 'Galazeth Prismari', 'Tiamat', 'Drizzt Do\'Urden', 'The Tarrasque', 'Bruenor Battlehammer', 'Old Stickfingers', 'Satoru Umezawa', 'Kodama of the West Tree', 'Thalia and The Gitrog Monster', 'Zimone and Dina', 'Ghalta and Mavren', 'The Goose Mother', 'Agatha of the Vile Cauldron', 'The Mycotyrant', 'Amalia Benavides Aguirre', 'The Wandering Rescuer', 'The Speed Demon', 'Liliana the Faultless', 'Gideon the Oathless'])
/** Some cards are of many, but it is one of them that goes about. */
const ONE = { Lions: 'Lion', Bears: 'Bear', Elves: 'Elf', Bees: 'Bee', Mammoths: 'Mammoth', Beebles: 'Beeble', Nomads: 'Nomad' } as const
export const oneOf = (name: string): string => name.replace(/\b(Savannah |Grizzly |Llanowar |Killer |Woolly |Bouncing |)(Lions|Bears|Elves|Bees|Mammoths|Beebles|Nomads)\b/, (all, of: string, many: keyof typeof ONE) => (of || / of | en-/.test(name) ? of + ONE[many] : all))
/** A creature as one speaks of it in the middle of a sentence: "the Craw Wurm", and Akroma, Angel of Wrath simply "Akroma". */
export const theFoe = (called: string): string => { const name = oneOf(called), [first, more] = name.split(', '); return more || NAMED.has(name) || name.startsWith('Captain ') ? first : /^the /i.test(name) ? name.replace(/^The /, 'the ') : `the ${name}` }
export const aFoe = (called: string): string => { const name = oneOf(called), the = theFoe(name); return the.startsWith('the ') ? `${/^[AEIOU]/.test(name) ? 'an' : 'a'} ${name}` : the }

const text = (x: unknown): string | undefined => (typeof x === 'string' && x ? x : undefined)
const number = (x: unknown): number => (typeof x === 'number' ? x : 0)

/** What the server's news comes to that people would speak of. where is what a place is called, and townOf whose shop it was. The world sees most else for itself. */
export function deedsOf(news: readonly News[], day: number | null, where: (place: string) => string | null, townOf: (id: number) => { id: number; name: string } | null): Deed[] {
  return news.flatMap((n): Deed[] => {
    const d = n.detail ?? {}, id = `${n.kind}/${n.at}`, card = n.card ?? undefined, of = (kind: DeedKind, b: Record<string, string | number | undefined>, town?: number): Deed[] =>
      [{ id, kind, day, b: Object.fromEntries(Object.entries(b).filter(([, v]) => v !== undefined && v !== '')) as Deed['b'], ...(town !== undefined && { town }) }]
    if (n.kind === 'duel' && typeof d.won === 'boolean') {
      const foe = text(d.foe) ?? n.subject
      return /^guardian\//.test(text(d.place) ?? '') ? [] : of(d.won ? 'won' : 'lost', { foe: theFoe(foe), card })
    }
    if (n.kind === 'found' && card) { const place = text(d.place) && where(d.place as string); return place ? of('found', { card, place }) : [] }
    if (n.kind === 'cup') { const town = townOf(number(d.town)); return of(d.place === 1 ? 'cupWon' : 'cupLost', { deck: text(d.deck), town: town?.name }, town?.id) }
    if (n.kind === 'draft') { const town = townOf(number(d.town)); return of(number(d.won) > 0 && !number(d.lost) ? 'draftWon' : 'draftLost', { set: n.set ?? undefined, town: town?.name }, town?.id) }
    if ((n.kind === 'sold' || n.kind === 'bought') && card) { const town = townOf(number(d.shop)), coins = number(d.coins); return town && coins >= (n.kind === 'sold' ? 40 : 60) ? of(n.kind, { card, n: coins, town: town.name }, town.id) : [] }
    if (n.kind === 'bounty') { const name = text(d.name), town = text(d.townName); return name && town ? of('bounty', { bounty: name.replace(/[“”]/g, '’'), town }) : [] }
    if (n.kind === 'robbed') { const robber = ROBBERS_CAST.find(r => r.key === d.robber)?.name; return robber ? of('robbed', { robber }) : [] }
    if (n.kind === 'release' && n.set) return of('set', { set: n.set })
    return []
  })
}
