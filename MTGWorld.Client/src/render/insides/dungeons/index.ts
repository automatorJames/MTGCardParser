import type { Area } from '../../../world/area.ts'
import type { KindName } from '../../../world/dungeons/deep.ts'
import type { InsideKind } from '../inside.ts'
import { archive } from './archive.ts'
import { daylight } from './castle.ts'
import { catacomb } from './catacomb.ts'
import { cellar } from './cellar.ts'
import { crypt } from './crypt.ts'
import { foundry } from './foundry.ts'
import { DeepInside, type Style } from './frame.ts'
import { hive } from './hive.ts'
import { library } from './library.ts'

// How each kind of dungeon looks (world/dungeons), one to a line.

const STYLES = (): Record<KindName, Style> => ({
  crypt,
  library,
  catacomb,
  foundry,
  cellar,
  archive,
  hive,
})
let known: Record<KindName, Style> | null = null
const styleOf = (area: Area): Style => (known ??= STYLES())[area.deep!.kind]

export const deep: InsideKind = {
  plan: 'deep',
  make: (area, skins) => new DeepInside(area, skins, styleOf(area)),
  mood: area => (area.deep!.castle ? daylight(styleOf(area).mood) : styleOf(area).mood),
}
