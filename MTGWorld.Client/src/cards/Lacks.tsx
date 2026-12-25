import { need, wished } from './lacks.ts'
import './lacks.css'
import { type Player, usePlayer } from './world.ts'

export interface Offered {
  /** The set it is from, or true if nobody says. */
  offered: string | true
  /** The copy that has just come of it, which makes no difference to whether it is news. */
  but?: number | null
  /** What the player had before it came, if that is easier said. */
  had?: Player | null
}

/** The mark on any card that is offered anywhere: an empty pocket of the album, if the player has none of it. It is quieter if they have one from another set, and a star if it is the one they wish for. */
export function Lacks({ name, offered, but, had }: { name: string } & Offered) {
  const now = usePlayer(), player = had === undefined ? now : had, set = offered === true ? null : offered, lacks = need(player, name, set, but), star = wished(player, name, set)
  if (!lacks && !star) return null
  const came = !!but || had !== undefined
  const [short, long] = star ? ['your wish', 'This is the one you wish for'] : lacks === 'set' ? [came ? 'new set' : 'not from this set', 'You have it, but not from this set: its pocket in the album is empty'] : came ? ['new', 'New in the album'] : ['you lack it', 'You have none of these: its pocket in the album is empty']
  return <span className={`lacks ${star ? 'star' : lacks}`} role="img" aria-label={long} title={long}><i /><b>{short}</b></span>
}
