import { useLayoutEffect, useRef } from 'react'
import type { Game } from '../game.ts'
import { isActor } from '../world/sim.ts'
import { arrived, type Coming } from './arriving.ts'
import { useCards } from './hooks.ts'
import { Confetti, Fuller } from './Cheer.tsx'
import { need } from './lacks.ts'
import { Coins, PixelCard } from './PixelCard.tsx'
import { usePlayer } from './world.ts'
import './arrival.css'

/** How long a card is shown large, a rarer one longer, and how long its words are left after it has flown, in milliseconds. */
const SHOWN = [1700, 1900, 2300, 2700], /** And this much longer if it was missing, as there is more to see. */ NEWS = 900, RISE = 480, FLY = 520, READ = 1300

/** Where in the world it came from, on the screen: whoever was met, spoken to or stood at, else the player, as also for what has just flown to them out of a chest. */
function whence(game: Game, line: string, at?: { x: number; y: number } | null): { x: number; y: number } | null {
  if (at) return game.spot(at.x, at.y, 1)
  const { sim } = game, near = [...sim.actors, ...sim.mobs].find(a => a.name && line.includes(a.name) && Math.hypot(a.x - sim.player.x, a.y - sim.player.y) < 8)
  const of = near ?? (sim.speech && (isActor(sim.speech.of) || sim.speech.of.piece !== 'chest') ? sim.speech.of : sim.player)
  return game.spot(of.x, of.y, isActor(of) ? 1 : 0.6)
}

/** A card that has just come to the player, or gone: it pops out of where it was, is shown, and flies into the book. The walk goes on meanwhile. */
export function Arrival({ of, foe, lost = false, game, onGone }: { of: Coming; foe?: string; lost?: boolean; game: Game; onGone: () => void }) {
  const { pool, values } = useCards(), player = usePlayer(), card = pool?.byName.get(of.card), rarity = Math.min(3, values?.get(of.card)?.rarity ?? 0)
  const copies = player?.cards.find(c => c.name === of.card)?.copies ?? [], copy = lost ? undefined : of.copy ? copies.find(c => c.id === of.copy) : copies.reduce<typeof copies[number] | undefined>((a, b) => (a && a.id > b.id ? a : b), undefined)
  const line = of.line ?? (lost ? `${foe} won your ${of.card}.` : foe ? `You won ${of.card} from ${foe}.` : arrived(of.card, copy)), fresh = !lost && copy && need(player, of.card, copy.set, copy.id)
  const moving = useRef<HTMLDivElement>(null), words = useRef<HTMLParagraphElement>(null), ready = !!card && !!values

  useLayoutEffect(() => {
    const el = moving.current, said = words.current
    if (!ready || !el || !said) return
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches, long = SHOWN[lost ? 0 : rarity] + (fresh ? NEWS : 0), all = RISE + long + FLY
    const box = el.getBoundingClientRect(), mid = { x: box.left + box.width / 2, y: box.top + box.height / 2 }
    const to = (p: { x: number; y: number } | null | undefined, size: number) => (p && !calm ? `translate(${p.x - mid.x}px, ${p.y - mid.y}px) scale(${size})` : 'none')
    const book = [...document.querySelectorAll<HTMLElement>('.edge > .bar button')].find(b => b.textContent === 'Book'), there = book?.getBoundingClientRect()
    const from = to(lost ? null : whence(game, line, of.at), 0.08), away = lost ? (calm ? 'none' : 'translateY(46px) scale(.9)') : to(there && { x: there.left + there.width / 2, y: there.top + there.height / 2 }, 0.09)
    const went = el.animate([
      { transform: from, opacity: 0, easing: 'cubic-bezier(.2, 1.35, .5, 1)' }, { opacity: 1, offset: (RISE * 0.35) / all },
      { transform: 'none', opacity: 1, offset: RISE / all }, { transform: 'none', opacity: 1, offset: (RISE + long) / all, easing: 'cubic-bezier(.6, 0, .9, .6)' },
      { transform: away, opacity: lost || calm ? 0 : 0.85 },
    ], { duration: all, fill: 'both' })
    const read = said.animate([{ opacity: 0 }, { opacity: 1, offset: 0.1 }, { opacity: 1, offset: 0.9 }, { opacity: 0 }], { duration: all + READ, fill: 'both' })
    if (!lost) game.chime(fresh ? Math.min(3, rarity + 1) : rarity)
    went.onfinish = () => { el.style.visibility = 'hidden'; if (!lost && !calm) book?.animate([{ transform: 'none' }, { transform: 'translateY(5px) scale(1.16)', color: '#ffd98a' }, { transform: 'translateY(-2px)' }, { transform: 'none' }], 380) }
    read.onfinish = onGone
    return () => { went.cancel(); read.cancel() }
    // It is set off once for each card, and what the player has may change while it is on its way.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [ready, of.n])

  return card ? (
    <div className={`arrival r${rarity}${lost ? ' lost' : ''}${fresh ? ' fresh' : ''}`} role="status">
      <div className="comes" ref={moving}><PixelCard card={card} width={200} copy={copy} />{fresh ? <Confetti key={of.n} rarity={rarity} /> : null}</div>
      <p ref={words}>{line}{lost || of.line ? null : ' It’s yours now.'}{of.coins ? <> You also get <Coins n={of.coins} />.</> : null}{fresh ? <><strong className="brand-new">New in your album!</strong><Fuller set={copy.set} /></> : null}</p>
    </div>
  ) : null
}
