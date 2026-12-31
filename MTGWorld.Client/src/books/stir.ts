import type { Goal } from '../ui/guardian/cards.ts'

// What brings the next set out, in words. What each is worth is the server's (Collecting/Stir.cs), by the same keys.

/** For one of it, and for more: set stands for the name of the latest set. */
export const STIRS: Record<string, readonly [string, string]> = {
  own: ['A new creature of {set} beaten', 'Creatures of {set} beaten for the first time'],
  cards: ['Another tenth of {set} collected', '{set}, tenth by tenth'],
  draft: ['A draft of {set} won', 'Drafts of {set} won'],
  cup: ['A constructed tournament won', 'Constructed tournaments won'],
  guardian: ['A guardian beaten', 'Guardians beaten'],
  castle: ['A castle taken', 'Castles taken'],
  dungeon: ['A dungeon cleared', 'Dungeons cleared'],
  bounty: ['A bounty paid', 'Bounties paid'],
  kind: ['A new creature of an older set beaten', 'Older creatures beaten for the first time'],
  page: ['A page of an older set filled', 'Pages of older sets filled'],
  whole: ['A whole set collected', 'Whole sets collected'],
  tournament: ['A draft of an older set won', 'Drafts of older sets won'],
}

/** One line for each thing that has brought the next set nearer, and one for what is left to do, the most worthwhile first. */
export function stirred(goal: Goal, set: string): { done: { what: string; text: string; made: number; most: number; full: boolean }[]; open: { what: string; text: string; worth: number }[] } {
  const of = (what: string, n: number) => (STIRS[what]?.[n] ?? what).replace('{set}', set)
  return {
    done: goal.ways.filter(w => w.made > 0).map(w => ({ what: w.what, text: of(w.what, 1), made: w.made, most: w.most, full: w.made >= w.most })).sort((a, b) => b.made - a.made),
    open: goal.ways.filter(w => w.made < w.most).map(w => ({ what: w.what, text: of(w.what, 0), worth: w.worth })),
  }
}
