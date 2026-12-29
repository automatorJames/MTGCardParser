// Who may play the game from elsewhere (the server's Access/Accounts.cs).

/** Whoever is looking at the page: this computer's owner sees to the accounts, and whoever sits at it has no need of one. */
export interface Me { name: string | null; owner: boolean; here: boolean }
export interface User { id: number; name: string; email: string | null; owner: boolean; enabled: boolean; lastHere: string | null; games: number }
export interface About { email: string; name: string; own: boolean }

async function call<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const answer = await fetch(`/api/${path}`, { method, headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
  if (answer.status === 409) throw new Error(((await answer.json()) as { error: string }).error)
  if (!answer.ok) throw new Error(`The game\u2019s server said no (${answer.status}).`)
  return (answer.status === 204 ? undefined : await answer.json()) as T
}

export const me = () => call<Me>('me')
export const users = {
  all: () => call<User[]>('users'),
  add: (x: About) => call<number>('users', 'POST', x),
  change: (id: number, x: About) => call<void>(`users/${id}`, 'PUT', x),
  enable: (id: number, enabled: boolean) => call<void>(`users/${id}/enabled`, 'PUT', { enabled }),
  remove: (id: number) => call<void>(`users/${id}`, 'DELETE'),
}
