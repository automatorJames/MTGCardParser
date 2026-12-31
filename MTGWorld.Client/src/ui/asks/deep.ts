import { current, type Player, world } from '../../cards/world.ts'
import { EMPTIED, FLIGHT, sayOfChest } from '../../world/sim/places.ts'
import { STILL } from '../../cards/found.ts'
import { packs, told } from '../deep/Door.tsx'
import type { Deeps } from '../../world/systems/deep.ts'
import type { Run } from '../deep/Life.tsx'
import type { Way } from '../../world/dungeons/index.ts'
import type { Ask } from './index.ts'

// What goes on in a dungeon that the server keeps count of (MTGWorld.Server/Dungeons): going in and out, the fountain, the chests.

interface Box { card: string | null; pack: string | null; packs: number; coins: number; packName: string | null; player: Player; /** The other cards that were in it. */ more?: string[] | null }
const none = Promise.resolve()
/** One after another, for one may be at the fountain before the door has been heard of. */
let last: Promise<unknown> = none
const next = (what: () => Promise<void>): Promise<void> => { const now = last.then(what, what); last = now.catch(() => {}); return now }

export const deep: Record<string, Ask> = {
  'deep-in': way => current() ? next(async () => world.has(await world.ask<Player>('/dungeon/enter', told(way as Way)))) : none,
  'deep-resumed': (at, { game }) => {
    const p = current(), run = (p?.parts?.dungeon as { run: Run | null } | undefined)?.run
    if (!p || p.duel) return
    game.sim.system<Deeps>('deep').resumed(game.sim, run?.key !== (at as { key: string }).key ? 'lost' : run.dueling ? 'neither' : 'won')
  },
  'deep-out': () => current() ? next(async () => world.has(await world.ask<Player>('/dungeon/leave', {}))) : none,
  'deep-drink': () => current() ? next(async () => world.has(await world.ask<Player>('/dungeon/drink', {}))) : none,
  'deep-box': (box, { game: { sim }, say, found, opened }) => {
    if (!current()) { say('This chest is empty, as there are no cards in a game without the game\u2019s server.'); return }
    // What was in it is told as it gets to the player.
    const flown = new Promise(f => setTimeout(f, FLIGHT * 1000)), { deep } = sim.area, { key, box: n } = box as { key: string; box: number }, chest = `${key}/${n}`, site = deep?.boxes.find(o => o.n === n)?.site
    return next(async () => {
      const b = await world.ask<Box>('/dungeon/open', box).catch((e: Error) => { const one = deep?.boxes.find(o => o.n === n); if (one) one.open = false; throw new Error(`${e.message} ${STILL}`) })
      await flown
      world.has(b.player)
      opened(chest)
      if (b.card) { sayOfChest(sim, '', site); found(b.card, b.coins, undefined, chest); for (const c of b.more ?? []) found(c, 0, undefined, chest); return }
      const text = b.pack ? `You found ${packs(b.packs, b.packName)}${b.coins ? `, and ${b.coins} coins` : ''}. ${b.packs === 1 ? 'It is' : 'They are'} yours now.` : b.coins ? `You found ${b.coins} coins. They are yours now.` : EMPTIED
      sayOfChest(sim, text, site); say(text)
    })
  },
}
