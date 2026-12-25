import { type Player, world } from '../../cards/world.ts'
import type { SwagKind } from '../../art/swag/index.ts'

// The night market as the server has it (MTGWorld.Server/Night/MarketModule.cs), and what the pawnbroker leaves at the inns (NightModule.cs).

/** One of the player's own cards that a robber got away with. */
export interface Pawned { id: number; name: string; set: string; foil: boolean; wear: number; grade: string; worth: number; price: number; by: string }
export interface MarketWare { id: number; name: string; set: string; foil: boolean; wear: number; grade: string; price: number; flaw: string | null; whose: string | null }
export interface MarketView { night: number; own: Pawned[]; pawned: MarketWare[]; doubtful: MarketWare[]; wanted: { copy: number; fake: boolean; coins: number }[]; odd: { key: string; kind: SwagKind; price: number }[]; soup: number }
export interface MarketAnswer { player: Player; market: MarketView; fake: boolean | null; coins: number }

export const look = (night: number) => world.ask<MarketView>(`/market/${night}`)
export const deal = (night: number, what: 'redeem' | 'pawned' | 'doubtful' | 'unwanted' | 'odd', body: { id?: number; key?: string }) => world.post<MarketAnswer>(`/market/${night}/${what}`, body)
export const soup = (night: number) => world.post<{ player: Player; coins: number }>(`/market/${night}/soup`)
/** The shelf at an inn: the player's own things only, and a little dearer than by night. */
export const shelf = () => world.ask<Pawned[]>('/night/pawned?kept=true')
export const fetchBack = (id: number) => world.post<{ player: Player }>(`/night/pawned/${id}/buy?kept=true`)
