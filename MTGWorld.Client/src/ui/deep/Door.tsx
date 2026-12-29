import './deep.css'
import { useEffect, useRef, useState } from 'react'
import { beastOf } from '../../art/bestiary.ts'
import { paintCharacter } from '../../art/characters.ts'
import { COLOR_ACCENT } from '../../art/palette.ts'
import { Pixels } from '../../art/pixels.ts'
import { onBeat } from '../../beat.ts'
import { useCards } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer, world } from '../../cards/world.ts'
import type { Site } from '../../world/area.ts'
import { about, keyed, kindOf, lordOf, many, type Way, wayInto } from '../../world/dungeons/index.ts'
import type { Look } from '../../world/sim.ts'
import { goInside } from '../../world/sim/places.ts'
import type { ScreenProps } from '../screens/screen.ts'

interface Side { life: number; lands: number; cards: number; inPlay: string[] }
/** What the server knows at a door (DungeonView). */
interface View { key: string; boss: string; deckName: string; them: Side; life: number; prize: { card: string | null; pack: string | null; packs: number; coins: number }; packName: string | null; done: boolean }

const NUMBER = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven']
const several = (n: number, one: string) => `${NUMBER[n] ?? n} ${one}${n === 1 ? '' : 's'}`
const sentence = (s: string) => s[0].toUpperCase() + s.slice(1)
export const packs = (n: number, set: string | null) => `${n === 1 ? 'a pack' : `${NUMBER[n] ?? n} packs`} of ${set}`

/** What the server is told of a place: which kind it is and how deep comes of the world, which is the page's. */
export const told = (w: Way) => ({ key: w.key, kind: w.kind, depth: w.depth, land: w.land })

/** Whoever is at the end of it, as they look from the front. */
function Likeness({ look, land }: { look: Look; land: number }) {
  const at = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const beast = beastOf(look)
    return onBeat(n => {
      let p: Pixels
      if (beast) { p = new Pixels(beast.w, beast.h); beast.paint(p, 'front', n & 3); p.outline(); beast.spark?.(p, 'front', n & 3) } else p = paintCharacter(look, land, 'front', [0, 0, 0, 1, 0, 0, 0, 3][n & 7])
      const c = at.current!, from = p.canvas()
      c.width = from.width; c.height = from.height; c.getContext('2d')!.drawImage(from, 0, 0)
    })
  }, [look, land])
  return <canvas ref={at} aria-hidden="true" />
}

/** The notice on the door of a dungeon: what is said of it, who is at the end, and what there is to be had. */
export function Door({ with: at, game, onClose }: ScreenProps) {
  const { sim } = game, site = at as Site, way = wayInto(sim, site)!, kind = kindOf(way.kind), lord = lordOf(way), player = usePlayer(), { pool } = useCards(), keys = keyed(way.depth, way.castle)
  const [view, setView] = useState<View | null>(null), [error, setError] = useState<string | null>(null), id = player?.id
  useEffect(() => { if (id) world.ask<View>('/dungeon/look', told(wayInto(sim, site)!)).then(setView, e => setError((e as Error).message)) }, [id, sim, site])
  const go = () => { onClose(); goInside(sim, site) }
  const card = view?.prize.card ? pool?.byName.get(view.prize.card) : undefined, them = view?.them
  const ahead = them ? [them.lands ? several(them.lands, 'land') : '', them.cards ? several(them.cards, 'more card') : '', ...them.inPlay].filter(Boolean) : []
  return (
    <div className="deep-door" role="dialog" aria-label={site.name} style={{ '--c': COLOR_ACCENT[way.land], '--dark': '#241b30' } as React.CSSProperties}>
      <article>
        <i className="nail" aria-hidden="true" />
        <header>
          <h2>{site.name}</h2>
          <p>{way.castle ? 'A castle, and somebody minding it' : `Here lies ${kind.title}`}</p>
        </header>
        {view?.done && <div className="stamp">{view.prize ? 'Done' : ''}</div>}
        <figure>
          <div className="poster"><Likeness look={lord.look as Look} land={way.land} /></div>
          <figcaption>{lord.name}</figcaption>
          {view && <small>{them!.life} life, plays “{view.deckName}”</small>}
          {ahead.length > 0 && <small>Begins with {ahead.join(' and ')}</small>}
        </figure>
        <dl>
          <dt>What people say</dt><dd>{kind.rumor}</dd>
          <dt>Who is at the end</dt><dd>{lord.about}</dd>
          {view && <><dt>What they guard</dt><dd className="prize">{view.done ? 'Nothing any more. You have it.' : card ? <><PixelCard card={card} width={92} offered /><span>{view.prize.card}</span></> : view.prize.card ?? (view.prize.pack ? <span className="said-large">{packs(view.prize.packs, view.packName)}</span> : <Coins n={view.prize.coins} />)}</dd></>}
          <dt>How deep</dt><dd className="depth" aria-label={`${way.depth} of 5`}>{'\u25bc'.repeat(way.depth)}{'\u25bd'.repeat(5 - way.depth)}</dd>
          <dt>Who is in there</dt><dd>{`${sentence(several(many(way.depth, way.castle), 'creature'))} in the way, ${NUMBER[about(way.depth, way.castle)]} more going from room to room, and ${several(keys, 'turnkey')}, ${keys === 1 ? 'who has' : 'who each have'} the key to a locked ${way.kind === 'archive' ? 'drawer' : 'gate'}. ${keys === 1 ? 'You have to beat that one' : 'You have to beat those'} to get to the end, but only once: what they locked stays open.${player ? ' It also gives you some life back.' : ''}`}</dd>
          <dt>Mind</dt><dd>{player ? `You have ${view?.life ?? '\u2026'} life for all the duels in there together, and it isn\u2019t restored between them. A fountain halfway gives some back. If you lose, you wake up out here.` : 'There are no duels in this game, so you can simply walk past whoever is in the way.'}</dd>
          {error && <><dt>And</dt><dd>{error}</dd></>}
        </dl>
        <footer><button onClick={onClose}>Not today</button><button className="go" autoFocus onClick={go}>Go in</button></footer>
      </article>
    </div>
  )
}
