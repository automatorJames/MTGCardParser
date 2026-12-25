import { useEffect, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react'
import { fold, type Pool, type PoolSet } from './pool'

interface SetPickerProps {
  pool: Pool
  /** The codes there are to choose from, if not all. */
  only?: string[]
  /** The chosen set codes. */
  value: string[]
  onChange: (codes: string[]) => void
}

/** How wide the box grows while it's open, to fit the table of sets. */
const OPEN_WIDTH = 640

/** "draft_innovation" → "Draft innovation". */
function setTypeLabel(type: string) {
  const words = (type || '').replace(/_/g, ' ').trim()
  return words ? words[0].toUpperCase() + words.slice(1) : ''
}

/** What a set is found by: its name, code, year and type, folded like card names. */
const setKey = (s: PoolSet) => ` ${fold([s.name, s.code, s.released.slice(0, 4), setTypeLabel(s.type)].join(' '))} `

/**
 * Choosing sets: the chosen ones as chips (their codes), more added by searching. Open, the box widens over the
 * collection into a table of sets, newest first: year, name, code, cards the engine can run, type. Arrows and Enter
 * choose, Backspace in the empty search takes off the last chip, Escape closes.
 */
export function SetPicker({ pool, only, value, onChange }: SetPickerProps) {
  const [open, setOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [active, setActive] = useState(0)
  const [place, setPlace] = useState<{ top: number; left: number; maxHeight: number } | null>(null)
  const field = useRef<HTMLDivElement>(null)
  const panel = useRef<HTMLDivElement>(null)
  const list = useRef<HTMLDivElement>(null)

  const sets = useMemo(() => {
    const shown = pool.sets.filter((s) => (only ? only.includes(s.code) : s.cards > 0))
    shown.sort((a, b) => (a.released < b.released ? 1 : a.released > b.released ? -1 : a.name.localeCompare(b.name)))
    return shown.map((s) => ({ set: s, key: setKey(s) }))
  }, [pool, only])

  const matches = useMemo(() => {
    const words = fold(query).split(' ').filter(Boolean)
    return words.length === 0 ? sets.map((x) => x.set) : sets.filter((x) => words.every((w) => x.key.includes(' ' + w))).map((x) => x.set)
  }, [sets, query])

  const chosen = new Set(value)
  const toggle = (code: string) => onChange(chosen.has(code) ? value.filter((x) => x !== code) : [...value, code])
  const close = () => { setOpen(false); setQuery(''); setActive(0) }

  // Open, the panel sits over the field (fixed, so the filter column's scrolling doesn't clip it).
  useLayoutEffect(() => {
    if (!open) return
    const place = () => {
      const r = field.current?.getBoundingClientRect()
      if (!r) return
      const left = Math.max(4, Math.min(r.left, window.innerWidth - OPEN_WIDTH - 4))
      setPlace({ top: r.top, left, maxHeight: window.innerHeight - r.top - 8 })
    }
    place()
    window.addEventListener('resize', place)
    return () => window.removeEventListener('resize', place)
  }, [open])

  useEffect(() => {
    if (!open) return
    const outside = (e: MouseEvent) => { if (!panel.current?.contains(e.target as Node)) close() }
    document.addEventListener('mousedown', outside)
    return () => document.removeEventListener('mousedown', outside)
  }, [open])

  useEffect(() => {
    list.current?.querySelector('.set-row.active')?.scrollIntoView({ block: 'nearest' })
  }, [active, open])

  const onKey = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') { e.preventDefault(); setActive((a) => Math.min(matches.length - 1, a + 1)) }
    else if (e.key === 'ArrowUp') { e.preventDefault(); setActive((a) => Math.max(0, a - 1)) }
    else if (e.key === 'PageDown') { e.preventDefault(); setActive((a) => Math.min(matches.length - 1, a + 12)) }
    else if (e.key === 'PageUp') { e.preventDefault(); setActive((a) => Math.max(0, a - 12)) }
    else if (e.key === 'Enter') {
      e.preventDefault()
      const pick = matches[active]
      if (pick) { toggle(pick.code); setQuery(''); setActive(0) }
    } else if (e.key === 'Backspace' && query === '' && value.length > 0) onChange(value.slice(0, -1))
    else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); close() }
    else if (e.key === 'Tab') close()
  }

  const chips = (
    <>
      {value.map((code) => {
        const s = pool.setsByCode.get(code)
        return (
          <span key={code} className="set-chip" title={s ? `${s.name} (${s.released.slice(0, 4)})` : code}>
            {code.toUpperCase()}
            <button type="button" aria-label={`Remove ${s?.name ?? code}`} onMouseDown={(e) => e.preventDefault()} onClick={(e) => { e.stopPropagation(); toggle(code) }}>×</button>
          </span>
        )
      })}
    </>
  )

  return (
    <>
      <div ref={field} className="set-field" onClick={() => setOpen(true)} style={open ? { visibility: 'hidden' } : undefined}>
        {chips}
        <input readOnly tabIndex={0} className="set-input" placeholder={value.length ? '' : 'Any set'} onFocus={() => setOpen(true)} aria-label="Sets" />
      </div>
      {open && place ? (
        <div ref={panel} className="set-panel" style={{ top: place.top, left: place.left, width: OPEN_WIDTH, maxHeight: place.maxHeight }}>
          <div className="set-field open">
            {chips}
            <input autoFocus className="set-input" placeholder="Search sets by name, code, year or type" value={query}
              onChange={(e) => { setQuery(e.target.value); setActive(0) }} onKeyDown={onKey} aria-label="Search sets" />
          </div>
          <div ref={list} className="set-list" role="listbox" aria-multiselectable>
            {matches.map((s, i) => (
              <div key={s.code} role="option" aria-selected={chosen.has(s.code)}
                className={`set-row${i === active ? ' active' : ''}${chosen.has(s.code) ? ' chosen' : ''}`}
                onMouseEnter={() => setActive(i)} onMouseDown={(e) => e.preventDefault()} onClick={() => toggle(s.code)}>
                <span className="set-year">{s.released.slice(0, 4)}</span>
                <span className="set-name">{chosen.has(s.code) ? '✓ ' : ''}{s.name}</span>
                <span className="set-code">{s.code.toUpperCase()}</span>
                <span className="set-cards">{s.cards.toLocaleString()}</span>
                <span className="set-type">{setTypeLabel(s.type)}</span>
              </div>
            ))}
            {matches.length === 0 ? <div className="set-none">No set matches “{query}”</div> : null}
          </div>
        </div>
      ) : null}
    </>
  )
}
