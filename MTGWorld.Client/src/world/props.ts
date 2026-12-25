import type { PropType } from './area.ts'

// What a prop is to whoever walks. What it looks like is in art/props, and in art/scenery.ts and art/plants.ts for the first of them.

/** What looks as though it might be jumped, and can't be: whoever tries is thrown back. Nobody would try it with a tree. One to a line. */
export const TOO_BIG: ReadonlySet<PropType> = new Set<PropType>([
  'rock',
  'peak',
  'bones',
  'cog',
  'pillar',
  'crystal',
  'husk',
  'well',
  'stall',
])
