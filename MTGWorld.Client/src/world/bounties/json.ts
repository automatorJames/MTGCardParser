import { ROSTER, SET_NAMES } from '../mobs.ts'
import { GIVERS, LOST_AGAIN, MADE_COLLECTIONS, MADE_HUNTS, NAMES } from './making.ts'
import { COLLECTIONS, FETCHES, HUNTS } from './written.ts'

/**
 * All of it as the game's server reads it, which decides what hangs on a board and what is paid (MTGWorld.Server/Bounties/bounties.json):
 * a line to a bounty. With it goes what the server has no other way to know of the creatures. Written by tools/bounties.ts.
 */
export function bountiesJson(): string {
  const list = (name: string, all: readonly unknown[]) => `${JSON.stringify(name)}: [\n${all.map(x => `  ${JSON.stringify(x)}`).join(',\n')}\n]`
  return `{\n${[
    list('written', [...HUNTS, ...FETCHES, ...COLLECTIONS]),
    list('names', NAMES), list('givers', GIVERS),
    `"madeHunts": ${JSON.stringify(MADE_HUNTS)}`, `"lostAgain": ${JSON.stringify(LOST_AGAIN)}`,
    list('madeCollections', MADE_COLLECTIONS),
    list('creatures', ROSTER.map(k => ({ name: k.name, from: SET_NAMES.indexOf(k.set), home: k.home, strength: k.strength, life: k.life[1] }))),
  ].join(',\n')}\n}\n`
}
