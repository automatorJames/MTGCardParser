import { flush } from './cards/state.ts'
import { current } from './cards/world.ts'

// The game is published again after every change. An open page asks the server now and then which build it is, and when
// another one answers it keeps what there is to keep, loads itself anew and goes on in the same game.

const AGAIN = 'overworld.again'

/** The game to go on with, if the page has just loaded itself anew: said once. */
export function resumed(): number | null {
  try { const id = Number(sessionStorage.getItem(AGAIN)); sessionStorage.removeItem(AGAIN); return id || null } catch { return null }
}

function remember() {
  try { const id = current()?.id; if (id) sessionStorage.setItem(AGAIN, String(id)) } catch { /* Then one goes on from the menu. */ }
}

/** Asks once, and says whether the page is on its way out. A server that is away just then, as while it is being published, says nothing. */
export function watcher(reload = () => location.reload()) {
  let first: string | null = null, going = false
  return async (): Promise<boolean> => {
    if (going) return true
    let build: string
    try {
      const answer = await fetch('/api/build', { cache: 'no-store', redirect: 'manual' })
      // Cloudflare wants to know again who it is, or they are no longer among the users: loaded again, the page says so.
      if (answer.type === 'opaqueredirect' || answer.status === 401) { going = true; remember(); reload(); return true }
      if (!answer.ok) return false
      build = ((await answer.json()) as { build: string }).build
    } catch { return false }
    first ??= build
    if (going || build === first) return going
    going = true
    // What can't be kept within a few seconds isn't waited for.
    await Promise.race([flush(), new Promise(f => setTimeout(f, 3000))])
    remember()
    reload()
    return true
  }
}

/** Asks every few seconds while the page is to be seen, and as soon as it is again. */
export function watchBuild(every = 4000) {
  const ask = watcher(), look = () => { if (!document.hidden) void ask() }
  look()
  setInterval(look, every)
  document.addEventListener('visibilitychange', look)
}
