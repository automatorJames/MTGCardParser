import { type KindName, KIND_OF } from '../dungeons/deep.ts'
import { kindOf } from '../dungeons/index.ts'
import { guardianOf } from '../guardians/index.ts'

// What there is to choose from for the shop's sign and its walls, by the numbers the server keeps.

export const EMBLEMS = ['a card', 'a moon', 'a fish', 'a crown', 'a mushroom', 'an eye', 'a flame', 'a moth'] as const
/** Eight pixels square each, for the sign. */
export const EMBLEM_ART = [
  '.######./.#....#./.#.##.#./.#.##.#./.#....#./.#.##.#./.#....#./.######.',
  '..###.../.##...../##....../##....../##....../##...#../.#####../..###...',
  '......../..###..#/.#####.#/##.####./#######./.#####.#/..###..#/........',
  '......../#..##..#/##.##.##/########/########/.######./.######./........',
  '..####../.##.###./####.###/##.####./...##.../...##.../...##.../..####..',
  '......../..####../.#....#./#..##..#/#..##..#/.#....#./..####../........',
  '...#..../...##.../..###.../.####.#./.#####../##.#.##./.#...#../..###...',
  '#......#/##.##.##/########/###..###/.######./..####../.##..##./........',
] as const
export const PAINTS = ['#8a3a3a', '#2f5f8a', '#3f6a3a', '#5a3f7a', '#c08a2f', '#2a2a36', '#b8567a', '#3a7a78'] as const
export const PAINT_NAMES = ['brick red', 'harbor blue', 'moss', 'plum', 'mustard', 'soot', 'ham', 'teal'] as const
/** Wallpapers: the ground, the figure on it, and which figure (art/ownshop.ts). */
export const PAPERS = [
  { name: 'Plain, Honestly', ground: '#e2cda4', ink: '#d6bd8e', figure: 'plain' },
  { name: 'Sheep, Counted', ground: '#a9c7d8', ink: '#f4efe2', figure: 'sheep' },
  { name: 'Regency Goblin', ground: '#7d3a44', ink: '#a8564f', figure: 'stripe' },
  { name: 'Five Colors', ground: '#efe3c6', ink: '#8a6a3a', figure: 'mana' },
  { name: 'Moths, Hopefully Printed', ground: '#4a5a48', ink: '#b9b48a', figure: 'moth' },
  { name: 'Midnight', ground: '#2c2f55', ink: '#f0d878', figure: 'stars' },
] as const

/** Whom or what a trophy is of: guardian/key or dungeon/kind. look is whose picture hangs there. */
export function trophyOf(key: string): { look: string; name: string; about: string } | null {
  const [kind, of] = [key.slice(0, key.indexOf('/')), key.slice(key.indexOf('/') + 1)]
  if (kind === 'guardian') { const g = guardianOf(of); return g ? { look: g.look, name: g.name, about: `${g.name}, ${g.title}. Beaten fair and square, and framed.` } : null }
  const boss = kind === 'dungeon' && Object.values(KIND_OF).includes(of as KindName) && kindOf(of as KindName).boss
  return boss ? { look: boss.look, name: boss.name, about: `${boss.name}, from down below. The eyes follow the customers.` } : null
}
