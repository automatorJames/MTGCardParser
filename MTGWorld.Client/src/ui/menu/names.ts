// What a new game may be called: a mage's name, of the land they come from.

export const COLORS = ['White', 'Blue', 'Black', 'Red', 'Green']

const FIRST = [
  ['Alda', 'Bram', 'Celia', 'Garrick', 'Isolde', 'Linnet', 'Perrin', 'Rosalind', 'Tobias', 'Wenna'],
  ['Amaris', 'Corin', 'Delphi', 'Finnian', 'Isla', 'Marlow', 'Nerys', 'Ondine', 'Sabine', 'Teague'],
  ['Ansgar', 'Corvina', 'Edda', 'Hesper', 'Ivo', 'Lorn', 'Morwen', 'Nettle', 'Osric', 'Yorick'],
  ['Ash', 'Brannoch', 'Cinder', 'Dagna', 'Emberly', 'Garnet', 'Hob', 'Jarrah', 'Rufus', 'Signy'],
  ['Aspen', 'Briony', 'Cedric', 'Gwill', 'Hazel', 'Ivy', 'Linden', 'Maren', 'Rowan', 'Tamsin'],
]
const CALLED = ['the Hopeful', 'the Punctual', 'the Slightly Lost', 'the Brave, Mostly', 'the Well Rested', 'the Undefeated So Far', 'of the Long Shuffle', 'the Mulligan', 'the Unsleeved', 'the Patient', 'the Loud', 'of Nowhere in Particular', 'the Lucky', 'the Younger', 'Who Reads the Cards', 'the Overprepared']

/** How long a name may be: the server holds to the same (SavesModule.Longest). */
export const LONGEST = 40

/** A name for a game in a color that isn't among those taken; chance gives numbers from 0 up to 1. */
export function suggest(color: number, taken: readonly (string | null)[] = [], chance: () => number = Math.random): string {
  const any = <T,>(all: readonly T[]) => all[Math.floor(chance() * all.length)]
  let name = ''
  for (let tries = 0; tries < 20 && (!name || taken.includes(name)); tries++) name = `${any(FIRST[color])} ${any(CALLED)}`
  return name
}

/** How long a game has been played, in a few words. */
export function played(seconds: number): string {
  const minutes = Math.round(seconds / 60), hours = Math.floor(minutes / 60)
  return minutes < 1 ? 'only just begun' : hours < 1 ? `${minutes} min` : `${hours} h ${minutes % 60} min`
}
