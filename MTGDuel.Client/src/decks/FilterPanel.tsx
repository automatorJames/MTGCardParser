import { useMemo, useRef } from 'react'
import { ManaSymbol } from '../duel/components/Symbols'
import { COLOR_NAMES, COLORS, MANA_VALUES, NO_FILTERS, RARITIES, SUPERTYPES, TYPES, isFiltered, type ColorMode, type Filters, type SortKey } from './filters'
import type { Pool, PoolCard } from './pool'
import { SetPicker } from './SetPicker'

interface FilterPanelProps {
  pool: Pool
  filters: Filters
  onChange: (f: Filters) => void
  shown: number
  /** Whether the player has cards of their own to keep to. */
  owns?: boolean
  /** The player's own cards, while the list keeps to those: only what one of them is can be chosen then. */
  own?: PoolCard[]
  /** The sets their copies are from. */
  ownSets?: string[]
  /** One more thing to keep to (BuilderGame.only). */
  only?: { label: string; title?: string }
}

const toggle = <T,>(list: T[], value: T) => (list.includes(value) ? list.filter((x) => x !== value) : [...list, value])

const COLOR_MODES: { mode: ColorMode; label: string; help: string }[] = [
  { mode: 'any', label: 'Any of', help: 'Cards with at least one of the chosen colors' },
  { mode: 'all', label: 'All of', help: 'Cards with every chosen color (and maybe others)' },
  { mode: 'exact', label: 'Exactly', help: 'Cards of exactly the chosen colors' },
  { mode: 'within', label: 'Only', help: 'Cards using no colors but the chosen ones' },
]

const SORTS: { key: SortKey; label: string }[] = [
  { key: 'name', label: 'Name' },
  { key: 'manaValue', label: 'Mana value' },
  { key: 'color', label: 'Color' },
  { key: 'rarity', label: 'Rarity' },
  { key: 'newest', label: 'Newest first' },
  { key: 'oldest', label: 'Oldest first' },
]

/** Search and filters for the collection: name (as you type), colors, types, rarity, mana value, set; and the order. */
export function FilterPanel({ pool, filters, onChange, shown, owns, own, ownSets, only }: FilterPanelProps) {
  const set = (patch: Partial<Filters>) => onChange({ ...filters, ...patch })
  const search = useRef<HTMLInputElement>(null)
  const kinds = useMemo(() => own && new Set(own.flatMap((c) => [...c.types, c.rarity])), [own])
  // One that is chosen stays, or it couldn't be taken off.
  const has = <T extends string>(all: readonly T[], chosen: readonly string[]) => (kinds ? all.filter((x) => kinds.has(x) || chosen.includes(x)) : all)
  return (
    <div className="filters">
      <input
        ref={search}
        className="filter-search"
        type="search"
        placeholder="Search card names"
        value={filters.text}
        autoFocus
        onChange={(e) => set({ text: e.target.value })}
        onKeyDown={(e) => { if (e.key === 'Escape') set({ text: '' }) }}
      />
      <div className="filter-count">{shown.toLocaleString()} of {(own ?? pool.cards).length.toLocaleString()} cards
        {isFiltered(filters) ? <button className="link" onClick={() => { onChange({ ...NO_FILTERS, sort: filters.sort, mine: filters.mine, only: filters.only }); search.current?.focus() }}>Clear</button> : null}
      </div>

      {owns ? <label className="only-mine"><input type="checkbox" checked={!!filters.mine} onChange={(e) => set({ mine: e.target.checked })} /> Only my cards</label> : null}
      {only ? <label className="only-mine" title={only.title}><input type="checkbox" checked={!!filters.only} onChange={(e) => set({ only: e.target.checked })} /> {only.label}</label> : null}

      <section>
        <h3>Color</h3>
        <div className="chips">
          {COLORS.map((c) => (
            <button key={c} className={`chip color-chip ${filters.colors.includes(c) ? 'on' : ''}`} title={COLOR_NAMES[c]} onClick={() => set({ colors: toggle(filters.colors, c) })}>
              <ManaSymbol symbol={`{${c}}`} />
            </button>
          ))}
        </div>
        <div className="chips small">
          {COLOR_MODES.map((m) => (
            <button key={m.mode} className={`chip ${filters.colorMode === m.mode ? 'on' : ''}`} title={m.help} onClick={() => set({ colorMode: m.mode })}>{m.label}</button>
          ))}
        </div>
      </section>

      <section>
        <h3>Type</h3>
        <div className="chips">
          {has(TYPES, filters.types).map((t) => <button key={t} className={`chip ${filters.types.includes(t) ? 'on' : ''}`} onClick={() => set({ types: toggle(filters.types, t) })}>{t}</button>)}
        </div>
        <div className="chips small">
          {has(SUPERTYPES, filters.supertypes).map((t) => <button key={t} className={`chip ${filters.supertypes.includes(t) ? 'on' : ''}`} onClick={() => set({ supertypes: toggle(filters.supertypes, t) })}>{t}</button>)}
        </div>
      </section>

      <section>
        <h3>Rarity</h3>
        <div className="chips">
          {has(RARITIES, filters.rarities).map((r) => (
            <button key={r} className={`chip rarity-chip rarity-${r} ${filters.rarities.includes(r) ? 'on' : ''}`} onClick={() => set({ rarities: toggle(filters.rarities, r) })}>{r[0].toUpperCase() + r.slice(1)}</button>
          ))}
        </div>
      </section>

      <section>
        <h3>Mana value</h3>
        <div className="chips">
          {MANA_VALUES.map((n) => (
            <button key={n} className={`chip mv-chip ${filters.manaValues.includes(n) ? 'on' : ''}`} onClick={() => set({ manaValues: toggle(filters.manaValues, n) })}>{n === 7 ? '7+' : n}</button>
          ))}
        </div>
      </section>

      <section>
        <h3>Set</h3>
        <SetPicker pool={pool} only={own && ownSets} value={filters.sets} onChange={(sets) => set({ sets })} />
      </section>

      <section>
        <h3>Sort by</h3>
        <select value={filters.sort} onChange={(e) => set({ sort: e.target.value as SortKey })}>
          {SORTS.map((s) => <option key={s.key} value={s.key}>{s.label}</option>)}
        </select>
      </section>
    </div>
  )
}
