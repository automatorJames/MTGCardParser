import type { Duel } from '../../cards/world.ts'
import { usePlayer } from '../../cards/world.ts'
import { wished } from '../../cards/lacks.ts'
import { wildOf } from '../../cards/wild.ts'
import { namesOf } from '../../world/wild/told.ts'
import './wild.css'

/** What there is to be said of the stakes where they aren't the usual ones. */
export function Lot({ duel }: { duel: Duel }) {
  const [kind, id] = duel.key?.split('/') ?? [], player = usePlayer(), wild = wildOf(player)
  if (kind === 'shiny') return <p className="stake-note foiled">Theirs is a foil, fresh as the day it was printed.{wished(player, duel.theirs) ? ' And it is the very one you wished for.' : ''}</p>
  if (kind === 'away') {
    const x = wild.away.find(x => x.id === Number(id)), more = x ? x.cards.slice(1) : []
    return x ? <p className="stake-note mine">Theirs is your own {x.cards[0].name}. You would know it anywhere.{more.length ? ` Win, and you get your ${namesOf(more)} back too.` : ''}{x.shiny ? ' And a foil of theirs on top.' : ''}</p> : null
  }
  if (kind === 'dare') return <p className="stake-note">Double or nothing.</p>
  return null
}
