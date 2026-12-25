// What went wrong on the page of late, for a bug report: whatever nobody caught, and whatever was said to the console as an error.

export interface Trouble { at: string; text: string }
const KEPT = 20
const all: Trouble[] = []

/** The last errors of the page, the latest last. */
export const errors = (): readonly Trouble[] => all
const words = (e: unknown): string => (e instanceof Error ? e.stack ?? String(e) : typeof e === 'string' ? e : (() => { try { return JSON.stringify(e) ?? String(e) } catch { return String(e) } })()).slice(0, 1500)
export function note(...said: unknown[]) {
  all.push({ at: new Date().toISOString(), text: said.map(words).join(' ').slice(0, 2000) })
  if (all.length > KEPT) all.shift()
}

/** Listens from now on. */
export function listen() {
  addEventListener('error', e => note(e.error ?? `${e.message} (${e.filename}:${e.lineno})`))
  addEventListener('unhandledrejection', e => note('Unhandled:', e.reason))
  const say = console.error
  console.error = (...a: unknown[]) => { note(...a); say.apply(console, a) }
}
