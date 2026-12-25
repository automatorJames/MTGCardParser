import { useCallback, useEffect, useMemo, useState } from 'react'
import type { Album } from '../../books/album.ts'
import { carriers, entries, type Guide } from '../../books/creatures.ts'
import { useCards, useEscape, useMine } from '../../cards/hooks.ts'
import { Coins, PixelCard } from '../../cards/PixelCard.tsx'
import { usePlayer } from '../../cards/world.ts'
import type { ScreenProps } from '../screens/screen.ts'
import { type Handed, loadAlbum, loadGuide, prizesHad } from './api.ts'
import './book.css'
import { bare, Cards } from './Cards.tsx'
import { Cats } from './Cats.tsx'
import { Creatures } from './Creatures.tsx'
import { Marvels } from './Marvels.tsx'
import { leather, paper } from './paint.ts'
import { Records } from './Records.tsx'
import { stamped } from './rustle.ts'

const PARTS = [['cards', 'Cards'], ['creatures', 'Creatures'], ['records', 'Records'], ['cats', 'Cats'], ['marvels', 'By the way']] as const
export type Part = (typeof PARTS)[number][0]
/** What the book may be asked to open at: a part, and there a set by its key or a creature by its name. */
export interface OpenAt { part?: Part; to?: string }

/** Where each player left off, for as long as the page is there: the book opens where it was closed. */
const left = new Map<number, { part: Part; at: Partial<Record<Part, number>> }>()

/** The player's book: the album of their cards, the field guide to the creatures, and the records. */
export default function Book({ with: with_, onClose, game }: ScreenProps) {
  const player = usePlayer()!, asked = with_ as OpenAt | undefined, { pool, values, error } = useCards(), all = useMine(pool, values)
  const [mark] = useState(() => { const m = left.get(player.id) ?? { part: 'cards' as Part, at: {} }; left.set(player.id, m); return m })
  const [part, setPart] = useState<Part>(asked?.part ?? mark.part), [album, setAlbum] = useState<Album | null>(null), [guide, setGuide] = useState<Guide | null>(null), [trouble, setTrouble] = useState<string | null>(null), [handed, setHanded] = useState<Handed | null>(null)
  useEffect(() => { mark.part = part }, [mark, part])
  useEffect(() => {
    let live = true
    loadAlbum().then(a => { if (live) setAlbum(a) }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [player.id, player.released])
  // A prize fetched goes into the records at once.
  const had = prizesHad(player).length
  useEffect(() => {
    let live = true
    loadGuide().then(g => { if (live) setGuide(g) }, e => { if (live) setTrouble((e as Error).message) })
    return () => { live = false }
  }, [player.id, player.released, had])
  const known = useMemo(() => (guide ? entries(guide, player.released) : []), [guide, player.released]), who = useMemo(() => (guide ? carriers(guide) : new Map<string, string[]>()), [guide])
  const give = useCallback((h: Handed) => { setHanded(h); stamped() }, []), took = useCallback(() => setHanded(null), [])
  // While a prize is being looked at, Escape puts that away and not the book.
  useEscape(handed ? took : onClose)
  const keep = useCallback((n: number) => { mark.at[part] = n }, [mark, part])
  const open = useCallback((p: Part, n: number) => { mark.at[p] = n; setPart(p) }, [mark])
  const common = { at: mark.at[part] ?? 0, onAt: keep, to: asked?.part === part || (!asked?.part && part === 'cards') ? asked?.to : undefined }
  return (
    <div className="tome" role="dialog" aria-label="Your book" style={{ '--paper': `url(${paper()})`, '--leather': `url(${leather()})` } as React.CSSProperties}>
      <nav className="parts" aria-label="Parts of the book">
        {PARTS.map(([key, name]) => <button key={key} aria-current={part === key || undefined} onClick={() => setPart(key)}>{name}</button>)}
        <button className="close" onClick={onClose}>Close the book</button>
      </nav>
      {error || trouble ? <p className="trouble">{trouble ?? error}</p> : !pool || !values || !album || !guide ? <p className="trouble">Getting it down from the shelf…</p>
        : part === 'cards' ? <Cards key="cards" {...common} album={album} all={all} pool={pool} values={values} carriers={who} creatures={known} day={game.sim.day} onHanded={give} />
        : part === 'creatures' ? <Creatures key="creatures" {...common} entries={known} all={all} pool={pool} />
        : part === 'cats' ? <Cats player={player} at={common.at} onAt={keep} />
        : part === 'marvels' ? <Marvels game={game} at={common.at} onAt={keep} />
        : <Records guide={guide} all={all} album={album} entries={known} game={game} player={player} onCreature={n => open('creatures', n)} />}
      {handed ? <Prize handed={handed} card={handed.card ? pool?.byName.get(handed.card) : undefined} onDone={took} /> : null}
    </div>
  )
}

const WHY: Record<string, string> = { page: 'A full page', commons: 'Every common', uncommons: 'Every uncommon', rares: 'Every rare', set: 'The whole set', clean: 'All clean: a page', won: 'All won: a page', foil: 'All shining: a page' }
function Prize({ handed: h, card, onDone }: { handed: Handed; card: Parameters<typeof PixelCard>[0]['card'] | undefined; onDone(): void }) {
  const [what, , n] = h.key.split('/'), whole = what === 'set' || n === 'all'
  return (
    <div className="handed" role="alertdialog" aria-label="A prize" onClick={onDone}>
      <div>
        <h2>{n === 'all' ? WHY[what].replace('a page', 'the whole') : WHY[what]} of {h.set}</h2>
        {card ? <div className="shown"><PixelCard card={card} width={284} /><span className="foil" aria-hidden="true" /></div> : null}
        <p>{[h.coins ? <Coins key="c" n={h.coins} /> : null, h.packs ? <b key="p">{h.packs === 1 ? 'A pack' : `${h.packs} packs`} of {h.set}</b> : null, card ? <b key="k">a shining {bare(card.name)}</b> : null].filter(Boolean).flatMap((x, i) => (i ? [' and ', x] : [x]))}</p>
        <button autoFocus onClick={onDone}>{whole ? 'I did it' : 'Lovely'}</button>
      </div>
    </div>
  )
}
