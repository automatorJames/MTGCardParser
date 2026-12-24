import { useMemo, useState } from 'react'
import type { DeckSummary } from '../decks/api'
import { deleteGroup, matches, saveGroup, type DeckGroup } from '../decks/groups'

/**
 * Making or changing a deck group: a filter narrows the list, a click puts a deck in or takes it out, and the two buttons do
 * that for every deck shown. `group`: the one to change, or null for a new one.
 */
export function GroupEditor({ group, decks, onSaved, onDeleted, onClose }: { group: DeckGroup | null; decks: DeckSummary[]; onSaved: (g: DeckGroup) => void; onDeleted: (id: string) => void; onClose: () => void }) {
  const [name, setName] = useState(group?.name ?? '')
  const [filter, setFilter] = useState('')
  const [only, setOnly] = useState(false)
  const [chosen, setChosen] = useState<Set<string>>(() => new Set(group?.deckIds ?? []))
  const [error, setError] = useState<string | null>(null)
  const [sure, setSure] = useState(false)

  const byName = useMemo(() => [...decks].sort((a, b) => a.name.localeCompare(b.name)), [decks])
  const shown = byName.filter((d) => matches(d, filter) && (!only || chosen.has(d.id)))
  const included = byName.filter((d) => chosen.has(d.id)).length
  const change = (ids: string[], to: boolean) => setChosen((was) => {
    const next = new Set(was)
    for (const id of ids) if (to) next.add(id); else next.delete(id)
    return next
  })
  const toAdd = shown.filter((d) => !chosen.has(d.id)).map((d) => d.id)
  const toRemove = shown.filter((d) => chosen.has(d.id)).map((d) => d.id)

  const save = () => saveGroup({ id: group?.id ?? null, name, deckIds: [...chosen] }).then(onSaved).catch((e) => setError(e instanceof Error ? e.message : String(e)))
  // (Asked again in the button itself, not in a browser dialog.)
  const remove = () => {
    if (!group) return
    if (!sure) return setSure(true)
    deleteGroup(group.id).then(() => onDeleted(group.id)).catch((e) => setError(e instanceof Error ? e.message : String(e)))
  }

  return (
    <div className="modal-backdrop">
      <div className="modal group-editor" onKeyDown={(e) => { if (e.key === 'Escape') onClose() }}>
        <div className="modal-title">{group ? 'Change a deck group' : 'New deck group'}</div>
        <label>Name <input autoFocus value={name} placeholder="DSK Curated" onChange={(e) => setName(e.target.value)} /></label>
        <label>Filter <input className="group-filter" value={filter} placeholder="Words in the name, set or tags; -word leaves out" onChange={(e) => setFilter(e.target.value)} /></label>
        <div className="group-tools">
          <button disabled={toAdd.length === 0} onClick={() => change(toAdd, true)}>Include all shown ({toAdd.length})</button>
          <button disabled={toRemove.length === 0} onClick={() => change(toRemove, false)}>Take out all shown ({toRemove.length})</button>
          <label className="group-only"><input type="checkbox" checked={only} onChange={(e) => setOnly(e.target.checked)} /> Only those included</label>
        </div>
        <div className="deck-table-wrap group-list">
          <table className="deck-table">
            <tbody>
              {shown.map((d) => (
                <tr key={d.id} className={`${chosen.has(d.id) ? 'on' : ''} ${d.problems.length ? 'unplayable' : ''}`} onClick={() => change([d.id], !chosen.has(d.id))}
                  title={d.problems.length ? `Not playable outside debug mode:\n${d.problems.join('\n')}` : undefined}>
                  <td className="group-check">{chosen.has(d.id) ? '✓' : ''}</td>
                  <td>{d.problems.length ? '⚠ ' : ''}{d.name}</td>
                  <td className="num">{d.mainCount}</td>
                  <td>{d.set ? <img className="set-symbol" src={`/api/setsymbol/${d.set}`} alt={d.set.toUpperCase()} title={d.setName ?? d.set.toUpperCase()} /> : null}</td>
                </tr>
              ))}
            </tbody>
          </table>
          {shown.length === 0 ? <div className="hint">No deck matches.</div> : null}
        </div>
        <div className="hint">{included} deck{included === 1 ? '' : 's'} in the group; {shown.length} of {decks.length} shown.</div>
        {error ? <div className="error-text">{error}</div> : null}
        <div className="modal-buttons">
          {group ? <button className="group-delete" onClick={remove}>{sure ? 'Really delete the group?' : 'Delete group'}</button> : null}
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={!name.trim() || included === 0} title={!name.trim() ? 'Give it a name' : included === 0 ? 'Include a deck' : undefined} onClick={save}>Save group</button>
        </div>
      </div>
    </div>
  )
}
