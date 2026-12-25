import { current, type Player, world } from '../../cards/world.ts'
import { slept } from '../../world/robbers/inn.ts'
import type { Loot } from '../../world/robbers/fight.ts'
import type { Night } from '../../world/systems/night.ts'
import type { Answering, Ask } from './index.ts'

// What the night asks of the game's server (MTGWorld.Server/Night): what a robber got hold of, that it comes back, what lay
// about, and a bed. In a game without cards robbers make do with coins that aren't there.

interface With { player: Player }
interface Got extends With { coins: number; card: string | null; again: boolean }

/** What each robber is holding, by who it is: they may be caught before the server has answered. */
const held = new Map<number, Promise<Loot | null>>()
const night = (page: Answering) => page.game.sim.system<Night>('night')
const coins = (n: number) => (n === 1 ? 'A coin' : `${n} coins`)

async function given(path: string, body: unknown, page: Answering, tells: (got: Got) => string | null) {
  if (!current()) return
  const got = await world.post<Got>(path, body)
  if (got.card) page.found(got.card, got.coins)
  const told = tells(got)
  if (told) page.say(told)
}

export const NIGHT: Record<string, Ask> = {
  'night-open': async () => { held.clear(); if (current()) await world.post('/night/open') },
  async rob(with_, page) {
    const { robber, key, takes } = with_ as { robber: number; key: string; takes: string }
    const got = current() ? world.post<With & { loot: Loot | null }>('/night/rob', { robber: key, takes }).then(a => a.loot) : Promise.resolve<Loot | null>({ id: 0, coins: 5, card: null })
    held.set(robber, got)
    // If it can't be asked, nothing was taken.
    night(page).took(page.game.sim, robber, await got.catch(() => { held.delete(robber); return null }))
  },
  async unrob(with_, page) {
    const { robber } = with_ as { robber: number }, loot = await held.get(robber)
    held.delete(robber)
    if (!loot) return
    if (current()) await world.post(`/night/taken/${loot.id}/back`).catch(() => {})
    page.say(loot.card ? `You have your ${loot.card} back.` : `${coins(loot.coins)}, back where ${loot.coins === 1 ? 'it belongs' : 'they belong'}.`)
  },
  async robbed(with_, page) {
    const { robber, name } = with_ as { robber: number; name: string }, loot = await held.get(robber)
    held.delete(robber)
    if (!loot) return
    if (current()) await world.post(`/night/taken/${loot.id}/gone`)
    page.say(loot.card ? `${name} got away with your ${loot.card}. Such things turn up again.` : `${name} got away with ${coins(loot.coins).toLowerCase()}.`)
  },
  spoils: (with_, page) => { const { key, name, night } = with_ as { key: string; name: string; night: number }; return given('/night/spoils', { robber: key, night }, page, g => (g.again ? `${name} had your ${g.card}!` : g.card || !g.coins ? null : `${coins(g.coins)} fell out of ${name}.`)) },
  'night-find': (with_, page) => { const { kind } = with_ as { kind: string }; return given('/night/find', with_, page, g => (kind === 'flower' && g.coins ? `${coins(g.coins)} in the dew.` : null)) },
  async woke(with_, page) {
    const { town } = with_ as { town: string }, paid = current() ? (await world.post<With & { coins: number }>('/night/faint')).coins : 0
    page.open('morning', { how: 'woke', town, coins: paid })
  },
  async bed(_, page) {
    const paid = current() ? (await world.post<With & { coins: number }>('/night/bed')).coins : 0, { sim } = page.game
    slept(sim)
    page.open('morning', { how: paid || !current() ? 'slept' : 'stable', town: sim.town?.name ?? sim.area.name, coins: paid })
  },
}
