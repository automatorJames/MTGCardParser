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
import { crowd, kindOf, lordOf, type Way, wayInto } from '../../world/dungeons/index.ts'
import { lodgerOf, postOf } from '../../world/guardians/index.ts'
import type { Look } from '../../world/sim.ts'
import { goInside } from '../../world/sim/places.ts'
import type { ScreenProps } from '../screens/screen.ts'

interface Side { life: number; lands: number; cards: number; inPlay: string[] }
/** What the server knows at a door (DungeonView). */
interface View { key: string; boss: string; deckName: string; them: Side; life: number; prize: { card: string | null; pack: string | null; packs: number; coins: number }; packName: string | null; done: boolean }

const NUMBER = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten']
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
      // A person's pixels are finer, and are kept whole.
      c.style.height = beast ? '' : `${from.height * 3}px`
      c.width = from.width; c.height = from.height; c.getContext('2d')!.drawImage(from, 0, 0)
    })
  }, [look, land])
  return <canvas ref={at} aria-hidden="true" />
}

/** The notice on the door of a dungeon: what is said of it, who is at the end, and what there is to be had. */
export function Door({ with: at, game, onClose }: ScreenProps) {
  const { sim } = game, site = at as Site, way = wayInto(sim, site)!, kind = kindOf(way.kind), lord = lordOf(way), player = usePlayer(), { pool } = useCards(), { stay, about, keys } = crowd(way)
  const [view, setView] = useState<View | null>(null), [error, setError] = useState<string | null>(null), id = player?.id
  useEffect(() => { if (id) world.ask<View>('/dungeon/look', told(wayInto(sim, site)!)).then(setView, e => setError((e as Error).message)) }, [id, sim, site])
  // Whoever lodges in a keep, for as long as they do; and once its lord is beaten, nobody else is left there.
  const lodger = way.keep && !sim.beaten.has(postOf(lodgerOf(way.land))) ? lodgerOf(way.land) : null, over = way.keep && !!view?.done
  const go = () => { onClose(); goInside(sim, site) }
  const card = view?.prize.card ? pool?.byName.get(view.prize.card) : undefined, them = view?.them
  const ahead = them ? [them.lands ? several(them.lands, 'land') : '', them.cards ? several(them.cards, 'more card') : '', ...them.inPlay].filter(Boolean) : []
  return (
    <div className="deep-door" role="dialog" aria-label={site.name} style={{ '--c': COLOR_ACCENT[way.land], '--dark': '#241b30' } as React.CSSProperties}>
      <article>
        <i className="nail" aria-hidden="true" />
        <header>
          <h2>{site.name}</h2>
          <p>{way.keep ? sentence(kind.title) : way.castle ? 'A castle, and somebody minding it' : `Here lies ${kind.title}`}</p>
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
          {view && <><dt>What they guard</dt><dd className="prize">{view.done ? 'Nothing any more. You have it.' : card ? <><PixelCard card={card} width={92} offered /><span>{view.prize.card}{view.prize.pack && `, ${packs(view.prize.packs, view.packName)}${view.prize.coins ? ` and ${view.prize.coins} coins` : ''}`}</span></> : view.prize.card ?? (view.prize.pack ? <span className="said-large">{packs(view.prize.packs, view.packName)}</span> : <Coins n={view.prize.coins} />)}</dd></>}
          <dt>How deep</dt><dd className="depth" aria-label={`${way.depth} of 5`}>{'\u25bc'.repeat(way.depth)}{'\u25bd'.repeat(5 - way.depth)}</dd>
          <dt>Who is in there</dt><dd>{over ? `Nobody who stands in the way. ${lord.name} is still at home, and you can walk about as you like.` : `${sentence(several(stay, 'creature'))} in the way and ${NUMBER[about]} more going from room to room. They have better decks than outside, come at you as soon as they see you, and don\u2019t give up. ${sentence(several(keys, 'turnkey'))} ${keys === 1 ? 'stands' : 'stand'} still and ${keys === 1 ? 'has' : 'each have'} the key to a locked ${way.kind === 'archive' ? 'drawer' : 'gate'}. ${keys === 1 ? 'You have to beat that one' : 'You have to beat those'} to get to the end${way.keep ? '.' : ', but only once: what they locked stays open.'}${player ? ' Each one you beat also gives you some life back.' : ''}`}</dd>
          {lodger && <><dt>Who else lives there</dt><dd>{`${lodger.name}, off the way, who cheats even worse than ${lord.name} and has a trove of rare cards behind them. You don\u2019t have to beat them, and once is enough: they won\u2019t be back.`}</dd></>}
          <dt>Mind</dt><dd>{player ? way.keep ? `You have ${view?.life ?? '\u2026'} life for all the duels in there together, ${over ? 'should you want any' : `${lord.name}\u2019s too, with one fountain right before the end. If you lose or leave before ${lord.name} is beaten, everything begins again, but for the chests you have opened`}.` : `You have ${view?.life ?? '\u2026'} life for all the duels in there together, and it isn\u2019t restored between them. A fountain halfway gives some back. If you lose, you wake up out here.` : 'There are no duels in this game, so you can simply walk past whoever is in the way.'}</dd>
          {error && <><dt>And</dt><dd>{error}</dd></>}
        </dl>
        <footer><button onClick={onClose}>Not today</button><button className="go" autoFocus onClick={go}>Go in</button></footer>
      </article>
    </div>
  )
}
