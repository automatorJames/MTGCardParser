import { call, current, keep, mine, type Player } from './world.ts'

// What the small things ask of the game's server (MTGWorld.Server/Small).

export interface OwnedHat { key: string; how: string; from: string; at: string }
export interface HatStock { hats: { key: string; price: number; from: string }[]; minutesLeft: number }
export interface Catch { kind: 'fish' | 'junk' | 'coins' | 'card'; name: string; says: string; inches: number; record: boolean; coins: number; card: string | null }
export interface Riddle { riddle: number; text: string; choices: string[]; pays: boolean; solved: number; of: number }
export interface News { kind: string; subject: string; count: number; at: string; detail: Record<string, unknown> | null; card: string | null; price: number; set: string | null }

/** What the server says of each, as part of all the player has. */
export const hatsOf = (p: Player | null): OwnedHat[] => (p?.parts?.hats as { owned: OwnedHat[] } | undefined)?.owned ?? []
export const beatenOf = (p: Player | null) => (p?.parts?.company as { needs: number; kinds: { creature: string; won: number }[] } | undefined) ?? { needs: 3, kinds: [] }
export const toysOf = (p: Player | null) => (p?.parts?.toys as { sights: number[]; caught: number; longest: number; riddles: number } | undefined) ?? { sights: [], caught: 0, longest: 0, riddles: 0 }

/** Asks for something that changes what the player has, and keeps that. */
async function change<T>(path: string, body?: unknown): Promise<T> {
  const got = await call<T & { player: Player }>(mine(path), 'POST', body ?? {})
  keep(got.player)
  return got
}

export const small = {
  hats: (town: number) => call<HatStock>(mine(`/hats/${town}`)),
  buyHat: async (key: string, town: number) => { keep(await call<Player>(mine('/hats'), 'POST', { key, town })) },
  news: () => call<News[]>(mine('/mulligan')),
  fish: () => change<Catch>('/fish'),
  riddle: () => call<Riddle>(mine('/riddle')),
  guess: (riddle: number, choice: number) => change<{ right: boolean; answer: number; says: string; coins: number }>('/riddle', { riddle, choice }),
  well: (asked: number | null, words: string) => change<{ card: string; kept: boolean }>('/well', { asked, words }),
  sight: (n: number) => change<{ first: boolean; coins: number; card: string | null; seen: number }>(`/sights/${n}`),
}
/** Whether there is a game with cards, and so a server to ask. */
export const served = (): boolean => !!current()
