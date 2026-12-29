import { need, owned, wished } from './lacks.ts'
import './owned.css'
import { FREE, type Player, usePlayer } from './world.ts'

export interface Offered {
  /** The set it is from, or true if nobody says. */
  offered: string | true
  /** The copy that has just come of it, which isn't counted. */
  but?: number | null
  /** What the player had before it came, if that is easier said. */
  had?: Player | null
}

/** On any card that is offered anywhere, beside the box with its condition: how many of it the player has. A green 0! is one for an empty pocket of the album; and it is green too if they have it, but from another set. One they wish for has a star. */
export function Owned({ name, offered, but, had }: { name: string } & Offered) {
  const now = usePlayer(), player = had === undefined ? now : had
  if (!player || FREE.has(name)) return null
  const set = offered === true ? null : offered, lacks = need(player, name, set, but), star = wished(player, name, set), n = owned(player, name, but)
  const says = `${n ? `You have ${n} of these` : 'You have none of these'}${lacks === 'set' ? ', but none from this set' : ''}${star ? '. It is the one you wish for' : ''}`
  return <span className={`owned${lacks ? ` ${lacks}` : ''}`} role="img" aria-label={says} title={says}>{star ? <i /> : null}{n}{lacks ? '!' : ''}</span>
}
