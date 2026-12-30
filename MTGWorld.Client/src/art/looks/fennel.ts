import { dress } from '../characters.ts'
import { hex } from '../pixels.ts'

/** Fennel, who is about eight and comes of a rich family: a red ponytail, and green clothes that are far too good for climbing in brambles. */
export const fennel = () => dress('#f1cba6', '#c2502a', '#5f9a4a', '#f0d060', '#6b5238', 'folk', { locks: 'tail', cut: 'sash' })
/** The cousin, who has been bought everything there is: a hat with a feather, a velvet cape, and gold wherever it would go. */
export const cousin = () => dress('#f0cda8', '#e0b84a', '#7a2f8a', '#ffd860', '#f4ecd8', 'folk', { locks: 'curly', cut: 'sash', hat: 'feather', hatColor: hex('#5a1f70'), cape: hex('#b02a48'), hold: 'cane' })
/** The player's parents, in clothes that have been mended more often than washed. */
export const mother = () => dress('#d9a884', '#7a6a58', '#8a6a5a', '#b8a888', '#5a4a40', 'folk', { locks: 'bun', apron: hex('#b8ac90'), robe: true })
export const father = () => dress('#cf9a72', '#6a5a4c', '#7a6e54', '#a08a60', '#4a4238', 'folk', { locks: 'short', beard: true, hat: 'cap', hatColor: hex('#5a5040'), cut: 'vest', wide: 1 })
