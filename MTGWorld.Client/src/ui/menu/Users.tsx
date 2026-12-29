import { useEffect, useState } from 'react'
import { elsewhere, type Fresh, letter, type Me, type User, users } from './users.ts'

const ADDRESS = 'overworld.address'
const kept = () => { try { return localStorage.getItem(ADDRESS) ?? '' } catch { return '' } }
const since = (at: string | null) => (at ? `last signed in ${new Date(at).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' })}` : 'never signed in')

/** The accounts for playing from elsewhere: only this computer's owner gets to see it. */
export function Users({ me, onClose }: { me: Me; onClose: () => void }) {
  const [all, setAll] = useState<User[] | null>(null), [trouble, setTrouble] = useState<string | null>(null), [busy, setBusy] = useState(false), [name, setName] = useState(''), [own, setOwn] = useState('')
  const [fresh, setFresh] = useState<Fresh | null>(null), [copied, setCopied] = useState(false), [asked, setAsked] = useState<{ id: number; what: 'reset' | 'remove' } | null>(null), [address, setAddress] = useState(() => elsewhere(location) ?? kept())
  const during = async (act: () => Promise<unknown>) => {
    setBusy(true); setTrouble(null); setAsked(null)
    try { await act(); setAll(await users.all()) } catch (e) { setTrouble((e as Error).message) } finally { setBusy(false) }
  }
  const made = (x: Fresh) => { setFresh(x); setCopied(false) }
  useEffect(() => { void users.all().then(setAll, (e: Error) => setTrouble(e.message)) }, [])
  useEffect(() => {
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    addEventListener('keydown', key)
    return () => removeEventListener('keydown', key)
  }, [onClose])
  const hasOwn = all?.some(u => u.owner), text = fresh && letter(fresh, address)
  return (
    <section className="users" role="dialog" aria-label="Users">
      <h2>Users</h2>
      <p>Whoever has an account can play from elsewhere, and has only their own games.</p>
      {fresh && text ? (
        <div className="fresh">
          <p>The password for <b>{fresh.name}</b>. Copy it now: it isn’t shown again.</p>
          {elsewhere(location) ? null : <label>The game’s address, for the message<input value={address} placeholder="https://…" spellCheck={false} onChange={e => { setAddress(e.target.value); setCopied(false); try { localStorage.setItem(ADDRESS, e.target.value) } catch { /* Then it is asked for again. */ } }} /></label>}
          <pre>{text}</pre>
          <div className="does"><button autoFocus onClick={() => void navigator.clipboard.writeText(text).then(() => setCopied(true), () => setTrouble('It couldn\u2019t be copied: select it and copy it yourself.'))}>{copied ? 'Copied' : 'Copy'}</button><button onClick={() => setFresh(null)}>Done</button></div>
        </div>
      ) : <>
        <form onSubmit={e => { e.preventDefault(); void during(async () => { made(await users.add(name, false)); setName('') }) }}>
          <input aria-label="A new account’s name" placeholder="Their name" value={name} maxLength={40} onChange={e => setName(e.target.value)} /><button disabled={busy || !name.trim()}>Add user</button>
        </form>
        {all && !hasOwn ? (
          <form onSubmit={e => { e.preventDefault(); void during(async () => { made(await users.add(own, true)); setOwn('') }) }}>
            <p>Here you need no account. To go on with your own games from elsewhere, make one for yourself.</p>
            <input aria-label="Your own account’s name" placeholder="Your name" value={own} maxLength={40} onChange={e => setOwn(e.target.value)} /><button disabled={busy || !own.trim()}>Make mine</button>
          </form>
        ) : null}
        <ul>{all?.map(u => {
          const self = u.name === me.name && !me.here, ask = asked?.id === u.id ? asked.what : null
          return (
            <li key={u.id} className={u.enabled ? undefined : 'off'}>
              <div><b>{u.name}</b>{u.owner ? ' (you)' : ''}<small>{u.games === 1 ? '1 game' : `${u.games} games`}, {since(u.lastSignIn)}</small></div>
              {ask ? (
                <div className="asks" role="alertdialog" aria-label={ask === 'reset' ? 'Another password?' : 'Delete the account?'}>
                  <p>{ask === 'reset' ? 'Make another password? The old one stops working, and they are signed out everywhere.' : u.owner ? 'Delete your account? Your games stay on this computer.' : `Delete the account${u.games ? ` and ${u.games === 1 ? 'its game' : `all its ${u.games} games`}` : ''}? There is no getting it back. To only keep them out, take the tick from \u201cCan sign in\u201d.`}</p>
                  <button autoFocus onClick={() => setAsked(null)}>Leave it</button><button className="grave" disabled={busy} onClick={() => void during(async () => { if (ask === 'reset') made(await users.reset(u.id)); else await users.remove(u.id) })}>{ask === 'reset' ? 'Another password' : 'Delete for good'}</button>
                </div>
              ) : (
                <div className="does">
                  <label><input type="checkbox" checked={u.enabled} disabled={busy || self} onChange={e => { const on = e.target.checked; void during(() => users.enable(u.id, on)) }} />Can sign in</label>
                  <button disabled={busy} onClick={() => setAsked({ id: u.id, what: 'reset' })}>Reset password</button>
                  <button disabled={busy || self} onClick={() => setAsked({ id: u.id, what: 'remove' })}>Delete</button>
                </div>
              )}
            </li>
          )
        })}</ul>
        <div className="does"><button onClick={onClose}>Close</button></div>
      </>}
      {trouble && <p className="trouble" role="alert">{trouble}</p>}
    </section>
  )
}
