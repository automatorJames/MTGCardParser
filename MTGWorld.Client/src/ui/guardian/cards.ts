import { current, type Player, theirs } from '../../cards/world.ts'

// What the server knows of the guardians (MTGWorld.Server/Guardians/GuardianModule.cs), under the player's parts.guardians.

export interface Side { life: number; lands: number; cards: number; inPlay: string[] }
/** One of them as the player finds them just now. */
export interface Standing { key: string; stage: number; deckName: string; you: Side; them: Side; house: string[]; coins: number; coming: string | null; beaten: boolean }
export interface Beaten { key: string; at: string; set: number | null; coins: number; offer: string[]; chosen: string | null }
export interface News { set: number; key: string; name: string; cards: string[] }
export interface GuardiansPart { beaten: Beaten[]; news: News; goal: Goal | null }
/** How much of a stir there has been since the latest set came out, of how much it takes for the next one, and how much of that was left from before; and what makes how much, at most how much, how often it was done and what it came to (the server's Collecting/Stir.cs). */
export interface Goal { have: number; of: number; left: number; next: string; ways: { what: string; worth: number; most: number; times: number; made: number }[] }

export const partOf = (p: Player | null = current()): GuardiansPart | null => (p?.parts?.guardians as GuardiansPart | undefined) ?? null
export const meet = (key: string): Promise<Standing> => theirs.ask<Standing>(`/guardians/${key}`)
export const choose = async (key: string, card: string): Promise<void> => { theirs.have(await theirs.ask<Player>(`/guardians/${key}/choose`, 'POST', { card })) }
