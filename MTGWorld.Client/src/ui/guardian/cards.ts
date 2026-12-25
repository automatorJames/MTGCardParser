import { current, type Player, theirs } from '../../cards/world.ts'

// What the server knows of the guardians (MTGWorld.Server/Guardians/GuardianModule.cs), under the player's parts.guardians.

export interface Side { life: number; lands: number; cards: number; inPlay: string[] }
/** One of them as the player finds them just now. */
export interface Standing { key: string; stage: number; deckName: string; you: Side; them: Side; house: string[]; coins: number; coming: string | null; beaten: boolean }
export interface Beaten { key: string; at: string; set: number | null; coins: number; offer: string[]; chosen: string | null }
export interface News { set: number; key: string; name: string; cards: string[] }
export interface GuardiansPart { beaten: Beaten[]; news: News; goal: Goal | null }
/** After Exodus: how much of a stir there has been since the last set came out, of how much it takes; and what makes how much, and how often it was done. */
export interface Goal { have: number; of: number; kinds: number; ways: { what: string; worth: number; times: number }[] }

export const partOf = (p: Player | null = current()): GuardiansPart | null => (p?.parts?.guardians as GuardiansPart | undefined) ?? null
export const meet = (key: string): Promise<Standing> => theirs.ask<Standing>(`/guardians/${key}`)
export const choose = async (key: string, card: string): Promise<void> => { theirs.have(await theirs.ask<Player>(`/guardians/${key}/choose`, 'POST', { card })) }
