/**
 * Reloads the page when the server comes back as another build: a publish of the MTGDuel service, or a restart in
 * Visual Studio. The server says what it is at /api/build; while the page is visible it asks every couple of seconds
 * (a failed ask is the server being down for the publish, and the next one tries again). A match the new server
 * doesn't have (matches live in memory) gives way to the setup screen.
 */
export function watchBuild(intervalMs = 2000) {
  let first: string | null = null
  let reloading = false

  async function check() {
    if (reloading || document.visibilityState !== 'visible') return
    let build: string
    try {
      const response = await fetch('/api/build', { cache: 'no-store' })
      if (!response.ok) return
      build = ((await response.json()) as { build: string }).build
    } catch {
      return
    }
    if (first === null) {
      first = build
      return
    }
    if (build === first) return
    reloading = true
    const match = window.location.hash.match(/^#\/match\/([^/]+)\//)
    if (match) {
      try {
        const matches = (await (await fetch('/api/matches', { cache: 'no-store' })).json()) as { id: string }[]
        if (!matches.some((m) => m.id === match[1])) window.location.hash = ''
      } catch {
        // No answer says nothing about the match: the page loads at it, and says so itself if it's gone.
      }
    }
    window.location.reload()
  }

  void check()
  setInterval(() => void check(), intervalMs)
  document.addEventListener('visibilitychange', () => void check())
}
