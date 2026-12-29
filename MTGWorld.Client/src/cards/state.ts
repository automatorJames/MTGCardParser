import { current } from './world.ts'

// What the game remembers for the player between one visit and the next, a json value to a key (a to z and dashes), kept by
// the game's server and there again in player.state when the game is opened. Without a player nothing is kept, and for one
// the server knows nothing of it is asked only once.

/** Seconds between two savings of what goes on changing, at the least. */
const APART = 4

/** What was saved from this page, by player and key, as text: newer than anything the server said when the game was opened. */
const here = new Map<string, string>()
const due = new Set<string>()
let timer: ReturnType<typeof setTimeout> | null = null, last = 0
/** The players the server knew nothing of, as when their game was thrown out: the next game is kept all the same. */
const gone = new Set<string>()
/** What this page calls itself, and how many savings it has sent: two may be under way at once, and the server never lets the earlier take the place of the later. */
const page = Math.random().toString(36).slice(2, 14)
let sent = 0

/** Calls these just before what is due is sent as the page goes out of sight, for whoever has something newer to save. */
export const beforeHiding = new Set<() => void>()

/** Keeps a value under a key: soon, together with whatever else there is to keep, or at once. */
export function save(key: string, value: unknown, atOnce = false) {
  const player = current() as { id: number; state?: object | null } | null
  // Where it was never told what was kept, it knows nothing worth keeping in its place.
  if (!player?.state) return
  const at = `${player.id}/state/${key}`, text = JSON.stringify(value)
  if (here.get(at) !== text) { here.set(at, text); due.add(at) }
  if (atOnce) send()
  else timer ??= setTimeout(send, Math.max(0, last + APART * 1000 - Date.now()))
}

/** What is kept under a key, or undefined. */
export function load<T>(key: string): T | undefined {
  const player = current() as { id: number; state?: Record<string, unknown> | null } | null, text = player && here.get(`${player.id}/state/${key}`)
  return (text ? JSON.parse(text) : player?.state?.[key]) as T | undefined
}

/** What is on its way to the server. */
const under = new Set<Promise<unknown>>()

/** Keeps all there is to keep, and is done when the server has it or won't have it. */
export async function flush(): Promise<void> {
  for (const f of beforeHiding) f()
  send()
  await Promise.all(under)
}

function send() {
  if (timer) clearTimeout(timer)
  timer = null
  last = Date.now()
  const all = [...due]
  due.clear()
  // It is to get there even if the page is closed meanwhile, for which a browser takes no more than 64 kB.
  for (const at of all) {
    const whose = at.slice(0, at.indexOf('/'))
    if (gone.has(whose)) continue
    const body = here.get(at)!
    const put = fetch(`/api/world/players/${at}?page=${page}&nth=${++sent}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body, keepalive: body.length < 60000 }).then(a => {
      if (a.status === 404 || a.status === 405) gone.add(whose)
      else if (!a.ok) due.add(at)
    }, () => { due.add(at) }).finally(() => under.delete(put))
    under.add(put)
  }
}

if (typeof document !== 'undefined') document.addEventListener('visibilitychange', () => { if (document.hidden) void flush() })
