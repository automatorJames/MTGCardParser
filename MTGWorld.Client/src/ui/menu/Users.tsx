import { useEffect, useState } from 'react'
import { type About, type Me, type User, users } from './users.ts'

const since = (at: string | null) => (at ? `last here ${new Date(at).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })}` : 'never here yet')

/** An address and a name, for a new account or one there is. Whether it is the owner's own is asked for as long as they have none. */
function Fields({ of, own, busy, word, onDone, onLeave }: { of?: User; own: boolean; busy: boolean; word: string; onDone: (x: About) => void; onLeave?: () => void }) {
  const [email, setEmail] = useState(of?.email ?? ''), [name, setName] = useState(of?.name ?? ''), [mine, setMine] = useState(false)
  return (
    <form onSubmit={e => { e.preventDefault(); onDone({ email, name, own: mine }) }}>
      <input type="email" aria-label="Email address" placeholder="Email address" value={email} maxLength={254} required autoFocus={!!of} onChange={e => setEmail(e.target.value)} />
      <input aria-label="Name" placeholder="Name (if you like)" value={name} maxLength={40} onChange={e => setName(e.target.value)} />
      {own && <label><input type="checkbox" checked={mine} onChange={e => setMine(e.target.checked)} />This is me: my games here, from elsewhere too</label>}
      <button disabled={busy || !email.trim()}>{word}</button>{onLeave && <button type="button" onClick={onLeave}>Leave it</button>}
    </form>
  )
}

/** Who may play from elsewhere: only this computer's owner gets to see it. */
export function Users({ me, onClose }: { me: Me; onClose: () => void }) {
  const [all, setAll] = useState<User[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [added, setAdded] = useState(0)
  const [asked, setAsked] = useState<{ id: number; what: 'change' | 'remove' } | null>(null)
  const during = async (act: () => Promise<unknown>, done?: () => void) => {
    setBusy(true); setTrouble(null)
    try { await act(); setAsked(null); done?.(); setAll(await users.all()) } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
  }
  useEffect(() => { void users.all().then(setAll, (e: Error) => setTrouble(e.message)) }, [])
  useEffect(() => {
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    addEventListener('keydown', key)
    return () => removeEventListener('keydown', key)
  }, [onClose])
  const own = !!all && !all.some(u => u.owner)
  return (
    <section className="users" role="dialog" aria-label="Users">
      <h2>Users</h2>
      <p>Who may play from elsewhere, by the address they show Cloudflare. Its Access policy has to let the address in too. Each has only their own games.</p>
      <Fields key={added} own={own} busy={busy} word="Add user" onDone={x => void during(() => users.add(x), () => setAdded(n => n + 1))} />
      <ul>{all?.map(u => {
        const self = u.name === me.name && !me.here, ask = asked?.id === u.id ? asked.what : null
        return (
          <li key={u.id} className={u.enabled && u.email ? undefined : 'off'}>
            <div><b>{u.name}</b>{u.owner ? ' (you)' : ''}<small>{u.email ?? 'No address yet, so they can\u2019t get in'}</small><small>{u.games === 1 ? '1 game' : `${u.games} games`}, {since(u.lastHere)}</small></div>
            {ask === 'change' ? <Fields of={u} own={own} busy={busy} word="Keep" onDone={x => void during(() => users.change(u.id, x))} onLeave={() => setAsked(null)} /> : ask ? (
              <div className="asks" role="alertdialog" aria-label="Delete the account?">
                <p>{u.owner ? 'Delete your account? Your games stay on this computer.' : `Delete the account${u.games ? ` and ${u.games === 1 ? 'its game' : `all its ${u.games} games`}` : ''}? There is no getting it back. To only keep them out, take the tick from \u201cMay play\u201d.`}</p>
                <button autoFocus onClick={() => setAsked(null)}>Leave it</button><button className="grave" disabled={busy} onClick={() => void during(() => users.remove(u.id))}>Delete for good</button>
              </div>
            ) : (
              <div className="does">
                <label><input type="checkbox" checked={u.enabled} disabled={busy || self} onChange={e => { const on = e.target.checked; void during(() => users.enable(u.id, on)) }} />May play</label>
                <button disabled={busy} onClick={() => setAsked({ id: u.id, what: 'change' })}>Change</button>
                <button disabled={busy || self} onClick={() => setAsked({ id: u.id, what: 'remove' })}>Delete</button>
              </div>
            )}
          </li>
        )
      })}</ul>
      <div className="does"><button onClick={onClose}>Close</button></div>
      {trouble && <p className="trouble" role="alert">{trouble}</p>}
    </section>
  )
}
