// Who may sign in to the game from elsewhere (the server's Access/Accounts.cs).

/** Whoever is looking at the page: this computer's owner sees to the accounts, and whoever sits at it has no need of one. */
export interface Me { name: string | null; owner: boolean; here: boolean }
export interface User { id: number; name: string; owner: boolean; enabled: boolean; lastSignIn: string | null; games: number }
/** A password that was just made, which can't be seen again. */
export interface Fresh { id: number; name: string; password: string }

async function call<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const answer = await fetch(`/api/${path}`, { method, headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
  if (answer.status === 409) throw new Error(((await answer.json()) as { error: string }).error)
  if (!answer.ok) throw new Error(`The game\u2019s server said no (${answer.status}).`)
  return (answer.status === 204 ? undefined : await answer.json()) as T
}

export const me = () => call<Me>('me')
export const users = {
  all: () => call<User[]>('users'),
  add: (name: string, own: boolean) => call<Fresh>('users', 'POST', { name, own }),
  reset: (id: number) => call<Fresh>(`users/${id}/password`, 'POST'),
  enable: (id: number, enabled: boolean) => call<void>(`users/${id}`, 'PUT', { enabled }),
  remove: (id: number) => call<void>(`users/${id}`, 'DELETE'),
}

/** What to send somebody with their password. Where the game is to be found is asked for if the page itself is only at this computer. */
export const letter = (x: Fresh, address: string): string => `Overworld: ${address.trim() || '(the game\u2019s address)'}\nName: ${x.name}\nPassword: ${x.password}`
/** The address the page is at, unless that is this computer's own. */
export const elsewhere = (at: { hostname: string; origin: string }): string | null => (/^(localhost|127\.0\.0\.1|\[::1\])$/.test(at.hostname) ? null : at.origin)
