import { useEffect, useRef, useSyncExternalStore } from 'react'
import { useCards } from '../../cards/hooks.ts'
import { PixelCard } from '../../cards/PixelCard.tsx'
import { ask, current, keep, mine, type Player } from '../../cards/world.ts'
import type { Game } from '../../game.ts'
import { SET_NAMES } from '../../world/mobs.ts'
import { NEWS } from '../../world/guardians/crier.ts'
import { guardiansOf } from '../../world/systems/guardians.ts'
import type { Ask } from '../asks/index.ts'
import type { Widget, WidgetProps } from '../widgets/index.ts'
import { partOf } from './cards.ts'
import './guardian.css'

interface Banner { n: number; name: string; cards: string[]; word: string }
let banner: Banner | null = null
const heard = new Set<() => void>()
const put = (b: Banner | null) => { banner = b; for (const f of heard) f() }
export const bannerUp = (): boolean => banner !== null
/** How long the banner is up. */
const UP = 6000

/** A set is out: the world is told, its creatures come, and a banner goes up. */
function out(game: Game) {
  const { sim } = game, p = current(), to = Math.min(SET_NAMES.length - 1, p ? p.released : sim.released + 1), news = partOf(p)?.news
  if (to <= sim.released) return
  sim.release(to)
  put({ n: Date.now(), name: news?.name ?? SET_NAMES[to], cards: news?.cards ?? [], word: NEWS[to][0] })
}
/** In debug mode the calendar is put at any set. The server is asked first, and the world is told before the rest of the page is. Forward there is one banner, for the last of them. */
export async function turn(game: Game, set: number) {
  const { sim } = game, p = await ask<Player>(mine('/released'), 'POST', { set }), on = p.released > sim.released, news = partOf(p)?.news
  sim.putAt(p.released)
  put(on ? { n: Date.now(), name: news?.name ?? SET_NAMES[p.released], cards: news?.cards ?? [], word: NEWS[p.released][0] } : null)
  keep(p)
}
/** The two things a fall asks of the page (world/systems/guardians.ts). */
export const proclaim: Ask = (_, { game }) => out(game)
export const spoils: Ask = (w, { open }) => { const { key } = w as { key: string }; if (partOf()?.beaten.some(b => b.key === key && !b.chosen)) open('prize', w) }

/** The banner of a set that has just come out, and whoever sees to it that the world and the cards agree on who is beaten and what is out. */
function Herald({ game, player }: WidgetProps) {
  const up = useSyncExternalStore(f => { heard.add(f); return () => { heard.delete(f) } }, () => banner), { pool } = useCards(), asked = useRef(false)
  useEffect(() => {
    const { sim } = game, part = partOf(player)
    // Whatever a duel or a fall has to do with it comes out in its own time.
    if (!player || !part || sim.scene || sim.encounter || sim.against) return
    guardiansOf(sim).heed(sim, [...part.beaten.map(b => b.key), ...(player.parts?.dungeon as { lodgers?: string[] } | undefined)?.lodgers ?? []])
    if (player.released > sim.released) out(game)
    // The prize waits until the banner has been seen, which it would lie over.
    if (asked.current || banner) return
    asked.current = true
    const due = part.beaten.find(b => !b.chosen)
    if (due) sim.wants.push({ kind: 'ask', ask: 'guardian-spoils', with: { key: due.key } })
  })
  useEffect(() => { if (!up) return; const t = setTimeout(() => put(null), UP); return () => clearTimeout(t) }, [up])
  return up ? (
    <div className="herald" role="status" key={up.n}>
      <div className="fan">{up.cards.map((name, i) => { const card = pool?.byName.get(name); return card ? <div key={name} style={{ '--i': i - (up.cards.length - 1) / 2 } as React.CSSProperties}><PixelCard card={card} width={200} /></div> : null })}</div>
      <div className="ribbon"><small>Hear ye, hear ye</small><strong>{up.name}</strong><small>has come out</small></div>
      <p>{up.word}</p>
    </div>
  ) : null
}
export const herald: Widget = { name: 'herald', component: Herald }
