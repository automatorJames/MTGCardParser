import { useEffect, useState } from 'react'
import { type About, type Me, type User, users } from './users.ts'

const since = (at: string | null) => (at ? `last here ${new Date(at).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })}` : 'never here yet')

/** Another name or address for an account. */
function Fields({ of, busy, onDone, onLeave }: { of: User; busy: boolean; onDone: (x: About) => void; onLeave: () => void }) {
  const [email, setEmail] = useState(of.email ?? ''), [name, setName] = useState(of.name)
  return (
    <form onSubmit={e => { e.preventDefault(); onDone({ email, name }) }}>
      <input type="email" aria-label="Email address" placeholder="Email address" value={email} maxLength={254} required autoFocus onChange={e => setEmail(e.target.value)} />
      <input aria-label="Name" placeholder="Name (if you like)" value={name} maxLength={40} onChange={e => setName(e.target.value)} />
      <button disabled={busy || !email.trim()}>Keep</button><button type="button" onClick={onLeave}>Leave it</button>
    </form>
  )
}

/** Who has played from elsewhere: only this computer's owner gets to see it. */
export function Users({ me, onClose }: { me: Me; onClose: () => void }) {
  const [all, setAll] = useState<User[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false)
  const [asked, setAsked] = useState<{ id: number; what: 'change' | 'remove' } | null>(null)
  const during = async (act: () => Promise<unknown>) => {
    setBusy(true); setTrouble(null)
    try { await act(); setAsked(null); setAll(await users.all()) } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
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
      <p>Whoever Cloudflare lets in can play, and is here from their first visit on. Each has only their own games.{own && ' Press \u201cThis is me\u201d on your own to have the games of this computer from elsewhere too.'}</p>
      {all?.length === 0 && <p>Nobody has been here yet.</p>}
      <ul>{all?.map(u => {
        const self = u.name === me.name && !me.here, ask = asked?.id === u.id ? asked.what : null
        return (
          <li key={u.id} className={u.enabled && u.email ? undefined : 'off'}>
            <div><b>{u.name}</b>{u.owner ? ' (you)' : ''}<small>{u.email ?? 'No address yet'}</small><small>{u.games === 1 ? '1 game' : `${u.games} games`}, {since(u.lastHere)}</small></div>
            {ask === 'change' ? <Fields of={u} busy={busy} onDone={x => void during(() => users.change(u.id, x))} onLeave={() => setAsked(null)} /> : ask ? (
              <div className="asks" role="alertdialog" aria-label="Delete the account?">
                <p>{u.owner ? 'Delete your account? Your games stay on this computer.' : `Delete the account${u.games ? ` and ${u.games === 1 ? 'its game' : `all its ${u.games} games`}` : ''}? There is no getting it back, and they can begin anew as long as Cloudflare lets them in. To keep them out, take the tick from \u201cMay play\u201d.`}</p>
                <button autoFocus onClick={() => setAsked(null)}>Leave it</button><button className="grave" disabled={busy} onClick={() => void during(() => users.remove(u.id))}>Delete for good</button>
              </div>
            ) : (
              <div className="does">
                <label><input type="checkbox" checked={u.enabled} disabled={busy || self} onChange={e => { const on = e.target.checked; void during(() => users.enable(u.id, on)) }} />May play</label>
                {own && u.email && <button disabled={busy} title="Your games on this computer, from elsewhere too, and this list" onClick={() => void during(() => users.change(u.id, { email: u.email!, name: u.name, own: true }))}>This is me</button>}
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
