import type { SmashKind } from '../world/marvels/things.ts'
import type { Spill } from '../world/systems/smash.ts'
import { call, keep, mine, type Player } from './world.ts'

// What was in the things that were broken, and what a feather brings (MTGWorld.Server/Small/Marvels.cs).

async function change<T>(path: string, body: unknown): Promise<T> {
  const got = await call<T & { player: Player }>(mine(path), 'POST', body)
  keep(got.player)
  return got
}
export const marvels = {
  smashed: (kind: SmashKind) => change<Spill>('/smashed', { kind }),
  feather: () => change<{ card: string | null }>('/feather', {}),
}
