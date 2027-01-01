import { useCallback, useEffect, useMemo, useRef, useState, type PointerEvent, type ReactNode, useContext } from 'react'
import { Card } from '../duel/components/Card'
import { deleteDeck, getDeck, listDecks, saveDeck, savedShowBotDecks } from './api'
import { CardFace } from './CardImage'
import { CollectionGrid } from './CollectionGrid'
import { DeckListPanel, landsHint } from './DeckListPanel'
import { DeckPiles } from './DeckPiles'
import { FilterPanel } from './FilterPanel'
import { ImportDialog } from './ImportDialog'
import { add, applyBatch, copies, emptyDeck, hold, merge, move, planLands, printingIn, problems as deckProblems, remove, sameCards, setPrinting, toText, withLandArt, type Batch, type Board, type Deck, type DeckEntry, type Pick } from './deck'
import { applyFilters, NO_FILTERS, upgradeFilters, type Filters } from './filters'
import { usePool, type PoolCard } from './pool'
import { PrintingPicker } from './PrintingPicker'
import { printingFor, printingLabel, printingUrl, usePrintings } from './printings'
import { useAsk } from '../ask'
import './decks.css'

/** A larger game the builder is opened in, where the player has cards of their own and decks kept with them. */
export interface BuilderGame {
  /** Sets this game's draft and view apart from any other's in the browser. */
  key: string
  back: string
  /** How many of a card the player has; infinitely many of those that are free. */
  owned: (name: string) => number
  /** The codes of the sets their copies are from. */
  sets?: string[]
  decks: {
    list: () => Promise<{ id: string; name: string; mainCount: number; sideboardCount: number; problems: string[] }[]>
    get: (id: string) => Promise<{ deck: Deck; problems: string[] }>
    save: (deck: Deck) => Promise<{ deck: Deck; problems: string[] }>
    remove: (id: string) => Promise<void>
  }
  /** What else there is to do with the deck, beside its name. */
  tools?: (deck: Deck, dirty: boolean) => ReactNode
  /** Which decks there are to open, in place of the plain list of their names. */
  picker?: (decks: { id: string; name: string }[], open: Deck, onOpen: (id: string) => void) => ReactNode
  /** What the game has to say of the deck as it stands, after its name; and of a card in it, on its line in the list. */
  verdict?: (deck: Deck) => ReactNode
  remark?: (name: string, deck: Deck) => ReactNode
  /** One more thing to keep the collection to, by which cards pass it. */
  only?: { label: string; title?: string; passes: (name: string) => boolean }
  /** What else there is to know about a card, under it. */
  about?: (card: PoolCard) => ReactNode
  /** A card of which one copy has to stay in this deck as it is now, and why; null for none. */
  fixed?: (deck: Deck) => Fixed | null
}
/** The label is what it is marked with, in a word. */
export interface Fixed { name: string; label: string; why: string }

const SERVER: BuilderGame['decks'] = { list: () => listDecks(savedShowBotDecks()), get: getDeck, save: saveDeck, remove: deleteDeck }

interface DeckBuilderProps {
  game?: BuilderGame
  /** The saved deck to open (from the address: #/decks/<id>); none for the draft or a new deck. */
  deckId?: string
  onOpen: (id: string | null) => void
  onExit: () => void
}

const DRAFT_KEY = 'mtgduel.deckDraft'
const VIEW_KEY = 'mtgduel.deckBuilderView'

interface Draft { deck: Deck; saved: Deck | null }
interface ViewSettings { filters: Filters; tile: number; pile: number; piles: number }
/** A point in the builder's history: the deck and the filters, both undone and redone together. */
interface Snapshot { deck: Deck; filters: Filters }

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
export function DeckBuilder({ deckId, onOpen, onExit, game }: DeckBuilderProps) {
  const kept = game?.decks ?? SERVER, DRAFT = DRAFT_KEY + (game ? `.${game.key}` : ''), VIEW = VIEW_KEY + (game ? `.${game.key}` : '')
  const { pool, error: poolError } = usePool()
  const [draft, setDraft] = useState<Draft>(() => stored<Draft>(DRAFT, { deck: emptyDeck(), saved: null }))
  const deck = draft.deck
  // The history lives in a ref so steps quicker than renders (a held Ctrl+Z) each see the one before; the counts
  // are state so the buttons follow.
  const history = useRef<{ undo: Snapshot[]; redo: Snapshot[] }>({ undo: [], redo: [] })
  const [steps, setSteps] = useState({ undo: 0, redo: 0 })
  const setHistory = useCallback((undo: Snapshot[], redo: Snapshot[]) => {
    history.current = { undo, redo }
    setSteps({ undo: undo.length, redo: redo.length })
  }, [])
  const [view, setView] = useState<ViewSettings>(() => {
    const v = stored<ViewSettings>(VIEW, { filters: { ...NO_FILTERS, mine: !!game }, tile: 150, pile: 110, piles: 300 })
    return { ...v, filters: upgradeFilters(v.filters) }
  })
  const [hover, setHoverState] = useState<{ card: PoolCard; printing: string | null } | null>(null)
  const setHover = useCallback((card: PoolCard | null, printing?: string | null) => setHoverState(card ? { card, printing: printing ?? null } : null), [])
  const printings = usePrintings(!game)
  // The card whose art is being chosen.
  const [picking, setPicking] = useState<string | null>(null)
  const [decks, setDecks] = useState<Awaited<ReturnType<BuilderGame['decks']['list']>>>([])
  const [importing, setImporting] = useState(false)
  const { ask, asking } = useAsk()
  const [busy, setBusy] = useState(false)
  const [toast, setToast] = useState<{ text: string; bad?: boolean } | null>(null)

  const dirty = !draft.saved || !sameCards(deck, draft.saved)
  const filters = view.filters

  useEffect(() => { localStorage.setItem(DRAFT, JSON.stringify(draft)) }, [DRAFT, draft])
  useEffect(() => { localStorage.setItem(VIEW, JSON.stringify(view)) }, [VIEW, view])
  // (Nobody is asked before the page closes: the draft is kept in the browser at every step, and is there again afterwards.)

  const flash = useCallback((text: string, bad = false) => {
    setToast({ text, bad })
    window.setTimeout(() => setToast((t) => (t?.text === text ? null : t)), bad ? 4000 : 2000)
  }, [])

  const refreshDecks = useCallback(() => kept.list().then(setDecks).catch(() => {}), [kept])
  useEffect(() => { void refreshDecks() }, [refreshDecks])

  // The deck in the address: opened from the server unless it's the one being edited.
  useEffect(() => {
    if (!deckId || deckId === deck.id) return
    kept.get(deckId)
      .then(({ deck: loaded }) => { setDraft({ deck: loaded, saved: loaded }); setHistory([], []) })
      .catch((e) => flash(`Couldn't open ${deckId}: ${e}`, true))
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [deckId])

  // In a game decks change elsewhere too: a draft with nothing in it to be saved, or of a deck that isn't what it was, gives way to the deck as it is now.
  useEffect(() => {
    if (!game || !deck.id || (deckId && deckId !== deck.id)) return
    const { deck: mine, saved } = draft
    kept.get(deck.id).then(({ deck: now }) => {
      const going = !!saved && sameCards(saved, now) && !sameCards(mine, saved) && !(game.fixed?.(now) && !game.fixed(mine))
      if (latest.current.deck !== mine || going) return
      setDraft({ deck: now, saved: now }); setHistory([], [])
    }).catch(() => {})
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  // The deck and filters as of the last change, ahead of the render: clicks faster than renders each see the one before.
  const latest = useRef<Snapshot>({ deck, filters })
  latest.current = { deck, filters }
  // Whether the last step in the history was typing in the search box: a run of keystrokes is one step.
  const typing = useRef(false)

  const remember = useCallback((before: Snapshot) => {
    setHistory([...history.current.undo.slice(-199), before], [])
  }, [setHistory])

  /** A change to the deck, undoable; a change that returns null is refused (with why, when given). */
  const edit = useCallback((change: (d: Deck) => Deck | null, refused?: string) => {
    const before = latest.current
    const changed = change(before.deck)
    if (!changed) {
      if (refused) flash(refused, true)
      return
    }
    const held = game?.fixed?.(before.deck), next = held ? hold(before.deck, changed, held.name) : changed
    if (held && next !== changed) flash(`${held.name}: ${held.why}`, true)
    if (next === before.deck) return
    latest.current = { ...before, deck: next }
    typing.current = false
    remember(before)
    setDraft((d) => ({ ...d, deck: next }))
  }, [flash, game, remember])

  /** A change to the search, filters or order, undoable like a deck edit; keystrokes in a row are one step. */
  const setFilters = useCallback((next: Filters) => {
    const before = latest.current
    const textOnly = JSON.stringify({ ...next, text: '' }) === JSON.stringify({ ...before.filters, text: '' })
    if (textOnly && next.text === before.filters.text) return
    if (!(textOnly && typing.current)) remember(before)
    typing.current = textOnly
    latest.current = { ...before, filters: next }
    setView((v) => ({ ...v, filters: next }))
  }, [remember])

  const restore = useCallback((was: Snapshot) => {
    const now = latest.current.deck, held = game?.fixed?.(now), to = held ? { ...was, deck: hold(now, was.deck, held.name) } : was
    latest.current = to
    typing.current = false
    setDraft((d) => ({ ...d, deck: to.deck }))
    setView((v) => ({ ...v, filters: to.filters }))
  }, [game])

  // Keeping to one's own cards, a deck can't take more of one than there are; otherwise it may be planned for.
  const mine = game && filters.mine ? game.owned : undefined
  const addCard = useCallback((card: PoolCard, board: Board, printing?: string) => {
    if (mine && copies(latest.current.deck, card.name) >= mine(card.name)) flash(`${card.name}: you have ${mine(card.name)}`, true)
    else edit((d) => add(d, card, board, 1, printing), `${card.name}: a deck may hold ${card.limit}`)
  }, [edit, flash, mine])
  const removeCard = useCallback((name: string, board: Board) => edit((d) => remove(d, name, board)), [edit])
  const moveCard = useCallback((name: string, from: Board) => edit((d) => move(d, name, from)), [edit])
  /** Cards picked together (the lasso), changed in one step: one undo takes it all back. */
  const batchCards = useCallback((kind: Batch, picks: Pick[]) => {
    if (!pool) return
    let refused: string[] = []
    edit((d) => {
      const done = applyBatch(d, kind, picks, pool)
      refused = done.refused
      return done.deck
    })
    if (refused.length) flash(`A deck may hold no more of: ${[...new Set(refused)].join(', ')}`, true)
  }, [edit, pool, flash])

  const undoOnce = useCallback(() => {
    const { undo, redo } = history.current
    if (undo.length === 0) return
    setHistory(undo.slice(0, -1), [...redo, latest.current])
    restore(undo[undo.length - 1])
  }, [restore, setHistory])
  const redoOnce = useCallback(() => {
    const { undo, redo } = history.current
    if (redo.length === 0) return
    setHistory([...undo, latest.current], redo.slice(0, -1))
    restore(redo[redo.length - 1])
  }, [restore, setHistory])

  const save = useCallback(async () => {
    if (busy) return
    setBusy(true)
    try {
      const { deck: saved, problems } = await kept.save(deck)
      setDraft({ deck: saved, saved })
      flash(problems.length ? `Saved ${saved.name} (not playable yet: ${problems.length} problem${problems.length > 1 ? 's' : ''})` : `Saved ${saved.name}`)
      void refreshDecks()
      if (saved.id !== deckId) onOpen(saved.id)
    } catch (e) {
      flash(e instanceof Error ? e.message : String(e), true)
    } finally {
      setBusy(false)
    }
  }, [busy, deck, deckId, flash, kept, onOpen, refreshDecks])

  const leaveDeck = async () => !dirty || deck.main.length + deck.sideboard.length === 0 || await ask({ title: `Leave ${deck.name}?`, text: 'What you have changed in it since it was last saved is lost.', yes: 'Leave it', no: 'Stay', grave: true })

  // In a game a changed deck that can be played is kept as one walks off with it; only one that can't be is asked about.
  const leaveBuilder = async () => {
    if (game && dirty && problems.length === 0) {
      try { const { deck: saved } = await kept.save(deck); localStorage.setItem(DRAFT, JSON.stringify({ deck: saved, saved })) } catch (e) { flash(e instanceof Error ? e.message : String(e), true); return }
      onExit()
    } else if (await leaveDeck()) onExit()
  }

  const newDeck = async () => {
    if (!await leaveDeck()) return
    setDraft({ deck: emptyDeck(), saved: null })
    setHistory([], [])
    onOpen(null)
  }

  const openDeck = async (id: string) => {
    if (!id || id === deck.id || !await leaveDeck()) return
    onOpen(id)
  }

  const removeDeck = async () => {
    if (!deck.id || !await ask({ title: `Delete ${deck.name}?`, text: "This can't be undone.", yes: 'Delete it', no: 'Keep it', grave: true })) return
    try {
      await kept.remove(deck.id)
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
      // The search boxes' edits are in the builder's history, so Ctrl+Z there undoes them with everything else; the
      // deck's name and the import text keep the browser's own undo.
      const own = e.target instanceof HTMLTextAreaElement || (e.target instanceof HTMLInputElement && e.target.classList.contains('deck-name'))
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's') { e.preventDefault(); void save() }
      else if (!own && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') { e.preventDefault(); if (e.shiftKey) redoOnce(); else undoOnce() }
      else if (!own && (e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'y') { e.preventDefault(); redoOnce() }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [save, undoOnce, redoOnce])

  const shown = useMemo(() => (pool ? applyFilters(pool, filters, game && ((name) => game.owned(name) > 0), game?.only?.passes) : []), [pool, filters, game])
  // With sets chosen, each card shows its newest printing among them: a deck built from one set looks like that set.
  const printingOf = useCallback((card: PoolCard) => (filters.sets.length > 0 ? printingFor(printings?.get(card.name), filters.sets) : undefined), [filters.sets, printings])
  // What there is to filter by among the player's own cards, and how many those are.
  const own = useMemo(() => (pool && game && filters.mine ? pool.cards.filter((c) => game.owned(c.name) > 0) : undefined), [pool, game, filters.mine])
  const problems = useMemo(() => (pool ? deckProblems(deck, pool, game?.owned) : []), [pool, deck, game])
  const lands = useMemo(() => (pool ? planLands(deck, pool) : ''), [pool, deck])
  /** The basic lands the deck should have as it is now, in place of those it has. */
  const updateLands = () => edit((d) => {
    const plan = pool && planLands(d, pool)
    if (!plan || typeof plan === 'string') return null
    // With sets filtered for, the basics come in the newest of those sets' art (an older one where it has none).
    return { ...d, main: withLandArt(plan, d, (name) => (filters.sets.length > 0 ? printingFor(printings?.get(name), filters.sets) : undefined)) }
  })
  const fixed = game?.fixed?.(deck) ?? undefined
  const exportBlocked = problems.length > 0 ? `Can't export yet:\n${problems.map((p) => `• ${p}`).join('\n')}` : null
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
      {asking}
      <div className="builder-top">
        <button disabled={busy} onClick={() => void leaveBuilder()} title={game ? undefined : 'Back to the duel setup'}>← {game?.back ?? 'Duel'}</button>
        <input className="deck-name" value={deck.name} onChange={(e) => setDraft((d) => ({ ...d, deck: { ...d.deck, name: e.target.value } }))} aria-label="Deck name" />
        <span className={`save-state ${dirty ? 'dirty' : ''}`}>{dirty ? '● unsaved' : 'saved'}</span>
        <button className="primary" disabled={busy} onClick={() => void save()} title="Save (Ctrl+S)">Save</button>
        {game?.picker ? game.picker(decks, deck, (id) => void openDeck(id)) : <select value={deck.id ?? ''} onChange={(e) => void openDeck(e.target.value)} title="Open a saved deck">
          <option value="">Open a deck</option>
          {/* The decks the setup screen lists (the bot playtests' too only when it shows them), and the one open. */}
          {deck.id && !decks.some((d) => d.id === deck.id) ? <option value={deck.id}>{deck.name}</option> : null}
          {decks.map((d) => <option key={d.id} value={d.id}>{d.name} · {d.mainCount}{d.sideboardCount ? ` + ${d.sideboardCount}` : ''}{d.problems.length ? ' ⚠' : ''}</option>)}
        </select>}
        <button onClick={() => void newDeck()}>New</button>
        <button onClick={() => setImporting(true)} title="Add cards from a pasted list">Import</button>
        {/* The tooltip sits on a wrapper: a disabled button doesn't get the pointer in every browser. */}
        <span className="tip-wrap" title={exportBlocked ?? 'Copy the list to the clipboard and download it as text'}>
          <button onClick={() => void exportDeck()} disabled={exportBlocked != null}>Export</button>
        </span>
        <button onClick={undoOnce} disabled={steps.undo === 0} title="Undo (Ctrl+Z): cards, filters and search">↶</button>
        <button onClick={redoOnce} disabled={steps.redo === 0} title="Redo (Ctrl+Y)">↷</button>
        <button onClick={() => void removeDeck()} disabled={!deck.id || !!fixed} title={fixed ? `${fixed.name}: ${fixed.why}` : undefined}>Delete</button>
        {game?.tools?.(deck, dirty)}
        {game?.verdict?.(deck)}
        <span className="spacer" />
        <label className="zoom" title="Card size">🔍 <input type="range" min={90} max={260} value={view.tile} onChange={(e) => setView((v) => ({ ...v, tile: Number(e.target.value) }))} /></label>
      </div>
      <div className="builder-body">
        <FilterPanel pool={pool} filters={filters} onChange={setFilters} shown={shown.length} owns={!!game} own={own} ownSets={game?.sets} only={game?.only} />
        <div className="builder-center" ref={center} style={{ gridTemplateRows: `1fr 6px ${view.piles}px` }}>
          <CollectionGrid cards={shown} deck={deck} width={view.tile} resetKey={resetKey} printingOf={printingOf} onAdd={(c, side, printing) => addCard(c, side ? 'sideboard' : 'main', printing)} onRemove={(c) => removeCard(c.name, 'main')} onHover={setHover} owned={game?.owned} />
          <div className="splitter" onPointerDown={drag} title="Drag to resize" />
          <DeckPiles deck={deck} pool={pool} fixed={fixed} width={view.pile} onRemove={removeCard} onAddCopy={addCard} onMove={moveCard} onBatch={batchCards} onHover={setHover} onLands={typeof lands === 'string' ? undefined : updateLands} landsHint={landsHint(lands)} />
        </div>
        <div className="builder-right">
          <Preview shown={hover} pool={pool} about={game?.about} />
          <DeckListPanel deck={deck} pool={pool} fixed={fixed} remark={game?.remark} lands={lands} problems={problems}
            onLands={updateLands}
            onPickArt={game ? undefined : setPicking}
            onAdd={addCard} onRemove={removeCard} onMove={moveCard} onHover={setHover} />
        </div>
      </div>
      {picking && pool.byName.get(picking) ? (
        <PrintingPicker card={pool.byName.get(picking)!} pool={pool} printings={printings?.get(picking) ?? []} current={printingIn(deck, picking)}
          onPick={(p) => { edit((d) => setPrinting(d, picking, p)); setPicking(null) }} onClose={() => setPicking(null)} />
      ) : null}
      {importing ? <ImportDialog onImport={importDeck} onClose={() => setImporting(false)} /> : null}
      {toast ? <div className={`toast ${toast.bad ? 'error' : 'note'}`} onClick={() => setToast(null)}>{toast.text}</div> : null}
    </div>
  )
}

/** The card under the pointer, large, in the printing it's shown in, with that set and how many a deck may hold. */
function Preview({ shown: now, pool, about }: { shown: { card: PoolCard; printing: string | null } | null; pool: { setsByCode: Map<string, { name: string }> }; about?: BuilderGame['about'] }) {
  const Face = useContext(CardFace)
  const [last, setLast] = useState<{ card: PoolCard; printing: string | null } | null>(null)
  useEffect(() => { if (now) setLast(now) }, [now])
  const shown = now ?? last
  const [failed, setFailed] = useState<string | null>(null)
  if (!shown) return <div className="builder-preview empty"><span className="hint">Point at a card to see it here. A click puts it in the deck, and a click on one below takes it out.</span></div>
  const { card, printing } = shown
  const chosen = printing ? printingUrl(printing, 'scan') : null
  const fallback = card.scan ? `/assets/${card.scan}` : null
  const src = chosen && failed !== chosen ? chosen : fallback && failed !== fallback ? fallback : null
  const setCode = printing ? printing.slice(0, printing.indexOf(':')) : card.set
  const sets = card.sets.length
  return (
    <div className="builder-preview">
      {Face ? <Face card={card} width={330} /> : src ? <img src={src} alt={card.name} onError={() => setFailed(src)} /> : <Card cardName={card.name} width={400} />}
      <div className="hint preview-facts">
        {card.rarity} · {pool.setsByCode.get(setCode)?.name ?? setCode.toUpperCase()}{printing ? ` ${printingLabel(printing).split(' ')[1]}` : ''}{sets > 1 ? ` (${sets} sets)` : ''} · {card.limit == null ? 'any number per deck' : `up to ${card.limit} per deck`}
        {about ? <div>{about(card)}</div> : null}
      </div>
    </div>
  )
}
