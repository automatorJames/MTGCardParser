import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent } from 'react'
import { Card } from '../duel'
import { deleteDeck, getDeck, listDecks, saveDeck, type DeckSummary } from './api'
import { CollectionGrid } from './CollectionGrid'
import { DeckListPanel } from './DeckListPanel'
import { DeckPiles } from './DeckPiles'
import { FilterPanel } from './FilterPanel'
import { ImportDialog } from './ImportDialog'
import { add, emptyDeck, merge, move, problems as deckProblems, remove, sameCards, toText, type Board, type Deck, type DeckEntry } from './deck'
import { applyFilters, NO_FILTERS, type Filters } from './filters'
import { usePool, type PoolCard } from './pool'
import './decks.css'

interface DeckBuilderProps {
  /** The saved deck to open (from the address: #/decks/<id>); none for the draft or a new deck. */
  deckId?: string
  onOpen: (id: string | null) => void
  onExit: () => void
}

const DRAFT = 'mtgduel.deckDraft'
const VIEW = 'mtgduel.deckBuilderView'

interface Draft { deck: Deck; saved: Deck | null }
interface ViewSettings { filters: Filters; tile: number; pile: number; piles: number }

function stored<T>(key: string, fallback: T): T {
  try {
    const raw = localStorage.getItem(key)
    return raw ? { ...fallback, ...(JSON.parse(raw) as T) } : fallback
  } catch {
    return fallback
  }
}

/**
 * Building decks from every card the engine can run, laid out after MTGO's deck editor: filters on the left, the
 * collection above the deck (as piles by mana value), the hovered card and the deck as a list on the right. Decks
 * are saved by name on the server, so either seat of a match can play them.
 */
export function DeckBuilder({ deckId, onOpen, onExit }: DeckBuilderProps) {
  const { pool, error: poolError } = usePool()
  const [draft, setDraft] = useState<Draft>(() => stored<Draft>(DRAFT, { deck: emptyDeck(), saved: null }))
  const deck = draft.deck
  const [undo, setUndo] = useState<Deck[]>([])
  const [redo, setRedo] = useState<Deck[]>([])
  const [view, setView] = useState<ViewSettings>(() => stored<ViewSettings>(VIEW, { filters: NO_FILTERS, tile: 150, pile: 110, piles: 300 }))
  const [hover, setHover] = useState<PoolCard | null>(null)
  const [decks, setDecks] = useState<DeckSummary[]>([])
  const [importing, setImporting] = useState(false)
  const [busy, setBusy] = useState(false)
  const [toast, setToast] = useState<{ text: string; bad?: boolean } | null>(null)

  const dirty = !draft.saved || !sameCards(deck, draft.saved)
  const filters = view.filters

  useEffect(() => { localStorage.setItem(DRAFT, JSON.stringify(draft)) }, [draft])
  useEffect(() => { localStorage.setItem(VIEW, JSON.stringify(view)) }, [view])
  useEffect(() => {
    const warn = (e: BeforeUnloadEvent) => { if (dirty && deck.main.length + deck.sideboard.length > 0) e.preventDefault() }
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty, deck])

  const flash = useCallback((text: string, bad = false) => {
    setToast({ text, bad })
    window.setTimeout(() => setToast((t) => (t?.text === text ? null : t)), bad ? 4000 : 2000)
  }, [])

  const refreshDecks = useCallback(() => listDecks().then(setDecks).catch(() => {}), [])
  useEffect(() => { void refreshDecks() }, [refreshDecks])

  // The deck in the address: opened from the server unless it's the one being edited.
  useEffect(() => {
    if (!deckId || deckId === deck.id) return
    getDeck(deckId)
      .then(({ deck: loaded }) => { setDraft({ deck: loaded, saved: loaded }); setUndo([]); setRedo([]) })
      .catch((e) => flash(`Couldn't open ${deckId}: ${e}`, true))
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [deckId])

  // The deck as of the last edit, ahead of the render: clicks faster than renders each see the one before.
  const latest = useRef(deck)
  latest.current = deck

  /** A change to the deck, undoable; a change that returns null is refused (with why, when given). */
  const edit = useCallback((change: (d: Deck) => Deck | null, refused?: string) => {
    const before = latest.current
    const next = change(before)
    if (!next) {
      if (refused) flash(refused, true)
      return
    }
    latest.current = next
    setUndo((u) => [...u.slice(-199), before])
    setRedo([])
    setDraft((d) => ({ ...d, deck: next }))
  }, [flash])

  const addCard = useCallback((card: PoolCard, board: Board) => edit((d) => add(d, card, board), `${card.name}: a deck may hold ${card.limit}`), [edit])
  const removeCard = useCallback((name: string, board: Board) => edit((d) => remove(d, name, board)), [edit])
  const moveCard = useCallback((name: string, from: Board) => edit((d) => move(d, name, from)), [edit])

  const undoOnce = useCallback(() => {
    if (undo.length === 0) return
    setRedo((r) => [...r, deck])
    setDraft((d) => ({ ...d, deck: undo[undo.length - 1] }))
    setUndo((u) => u.slice(0, -1))
  }, [undo, deck])
  const redoOnce = useCallback(() => {
    if (redo.length === 0) return
    setUndo((u) => [...u, deck])
    setDraft((d) => ({ ...d, deck: redo[redo.length - 1] }))
    setRedo((r) => r.slice(0, -1))
  }, [redo, deck])

  const save = useCallback(async () => {
    if (busy) return
    setBusy(true)
    try {
      const { deck: saved, problems } = await saveDeck(deck)
      setDraft({ deck: saved, saved })
      flash(problems.length ? `Saved ${saved.name} (not playable yet: ${problems.length} problem${problems.length > 1 ? 's' : ''})` : `Saved ${saved.name}`)
      void refreshDecks()
      if (saved.id !== deckId) onOpen(saved.id)
    } catch (e) {
      flash(e instanceof Error ? e.message : String(e), true)
    } finally {
      setBusy(false)
    }
  }, [busy, deck, deckId, flash, onOpen, refreshDecks])

  const leaveDeck = () => !dirty || deck.main.length + deck.sideboard.length === 0 || window.confirm(`${deck.name} has unsaved changes. Leave it anyway?`)

  const newDeck = () => {
    if (!leaveDeck()) return
    setDraft({ deck: emptyDeck(), saved: null })
    setUndo([])
    setRedo([])
    onOpen(null)
  }

  const openDeck = (id: string) => {
    if (!id || id === deck.id || !leaveDeck()) return
    onOpen(id)
  }

  const removeDeck = async () => {
    if (!deck.id || !window.confirm(`Delete ${deck.name}? This can't be undone.`)) return
    try {
      await deleteDeck(deck.id)
      flash(`Deleted ${deck.name}`)
      setDraft({ deck: emptyDeck(), saved: null })
      void refreshDecks()
      onOpen(null)
    } catch (e) {
      flash(String(e), true)
    }
  }

  const exportDeck = async () => {
    const text = toText(deck)
    try {
      await navigator.clipboard.writeText(text)
      flash('Copied the list to the clipboard')
    } catch {
      flash("Couldn't reach the clipboard; downloading instead")
    }
    const link = document.createElement('a')
    link.href = URL.createObjectURL(new Blob([text], { type: 'text/plain' }))
    link.download = `${deck.name.replace(/[^A-Za-z0-9 _-]+/g, '').trim() || 'deck'}.txt`
    link.click()
    URL.revokeObjectURL(link.href)
  }

  const importDeck = (main: DeckEntry[], sideboard: DeckEntry[], replace: boolean) => {
    edit((d) => (replace ? { ...d, main, sideboard } : { ...d, main: merge(d.main, main), sideboard: merge(d.sideboard, sideboard) }))
    setImporting(false)
  }

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const typing = e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); void save() }
      else if (!typing && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); if (e.shiftKey) redoOnce(); else undoOnce() }
      else if (!typing && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') { e.preventDefault(); redoOnce() }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [save, undoOnce, redoOnce])

  const shown = useMemo(() => (pool ? applyFilters(pool, filters) : []), [pool, filters])
  const problems = useMemo(() => (pool ? deckProblems(deck, pool) : []), [pool, deck])
  const resetKey = JSON.stringify(filters)

  // The split between the collection and the deck's piles, dragged.
  const center = useRef<HTMLDivElement>(null)
  const drag = (e: PointerEvent<HTMLDivElement>) => {
    e.preventDefault()
    const box = center.current
    if (!box) return
    const bottom = box.getBoundingClientRect().bottom
    const movePointer = (m: globalThis.PointerEvent) => setView((v) => ({ ...v, piles: Math.round(Math.max(120, Math.min(box.clientHeight - 150, bottom - m.clientY))) }))
    const up = () => {
      window.removeEventListener('pointermove', movePointer)
      window.removeEventListener('pointerup', up)
    }
    window.addEventListener('pointermove', movePointer)
    window.addEventListener('pointerup', up)
  }

  if (poolError) return <div className="builder loading">{poolError}<button onClick={onExit}>Back</button></div>
  if (!pool) return <div className="builder loading">Loading every card the engine can run…</div>

  return (
    <div className="builder">
      <div className="builder-top">
        <button onClick={() => { if (leaveDeck()) onExit() }} title="Back to the duel setup">← Duel</button>
        <input className="deck-name" value={deck.name} onChange={(e) => setDraft((d) => ({ ...d, deck: { ...d.deck, name: e.target.value } }))} aria-label="Deck name" />
        <span className={`save-state ${dirty ? 'dirty' : ''}`}>{dirty ? '● unsaved' : 'saved'}</span>
        <button className="primary" disabled={busy} onClick={() => void save()} title="Save (Ctrl+S)">Save</button>
        <select value={deck.id ?? ''} onChange={(e) => openDeck(e.target.value)} title="Open a saved deck">
          <option value="">Open a deck…</option>
          {decks.map((d) => <option key={d.id} value={d.id}>{d.name} · {d.mainCount}{d.sideboardCount ? ` + ${d.sideboardCount}` : ''}{d.problems.length ? ' ⚠' : ''}</option>)}
        </select>
        <button onClick={newDeck}>New</button>
        <button onClick={() => setImporting(true)}>Import…</button>
        <button onClick={() => void exportDeck()} disabled={deck.main.length + deck.sideboard.length === 0}>Export</button>
        <button onClick={undoOnce} disabled={undo.length === 0} title="Undo (Ctrl+Z)">↶</button>
        <button onClick={redoOnce} disabled={redo.length === 0} title="Redo (Ctrl+Y)">↷</button>
        <button onClick={() => void removeDeck()} disabled={!deck.id}>Delete</button>
        <span className="spacer" />
        <label className="zoom" title="Card size">🔍 <input type="range" min={90} max={260} value={view.tile} onChange={(e) => setView((v) => ({ ...v, tile: Number(e.target.value) }))} /></label>
      </div>
      <div className="builder-body">
        <FilterPanel pool={pool} filters={filters} onChange={(f) => setView((v) => ({ ...v, filters: f }))} shown={shown.length} />
        <div className="builder-center" ref={center} style={{ gridTemplateRows: `1fr 6px ${view.piles}px` }}>
          <CollectionGrid cards={shown} deck={deck} width={view.tile} resetKey={resetKey} onAdd={(c, side) => addCard(c, side ? 'sideboard' : 'main')} onRemove={(c) => removeCard(c.name, 'main')} onHover={setHover} />
          <div className="splitter" onPointerDown={drag} title="Drag to resize" />
          <DeckPiles deck={deck} pool={pool} width={view.pile} onRemove={removeCard} onAddCopy={addCard} onMove={moveCard} onHover={setHover} />
        </div>
        <div className="builder-right">
          <Preview card={hover} pool={pool} />
          <DeckListPanel deck={deck} pool={pool} problems={problems} onAdd={addCard} onRemove={removeCard} onMove={moveCard} onHover={setHover} />
        </div>
      </div>
      {importing ? <ImportDialog onImport={importDeck} onClose={() => setImporting(false)} /> : null}
      {toast ? <div className={`toast ${toast.bad ? 'error' : 'note'}`} onClick={() => setToast(null)}>{toast.text}</div> : null}
    </div>
  )
}

/** The card under the pointer, large, with where it was printed and how many a deck may hold. */
function Preview({ card, pool }: { card: PoolCard | null; pool: { setsByCode: Map<string, { name: string }> } }) {
  const [last, setLast] = useState<PoolCard | null>(null)
  useEffect(() => { if (card) setLast(card) }, [card])
  const shown = card ?? last
  const [failed, setFailed] = useState<string | null>(null)
  if (!shown) return <div className="builder-preview empty"><span className="hint">Point at a card to see it here.</span></div>
  const sets = shown.sets.length
  return (
    <div className="builder-preview">
      {shown.scan && failed !== shown.scan
        ? <img src={`/assets/${shown.scan}`} alt={shown.name} onError={() => setFailed(shown.scan)} />
        : <Card cardName={shown.name} width={260} />}
      <div className="hint preview-facts">
        {shown.rarity} · {pool.setsByCode.get(shown.set)?.name ?? shown.set.toUpperCase()}{sets > 1 ? ` (+${sets - 1} more set${sets > 2 ? 's' : ''})` : ''} · {shown.limit == null ? 'any number per deck' : `up to ${shown.limit} per deck`}
      </div>
    </div>
  )
}
