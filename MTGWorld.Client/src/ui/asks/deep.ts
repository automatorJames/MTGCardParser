import { current, type Player, world } from '../../cards/world.ts'
import { packs, told } from '../deep/Door.tsx'
import type { Deeps } from '../../world/systems/deep.ts'
import type { Run } from '../deep/Life.tsx'
import type { Way } from '../../world/dungeons/index.ts'
import type { Ask } from './index.ts'

// What goes on in a dungeon that the server keeps count of (MTGWorld.Server/Dungeons): going in and out, the fountain, the chests.

interface Box { card: string | null; pack: string | null; packs: number; coins: number; packName: string | null; player: Player }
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
  'deep-box': (box, { say, found }) => {
    if (!current()) { say('It is empty. They need the game\u2019s server, these chests.'); return }
    return next(async () => {
      const b = await world.ask<Box>('/dungeon/open', box)
      world.has(b.player)
      if (b.card) found(b.card, b.coins)
      else if (b.pack) say(`In it ${b.packs === 1 ? 'is' : 'are'} ${packs(b.packs, b.packName)}${b.coins ? `, and ${b.coins} coins` : ''}.`)
      else say(b.coins ? `In it are ${b.coins} coins and a good deal of dust.` : 'You have already had what was in there.')
    })
  },
}
