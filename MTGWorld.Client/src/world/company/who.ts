import { KEEPS } from '../guardians/keeps.ts'
import { LODGERS } from '../guardians/lodgers.ts'
import { PASSES } from '../guardians/passes.ts'
import { ROSTER } from '../mobs.ts'

/** What goes by a look: a guardian by their name, and any other creature by its card, with an article. */
export function nameOf(look: string): string {
  const one = [...KEEPS, ...PASSES, ...LODGERS].find(g => g.look === look)?.name, card = ROSTER.find(k => k.look === look)?.name
  return one ?? (card ? `${/^[AEIOU]/.test(card) ? 'an' : 'a'} ${card}` : 'somebody')
}

/** The look of a creature by the name on its card, if it goes about in the world. */
export const lookOf = (card: string): string | undefined => ROSTER.find(k => k.name === card)?.look
