// What is only to be found after dark. What each comes to is for the game's server to say (MTGWorld.Server/Night).

export type FindKind = 'star' | 'flower' | 'odd' | 'heart'
export interface NightFind {
  id: number
  kind: FindKind
  x: number
  y: number
  /** Seconds it has been there: a star falls first, and takes FALLS over it. */
  age: number
  /** For an odd thing, what it is. */
  what: string
}
export const FALLS = 1.3

/** Things somebody has lost, and what one makes of them. Each looks like one of the few pictures of render/shows/night.ts. */
export const ODD: { what: string; look: 'sock' | 'key' | 'paper' | 'bottle' | 'button' | 'spoon' }[] = [
  { what: 'A sock, still warm. You decide not to think about it.', look: 'sock' },
  { what: 'A left sock. The right one is wanted in three towns.', look: 'sock' },
  { what: 'A key with a label: \u201cNOT THIS ONE.\u201d', look: 'key' },
  { what: 'A key to a door that only opens at night, and only from inside.', look: 'key' },
  { what: 'Half a map. It shows where the other half is.', look: 'paper' },
  { what: 'A shopping list: rope, a mask, a bigger mask, eggs.', look: 'paper' },
  { what: 'A letter that begins \u201cDear burglar\u201d. It is very polite.', look: 'paper' },
  { what: 'A bottle with a message in it. The message is \u201cplease recycle\u201d.', look: 'bottle' },
  { what: 'A bottle of moonlight. It is mostly bottle.', look: 'bottle' },
  { what: 'A brass button. Somewhere a coat is coming undone.', look: 'button' },
  { what: 'A button that says DO NOT PRESS. It is off a waistcoat.', look: 'button' },
  { what: 'A spoon with a bite taken out of it.', look: 'spoon' },
  { what: 'A silver spoon. Someone was not born with it.', look: 'spoon' },
]
export const lookOf = (what: string) => ODD.find(o => o.what === what)?.look ?? 'button'
