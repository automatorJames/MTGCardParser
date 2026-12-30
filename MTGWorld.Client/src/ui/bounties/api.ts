import { ask, current, keep, mine, type Player, usePlayer } from '../../cards/world.ts'
import type { Bounty } from '../../world/bounties/written.ts'
import { holds } from '../../world/bounties/causes.ts'
import type { Sim } from '../../world/sim.ts'
import type { Bounties, Held, Prize } from '../../world/systems/bounties.ts'
import type { Ask } from '../asks/index.ts'

// What the server's bounties and pay (MTGWorld.Server/Bounties) have to say, and are asked.

export interface Offer { key: string; bounty: Bounty; prize: Prize }
export interface Board { town: number; day: number; offers: Offer[] }
export interface Mine { held: Held[]; most: number; done: number }

export interface PickCard { name: string; set: string; foil: boolean; wear: number; grade: string }
/** Three cards of the deck of someone beaten for the first time, of which one may be had. */
export interface Pick { id: number; creature: string; foe: string; cards: PickCard[] }
/** The last duel that was paid for, and against each creature how many were won, lost and drawn. */
export interface Pay { last: { id: number; creature: string; foe: string; coins: number; first: boolean; card: string | null } | null; picks: Pick[]; fared: Record<string, [won: number, lost: number, drawn: number]> }

export const bountiesOf = (p: Player | null) => p?.parts?.bounties as Mine | undefined
export const payOf = (p: Player | null) => p?.parts?.pay as Pay | undefined
/** The pays (Pay.last.id) that were told at the table as the duel ended (cards/Ending.tsx), and aren't news any more. */
export const toldPay = new Set<number>()
/** Whether a table was left as the winner since the page was opened. What that paid is news even to a page that was opened in the middle of the duel. */
export const since = { won: false }
export const useBounties = () => bountiesOf(usePlayer())
export const usePay = () => payOf(usePlayer())

const post = async (rest: string, body: unknown = {}) => keep(await ask<Player>(mine(rest), 'POST', body))

/** Reads a town's board. What could hang there, by what goes on in this world, is for the simulation to say, and the server hangs it up; a notice that isn't so any more comes down. */
export async function board(sim: Sim, town: number): Promise<Board> {
  const all = sim.system<Bounties>('bounties'), site = sim.world.sites.find(s => s.id === town)!
  const read = (over: string[]) => ask<Board>(mine(`/bounties/board/${town}`), 'POST', { day: sim.day, land: site.region, over, drafts: all.draft(sim, site).filter(d => holds(sim, d.bounty.cause)) })
  let now = await read([])
  const over = now.offers.filter(o => !holds(sim, o.bounty.cause)).map(o => o.key)
  if (over.length) now = await read(over)
  all.hang(sim, town, now.offers)
  return now
}
export const take = (town: number, townName: string, land: number, key: string) => post('/bounties/take', { town, townName, land, key })
export const drop = (id: number) => post(`/bounties/${id}/drop`)
/** Hands over what was asked for, or tells of a deed done, and is paid. */
export const hand = (id: number, copies: number[] = []) => post(`/bounties/${id}/hand`, { copies })
/** The picks for which a card has been named, whatever the server still says. */
const named = new Set<number>()
/** The picks still to be made, which have to be, before anything else (ui/Play.tsx). */
export const picksOf = (p: Player | null): Pick[] => payOf(p)?.picks.filter(x => !named.has(x.id)) ?? []
/** Takes one of three. Nobody waits for the server's answer: if there is none, the player hears of it at the edge of the screen, and is asked again. */
export const takePick = (pick: number, name: string, say: (text: string) => void) => {
  const told = () => { const now = current(); if (now) keep({ ...now }) }
  named.add(pick)
  told()
  post(`/picks/${pick}`, { name }).then(() => say(`${name} is in your album now.`), e => { say(`${(e as Error).message} You don\u2019t have ${name} yet, so pick again.`); named.delete(pick); told() })
}

/** The simulation's word that a lost thing was picked up. If the server doesn't hear of it, the thing is still there to be had. */
export const pickedUp: Ask = async w => {
  const { id, failed } = w as { id: number; failed: () => void }
  if (!current()) return
  try { await post(`/bounties/${id}/found`) } catch (e) { failed(); throw e }
}

/** The simulation would know what hangs in the town the player has come into, for whoever there would speak of it. */
export const lookUp: Ask = async (town, { game }) => { if (current()) await board(game.sim, town as number) }

const MANY = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven', 'eight', 'nine', 'ten']
export const many = (n: number) => MANY[n] ?? String(n)
